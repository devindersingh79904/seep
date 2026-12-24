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

    /// <summary>Positions for a hand of up to 12 cards: one row when every card keeps a 48dp strip, otherwise two.</summary>
    public sealed class HandLayout
    {
        public const float CardWidth = 64;
        public const float CardHeight = 88;
        public const float MinStep = 48;
        public const float RowOffset = 62;

        private HandLayout(LayoutPoint[] positions, float width, int rows)
        {
            Positions = positions;
            Width = width;
            Rows = rows;
        }

        /// <summary>Top-left corner of each card, in hand order.</summary>
        public IReadOnlyList<LayoutPoint> Positions { get; }

        public float Width { get; }
        public int Rows { get; }

        public static HandLayout For(int count, float available)
        {
            if (count <= 0) return new HandLayout(Array.Empty<LayoutPoint>(), 0, 0);
            int rows = RowWidth(count, MinStep) <= available ? 1 : 2;
            int firstRow = rows == 1 ? count : (count + 1) / 2;
            float step = firstRow == 1 ? 0 : Math.Min(CardWidth + 4, Math.Max(MinStep, (available - CardWidth) / (firstRow - 1)));
            float width = RowWidth(firstRow, step);
            var positions = new LayoutPoint[count];
            for (int i = 0; i < count; i++)
                positions[i] = i < firstRow ? new LayoutPoint(i * step, 0) : new LayoutPoint((i - firstRow) * step, RowOffset);
            return new HandLayout(positions, width, rows);
        }

        /// <summary>Spades, hearts, diamonds, clubs; high to low inside each suit.</summary>
        public static IReadOnlyList<Card> Sort(IEnumerable<Card> hand) => hand.OrderBy(c => c.Suit).ThenByDescending(c => c.Value).ToList();

        /// <summary>High to low, and equal cards next to each other.</summary>
        public static IReadOnlyList<Card> SortByValue(IEnumerable<Card> hand) => hand.OrderByDescending(c => c.Value).ThenBy(c => c.Suit).ToList();

        private static float RowWidth(int cards, float step) => (cards - 1) * step + CardWidth;
    }
}
