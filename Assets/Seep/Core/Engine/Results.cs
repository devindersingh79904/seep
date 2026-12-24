using System;
using System.Collections.Generic;

namespace Seep.Core.Engine
{
    /// <summary>One finished deal. Arrays are indexed by side.</summary>
    public sealed class DealScore
    {
        internal DealScore(int number, int[] cardPoints, int[] bonus, int[] seeps, int leadBefore)
        {
            Number = number;
            CardPoints = cardPoints;
            Bonus = bonus;
            Seeps = seeps;
            Lead = leadBefore + Difference;
        }

        public int Number { get; }
        public IReadOnlyList<int> CardPoints { get; }
        public IReadOnlyList<int> Bonus { get; }
        public IReadOnlyList<int> Seeps { get; }

        /// <summary>The baazi lead after this deal: positive for side 0, negative for side 1.</summary>
        public int Lead { get; }

        /// <summary>Side 0 minus side 1.</summary>
        public int Difference => Total(0) - Total(1);

        public int Total(int side) => CardPoints[side] + Bonus[side];
    }

    public enum EndReason { Score, Lead, UnderNine, Conceded }

    public sealed class MatchResult
    {
        public const int Draw = -1;

        internal MatchResult(int winner, EndReason reason, IReadOnlyList<DealScore> deals)
        {
            Winner = winner;
            Reason = reason;
            Deals = deals;
        }

        /// <summary>The winning side, or <see cref="Draw"/>.</summary>
        public int Winner { get; }

        public EndReason Reason { get; }
        public IReadOnlyList<DealScore> Deals { get; }
        public int FinalLead => Deals.Count == 0 ? 0 : Math.Abs(Deals[Deals.Count - 1].Lead);
    }
}
