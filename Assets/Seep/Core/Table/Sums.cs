using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;

namespace Seep.Core.Table
{
    /// <summary>Finds groups of loose cards that add up. Cards are bits of a mask, by their index on the table.</summary>
    internal static class Sums
    {
        /// <summary>Every group within <paramref name="allowed"/> that adds up to <paramref name="total"/>.</summary>
        public static List<ulong> Groups(IReadOnlyList<Card> cards, int total, ulong allowed = ulong.MaxValue)
        {
            var found = new List<ulong>();
            void Search(int index, int left, ulong used)
            {
                if (left == 0)
                {
                    found.Add(used);
                    return;
                }
                for (int i = index; i < cards.Count; i++)
                    if (cards[i].Value <= left && (allowed & (1UL << i)) != 0) Search(i + 1, left - cards[i].Value, used | (1UL << i));
            }
            if (total > 0) Search(0, total, 0);
            return found;
        }

        /// <summary>
        /// Every way to take separate groups of <paramref name="total"/> until no complete group is left, as the cards used.
        /// Contains only 0 when there is no group at all.
        /// </summary>
        public static HashSet<ulong> CompletePicks(IReadOnlyList<Card> cards, int total, ulong allowed = ulong.MaxValue)
        {
            List<ulong> groups = Groups(cards, total, allowed);
            var results = new HashSet<ulong>();
            var visited = new HashSet<ulong>();
            void Extend(ulong used)
            {
                if (!visited.Add(used)) return;
                bool complete = true;
                foreach (ulong group in groups)
                {
                    if ((group & used) != 0) continue;
                    complete = false;
                    Extend(used | group);
                }
                if (complete) results.Add(used);
            }
            Extend(0);
            return results;
        }

        public static IEnumerable<Card> Pick(IReadOnlyList<Card> cards, ulong mask) => cards.Where((_, i) => (mask & (1UL << i)) != 0);

        /// <summary>
        /// Splits the cards into one group of <paramref name="first"/> (may be 0, giving an empty group; left out when equal to
        /// <paramref name="rest"/>) and groups of <paramref name="rest"/>. Null when they do not fit.
        /// </summary>
        public static List<IReadOnlyList<Card>> Split(IReadOnlyList<Card> cards, int first, int rest)
        {
            ulong all = cards.Count == 0 ? 0 : ulong.MaxValue >> (64 - cards.Count);
            var groups = new List<IReadOnlyList<Card>>();
            bool Fill(ulong left)
            {
                if (left == 0) return true;
                ulong lowest = left & (~left + 1);
                foreach (ulong group in Groups(cards, rest, left))
                {
                    if ((group & lowest) == 0) continue;
                    groups.Add(Pick(cards, group).ToArray());
                    if (Fill(left & ~group)) return true;
                    groups.RemoveAt(groups.Count - 1);
                }
                return false;
            }
            if (first == rest) return Fill(all) ? groups : null;
            foreach (ulong start in first == 0 ? new List<ulong> { 0 } : Groups(cards, first))
            {
                groups.Clear();
                groups.Add(start == 0 ? Array.Empty<Card>() : Pick(cards, start).ToArray());
                if (Fill(all & ~start)) return groups;
            }
            return null;
        }
    }
}
