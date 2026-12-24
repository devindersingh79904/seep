using System;
using System.Collections.Generic;
using Seep.Core.Cards;
using Seep.Core.Table;

namespace Seep.Core.Engine
{
    public enum GameEventKind
    {
        /// <summary>Four cards to the bidder and four face down on the table.</summary>
        DealStarted,
        /// <summary>The bidder's four cards allow no bid; they are shown and the same dealer deals again.</summary>
        Redeal,
        /// <summary>Value is the bid. The table cards are now open.</summary>
        BidMade,
        CardPlayed,
        /// <summary>Cards are the ones picked up, without the played card.</summary>
        Captured,
        Thrown,
        HouseBuilt,
        HouseRaised,
        HouseCemented,
        HouseAdded,
        /// <summary>Value is the bonus.</summary>
        Seep,
        /// <summary>The rest of the deal after the first turn, or the second hands of two players.</summary>
        CardsDealt,
        /// <summary>Cards left at the end go to the side of Seat.</summary>
        Leftovers,
        DealScored,
        MatchOver,
        TurnChanged,
    }

    /// <summary>Something that happened, with the public state right after it, so a screen can show events later in order.</summary>
    public sealed class GameEvent
    {
        internal GameEvent(GameEventKind kind, int seat, TableState table, int[] handCounts, int[] points, IReadOnlyList<Card> cards = null, Move move = null, int value = 0)
        {
            Kind = kind;
            Seat = seat;
            Table = table;
            HandCounts = handCounts;
            Points = points;
            Cards = cards ?? Array.Empty<Card>();
            Move = move;
            Value = value;
        }

        public GameEventKind Kind { get; }
        public int Seat { get; }
        public TableState Table { get; }
        public IReadOnlyList<int> HandCounts { get; }

        /// <summary>Card points plus seep bonuses of each side in this deal so far.</summary>
        public IReadOnlyList<int> Points { get; }

        public IReadOnlyList<Card> Cards { get; }
        public Move Move { get; }
        public int Value { get; }
    }

    /// <summary>A finished turn, as everyone at the table saw it.</summary>
    public sealed class PlayedTurn
    {
        internal PlayedTurn(int seat, Move move)
        {
            Seat = seat;
            Move = move;
        }

        public int Seat { get; }
        public Move Move { get; }
    }
}
