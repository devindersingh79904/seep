using System.Linq;
using Seep.Core.Engine;
using Seep.Core.Session;
using Seep.Core.Table;

namespace Seep.Core.Bots
{
    /// <summary>What a suggested move is good for, the most important reason first.</summary>
    public enum HintReason { Seep, Points, PickUp, Pakka, Raise, House, Throw }

    /// <summary>A suggestion for the player on turn, made only from what they can see.</summary>
    public sealed class Hint
    {
        private Hint(int bid, Move move, HintReason reason, int points) => (Bid, Move, Reason, Points) = (bid, move, reason, points);

        /// <summary>The suggested bid, or 0 when it is about a move.</summary>
        public int Bid { get; }

        /// <summary>Null while bidding.</summary>
        public Move Move { get; }

        public HintReason Reason { get; }

        /// <summary>The points a pick-up brings, including the seep.</summary>
        public int Points { get; }

        public static Hint For(TableSnapshot state)
        {
            BotView view = BotView.For(state);
            if (state.Phase == MatchPhase.Bidding) return new Hint(ThinkingBot.BestBid(view), null, HintReason.House, 0);
            Move move = ThinkingBot.Rank(view)[0].move;
            if (move.Kind != MoveKind.Capture) return new Hint(0, move, ReasonFor(move.Kind), 0);
            var taken = state.Table.TakenBy(move);
            int points = move.Card.Points + taken.Sum(c => c.Points);
            int bonus = taken.Count < state.Table.Cards.Count() || state.PlayCount == MatchEngine.PlaysPerDeal - 1 ? 0 : state.PlayCount == 0 ? MatchEngine.FirstPlaySeepBonus : MatchEngine.SeepBonus;
            return new Hint(0, move, bonus > 0 ? HintReason.Seep : points > 0 ? HintReason.Points : HintReason.PickUp, points + bonus);
        }

        private static HintReason ReasonFor(MoveKind kind) => kind switch
        {
            MoveKind.Cement => HintReason.Pakka,
            MoveKind.Add => HintReason.Pakka,
            MoveKind.Raise => HintReason.Raise,
            MoveKind.Build => HintReason.House,
            _ => HintReason.Throw,
        };
    }
}
