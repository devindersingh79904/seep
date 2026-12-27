using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;

namespace Seep.Core.Session
{
    /// <summary>A point in dp. X grows right and Y grows down.</summary>
    public readonly struct LayoutPoint
    {
        public LayoutPoint(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; }
        public float Y { get; }
    }

    /// <summary>
    /// Positions for a hand of up to 12 cards. Cards never cover each other: up to six lie in one row, more in two, and on a wide
    /// screen all twelve in one. The card size depends only on the room there is, so it stays the same during a whole deal.
    /// </summary>
    public sealed class HandLayout
    {
        /// <summary>The size every card is drawn at before it is scaled.</summary>
        public const float CardWidth = 64;
        public const float CardHeight = 88;

        public const int MaxCards = 12;
        public const float Gap = 4;
        private const float MinWidth = 48;
        private const float MaxWidth = 64;

        private HandLayout(LayoutPoint[] positions, float scale, int rows, float height)
        {
            Positions = positions;
            Scale = scale;
            Rows = rows;
            Height = height;
        }

        /// <summary>Top-left corner of each card, in hand order.</summary>
        public IReadOnlyList<LayoutPoint> Positions { get; }

        /// <summary>Of a card of <see cref="CardWidth"/> by <see cref="CardHeight"/>.</summary>
        public float Scale { get; }

        public int Rows { get; }

        /// <summary>The room a full hand needs, also when only a few cards are left.</summary>
        public float Height { get; }

        /// <param name="low">A screen held sideways has no height for two rows, so the cards get a little narrower instead.</param>
        public static HandLayout For(int count, float available, bool low = false)
        {
            bool wide = low || available >= MaxCards * (MinWidth + Gap) - Gap;
            int perRow = wide ? MaxCards : MaxCards / 2;
            float width = Math.Min(MaxWidth, (available - (perRow - 1) * Gap) / perRow), scale = width / CardWidth, height = CardHeight * scale;
            float full = wide ? height : 2 * height + Gap;
            int rows = count == 0 ? 0 : count <= perRow ? 1 : 2;
            int first = rows == 2 ? (count + 1) / 2 : count;
            float top = rows == 1 ? (full - height) / 2 : 0;
            var positions = new LayoutPoint[count];
            for (int i = 0; i < count; i++)
            {
                bool second = i >= first;
                int inRow = second ? count - first : first, column = second ? i - first : i;
                float left = (available - inRow * width - (inRow - 1) * Gap) / 2;
                positions[i] = new LayoutPoint(left + column * (width + Gap), top + (second ? height + Gap : 0));
            }
            return new HandLayout(positions, scale, rows, full);
        }

        /// <summary>Spades, hearts, diamonds, clubs; high to low inside each suit.</summary>
        public static IReadOnlyList<Card> Sort(IEnumerable<Card> hand) => hand.OrderBy(c => c.Suit).ThenByDescending(c => c.Value).ToList();

        /// <summary>High to low, and equal cards next to each other.</summary>
        public static IReadOnlyList<Card> SortByValue(IEnumerable<Card> hand) => hand.OrderByDescending(c => c.Value).ThenBy(c => c.Suit).ToList();
    }
}
