using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Table;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>
    /// A player at the table: picture, name, number of cards and small labels. A message takes the place of the name for a moment,
    /// so it never covers a card. Tapping the player shows their record, mute, block and report.
    /// </summary>
    internal sealed class SeatView : VisualElement
    {
        public const float Height = 50;
        private const long BubbleMs = 2800;

        private readonly Label _info = Ui.Text(string.Empty, "seat-info");
        private readonly VisualElement _tags = Ui.Box("seat-tags");
        private readonly Face _face = new Face();
        private readonly VisualElement _bubble;
        private readonly Icon _mute = new Icon(Glyph.Mute, "seat-mute hidden");
        private readonly Label _said = Ui.Text(string.Empty, "bubble-text");
        private IVisualElementScheduledItem _hide;

        public SeatView(string name, int colour, bool ownTeam, Action onTap)
        {
            AddToClassList("seat");
            EnableInClassList("seat-own", ownTeam);
            Portrait = new Portrait(name, colour, ownTeam);
            _tags.pickingMode = PickingMode.Ignore;
            _bubble = Ui.Box("bubble " + (ownTeam ? "bubble-own" : "bubble-theirs"), Ui.Text(name, "bubble-name"), _said);
            _bubble.pickingMode = PickingMode.Ignore;
            _bubble.style.display = DisplayStyle.None;
            VisualElement text = Ui.Box("seat-text", Ui.Text(name, "seat-name"), _info);
            text.pickingMode = PickingMode.Ignore;
            Add(Portrait);
            Add(text);
            Add(_tags);
            Add(_mute);
            Add(_bubble);
            Add(_face);
            RegisterCallback<ClickEvent>(_ => onTap());
        }

        public Portrait Portrait { get; }

        public void Show(string info, IEnumerable<string> tags, bool turn, bool away)
        {
            _info.text = info;
            _tags.Clear();
            foreach (string tag in tags) _tags.Add(Ui.Text(tag, "seat-tag"));
            Portrait.Show(turn);
            EnableInClassList("seat-turn", turn);
            EnableInClassList("seat-away", away);
        }

        /// <summary>A small sign that the messages of this player are hidden.</summary>
        public void ShowMuted(bool muted) => _mute.EnableInClassList("hidden", !muted);

        public void ShowFace(TableTalk face) => _face.Show(face);

        public void Speak(string text)
        {
            _said.text = text;
            _bubble.style.display = DisplayStyle.Flex;
            AddToClassList("seat-speaks");
            if (!ClassListContains("seat-me")) BringToFront();
            _hide?.Pause();
            _hide = schedule.Execute(() =>
            {
                _bubble.style.display = DisplayStyle.None;
                RemoveFromClassList("seat-speaks");
            });
            _hide.ExecuteLater(BubbleMs);
        }
    }

    /// <summary>
    /// A house: its value, whether it is pakka, who owns it, and its cards in groups that each make the value. The groups are also
    /// written out, such as (6+4) + 10. A normal house has a dashed edge and a pakka one a double golden edge with a lock.
    /// </summary>
    internal sealed class HouseView : VisualElement
    {
        private readonly bool _pakka;

        public HouseView(House house, float available, bool fourColour, int ownSide, Func<int, string> nameOf)
        {
            usageHints = UsageHints.DynamicTransform;
            _pakka = house.IsPakka;
            this.With("house table-item " + (_pakka ? "house-pakka" : "house-normal"));
            (float[] places, float width) = TableLayout.House(house, available);
            style.width = Width = width;
            style.height = TableLayout.HouseHeight;
            VisualElement head = Ui.Box("house-head", Ui.Text(Card.RankText(house.Value), "house-value"));
            head.Add(_pakka ? (VisualElement)new Icon(Glyph.Lock, "house-lock") : Ui.Box("house-gap"));
            VisualElement owners = Ui.Box("owners");
            foreach (int owner in house.Owners) owners.Add(Ui.Text(nameOf(owner), "owner " + (MatchSettings.SideOf(owner) == ownSide ? "owner-own" : "owner-theirs")));
            head.Add(owners);
            Add(head);
            int i = 0;
            foreach (Card card in house.Sets.SelectMany(s => s.OrderByDescending(c => c.Value).ThenBy(c => c.Suit)))
            {
                var view = new CardView(card, fourColour, "house-card") { pickingMode = PickingMode.Ignore };
                view.style.left = places[i++];
                Add(view);
            }
            Add(Ui.Text(SumText.Of(house.Sets), "house-sum"));
            this.Query().ForEach(e => { if (e != this) e.pickingMode = PickingMode.Ignore; });
            generateVisualContent += DrawEdge;
        }

        public float Width { get; }

        private void DrawEdge(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            Rect r = contentRect;
            if (_pakka)
            {
                Dashes.Round(p, Shrink(r, 1.5f), 14, Palette.Gold, 2, 0);
                Dashes.Round(p, Shrink(r, 5), 11, Palette.Gold, 1, 0);
            }
            else Dashes.Round(p, Shrink(r, 1), 14, new Color(1, 1, 1, .55f), 1.5f, 5);
        }

        private static Rect Shrink(Rect r, float by) => new Rect(r.x + by, r.y + by, r.width - 2 * by, r.height - 2 * by);
    }

    /// <summary>Lines made of dashes, which the style sheet cannot draw.</summary>
    internal static class Dashes
    {
        /// <param name="dash">Length of a dash, or 0 for a full line.</param>
        public static void Round(Painter2D p, Rect r, float radius, Color color, float width, float dash)
        {
            var points = new List<Vector2>();
            void Corner(float x, float y, float from)
            {
                for (int i = 0; i <= 6; i++)
                {
                    float a = (from + i * 15) * Mathf.Deg2Rad;
                    points.Add(new Vector2(x + radius * Mathf.Cos(a), y + radius * Mathf.Sin(a)));
                }
            }
            Corner(r.xMin + radius, r.yMin + radius, 180);
            Corner(r.xMax - radius, r.yMin + radius, 270);
            Corner(r.xMax - radius, r.yMax - radius, 0);
            Corner(r.xMin + radius, r.yMax - radius, 90);
            points.Add(points[0]);
            Along(p, points, color, width, dash, 0);
        }

        public static void Along(Painter2D p, IReadOnlyList<Vector2> points, Color color, float width, float dash, float offset)
        {
            p.strokeColor = color;
            p.lineWidth = width;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            if (dash <= 0)
            {
                p.MoveTo(points[0]);
                for (int i = 1; i < points.Count; i++) p.LineTo(points[i]);
                p.Stroke();
                return;
            }
            float period = dash * 2, at = -(offset % period);
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 a = points[i - 1], b = points[i];
                float length = Vector2.Distance(a, b);
                if (length <= 0) continue;
                for (float start = at; start < length; start += period)
                {
                    float from = Mathf.Max(0, start), to = Mathf.Min(length, start + dash);
                    if (to <= from) continue;
                    p.MoveTo(Vector2.Lerp(a, b, from / length));
                    p.LineTo(Vector2.Lerp(a, b, to / length));
                }
                at = Mathf.Repeat(at - length, period) - period;
            }
            p.Stroke();
        }
    }

    /// <summary>A curved arrow from the player on turn to the next one, always clockwise. It runs along slowly.</summary>
    internal sealed class TurnArrow : VisualElement
    {
        private const float Speed = 16;
        private const int Steps = 26;

        private readonly bool _moves;
        private Vector2 _from;
        private Vector2 _bend;
        private Vector2 _to;
        private bool _shown;

        public TurnArrow(bool moves)
        {
            _moves = moves;
            pickingMode = PickingMode.Ignore;
            AddToClassList("fill");
            generateVisualContent += Draw;
            if (moves) schedule.Execute(() => { if (_shown) MarkDirtyRepaint(); }).Every(50);
        }

        public void Show(Vector2 from, Vector2 bend, Vector2 to)
        {
            (_from, _bend, _to, _shown) = (from, bend, to, true);
            MarkDirtyRepaint();
        }

        public void Hide()
        {
            _shown = false;
            MarkDirtyRepaint();
        }

        private Vector2 At(float t) => (1 - t) * (1 - t) * _from + 2 * (1 - t) * t * _bend + t * t * _to;

        private void Draw(MeshGenerationContext context)
        {
            if (!_shown) return;
            Painter2D p = context.painter2D;
            Color color = Palette.Gold;
            color.a = .8f;
            Dashes.Along(p, Enumerable.Range(0, Steps + 1).Select(i => At(i / (float)Steps)).ToList(), color, 2.5f, 7, _moves ? -Time.realtimeSinceStartup * Speed % 14 + 14 : 0);
            Vector2 along = (_to - At(.9f)).normalized, across = new Vector2(-along.y, along.x);
            p.BeginPath();
            p.MoveTo(_to - along * 9 + across * 6);
            p.LineTo(_to);
            p.LineTo(_to - along * 9 - across * 6);
            p.Stroke();
        }
    }
}
