using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Seep.Audio;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Profile;
using Seep.Core.Session;
using Seep.Core.Table;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>
    /// The table, for a match on this phone or on the server. It replays events as animations and sends the player's choices back;
    /// every rule question is answered by <see cref="MoveRules"/>.
    /// </summary>
    internal class GameScreen : AppScreen
    {
        private const float MoveSeconds = 0.26f;
        private const float ShuffleSeconds = 0.8f;
        private const float DealGapSeconds = 0.09f;
        private const int ShuffleCards = 10;
        private const float LookSeconds = 0.42f;
        private const float BannerSeconds = 1.1f;
        private const float SeepSeconds = 1.8f;
        private const float RedealSeconds = 2.6f;
        private const long ToastMs = 3200;
        private const float SeatsHeight = 102;
        private const float SeatHalfWidth = 46;
        private const float SideSeatHalfWidth = 34;
        private const float TableMargin = 8;
        private const float DragStart = 8;
        private const float DragLift = 46;
        private const float PileReach = 12;
        private static readonly Vector2 PlacedShift = new Vector2(20, 34);
        private const float EndSeconds = 1.8f;
        private const float Edge = 10;
        private const float FlyingWidth = HandLayout.CardWidth, FlyingHeight = HandLayout.CardHeight;
        private const double HurrySeconds = 10;

        private readonly IGame _game;
        private readonly RemoteGame _remote;
        private readonly int _viewer0;
        private readonly SeatView[] _seats;
        private readonly Dictionary<Card, CardView> _loose = new Dictionary<Card, CardView>();
        private readonly Dictionary<int, HouseView> _houses = new Dictionary<int, HouseView>();
        private readonly List<CardView> _handViews = new List<CardView>();
        private readonly HashSet<int> _muted = new HashSet<int>();

        private VisualElement _screen;
        private VisualElement _bar;
        private VisualElement _score;
        private VisualElement _table;
        private VisualElement _items;
        private VisualElement _me;
        private VisualElement _action;
        private VisualElement _hand;
        private VisualElement _choices;
        private Language _choicesLanguage;
        private VisualElement _shield;
        private VisualElement _summary;
        private VisualElement _pauseMenu;
        private Label _title;
        private Label _status;
        private Label _toast;
        private Label _offline;
        private IVisualElementScheduledItem _toastEnd;
        private Coroutine _loop;

        private TableState _shown = TableState.Empty;
        private IReadOnlyList<int> _counts;
        private IReadOnlyList<int> _points;
        private int[] _seeps;
        private int _bid;
        private int _turn;
        private int _viewer;
        private CardView _selected;
        private CardView _pressed;
        private CardView _dragged;
        private List<Move> _dragMoves;
        private Vector2 _pressAt;
        private int _dragEndFrame = -9;
        private bool _hinted;
        private Vector2? _droppedAt;
        private Vector2? _placedAt;
        private VisualElement _pile;
        private Move _chosen;
        private float _playedSeconds;
        private bool _finished;
        private bool _changed;
        private bool _hurried;

        public GameScreen(App app, IGame game, float playedSeconds = 0) : base(app)
        {
            _game = game;
            _remote = game as RemoteGame;
            _playedSeconds = playedSeconds;
            _viewer0 = _viewer = game.HomeSeat;
            _seats = new SeatView[game.Seats.Count];
            if (_remote != null) _remote.Changed += OnChanged;
        }

        internal IGame Game => _game;
        internal bool IsReady { get; private set; }
        internal bool IsBusy => _game.Phase == SessionPhase.Replaying || !IsReady;
        internal TimeSpan PlayedTime => TimeSpan.FromSeconds(_playedSeconds);

        protected GameSettings Settings => App.Data.Settings;

        /// <summary>The team shown in gold: the viewer's own, or team 1 on a shared phone.</summary>
        private int OwnSide => _game.IsPassAndPlay ? 0 : MatchSettings.SideOf(_viewer0);

        private bool Paused => _pauseMenu != null || App.Root.Q("dialog") != null;

        /// <summary>An online match goes on while a menu is open.</summary>
        private bool Stopped => Paused && _remote == null;

        // ---- For the tutorial ----

        /// <summary>Extra content above the table.</summary>
        protected virtual VisualElement TopPanel() => null;

        /// <summary>False keeps the player's choice from being played.</summary>
        protected virtual bool Accepts(int bid, Move move) => true;

        protected virtual bool ShowsNextTurn => true;

        /// <summary>False for a lesson: it is not saved, and it cannot be restarted or lost.</summary>
        protected virtual bool IsRealMatch => true;

        protected virtual void BeforeTurn() { }

        protected virtual void OnFinished() => App.FinishMatch(_game, PlayedTime);

        // ---- Building ----

        public override VisualElement Build()
        {
            _title = Ui.Text(string.Empty, "game-title");
            _status = Ui.Text(string.Empty, "status");
            _toast = Ui.Text(string.Empty, "toast");
            _offline = Ui.Text(T("reconnecting"), "offline");
            _score = Ui.Box("score");
            _items = Ui.Box("fill");
            _items.pickingMode = PickingMode.Ignore;
            _table = Ui.Box("table", new Felt(Settings.Theme), _items);
            _table.RegisterCallback<GeometryChangedEvent>(_ => PlaceEverything());
            _me = Ui.Box("me");
            _action = Ui.Box("action");
            _hand = Ui.Box("hand");
            _hand.RegisterCallback<GeometryChangedEvent>(e => { if (!Mathf.Approximately(e.oldRect.width, e.newRect.width)) RefreshHand(); });
            _bar = Ui.Box("game-bar");
            _screen = Ui.Box("screen game", _bar, _score);
            VisualElement top = TopPanel();
            if (top != null) _screen.Add(top);
            _screen.Add(_table);
            _screen.Add(_me);
            _screen.Add(_action);
            _screen.Add(_hand);
            _table.Add(_toast);
            _table.Add(_offline);
            _toast.style.display = _offline.style.display = DisplayStyle.None;
            BuildSeats();
            FillBar();
            ShowState();
            if (_remote != null) App.Online.Said += OnSaid;
            _loop = App.StartCoroutine(Loop());
            return _screen;
        }

        private void FillBar()
        {
            _bar.Clear();
            _bar.Add(Ui.IconButton(Glyph.Menu, string.Empty, "btn-quiet", OnBack));
            _bar.Add(_title);
            _bar.Add(_remote != null ? Ui.IconButton(Glyph.Talk, string.Empty, "btn-quiet", OpenTalk) : Ui.IconButton(Glyph.Book, string.Empty, "btn-quiet", ShowRules));
        }

        private void BuildSeats()
        {
            for (int i = 0; i < _seats.Length; i++)
            {
                int seat = i;
                _seats[i]?.RemoveFromHierarchy();
                _seats[i] = new SeatView(_game.Seats[i].Name, ColourOf(i), MatchSettings.SideOf(i) == OwnSide, () => ShowPlayer(seat));
                _seats[i].EnableInClassList("seat-side", IsSide(i));
                if (i != _viewer) _table.Add(_seats[i]);
            }
            _toast.BringToFront();
            _me.Clear();
            Button sort = Ui.IconButton(Glyph.Sort, T(Settings.SortByValue ? "sortValue" : "sortSuit"), "btn-small sort", ToggleSort);
            _pile = Ui.Box("pile", new CardBack("pile-card"), new CardBack("pile-card pile-top"));
            _pile.name = "pile";
            _me.Add(_seats[_viewer]);
            _me.Add(_pile);
            _me.Add(_status);
            _me.Add(sort);
        }

        private int ColourOf(int seat) => _remote != null ? _remote.Players[seat].Avatar : seat == _viewer0 && !_game.IsPassAndPlay ? App.Data.Profile.Avatar : seat + 1;

        public override void OnBack()
        {
            if (_finished) return;
            if (_summary != null) Leave();
            else if (_pauseMenu != null) ClosePauseMenu();
            else if (_selected != null || (_choices != null && _game.State.Phase != MatchPhase.Bidding)) Select(null);
            else OpenPauseMenu();
        }

        /// <summary>On a shared phone the cards go at once, whatever is being animated.</summary>
        public override void OnHidden()
        {
            _game.HideHands();
            if (_game.VisibleSeat >= 0) return;
            if (_pauseMenu == null) App.Root.Q("dialog")?.RemoveFromHierarchy();
            RefreshHand();
        }

        public override void Tick(float seconds)
        {
            if (!_finished && !Paused) _playedSeconds += seconds;
            if (_remote == null) return;
            _offline.style.display = App.Online.Connection == ConnectionState.Online ? DisplayStyle.None : DisplayStyle.Flex;
            ShowTime();
        }

        public override void Dispose()
        {
            _finished = true;
            if (_loop != null) App.StopCoroutine(_loop);
            if (_remote != null)
            {
                _remote.Changed -= OnChanged;
                App.Online.Said -= OnSaid;
            }
            App.Root.Q("dialog")?.RemoveFromHierarchy();
            if (_remote == null) _game.Dispose();
        }

        // ---- The match, step by step ----

        private IEnumerator Loop()
        {
            yield return null;
            while (_table.layout.width <= 0 || float.IsNaN(_table.layout.width)) yield return null;
            ShowState();
            IsReady = true;
            while (true)
            {
                while (Stopped) yield return null;
                switch (_game.Phase)
                {
                    case SessionPhase.Replaying:
                        if (_game.TryNextEvent(out GameEvent e)) yield return Replay(e);
                        break;
                    case SessionPhase.BotTurn:
                        ShowState();
                        if (!ShowsNextTurn) yield return null;
                        else
                        {
                            float delay = _game.BotDelayMs(Settings.Fast) / 1000f;
                            Task thinking = _game.ThinkAhead();
                            yield return WaitExactly(delay);
                            while (!thinking.IsCompleted) yield return null;
                            if (!Stopped) _game.PlayBotTurn();
                        }
                        break;
                    case SessionPhase.Waiting:
                        ShowState();
                        while (_game.Phase == SessionPhase.Waiting && !_changed) yield return null;
                        _changed = false;
                        break;
                    case SessionPhase.PrivacyShield:
                        yield return ShowShield();
                        break;
                    case SessionPhase.HumanTurn:
                        yield return HumanTurn();
                        break;
                    case SessionPhase.DealOver:
                        yield return DealOver();
                        break;
                    case SessionPhase.Over:
                        _finished = true;
                        yield return Wait(0.5f);
                        if (IsRealMatch) yield return ShowEnd();
                        OnFinished();
                        yield break;
                }
            }
        }

        /// <summary>The table stays for a moment and says who won, so the result page does not cut the last card off.</summary>
        private IEnumerator ShowEnd()
        {
            MatchResult result = _game.State.Result;
            if (result == null) yield break;
            bool draw = result.Winner == MatchResult.Draw, own = result.Winner == OwnSide;
            string[] names = DealSummary.Names(_game.Seats, OwnSide, !_game.IsPassAndPlay);
            string text = draw ? T("draw") : _game.IsPassAndPlay ? T("teamWins", names[own ? 0 : 1]) : T(own ? "youWon" : "youLost");
            Select(null);
            _status.text = string.Empty;
            App.Sounds.Play(draw || own || _game.IsPassAndPlay ? Sound.Seep : Sound.Lose);
            if (!draw && (own || _game.IsPassAndPlay) && !Settings.ReduceMotion) _table.Add(new Confetti());
            yield return Banner(text, draw || own || _game.IsPassAndPlay ? "banner-seep" : "banner-theirs", EndSeconds);
        }

        private void OnChanged() => _changed = true;

        private IEnumerator HumanTurn()
        {
            if (_viewer != _game.State.CurrentSeat)
            {
                _viewer = _game.State.CurrentSeat;
                BuildSeats();
            }
            ShowState();
            BeforeTurn();
            App.Sounds.Play(Sound.Turn);
            App.Haptics.Nudge();
            _hurried = false;
            if (_game.State.Phase == MatchPhase.Bidding) ShowBidding();
            while (_game.Phase == SessionPhase.HumanTurn)
            {
                // Another player left or came back while this one is thinking.
                if (_changed) RefreshSeats();
                _changed = false;
                yield return null;
            }
            HideChoices();
            Select(null);
            RefreshStatus();
            if (_game.VisibleSeat < 0) RefreshHand();
        }

        private IEnumerator Replay(GameEvent e)
        {
            string name = _game.Seats[e.Seat].Name;
            TableState before = _shown;
            switch (e.Kind)
            {
                case GameEventKind.DealStarted:
                    _summary?.RemoveFromHierarchy();
                    _summary = null;
                    _bid = 0;
                    _seeps = new int[2];
                    ShowHand(Array.Empty<Card>());
                    ShowTable(TableState.Empty);
                    (_counts, _points) = (new int[_seats.Length], e.Points);
                    _turn = e.Seat;
                    RefreshSeats();
                    yield return AnimateDeal(e.Seat);
                    break;
                case GameEventKind.Redeal:
                    yield return ShowRedeal(e);
                    break;
                case GameEventKind.BidMade:
                    _bid = e.Value;
                    RefreshTitle();
                    App.Sounds.Play(Sound.Place);
                    ShowTable(e.Table);
                    yield return Banner(T("bidMade", name, RankName(e.Value)), "banner-low", BannerSeconds);
                    break;
                case GameEventKind.CardPlayed:
                    // The next event says what the card did and animates it.
                    break;
                case GameEventKind.Captured:
                    yield return AnimateCapture(e);
                    break;
                case GameEventKind.Thrown:
                case GameEventKind.HouseBuilt:
                case GameEventKind.HouseRaised:
                case GameEventKind.HouseCemented:
                case GameEventKind.HouseAdded:
                    yield return AnimatePlacing(e);
                    break;
                case GameEventKind.Seep:
                    yield return ShowSeep(e, name);
                    break;
                case GameEventKind.CardsDealt:
                    yield return DealTheRest(e.Seat);
                    Take(e);
                    if (e.Value == 2) yield return Banner(T("secondHalf"), string.Empty, BannerSeconds + 0.4f);
                    if (_game.VisibleSeat >= 0) RefreshHand();
                    RefreshSeats();
                    break;
                case GameEventKind.Leftovers:
                    App.Sounds.Play(Sound.Gather);
                    ShowTable(e.Table);
                    yield return Banner(T(MatchSettings.SideOf(e.Seat) == OwnSide ? "leftoversOwn" : "leftoversTheirs"), string.Empty, BannerSeconds);
                    break;
                case GameEventKind.TurnChanged:
                    _turn = e.Seat;
                    break;
                case GameEventKind.MatchOver:
                    App.Haptics.Thud();
                    break;
            }
            Take(e);
            for (int seat = 0; seat < _seats.Length; seat++)
                if (!_game.Seats[seat].IsHuman) _seats[seat].React(BotReactions.For(e, before, seat));
            RefreshSeats();
            RefreshScore();
        }

        private void Take(GameEvent e) => (_counts, _points) = (e.HandCounts, e.Points);

        private IEnumerator AnimateDeal(int bidder)
        {
            App.Sounds.Play(Sound.Shuffle);
            if (!Settings.ReduceMotion)
            {
                Vector2 middle = Area.center;
                yield return Shuffle(middle);
                float step = Mathf.Min(HandLayout.CardWidth + 8, (Area.width - HandLayout.CardWidth) / 3);
                yield return DealOut(middle, Enumerable.Range(0, 8).Select(i => i < 4 ? SeatPoint(bidder) : middle + new Vector2((i - 5.5f) * step, 0)).ToList(), 4);
            }
            ShowFaceDown();
        }

        /// <summary>Two halves of a pack slide apart and into each other, twice.</summary>
        private IEnumerator Shuffle(Vector2 middle)
        {
            const float apart = 38, lift = 1.5f;
            VisualElement[] pack = Enumerable.Range(0, ShuffleCards).Select(_ => (VisualElement)new CardBack("flying")).ToArray();
            foreach (VisualElement back in pack) _table.Add(back);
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

        /// <summary>Cards leave the pack one after another. The last ones, meant for the table, stay until all have landed.</summary>
        private IEnumerator DealOut(Vector2 pack, IReadOnlyList<Vector2> targets, int staying = 0)
        {
            float speed = (Settings.Fast ? 0.6f : 1) * App.WaitScale, gap = DealGapSeconds * speed, flight = MoveSeconds * speed;
            var backs = new VisualElement[targets.Count];
            int landed = 0;
            for (float t = 0; landed < targets.Count; t += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    float part = flight <= 0 ? 1 : (t - i * gap) / flight;
                    if (part < 0) break;
                    if (backs[i] == null)
                    {
                        _table.Add(backs[i] = new CardBack("flying"));
                        App.Sounds.Play(Sound.Deal);
                    }
                    if (backs[i].parent == null || (part >= 1 && backs[i].userData != null)) continue;
                    Put(backs[i], Vector2.Lerp(pack, targets[i], 1 - Mathf.Pow(1 - Mathf.Clamp01(part), 3)));
                    if (part < 1) continue;
                    backs[i].userData = this;
                    landed++;
                    if (i < targets.Count - staying) backs[i].RemoveFromHierarchy();
                }
                if (landed < targets.Count) yield return null;
            }
            foreach (VisualElement back in backs) back.RemoveFromHierarchy();
        }

        /// <summary>Two rounds of packets, one to each player in turn, starting with the bidder.</summary>
        private IEnumerator DealTheRest(int first)
        {
            if (Settings.ReduceMotion)
            {
                App.Sounds.Play(Sound.Deal);
                yield break;
            }
            int players = _seats.Length;
            yield return DealOut(new Vector2(_table.layout.width / 2, Area.yMax - FlyingHeight / 2), Enumerable.Range(0, players * 2).Select(i => SeatPoint((first + i) % players)).ToList());
        }

        private IEnumerator ShowRedeal(GameEvent e)
        {
            string dealer = _game.Seats[_game.State.Dealer].Name;
            VisualElement cards = Ui.Box("redeal-cards");
            foreach (Card card in HandLayout.Sort(e.Cards)) cards.Add(new CardView(card, Settings.FourColourCards, "redeal-card"));
            VisualElement panel = Ui.Box("redeal", Ui.Text(T("redeal"), "redeal-title"), Ui.Text(T("redealWhy", _game.Seats[e.Seat].Name), "body center"), cards, Ui.Text(T("redealNext", dealer), "body center gold"));
            _table.Add(panel);
            App.Sounds.Play(Sound.Lose);
            App.Haptics.Tick();
            yield return Wait(RedealSeconds);
            panel.RemoveFromHierarchy();
        }

        private IEnumerator AnimatePlacing(GameEvent e)
        {
            Vector2 from = TakeFromHand(e.Seat, e.Move.Card);
            TableLayout after = TableLayout.For(e.Table, Area);
            Vector2 to;
            if (e.Kind == GameEventKind.Thrown)
            {
                int index = e.Table.Loose.ToList().IndexOf(e.Move.Card);
                to = after.Loose[SortedLoose(e.Table).ToList().IndexOf(e.Table.Loose[index])] + new Vector2(FlyingWidth, FlyingHeight) * (after.Scale / 2);
            }
            else
            {
                int index = e.Table.Houses.ToList().FindIndex(h => h.Value == e.Move.HouseValue);
                to = after.Houses[index] + new Vector2(TableLayout.HouseWidth(e.Table.Houses[index].Cards.Count, Area.width / after.Scale), TableLayout.HouseHeight) * (after.Scale / 2);
            }
            Mark(e.Move);
            Say(e);
            yield return FlyCard(e.Move.Card, from, to, after.Scale);
            App.Sounds.Play(Sound.Place);
            ShowTable(e.Table);
        }

        private IEnumerator AnimateCapture(GameEvent e)
        {
            Vector2 from = TakeFromHand(e.Seat, e.Move.Card);
            Mark(e.Move);
            Say(e);
            List<VisualElement> taken = e.Move.Loose.Where(_loose.ContainsKey).Select(c => (VisualElement)_loose[c]).ToList();
            if (_houses.TryGetValue(e.Move.Card.Value, out HouseView house)) taken.Add(house);
            Vector2 middle = taken.Count == 0 ? Area.center : taken.Select(CentreOf).Aggregate((a, b) => a + b) / taken.Count;
            var played = new CardView(e.Move.Card, Settings.FourColourCards, "flying card-target");
            _table.Add(played);
            App.Sounds.Play(Sound.Slide);
            yield return Fly(new VisualElement[] { played }, _ => from, _ => middle);
            yield return Wait(LookSeconds);
            App.Sounds.Play(Sound.Gather);
            if (!Settings.ReduceMotion)
            {
                Vector2[] starts = taken.Select(CentreOf).ToArray();
                VisualElement[] all = taken.Append(played).ToArray();
                foreach (VisualElement view in taken) view.AddToClassList("gathering");
                Vector2 pile = e.Seat == _viewer ? _table.WorldToLocal(_pile.worldBound.center) : SeatPoint(e.Seat);
                yield return Fly(all, i => i < starts.Length ? starts[i] : middle, _ => pile, 0.35f);
            }
            played.RemoveFromHierarchy();
            ShowTable(e.Table);
        }

        private IEnumerator ShowSeep(GameEvent e, string name)
        {
            int side = MatchSettings.SideOf(e.Seat);
            _seeps[side]++;
            Take(e);
            RefreshScore();
            if (e.Value == 0)
            {
                yield return Banner(T("seepNone"), string.Empty, SeepSeconds);
                yield break;
            }
            bool own = side == OwnSide;
            App.Sounds.Play(own || _game.IsPassAndPlay ? Sound.Seep : Sound.Lose);
            App.Haptics.Thud();
            if ((own || _game.IsPassAndPlay) && !Settings.ReduceMotion) _table.Add(new Confetti());
            yield return Banner(T("seepBy", name, e.Value), own ? "banner-seep" : "banner-theirs", SeepSeconds);
        }

        private IEnumerator DealOver()
        {
            _summary = DealSummary.Build(_game, OwnSide, () => _game.NextDeal(), _remote == null ? (Action)Leave : null);
            _screen.Add(_summary);
            VisualElement shown = _summary;
            App.Sounds.Play(Sound.Win);
            while (_game.Phase == SessionPhase.DealOver) yield return null;
            Button next = shown.Q<Button>("next");
            next.SetEnabled(false);
            if (_game.Phase == SessionPhase.Waiting) next.text = T("waitOthers");
            while (_game.Phase == SessionPhase.Waiting && _game.State.Phase == MatchPhase.DealScored) yield return null;
            shown.RemoveFromHierarchy();
            _summary = null;
        }

        // ---- Shared phone ----

        private IEnumerator ShowShield()
        {
            RefreshHand();
            TableSnapshot state = _game.State;
            string name = _game.Seats[state.CurrentSeat].Name;
            _shield = Ui.Box("overlay shield",
                Ui.Box("shield-body",
                    Ui.Box("center-row", new Portrait(name, ColourOf(state.CurrentSeat), MatchSettings.SideOf(state.CurrentSeat) == OwnSide)),
                    Ui.Text(T("passTo", name), "title-small"),
                    Ui.Text(T("passBody", name), "body center gap"),
                    Ui.Button(T("ready", name), "btn-primary", _game.ConfirmShield)));
            _shield.name = "shield";
            _screen.Add(_shield);
            while (_game.Phase == SessionPhase.PrivacyShield) yield return null;
            _shield.RemoveFromHierarchy();
            _shield = null;
        }

        // ---- Showing the state ----

        /// <summary>Shows everything as it stands, without animation.</summary>
        private void ShowState()
        {
            TableSnapshot s = _game.State;
            (_counts, _points, _seeps, _bid, _turn) = (s.HandCounts, s.Points, s.Seeps.ToArray(), s.Bid, s.CurrentSeat);
            ShowTable(s.Table);
            if (s.Phase == MatchPhase.Bidding) ShowFaceDown();
            RefreshHand();
            RefreshTitle();
            RefreshScore();
            RefreshSeats();
            RefreshStatus();
        }

        private void RefreshTitle()
        {
            TableSnapshot s = _game.State;
            string deal = s.Settings.Mode == MatchMode.Baazi ? T("dealNumber", s.DealNumber) : T("Normal");
            string bid = _bid > 0 ? " · " + T("bidIs", RankName(_bid)) : string.Empty;
            _title.text = deal + bid;
        }

        private void RefreshScore()
        {
            TableSnapshot s = _game.State;
            _score.Clear();
            int lead = s.Phase == MatchPhase.DealScored || s.Deals.Count == 0 ? s.Lead : s.Deals[s.Deals.Count - 1].Lead;
            if (OwnSide == 1) lead = -lead;
            VisualElement Half(int side, string classes) => Ui.Box("score-half " + classes, new TeamMark(side == OwnSide),
                Ui.Text(SideName(side), "score-name"), Ui.Text(_points[side].ToString(), "score-points"), Ui.Text(T("seepCount", _seeps[side]), "score-seeps"));
            _score.Add(Half(OwnSide, "score-own"));
            string middle = s.Settings.Mode == MatchMode.Baazi ? T("lead") + "\n" + (lead > 0 ? "+" + lead : lead.ToString()) : T("points");
            _score.Add(Ui.Text(middle, "score-lead"));
            _score.Add(Half(1 - OwnSide, "score-theirs"));
        }

        private string SideName(int side)
        {
            if (_game.IsPassAndPlay) return _seats.Length == 2 ? _game.Seats[side].Name : T("teamNumber", side + 1);
            return side == OwnSide ? T(_seats.Length == 2 ? "you" : "yourTeam") : _seats.Length == 2 ? _game.Seats[side].Name : T("theirTeam");
        }

        private void RefreshSeats()
        {
            TableSnapshot s = _game.State;
            for (int i = 0; i < _seats.Length; i++)
            {
                bool away = _remote != null && _remote.Players[i].IsAway;
                string info = away ? T("away") : T("cards", _counts[i]);
                string tag = i == s.Dealer ? T("dealer") : _seats.Length == 4 && i == (_viewer + 2) % 4 ? T("partner") : string.Empty;
                _seats[i].Show(i == _viewer ? string.Empty : info, tag, !s.IsOver && i == _turn, away);
            }
        }

        private void RefreshStatus()
        {
            TableSnapshot s = _game.State;
            bool mine = _game.Phase == SessionPhase.HumanTurn;
            _status.EnableInClassList("status-mine", mine);
            if (s.IsOver) _status.text = string.Empty;
            else if (!mine) _status.text = _game.Phase == SessionPhase.Waiting && s.CurrentSeat == _viewer ? T("sending") : T(s.Phase == MatchPhase.Bidding ? "isBidding" : "isPlaying", _game.Seats[_turn].Name);
            else if (s.Phase == MatchPhase.Bidding) _status.text = T("yourBid");
            else if (s.Phase == MatchPhase.FirstTurn) _status.text = T("useBid", RankName(s.Bid));
            else _status.text = T("yourTurn");
        }

        /// <summary>Online: the ring around the player whose time is running, and a warning near the end of one's own.</summary>
        private void ShowTime()
        {
            double left = _remote.Deadline - RemoteGame.Clock();
            bool playing = !_remote.State.IsOver && _remote.State.Phase != MatchPhase.DealScored;
            for (int i = 0; i < _seats.Length; i++) _seats[i].Portrait.Show(playing && i == _turn, Mathf.Clamp01((float)(left / _remote.TurnSeconds)));
            if (_game.Phase != SessionPhase.HumanTurn || left > HurrySeconds) return;
            _status.text = T("hurry", Mathf.Max(0, Mathf.CeilToInt((float)left)));
            if (_hurried) return;
            _hurried = true;
            App.Haptics.Nudge();
            App.Sounds.Play(Sound.Turn);
        }

        private string RankName(int value) => value > 10 ? $"{Card.RankText(value)} ({value})" : value.ToString();

        // ---- Table ----

        /// <summary>The free part of the table: below the player at the top and, with four players, between the two at the sides.</summary>
        private Rect Area
        {
            get
            {
                float side = _seats.Length == 4 ? 2 * SideSeatHalfWidth - TableMargin + 2 : Edge;
                return new Rect(side, SeatsHeight, Mathf.Max(1, _table.layout.width - 2 * side), Mathf.Max(1, _table.layout.height - SeatsHeight - Edge));
            }
        }

        private int PlaceOf(int seat) => (seat - _viewer + _seats.Length) % _seats.Length;

        private bool IsSide(int seat) => _seats.Length == 4 && PlaceOf(seat) % 2 == 1;

        /// <summary>Like at a real table: the partner opposite, the opponents left and right. Turns go anticlockwise, so the next player sits on the right.</summary>
        private Vector2 SeatPoint(int seat)
        {
            int place = PlaceOf(seat);
            float width = _table.layout.width;
            if (place == 0) return new Vector2(width / 2, _table.layout.height + 40);
            if (!IsSide(seat)) return new Vector2(width / 2, 43);
            float y = Mathf.Max(64, _table.layout.height * 0.42f);
            return new Vector2(place == 1 ? width + TableMargin - SideSeatHalfWidth : SideSeatHalfWidth - TableMargin, y);
        }

        private void PlaceEverything()
        {
            if (float.IsNaN(_table.layout.width) || _table.layout.width <= 0) return;
            for (int i = 0; i < _seats.Length; i++)
            {
                if (i == _viewer) continue;
                Vector2 p = SeatPoint(i);
                _seats[i].style.left = p.x - (IsSide(i) ? SideSeatHalfWidth : SeatHalfWidth);
                _seats[i].style.top = p.y - 30;
            }
            ShowTable(_shown);
            if (_game.State.Phase == MatchPhase.Bidding && _items.Q("back") != null) ShowFaceDown();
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
                if (!_loose.TryGetValue(card, out CardView view))
                {
                    view = new CardView(card, Settings.FourColourCards, "table-item");
                    view.RegisterCallback<ClickEvent>(_ => TapLoose(card));
                    _loose[card] = view;
                    _items.Add(view);
                }
                view.RemoveFromClassList("card-target");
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
            if (_chosen != null) Mark(_chosen);
        }

        /// <summary>The four cards that are opened after the bid.</summary>
        private void ShowFaceDown()
        {
            ShowTable(TableState.Empty);
            float width = _table.layout.width;
            if (float.IsNaN(width) || width <= 0) return;
            Rect area = Area;
            float scale = Mathf.Min(1, area.height / 2 / FlyingHeight, area.width / (4 * (FlyingWidth + 8)));
            float top = _choices != null || _game.Phase == SessionPhase.HumanTurn ? area.y : area.center.y - FlyingHeight * scale / 2;
            for (int i = 0; i < 4; i++)
            {
                var back = new CardBack("table-item") { name = "back" };
                _items.Add(back);
                Place(back, new Vector2(area.center.x + ((i - 2) * (FlyingWidth + 8) + 4) * scale, top), scale);
            }
        }

        private static void Place(VisualElement view, Vector2 corner, float scale)
        {
            view.style.translate = new Translate(corner.x, corner.y);
            view.style.scale = new Scale(new Vector3(scale, scale, 1));
        }

        private Vector2 CentreOf(VisualElement view) => _table.WorldToLocal(view.worldBound.center);

        /// <summary>Outlines the table cards that a move uses.</summary>
        private void Mark(Move move)
        {
            foreach (KeyValuePair<Card, CardView> loose in _loose) loose.Value.EnableInClassList("card-target", move != null && move.Loose.Contains(loose.Key));
            foreach (KeyValuePair<int, HouseView> house in _houses)
                house.Value.EnableInClassList("house-target", move != null && (move.HouseValue == house.Key || move.RaisedFrom == house.Key || (move.Kind == MoveKind.Capture && move.Card.Value == house.Key)));
        }

        /// <summary>Tells in words what somebody else just did.</summary>
        private void Say(GameEvent e)
        {
            if (e.Seat == _viewer && !_game.IsPassAndPlay) return;
            _status.RemoveFromClassList("status-mine");
            _status.text = T("did", _game.Seats[e.Seat].Name, Strings.Describe(e.Move, _shown.HouseOf(e.Move.Card.Value) != null));
        }

        // ---- Animation ----

        private Vector2 TakeFromHand(int seat, Card card)
        {
            CardView inHand = seat == _viewer ? _handViews.FirstOrDefault(v => v.Card == card) : null;
            if (inHand == null) return SeatPoint(seat);
            // A dragged card goes on from where it was let go, not from the hand again.
            Vector2 from = _droppedAt ?? CentreOf(inHand);
            _droppedAt = null;
            App.Haptics.Tick();
            ShowHand(_handViews.Where(v => v != inHand).Select(v => v.Card).ToList());
            return from;
        }

        private IEnumerator FlyCard(Card card, Vector2 from, Vector2 to, float endScale)
        {
            var view = new CardView(card, Settings.FourColourCards, "flying");
            _table.Add(view);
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
            float width = view is HouseView house ? house.Width : FlyingWidth, height = view is HouseView ? TableLayout.HouseHeight : FlyingHeight;
            Place(view, centre - new Vector2(width, height) * (scale / 2), scale);
        }

        private IEnumerator Banner(string text, string classes, float seconds)
        {
            Label banner = Ui.Text(text, "banner " + classes);
            _table.Add(banner);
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
            Card? kept = _selected?.Card;
            Move move = _chosen;
            BuildSeats();
            PlaceEverything();
            RefreshSeats();
            RefreshStatus();
            RefreshHand();
            if (kept.HasValue && _handViews.FirstOrDefault(v => v.Card == kept.Value) is CardView again) Select(again, move);
        }

        private void RefreshHand()
        {
            IReadOnlyList<Card> hand = _game.VisibleSeat < 0 ? Array.Empty<Card>() : _game.State.Hand;
            ShowHand(Settings.SortByValue ? HandLayout.SortByValue(hand) : HandLayout.Sort(hand));
        }

        private void ShowHand(IReadOnlyList<Card> cards)
        {
            if (_dragged != null) EndDrag();
            Select(null);
            _handViews.Clear();
            _hand.Clear();
            float width = _hand.layout.width;
            if (cards.Count == 0 || float.IsNaN(width) || width <= 0) return;
            const float margin = 12;
            HandLayout layout = HandLayout.For(cards.Count, width - 2 * margin);
            float left = (width - layout.Width) / 2;
            float top = layout.Rows == 1 ? 34 : 12;
            TableSnapshot state = _game.State;
            bool choosing = _game.Phase == SessionPhase.HumanTurn && state.IsPlaying;
            for (int i = 0; i < cards.Count; i++)
            {
                var view = new CardView(cards[i], Settings.FourColourCards, "hand-card");
                view.style.left = left + layout.Positions[i].X;
                view.style.top = top + layout.Positions[i].Y;
                view.EnableInClassList("card-off", choosing && MoveRules.Legal(state.Turn, cards[i]).Count == 0);
                view.RegisterCallback<ClickEvent>(_ => { if (Time.frameCount - _dragEndFrame > 1) Tap(view); });
                view.RegisterCallback<PointerDownEvent>(e => (_pressed, _pressAt) = (view, e.position));
                view.RegisterCallback<PointerMoveEvent>(e => MoveCard(view, e));
                view.RegisterCallback<PointerUpEvent>(e => ReleaseCard(view, e));
                view.RegisterCallback<PointerCaptureOutEvent>(_ => { if (_dragged == view) EndDrag(); });
                _handViews.Add(view);
                _hand.Add(view);
            }
        }

        // ---- Choosing ----

        private bool CanChoose => _game.Phase == SessionPhase.HumanTurn && !Paused && _game.State.IsPlaying;

        private void ShowBidding()
        {
            IReadOnlyList<int> legal = _game.State.LegalBids;
            int bid = 0;
            Button confirm = Ui.Button(T("chooseBid"), "btn-primary", () =>
            {
                if (Accepts(bid, null)) _game.MakeBid(bid);
            });
            confirm.name = "bid";
            confirm.SetEnabled(false);
            VisualElement numbers = Ui.Box("pills");
            for (int value = House.MinValue; value <= House.MaxValue; value++)
            {
                int number = value;
                Button pill = null;
                pill = Ui.Button(Card.RankText(number), "pill bid", () =>
                {
                    bid = number;
                    foreach (VisualElement other in numbers.Children()) other.EnableInClassList("pill-on", other == pill);
                    foreach (CardView view in _handViews) view.EnableInClassList("card-chosen", view.Card.Value == number);
                    confirm.text = T("bidButton", RankName(number));
                    confirm.SetEnabled(true);
                    App.Haptics.Tick();
                });
                pill.name = "bid-" + number;
                pill.SetEnabled(legal.Contains(number));
                numbers.Add(pill);
            }
            _choicesLanguage = Strings.Language;
            _choices = Ui.Box("bidding", Ui.Text(T("bidHelp"), "body center"), numbers, confirm);
            _table.Add(_choices);
            ShowFaceDown();
        }

        private void HideChoices()
        {
            _choices?.RemoveFromHierarchy();
            _choices = null;
        }

        private void Tap(CardView view)
        {
            if (!CanChoose) return;
            Card card = view.Card;
            if (_selected == view)
            {
                if (_choices == null && _chosen != null) PlayChosen();
                else Select(null);
                return;
            }
            TurnContext turn = _game.State.Turn;
            List<Move> moves = MoveRules.Legal(turn, card);
            if (moves.Count == 0)
            {
                Select(null);
                Explain(MoveRules.Validate(turn, Move.Throw(card)), card, null);
                return;
            }
            Select(view);
        }

        // ---- Dragging ----

        /// <summary>A move to offer before the others. The tutorial puts the one it teaches first.</summary>
        protected virtual bool Prefers(Move move) => false;

        private static bool Uses(Move move, int house) => move.HouseValue == house || move.RaisedFrom == house || (move.Kind == MoveKind.Capture && move.Card.Value == house);

        private void MoveCard(CardView view, PointerMoveEvent e)
        {
            if (_pressed != view) return;
            if (_dragged == null)
            {
                if (((Vector2)e.position - _pressAt).sqrMagnitude < DragStart * DragStart) return;
                if (!BeginDrag(view))
                {
                    _pressed = null;
                    return;
                }
            }
            if (!view.HasPointerCapture(e.pointerId)) view.CapturePointer(e.pointerId);
            DragTo(Aim(e.position));
        }

        private void ReleaseCard(CardView view, PointerUpEvent e)
        {
            _pressed = null;
            if (_dragged != view) return;
            Drop(Aim(e.position));
            if (view.HasPointerCapture(e.pointerId)) view.ReleasePointer(e.pointerId);
        }

        /// <summary>The card is shown above the finger, and its middle is what the player aims with.</summary>
        private static Vector2 Aim(Vector2 finger) => finger - new Vector2(0, DragLift);

        /// <summary>Lifts a card out of the hand and lights up everything on the table that it can be used with.</summary>
        internal bool BeginDrag(CardView view)
        {
            if (!CanChoose) return false;
            TurnContext turn = _game.State.Turn;
            List<Move> moves = MoveRules.Legal(turn, view.Card);
            Select(null);
            if (moves.Count == 0)
            {
                Explain(MoveRules.Validate(turn, Move.Throw(view.Card)), view.Card, null);
                return false;
            }
            (_dragged, _dragMoves) = (view, moves.OrderByDescending(Prefers).ToList());
            view.AddToClassList("card-drag");
            view.BringToFront();
            _table.AddToClassList("table-drop");
            foreach (KeyValuePair<Card, CardView> loose in _loose) loose.Value.EnableInClassList("card-hint", moves.Any(m => m.Loose.Contains(loose.Key)));
            foreach (KeyValuePair<int, HouseView> house in _houses) house.Value.EnableInClassList("house-hint", moves.Any(m => Uses(m, house.Key)));
            _pile.EnableInClassList("pile-hint", moves.Any(m => m.Kind == MoveKind.Capture));
            App.Haptics.Tick();
            return true;
        }

        /// <summary>The nearest place where a whole card fits inside the area.</summary>
        private static Vector2 Inside(Rect area, Vector2 middle)
        {
            Vector2 half = new Vector2(HandLayout.CardWidth, HandLayout.CardHeight) / 2 + Vector2.one * 4;
            return new Vector2(Mathf.Clamp(middle.x, area.xMin + half.x, area.xMax - half.x), Mathf.Clamp(middle.y, area.yMin + half.y, area.yMax - half.y));
        }

        /// <summary>Shows a hand card with its middle at this place of the screen.</summary>
        private void PutAt(CardView view, Vector2 middle)
        {
            Vector2 local = _hand.WorldToLocal(middle);
            view.style.translate = new Translate(local.x - view.layout.x - HandLayout.CardWidth / 2, local.y - view.layout.y - HandLayout.CardHeight / 2);
        }

        /// <param name="aim">Where the middle of the card is, in screen points.</param>
        internal void DragTo(Vector2 aim)
        {
            PutAt(_dragged, Inside(App.Root.worldBound, aim));
            Move move = MoveAt(aim, out _, out _, out bool pile);
            Mark(move);
            _pile.EnableInClassList("pile-target", pile && move != null);
        }

        /// <summary>
        /// On the table the card stays where it was put, with its move outlined, until the tick or the cross is tapped.
        /// On the own pile it picks up at once. Anywhere else it goes back to the hand.
        /// </summary>
        internal void Drop(Vector2 aim)
        {
            CardView view = _dragged;
            List<Move> moves = _dragMoves;
            Move move = MoveAt(aim, out Card? loose, out House house, out bool pile);
            EndDrag();
            if (move == null)
            {
                if (pile) Toast(T("whyNothingToPick", Strings.Name(view.Card)));
                else if (loose.HasValue) ExplainPair(view.Card, loose.Value);
                else if (house != null) Explain(MoveRules.WhyNot(_game.State.Turn, view.Card, house), view.Card, house);
                return;
            }
            if (pile && moves.Count(m => m.Kind == MoveKind.Capture) == 1)
            {
                Play(move);
                return;
            }
            // On a card or house the card lies a little lower, like on a real table, so what is under it stays readable.
            VisualElement under = loose.HasValue ? _loose[loose.Value] : house != null ? _houses[house.Value] : null;
            Vector2 spot = under == null ? aim : new Vector2(under.worldBound.center.x + PlacedShift.x, under.worldBound.yMax - HandLayout.CardHeight / 2 + PlacedShift.y);
            _placedAt = pile ? (Vector2?)null : Inside(_table.worldBound, spot);
            Select(view, move);
        }

        /// <summary>The move for a card held over this place. Null outside the table, and over a card or house it cannot be used with.</summary>
        private Move MoveAt(Vector2 aim, out Card? loose, out House house, out bool pile)
        {
            (loose, house) = (null, null);
            Rect own = _pile.worldBound;
            pile = new Rect(own.x - PileReach, own.y - PileReach, own.width + 2 * PileReach, own.height + 2 * PileReach).Contains(aim);
            if (pile) return _dragMoves.FirstOrDefault(m => m.Kind == MoveKind.Capture);
            if (!_table.worldBound.Contains(aim)) return null;
            foreach (KeyValuePair<Card, CardView> item in _loose)
            {
                if (!item.Value.worldBound.Contains(aim)) continue;
                loose = item.Key;
                return _dragMoves.FirstOrDefault(m => m.Loose.Contains(item.Key));
            }
            foreach (KeyValuePair<int, HouseView> item in _houses)
            {
                if (!item.Value.worldBound.Contains(aim)) continue;
                house = _shown.HouseOf(item.Key);
                return _dragMoves.FirstOrDefault(m => Uses(m, item.Key));
            }
            return _dragMoves[0];
        }

        private void EndDrag()
        {
            _dragged.RemoveFromClassList("card-drag");
            _dragged.style.translate = StyleKeyword.Null;
            _table.RemoveFromClassList("table-drop");
            foreach (CardView loose in _loose.Values) loose.RemoveFromClassList("card-hint");
            foreach (HouseView house in _houses.Values) house.RemoveFromClassList("house-hint");
            _pile.RemoveFromClassList("pile-hint");
            _pile.RemoveFromClassList("pile-target");
            Mark(null);
            _dragged = null;
            _dragEndFrame = Time.frameCount;
        }

        /// <summary>Raises a card and offers its move, with a tick and a cross. Several moves can be stepped through.</summary>
        private void Select(CardView view, Move chosen = null)
        {
            if (_hinted)
            {
                _hinted = false;
                RefreshStatus();
            }
            if (_selected != null)
            {
                _selected.RemoveFromClassList("card-chosen");
                _selected.style.translate = StyleKeyword.Null;
            }
            if (view != _selected || view == null) _placedAt = view != null && _selected == null ? _placedAt : null;
            if (_game.Phase != SessionPhase.HumanTurn || _game.State.Phase != MatchPhase.Bidding) HideChoices();
            _action.Clear();
            _selected = view;
            _chosen = null;
            Mark(null);
            if (view == null) return;
            view.AddToClassList("card-chosen");
            if (_placedAt.HasValue) PutAt(view, _placedAt.Value);
            App.Haptics.Tick();
            TurnContext turn = _game.State.Turn;
            List<Move> moves = MoveRules.Legal(turn, view.Card);
            Offer(moves, moves.Contains(chosen) ? chosen : moves.FirstOrDefault(Prefers) ?? moves[0]);
        }

        private void Offer(IReadOnlyList<Move> moves, Move move)
        {
            _chosen = move;
            Mark(move);
            Button cancel = Ui.IconButton(Glyph.Close, string.Empty, "btn-secondary", () => Select(null));
            Button play = Ui.IconButton(Glyph.Check, string.Empty, "btn-primary", PlayChosen);
            (cancel.name, play.name, play.userData) = ("cancel", "play", move);
            VisualElement what;
            if (moves.Count == 1) what = Ui.Text(Describe(move), "choice");
            else
            {
                int index = moves.ToList().IndexOf(move);
                CardView card = _selected;
                what = Ui.Button(Describe(move) + "  ·  " + (index + 1) + "/" + moves.Count, "choice choice-more", () => Select(card, moves[(index + 1) % moves.Count]));
                what.name = "next";
                _status.text = T("chooseHint");
                _hinted = true;
            }
            _action.Add(Ui.Box("row choice-bar", cancel, what, play));
        }

        private string Describe(Move move) => Strings.Describe(move, _shown.HouseOf(move.Card.Value) != null);

        private void PlayChosen()
        {
            if (_chosen != null && CanChoose) Play(_chosen);
        }

        private void Play(Move move)
        {
            if (!Accepts(0, move)) return;
            MoveError error = _game.Play(move);
            if (error != MoveError.None) Explain(error, move.Card, null);
        }

        /// <summary>With a card in hand chosen, a tap on the table picks the move that uses the tapped card.</summary>
        private void TapLoose(Card card)
        {
            if (!CanChoose || _selected == null) return;
            List<Move> moves = MoveRules.Legal(_game.State.Turn, _selected.Card);
            Move move = Next(moves.Where(m => m.Loose.Contains(card)).ToList());
            if (move == null) ExplainPair(_selected.Card, card);
            else if (!move.Equals(_chosen)) Select(_selected, move);
        }

        private void TapHouse(House house)
        {
            if (!CanChoose || _selected == null)
            {
                ShowHouse(house);
                return;
            }
            List<Move> moves = MoveRules.Legal(_game.State.Turn, _selected.Card);
            Move move = Next(moves.Where(m => m.HouseValue == house.Value || m.RaisedFrom == house.Value || (m.Kind == MoveKind.Capture && m.Card.Value == house.Value)).ToList());
            if (move == null) Explain(MoveRules.WhyNot(_game.State.Turn, _selected.Card, house), _selected.Card, house);
            else if (!move.Equals(_chosen)) Select(_selected, move);
        }

        private Move Next(List<Move> moves) => moves.Count == 0 ? null : moves[(moves.FindIndex(m => m.Equals(_chosen)) + 1) % moves.Count];

        /// <summary>Says in plain words which rule forbids the move.</summary>
        private void Explain(MoveError error, Card card, House house) => Explain(error, card, house?.Value ?? card.Value);

        /// <param name="value">The house the reason is about.</param>
        private void Explain(MoveError error, Card card, int value)
        {
            App.Haptics.Tick();
            Toast(Strings.Has("why" + error) ? T("why" + error, Strings.Rank(card.Value), Strings.Rank(error == MoveError.MustUseBid ? _game.State.Bid : value)) : T("whyOther"));
        }

        /// <summary>Says the real reason why a hand card cannot be used with a table card: the missing card for the house, not only "no".</summary>
        private void ExplainPair(Card card, Card loose)
        {
            (MoveError reason, int house) = MoveRules.WhyNot(_game.State.Turn, card, loose);
            int sum = card.Value + loose.Value;
            if (reason == MoveError.NeedCard) Toast(T("whyPairNeedCard", Strings.Name(card), Strings.Name(loose), Strings.Rank(house), house));
            else if (reason != MoveError.WrongTotal) Explain(reason, card, house == 0 ? card.Value : house);
            else if (card.Value != loose.Value && !House.IsValidValue(sum)) Toast(T("whyPairNoHouse", Strings.Name(card), Strings.Name(loose), sum));
            else Toast(T("notTogether", Strings.Name(card), Strings.Name(loose)));
            App.Haptics.Tick();
        }

        protected void Toast(string text)
        {
            _toast.text = text;
            _toast.style.display = DisplayStyle.Flex;
            _toast.BringToFront();
            _toastEnd?.Pause();
            _toastEnd = _toast.schedule.Execute(() => _toast.style.display = DisplayStyle.None);
            _toastEnd.ExecuteLater(ToastMs);
        }

        // ---- Information ----

        private void ShowHouse(House house)
        {
            VisualElement sets = Ui.Box("house-sets");
            foreach (IReadOnlyList<Card> set in house.Sets)
            {
                VisualElement row = Ui.Box("row house-set");
                foreach (Card card in set) row.Add(new CardView(card, Settings.FourColourCards, "mini"));
                row.Add(Ui.Text("= " + Strings.Rank(house.Value), "label"));
                sets.Add(row);
            }
            Ui.Sheet(App.Root, T("houseTitle", Strings.Rank(house.Value)),
                Ui.Text(T(house.IsPakka ? "housePakka" : "houseNormal"), "body"),
                sets,
                Ui.Text(T("houseOwners", string.Join(", ", house.Owners.Select(o => _game.Seats[o].Name))), "body"),
                Ui.Text(T("housePoints", house.Points), "body"));
        }

        private void ShowPlayer(int seat)
        {
            if (Paused) return;
            if (_remote != null && !_remote.Players[seat].IsBot) PlayerSheet.Show(App, _remote.Players[seat], seat, seat == _viewer, _muted);
            else if (_game.Seats[seat].IsHuman) Ui.Sheet(App.Root, _game.Seats[seat].Name, Ui.Text(T("cards", _counts[seat]), "body"));
            else Ui.Sheet(App.Root, _game.Seats[seat].Name, Ui.Text(T(_remote != null ? "botOnline" : "botInfo", T(_game.Seats[seat].Bot.ToString())), "body"));
        }

        private void OpenTalk()
        {
            if (Paused) return;
            VisualElement choices = Ui.Box("talk-choices");
            VisualElement sheet = Ui.Sheet(App.Root, T("talk"), choices, Ui.Text(T("talkInfo"), "caption"));
            foreach (TableTalk talk in Enum.GetValues(typeof(TableTalk)))
            {
                choices.Add(Ui.Button(T("say" + talk), "btn-small talk", () =>
                {
                    sheet.RemoveFromHierarchy();
                    App.Online.Say(talk, answer => { if (!answer.Flag("ok")) Toast(Strings.OnlineError(answer.Text("error"))); });
                }));
            }
        }

        private void OnSaid(int seat, TableTalk talk)
        {
            if (!_muted.Contains(seat) && seat >= 0 && seat < _seats.Length) _seats[seat].Speak(T("say" + talk));
        }

        // ---- Pause menu ----

        private void OpenPauseMenu()
        {
            VisualElement buttons = Ui.Box("menu-buttons", Ui.Button(T("continueGame"), "btn-primary", ClosePauseMenu), Ui.IconButton(Glyph.Book, T("rules"), "btn-secondary", ShowRules));
            if (_remote != null) buttons.Add(Ui.IconButton(Glyph.Flag, T("leaveGame"), "btn-danger", Leave));
            else buttons.Add(Ui.Button(T("home"), "btn-secondary", Leave));
            if (_remote == null && IsRealMatch)
            {
                buttons.Add(Ui.Button(T("restart"), "btn-secondary", () => ConfirmConcede(App.Restart, "restart")));
                buttons.Add(Ui.IconButton(Glyph.Flag, T("concede"), "btn-danger", () => ConfirmConcede(null, "concede")));
            }
            _pauseMenu = Ui.Box("overlay shield page",
                Ui.Header(T("menu"), ClosePauseMenu),
                Ui.Scroll(SettingsScreen.Content(App, () => { _pauseMenu.RemoveFromHierarchy(); OpenPauseMenu(); }, true).Prepend(buttons).ToArray()));
            _screen.Add(_pauseMenu);
        }

        /// <summary>Named as a dialog so the back button closes it.</summary>
        private void ShowRules()
        {
            VisualElement page = Ui.Box("overlay shield page");
            page.name = "dialog";
            page.Add(Ui.Header(T("rules"), page.RemoveFromHierarchy));
            page.Add(RulesScreen.Content());
            _screen.Add(page);
        }

        private void ClosePauseMenu()
        {
            _pauseMenu.RemoveFromHierarchy();
            _pauseMenu = null;
            // Language, theme and card colours may have changed.
            _table.Q<Felt>().RemoveFromHierarchy();
            var felt = new Felt(Settings.Theme);
            _table.Insert(0, felt);
            foreach (CardView view in _loose.Values) view.RemoveFromHierarchy();
            _loose.Clear();
            FillBar();
            BuildSeats();
            PlaceEverything();
            if (IsBusy) return;
            ShowState();
            if (_choicesLanguage != Strings.Language) HideChoices();
            if (_choices == null && _game.Phase == SessionPhase.HumanTurn && _game.State.Phase == MatchPhase.Bidding) ShowBidding();
        }

        /// <summary>Asks before leaving. A match on this phone is saved; a lesson has nothing to lose.</summary>
        private void Leave()
        {
            if (_remote != null) ConfirmLeaveOnline();
            else if (!IsRealMatch) App.ShowHome();
            else Ui.Dialog(App.Root, T("homeTitle"), T("homeBody"), T("continueGame"), "btn-primary", () => { if (_pauseMenu != null) ClosePauseMenu(); }, T("home"), () =>
            {
                App.SaveMatch();
                App.ShowHome();
            });
        }

        /// <param name="next">What to do afterwards, or null to show the result.</param>
        private void ConfirmConcede(Action next, string text) => Ui.Dialog(App.Root, T(text + "Title"), T(text + "Body"), T(text), "btn-danger", () =>
        {
            if (_finished) return;
            _finished = true;
            App.StopCoroutine(_loop);
            _game.Concede();
            if (next == null)
            {
                App.FinishMatch(_game, PlayedTime);
                return;
            }
            App.RecordResult((GameSession)_game);
            next();
        }, T("keepPlaying"));

        private void ConfirmLeaveOnline() => Ui.Dialog(App.Root, T("leaveTitle"), T("leaveBody", Strings.Amount(App.Online.Room?.Entry ?? 0)), T("leaveGame"), "btn-danger", () =>
        {
            if (_finished) return;
            _game.Concede();
            App.Online.CloseGame();
            App.ShowOnline();
        }, T("keepPlaying"));

        // ---- Parts ----

        /// <summary>A player's picture, name and number of cards. Tapping it shows the player's record.</summary>
        private sealed class SeatView : VisualElement
        {
            private const long BubbleMs = 3500;

            private readonly Label _info;
            private readonly Label _tag;
            private readonly Face _reaction = new Face();
            private readonly Label _bubble;
            private IVisualElementScheduledItem _hide;

            public SeatView(string name, int colour, bool ownTeam, Action onTap)
            {
                AddToClassList("seat");
                Portrait = new Portrait(name, colour, ownTeam);
                _info = Ui.Text(string.Empty, "seat-info");
                _tag = Ui.Text(string.Empty, "seat-tag");
                _bubble = Ui.Text(string.Empty, "bubble");
                _bubble.style.display = DisplayStyle.None;
                Add(Portrait);
                Add(Ui.Text(name, "seat-name"));
                Add(_info);
                Add(_tag);
                Add(_reaction);
                Add(_bubble);
                RegisterCallback<ClickEvent>(_ => onTap());
            }

            public Portrait Portrait { get; }

            public void Show(string info, string tag, bool turn, bool away)
            {
                _info.text = info;
                _info.style.display = info.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                _tag.text = tag;
                _tag.style.display = tag.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                Portrait.Show(turn);
                EnableInClassList("seat-turn", turn);
                EnableInClassList("seat-away", away);
            }

            public void React(Reaction reaction)
            {
                if (reaction != Reaction.None) _reaction.Show(reaction);
            }

            public void Speak(string text)
            {
                _bubble.text = text;
                _bubble.style.display = DisplayStyle.Flex;
                // In the player's own row the order is also the place.
                if (resolvedStyle.position == Position.Absolute) BringToFront();
                _hide?.Pause();
                _hide = schedule.Execute(() => _bubble.style.display = DisplayStyle.None);
                _hide.ExecuteLater(BubbleMs);
            }
        }

        /// <summary>A house: its value, whether it is pakka, its cards and a chip for each owner.</summary>
        private sealed class HouseView : VisualElement
        {
            public HouseView(House house, float available, bool fourColour, int ownSide, Func<int, string> nameOf)
            {
                usageHints = UsageHints.DynamicTransform;
                this.With("house table-item " + (house.IsPakka ? "house-pakka" : "house-normal"));
                Width = TableLayout.HouseWidth(house.Cards.Count, available);
                style.width = Width;
                style.height = TableLayout.HouseHeight;
                VisualElement head = Ui.Box("house-head", Ui.Text(Card.RankText(house.Value), "house-value"));
                if (house.IsPakka) head.Add(new Icon(Glyph.Lock, "house-lock"));
                head.Add(Ui.Box("grow"));
                foreach (int owner in house.Owners)
                    head.Add(Ui.Text(new System.Globalization.StringInfo(nameOf(owner)).SubstringByTextElements(0, 1).ToUpperInvariant(), "owner " + (MatchSettings.SideOf(owner) == ownSide ? "owner-own" : "owner-theirs")));
                Add(head);
                float step = TableLayout.HouseStep(house.Cards.Count, available);
                float left = (Width - TableLayout.HouseCardWidth - step * (house.Cards.Count - 1)) / 2 - 2;
                for (int i = 0; i < house.Cards.Count; i++)
                {
                    var card = new CardView(house.Cards[i], fourColour, "house-card") { pickingMode = PickingMode.Ignore };
                    card.style.left = left + i * step;
                    Add(card);
                }
                foreach (VisualElement child in Children()) child.pickingMode = PickingMode.Ignore;
            }

            public float Width { get; }
        }
    }
}
