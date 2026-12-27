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
    /// Positions for a hand of up to 12 large cards in two rows. The front row covers the lower part of the back row, so the rank
    /// and suit of every card stay visible and can be touched. On a wide screen all twelve lie in one row. The card size and the
    /// distance between cards depend only on the room there is, so both stay the same during a whole deal.
    /// </summary>
    public sealed class HandLayout
    {
        /// <summary>The size every card is drawn at before it is scaled.</summary>
        public const float CardWidth = 64;
        public const float CardHeight = 88;

        public const int MaxCards = 12;

        /// <summary>The part of a card that no other card may cover, wide and high enough for a finger.</summary>
        public const float Visible = 48;

        /// <summary>A card is a little wider than the distance to the next one.</summary>
        private const float Overlap = 1.2f;
        private const float Gap = 5;
        private const float MaxWidth = 80;
        private const float MaxWidthOneRow = 72;
        private const float MaxWidthLow = 60;

        /// <summary>The share of a card in the back row that is seen above the front row.</summary>
        private const float BackShare = 0.54f;

        private HandLayout(LayoutPoint[] positions, float scale, int rows, float height)
        {
            Positions = positions;
            Scale = scale;
            Rows = rows;
            Height = height;
        }

        /// <summary>Top-left corner of each card, the back row first.</summary>
        public IReadOnlyList<LayoutPoint> Positions { get; }

        /// <summary>Of a card of <see cref="CardWidth"/> by <see cref="CardHeight"/>.</summary>
        public float Scale { get; }

        public int Rows { get; }

        /// <summary>The room a full hand needs, also when only a few cards are left.</summary>
        public float Height { get; }

        /// <summary>How many cards of a new hand lie in the back row.</summary>
        public static int BackRow(int count, float available, bool low = false) => IsOneRow(available, low) || count <= MaxCards / 2 ? 0 : count / 2;

        public static HandLayout For(int count, float available, bool low = false) => For(BackRow(count, available, low), count, available, low);

        /// <param name="back">Cards in the back row. While cards are played every card stays in its row.</param>
        /// <param name="low">A screen held sideways has no height for two rows, so the cards get a little narrower instead.</param>
        public static HandLayout For(int back, int count, float available, bool low)
        {
            bool one = IsOneRow(available, low);
            int perRow = one ? MaxCards : MaxCards / 2;
            float width = Math.Min(low ? MaxWidthLow : one ? MaxWidthOneRow : MaxWidth, Overlap * available / (perRow - 1 + Overlap));
            float step = Math.Min(width + Gap, (available - width) / (perRow - 1)), scale = width / CardWidth, height = CardHeight * scale;
            float front = one ? 0 : Math.Max(Visible, height * BackShare);
            var positions = new LayoutPoint[count];
            for (int i = 0; i < count; i++)
            {
                bool behind = i < back;
                int inRow = behind ? back : count - back, column = behind ? i : i - back;
                float left = (available - width - (inRow - 1) * step) / 2;
                positions[i] = new LayoutPoint(left + column * step, behind ? 0 : front);
            }
            return new HandLayout(positions, scale, count == 0 ? 0 : back > 0 && back < count ? 2 : 1, front + height);
        }

        private static bool IsOneRow(float available, bool low) => low || available >= Visible * (MaxCards - 1 + Overlap);

        /// <summary>Spades, hearts, diamonds, clubs; high to low inside each suit.</summary>
        public static IReadOnlyList<Card> Sort(IEnumerable<Card> hand) => hand.OrderBy(c => c.Suit).ThenByDescending(c => c.Value).ToList();

        /// <summary>High to low, and equal cards next to each other.</summary>
        public static IReadOnlyList<Card> SortByValue(IEnumerable<Card> hand) => hand.OrderByDescending(c => c.Value).ThenBy(c => c.Suit).ToList();
    }
}
