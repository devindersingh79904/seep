using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Table;

namespace Seep.Core.Session
{
    /// <summary>One accepted command: a bid, a move, or going on to the next deal.</summary>
    public readonly struct MatchCommand
    {
        private const string BidPrefix = "Bid:";
        private const string NextText = "Next";

        private MatchCommand(int bid, Move move)
        {
            Bid = bid;
            Move = move;
        }

        /// <summary>0 when this is not a bid.</summary>
        public int Bid { get; }

        /// <summary>Null when this is not a move.</summary>
        public Move Move { get; }

        public static MatchCommand NextDeal => default;

        public static MatchCommand OfBid(int value) => new MatchCommand(value, null);

        public static MatchCommand OfMove(Move move) => new MatchCommand(0, move);

        internal MoveError Run(MatchEngine engine) =>
            Move != null ? engine.Play(engine.CurrentSeat, Move)
            : Bid != 0 ? engine.MakeBid(engine.CurrentSeat, Bid)
            : engine.NextDeal();

        public override string ToString() => Move != null ? Move.ToString() : Bid != 0 ? BidPrefix + Bid.ToString(CultureInfo.InvariantCulture) : NextText;

        public static bool TryParse(string text, out MatchCommand command)
        {
            command = default;
            if (text == NextText) return true;
            if (text != null && text.StartsWith(BidPrefix, StringComparison.Ordinal))
            {
                if (!int.TryParse(text.Substring(BidPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int bid) || bid == 0) return false;
                command = OfBid(bid);
                return true;
            }
            if (!Move.TryParse(text, out Move move)) return false;
            command = OfMove(move);
            return true;
        }
    }

    /// <summary>
    /// An unfinished match as the decks used and every command since. Replaying it rebuilds the exact state, so closing the
    /// app can never change a card.
    /// </summary>
    public sealed class SavedMatch
    {
        public SavedMatch(MatchSettings settings, IEnumerable<SeatConfig> seats, IEnumerable<IReadOnlyList<Card>> decks, IEnumerable<MatchCommand> commands, int playedSeconds)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Seats = seats.ToArray();
            Decks = decks.ToArray();
            Commands = commands.ToArray();
            PlayedSeconds = Math.Max(0, playedSeconds);
        }

        public MatchSettings Settings { get; }
        public IReadOnlyList<SeatConfig> Seats { get; }
        public IReadOnlyList<IReadOnlyList<Card>> Decks { get; }
        public IReadOnlyList<MatchCommand> Commands { get; }
        public int PlayedSeconds { get; }
    }
}
