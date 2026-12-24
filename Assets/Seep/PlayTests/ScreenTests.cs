using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Profile;
using Seep.Core.Randomness;
using Seep.Core.Session;
using Seep.Core.Table;
using Seep.Core.Tutorial;
using Seep.UI;
using Seep.UI.Screens;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Seep.PlayTests
{
    /// <summary>Drives the real screens and saves pictures to Builds/screens for visual review.</summary>
    public sealed class ScreenTests
    {
        private const string OutputFolder = "Builds/screens";
        private const int PixelScale = 2;

        private App _app;
        private RenderTexture _target;
        private string _save;

        [TearDown]
        public void TearDown()
        {
            if (_app != null) Object.DestroyImmediate(_app.gameObject);
            App.CaptureTarget = null;
            App.SavePathOverride = null;
            App.ServerOverride = null;
            App.WaitScale = 1;
            App.KeyboardHeight = OnScreenKeyboard.Height;
            if (_target != null) Object.DestroyImmediate(_target);
            foreach (string suffix in new[] { "", ".bak", ".bad", ".tmp" }) File.Delete(_save + suffix);
        }

        private IEnumerator Launch(int width = 390, int height = 844, float waitScale = 0.02f)
        {
            _save = Path.Combine(Application.temporaryCachePath, Path.GetRandomFileName());
            _target = new RenderTexture(width * PixelScale, height * PixelScale, 24);
            App.SavePathOverride = _save;
            App.CaptureTarget = _target;
            App.WaitScale = waitScale;
            _app = new GameObject("App").AddComponent<App>();
            Fit();
            _app.Data.Settings.TutorialOffered = true;
            _app.Data.Settings.Sound = false;
            _app.Data.Settings.Language = Language.English;
            _app.ApplySettings();
            _app.ShowHome();
            yield return Frames(3);
        }

        private void Fit() => _app.SetScale(App.ScaleFor(_target.width, _target.height, 160 * PixelScale));

        private IEnumerator KillAndReopen()
        {
            Object.DestroyImmediate(_app.gameObject);
            _app = new GameObject("App").AddComponent<App>();
            Fit();
            yield return Frames(3);
            Assert.That(_app.CurrentScreen, Is.InstanceOf<HomeScreen>());
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        private IEnumerator Capture(string name)
        {
            yield return new WaitForSecondsRealtime(0.15f);
            AssertTextFits(name);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _target;
            var image = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            RenderTexture.active = previous;
            Directory.CreateDirectory(OutputFolder);
            File.WriteAllBytes($"{OutputFolder}/{name}.png", image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }

        private void AssertTextFits(string screen)
        {
            foreach (TextElement text in _app.Root.Query<TextElement>().ToList())
            {
                if (string.IsNullOrEmpty(text.text) || text.resolvedStyle.display == DisplayStyle.None || text.contentRect.width <= 0) continue;
                if (text.resolvedStyle.whiteSpace == WhiteSpace.Normal || text.resolvedStyle.textOverflow == TextOverflow.Ellipsis) continue;
                float needed = text.MeasureTextSize(text.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                Assert.That(needed, Is.LessThanOrEqualTo(text.contentRect.width + 1.5f), $"'{text.text}' is cut off on {screen}");
            }
            foreach (Button button in _app.Root.Query<Button>().ToList())
                if (button.worldBound.width > 0 && button.resolvedStyle.visibility == Visibility.Visible && button.GetFirstAncestorOfType<ScrollView>() == null)
                    Assert.That((button.worldBound.width >= 47 || button.ClassListContains("pill") || button.ClassListContains("btn-tiny")) && button.worldBound.height >= 47, Is.True, $"a button on {screen} is too small to tap: {button.worldBound} {string.Join(" ", button.GetClasses())}");
        }

        /// <summary>The rules are ahead of the screen: the deal has to finish and new cards need a layout.</summary>
        private const int SettleFrames = 10;

        private IEnumerator Until(Func<bool> done, float seconds = 20)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "timed out");
                yield return null;
            }
            // New elements get their size one frame later.
            yield return Frames(2);
        }

        private static List<SeatConfig> Seats(string kinds) =>
            kinds.Select((k, i) => k == 'H' ? SeatConfig.Human(new[] { "Asha", "Bela", "Chand", "Dev" }[i]) : SeatConfig.Computer(new[] { "You", "Priya", "Ravi", "Kavita" }[i], BotLevel.Medium)).ToList();

        private void StartGame(string kinds, long seed, MatchMode mode = MatchMode.Normal, int dealer = -1) =>
            _app.StartRound(new SeededRandomSource(seed), Seats(kinds), new MatchSettings(kinds.Length, mode, dealer: dealer < 0 ? kinds.Length - 1 : dealer));

        private GameSession Session => (GameSession)((GameScreen)_app.CurrentScreen).Game;

        private bool MyTurn => _app.CurrentScreen is GameScreen && Session.Phase == SessionPhase.HumanTurn && Session.State.CurrentSeat == Session.VisibleSeat;

        /// <summary>Plays one turn as a sensible player would, without touching the screen.</summary>
        private void PlayTurn()
        {
            TableSnapshot s = Session.State;
            MoveError error = s.Phase == MatchPhase.Bidding ? Session.MakeBid(s.LegalBids[0])
                : Session.Play(MoveRules.Legal(s.Turn).OrderByDescending(m => m.Kind != MoveKind.Throw && m.Kind != MoveKind.Capture).ThenByDescending(m => m.Loose.Count).First());
            Assert.That(error, Is.EqualTo(MoveError.None));
        }

        // ---- Menus ----

        [Test]
        public void EveryLetterAndSuitSymbolHasAFont()
        {
            var fonts = Resources.Load<PanelSettings>("Panel").textSettings.fallbackFontAssets;
            Assert.That(fonts, Has.Count.EqualTo(2).And.None.Null);
            Assert.That(fonts.Any(f => f.HasCharacter('\u0A2A', tryAddCharacter: true)), "Gurmukhi");
            foreach (char suit in "\u2660\u2665\u2666\u2663") Assert.That(fonts.Any(f => f.HasCharacter(suit, tryAddCharacter: true)), $"suit {(int)suit:X}");
        }

        [UnityTest]
        public IEnumerator MenusFitInEveryLanguage([Values] Language language, [Values(360, 390)] int width)
        {
            yield return Launch(width, width == 360 ? 640 : 844);
            _app.Data.Settings.Language = language;
            _app.ApplySettings();
            foreach ((string name, Action show) in new (string, Action)[]
            {
                ("home", _app.ShowHome), ("solo", () => _app.ShowSetup(false)), ("family", () => _app.ShowSetup(true)),
                ("rules", _app.ShowRules), ("score", _app.ShowScore), ("settings", _app.ShowSettings), ("privacy", _app.ShowPrivacy), ("terms", _app.ShowTerms),
            })
            {
                show();
                yield return Capture($"{name}-{language}-{width}");
            }
        }

        [UnityTest]
        public IEnumerator EverySizeShowsTheWholeTable([Values("320x568", "412x1004", "800x1280")] string size)
        {
            int[] wh = size.Split('x').Select(int.Parse).ToArray();
            yield return Launch(wh[0], wh[1]);
            yield return Capture("home-" + size);
            StartGame("HBBB", 11);
            for (int turn = 0; turn < 8; turn++)
            {
                yield return Until(() => MyTurn);
                yield return Frames(SettleFrames);
                AssertNothingOverlaps();
                if (turn == 0) yield return Capture("bid-" + size);
                if (turn == 6) yield return Capture("game-" + size);
                PlayTurn();
            }
        }

        // ---- Playing ----

        [UnityTest]
        public IEnumerator SoloMatchPlaysToTheResult([Values(2, 4)] int players, [Values(360, 390)] int width)
        {
            yield return Launch(width, width == 360 ? 640 : 844);
            StartGame("H" + new string('B', players - 1), 11);
            int turns = 0;
            float end = Time.realtimeSinceStartup + 90;
            while (_app.CurrentScreen is GameScreen)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "match did not finish");
                if (MyTurn)
                {
                    turns++;
                    yield return Frames(SettleFrames);
                    AssertNothingOverlaps();
                    if (turns == 1) yield return Capture($"bid-{players}p-{width}");
                    if (turns == 7) yield return Capture($"game-{players}p-{width}");
                    PlayTurn();
                }
                yield return null;
            }
            Assert.That(turns, Is.GreaterThanOrEqualTo(12));
            Assert.That((_app.Data.Profile.Games, _app.Data.Match), Is.EqualTo((1, (SavedMatch)null)));
            yield return Capture($"result-{players}p-{width}");
            _app.ShowScore();
            yield return Capture($"score-after-{players}p-{width}");
        }

        /// <summary>Cards, houses and players must never cover each other, and everything must stay on the table.</summary>
        private void AssertNothingOverlaps()
        {
            VisualElement table = _app.Root.Q(className: "table");
            List<VisualElement> items = _app.Root.Query(className: "table-item").ToList(), seats = table.Query(className: "seat").ToList();
            Rect Shrunk(VisualElement e) => new Rect(e.worldBound.x + 1, e.worldBound.y + 1, e.worldBound.width - 2, e.worldBound.height - 2);
            for (int i = 0; i < items.Count; i++)
            {
                Rect r = Shrunk(items[i]);
                Assert.That(table.worldBound.Contains(r.min) && table.worldBound.Contains(r.max), Is.True, $"{r} leaves the table {table.worldBound}");
                foreach (VisualElement seat in seats) Assert.That(r.Overlaps(Shrunk(seat)), Is.False, $"a card covers a player: {r} {seat.worldBound}");
                for (int j = i + 1; j < items.Count; j++) Assert.That(r.Overlaps(Shrunk(items[j])), Is.False, $"{items.Count} items overlap");
            }
            VisualElement hand = _app.Root.Q(className: "hand");
            foreach (VisualElement card in _app.Root.Query(className: "hand-card").ToList())
                Assert.That(card.worldBound.xMin >= hand.worldBound.xMin - 1 && card.worldBound.xMax <= hand.worldBound.xMax + 1 && card.worldBound.yMax <= hand.worldBound.yMax + 1, Is.True, "the whole hand is on the screen");
        }

        [UnityTest]
        public IEnumerator BaaziShowsTheScoreBetweenDealsAndGoesOn()
        {
            yield return Launch();
            StartGame("HBBB", 21, MatchMode.Baazi);
            float end = Time.realtimeSinceStartup + 120;
            bool seen = false;
            while (_app.CurrentScreen is GameScreen)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "baazi did not finish");
                if (MyTurn) PlayTurn();
                if (_app.Root.Q<Button>("next") is Button next)
                {
                    if (!seen) yield return Capture("summary-390");
                    seen = true;
                    Press(next);
                }
                yield return null;
            }
            Assert.That(seen, Is.True, "the test needs a baazi of more than one deal");
            yield return Capture("result-baazi");
        }

        [UnityTest]
        public IEnumerator BidSelectPlayAndExplainByTouch()
        {
            yield return Launch();
            StartGame("HB", 4);
            yield return Until(() => MyTurn && _app.Root.Q<Button>("bid") != null);
            Button bid = _app.Root.Q<Button>("bid");
            Assert.That(bid.enabledSelf, Is.False, "nothing is chosen yet");
            Press(_app.Root.Q<Button>("bid-" + Session.State.LegalBids[0]));
            yield return Capture("bid-chosen");
            Press(bid);
            yield return Until(() => MyTurn && Session.State.Phase == MatchPhase.FirstTurn && Hand().Count == 4);
            yield return Frames(3);

            CardView wrong = Hand().First(v => MoveRules.Legal(Session.State.Turn, v.Card).Count == 0);
            Tap(wrong);
            yield return Frames(2);
            Label toast = _app.Root.Q<Label>(className: "toast");
            Assert.That(toast.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(toast.text, Does.StartWith("First turn: use your bid"));
            yield return Capture("why-not");
            Assert.That(Session.State.PlayCount, Is.Zero, "a refused move changes nothing");

            bool list = false, single = false;
            for (int turn = 0; turn < 24 && !(list && single); turn++)
            {
                yield return Until(() => MyTurn && Session.State.IsPlaying && Hand().Count == Session.State.Hand.Count);
                yield return Frames(3);
                int plays = Session.State.PlayCount;
                CardView card = Hand().Where(v => MoveRules.Legal(Session.State.Turn, v.Card).Count > 0).OrderByDescending(v => MoveRules.Legal(Session.State.Turn, v.Card).Count).First();
                bool many = MoveRules.Legal(Session.State.Turn, card.Card).Count > 1;
                Tap(card);
                yield return Frames(2);
                Assert.That(_app.Root.Q("choices") != null, Is.EqualTo(many));
                if (many && !list) yield return Capture("choices");
                if (!many && !single) yield return Capture("one-move");
                (list, single) = (list || many, single || !many);
                Press(_app.Root.Q<Button>("play"));
                Assert.That(Session.State.PlayCount, Is.EqualTo(plays + 1));
            }
            Assert.That(list && single, Is.True);
        }

        [UnityTest]
        public IEnumerator SortingChangesOnlyTheOrder()
        {
            yield return Launch();
            StartGame("HBBB", 3);
            for (int i = 0; i < 2; i++)
            {
                yield return Until(() => MyTurn);
                PlayTurn();
            }
            yield return Until(() => MyTurn && Hand().Count > 9);
            List<string> before = Hand().Select(v => v.Card.ToString()).ToList();
            Press(_app.Root.Q<Button>(className: "sort"));
            yield return Frames(3);
            List<string> after = Hand().Select(v => v.Card.ToString()).ToList();
            Assert.That(after, Is.EquivalentTo(before).And.Not.EqualTo(before));
            yield return Capture("sorted");
        }

        [UnityTest]
        public IEnumerator ABidderWithoutABidGetsARedeal()
        {
            long seed = 0;
            while (!HasRedeal(seed)) seed++;
            yield return Launch(waitScale: 1);
            StartGame("HBBB", seed);
            yield return Until(() => _app.Root.Q(className: "redeal") != null);
            Assert.That(_app.Root.Query(className: "redeal-card").ToList().Count, Is.EqualTo(4));
            yield return Capture("redeal");
            yield return Until(() => MyTurn);
            Assert.That(Session.State.LegalBids, Is.Not.Empty);
        }

        private static bool HasRedeal(long seed)
        {
            using var session = new GameSession(new MatchSettings(4, MatchMode.Normal, dealer: 3), Seats("HBBB"), new SeededRandomSource(seed));
            while (session.TryNextEvent(out GameEvent e))
                if (e.Kind == GameEventKind.Redeal) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator TutorialTeachesOnTheRealTable()
        {
            yield return Launch(360, 640);
            _app.ShowTutorial();
            var screen = (TutorialScreen)_app.CurrentScreen;
            yield return Until(() => MyTurn && _app.Root.Q<Button>("bid") != null);
            yield return Capture("tutorial-1");
            Press(_app.Root.Q<Button>("bid-11"));
            Press(_app.Root.Q<Button>("bid"));
            while (!screen.Tutorial.IsFinished)
            {
                int step = screen.Tutorial.Step;
                yield return Until(() => MyTurn && Hand().Count == Session.State.Hand.Count && _app.Root.Q("choices") == null);
                yield return Frames(3);
                Move lesson = screen.Tutorial.Lesson;
                Tap(Hand().First(v => v.Card == lesson.Card));
                yield return Frames(2);
                foreach (Button row in _app.Root.Query<Button>(className: "move").ToList())
                    if (lesson.Equals(row.userData)) Press(row);
                yield return Capture("tutorial-" + step);
                Press(_app.Root.Q<Button>("play"));
                Assert.That(screen.Tutorial.Step, Is.Not.EqualTo(step), "the lesson was accepted");
                yield return null;
            }
            yield return Until(() => _app.Root.Query<Button>().ToList().Any(b => b.text == Strings.Get("tutorialDone")));
            yield return Capture("tutorial-9");
            Click("tutorialDone");
            Assert.That(_app.CurrentScreen, Is.InstanceOf<HomeScreen>());
            Assert.That(_app.Data.Profile.Games, Is.Zero, "a lesson is not a game");
        }

        // ---- One phone for all ----

        [UnityTest]
        public IEnumerator SharedPhoneHidesEveryHandUntilConfirmed()
        {
            yield return Launch();
            StartGame("HHBB", 5);
            for (int turn = 0; turn < 6; turn++)
            {
                // The bidder plays the first turn as well, so the phone stays with them.
                if (turn != 1)
                {
                    yield return Until(() => _app.Root.Q(className: "shield") != null);
                    Assert.That(Hand(), Is.Empty);
                    Assert.That(Session.VisibleSeat, Is.EqualTo(GameSession.Nobody));
                    if (turn == 3) yield return Capture("shield");
                    Press(_app.Root.Q(className: "shield").Q<Button>());
                }
                yield return Until(() => MyTurn && Hand().Count > 0);
                if (turn == 2)
                {
                    _app.CurrentScreen.OnHidden();
                    Assert.That(Hand(), Is.Empty, "leaving the app hides the cards at once");
                    yield return Until(() => _app.Root.Q(className: "shield") != null);
                    Press(_app.Root.Q(className: "shield").Q<Button>());
                    yield return Until(() => MyTurn);
                }
                PlayTurn();
            }
        }

        // ---- Leaving and coming back ----

        [UnityTest]
        public IEnumerator AClosedMatchResumesAndCountsOnce([Values(1, 6, 11)] int turns)
        {
            yield return Launch();
            StartGame("HBBB", 1);
            for (int i = 0; i < turns; i++)
            {
                yield return Until(() => MyTurn);
                PlayTurn();
            }
            yield return Until(() => MyTurn);
            string before = Position(Session.State);
            yield return KillAndReopen();
            Assert.That(_app.Data.Profile.Games, Is.Zero);
            Click("playSolo");
            Assert.That(_app.Root.Q("dialog"), Is.Not.Null);
            if (turns == 6) yield return Capture("resume");
            Click("resumeYes");
            yield return Until(() => MyTurn);
            Assert.That(Position(Session.State), Is.EqualTo(before));
            float end = Time.realtimeSinceStartup + 60;
            while (_app.CurrentScreen is GameScreen)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end));
                if (MyTurn) PlayTurn();
                yield return null;
            }
            yield return KillAndReopen();
            Assert.That((_app.Data.Profile.Games, _app.Data.Match), Is.EqualTo((1, (SavedMatch)null)));
        }

        private static string Position(TableSnapshot s) => string.Join(" ", s.Hand.OrderBy(c => c.ToString())) + "/" + string.Join(" ", s.Table.Loose) + "/" + s.PlayCount + "/" + string.Join("-", s.Points);

        [UnityTest]
        public IEnumerator PauseConcedeAndRestart()
        {
            yield return Launch();
            StartGame("HBBB", 3);
            yield return Until(() => MyTurn);
            _app.Back();
            yield return Capture("pause");
            Click("concede");
            yield return Capture("concede");
            Click("keepPlaying");
            Assert.That(_app.Data.Profile.Games, Is.Zero);
            Click("restart");
            Press(_app.Root.Q("dialog").Q<Button>(className: "btn-danger"));
            yield return Until(() => MyTurn);
            Assert.That((_app.Data.Profile.Games, _app.Data.Profile.Conceded, Session.State.PlayCount), Is.EqualTo((1, 1, 0)), "a restart counts as conceded");
            _app.Back();
            yield return null;
            Click("home");
            Assert.That(_app.CurrentScreen, Is.InstanceOf<HomeScreen>());
            Assert.That(_app.Data.Match, Is.Not.Null, "going home keeps the game");
        }

        [UnityTest]
        public IEnumerator KeyboardNeverCoversTheNameBeingTyped()
        {
            const float keyboardDp = 300, visibleDp = 640 - keyboardDp;
            float keyboard = 0;
            yield return Launch(360, 640);
            App.KeyboardHeight = () => keyboard;
            _app.ShowSetup(true);
            yield return Frames(3);
            List<TextField> fields = _app.Root.Query<TextField>().ToList();
            Assert.That(fields, Has.Count.EqualTo(4));
            fields[3].Focus();
            keyboard = keyboardDp * PixelScale;
            foreach (TextField field in Enumerable.Reverse(fields))
            {
                field.Focus();
                yield return Frames(5);
                Assert.That(field.worldBound.yMax, Is.LessThanOrEqualTo(visibleDp));
            }
            Assert.That(_app.Root.Q<Button>("start").worldBound.yMax, Is.LessThanOrEqualTo(visibleDp), "start stays reachable");
        }

        // ---- Online, against the real server ----

        /// <summary>Needs a running server: SEEP_TEST_SERVER=http://127.0.0.1:port.</summary>
        [UnityTest]
        public IEnumerator OnlineFromTheFirstTapToTheResult()
        {
            App.ServerOverride = Environment.GetEnvironmentVariable("SEEP_TEST_SERVER");
            if (string.IsNullOrEmpty(App.ServerOverride)) Assert.Ignore("SEEP_TEST_SERVER is not set");
            yield return Launch();
            _app.Data.Profile.Name = "Asha";
            _app.Data.Settings.Players = 2;
            _app.Data.Settings.Mode = MatchMode.Normal;
            Click("playOnline");
            yield return Capture("online-consent");
            Click("terms");
            Assert.That(_app.CurrentScreen, Is.InstanceOf<DocumentScreen>());
            _app.Back();
            yield return Frames(3);
            Click("onlineFirstYes");
            yield return Until(() => _app.Online.Account != null);
            yield return Capture("online-home");
            long coins = _app.Online.Account.Coins;
            Press(_app.Root.Q<Button>("claim"));
            yield return Until(() => _app.Online.Account.Coins > coins);
            coins = _app.Online.Account.Coins;
            _app.ShowHistory();
            yield return Until(() => _app.Root.Query(className: "sum-row").ToList().Count == 2);
            yield return Capture("online-history");
            _app.Back();

            Press(_app.Root.Q<Button>("create"));
            yield return Until(() => _app.Online.Room != null);
            yield return Frames(3);
            yield return Capture("online-room");
            using var friend = new OnlineClient(new Uri(App.ServerOverride.Replace("http", "ws") + "/play"), null);
            friend.Connect("Bela");
            IEnumerator Both(Func<bool> done, float seconds = 20) => Until(() => { friend.Update(); return done(); }, seconds);
            yield return Both(() => friend.Account != null);
            friend.JoinRoom(_app.Online.Room.Code, null);
            yield return Both(() => friend.Room != null);
            friend.SetReady(true);
            yield return Both(() => _app.Root.Q<Button>("start")?.enabledSelf == true);
            yield return Capture("online-ready");
            Press(_app.Root.Q<Button>("start"));
            yield return Both(() => _app.CurrentScreen is GameScreen);
            Assert.That(_app.Online.Account.Coins, Is.EqualTo(coins - 500), "both players paid");

            int turns = 0;
            float end = Time.realtimeSinceStartup + 100;
            while (_app.CurrentScreen is GameScreen screen)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "online match did not finish");
                friend.Update();
                if (friend.Game != null)
                {
                    while (friend.Game.TryNextEvent(out _)) { }
                    PlayRemote(friend.Game);
                }
                if (screen.Game.Phase == SessionPhase.HumanTurn)
                {
                    if (++turns == 6)
                    {
                        friend.Say(TableTalk.NiceSeep);
                        yield return Both(() => _app.Root.Query<Label>(className: "bubble").ToList().Any(b => b.resolvedStyle.display == DisplayStyle.Flex));
                        yield return Capture("online-game");
                    }
                    PlayRemote(screen.Game);
                }
                yield return null;
            }
            Assert.That(turns, Is.GreaterThan(20));
            yield return Both(() => _app.Online.Account.Coins + friend.Account.Coins == coins + 10000);
            Assert.That(_app.Online.Account.Coins, Is.EqualTo(coins - 500).Or.EqualTo(coins).Or.EqualTo(coins + 500));
            Assert.That(_app.Online.Account.Coins + friend.Account.Coins, Is.EqualTo(coins + 10000), "no coin appears or gets lost");
            yield return Capture("online-result");
            Click("toRoom");
            yield return Both(() => _app.CurrentScreen is OnlineScreen);
            yield return Capture("online-again");
        }

        private static void PlayRemote(IGame game)
        {
            if (game.Phase != SessionPhase.HumanTurn) return;
            if (game.State.Phase == MatchPhase.Bidding) game.MakeBid(game.State.LegalBids[0]);
            else game.Play(MoveRules.Legal(game.State.Turn).OrderByDescending(m => m.Loose.Count).First());
        }

        // ---- Touch ----

        private List<CardView> Hand() => _app.Root.Query<CardView>(className: "hand-card").ToList();

        private static void Tap(VisualElement target)
        {
            using var click = ClickEvent.GetPooled();
            click.target = target;
            target.SendEvent(click);
        }

        private void Click(string key)
        {
            string text = Strings.Get(key);
            Button button = _app.Root.Query<Button>().Where(b => b.text == text || b.Query<Label>().ToList().Any(l => l.text == text)).Last();
            Assert.That(button, Is.Not.Null, text);
            Press(button);
        }

        private static void Press(Button button)
        {
            Assert.That(button, Is.Not.Null);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }
    }
}
