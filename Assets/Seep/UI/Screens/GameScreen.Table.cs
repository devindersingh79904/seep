using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Seep.Audio;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Session;
using Seep.Core.Table;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>
    /// Drawing the table. Everything has its own place that nothing else may use: the score line, the players along the top edge,
    /// the cards in the middle, one bar that says whose turn it is and answers the player, and the hand.
    /// </summary>
    internal partial class GameScreen
    {
        private const float TagRoom = 10;
        private const float SideDrop = 7;
        private const float ArrowRoom = 14;
        private const float Edge = 8;
        private const float HandMargin = 8;
        private const float ChosenLift = 4;
        private const float SeatScale = 0.4f;
        private const float WideRatio = 1.15f;
        private const float GlideMs = 170;

        private readonly Dictionary<Card, CardView> _loose = new Dictionary<Card, CardView>();
        private readonly Dictionary<int, HouseView> _houses = new Dictionary<int, HouseView>();
        private readonly List<CardView> _handViews = new List<CardView>();

        private VisualElement _screen;
        private VisualElement _middle;
        private VisualElement _side;
        private VisualElement _top;
        private VisualElement _bar;
        private VisualElement _score;
        private VisualElement _table;
        private VisualElement _items;
        private VisualElement _air;
        private VisualElement _turnBar;
        private VisualElement _buttons;
        private VisualElement _cover;
        private VisualElement _hand;
        private VisualElement _pile;
        private TurnArrow _arrow;
        private Label _title;
        private Label _next;
        private HandLayout _handLayout = HandLayout.For(0, 344);
        private string _action;
        private bool _wide;
        private bool _lost;

        // ---- Building ----

        public override VisualElement Build()
        {
            _title = Ui.Text(string.Empty, "turn-title");
            _title.RegisterCallback<GeometryChangedEvent>(_ => FitTitle());
            _title.RegisterValueChangedCallback(_ => _title.schedule.Execute(FitTitle));
            _next = Ui.Text(string.Empty, "turn-next");
            _score = Ui.Box("score-place");
            _items = Ui.Box("fill");
            _air = Ui.Box("fill");
            _items.pickingMode = _air.pickingMode = PickingMode.Ignore;
            _arrow = new TurnArrow(!Settings.ReduceMotion);
            _table = Ui.Box("table", NewFelt(), _arrow, _items, _air);
            _table.RegisterCallback<GeometryChangedEvent>(_ => PlaceEverything());
            _turnBar = Ui.Box("turn-bar");
            _hand = Ui.Box("hand");
            _hand.RegisterCallback<GeometryChangedEvent>(e => { if (!Mathf.Approximately(e.oldRect.width, e.newRect.width)) PlaceHand(); });
            _bar = Ui.Box("game-bar");
            _top = TopPanel() ?? Ui.Box("hidden");
            _side = Ui.Box("game-side");
            _middle = Ui.Box("game-middle");
            _screen = Ui.Box("screen game", _middle, _hand);
            Arrange();
            _screen.RegisterCallback<GeometryChangedEvent>(_ => Arrange());
            BuildSeats();
            FillBar();
            ShowState();
            if (_remote != null) App.Online.Said += OnSaid;
            _loop = App.StartCoroutine(Loop());
            return _screen;
        }

        private Felt NewFelt() => new Felt(Settings.Theme, Settings.Look == Core.Profile.Look.Light);

        /// <summary>Upright, everything lies below each other. Sideways, the score and the turn bar move beside the table.</summary>
        private void Arrange()
        {
            Rect size = App.Root.layout;
            bool wide = size.width > size.height * WideRatio;
            if (wide == _wide && _table.parent != null) return;
            _wide = wide;
            _screen.EnableInClassList("wide", wide);
            foreach (VisualElement part in new[] { _side, _bar, _top, _table, _turnBar }) part.RemoveFromHierarchy();
            if (wide)
            {
                foreach (VisualElement part in new[] { _bar, _top, _turnBar }) _side.Add(part);
                _middle.Add(_side);
                _middle.Add(_table);
            }
            else foreach (VisualElement part in new[] { _bar, _top, _table, _turnBar }) _middle.Add(part);
            // The messages have another shape in the other direction.
            CloseTalk();
        }

        private void FillBar()
        {
            _bar.Clear();
            Button menu = Ui.IconButton(Glyph.Menu, string.Empty, "btn-quiet", OnBack), talk = Ui.IconButton(Glyph.Talk, string.Empty, "btn-quiet", ToggleTalk);
            (menu.name, talk.name) = ("menu", "talk");
            _bar.Add(menu);
            _bar.Add(_score);
            _bar.Add(talk);
        }

        private void BuildSeats()
        {
            for (int i = 0; i < _seats.Length; i++)
            {
                int seat = i;
                _seats[i]?.RemoveFromHierarchy();
                _seats[i] = new SeatView(_game.Seats[i].Name, ColourOf(i), MatchSettings.SideOf(i) == OwnSide, () => ShowPlayer(seat));
                if (i != _viewer) _table.Add(_seats[i]);
            }
            _seats[_viewer].AddToClassList("seat-me");
            _pile = Ui.Box("pile", new CardBack("pile-card"), new CardBack("pile-card pile-top"));
            _pile.name = "pile";
            Button hint = Ui.IconButton(Glyph.Bulb, string.Empty, "btn-round hint", ShowHint), sort = Ui.IconButton(Glyph.Sort, string.Empty, "btn-round sort", ToggleSort);
            hint.name = "hint";
            hint.EnableInClassList("hidden", !Settings.Hints || !IsRealMatch);
            _buttons = Ui.Box("turn-buttons", hint, sort);
            _cover = Ui.Box("cover");
            _turnBar.Clear();
            _turnBar.Add(Ui.Box("turn-text", _title, _next));
            _turnBar.Add(_buttons);
            _turnBar.Add(_pile);
            _turnBar.Add(_seats[_viewer]);
            _turnBar.Add(_cover);
            RefreshCover();
        }

        /// <summary>After the menu, where the language and every look may have changed.</summary>
        private void Rebuild()
        {
            _table.Q<Felt>().RemoveFromHierarchy();
            _table.Insert(0, NewFelt());
            foreach (CardView view in _loose.Values.Concat(_handViews)) view.RemoveFromHierarchy();
            _loose.Clear();
            _handViews.Clear();
            FillBar();
            BuildSeats();
            PlaceEverything();
            if (IsBusy) return;
            ShowState();
            if (_game.Phase == SessionPhase.HumanTurn && _game.State.Phase == MatchPhase.Bidding) ShowBidding();
        }

        private int ColourOf(int seat) => _remote != null ? _remote.Players[seat].Avatar : seat == _viewer0 && !_game.IsPassAndPlay ? App.Data.Profile.Avatar : seat + 1;

        // ---- Showing the state ----

        /// <summary>Shows everything as it stands, without animation.</summary>
        private void ShowState()
        {
            TableSnapshot s = _game.State;
            (_counts, _points, _seeps, _bid, _turn) = (s.HandCounts.ToArray(), s.Points, s.Seeps.ToArray(), s.Bid, s.CurrentSeat);
            ShowTable(s.Table);
            if (s.Phase == MatchPhase.Bidding) ShowFaceDown();
            RefreshHand();
            RefreshScore();
            RefreshSeats();
            RefreshStatus();
        }

        /// <summary>One line with places of a fixed width, so nothing moves when the points change. A tap shows the details.</summary>
        private void RefreshScore()
        {
            Button pill = _score.Q<Button>("score");
            if (pill == null)
            {
                pill = Ui.Button(string.Empty, "score", ShowScoreDetails);
                pill.name = "score";
                VisualElement Half(bool own) => Ui.Box("score-half " + (own ? "score-own" : "score-theirs"), new TeamMark(own), Ui.Text(string.Empty, "score-name"), Ui.Text(string.Empty, "score-points"));
                pill.Add(Half(true));
                pill.Add(Ui.Text(string.Empty, "score-bid"));
                pill.Add(Half(false));
                pill.Query().ForEach(e => { if (e != pill) e.pickingMode = PickingMode.Ignore; });
                _score.Add(pill);
            }
            void Fill(string half, int side)
            {
                VisualElement place = pill.Q(className: half);
                place.Q<Label>(className: "score-name").text = ShortName(side);
                place.Q<Label>(className: "score-points").text = _points[side].ToString();
            }
            Fill("score-own", OwnSide);
            Fill("score-theirs", 1 - OwnSide);
            pill.Q<Label>(className: "score-bid").text = _bid > 0 ? T("bidLabel") + " " + Card.RankText(_bid) : string.Empty;
        }

        private string ShortName(int side)
        {
            if (_game.IsPassAndPlay) return _seats.Length == 2 ? _game.Seats[side].Name : T("teamNumber", side + 1);
            return T(side == OwnSide ? "us" : "them");
        }

        private string SideName(int side)
        {
            if (_game.IsPassAndPlay) return _seats.Length == 2 ? _game.Seats[side].Name : T("teamNumber", side + 1);
            return side == OwnSide ? T(_seats.Length == 2 ? "you" : "yourTeam") : _seats.Length == 2 ? _game.Seats[side].Name : T("theirTeam");
        }

        private int Lead
        {
            get
            {
                TableSnapshot s = _game.State;
                int lead = s.Phase == MatchPhase.DealScored || s.Deals.Count == 0 ? s.Lead : s.Deals[s.Deals.Count - 1].Lead;
                return OwnSide == 0 ? lead : -lead;
            }
        }

        private void ShowScoreDetails()
        {
            if (Paused) return;
            TableSnapshot s = _game.State;
            VisualElement table = Ui.Box("sums");
            void Row(string label, Func<int, string> value) => table.Add(Ui.Box("sum-row", Ui.Text(label, "sum-label"), Ui.Text(value(OwnSide), "sum-value"), Ui.Text(value(1 - OwnSide), "sum-value sum-theirs")));
            table.Add(Ui.Box("sum-row", Ui.Text(string.Empty, "sum-label"), Ui.Box("sum-head", new TeamMark(true), Ui.Text(SideName(OwnSide), "caption clip")), Ui.Box("sum-head", new TeamMark(false), Ui.Text(SideName(1 - OwnSide), "caption clip"))));
            Row(T("thisDeal"), side => _points[side].ToString());
            Row(T("seepsLabel"), side => _seeps[side].ToString());
            var parts = new List<VisualElement> { table };
            string deal = s.Settings.Mode == MatchMode.Baazi ? T("dealNumber", s.DealNumber) : T("Normal");
            if (_bid > 0) parts.Add(Ui.Text(T("bidMade", _game.Seats[s.Bidder].Name, RankName(_bid)), "body center"));
            if (s.Settings.Mode == MatchMode.Baazi) parts.Add(DealSummary.LeadBar(Lead, new[] { SideName(OwnSide), SideName(1 - OwnSide) }));
            Ui.Sheet(App.Root, deal, parts.ToArray());
        }

        private void RefreshSeats()
        {
            TableSnapshot s = _game.State;
            bool playing = !s.IsOver && s.Phase != MatchPhase.DealScored;
            int next = (_turn + 1) % _seats.Length;
            for (int i = 0; i < _seats.Length; i++)
            {
                bool away = _remote != null && _remote.Players[i].IsAway, bot = _remote != null && _remote.Players[i].IsBot;
                var tags = new List<string>();
                if (playing && i == next) tags.Add(T("nextTag"));
                if (i == s.Dealer) tags.Add(T("dealer"));
                if (tags.Count < 2 && _seats.Length == 4 && PlaceOf(i) == 2) tags.Add(T("partner"));
                _seats[i].Show(away ? T("botPlays") : bot ? T("bot") + " · " + _counts[i] : T("cards", _counts[i]), i == _viewer ? new List<string>() : tags, playing && i == _turn, away);
                _seats[i].ShowMuted(_muted.Contains(i));
            }
            PointArrow(playing);
        }

        private void PointArrow(bool playing)
        {
            float width = _table.layout.width, height = _table.layout.height;
            if (!playing || float.IsNaN(width) || width <= 0)
            {
                _arrow.Hide();
                return;
            }
            int place = PlaceOf(_turn);
            float line = SeatsBottom + 2, low = height - 5;
            Vector2 left = new Vector2(PlateLeft(1) + PlateWidth / 2, line), top = new Vector2(PlateLeft(_seats.Length / 2) + PlateWidth / 2, line - (_seats.Length == 4 ? SideDrop : 0)), right = new Vector2(PlateLeft(3) + PlateWidth / 2, line);
            Vector2 inside = new Vector2(PlateWidth * .3f, 0);
            if (_seats.Length == 2)
            {
                if (place == 0) _arrow.Show(new Vector2(width * .3f, low), new Vector2(10, height * .5f), top - inside);
                else _arrow.Show(top + inside, new Vector2(width - 10, height * .5f), new Vector2(width * .7f, low));
            }
            else if (place == 0) _arrow.Show(new Vector2(width * .3f, low), new Vector2(12, height * .72f), left);
            else if (place == 1) _arrow.Show(left + inside, new Vector2((left.x + top.x) / 2, line + 14), top - inside);
            else if (place == 2) _arrow.Show(top + inside, new Vector2((right.x + top.x) / 2, line + 14), right - inside);
            else _arrow.Show(right, new Vector2(width - 12, height * .72f), new Vector2(width * .7f, low));
        }

        private void RefreshStatus()
        {
            TableSnapshot s = _game.State;
            bool mine = _game.Phase == SessionPhase.HumanTurn, own = _turn == _viewer && !_game.IsPassAndPlay, bidding = s.Phase == MatchPhase.Bidding;
            _turnBar.EnableInClassList("turn-mine", mine);
            _buttons.SetEnabled(true);
            _turnBar.Q("hint").SetEnabled(mine);
            if (s.IsOver)
            {
                _title.text = _next.text = string.Empty;
                return;
            }
            string name = _game.Seats[_turn].Name;
            _title.text = mine ? T(bidding ? "yourBid" : "yourTurn")
                : _game.Phase == SessionPhase.Waiting && s.CurrentSeat == _viewer && _turn == _viewer ? T("sending") : own ? T(bidding ? "yourBid" : "yourTurn") : T(bidding ? "isBidding" : "isPlaying", name);
            _next.text = _action ?? (mine && bidding ? T("bidTap") : mine && s.Phase == MatchPhase.FirstTurn ? T("useBidShort", Card.RankText(s.Bid)) : T("next", _game.Seats[(_turn + 1) % _seats.Length].Name));
        }

        /// <summary>"Your turn" is never cut off: with large text on a small phone it gets smaller letters.</summary>
        private void FitTitle()
        {
            float size = _title.resolvedStyle.fontSize, room = _title.contentRect.width;
            if (string.IsNullOrEmpty(_title.text) || !(room > 0) || !(size > 0)) return;
            float width = _title.MeasureTextSize(_title.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            float best = Mathf.Clamp(Mathf.Floor(2 * size * (room - 1) / width) / 2, 11, _turnBar.ClassListContains("turn-mine") ? 19 : 17);
            if (!Mathf.Approximately(best, size)) _title.style.fontSize = best;
        }

        /// <summary>Online: the ring around the player whose time is running, and a warning near the end of one's own.</summary>
        private void ShowTime()
        {
            double left = _remote.Deadline - RemoteGame.Clock();
            bool playing = !_remote.State.IsOver && _remote.State.Phase != MatchPhase.DealScored;
            for (int i = 0; i < _seats.Length; i++) _seats[i].Portrait.Show(playing && i == _turn, Mathf.Clamp01((float)(left / _remote.TurnSeconds)));
            if (_game.Phase != SessionPhase.HumanTurn || left > HurrySeconds) return;
            _title.text = T("hurry", Mathf.Max(0, Mathf.CeilToInt((float)left)));
            if (_hurried) return;
            _hurried = true;
            App.Haptics.Nudge();
            App.Sounds.Play(Sound.Turn);
        }

        private string RankName(int value) => value > 10 ? $"{Card.RankText(value)} ({value})" : value.ToString();

        // ---- Places ----

        /// <summary>0 is the viewer. Turns go clockwise, so 1 sits on the left, 2 opposite and 3 on the right.</summary>
        private int PlaceOf(int seat) => (seat - _viewer + _seats.Length) % _seats.Length;

        private float PlateWidth
        {
            get
            {
                float room = _table.layout.width - 2 * Edge;
                return Mathf.Min(160, _seats.Length == 4 ? (room - 2 * 6) / 3 : room);
            }
        }

        private float PlateLeft(int place)
        {
            float width = _table.layout.width;
            if (_seats.Length == 2 || place == 2) return (width - PlateWidth) / 2;
            return place == 1 ? Edge : width - Edge - PlateWidth;
        }

        private float SeatsBottom => TagRoom + SeatView.Height + (_seats.Length == 4 ? SideDrop : 0);

        /// <summary>The free part of the table, below the players.</summary>
        private Rect Area
        {
            get
            {
                float top = SeatsBottom + ArrowRoom;
                return new Rect(Edge, top, Mathf.Max(1, _table.layout.width - 2 * Edge), Mathf.Max(1, _table.layout.height - top - Edge));
            }
        }

        /// <summary>Where cards of a player come from and go to: behind the lower edge of the plate, or below the table for the viewer.</summary>
        private Vector2 SeatPoint(int seat)
        {
            int place = PlaceOf(seat);
            return place == 0 ? new Vector2(_table.layout.width / 2, _table.layout.height + 40) : new Vector2(PlateLeft(place) + PlateWidth / 2, SeatsBottom - 16);
        }

        private void PlaceEverything()
        {
            if (float.IsNaN(_table.layout.width) || _table.layout.width <= 0) return;
            for (int i = 0; i < _seats.Length; i++)
            {
                if (i == _viewer) continue;
                int place = PlaceOf(i);
                _seats[i].style.left = PlateLeft(place);
                _seats[i].style.width = PlateWidth;
                _seats[i].style.top = TagRoom + (place % 2 == 1 && _seats.Length == 4 ? SideDrop : 0);
            }
            bool back = _items.Q("back") != null;
            ShowTable(_shown);
            if (_game.State.Phase == MatchPhase.Bidding && back) ShowFaceDown();
            PlaceBidding();
            RefreshSeats();
        }

        private static IReadOnlyList<Card> SortedLoose(TableState table) => table.Loose.OrderByDescending(c => c.Value).ThenBy(c => c.Suit).ToList();

        /// <summary>Moves what stays, adds what is new and removes what is gone.</summary>
        private void ShowTable(TableState table)
        {
            _shown = table;
            foreach (VisualElement back in _items.Query("back").ToList()) back.RemoveFromHierarchy();
            if (float.IsNaN(_table.layout.width) || _table.layout.width <= 0) return;
            TableLayout layout = TableLayout.For(table, Area);
            foreach (Card gone in _loose.Keys.Except(table.Loose).ToList())
            {
                _loose[gone].RemoveFromHierarchy();
                _loose.Remove(gone);
            }
            IReadOnlyList<Card> loose = SortedLoose(table);
            for (int i = 0; i < loose.Count; i++)
            {
                Card card = loose[i];
                if (_loose.TryGetValue(card, out CardView view)) Glide(view);
                else
                {
                    view = new CardView(card, Settings.FourColourCards, "table-item");
                    view.RegisterCallback<ClickEvent>(_ => TapLoose(card));
                    _loose[card] = view;
                    _items.Add(view);
                }
                Place(view, layout.Loose[i], layout.Scale);
            }
            foreach (HouseView old in _houses.Values) old.RemoveFromHierarchy();
            _houses.Clear();
            for (int i = 0; i < table.Houses.Count; i++)
            {
                House house = table.Houses[i];
                var view = new HouseView(house, Area.width / layout.Scale, Settings.FourColourCards, OwnSide, o => o == _viewer && !_game.IsPassAndPlay ? T("you") : _game.Seats[o].Name);
                view.RegisterCallback<ClickEvent>(_ => TapHouse(house));
                _houses[house.Value] = view;
                _items.Add(view);
                Place(view, layout.Houses[i], layout.Scale);
            }
            ShowTargets();
        }

        /// <summary>A card that stays on the table slides to its new place.</summary>
        private void Glide(VisualElement view)
        {
            if (Settings.ReduceMotion) return;
            view.style.transitionProperty = new List<StylePropertyName> { "translate", "scale" };
            view.style.transitionDuration = new List<TimeValue> { new TimeValue(GlideMs * App.WaitScale, TimeUnit.Millisecond) };
        }

        private static void StopGliding(VisualElement view) => view.style.transitionDuration = new List<TimeValue> { new TimeValue(0) };

        /// <summary>The four cards that are opened after the bid.</summary>
        private void ShowFaceDown()
        {
            ShowTable(TableState.Empty);
            if (float.IsNaN(_table.layout.width) || _table.layout.width <= 0) return;
            for (int i = 0; i < 4; i++)
            {
                var back = new CardBack("table-item") { name = "back" };
                _items.Add(back);
                (Vector2 middle, float scale) = FaceDownPlace(i);
                Put(back, middle, scale);
            }
        }

        /// <summary>The same place while the cards are dealt and while the bid is made, so they do not jump.</summary>
        private (Vector2 middle, float scale) FaceDownPlace(int index)
        {
            Rect area = Area;
            float room = area.height - BiddingHeight - 8;
            float scale = Mathf.Clamp(Mathf.Min(room / HandLayout.CardHeight, area.width / (4 * (HandLayout.CardWidth + 8))), 0.2f, 1);
            return (new Vector2(area.center.x + (index - 1.5f) * (HandLayout.CardWidth + 8) * scale, area.y + room / 2), scale);
        }

        private static void Place(VisualElement view, Vector2 corner, float scale)
        {
            view.style.translate = new Translate(corner.x, corner.y);
            view.style.scale = new Scale(new Vector3(scale, scale, 1));
        }

        private Vector2 CentreOf(VisualElement view) => _table.WorldToLocal(view.worldBound.center);

        // ---- Animation ----

        private IEnumerator AnimateDeal(int bidder)
        {
            App.Sounds.Play(Sound.Shuffle);
            if (!Settings.ReduceMotion)
            {
                Vector2 middle = Area.center;
                yield return Shuffle(middle);
                yield return DealOut(middle, Enumerable.Range(0, 8).Select(i => i < 4 ? (SeatPoint(bidder), SeatScale) : FaceDownPlace(i - 4)).ToList(), 4, i =>
                {
                    if (i >= 4) return;
                    _counts[bidder]++;
                    RefreshSeats();
                });
            }
            ShowFaceDown();
        }

        /// <summary>Two halves of a pack slide apart and into each other, twice.</summary>
        private IEnumerator Shuffle(Vector2 middle)
        {
            const float apart = 38, lift = 1.5f;
            VisualElement[] pack = Enumerable.Range(0, ShuffleCards).Select(_ => (VisualElement)new CardBack("flying")).ToArray();
            foreach (VisualElement back in pack) _air.Add(back);
            float duration = ShuffleSeconds * (Settings.Fast ? 0.6f : 1) * App.WaitScale;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float phase = t / duration * 2;
                for (int i = 0; i < pack.Length; i++)
                {
                    // Each card closes a little later than the one below it, which gives the riffle.
                    float open = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase % 1 * 1.35f - 0.35f * i / pack.Length));
                    Put(pack[i], middle + new Vector2(i % 2 == 0 ? -apart : apart, 0) * open - new Vector2(0, i * lift));
                }
                yield return null;
            }
            foreach (VisualElement back in pack) back.RemoveFromHierarchy();
        }

        /// <summary>
        /// Cards leave the pack one after another and get as small as they are at their target. They slip behind the players' plates.
        /// The last ones, meant for the table, stay until all have landed.
        /// </summary>
        private IEnumerator DealOut(Vector2 pack, IReadOnlyList<(Vector2 at, float scale)> targets, int staying, Action<int> landed)
        {
            float speed = (Settings.Fast ? 0.6f : 1) * App.WaitScale, gap = DealGapSeconds * speed, flight = MoveSeconds * speed;
            var backs = new VisualElement[targets.Count];
            int done = 0;
            for (float t = 0; done < targets.Count; t += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    float part = flight <= 0 ? 1 : (t - i * gap) / flight;
                    if (part < 0) break;
                    if (backs[i] == null)
                    {
                        _air.Add(backs[i] = new CardBack("flying"));
                        App.Sounds.Play(Sound.Deal);
                    }
                    if (backs[i].userData != null) continue;
                    float eased = 1 - Mathf.Pow(1 - Mathf.Clamp01(part), 3);
                    Put(backs[i], Vector2.Lerp(pack, targets[i].at, eased), Mathf.Lerp(1, targets[i].scale, eased));
                    if (part < 1) continue;
                    backs[i].userData = this;
                    done++;
                    landed(i);
                    if (i < targets.Count - staying) backs[i].RemoveFromHierarchy();
                }
                if (done < targets.Count) yield return null;
            }
            foreach (VisualElement back in backs) back.RemoveFromHierarchy();
        }

        /// <summary>Two rounds of packets, clockwise from the bidder. The numbers of cards grow as the packets arrive.</summary>
        private IEnumerator DealTheRest(GameEvent e)
        {
            if (Settings.ReduceMotion)
            {
                App.Sounds.Play(Sound.Deal);
                yield break;
            }
            int players = _seats.Length;
            int[] before = _counts.ToArray();
            yield return DealOut(new Vector2(_table.layout.width / 2, _table.layout.height - HandLayout.CardHeight / 2), Enumerable.Range(0, players * 2).Select(i => (SeatPoint((e.Seat + i) % players), SeatScale)).ToList(), 0, i =>
            {
                int seat = (e.Seat + i) % players;
                _counts[seat] = i < players ? (before[seat] + e.HandCounts[seat] + 1) / 2 : e.HandCounts[seat];
                RefreshSeats();
            });
        }

        /// <summary>Why the cards are dealt again, in the free part of the table and never over a player.</summary>
        private IEnumerator ShowRedeal(GameEvent e)
        {
            string dealer = _game.Seats[_game.State.Dealer].Name;
            foreach (VisualElement back in _items.Query("back").ToList()) back.RemoveFromHierarchy();
            VisualElement cards = Ui.Box("redeal-cards");
            foreach (Card card in HandLayout.Sort(e.Cards)) cards.Add(new CardView(card, Settings.FourColourCards, "mini redeal-card"));
            VisualElement panel = Ui.Box("redeal", Ui.Text(T("redealWhy", _game.Seats[e.Seat].Name), "redeal-why"), cards, Ui.Text(T("dealsAgain", dealer), "redeal-next"));
            Rect area = Area;
            (panel.style.left, panel.style.top, panel.style.width, panel.style.height) = (area.x, area.y, area.width, area.height);
            _air.Add(panel);
            App.Sounds.Play(Sound.Lose);
            App.Haptics.Tick();
            _action = T("noBid");
            RefreshStatus();
            _arrow.Hide();
            yield return Wait(RedealSeconds);
            _action = null;
            panel.RemoveFromHierarchy();
        }

        private IEnumerator AnimatePlacing(GameEvent e)
        {
            (Vector2 from, float size) = TakeFromHand(e.Seat, e.Move.Card);
            TableLayout after = TableLayout.For(e.Table, Area);
            Vector2 to;
            if (e.Kind == GameEventKind.Thrown) to = after.Loose[SortedLoose(e.Table).ToList().IndexOf(e.Move.Card)] + new Vector2(HandLayout.CardWidth, HandLayout.CardHeight) * (after.Scale / 2);
            else
            {
                int index = e.Table.Houses.ToList().FindIndex(h => h.Value == e.Move.HouseValue);
                to = after.Houses[index] + new Vector2(TableLayout.House(e.Table.Houses[index], Area.width / after.Scale).width, TableLayout.HouseHeight) * (after.Scale / 2);
            }
            Mark(e.Move);
            Say(e);
            yield return FlyCard(e.Move.Card, from, size, to, after.Scale);
            App.Sounds.Play(Sound.Place);
            ShowTable(e.Table);
        }

        private IEnumerator AnimateCapture(GameEvent e)
        {
            (Vector2 from, float size) = TakeFromHand(e.Seat, e.Move.Card);
            Mark(e.Move);
            Say(e);
            List<VisualElement> taken = e.Move.Loose.Where(_loose.ContainsKey).Select(c => (VisualElement)_loose[c]).ToList();
            if (_houses.TryGetValue(e.Move.Card.Value, out HouseView house)) taken.Add(house);
            Vector2 middle = taken.Count == 0 ? Area.center : taken.Select(CentreOf).Aggregate((a, b) => a + b) / taken.Count;
            var played = new CardView(e.Move.Card, Settings.FourColourCards, "flying card-target");
            _air.Add(played);
            Put(played, from, size);
            App.Sounds.Play(Sound.Slide);
            yield return Fly(new VisualElement[] { played }, _ => from, _ => middle);
            yield return Wait(LookSeconds);
            App.Sounds.Play(Sound.Gather);
            if (!Settings.ReduceMotion)
            {
                Vector2[] starts = taken.Select(CentreOf).ToArray();
                VisualElement[] all = taken.Append(played).ToArray();
                foreach (VisualElement view in taken)
                {
                    StopGliding(view);
                    view.AddToClassList("gathering");
                }
                Vector2 pile = e.Seat == _viewer ? _table.WorldToLocal(_pile.worldBound.center) : SeatPoint(e.Seat);
                yield return Fly(all, i => i < starts.Length ? starts[i] : middle, _ => pile, 0.3f);
            }
            played.RemoveFromHierarchy();
            ShowTable(e.Table);
        }

        /// <summary>Tells in words what somebody else just did, in the turn bar.</summary>
        private void Say(GameEvent e)
        {
            if (e.Seat == _viewer && !_game.IsPassAndPlay) return;
            _action = Strings.Describe(e.Move, _shown);
            ScreenReader.Say(T("did", _game.Seats[e.Seat].Name, _action));
            RefreshStatus();
        }

        /// <summary>News in the turn bar for a moment.</summary>
        private IEnumerator Tell(string text, float seconds)
        {
            _action = text;
            RefreshStatus();
            ScreenReader.Say(text);
            yield return Wait(seconds);
            _action = null;
            RefreshStatus();
        }

        private (Vector2 at, float scale) TakeFromHand(int seat, Card card)
        {
            CardView inHand = seat == _viewer ? _handViews.FirstOrDefault(v => v.Card == card) : null;
            if (inHand == null) return (SeatPoint(seat), SeatScale);
            // A dragged card goes on from where it was let go, not from the hand again.
            Vector2 from = CentreOf(inHand);
            App.Haptics.Tick();
            _placedAt = null;
            ShowHand(_handViews.Where(v => v != inHand).Select(v => v.Card).ToList());
            return (from, _handLayout.Scale);
        }

        private IEnumerator FlyCard(Card card, Vector2 from, float size, Vector2 to, float endScale)
        {
            var view = new CardView(card, Settings.FourColourCards, "flying");
            _air.Add(view);
            Put(view, from, size);
            App.Sounds.Play(Sound.Slide);
            yield return Fly(new VisualElement[] { view }, _ => from, _ => to, endScale);
            yield return Wait(0.12f);
            view.RemoveFromHierarchy();
        }

        private IEnumerator Fly(IReadOnlyList<VisualElement> views, Func<int, Vector2> from, Func<int, Vector2> to, float endScale = 1)
        {
            float duration = Settings.ReduceMotion ? 0 : (Settings.Fast ? MoveSeconds / 2 : MoveSeconds) * App.WaitScale;
            Vector2[] a = views.Select((_, i) => from(i)).ToArray(), b = views.Select((_, i) => to(i)).ToArray();
            float[] scales = views.Select(v => v.style.scale.keyword == StyleKeyword.Undefined && v.style.scale.value.value.x > 0 ? v.style.scale.value.value.x : 1).ToArray();
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float eased = 1 - Mathf.Pow(1 - t / duration, 3);
                for (int i = 0; i < views.Count; i++) Put(views[i], Vector2.Lerp(a[i], b[i], eased), Mathf.Lerp(scales[i], endScale, eased));
                yield return null;
            }
            for (int i = 0; i < views.Count; i++) Put(views[i], b[i], endScale);
        }

        private static void Put(VisualElement view, Vector2 centre, float scale = 1)
        {
            float width = view is HouseView house ? house.Width : HandLayout.CardWidth, height = view is HouseView ? TableLayout.HouseHeight : HandLayout.CardHeight;
            Place(view, centre - new Vector2(width, height) * (scale / 2), scale);
        }

        /// <summary>Large news over the middle of the table. Only used when no cards lie there.</summary>
        private IEnumerator Banner(string text, string classes, float seconds)
        {
            Label banner = Ui.Text(text, "banner " + classes);
            banner.style.top = Area.center.y - 30;
            _air.Add(banner);
            ScreenReader.Say(text);
            yield return Wait(seconds);
            banner.RemoveFromHierarchy();
        }

        private IEnumerator Wait(float seconds) => WaitExactly(Settings.Fast ? seconds * 0.6f : seconds);

        private static IEnumerator WaitExactly(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds * App.WaitScale;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        // ---- Hand ----

        private void ToggleSort()
        {
            Settings.SortByValue = !Settings.SortByValue;
            App.Save();
            RefreshHand();
        }

        private void RefreshHand()
        {
            IReadOnlyList<Card> hand = _game.VisibleSeat < 0 ? Array.Empty<Card>() : _game.State.Hand;
            ShowHand(Settings.SortByValue ? HandLayout.SortByValue(hand) : HandLayout.Sort(hand));
        }

        /// <summary>Cards that stay keep their view and slide together.</summary>
        private void ShowHand(IReadOnlyList<Card> cards)
        {
            if (_dragged != null && !cards.Contains(_dragged.Card)) EndDrag();
            if (_draft != null && !cards.Contains(_draft.Card)) Forget();
            Dictionary<Card, CardView> old = _handViews.ToDictionary(v => v.Card);
            foreach (CardView gone in _handViews.Where(v => !cards.Contains(v.Card))) gone.RemoveFromHierarchy();
            _handViews.Clear();
            TableSnapshot state = _game.State;
            bool choosing = _game.Phase == SessionPhase.HumanTurn && state.IsPlaying;
            foreach (Card card in cards)
            {
                if (!old.TryGetValue(card, out CardView view))
                {
                    view = NewHandCard(card);
                    _hand.Add(view);
                }
                view.EnableInClassList("card-off", choosing && MoveRules.Legal(state.Turn, card).Count == 0);
                _handViews.Add(view);
            }
            PlaceHand();
        }

        private CardView NewHandCard(Card card)
        {
            var view = new CardView(card, Settings.FourColourCards, "hand-card");
            view.RegisterCallback<ClickEvent>(_ => { if (Time.frameCount - _dragEndFrame > 1) Tap(view); });
            view.RegisterCallback<PointerDownEvent>(e => Press(view, e.position));
            view.RegisterCallback<PointerMoveEvent>(e => MoveCard(view, e));
            view.RegisterCallback<PointerUpEvent>(e => ReleaseCard(view, e));
            view.RegisterCallback<PointerCaptureOutEvent>(_ => { if (_dragged == view) ReturnDragged(); });
            return view;
        }

        /// <summary>Every card to its own place, except one that is being dragged or waits on the table.</summary>
        private void PlaceHand()
        {
            float width = _hand.layout.width;
            if (float.IsNaN(width) || width <= 0) return;
            _handLayout = HandLayout.For(_handViews.Count, width - 2 * HandMargin, _wide);
            _hand.style.height = _handLayout.Height + 2 * HandLift;
            for (int i = 0; i < _handViews.Count; i++)
            {
                CardView view = _handViews[i];
                if (view == _dragged) continue;
                bool chosen = _draft?.Card == view.Card || _hint?.Move?.Card == view.Card;
                view.EnableInClassList("card-chosen", chosen);
                if (_placedAt.HasValue && _draft?.Card == view.Card)
                {
                    PutAt(view, _placedAt.Value);
                    view.BringToFront();
                    continue;
                }
                Place(view, new Vector2(HandMargin + _handLayout.Positions[i].X, HandLift + _handLayout.Positions[i].Y - (chosen ? ChosenLift : 0)), _handLayout.Scale);
            }
        }
    }
}
