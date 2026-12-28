using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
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
        public const float HouseHeight = 108;
        public const float HouseCardWidth = 52;
        private const float HouseMinWidth = 104;
        private const float HousePadding = 9;
        private const float Gap = 8;
        private const int MostCards = 4;
        private const float Smallest = 0.3f;

        /// <summary>On a tall phone the cards on the table are larger than in the drawing.</summary>
        private const float Largest = 1.24f;

        /// <summary>From one card to the next inside a group, and from a group to the next.</summary>
        private const float InGroup = 24;
        private const float NextGroup = HouseCardWidth + 6;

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

        /// <summary>
        /// What is drawn of a house: the last cards that make its value, at most four. The badge says the rest, and a tap on the house
        /// lists every card.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<Card>> LastCards(House house)
        {
            var shown = new List<IReadOnlyList<Card>>();
            int count = 0;
            foreach (IReadOnlyList<Card> set in house.Sets.Reverse())
            {
                if (count > 0 && count + set.Count > MostCards) break;
                shown.Insert(0, set.Skip(set.Count - MostCards).ToList());
                count += set.Count;
            }
            return shown;
        }

        /// <summary>The left edge of every card of a house that is drawn, group by group. Groups stay apart, also when the house has to be squeezed.</summary>
        public static (float[] cards, float width) House(House house, float available)
        {
            var at = new List<float>();
            float x = 0;
            foreach (IReadOnlyList<Card> set in LastCards(house))
            {
                for (int i = 0; i < set.Count; i++) at.Add(x + i * InGroup);
                x += (set.Count - 1) * InGroup + NextGroup;
            }
            float last = at[at.Count - 1], room = available - 2 * HousePadding - HouseCardWidth;
            float squeeze = last > room ? Mathf.Max(0.1f, room / last) : 1;
            float width = Mathf.Max(Mathf.Min(HouseMinWidth, available), 2 * HousePadding + HouseCardWidth + last * squeeze);
            float left = HousePadding + (width - 2 * HousePadding - HouseCardWidth - last * squeeze) / 2;
            return (at.Select(a => left + a * squeeze).ToArray(), width);
        }

        public static TableLayout For(TableState table, Rect area)
        {
            for (float scale = Largest; ; scale -= 0.04f)
            {
                float width = area.width / scale;
                var houses = Rows(table.Houses.Select(h => new Vector2(House(h, width).width, HouseHeight)), width);
                var loose = Rows(table.Loose.Select(_ => new Vector2(HandLayout.CardWidth, HandLayout.CardHeight)), width);
                float height = houses.height + loose.height + (houses.height > 0 && loose.height > 0 ? Gap : 0);
                if (height * scale > area.height)
                {
                    // A low table: the loose cards stand beside the houses.
                    var all = Rows(table.Houses.Select(h => new Vector2(House(h, width).width, HouseHeight)).Concat(table.Loose.Select(_ => new Vector2(HandLayout.CardWidth, HandLayout.CardHeight))), width);
                    if (all.height * scale <= area.height)
                    {
                        float from = (area.height / scale - all.height) / 2;
                        Vector2[] at = all.places.Select(p => area.position + new Vector2(p.x, p.y + from) * scale).ToArray();
                        return new TableLayout(scale, at.Take(table.Houses.Count).ToArray(), at.Skip(table.Houses.Count).ToArray());
                    }
                    if (scale > Smallest) continue;
                }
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
                float tallest = row.Max(s => s.y);
                foreach (Vector2 size in row)
                {
                    places.Add(new Vector2(x, top + (tallest - size.y) / 2));
                    x += size.x + Gap;
                }
                height = top + tallest;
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
