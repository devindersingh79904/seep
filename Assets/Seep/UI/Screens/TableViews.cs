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
        private const long BubbleMs = 2800;

        private readonly Label _info = Ui.Text(string.Empty, "seat-info");
        private readonly VisualElement _tags = Ui.Box("seat-tags");
        private readonly Face _face = new Face();
        private readonly VisualElement _bubble;
        private readonly Icon _mute = new Icon(Glyph.Mute, "seat-mute hidden");
        private readonly Label _said = Ui.Text(string.Empty, "bubble-text");
        private readonly CardFan _fan = new CardFan();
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
            Add(_fan);
            Add(Portrait);
            Add(text);
            Add(_tags);
            Add(_mute);
            Add(_bubble);
            Add(_face);
            RegisterCallback<ClickEvent>(_ => onTap());
        }

        public Portrait Portrait { get; }

        /// <summary>Players on the left and right edge are drawn upright, so that the middle of the table stays free for the cards.</summary>
        public void StandAtSide(bool side) => EnableInClassList("seat-side", side);

        /// <param name="place">1 left, 2 above, 3 right; -1 for the viewer, whose cards are in the hand.</param>
        public void HoldFan(int place) => _fan.Open(place);

        public void Show(string info, IEnumerable<string> tags, bool turn, bool away, int cards)
        {
            _fan.Show(cards);
            _info.text = info;
            _tags.Clear();
            foreach (string tag in tags) _tags.Add(Ui.Text(tag, "seat-tag"));
            Portrait.Show(turn);
            EnableInClassList("seat-turn", turn);
            EnableInClassList("seat-away", away);
        }

        /// <summary>A small sign that the messages of this player are hidden.</summary>
        public void ShowMuted(bool muted) => _mute.EnableInClassList("hidden", !muted);

        /// <summary>A face and a message never lie over each other: the newer one replaces the older.</summary>
        public void ShowFace(TableTalk face)
        {
            HideMessage();
            _face.Show(face);
        }

        private void HideMessage()
        {
            _hide?.Pause();
            _bubble.style.display = DisplayStyle.None;
            RemoveFromClassList("seat-speaks");
        }

        public void Speak(string text)
        {
            _face.style.display = DisplayStyle.None;
            _said.text = text;
            _bubble.style.display = DisplayStyle.Flex;
            AddToClassList("seat-speaks");
            BringToFront();
            _hide?.Pause();
            _hide = schedule.Execute(HideMessage);
            _hide.ExecuteLater(BubbleMs);
        }
    }

    /// <summary>The cards a player still holds, as a fan behind the picture that opens towards the middle of the table.</summary>
    internal sealed class CardFan : VisualElement
    {
        private const float Step = 14;
        private const float Spread = 104;
        private const float Near = 15;
        private const float Tall = 28;
        private const float Wide = 19;

        private int _place = -1;
        private int _cards;

        public CardFan()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("fan");
            generateVisualContent += Draw;
        }

        public void Open(int place)
        {
            _place = place;
            MarkDirtyRepaint();
        }

        public void Show(int cards)
        {
            if (_cards == cards) return;
            _cards = cards;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_place < 0 || _cards == 0) return;
            Painter2D p = context.painter2D;
            Vector2 centre = contentRect.center;
            float towards = _place == 1 ? 0 : _place == 2 ? 90 : 180, radius = contentRect.width / 2, step = Mathf.Min(Step, Spread / _cards);
            p.lineWidth = 1;
            p.lineJoin = LineJoin.Round;
            for (int i = 0; i < _cards; i++)
            {
                float angle = (towards + (i - (_cards - 1) / 2f) * step) * Mathf.Deg2Rad;
                Vector2 along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), across = new Vector2(-along.y, along.x);
                float far = radius + Near, near = far - Tall;
                Vector2 At(float a, float b) => centre + along * a + across * b;
                p.fillColor = new Color32(0xFF, 0xFD, 0xF8, 255);
                p.strokeColor = new Color32(0x3A, 0x10, 0x1C, 255);
                p.BeginPath();
                p.MoveTo(At(near, -Wide / 2));
                p.LineTo(At(far, -Wide / 2));
                p.LineTo(At(far, Wide / 2));
                p.LineTo(At(near, Wide / 2));
                p.ClosePath();
                p.Fill();
                p.Stroke();
                p.fillColor = new Color32(0x7A, 0x1B, 0x36, 255);
                p.BeginPath();
                p.MoveTo(At(near, -Wide / 2 + 2));
                p.LineTo(At(far - 2, -Wide / 2 + 2));
                p.LineTo(At(far - 2, Wide / 2 - 2));
                p.LineTo(At(near, Wide / 2 - 2));
                p.ClosePath();
                p.Fill();
            }
        }
    }

    /// <summary>
    /// A house, lying as a real pile: its cards fanned out in groups that each make the value, a round badge with the value in the
    /// colour of the team that owns it, a lock when it is pakka, and below whose house it is.
    /// </summary>
    internal sealed class HouseView : VisualElement
    {
        private const float Tilt = 5;

        private readonly House _house;
        private readonly float _room;

        public HouseView(House house, float available, bool fourColour, int ownSide, Func<int, string> nameOf)
        {
            (_house, _room) = (house, available);
            usageHints = UsageHints.DynamicTransform;
            this.With("house table-item " + (house.IsPakka ? "house-pakka" : "house-normal"));
            (float[] places, float width) = TableLayout.House(house, available);
            style.width = Width = width;
            style.height = TableLayout.HouseHeight;
            bool own = house.Owners.Any(o => MatchSettings.SideOf(o) == ownSide);
            int i = 0;
            foreach (IReadOnlyList<Card> set in TableLayout.LastCards(house))
            {
                int inSet = 0;
                foreach (Card card in set.OrderByDescending(c => c.Value).ThenBy(c => c.Suit))
                {
                    var view = new CardView(card, fourColour, "house-card") { pickingMode = PickingMode.Ignore };
                    view.style.left = places[i++];
                    if (set.Count > 1) view.style.rotate = new Rotate(Mathf.Lerp(-Tilt, Tilt, inSet / (set.Count - 1f)));
                    inSet++;
                    Add(view);
                }
            }
            VisualElement badge = Ui.Box("house-badge " + (own ? "house-own" : "house-theirs"), Ui.Text(Card.RankText(house.Value), "house-value"));
            badge.style.left = width / 2 - 17;
            Add(badge);
            if (house.IsPakka)
            {
                VisualElement locked = Ui.Box("house-lock", new Icon(Glyph.Lock, "house-lock-icon"));
                locked.style.left = width / 2 + 14;
                Add(locked);
            }
            VisualElement owners = Ui.Box("owners");
            foreach (int owner in house.Owners)
            {
                bool ours = MatchSettings.SideOf(owner) == ownSide;
                owners.Add(Ui.Box("owner", new TeamMark(ours), Ui.Text(nameOf(owner), "owner-name")));
            }
            Add(owners);
            this.Query().ForEach(e => { if (e != this) e.pickingMode = PickingMode.Ignore; });
        }

        public float Width { get; }

        public int Value => _house.Value;

        /// <summary>Whether this drawing is still right, so that a house that did not change slides to its new place.</summary>
        public bool Shows(House house, float available) => Mathf.Approximately(available, _room) && house.Value == _house.Value && house.IsPakka == _house.IsPakka
            && house.Owners.SequenceEqual(_house.Owners) && house.Cards.SequenceEqual(_house.Cards);
    }

    /// <summary>Three small chevrons in the corner of the table between the player on turn and the next one, always clockwise.</summary>
    internal sealed class TurnMark : VisualElement
    {
        private const float Inset = 44;
        private const float Radius = 24;
        private const float Spread = 24;
        private const float Speed = 2.4f;

        private readonly bool _moves;
        private int _corner = -1;

        public TurnMark(bool moves)
        {
            _moves = moves;
            pickingMode = PickingMode.Ignore;
            AddToClassList("fill");
            generateVisualContent += Draw;
            if (moves) schedule.Execute(() => { if (_corner >= 0) MarkDirtyRepaint(); }).Every(100);
        }

        /// <param name="corner">0 at the bottom left, then clockwise; -1 for none.</param>
        public void Show(int corner)
        {
            if (_corner == corner) return;
            _corner = corner;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_corner < 0) return;
            Rect r = contentRect;
            var centre = new Vector2(_corner < 2 ? Inset : r.width - Inset, _corner % 3 == 0 ? r.height - Inset : Inset);
            Painter2D p = context.painter2D;
            p.lineWidth = 3;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            for (int i = 0; i < 3; i++)
            {
                // Clockwise on the screen is a growing angle, because y points down.
                float angle = (135 + 90 * _corner + (i - 1) * Spread) * Mathf.Deg2Rad;
                Vector2 outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), along = new Vector2(-outward.y, outward.x), at = centre + outward * Radius;
                Color color = Palette.Gold;
                color.a = _moves ? .35f + .65f * Mathf.Pow(Mathf.Max(0, Mathf.Cos(Time.realtimeSinceStartup * Speed - i * .7f)), 2) : .9f;
                p.strokeColor = color;
                p.BeginPath();
                p.MoveTo(at - along * 3 + outward * 5);
                p.LineTo(at + along * 2.5f);
                p.LineTo(at - along * 3 - outward * 5);
                p.Stroke();
            }
        }
    }
}
