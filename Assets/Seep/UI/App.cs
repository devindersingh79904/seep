using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Seep.Audio;
using Seep.Core.Bots;
using Seep.Core.Config;
using Seep.Core.Engine;
using Seep.Core.Logging;
using Seep.Core.Online;
using Seep.Core.Profile;
using Seep.Core.Randomness;
using Seep.Core.Session;
using Seep.Core.Tutorial;
using Seep.Haptics;
using Seep.Persistence;
using Seep.UI.Screens;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Seep.UI
{
    /// <summary>Composition root: loads the save, applies settings, and swaps screens.</summary>
    public sealed class App : MonoBehaviour
    {
        private const float MinimumWidthDp = 360;
        private const float MinimumHeightDp = 640;
        private const float ContentWidthDp = 560;
        private const float ContentHeightDp = 800;
        private const float LargeTextScale = 1.15f;
        private const float LargeTextFrom = 1.15f;
        private const float WideRatio = 1.15f;
        private const float BaselineDpi = 160;
        private const float KeyboardClosingSeconds = 0.4f;
        private const string TokenKey = "online.token";
        private const string RunningKey = "online.running";

        private static readonly Color32[] AvatarColours =
        {
            new Color32(0xB4, 0x53, 0x09, 255), new Color32(0x7E, 0x22, 0xCE, 255), new Color32(0x0F, 0x76, 0x6E, 255),
            new Color32(0x1D, 0x4E, 0xD8, 255), new Color32(0xBE, 0x18, 0x5D, 255), new Color32(0x47, 0x55, 0x69, 255),
        };

        // Android reports its Back button as Escape, pressed and released at once. Polling the key misses the first such press.
        private readonly InputAction _back = new InputAction(binding: "<Keyboard>/escape");
        private AppConfig _config;
        private ISaveStore _store;
        private PanelSettings _panel;
        private VisualElement _root;
        private VisualElement _safe;
        private AppScreen _screen;
        private IReadOnlyList<SeatConfig> _seats;
        private MatchSettings _match;
        private bool _firstSeatIsProfile;
        private string _link;
        private bool _onlineMatchRuns;
        private Rect _lastSafeArea;
        private Vector2Int _lastSize;
        private float _keyboardHeight;
        private float _keyboardSeen = float.NegativeInfinity;

        /// <summary>Overrides the save location (used by automated tests).</summary>
        public static string SavePathOverride { get; set; }

        /// <summary>Renders into a texture at 1 dp per pixel times this scale (used by automated screenshots).</summary>
        public static RenderTexture CaptureTarget { get; set; }

        /// <summary>Pixels covered by the on-screen keyboard (replaced by automated tests).</summary>
        internal static Func<float> KeyboardHeight { get; set; } = OnScreenKeyboard.Height;

        /// <summary>Overrides the game server (used by automated tests).</summary>
        public static string ServerOverride { get; set; }

        /// <summary>Closes the app (replaced by automated tests).</summary>
        internal static Action Quit { get; set; } = Application.Quit;

        /// <summary>Overrides where new versions come from (used by automated tests).</summary>
        internal static IUpdateSource UpdateSourceOverride { get; set; }

        /// <summary>Shortens pauses in automated tests.</summary>
        internal static float WaitScale { get; set; } = 1;

        public SaveData Data { get; private set; }
        public SoundPlayer Sounds { get; private set; }
        public HapticPlayer Haptics { get; private set; }
        internal PushNotifications Push { get; private set; }
        internal AppUpdates Updates { get; private set; }

        /// <summary>The connection to the game server, or null while there is no server.</summary>
        internal OnlineClient Online { get; private set; }

        internal string ServerAddress { get; private set; }
        internal AppScreen CurrentScreen => _screen;
        internal VisualElement Root => _root;

        /// <summary>The profile name, translated while the player has not chosen one.</summary>
        internal string PlayerName => Data.Profile.Name == PlayerProfile.DefaultName ? Strings.Get("defaultName") : Data.Profile.Name;

        internal static int AvatarColourCount => AvatarColours.Length;

        internal static Color AvatarColour(int index) => AvatarColours[index % AvatarColours.Length];

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            _config = Application.isEditor ? AppConfig.Load(".env") : new AppConfig();
            _store = new FileSaveStore(SavePathOverride ?? Path.Combine(Application.persistentDataPath, "save.txt"), new UnityLogger(_config));
            bool firstRun = !File.Exists(SavePathOverride ?? Path.Combine(Application.persistentDataPath, "save.txt"));
            Data = _store.Load();
            if (firstRun)
            {
                Data.Settings.Language = FirstLanguage(Application.systemLanguage);
                Data.Settings.Players = _config.DefaultPlayers;
                Data.Settings.LargeText = SystemTextScale() >= LargeTextFrom;
            }

            Sounds = new SoundPlayer(gameObject);
            Haptics = new HapticPlayer();
            Ui.Pressed = () => Sounds.Play(Sound.Tap);

            _panel = Instantiate(Resources.Load<PanelSettings>("Panel"));
            _panel.targetTexture = CaptureTarget;
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = _panel;
            _root = document.rootVisualElement;
            _root.styleSheets.Add(Resources.Load<StyleSheet>("App"));
            _root.AddToClassList("root");
            CardView.LoadFigures();
            _safe = Ui.Box("safe");
            _root.Add(_safe);

            ApplySettings();
            FitScreen();
            SetUpOnline();
            ShowHome();
            Updates = new AppUpdates(this, UpdateSourceOverride ?? PlayStore());
            Updates.Check();
            _back.Enable();
            Application.deepLinkActivated += OpenLink;
            if (!string.IsNullOrEmpty(Application.absoluteURL)) OpenLink(Application.absoluteURL);
            else if (_onlineMatchRuns && Online != null) PlayOnline();
        }

        private void Update()
        {
            Online?.Update();
            RememberOnlineMatch();
            Updates.Update();
            Push?.Update(Data.Settings.Notifications);
            _screen.Tick(Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime));
            float keyboard = KeyboardHeight();
            if (keyboard > 0) _keyboardSeen = Time.unscaledTime;
            if (_back.WasPerformedThisFrame()) BackPressed();
            if (Screen.safeArea != _lastSafeArea || _lastSize != new Vector2Int(Screen.width, Screen.height)) FitScreen();
            if (Mathf.Approximately(keyboard, _keyboardHeight)) return;
            _keyboardHeight = keyboard;
            FitBottom();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) _screen?.OnHidden();
        }

        private void OnApplicationPause(bool paused)
        {
            PushNotifications.SetVisible(!paused);
            if (!paused)
            {
                Updates?.Check();
                return;
            }
            _screen?.OnHidden();
            if (Data != null && !SaveMatch()) Save();
        }

        private void OnDestroy()
        {
            _back.Dispose();
            Application.deepLinkActivated -= OpenLink;
            _screen?.Dispose();
            Online?.Dispose();
            Updates?.Dispose();
            Ui.Pressed = null;
            if (_panel != null) Destroy(_panel);
        }

        /// <summary>Android closes the keyboard on Back and may already report it hidden; that press must not leave the page.</summary>
        private void BackPressed()
        {
            if (Time.unscaledTime - _keyboardSeen > KeyboardClosingSeconds) Back();
            else (_root.focusController?.focusedElement as VisualElement)?.Blur();
        }

        public void Back()
        {
            VisualElement dialog = _root.Q("dialog");
            // Nothing behind this question can be used, so Back leaves the app.
            if (dialog != null && Updates.IsRequired && !(_screen is GameScreen)) Quit();
            else if (dialog != null) dialog.RemoveFromHierarchy();
            else _screen.OnBack();
        }

        public bool Save() => _store.Save(Data);

        /// <summary>Applies preferences everywhere at once. Called at launch and after each change.</summary>
        public void ApplySettings()
        {
            GameSettings s = Data.Settings;
            Strings.Language = s.Language;
            Sounds.Enabled = s.Sound;
            Haptics.Enabled = s.Vibration;
            PushNotifications.SetTexts();
            foreach (TableTheme theme in Enum.GetValues(typeof(TableTheme)))
            {
                _root.EnableInClassList("theme-" + theme.ToString().ToLowerInvariant(), theme == s.Theme);
            }
            foreach (CardBackStyle back in Enum.GetValues(typeof(CardBackStyle)))
            {
                _root.EnableInClassList("backs-" + back.ToString().ToLowerInvariant(), back == s.CardBack);
            }
            bool light = s.Look == Look.Light;
            _root.EnableInClassList("look-light", light);
            (Color top, Color bottom) = Palette.Page(s.Theme);
            _root.style.backgroundImage = light ? new StyleBackground(StyleKeyword.None) : Gradients.Vertical(top, bottom);
            ShowIconsFor(light);
            FitScreen();
        }

        public void SettingsChanged()
        {
            bool soundOff = !Sounds.Enabled, vibrationOff = !Haptics.Enabled;
            ApplySettings();
            // Let the player hear or feel what they just switched on.
            if (soundOff) Sounds.Play(Sound.Turn);
            if (vibrationOff) Haptics.Nudge();
            Save();
        }

        public void ShowHome() => Show(new HomeScreen(this));

        internal IReadOnlyList<string> RandomNames(int count) => PlayerNames.PickRandom(count, _config.CreateRandom(), PlayerName);

        public void ShowSetup(bool family) => Show(new SetupScreen(this, family ? SetupScreen.Kind.Family : SetupScreen.Kind.Solo));

        public void ShowOnlineSetup() => Show(new SetupScreen(this, SetupScreen.Kind.Online));

        public void ShowRules() => Show(new RulesScreen(this));

        public void ShowScore() => Show(new ScoreScreen(this));

        public void ShowSettings() => Show(new SettingsScreen(this));

        public void ShowPrivacy() => Show(new DocumentScreen(this, "privacy", "Privacy", ShowSettings));

        public void ShowTerms() => Show(new DocumentScreen(this, "terms", "Terms", ShowSettings));

        public void ShowTutorial()
        {
            Data.Settings.TutorialOffered = true;
            Save();
            Show(new TutorialScreen(this, new TutorialMatch(PlayerName, RandomNames(1)[0], NewMatchLog())));
        }

        // ---- Online ----

        /// <summary>The running match, the room, or the online side of the home page.</summary>
        public void ShowOnline()
        {
            if (Online?.Game is { State: { IsOver: false } }) ResumeRemoteGame();
            else if (Online?.Room is { IsOver: false }) Show(new RoomScreen(this));
            else ShowHomeSide(true);
        }

        internal void ShowHomeSide(bool online)
        {
            Data.Settings.OnlineTab = online;
            Save();
            ShowHome();
        }

        public void ShowAccount() => Show(new AccountScreen(this));

        /// <param name="back">The page it was opened from.</param>
        public void ShowHistory(Action back) => Show(new HistoryScreen(this, back));

        /// <summary>Opens online play. The first time, the player confirms their age and accepts the policy.</summary>
        public void PlayOnline()
        {
            if (Online == null)
            {
                Ui.Dialog(_root, Strings.Get("online"), Strings.Get("onlineSoon"), Strings.Get("ok"), "btn-primary", () => { });
                return;
            }
            if (Data.Settings.OnlineAccepted)
            {
                EnterOnline();
                return;
            }
            VisualElement consent = Ui.Dialog(_root, Strings.Get("onlineFirstTitle"), Strings.Get("onlineFirstBody"), Strings.Get("onlineFirstYes"), "btn-primary", () =>
            {
                Data.Settings.OnlineAccepted = true;
                Save();
                EnterOnline();
            }, Strings.Get("cancel"));
            // Both can be read before agreeing. Back leads to this question again.
            void Link(string key, string resource) => consent.Q(className: "dialog").Add(Ui.Button(Strings.Get(key), "btn-quiet", () => { consent.RemoveFromHierarchy(); Show(new DocumentScreen(this, key, resource, () => { ShowHome(); PlayOnline(); })); }));
            Link("terms", "Terms");
            Link("privacy", "Privacy");
        }

        private void EnterOnline()
        {
            Online.Connect(PlayerName);
            ShowHomeSide(true);
            FollowLink();
        }

        private void SetUpOnline()
        {
            string server = ServerOverride ?? (Application.isEditor ? _config.ServerUrl : Resources.Load<TextAsset>("Server")?.text.Trim());
            if (string.IsNullOrEmpty(server)) return;
            ServerAddress = server.TrimEnd('/');
            string address = (server.StartsWith("https", StringComparison.Ordinal) ? "wss" + server.Substring(5) : "ws" + server.Substring(4)) + "/play";
            string token = ServerOverride == null ? PlayerPrefs.GetString(TokenKey, null) : null;
            Online = new OnlineClient(new Uri(address), string.IsNullOrEmpty(token) ? null : token, (level, text, correlation, user, file, line) => new UnityLogger(_config, correlation, user).Write(level, text, file, line));
            Push = new PushNotifications(Online);
            _onlineMatchRuns = ServerOverride == null && PlayerPrefs.GetInt(RunningKey) == 1;
            Online.TokenChanged += KeepToken;
            Online.SignedOut += () =>
            {
                ShowHome();
                Ui.Dialog(_root, Strings.Get("signedOutTitle"), Strings.Get("signedOutBody"), Strings.Get("ok"), "btn-primary", () => { });
            };
            Online.GameStarted += ShowRemoteGame;
            Online.Changed += () => _screen?.OnOnlineChanged();
        }

        /// <summary>Preferences are in the app's private storage, which is left out of Android's backup.</summary>
        private static void KeepToken(string token)
        {
            if (ServerOverride != null) return;
            if (token == null) PlayerPrefs.DeleteKey(TokenKey);
            else PlayerPrefs.SetString(TokenKey, token);
            PlayerPrefs.Save();
        }

        /// <summary>An app closed during an online match opens in that match again, because it goes on without the phone.</summary>
        private void RememberOnlineMatch()
        {
            if (ServerOverride != null || Online?.Connection != ConnectionState.Online) return;
            bool runs = Online.Game is { State: { IsOver: false } };
            if (runs == _onlineMatchRuns) return;
            _onlineMatchRuns = runs;
            PlayerPrefs.SetInt(RunningKey, runs ? 1 : 0);
            PlayerPrefs.Save();
        }

        internal void ResumeRemoteGame() => ShowRemoteGame(Online.Game);

        private void ShowRemoteGame(RemoteGame game)
        {
            SetSecure(false);
            // A question about leaving the room has no meaning any more when the match starts.
            if (_screen is RoomScreen) _root.Q("dialog")?.RemoveFromHierarchy();
            Show(new GameScreen(this, game));
        }

        /// <summary>"seepgame://room?code=K7M4QX" from a shared link, or "seepgame://login?code=..." after a login in the browser.</summary>
        private void OpenLink(string link)
        {
            _link = link;
            if (Online == null || _screen is GameScreen { Game: GameSession _ }) return;
            if (Online.Connection == ConnectionState.Online) FollowLink();
            else PlayOnline();
        }

        internal void FollowLink()
        {
            if (_link == null || Online?.Connection != ConnectionState.Online) return;
            var link = new Uri(_link);
            _link = null;
            string code = link.Query.StartsWith("?code=", StringComparison.Ordinal) ? link.Query.Substring(6) : string.Empty;
            if (!(_screen is OnlinePage page)) return;
            if (link.Host == "room") page.Join(code);
            if (link.Host == "login") page.FinishLogin(code, false);
        }

        // ---- On this phone ----

        /// <summary>Starts a new match, or first offers the unfinished one.</summary>
        public void Play(bool family)
        {
            // On a shared phone the names are needed first. Alone, one tap starts the game with the last options.
            void New()
            {
                if (family) ShowSetup(true);
                else StartSolo();
            }
            using GameSession saved = OpenSavedMatch();
            if (saved == null)
            {
                New();
                return;
            }
            string where = Strings.Get(saved.Engine.Settings.Mode == MatchMode.Baazi ? "resumeBaazi" : "resumeNormal", saved.Engine.DealNumber);
            string cost = Strings.Get(saved.IsPassAndPlay ? "resumeEnds" : "resumeCost");
            Ui.Dialog(_root, Strings.Get("resumeTitle"), where + " " + cost, Strings.Get("resumeYes"), "btn-primary", ResumeMatch, Strings.Get("newGame"), New);
        }

        internal void StartSolo() =>
            StartMatch(RandomNames(Data.Settings.Players - 1).Select(n => SeatConfig.Computer(n, Data.Settings.Level)).Prepend(SeatConfig.Human(PlayerName)).ToList());

        /// <summary>Continues the unfinished match exactly where it stopped.</summary>
        internal void ResumeMatch()
        {
            GameSession session = OpenSavedMatch();
            if (session == null) return;
            _seats = session.Seats;
            _match = session.Engine.Settings;
            _firstSeatIsProfile = FirstSeatIsProfile(_seats);
            ShowMatch(session, Data.Match.PlayedSeconds);
        }

        /// <summary>Null when there is no unfinished match. One that cannot be read is dropped; the score stays.</summary>
        internal GameSession OpenSavedMatch()
        {
            SavedMatch saved = Data.Match;
            if (saved == null) return null;
            var log = NewMatchLog();
            // In solo the first seat is the profile, whose name may have changed since.
            bool solo = saved.Seats.Count(s => s.IsHuman) == 1 && saved.Seats[0].IsHuman;
            IReadOnlyList<SeatConfig> seats = solo ? saved.Seats.Skip(1).Prepend(SeatConfig.Human(PlayerName)).ToList() : saved.Seats;
            if (GameSession.TryResume(saved, seats, _config.CreateRandom(), log, out GameSession session)) return session;
            log.Write(LogLevel.WARN, "saved match does not fit the rules, dropped");
            Data.Match = null;
            Save();
            return null;
        }

        /// <summary>Saves the match on screen together with the score. False when no match is on screen.</summary>
        internal bool SaveMatch()
        {
            if (!(_screen is GameScreen { Game: GameSession session } game) || _screen is TutorialScreen) return false;
            Data.Match = session.Save((int)game.PlayedTime.TotalSeconds);
            Save();
            return true;
        }

        private UnityLogger NewMatchLog() => new UnityLogger(_config, Guid.NewGuid().ToString("N").Substring(0, 8));

        private bool FirstSeatIsProfile(IReadOnlyList<SeatConfig> seats) => seats[0].IsHuman && seats[0].Name == PlayerName;

        public void StartMatch(IReadOnlyList<SeatConfig> seats)
        {
            using (GameSession unfinished = OpenSavedMatch())
            {
                unfinished?.Concede();
                if (unfinished != null) RecordResult(unfinished);
            }
            IRandomSource rng = _config.CreateRandom();
            StartRound(rng, seats, Data.Settings.ToMatchSettings(rng.NextNonNegativeBelow(seats.Count)));
        }

        /// <summary>Same players and options; the rules say who deals next.</summary>
        public void PlayAgain(int nextDealer) => StartRound(_config.CreateRandom(), _seats, _match.WithDealer(nextDealer));

        /// <summary>Same players and dealer, freshly shuffled.</summary>
        public void Restart() => StartRound(_config.CreateRandom(), _seats, _match);

        internal void StartRound(IRandomSource rng, IReadOnlyList<SeatConfig> seats, MatchSettings settings)
        {
            // The default name follows the language, which can change between rounds.
            _firstSeatIsProfile = ReferenceEquals(seats, _seats) ? _firstSeatIsProfile : FirstSeatIsProfile(seats);
            _seats = _firstSeatIsProfile ? seats.Skip(1).Prepend(SeatConfig.Human(PlayerName)).ToList() : seats;
            _match = settings;
            ShowMatch(new GameSession(settings, _seats, rng, NewMatchLog()), 0);
        }

        private void ShowMatch(GameSession session, int playedSeconds)
        {
            SetSecure(session.IsPassAndPlay);
            Show(new GameScreen(this, session, playedSeconds));
            session.Moved += () => SaveMatch();
            SaveMatch();
        }

        public void FinishMatch(IGame game, TimeSpan duration)
        {
            TableSnapshot end = game.State;
            var remote = game as RemoteGame;
            if (game is GameSession session) RecordResult(session);
            int nextDealer = (game as GameSession)?.Engine.NextMatchDealer ?? 0;
            Show(new ResultScreen(this, game.Seats, end.Result, end.Settings, duration, game.IsPassAndPlay ? -1 : game.HomeSeat, nextDealer, remote == null ? null : new OnlineResult(remote, Online)));
            if (remote != null) Online.CloseGame();
        }

        /// <summary>Only solo matches count towards the profile. The human always sits in seat 0.</summary>
        internal void RecordResult(GameSession session)
        {
            if (!session.Engine.IsOver) return;
            Data.Match = null;
            if (!session.IsPassAndPlay) Data.Profile.Record(session.Engine.Result, 0);
            Save();
        }

        private void Show(AppScreen screen)
        {
            _screen?.Dispose();
            _screen = screen;
            _safe.Clear();
            _safe.Add(screen.Build());
            if (!(screen is GameScreen)) SetSecure(false);
            if (screen is OnlinePage) FollowLink();
            FitWidth();
        }

        /// <summary>Uses real dp, shrunk on very small screens so the layout always has 360x640dp, and enlarged to fill tablets.</summary>
        private void FitScreen()
        {
            _lastSafeArea = Screen.safeArea;
            _lastSize = new Vector2Int(Screen.width, Screen.height);
            FitWidth();
            if (CaptureTarget != null) return;
            float scale = ScaleFor(_lastSafeArea.width, _lastSafeArea.height, Screen.dpi, Data.Settings.LargeText);
            SetScale(scale);
            _safe.style.paddingTop = (Screen.height - _lastSafeArea.yMax) / scale;
            FitBottom();
            _safe.style.paddingLeft = _lastSafeArea.xMin / scale;
            _safe.style.paddingRight = (Screen.width - _lastSafeArea.xMax) / scale;
        }

        /// <summary>Keeps the page above the system bar, or above the keyboard while it is open.</summary>
        private void FitBottom()
        {
            _safe.style.paddingBottom = Mathf.Max(CaptureTarget != null ? 0 : _lastSafeArea.yMin, _keyboardHeight) / _panel.scale;
            // Sheets stand on the lower edge of the screen, so they have to move up too.
            foreach (VisualElement sheet in _root.Children().Where(c => c.ClassListContains("overlay-bottom"))) sheet.style.bottom = _keyboardHeight / _panel.scale;
        }

        /// <summary>Upright pages stay narrow on a wide screen. The table, the room and everything held sideways use the whole width.</summary>
        private void FitWidth()
        {
            Vector2 size = CaptureTarget != null ? new Vector2(CaptureTarget.width, CaptureTarget.height) : _lastSafeArea.size;
            bool wide = size.x > size.y * WideRatio;
            _root.EnableInClassList("sideways", wide);
            _safe.EnableInClassList("safe-wide", wide && (_screen is GameScreen || _screen is RoomScreen));
        }

        /// <summary>Large text enlarges everything a step, as far as the smallest layout still fits.</summary>
        internal static float ScaleFor(float width, float height, float dpi, bool large = false)
        {
            (float low, float high) = (Mathf.Min(width, height), Mathf.Max(width, height));
            float step = large ? LargeTextScale : 1, real = Mathf.Max(1, dpi / BaselineDpi);
            float filling = Mathf.Min(low / ContentWidthDp, high / ContentHeightDp);
            // Upright there is more room below than sideways.
            int spare = !large ? 0 : width > height ? 20 : 40;
            float most = Mathf.Min(low / (MinimumWidthDp - spare), high / (MinimumHeightDp - spare * 1.5f));
            return Mathf.Min(Mathf.Max(real, filling) * step, most);
        }

        /// <summary>The text size chosen in the phone's own settings, 1 when it is not known.</summary>
        private static float SystemTextScale()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using AndroidJavaObject resources = activity.Call<AndroidJavaObject>("getResources");
            using AndroidJavaObject configuration = resources.Call<AndroidJavaObject>("getConfiguration");
            return configuration.Get<float>("fontScale");
#else
            return 1;
#endif
        }

        /// <summary>Dark signs in the phone's status bar on a light page, and light ones on a dark page.</summary>
        private static void ShowIconsFor(bool light)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const int lightStatusBar = 0x2000, lightNavigationBar = 0x10;
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                using AndroidJavaObject window = activity.Call<AndroidJavaObject>("getWindow");
                using AndroidJavaObject view = window.Call<AndroidJavaObject>("getDecorView");
                int flags = view.Call<int>("getSystemUiVisibility"), both = lightStatusBar | lightNavigationBar;
                view.Call("setSystemUiVisibility", light ? flags | both : flags & ~both);
                activity.Dispose();
            }));
#endif
        }

        internal void SetScale(float scale)
        {
            _panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            _panel.scale = scale;
        }

        private static IUpdateSource PlayStore()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new PlayStoreUpdates();
#else
            return null;
#endif
        }

        /// <summary>Unsupported system languages fall back to English.</summary>
        internal static Language FirstLanguage(SystemLanguage system) =>
            system == SystemLanguage.Hindi ? Language.Hindi : Application.isEditor || !IsPunjabi() ? Language.English : Language.Punjabi;

        /// <summary>Unity has no name for Punjabi, so the culture is asked.</summary>
        private static bool IsPunjabi() => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pa";

        /// <summary>Keeps shared-phone hands out of screenshots and the Android recent-apps view.</summary>
        private static void SetSecure(bool secure)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            const int flagSecure = 0x2000;
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                using AndroidJavaObject window = activity.Call<AndroidJavaObject>("getWindow");
                window.Call(secure ? "addFlags" : "clearFlags", flagSecure);
                activity.Dispose();
            }));
#endif
        }
    }

    /// <summary>One full-screen view.</summary>
    internal abstract class AppScreen : IDisposable
    {
        protected AppScreen(App app) => App = app;

        protected App App { get; }

        public abstract VisualElement Build();

        public virtual void OnBack() => App.ShowHome();

        /// <summary>The account, the room or the connection changed.</summary>
        public virtual void OnOnlineChanged() { }

        /// <summary>The app lost focus or was sent to the background.</summary>
        public virtual void OnHidden() { }

        /// <summary>Called every frame with the time since the last one, capped so time in the background is not counted.</summary>
        public virtual void Tick(float seconds) { }

        public virtual void Dispose() { }

        protected static string T(string key, params object[] args) => Strings.Get(key, args);
    }
}
