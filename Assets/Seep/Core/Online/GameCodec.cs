using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Session;
using Seep.Core.Table;

namespace Seep.Core.Online
{
    /// <summary>Turns snapshots and events into JSON and back. The server only ever encodes a snapshot of the receiving seat.</summary>
    public static class GameCodec
    {
        public static JsonObject Encode(TableSnapshot s) => new JsonObject
        {
            ["settings"] = Encode(s.Settings),
            ["seat"] = s.Seat,
            ["phase"] = s.Phase,
            ["deal"] = s.DealNumber,
            ["dealer"] = s.Dealer,
            ["bidder"] = s.Bidder,
            ["bid"] = s.Bid,
            ["current"] = s.CurrentSeat,
            ["plays"] = s.PlayCount,
            ["table"] = Encode(s.Table),
            ["hand"] = Texts(s.Hand),
            ["counts"] = s.HandCounts,
            ["second"] = s.SecondHandCounts,
            ["points"] = s.Points,
            ["seeps"] = s.Seeps,
            ["deals"] = s.Deals.Select(d => new JsonObject { ["cards"] = d.CardPoints, ["bonus"] = d.Bonus, ["seeps"] = d.Seeps }),
            ["winner"] = s.Result?.Winner,
            ["reason"] = s.Result?.Reason,
        };

        public static TableSnapshot DecodeState(JsonObject o)
        {
            var deals = new List<DealScore>();
            foreach (JsonObject d in o.Objects("deals"))
                deals.Add(new DealScore(deals.Count + 1, d.Ints("cards"), d.Ints("bonus"), d.Ints("seeps"), deals.Count == 0 ? 0 : deals[deals.Count - 1].Lead));
            return new TableSnapshot
            {
                Settings = DecodeSettings(o.Object("settings")),
                Seat = o.Int("seat"),
                Phase = o.Choice("phase", MatchPhase.Over),
                DealNumber = o.Int("deal"),
                Dealer = o.Int("dealer"),
                Bidder = o.Int("bidder"),
                Bid = o.Int("bid"),
                CurrentSeat = o.Int("current"),
                PlayCount = o.Int("plays"),
                Table = DecodeTable(o.Object("table")),
                Hand = Cards(o.Texts("hand")),
                HandCounts = o.Ints("counts"),
                SecondHandCounts = o.Ints("second"),
                Points = o.Ints("points"),
                Seeps = o.Ints("seeps"),
                Deals = deals,
                Result = o.Has("winner") ? new MatchResult(o.Int("winner"), o.Choice("reason", EndReason.Score), deals) : null,
            };
        }

        public static JsonObject Encode(GameEvent e) => new JsonObject
        {
            ["kind"] = e.Kind,
            ["seat"] = e.Seat,
            ["table"] = Encode(e.Table),
            ["counts"] = e.HandCounts,
            ["points"] = e.Points,
            ["cards"] = Texts(e.Cards),
            ["move"] = e.Move?.ToString(),
            ["value"] = e.Value,
        };

        public static GameEvent DecodeEvent(JsonObject o)
        {
            Move.TryParse(o.Text("move"), out Move move);
            return new GameEvent(o.Choice("kind", GameEventKind.TurnChanged), o.Int("seat"), DecodeTable(o.Object("table")), o.Ints("counts"), o.Ints("points"), Cards(o.Texts("cards")), move, o.Int("value"));
        }

        public static JsonObject Encode(MatchSettings s) => new JsonObject
        {
            ["players"] = s.Players,
            ["mode"] = s.Mode,
            ["houses"] = s.Houses,
            ["underNine"] = s.UnderNineLoses,
            ["dealer"] = s.Dealer,
        };

        /// <summary>Anything that is not a valid choice becomes the usual one.</summary>
        public static MatchSettings DecodeSettings(JsonObject o)
        {
            int players = o?.Int("players") == 2 ? 2 : 4;
            if (o == null) return new MatchSettings(players);
            int dealer = o.Int("dealer");
            return new MatchSettings(players, o.Choice("mode", MatchMode.Normal), o.Choice("houses", HouseRule.Multiple), o.Flag("underNine"), dealer >= 0 && dealer < players ? dealer : 0);
        }

        private static JsonObject Encode(TableState t) => new JsonObject
        {
            ["loose"] = Texts(t.Loose),
            ["houses"] = t.Houses.Select(h => new JsonObject { ["value"] = h.Value, ["owners"] = h.Owners, ["sets"] = h.Sets.Select(Texts) }),
        };

        private static TableState DecodeTable(JsonObject o) => o == null ? TableState.Empty : new TableState(
            Cards(o.Texts("loose")),
            o.Objects("houses").Select(h => new House(h.Int("value"), h.List("sets").OfType<List<object>>().Select(s => Cards(s.OfType<string>())), h.Ints("owners"))));

        private static IEnumerable<string> Texts(IEnumerable<Card> cards) => cards.Select(c => c.ToString());

        internal static IReadOnlyList<Card> Cards(IEnumerable<string> texts) => texts.Select(t => Card.TryParse(t, out Card c) ? c : throw new FormatException("bad card")).ToArray();
    }
}
