using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Session;
using Seep.Core.Table;

namespace Seep.Core.Bots
{
    /// <summary>
    /// Everything a bot may know: its own hand and what everyone at the table can see. It holds copies and no reference to
    /// the engine, so hidden cards cannot be reached from here (game-rules.md section 10).
    /// </summary>
    public sealed class BotView
    {
        private BotView(MatchEngine engine, int seat)
        {
            Seat = seat;
            Settings = engine.Settings;
            Hand = engine.HandOf(seat).ToArray();
            Table = engine.Table;
            HandCounts = Enumerable.Range(0, engine.Settings.Players).Select(s => engine.HandOf(s).Count).ToArray();
            HiddenSecondHands = Enumerable.Range(0, engine.Settings.Players).Sum(engine.SecondHandCount);
            Bid = engine.Bid;
            Bidder = engine.Bidder;
            PlayCount = engine.PlayCount;
            Points = new[] { engine.PointsOf(0), engine.PointsOf(1) };
            Lead = engine.Lead;
            Turns = engine.Turns.ToArray();
            SeenCards = engine.OpenedCards.Concat(engine.Turns.Select(t => t.Move.Card)).ToArray();
            IsFirstTurn = engine.Phase == MatchPhase.FirstTurn;
        }

        private BotView(TableSnapshot s)
        {
            Seat = s.Seat;
            Settings = s.Settings;
            Hand = s.Hand;
            Table = s.Table;
            HandCounts = s.HandCounts;
            HiddenSecondHands = s.SecondHandCounts.Sum();
            Bid = s.Bid;
            Bidder = s.Bidder;
            PlayCount = s.PlayCount;
            Points = s.Points;
            Lead = s.Lead;
            Turns = System.Array.Empty<PlayedTurn>();
            SeenCards = s.Table.Cards.ToArray();
            IsFirstTurn = s.Phase == MatchPhase.FirstTurn;
        }

        public int Seat { get; }
        public MatchSettings Settings { get; }
        public IReadOnlyList<Card> Hand { get; }
        public TableState Table { get; }
        public IReadOnlyList<int> HandCounts { get; }
        public int HiddenSecondHands { get; }
        public int Bid { get; }
        public int Bidder { get; }
        public int PlayCount { get; }
        public IReadOnlyList<int> Points { get; }
        public int Lead { get; }
        public IReadOnlyList<PlayedTurn> Turns { get; }

        /// <summary>The opened table cards and every card played in this deal.</summary>
        public IReadOnlyList<Card> SeenCards { get; }

        public bool IsFirstTurn { get; }

        /// <summary>The turn as the rules see it, built only from what is in this view.</summary>
        public TurnContext Turn => new TurnContext(Hand, Table, Seat, Settings.PartnerOf(Seat), Settings.HouseLimit, IsFirstTurn ? Bid : 0);

        /// <summary>What a player sees on the screen now, for a hint. It remembers no earlier cards.</summary>
        public static BotView For(TableSnapshot state)
        {
            if (!state.IsMyTurn) throw new ArgumentException("a hint is only for the player whose turn it is", nameof(state));
            return new BotView(state);
        }

        /// <summary>Only for the seat whose turn it is.</summary>
        public static BotView For(MatchEngine engine, int seat)
        {
            if (engine.CurrentSeat != seat) throw new ArgumentException("a bot may only look at the game on its own turn", nameof(seat));
            return new BotView(engine, seat);
        }
    }
}
