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
    /// every rule question is answered by <see cref="MoveRules"/>. This part runs the match; GameScreen.Table.cs draws it and
    /// GameScreen.Moves.cs lets the player play a card.
    /// </summary>
    internal partial class GameScreen : AppScreen
    {
        private const float MoveSeconds = 0.26f;
        private const float ShuffleSeconds = 0.8f;
        private const float DealGapSeconds = 0.09f;

        /// <summary>For all cards of a round together, however many there are.</summary>
        private const float DealSeconds = 2.4f;
        private const float CoinSeconds = 1.5f;
        private const int ShuffleCards = 10;
        private const float LookSeconds = 0.42f;
        private const float SaySeconds = 1.1f;
        private const float SeepSeconds = 1.8f;
        private const float RedealSeconds = 2.6f;
        private const float EndSeconds = 1.8f;
        private const double HurrySeconds = 10;

        /// <summary>A bot says something less often than a person may.</summary>
        private const int BotMessages = 1;
        private const double BotMessageSeconds = 25;

        private readonly IGame _game;
        private readonly RemoteGame _remote;
        private readonly int _viewer0;
        private readonly SeatView[] _seats;
        private readonly HashSet<int> _muted = new HashSet<int>();
        private readonly Dictionary<int, TalkLimit> _botLimits = new Dictionary<int, TalkLimit>();
        private readonly TalkLimit _ownLimit = new TalkLimit();

        private VisualElement _shield;
        private VisualElement _summary;
        private VisualElement _pauseMenu;
        private Coroutine _loop;

        private TableState _shown = TableState.Empty;
        private int[] _counts;
        private IReadOnlyList<int> _points;
        private int[] _seeps;
        private int _bid;
        private int _turn;
        private int _viewer;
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
            for (int seat = 0; seat < _seats.Length; seat++)
            {
                _botLimits[seat] = new TalkLimit(BotMessages, BotMessageSeconds);
                if (Settings.Muted.Contains(game.Seats[seat].Name) && seat != _viewer0) _muted.Add(seat);
            }
            if (_remote != null) _remote.Changed += OnChanged;
        }

        internal IGame Game => _game;
        internal bool IsReady { get; private set; }

        /// <summary>The own turn, and everything before it has been shown. The rules are ahead of the animation, so the phase alone is not enough.</summary>
        internal bool IsMyMove { get; private set; }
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

        /// <summary>False for a bid or a move that the lesson does not teach now.</summary>
        protected virtual bool Allows(int bid) => true;

        protected virtual bool Allows(Move move) => true;

        protected virtual bool ShowsNextTurn => true;

        /// <summary>False for a lesson: it is not saved, and it cannot be restarted or lost.</summary>
        protected virtual bool IsRealMatch => true;

        protected virtual void BeforeTurn() { }

        protected virtual void OnFinished() => App.FinishMatch(_game, PlayedTime);

        public override void OnBack()
        {
            if (_finished) return;
            if (_summary != null) Leave();
            else if (_pauseMenu != null) ClosePauseMenu();
            else if (_talk != null) CloseTalk();
            else if (_draft != null || _hint != null || _stack.Count > 0) Cancel();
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
            if (_talk != null) RefreshTalk();
            if (_remote == null) return;
            bool lost = App.Online.Connection != ConnectionState.Online;
            if (lost != _lost)
            {
                _lost = lost;
                if (lost) Cancel();
                RefreshCover();
            }
            ShowTime();
        }

        public override void Dispose()
        {
            _finished = true;
            Application.targetFrameRate = 60;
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
                        if (_settled == null) ShowState();
                        else RefreshStatus();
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
                        CloseTalk();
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
            App.Sounds.Play(draw || own || _game.IsPassAndPlay ? Sound.Seep : Sound.Lose);
            if (!draw && (own || _game.IsPassAndPlay) && !Settings.ReduceMotion) _table.Add(new Confetti());
            if (!draw) yield return CoinsToTheWinners(result.Winner);
            yield return Banner(text, draw || own || _game.IsPassAndPlay ? "banner-seep" : "banner-theirs", EndSeconds);
        }

        // ---- Coins ----

        private bool _paidShown;

        /// <summary>Online, before the first deal: everybody's entry goes to the middle, and the table says what can be won.</summary>
        private IEnumerator CoinsToTheTable()
        {
            RoomState room = _remote == null || _paidShown ? null : App.Online.Room;
            _paidShown = true;
            if (room == null || room.Entry <= 0 || _game.State.DealNumber > 1) yield break;
            VisualElement pot = Ui.Box("pot", new Icon(Glyph.Coin, "pot-coin", Palette.Gold), Ui.Text(T("prize") + " " + Strings.Amount(room.Prize), "pot-prize"), Ui.Text(T("coin_entry_fee") + " " + Strings.Amount(room.Entry), "pot-entry"));
            pot.style.top = Area.center.y - 56;
            _air.Add(pot);
            ScreenReader.Say(T("prize") + " " + Strings.Amount(room.Prize));
            App.Sounds.Play(Sound.Coins);
            yield return FlyCoins(Enumerable.Range(0, _seats.Length).Select(s => SeatRect(PlaceOf(s)).center).ToArray(), true);
            yield return Wait(CoinSeconds);
            pot.RemoveFromHierarchy();
        }

        private IEnumerator CoinsToTheWinners(int side)
        {
            RoomState room = _remote == null ? null : App.Online.Room;
            if (room == null || room.Entry <= 0) yield break;
            App.Sounds.Play(Sound.Coins);
            yield return FlyCoins(Enumerable.Range(0, _seats.Length).Where(s => MatchSettings.SideOf(s) == side).Select(s => SeatRect(PlaceOf(s)).center).ToArray(), false);
        }

        private IEnumerator FlyCoins(IReadOnlyList<Vector2> players, bool toTheMiddle)
        {
            if (Settings.ReduceMotion) yield break;
            const int each = 5;
            const float size = 24, gap = .06f, flight = .5f;
            Vector2 middle = Area.center - new Vector2(0, 34);
            var coins = new List<(VisualElement view, Vector2 from, Vector2 to, float start)>();
            foreach (Vector2 player in players)
                for (int i = 0; i < each; i++)
                {
                    var coin = new Icon(Glyph.Coin, "flying-coin", Palette.Gold);
                    coin.style.display = DisplayStyle.None;
                    _table.Add(coin);
                    coins.Add((coin, toTheMiddle ? player : middle, toTheMiddle ? middle : player, i * gap));
                }
            float speed = Mathf.Max(.01f, App.WaitScale), total = (flight + each * gap) * speed;
            for (float t = 0; t < total; t += Time.unscaledDeltaTime)
            {
                foreach ((VisualElement view, Vector2 from, Vector2 to, float start) in coins)
                {
                    float part = (t / speed - start) / flight;
                    view.style.display = part >= 0 && part < 1 ? DisplayStyle.Flex : DisplayStyle.None;
                    float eased = Mathf.SmoothStep(0, 1, Mathf.Clamp01(part));
                    Vector2 at = Vector2.Lerp(from, to, eased) - new Vector2(size / 2, size / 2 + Mathf.Sin(eased * Mathf.PI) * 26);
                    view.style.translate = new Translate(at.x, at.y);
                }
                yield return null;
            }
            foreach (var coin in coins) coin.view.RemoveFromHierarchy();
        }

        private void OnChanged() => _changed = true;

        private IEnumerator HumanTurn()
        {
            if (_viewer != _game.State.CurrentSeat)
            {
                _viewer = _game.State.CurrentSeat;
                BuildSeats();
                PlaceEverything();
            }
            _action = null;
            _settled = null;
            _marked = null;
            _sent = null;
            Forget();
            ShowState();
            PlaceHand();
            BeforeTurn();
            App.Sounds.Play(Sound.Turn);
            App.Haptics.Nudge();
            ScreenReader.Say(_title.text);
            _hurried = false;
            IsMyMove = true;
            Application.targetFrameRate = Mathf.Clamp(Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value), 60, 120);
            ShowTargets();
            if (_game.State.Phase == MatchPhase.Bidding) ShowBidding();
            else ShowTip();
            while (_game.Phase == SessionPhase.HumanTurn)
            {
                if (_pending != null) yield return HoldPickup();
                // Another player left or came back while this one is thinking.
                if (_changed) RefreshSeats();
                _changed = false;
                yield return null;
            }
            IsMyMove = false;
            Application.targetFrameRate = 60;
            HideBidding();
            Vector2? resting = _sent.HasValue ? _placedAt : null;
            Forget();
            _placedAt = resting;
            // The time may have run out while a tip or a hint was shown.
            ForgetNews();
            RefreshCover();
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
                    _action = null;
                    ShowHand(Array.Empty<Card>());
                    ShowTable(TableState.Empty);
                    (_counts, _points) = (new int[_seats.Length], e.Points);
                    _turn = e.Seat;
                    RefreshSeats();
                    RefreshStatus();
                    RefreshScore();
                    yield return CoinsToTheTable();
                    yield return AnimateDeal(e.Seat);
                    break;
                case GameEventKind.Redeal:
                    yield return ShowRedeal(e);
                    break;
                case GameEventKind.BidMade:
                    _bid = e.Value;
                    RefreshScore();
                    App.Sounds.Play(Sound.Place);
                    ShowTable(e.Table);
                    yield return Tell(T("bidMade", name, RankName(e.Value)), SaySeconds);
                    break;
                case GameEventKind.CardPlayed:
                    // The next event says what the card did and animates it.
                    break;
                case GameEventKind.Captured:
                    if (_settled != null && e.Seat == _viewer && _settled.Equals(e.Move)) ShowTable(e.Table);
                    else yield return AnimateCapture(e);
                    _settled = null;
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
                    yield return DealTheRest(e);
                    Take(e);
                    if (_game.VisibleSeat >= 0) RefreshHand();
                    RefreshSeats();
                    if (e.Value == 2) yield return Tell(T("secondHalf"), SaySeconds);
                    break;
                case GameEventKind.Leftovers:
                    App.Sounds.Play(Sound.Gather);
                    ShowTable(e.Table);
                    yield return Tell(T(MatchSettings.SideOf(e.Seat) == OwnSide ? "leftoversOwn" : "leftoversTheirs"), SaySeconds);
                    break;
                case GameEventKind.TurnChanged:
                    _turn = e.Seat;
                    RefreshStatus();
                    break;
                case GameEventKind.MatchOver:
                    App.Haptics.Thud();
                    break;
            }
            Take(e);
            LetBotsReact(e, before);
            RefreshSeats();
            RefreshScore();
        }

        private void Take(GameEvent e) => (_counts, _points) = (e.HandCounts.ToArray(), e.Points);

        /// <summary>At most one bot answers what happened, so the table stays calm and it is clear who is meant.</summary>
        private void LetBotsReact(GameEvent e, TableState before)
        {
            for (int i = 0; i < _seats.Length; i++)
            {
                int seat = (e.Seat + 1 + i) % _seats.Length;
                if (_game.Seats[seat].IsHuman || _muted.Contains(seat)) continue;
                TableTalk? talk = BotTalk.For(e, before, seat);
                if (talk.HasValue && _botLimits[seat].Allow(talk.Value, Time.realtimeSinceStartupAsDouble)) Hear(seat, talk.Value);
                else if (Face.Of(BotReactions.For(e, before, seat)) is TableTalk face) Hear(seat, face);
                else continue;
                return;
            }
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
            CloseTalk();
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
            CloseTalk();
            RefreshHand();
            TableSnapshot state = _game.State;
            string name = _game.Seats[state.CurrentSeat].Name;
            _shield = Ui.Box("overlay shield",
                Ui.Box("shield-body",
                    Ui.Box("hero shield-table", new Felt(Settings.Theme, Settings.Look == Look.Light),
                        new Portrait(name, ColourOf(state.CurrentSeat), MatchSettings.SideOf(state.CurrentSeat) == OwnSide),
                        Ui.Text(T("passTo", name), "title-small on-felt"),
                        Ui.Text(T("passBody", name), "body center on-felt")),
                    Ui.Button(T("ready", name), "btn-primary btn-big", _game.ConfirmShield)));
            _shield.name = "shield";
            _screen.Add(_shield);
            while (_game.Phase == SessionPhase.PrivacyShield) yield return null;
            _shield.RemoveFromHierarchy();
            _shield = null;
        }

        // ---- Menu ----

        private void OpenPauseMenu()
        {
            _kept = _pending != null;
            Cancel();
            CloseTalk();
            var small = new List<VisualElement>
            {
                Ui.IconButton(Glyph.Book, T("howToPlay"), "btn-secondary btn-small", ShowRules),
                Ui.IconButton(Glyph.Gear, T("settings"), "btn-secondary btn-small", ShowSettings),
            };
            Button sound = null;
            sound = Ui.IconButton(Glyph.Sound, string.Empty, "btn-secondary btn-small", () =>
            {
                Settings.Sound = !Settings.Sound;
                App.SettingsChanged();
                sound.Q<Label>().text = T("sound") + ": " + T(Settings.Sound ? "on" : "off");
            });
            sound.RemoveFromClassList("btn-icon");
            sound.AddToClassList("btn-row");
            sound.Add(Ui.Text(T("sound") + ": " + T(Settings.Sound ? "on" : "off"), "btn-text"));
            small.Add(sound);
            if (_remote == null && IsRealMatch) small.Add(Ui.IconButton(Glyph.Refresh, T("restart"), "btn-secondary btn-small", () => ConfirmConcede(App.Restart, "restart")));
            VisualElement buttons = Ui.Box("menu-buttons", Ui.Button(T("continueGame"), "btn-primary", ClosePauseMenu));
            for (int i = 0; i < small.Count; i += 2) buttons.Add(Ui.Box("pair", small.Skip(i).Take(2).ToArray()));
            if (_remote == null) buttons.Add(Ui.Button(T(IsRealMatch ? "saveHome" : "home"), "btn-secondary", GoHome));
            if (_remote != null) buttons.Add(Ui.IconButton(Glyph.Flag, T("leaveGame"), "btn-danger-quiet", Leave));
            else if (IsRealMatch) buttons.Add(Ui.IconButton(Glyph.Flag, T("giveUp"), "btn-danger-quiet", () => ConfirmConcede(null, "concede")));
            VisualElement menu = Ui.Box("overlay overlay-bottom", Ui.Box("panel sheet", buttons));
            menu.RegisterCallback<ClickEvent>(e => { if (e.target == menu) ClosePauseMenu(); });
            _pauseMenu = menu;
            _screen.Add(_pauseMenu);
        }

        /// <summary>Named as a dialog so the back button closes it.</summary>
        private void ShowPage(string title, Func<VisualElement> content)
        {
            VisualElement page = Ui.Box("overlay page");
            page.name = "dialog";
            page.Add(Ui.Header(T(title), page.RemoveFromHierarchy));
            page.Add(content());
            _screen.Add(page);
        }

        private void ShowRules() => ShowPage("howToPlay", () => RulesScreen.Content(App));

        private void ShowSettings() => ShowPage("settings", () => Ui.Scroll(SettingsScreen.Content(App, () =>
        {
            _screen.Q("dialog").RemoveFromHierarchy();
            ShowSettings();
        }, true)));

        private void ClosePauseMenu()
        {
            _pauseMenu.RemoveFromHierarchy();
            _pauseMenu = null;
            // Language, theme and card colours may have changed.
            Rebuild();
        }

        /// <summary>Asks before leaving. A match on this phone is saved; a lesson has nothing to lose.</summary>
        private void Leave()
        {
            if (_remote != null) ConfirmLeaveOnline();
            else if (!IsRealMatch) GoHome();
            else Ui.Dialog(App.Root, T("homeTitle"), T("homeBody"), T("continueGame"), "btn-primary", () => { if (_pauseMenu != null) ClosePauseMenu(); }, T("home"), GoHome);
        }

        private void GoHome()
        {
            if (IsRealMatch) App.SaveMatch();
            App.ShowHome();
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
            App.ShowHome();
        }, T("keepPlaying"));
    }
}
