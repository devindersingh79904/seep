using System.Collections.Generic;
using Seep.Core.Cards;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI
{
    /// <summary>A suit symbol drawn as vector shapes, so it never depends on a font glyph.</summary>
    internal sealed class SuitIcon : VisualElement
    {
        private readonly Suit _suit;
        private readonly Color _color;

        public SuitIcon(Suit suit, Color color, string classes)
        {
            _suit = suit;
            _color = color;
            pickingMode = PickingMode.Ignore;
            this.With(classes);
            generateVisualContent += Draw;
        }

        public static Color ColorOf(Suit suit, bool fourColour)
        {
            switch (suit)
            {
                case Suit.Hearts: return new Color32(0xB9, 0x1C, 0x1C, 255);
                case Suit.Diamonds: return fourColour ? new Color32(0x1D, 0x4E, 0xD8, 255) : new Color32(0xB9, 0x1C, 0x1C, 255);
                case Suit.Clubs when fourColour: return new Color32(0x16, 0x65, 0x34, 255);
                default: return new Color32(0x11, 0x18, 0x27, 255);
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect r = contentRect;
            Paint(context.painter2D, _suit, _color, r.center, Mathf.Min(r.width, r.height));
        }

        /// <param name="turned">Upside down, as on the lower half of a real card.</param>
        public static void Paint(Painter2D p, Suit suit, Color color, Vector2 centre, float size, bool turned = false)
        {
            if (size <= 0) return;
            float way = turned ? -size : size;
            Vector2 P(float x, float y) => new Vector2(centre.x + (x - 0.5f) * way, centre.y + (y - 0.5f) * way);
            p.fillColor = color;
            p.BeginPath();
            switch (suit)
            {
                case Suit.Hearts:
                    p.MoveTo(P(.5f, .93f));
                    p.BezierCurveTo(P(.2f, .7f), P(.03f, .5f), P(.03f, .3f));
                    p.BezierCurveTo(P(.03f, .05f), P(.37f, 0), P(.5f, .26f));
                    p.BezierCurveTo(P(.63f, 0), P(.97f, .05f), P(.97f, .3f));
                    p.BezierCurveTo(P(.97f, .5f), P(.8f, .7f), P(.5f, .93f));
                    break;
                case Suit.Diamonds:
                    p.MoveTo(P(.5f, .03f));
                    p.LineTo(P(.88f, .5f));
                    p.LineTo(P(.5f, .97f));
                    p.LineTo(P(.12f, .5f));
                    break;
                case Suit.Spades:
                    p.MoveTo(P(.5f, .04f));
                    p.BezierCurveTo(P(.8f, .28f), P(.97f, .44f), P(.97f, .62f));
                    p.BezierCurveTo(P(.97f, .85f), P(.65f, .88f), P(.54f, .68f));
                    p.LineTo(P(.66f, .96f));
                    p.LineTo(P(.34f, .96f));
                    p.LineTo(P(.46f, .68f));
                    p.BezierCurveTo(P(.35f, .88f), P(.03f, .85f), P(.03f, .62f));
                    p.BezierCurveTo(P(.03f, .44f), P(.2f, .28f), P(.5f, .04f));
                    break;
                case Suit.Clubs:
                    foreach (Vector2 c in new[] { new Vector2(.5f, .27f), new Vector2(.25f, .58f), new Vector2(.75f, .58f) })
                    {
                        p.BeginPath();
                        p.Arc(P(c.x, c.y), size * .225f, 0, 360);
                        p.Fill();
                    }
                    p.BeginPath();
                    p.MoveTo(P(.5f, .35f));
                    p.LineTo(P(.66f, .96f));
                    p.LineTo(P(.34f, .96f));
                    break;
            }
            p.ClosePath();
            p.Fill();
        }
    }

    /// <summary>
    /// A card as it is printed: a large rank and suit in the top-left corner, the part that stays visible in an overlapped hand, the
    /// right number of pips, or the figure of a jack, queen or king. It throws a soft shadow, a longer one while it is lifted.
    /// </summary>
    internal sealed class CardView : VisualElement
    {
        private const float Radius = 8;
        private const int CornerSteps = 5;
        private const float RestTilt = 0.6f;

        /// <summary>Loaded once, so that no card is late when it is dealt.</summary>
        private static readonly Dictionary<Card, Texture2D> Figures = new Dictionary<Card, Texture2D>();

        /// <summary>Where the pips stand in the room beside the corner. Those below the middle are upside down.</summary>
        private static readonly Vector2[][] Pips =
        {
            new[] { At(1, 3) },
            new[] { At(1, 0), At(1, 6) },
            new[] { At(1, 0), At(1, 3), At(1, 6) },
            new[] { At(0, 0), At(2, 0), At(0, 6), At(2, 6) },
            new[] { At(0, 0), At(2, 0), At(1, 3), At(0, 6), At(2, 6) },
            new[] { At(0, 0), At(2, 0), At(0, 3), At(2, 3), At(0, 6), At(2, 6) },
            new[] { At(0, 0), At(2, 0), At(1, 1.5f), At(0, 3), At(2, 3), At(0, 6), At(2, 6) },
            new[] { At(0, 0), At(2, 0), At(1, 1.5f), At(0, 3), At(2, 3), At(1, 4.5f), At(0, 6), At(2, 6) },
            new[] { At(0, 0), At(2, 0), At(0, 2), At(2, 2), At(1, 3), At(0, 4), At(2, 4), At(0, 6), At(2, 6) },
            new[] { At(0, 0), At(2, 0), At(1, 1), At(0, 2), At(2, 2), At(0, 4), At(2, 4), At(1, 5), At(0, 6), At(2, 6) },
        };

        private readonly Color _color;
        private bool _lifted;

        public CardView(Card card, bool fourColour, string classes)
        {
            Card = card;
            usageHints = UsageHints.DynamicTransform;
            this.With("card " + classes);
            _color = SuitIcon.ColorOf(card.Suit, fourColour);
            VisualElement face = Ui.Box("card-face");
            if (card.Rank >= Rank.Jack)
            {
                AddToClassList("card-picture");
                VisualElement figure = Ui.Box("card-figure");
                figure.style.backgroundImage = new StyleBackground(FigureOf(card));
                face.Add(figure);
            }
            VisualElement print = Ui.Box("card-print");
            print.generateVisualContent += DrawPrint;
            face.Add(print);
            Label rank = Ui.Text(card.RankLabel, "card-rank");
            rank.style.color = _color;
            face.Add(Ui.Box("corner", rank, new SuitIcon(card.Suit, _color, "corner-suit")));
            Add(face);
            this.Query().ForEach(e => { if (e != this) e.pickingMode = PickingMode.Ignore; });
            generateVisualContent += DrawShadow;
        }

        public Card Card { get; }

        /// <summary>Degrees, turned about the middle. A card on the table never lies quite straight.</summary>
        public float Tilt { get; set; }

        /// <summary>Held above the table: the shadow falls further away.</summary>
        public bool Lifted
        {
            get => _lifted;
            set
            {
                if (_lifted == value) return;
                _lifted = value;
                MarkDirtyRepaint();
            }
        }

        /// <summary>Always the same for a card, so it does not turn when the table changes.</summary>
        public static float TiltOf(Card card) => (((int)card.Rank * 5 + (int)card.Suit * 3) % 7 - 3) * RestTilt;

        public static void LoadFigures()
        {
            foreach (Suit suit in new[] { Suit.Spades, Suit.Hearts, Suit.Diamonds, Suit.Clubs })
                foreach (Rank rank in new[] { Rank.Jack, Rank.Queen, Rank.King }) FigureOf(new Card(suit, rank));
        }

        private static Texture2D FigureOf(Card card)
        {
            if (Figures.TryGetValue(card, out Texture2D figure) && figure != null) return figure;
            return Figures[card] = Resources.Load<Texture2D>("Cards/" + "JQK"[card.Rank - Rank.Jack] + "SHDC"[(int)card.Suit]);
        }

        private static Vector2 At(float column, float row) => new Vector2(column / 2, row / 6);

        private void DrawPrint(MeshGenerationContext context)
        {
            Rect r = context.visualElement.contentRect;
            if (r.width <= 0) return;
            Painter2D p = context.painter2D;
            bool small = r.width < 56;
            float corner = small ? 21 : 27, below = small ? 34 : 42;
            if (Card.Rank >= Rank.Jack)
            {
                // A thin line around the figure, with the corner left out, as printed cards have it.
                float left = r.width * 0.17f, right = r.width * 0.96f, top = r.height * 0.045f, bottom = r.height * 0.955f, pip = small ? 9 : 12;
                p.strokeColor = new Color32(0x23, 0x35, 0x7F, 190);
                p.lineWidth = small ? 0.6f : 0.8f;
                p.BeginPath();
                p.MoveTo(new Vector2(corner, top));
                foreach (Vector2 to in new[] { new Vector2(right, top), new Vector2(right, bottom), new Vector2(left, bottom), new Vector2(left, below), new Vector2(corner, below) }) p.LineTo(to);
                p.ClosePath();
                p.Stroke();
                float inset = pip / 2 + 2;
                if (Card.Rank == Rank.King) SuitIcon.Paint(p, Card.Suit, _color, new Vector2(right - inset, bottom - inset), pip, true);
                else
                {
                    SuitIcon.Paint(p, Card.Suit, _color, new Vector2(right - inset, top + inset), pip);
                    SuitIcon.Paint(p, Card.Suit, _color, new Vector2(left + inset, bottom - inset), pip, true);
                }
                return;
            }
            Vector2[] pips = Pips[(int)Card.Rank - 1];
            float size = pips.Length == 1 ? r.width * 0.5f : r.width * (pips.Length > 8 ? 0.2f : 0.225f), edge = size / 2 + r.width * (small ? 0.085f : 0.055f);
            var room = Rect.MinMaxRect(corner - (Card.Rank == Rank.Ten ? 1 : 3) + size / 2, edge, r.width - edge, r.height - edge);
            if (pips.Length == 1) room = new Rect(r.width * 0.6f, r.height * 0.6f, 0, 0);
            foreach (Vector2 at in pips) SuitIcon.Paint(p, Card.Suit, _color, room.min + Vector2.Scale(at, room.size), size, at.y > 0.5f);
        }

        /// <summary>Only the part outside the card is drawn, fading out, so the paper itself stays clean.</summary>
        private void DrawShadow(MeshGenerationContext context)
        {
            float width = layout.width, height = layout.height;
            if (float.IsNaN(width) || width <= 0) return;
            float spread = _lifted ? 17 : 5, down = _lifted ? 13 : 2.5f;
            var dark = new Color32(0, 10, 14, (byte)(_lifted ? 120 : 85));
            var clear = new Color32(0, 10, 14, 0);
            const int around = 4 * (CornerSteps + 1);
            MeshWriteData mesh = context.Allocate(around * 2, around * 6);
            for (int i = 0; i < around; i++)
            {
                int corner = i / (CornerSteps + 1);
                float angle = (180 + corner * 90 + i % (CornerSteps + 1) * 90f / CornerSteps) * Mathf.Deg2Rad;
                var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var centre = new Vector2(corner == 0 || corner == 3 ? Radius : width - Radius, corner < 2 ? Radius : height - Radius);
                Vector2 inner = centre + way * Radius, outer = centre + way * (Radius + spread) + new Vector2(0, down);
                mesh.SetNextVertex(new Vertex { position = new Vector3(inner.x, inner.y, Vertex.nearZ), tint = dark });
                mesh.SetNextVertex(new Vertex { position = new Vector3(outer.x, outer.y, Vertex.nearZ), tint = clear });
            }
            for (int i = 0; i < around; i++)
            {
                int next = (i + 1) % around;
                foreach (int index in new[] { i * 2 + 1, next * 2 + 1, i * 2, next * 2 + 1, next * 2, i * 2 }) mesh.SetNextIndex((ushort)index);
            }
        }
    }
}
