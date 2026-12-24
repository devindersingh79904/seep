using System.Collections.Generic;
using System.Linq;
using Seep.Core.Session;
using Seep.Core.Table;
using UnityEngine;

namespace Seep.UI.Screens
{
    /// <summary>
    /// Places houses and loose cards in the free part of the table: houses first, then loose cards in centred rows. Everything
    /// shrinks together until it fits, so nothing ever scrolls or overlaps.
    /// </summary>
    internal sealed class TableLayout
    {
        public const float HouseHeight = 118;
        private const float HouseMinWidth = 104;
        private const float HousePadding = 8;
        private const float Gap = 8;
        private const float Smallest = 0.4f;

        public const float HouseCardWidth = 52;
        private const float WidestStep = 34;
        private const float NarrowestStep = 17;

        private TableLayout(float scale, Vector2[] houses, Vector2[] loose)
        {
            Scale = scale;
            Houses = houses;
            Loose = loose;
        }

        public float Scale { get; }

        /// <summary>Top-left corners, in the order of the table state.</summary>
        public IReadOnlyList<Vector2> Houses { get; }

        public IReadOnlyList<Vector2> Loose { get; }

        /// <summary>How far each card of a house is moved from the one before it.</summary>
        public static float HouseStep(int cards, float available) =>
            cards <= 1 ? 0 : Mathf.Clamp((available - 2 * HousePadding - HouseCardWidth) / (cards - 1), 8, cards > 4 ? NarrowestStep : WidestStep);

        public static float HouseWidth(int cards, float available) =>
            Mathf.Max(HouseMinWidth, 2 * HousePadding + HouseCardWidth + (cards - 1) * HouseStep(cards, available));

        public static TableLayout For(TableState table, Rect area)
        {
            for (float scale = 1; ; scale -= 0.04f)
            {
                float width = area.width / scale;
                var houses = Rows(table.Houses.Select(h => new Vector2(HouseWidth(h.Cards.Count, width), HouseHeight)), width);
                var loose = Rows(table.Loose.Select(_ => new Vector2(HandLayout.CardWidth, HandLayout.CardHeight)), width);
                float height = houses.height + loose.height + (houses.height > 0 && loose.height > 0 ? Gap : 0);
                if (height * scale > area.height && scale > Smallest) continue;
                float top = Mathf.Max(0, (area.height / scale - height) / 2);
                float looseTop = top + height - loose.height;
                Vector2 Place(Vector2 p, float offset) => area.position + new Vector2(p.x, p.y + offset) * scale;
                return new TableLayout(scale, houses.places.Select(p => Place(p, top)).ToArray(), loose.places.Select(p => Place(p, looseTop)).ToArray());
            }
        }

        private static (List<Vector2> places, float height) Rows(IEnumerable<Vector2> sizes, float width)
        {
            var places = new List<Vector2>();
            var row = new List<Vector2>();
            float height = 0;
            void EndRow()
            {
                if (row.Count == 0) return;
                float x = (width - row.Sum(s => s.x) - Gap * (row.Count - 1)) / 2;
                float top = height > 0 ? height + Gap : 0;
                foreach (Vector2 size in row)
                {
                    places.Add(new Vector2(x, top));
                    x += size.x + Gap;
                }
                height = top + row[0].y;
                row.Clear();
            }
            foreach (Vector2 size in sizes)
            {
                if (row.Sum(s => s.x + Gap) + size.x > width) EndRow();
                row.Add(size);
            }
            EndRow();
            return (places, height);
        }
    }
}
