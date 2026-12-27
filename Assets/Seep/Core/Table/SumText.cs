using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;

namespace Seep.Core.Table
{
    /// <summary>Writes groups of cards the way players say them: "(6+4) + 10", never "6+4+10" for a house of 10.</summary>
    public static class SumText
    {
        public static string Of(IReadOnlyList<IReadOnlyList<Card>> sets, Func<Card, string> name = null)
        {
            name ??= card => card.RankLabel;
            string Join(IReadOnlyList<Card> set, string plus) => string.Join(plus, set.OrderByDescending(c => c.Value).ThenBy(c => c.Suit).Select(name));
            return sets.Count == 1 ? Join(sets[0], " + ") : string.Join(" + ", sets.Select(s => s.Count == 1 ? name(s[0]) : "(" + Join(s, "+") + ")"));
        }
    }
}
