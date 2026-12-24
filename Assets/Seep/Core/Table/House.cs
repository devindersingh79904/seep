using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;

namespace Seep.Core.Table
{
    /// <summary>An immutable house (ghar): sets that each add up to its value, and its owners.</summary>
    public sealed class House
    {
        public const int MinValue = 9;
        public const int MaxValue = 13;

        internal House(int value, IEnumerable<IReadOnlyList<Card>> sets, IEnumerable<int> owners)
        {
            Value = value;
            Sets = sets.ToArray();
            Owners = owners.ToArray();
            Cards = Sets.SelectMany(s => s).ToArray();
        }

        public int Value { get; }
        public IReadOnlyList<IReadOnlyList<Card>> Sets { get; }

        /// <summary>One seat, or two from different sides.</summary>
        public IReadOnlyList<int> Owners { get; }

        public IReadOnlyList<Card> Cards { get; }

        /// <summary>Cemented: its value is locked.</summary>
        public bool IsPakka => Sets.Count > 1;

        public int Points => Cards.Sum(c => c.Points);

        public bool IsOwnedBy(int seat) => Owners.Contains(seat);

        public static bool IsValidValue(int value) => value >= MinValue && value <= MaxValue;
    }
}
