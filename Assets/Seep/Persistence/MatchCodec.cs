using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Profile;
using Seep.Core.Session;

namespace Seep.Persistence
{
    /// <summary>The unfinished match inside the save file. All or nothing: one bad value drops the match, never the profile.</summary>
    internal static class MatchCodec
    {
        internal const string Prefix = "match.";
        private const string Human = "Human";

        private delegate bool Parser<T>(string raw, out T value);

        public static void Encode(SavedMatch match, Action<string, object> add)
        {
            void Add(string key, object value) => add(Prefix + key, value);
            MatchSettings s = match.Settings;
            Add("players", s.Players);
            Add("mode", s.Mode);
            Add("houses", s.Houses);
            Add("underNine", s.UnderNineLoses);
            Add("dealer", s.Dealer);
            Add("seconds", match.PlayedSeconds);
            for (int i = 0; i < s.Players; i++)
            {
                Add("kind" + i, match.Seats[i].Bot?.ToString() ?? Human);
                Add("name" + i, match.Seats[i].Name);
            }
            Add("decks", match.Decks.Count);
            for (int i = 0; i < match.Decks.Count; i++) Add("deck" + i, string.Join(" ", match.Decks[i]));
            Add("commands", string.Join(" ", match.Commands));
        }

        /// <summary>Null when any value is missing or malformed. Whether the moves are legal is checked when the match is resumed.</summary>
        public static SavedMatch Decode(IReadOnlyDictionary<string, string> raw)
        {
            bool ok = true;
            T Read<T>(string key, Parser<T> parse)
            {
                T value = default;
                ok = ok && raw.TryGetValue(Prefix + key, out string text) && parse(text, out value);
                return value;
            }
            T[] ReadList<T>(string key, Parser<T> parse) => Read(key, (string text, out T[] values) =>
            {
                string[] parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                values = new T[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                    if (!parse(parts[i], out values[i])) return false;
                return true;
            });

            int players = Read<int>("players", Number);
            int dealer = Read<int>("dealer", Number);
            if (!ok || (players != 2 && players != 4) || dealer >= players) return null;
            var seats = new SeatConfig[players];
            for (int i = 0; i < players; i++)
            {
                string kind = Read("kind" + i, (string text, out string value) => (value = text) == Human || Choice<BotLevel>(text, out _));
                string name = Read("name" + i, (string text, out string value) => (value = PlayerNames.Clean(text)) != null);
                if (!ok) return null;
                seats[i] = kind == Human ? SeatConfig.Human(name) : SeatConfig.Computer(name, (BotLevel)Enum.Parse(typeof(BotLevel), kind));
            }
            var settings = new MatchSettings(players, Read<MatchMode>("mode", Choice), Read<HouseRule>("houses", Choice), Read<bool>("underNine", bool.TryParse), dealer);
            var decks = new List<IReadOnlyList<Card>>();
            int deckCount = Read<int>("decks", Number);
            for (int i = 0; ok && i < deckCount; i++) decks.Add(ReadList<Card>("deck" + i, Card.TryParse));
            MatchCommand[] commands = ReadList<MatchCommand>("commands", MatchCommand.TryParse);
            int seconds = Read<int>("seconds", Number);
            return ok ? new SavedMatch(settings, seats, decks, commands, seconds) : null;
        }

        private static bool Number(string text, out int value) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);

        private static bool Choice<T>(string text, out T value) where T : struct, Enum => Enum.TryParse(text, out value) && Enum.IsDefined(typeof(T), value);
    }
}
