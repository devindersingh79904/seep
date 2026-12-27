using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Seep.Core.Engine;
using Seep.Core.Profile;

namespace Seep.Persistence
{
    /// <summary>
    /// Versioned "key=value" text with a checksum line. Reflection-free so IL2CPP stripping cannot break it.
    /// The checksum detects damage, not tampering.
    /// </summary>
    public static class SaveCodec
    {
        private const string Header = "seep-save=1";
        private const string ChecksumKey = "checksum=";

        public static string Encode(SaveData data)
        {
            PlayerProfile p = data.Profile;
            GameSettings s = data.Settings;
            var body = new StringBuilder(Header).Append('\n');
            void Add(string key, object value) => body.Append(key).Append('=').Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append('\n');
            Add("name", p.Name);
            Add("avatar", p.Avatar);
            Add("games", p.Games);
            Add("wins", p.Wins);
            Add("deals", p.Deals);
            Add("streak", p.WinStreak);
            Add("bestStreak", p.BestStreak);
            Add("lossStreak", p.LossStreak);
            Add("worstStreak", p.WorstStreak);
            Add("seeps", p.Seeps);
            Add("bestDeal", p.BestDeal);
            Add("conceded", p.Conceded);
            Add("language", s.Language);
            Add("theme", s.Theme);
            Add("cardBack", s.CardBack);
            Add("sound", s.Sound);
            Add("vibration", s.Vibration);
            Add("reduceMotion", s.ReduceMotion);
            Add("fourColour", s.FourColourCards);
            Add("notifications", s.Notifications);
            Add("fast", s.Fast);
            Add("tutorialOffered", s.TutorialOffered);
            Add("sortByValue", s.SortByValue);
            Add("onlineAccepted", s.OnlineAccepted);
            Add("underNine", s.UnderNineLoses);
            Add("look", s.Look);
            Add("largeText", s.LargeText);
            Add("hints", s.Hints);
            Add("tipsSeen", s.TipsSeen);
            Add("askFirst", s.AskFirst);
            Add("onlineTab", s.OnlineTab);
            Add("entry", s.Entry);
            Add("muted", string.Join("\t", s.Muted.Select(n => n.Replace('\t', ' ').Replace('\n', ' '))));
            Add("mode", s.Mode);
            Add("houses", s.Houses);
            Add("level", s.Level);
            Add("players", s.Players);
            if (data.Match != null) MatchCodec.Encode(data.Match, Add);
            return body + ChecksumKey + Checksum(body.ToString()) + "\n";
        }

        /// <summary>False when the text is damaged. Missing or unknown individual values keep their defaults; unknown ones are listed in <paramref name="ignored"/>.</summary>
        public static bool TryDecode(string text, out SaveData data, ICollection<string> ignored = null)
        {
            data = new SaveData();
            if (text == null) return false;
            int mark = text.LastIndexOf(ChecksumKey, StringComparison.Ordinal);
            if (mark < 0 || !text.StartsWith(Header + "\n", StringComparison.Ordinal)) return false;
            string body = text.Substring(0, mark);
            if (text.Substring(mark + ChecksumKey.Length).Trim() != Checksum(body)) return false;

            Dictionary<string, string> raw = body.Split('\n').Where(l => l.Contains("="))
                .GroupBy(l => l.Substring(0, l.IndexOf('=')))
                .ToDictionary(g => g.Key, g => g.Last().Substring(g.Key.Length + 1));
            var v = new Values(ignored, raw);

            PlayerProfile p = data.Profile;
            p.Name = v.Text("name", p.Name);
            p.Avatar = v.Count("avatar");
            p.Games = v.Count("games");
            p.Wins = v.Count("wins");
            p.Deals = v.Count("deals");
            p.WinStreak = v.Count("streak");
            p.BestStreak = v.Count("bestStreak");
            p.LossStreak = v.Count("lossStreak");
            p.WorstStreak = v.Count("worstStreak");
            p.Seeps = v.Count("seeps");
            p.BestDeal = v.Count("bestDeal");
            p.Conceded = v.Count("conceded");

            GameSettings s = data.Settings;
            s.Language = v.Enum("language", s.Language);
            s.Theme = v.Enum("theme", s.Theme);
            s.CardBack = v.Enum("cardBack", s.CardBack);
            s.Sound = v.Bool("sound", s.Sound);
            s.Vibration = v.Bool("vibration", s.Vibration);
            s.ReduceMotion = v.Bool("reduceMotion", s.ReduceMotion);
            s.FourColourCards = v.Bool("fourColour", s.FourColourCards);
            s.Notifications = v.Bool("notifications", s.Notifications);
            s.Fast = v.Bool("fast", s.Fast);
            s.TutorialOffered = v.Bool("tutorialOffered", s.TutorialOffered);
            s.SortByValue = v.Bool("sortByValue", s.SortByValue);
            s.OnlineAccepted = v.Bool("onlineAccepted", s.OnlineAccepted);
            s.UnderNineLoses = v.Bool("underNine", s.UnderNineLoses);
            s.Look = v.Enum("look", s.Look);
            s.LargeText = v.Bool("largeText", s.LargeText);
            s.Hints = v.Bool("hints", s.Hints);
            s.TipsSeen = v.Count("tipsSeen");
            s.AskFirst = v.Bool("askFirst", s.AskFirst);
            s.OnlineTab = v.Bool("onlineTab", s.OnlineTab);
            s.Entry = v.Int("entry");
            s.Muted.AddRange(v.Text("muted", string.Empty).Split('\t').Where(n => n.Length > 0));
            s.Mode = v.Enum("mode", s.Mode);
            s.Houses = v.Enum("houses", s.Houses);
            s.Level = v.Enum("level", s.Level);
            if (v.Int("players") == 2) s.Players = 2;

            if (!raw.Keys.Any(k => k.StartsWith(MatchCodec.Prefix, StringComparison.Ordinal))) return true;
            data.Match = MatchCodec.Decode(raw);
            if (data.Match == null) ignored?.Add("match");
            return true;
        }

        private static string Checksum(string text)
        {
            uint hash = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(text)) hash = unchecked((hash ^ b) * 16777619);
            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }

        private sealed class Values
        {
            private readonly ICollection<string> _ignored;
            private readonly Dictionary<string, string> _raw;

            public Values(ICollection<string> ignored, Dictionary<string, string> raw)
            {
                _ignored = ignored;
                _raw = raw;
            }

            private delegate bool Parser<T>(string raw, out T value);

            public string Text(string key, string fallback) => _raw.TryGetValue(key, out string raw) ? raw : fallback;

            public int Int(string key) => Parse(key, 0, (string raw, out int n) => int.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n));

            public int Count(string key) => Math.Max(0, Int(key));

            public bool Bool(string key, bool fallback) => Parse(key, fallback, bool.TryParse);

            public T Enum<T>(string key, T fallback) where T : struct, Enum =>
                Parse(key, fallback, (string raw, out T value) => System.Enum.TryParse(raw, out value) && System.Enum.IsDefined(typeof(T), value));

            private T Parse<T>(string key, T fallback, Parser<T> parser)
            {
                if (!_raw.TryGetValue(key, out string raw)) return fallback;
                if (parser(raw, out T value)) return value;
                _ignored?.Add(key);
                return fallback;
            }
        }
    }
}
