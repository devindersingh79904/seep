using System.Collections.Generic;
using System.Linq;
using Seep.Core.Randomness;

namespace Seep.Core.Cards
{
    public static class Deck
    {
        public const int Size = 52;

        public static IReadOnlyList<Card> All { get; } =
            (from suit in Enumerable.Range(0, 4) from value in Enumerable.Range(1, 13) select new Card((Suit)suit, (Rank)value)).ToArray();

        /// <summary>Fisher-Yates: every order is equally likely.</summary>
        public static Card[] Shuffled(IRandomSource rng)
        {
            Card[] cards = All.ToArray();
            for (int i = cards.Length - 1; i > 0; i--)
            {
                int j = rng.NextNonNegativeBelow(i + 1);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }
            return cards;
        }

        public static bool IsComplete(IReadOnlyCollection<Card> cards) => cards.Count == Size && cards.Distinct().Count() == Size;
    }
}
