using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Randomness;
using Seep.Core.Table;

namespace Seep.Core.Bots
{
    public enum BotLevel { Easy, Medium, Hard }

    public interface IBot
    {
        int ChooseBid(BotView view);

        Move ChooseMove(BotView view);
    }

    public static class BotFactory
    {
        public static IBot Create(BotLevel level, IRandomSource rng) => level switch
        {
            BotLevel.Easy => new EasyBot(rng),
            BotLevel.Medium => new ThinkingBot(rng),
            BotLevel.Hard => new PlanningBot(rng),
            _ => throw new ArgumentOutOfRangeException(nameof(level)),
        };
    }

    /// <summary>Thinks like Medium, but about every third turn it plays without thinking.</summary>
    internal sealed class EasyBot : IBot
    {
        private const int SlipOneIn = 3;

        private readonly IRandomSource _rng;
        private readonly ThinkingBot _thinking;

        public EasyBot(IRandomSource rng) => (_rng, _thinking) = (rng, new ThinkingBot(rng));

        public int ChooseBid(BotView view) => _thinking.ChooseBid(view);

        public Move ChooseMove(BotView view)
        {
            if (_rng.NextNonNegativeBelow(SlipOneIn) > 0) return _thinking.ChooseMove(view);
            List<Move> moves = MoveRules.Legal(view.Turn);
            return moves[_rng.NextNonNegativeBelow(moves.Count)];
        }
    }

    /// <summary>
    /// Scores every legal move by itself: what it wins now, what the next opponent could take from the table it leaves, and what
    /// the houses are worth to each side. It remembers which values are used up.
    /// </summary>
    internal sealed class ThinkingBot : IBot
    {
        private const double OwnHouseWeight = 0.35;
        private const double TheirHouseWeight = 0.3;
        private const double CardWeight = 0.12;
        private const double ChanceToHold = 0.5;
        private const double ThrowPointsWeight = 0.25;
        private const int CopiesPerValue = 4;

        private readonly IRandomSource _rng;

        public ThinkingBot(IRandomSource rng) => _rng = rng;

        public int ChooseBid(BotView view) => BestBid(view);

        public Move ChooseMove(BotView view)
        {
            List<(Move move, double score)> ranked = Rank(view);
            int equal = ranked.Count(r => r.score >= ranked[0].score - 1e-9);
            return ranked[_rng.NextNonNegativeBelow(equal)].move;
        }

        /// <summary>A value held twice is safest; otherwise a cheap card, so a big spade is not risked early.</summary>
        internal static int BestBid(BotView view) =>
            MatchEngine.Bids(view.Hand)
                .OrderByDescending(v => view.Hand.Count(c => c.Value == v))
                .ThenBy(v => view.Hand.Where(c => c.Value == v).Sum(c => c.Points))
                .First();

        /// <summary>Every legal move, best first.</summary>
        internal static List<(Move move, double score)> Rank(BotView view)
        {
            var known = new HashSet<Card>(view.SeenCards.Concat(view.Hand));
            var unseen = new int[House.MaxValue + 1];
            for (int value = 1; value <= House.MaxValue; value++) unseen[value] = CopiesPerValue - known.Count(c => c.Value == value);
            return MoveRules.Legal(view.Turn).Select(m => (move: m, score: Score(view, unseen, m))).OrderByDescending(r => r.score).ToList();
        }

        private static double Score(BotView view, int[] unseen, Move move)
        {
            int partner = view.Settings.PartnerOf(view.Seat);
            TableState after = view.Table.Apply(move, view.Seat, partner);
            return Worth(view.Turn, move, after, view.PlayCount + 1) - Expected(after, unseen, view.Settings.Next(view.Seat), view.PlayCount + 2);
        }

        /// <summary>What a move is worth before anybody answers it.</summary>
        internal static double Worth(TurnContext turn, Move move, TableState after, int play) =>
            Gain(turn.Table, move, play) + HouseWorth(after, turn.Seat) - (move.Kind == MoveKind.Throw ? move.Card.Points * ThrowPointsWeight : 0);

        /// <summary>What the houses on the table promise to this seat's side.</summary>
        internal static double HouseWorth(TableState table, int seat)
        {
            double sum = 0;
            foreach (House house in table.Houses)
            {
                bool ours = house.Owners.Any(o => MatchSettings.SideOf(o) == MatchSettings.SideOf(seat));
                bool theirs = house.Owners.Any(o => MatchSettings.SideOf(o) != MatchSettings.SideOf(seat));
                double worth = house.Points + house.Value * CardWeight + 1;
                if (ours && !theirs) sum += worth * OwnHouseWeight;
                else if (theirs && !ours) sum -= worth * TheirHouseWeight;
            }
            return sum;
        }

        /// <summary>Points won at once by a capture, with a little extra per card.</summary>
        internal static double Gain(TableState table, Move move, int play)
        {
            if (move.Kind != MoveKind.Capture) return 0;
            IReadOnlyList<Card> taken = table.TakenBy(move);
            double points = move.Card.Points + taken.Sum(c => c.Points) + (taken.Count + 1) * CardWeight;
            bool seep = taken.Count == table.Cards.Count();
            if (!seep || play >= MatchEngine.PlaysPerDeal) return points;
            return points + (play == 1 ? MatchEngine.FirstPlaySeepBonus : MatchEngine.SeepBonus);
        }

        /// <summary>What the next player is expected to win from this table: the best card they might hold comes first.</summary>
        private static double Expected(TableState table, int[] unseen, int seat, int play)
        {
            if (play > MatchEngine.PlaysPerDeal || table.IsEmpty) return 0;
            var gains = new List<(double gain, double chance)>();
            for (int value = 1; value <= House.MaxValue; value++)
            {
                double chance = table.HouseOf(value)?.IsOwnedBy(seat) == true ? 1 : unseen[value] == 0 ? 0 : ChanceToHold;
                if (chance > 0) gains.Add((BestGain(table, value, play), chance));
            }
            double expected = 0, nothingBetter = 1;
            foreach ((double gain, double chance) in gains.OrderByDescending(g => g.gain))
            {
                expected += gain * chance * nothingBetter;
                nothingBetter *= 1 - chance;
            }
            return expected;
        }

        internal static double BestGain(TableState table, int value, int play)
        {
            House house = table.HouseOf(value);
            int all = table.Cards.Count();
            double best = 0;
            foreach (ulong pick in Sums.CompletePicks(table.Loose, value))
            {
                Card[] cards = Sums.Pick(table.Loose, pick).Concat(house?.Cards ?? Array.Empty<Card>()).ToArray();
                if (cards.Length == 0) continue;
                double gain = cards.Sum(c => c.Points) + (cards.Length + 1) * CardWeight;
                if (cards.Length == all && play < MatchEngine.PlaysPerDeal) gain += MatchEngine.SeepBonus;
                best = Math.Max(best, gain);
            }
            return best;
        }
    }

    /// <summary>
    /// Plans like a strong player: it imagines several ways the cards it cannot see might lie, using only public facts, and plays
    /// the next few turns through in its head for each of its best-looking moves.
    /// </summary>
    internal sealed class PlanningBot : IBot
    {
        private readonly IRandomSource _rng;
        internal int Moves = 5;
        internal int Layouts = 12;
        internal int Turns = 12;
        internal double Instinct = 0.3;

        public PlanningBot(IRandomSource rng) => _rng = rng;

        public int ChooseBid(BotView view) => ThinkingBot.BestBid(view);

        public Move ChooseMove(BotView view)
        {
            List<(Move move, double score)> ranked = ThinkingBot.Rank(view).Take(Moves).ToList();
            // Before the first turn ends the other hands are not dealt yet.
            if (ranked.Count == 1 || view.IsFirstTurn) return ranked[0].move;
            double[] scores = ranked.Select(r => r.score * Instinct * Layouts).ToArray();
            for (int i = 0; i < Layouts; i++)
            {
                List<Card>[] hands = Imagine(view);
                for (int m = 0; m < scores.Length; m++) scores[m] += PlayThrough(view, hands, ranked[m].move);
            }
            return ranked[Array.IndexOf(scores, scores.Max())].move;
        }

        /// <summary>One possible layout: owners get a card for their house, everything else unseen is dealt at random.</summary>
        private List<Card>[] Imagine(BotView view)
        {
            var known = new HashSet<Card>(view.SeenCards.Concat(view.Hand));
            List<Card> unseen = Deck.Shuffled(_rng).Where(c => !known.Contains(c)).ToList();
            List<Card>[] hands = view.HandCounts.Select(_ => new List<Card>()).ToArray();
            hands[view.Seat].AddRange(view.Hand);
            foreach (House house in view.Table.Houses)
                foreach (int owner in house.Owners.Where(o => o != view.Seat))
                {
                    int index = unseen.FindIndex(c => c.Value == house.Value);
                    hands[owner].Add(unseen[index]);
                    unseen.RemoveAt(index);
                }
            for (int seat = 0; seat < hands.Length; seat++)
            {
                int missing = view.HandCounts[seat] - hands[seat].Count;
                hands[seat].AddRange(unseen.Take(missing));
                unseen.RemoveRange(0, missing);
            }
            return hands;
        }

        /// <summary>The points this side gains over the next turns when everyone then plays sensibly.</summary>
        private double PlayThrough(BotView view, List<Card>[] dealt, Move move)
        {
            List<Card>[] hands = dealt.Select(h => h.ToList()).ToArray();
            TableState table = view.Table;
            int seat = view.Seat;
            int lastCapture = 0;
            double balance = 0;
            for (int play = view.PlayCount + 1; ; play++)
            {
                int sign = MatchSettings.SideOf(seat) == MatchSettings.SideOf(view.Seat) ? 1 : -1;
                balance += sign * ThinkingBot.Gain(table, move, play);
                if (move.Kind == MoveKind.Capture) lastCapture = sign;
                table = table.Apply(move, seat, view.Settings.PartnerOf(seat));
                hands[seat].Remove(move.Card);
                if (play == MatchEngine.PlaysPerDeal) return balance + lastCapture * table.Cards.Sum(c => c.Points);
                seat = view.Settings.Next(seat);
                if (play >= view.PlayCount + 1 + Turns || hands[seat].Count == 0) return balance + ThinkingBot.HouseWorth(table, view.Seat);
                int next = view.Settings.Next(seat);
                move = Sensible(new TurnContext(hands[seat], table, seat, view.Settings.PartnerOf(seat), view.Settings.HouseLimit), hands[next], play + 1);
            }
        }

        /// <summary>The best move when only the next answer counts: what it wins, what the houses are then worth, and what the next player can take.</summary>
        private static Move Sensible(TurnContext turn, IReadOnlyList<Card> nextHand, int play)
        {
            Move best = null;
            double bestScore = double.NegativeInfinity;
            foreach (Move move in MoveRules.Legal(turn))
            {
                TableState after = turn.Table.Apply(move, turn.Seat, turn.Partner);
                double score = ThinkingBot.Worth(turn, move, after, play);
                if (score > bestScore && play < MatchEngine.PlaysPerDeal && nextHand.Count > 0)
                    score -= nextHand.Select(c => c.Value).Distinct().Max(v => ThinkingBot.BestGain(after, v, play + 1));
                if (score <= bestScore) continue;
                bestScore = score;
                best = move;
            }
            return best;
        }
    }
}
