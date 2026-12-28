using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Config;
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
            App.Quit = Application.Quit;
            App.UpdateSourceOverride = null;
            foreach (string key in new[] { "update.later.version", "update.later.day" }) PlayerPrefs.DeleteKey(key);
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

        private void Fit() => _app.SetScale(App.ScaleFor(_target.width, _target.height, 160 * PixelScale, _app.Data.Settings.LargeText));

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
                bool hidden = false;
                for (VisualElement e = text; e != null; e = e.parent) hidden |= e.resolvedStyle.display == DisplayStyle.None;
                if (hidden || string.IsNullOrEmpty(text.text) || text.resolvedStyle.display == DisplayStyle.None || !(text.contentRect.width > 0)) continue;
                float longest = text.text.Split(' ', '\n').Max(word => text.MeasureTextSize(word, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x);
                if (text.resolvedStyle.whiteSpace == WhiteSpace.Normal) Assert.That(longest, Is.LessThanOrEqualTo(text.contentRect.width + 0.5f), $"a word of '{text.text}' is broken on {screen} {string.Join(" ", text.GetClasses())}");
                if (text.resolvedStyle.whiteSpace == WhiteSpace.Normal || text.resolvedStyle.textOverflow == TextOverflow.Ellipsis) continue;
                float needed = text.MeasureTextSize(text.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                Assert.That(needed, Is.LessThanOrEqualTo(text.contentRect.width + 1.5f), $"'{text.text}' is cut off on {screen} {string.Join(" ", text.GetClasses())} {text.worldBound} in {string.Join(" ", text.parent.GetClasses())} {text.parent.worldBound}");
            }
            Label title = _app.Root.Q(className: "turn-mine")?.Q<Label>(className: "turn-title");
            if (title != null && title.contentRect.width > 0)
                Assert.That(title.MeasureTextSize(title.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, Is.LessThanOrEqualTo(title.contentRect.width + 1.5f), $"'{title.text}' is cut off on {screen}");
            foreach (Label label in _app.Root.Query<Label>(className: "talk-label").ToList())
                Assert.That(label.worldBound.height, Is.LessThanOrEqualTo(label.parent.worldBound.height + 1), $"'{label.text}' is higher than its button on {screen}");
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

        private bool MyTurn => _app.CurrentScreen is GameScreen { IsMyMove: true } && Session.Phase == SessionPhase.HumanTurn && Session.State.CurrentSeat == Session.VisibleSeat;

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
        public IEnumerator MenusFitSidewaysAndWithLargeText([Values("640x360", "360x640", "320x568")] string size, [Values(Look.Dark, Look.Light)] Look look)
        {
            int[] wh = size.Split('x').Select(int.Parse).ToArray();
            yield return Launch(wh[0], wh[1]);
            _app.Data.Settings.LargeText = size == "360x640";
            _app.Data.Settings.Look = look;
            _app.ApplySettings();
            foreach ((string name, Action show) in new (string, Action)[]
            {
                ("solo", () => _app.ShowSetup(false)), ("family", () => _app.ShowSetup(true)), ("rules", _app.ShowRules), ("score", _app.ShowScore),
            })
            {
                show();
                yield return Capture($"menus-{name}-{size}-{look}");
                ScrollView scroll = _app.Root.Q<ScrollView>();
                scroll.scrollOffset = new Vector2(0, scroll.contentContainer.layout.height);
                yield return Capture($"menus-{name}-{size}-{look}-end");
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
            bool ended = false;
            float end = Time.realtimeSinceStartup + 90;
            while (_app.CurrentScreen is GameScreen)
            {
                ended |= _app.Root.Query<Label>(className: "banner").ToList().Any(b => new[] { "youWon", "youLost", "draw" }.Any(key => b.text == Strings.Get(key)));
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
            Assert.That(ended, Is.True, "the table says who won before the result page");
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
            // Every part of the page has its own place.
            List<VisualElement> parts = new[] { "game-bar", "table", "turn-bar", "hand", "talk", "lesson" }.Select(c => _app.Root.Q(className: c)).Where(e => e != null && e.resolvedStyle.display != DisplayStyle.None).ToList();
            foreach (VisualElement part in parts)
            {
                Rect r = Shrunk(part), page = _app.Root.worldBound;
                Assert.That(page.Contains(r.min) && page.Contains(r.max), Is.True, $"{part.GetClasses().First()} {r} leaves the page {page}");
                foreach (VisualElement other in parts.Where(o => o != part)) Assert.That(r.Overlaps(Shrunk(other)), Is.False, $"{part.GetClasses().First()} covers {other.GetClasses().First()}");
            }
            for (int i = 0; i < seats.Count; i++) for (int j = i + 1; j < seats.Count; j++) Assert.That(Shrunk(seats[i]).Overlaps(Shrunk(seats[j])), Is.False, "players overlap");
            VisualElement hand = _app.Root.Q(className: "hand");
            if (hand.resolvedStyle.display == DisplayStyle.None) return;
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

        /// <summary>The result and both buttons of the deal summary are on the screen in every direction, also with large text.</summary>
        [UnityTest]
        public IEnumerator TheDealSummaryFits([Values] Language language, [Values("360x640", "640x360", "915x412")] string size)
        {
            int[] wh = size.Split('x').Select(int.Parse).ToArray();
            yield return Launch(wh[0], wh[1]);
            (_app.Data.Settings.Language, _app.Data.Settings.LargeText) = (language, wh[0] != 915);
            _app.ApplySettings();
            Fit();
            StartGame("HBBB", 21, MatchMode.Baazi);
            float end = Time.realtimeSinceStartup + 60;
            while (_app.Root.Q<Button>("next") == null)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "the deal did not finish");
                if (MyTurn) PlayTurn();
                yield return null;
            }
            yield return Frames(SettleFrames);
            yield return Capture($"summary-{size}-{language}");
            Rect screen = _app.Root.worldBound;
            List<VisualElement> parts = _app.Root.Q(className: "summary").Query<Button>().ToList().Cast<VisualElement>().ToList();
            Assert.That(parts, Has.Count.EqualTo(2));
            parts.Add(_app.Root.Q(className: "summary"));
            parts.Add(_app.Root.Q(className: "summary").Q(className: "title-small"));
            foreach (Rect part in parts.Select(p => p.worldBound))
            {
                Assert.That(part.yMin, Is.GreaterThanOrEqualTo(screen.yMin), "cut off above");
                Assert.That(part.yMax, Is.LessThanOrEqualTo(screen.yMax), "cut off below");
            }
            Assert.That(_app.Root.Q(className: "summary").Q<ScrollView>().worldBound.height, Is.GreaterThan(80), "the points can be read");
        }

        /// <summary>The whole point of the redesign: one tap bids, one tap plays, and only a real choice is asked.</summary>
        [UnityTest]
        public IEnumerator OneTapBidsAndOneTapPlays()
        {
            yield return Launch();
            StartGame("HB", 4);
            yield return Until(() => MyTurn && _app.Root.Q<Button>("bid-9") != null);
            for (int value = 9; value <= 13; value++) Assert.That(_app.Root.Q<Button>("bid-" + value).enabledSelf, Is.EqualTo(Session.State.LegalBids.Contains(value)));
            _app.Back();
            yield return Frames(3);
            VisualElement menu = _app.Root.Q(className: "menu-buttons");
            Assert.That(menu, Is.Not.Null, "the menu opens while bidding");
            Assert.That(menu.worldBound.width, Is.GreaterThan(_app.Root.worldBound.width * 0.85f), "the menu uses the whole width");
            _app.Back();
            yield return Frames(3);
            Press(_app.Root.Q<Button>("bid-" + Session.State.LegalBids[0]));
            Assert.That(Session.State.Phase, Is.EqualTo(MatchPhase.FirstTurn), "one tap is the bid");
            yield return Until(() => MyTurn && Hand().Count == 4);
            yield return Frames(3);

            CardView wrong = Hand().First(v => MoveRules.Legal(Session.State.Turn, v.Card).Count == 0);
            Tap(wrong);
            yield return Frames(2);
            VisualElement cover = _app.Root.Q(className: "cover");
            Assert.That(cover.ClassListContains("cover-reason") && cover.resolvedStyle.display == DisplayStyle.Flex, Is.True);
            Assert.That(cover.Q<Label>().text, Does.StartWith("First turn: use your bid"));
            yield return Capture("why-not");
            Assert.That(Session.State.PlayCount, Is.Zero, "a refused move changes nothing");

            bool asked = false, once = false;
            for (int turn = 0; turn < 24 && !(asked && once); turn++)
            {
                yield return Until(() => MyTurn && Session.State.IsPlaying && Hand().Count == Session.State.Hand.Count);
                yield return Frames(3);
                int plays = Session.State.PlayCount;
                CardView card = Hand().Where(v => MoveRules.Legal(Session.State.Turn, v.Card).Count > 0).OrderByDescending(v => (MoveDraft.Start(Session.State.Turn, v.Card).Decided == null) != asked).First();
                Move decided = MoveDraft.Start(Session.State.Turn, card.Card).Decided;
                Tap(card);
                if (decided?.Kind == MoveKind.Capture) yield return Until(() => Session.State.PlayCount > plays);
                else Assert.That(Session.State.PlayCount, Is.EqualTo(decided != null ? plays + 1 : plays), "one tap plays a move with one meaning");
                if (decided != null)
                {
                    once = true;
                    continue;
                }
                yield return Frames(3);
                List<Button> choices = _app.Root.Query<Button>("choice").ToList();
                Assert.That(choices, Has.Count.GreaterThan(1));
                Assert.That(choices.Select(c => c.text).Distinct().Count(), Is.EqualTo(choices.Count), "every choice says something else");
                if (!asked) yield return Capture("choices");
                asked = true;
                Press(choices[0]);
                Assert.That(Session.State.PlayCount, Is.EqualTo(plays + 1), "the choice is played at once");
            }
            Assert.That(asked && once, Is.True);
        }

        [UnityTest]
        public IEnumerator OneTapOnPlayStartsAGame()
        {
            yield return Launch();
            Press(_app.Root.Q<Button>("playSolo"));
            yield return Until(() => MyTurn || Session.Phase == SessionPhase.BotTurn);
            Assert.That(Session.Seats, Has.Count.EqualTo(_app.Data.Settings.Players));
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
            List<string> Order() => Hand().OrderBy(v => Mathf.Round(v.worldBound.y / 20)).ThenBy(v => v.worldBound.x).Select(v => v.Card.ToString()).ToList();
            yield return Frames(SettleFrames);
            List<string> before = Order();
            Press(_app.Root.Q<Button>(className: "sort"));
            yield return new WaitForSecondsRealtime(0.3f);
            List<string> after = Order();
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
            yield return Frames(2);
            foreach (VisualElement seat in _app.Root.Q(className: "table").Query(className: "seat").ToList()) Assert.That(seat.worldBound.Overlaps(_app.Root.Q(className: "redeal").worldBound), Is.False, "no player is covered");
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
            yield return Until(() => MyTurn && _app.Root.Q<Button>("bid-11") != null);
            yield return Capture("tutorial-1");
            Press(_app.Root.Q<Button>("bid-11"));
            while (!screen.Tutorial.IsFinished)
            {
                int step = screen.Tutorial.Step;
                yield return Until(() => MyTurn && Hand().Count == Session.State.Hand.Count);
                yield return Frames(3);
                yield return Capture("tutorial-" + step);
                AssertNothingOverlaps();
                Tap(Hand().First(v => v.Card == screen.Tutorial.Lesson.Card));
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
                yield return Frames(SettleFrames);
                AssertNothingOverlaps();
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
            if (turns == 6) yield return Capture("resume-row");
            if (turns == 1) Press(_app.Root.Q<Button>("resume"));
            else
            {
                Press(_app.Root.Q<Button>("playSolo"));
                Assert.That(_app.Root.Q("dialog"), Is.Not.Null);
                if (turns == 6) yield return Capture("resume");
                Click("resumeYes");
            }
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
            Click("giveUp");
            yield return Capture("concede");
            Click("keepPlaying");
            Assert.That(_app.Data.Profile.Games, Is.Zero);
            Click("restart");
            Press(_app.Root.Q("dialog").Q<Button>(className: "btn-danger"));
            yield return Until(() => MyTurn);
            Assert.That((_app.Data.Profile.Games, _app.Data.Profile.Conceded, Session.State.PlayCount), Is.EqualTo((1, 1, 0)), "a restart counts as conceded");
            _app.Back();
            yield return null;
            Click("saveHome");
            Assert.That(_app.CurrentScreen, Is.InstanceOf<HomeScreen>());
            Assert.That(_app.Data.Match, Is.Not.Null, "going home keeps the game");
        }

        [UnityTest]
        public IEnumerator BackOnHomeAsksBeforeClosingTheApp()
        {
            int quits = 0;
            App.Quit = () => quits++;
            yield return Launch();
            _app.Back();
            yield return Capture("exit-confirm");
            Assert.That((quits, _app.Root.Q("dialog") != null), Is.EqualTo((0, true)));
            _app.Back();
            Assert.That((quits, _app.Root.Q("dialog") != null), Is.EqualTo((0, false)), "a second press closes only the question");
            _app.Back();
            Click("continueGame");
            Assert.That((quits, _app.Root.Q("dialog") != null), Is.EqualTo((0, false)));
            _app.Back();
            Click("exit");
            Assert.That(quits, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator NothingMovesWhileTheMenuIsOpen([Values(true, false)] bool ownTurn)
        {
            yield return Launch(waitScale: 0.3f);
            StartGame("HBBB", 3);
            for (int i = 0; i < 2; i++)
            {
                yield return Until(() => MyTurn);
                PlayTurn();
            }
            yield return Until(() => ownTurn ? MyTurn : Session.Phase == SessionPhase.BotTurn);
            _app.Back();
            // An animation that has already begun may end first.
            yield return new WaitForSecondsRealtime(0.5f);
            string before = Position(Session.State);
            TimeSpan played = ((GameScreen)_app.CurrentScreen).PlayedTime;
            yield return new WaitForSecondsRealtime(2);
            Assert.That((Position(Session.State), ((GameScreen)_app.CurrentScreen).PlayedTime), Is.EqualTo((before, played)));
            Click("continueGame");
            yield return Until(() => MyTurn);
            Assert.That(((GameScreen)_app.CurrentScreen).PlayedTime, Is.GreaterThan(played));
            if (ownTurn) Assert.That(Position(Session.State), Is.EqualTo(before));
            PlayTurn();
        }

        [UnityTest]
        public IEnumerator ANewLanguageReachesTheOpenBid()
        {
            yield return Launch();
            StartGame("HB", 4);
            yield return Until(() => MyTurn && _app.Root.Q<Button>("bid-9") != null);
            _app.Back();
            yield return Frames(2);
            _app.Data.Settings.Language = Language.Hindi;
            _app.SettingsChanged();
            _app.Back();
            yield return Frames(3);
            Assert.That(_app.Root.Q<Label>(className: "turn-title").text, Is.EqualTo(Strings.Get("yourBid")));
            Assert.That(_app.Root.Q<Label>(className: "turn-next").text, Is.EqualTo(Strings.Get("bidTap")));
            Assert.That(_app.Root.Query<Button>("bid-9").ToList(), Has.Count.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator BackClosesOneThingAtATime()
        {
            yield return Launch();
            StartGame("HBBB", 3);
            yield return Until(() => MyTurn);
            _app.Back();
            yield return Frames(2);
            Click("howToPlay");
            yield return Frames(2);
            Assert.That(_app.Root.Q("dialog"), Is.Not.Null);
            _app.Back();
            Assert.That((_app.Root.Q("dialog") == null, _app.Root.Q(className: "menu-buttons") != null), Is.EqualTo((true, true)), "the menu stays open");
            _app.Back();
            yield return Frames(2);
            Assert.That((_app.CurrentScreen is GameScreen, _app.Root.Q(className: "menu-buttons") == null), Is.EqualTo((true, true)));
        }

        [UnityTest]
        public IEnumerator BackOnTheDealSummaryAsksToLeave()
        {
            yield return Launch();
            StartGame("HB", 2, MatchMode.Baazi);
            while (_app.Root.Q<Button>("next") == null)
            {
                Assert.That(_app.CurrentScreen, Is.InstanceOf<GameScreen>(), "the test needs a baazi of more than one deal");
                if (MyTurn) PlayTurn();
                yield return null;
            }
            _app.Back();
            yield return Capture("summary-back");
            Assert.That(_app.Root.Q("dialog"), Is.Not.Null);
            Click("continueGame");
            Assert.That((_app.Root.Q("dialog") == null, _app.Root.Q<Button>("next") != null), Is.EqualTo((true, true)));
            Press(_app.Root.Q<Button>("next"));
            yield return Until(() => MyTurn);
            Assert.That(Session.State.DealNumber, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator EveryCardOfAFullHandCanBeTapped([Values("320x568", "360x640", "390x844", "800x1280")] string size)
        {
            int[] wh = size.Split('x').Select(int.Parse).ToArray();
            yield return Launch(wh[0], wh[1]);
            StartGame("BHBB", 3);
            yield return Until(() => MyTurn && Session.State.Hand.Count == 12 && Hand().Count == 12);
            yield return Frames(SettleFrames);
            Rect screen = _app.Root.worldBound;
            List<CardView> hand = Hand();
            for (int i = 0; i < hand.Count; i++)
            {
                Rect card = hand[i].worldBound;
                Assert.That(card.xMin >= screen.xMin && card.xMax <= screen.xMax && card.yMax <= screen.yMax, Is.True, "inside the screen");
                // The corner with the rank and suit is the part that a neighbour never covers.
                VisualElement hit = _app.Root.panel.Pick(new Vector2(card.xMin + 24, card.yMin + 24));
                while (hit != null && !(hit is CardView)) hit = hit.parent;
                Assert.That(hit, Is.SameAs(hand[i]), $"card {i} is covered");
                if (i + 1 < hand.Count && hand[i + 1].worldBound.yMin == card.yMin) Assert.That(hand[i + 1].worldBound.xMin - card.xMin, Is.GreaterThanOrEqualTo(47.9f));
            }
            yield return Capture("full-hand-" + size);
        }

        [UnityTest]
        public IEnumerator ATipNeverCostsATap()
        {
            yield return Launch(360, 640);
            _app.Data.Settings.TipsSeen = 0;
            StartGame("HBBB", 3);
            yield return Until(() => MyTurn);
            PlayTurn();
            yield return Until(() => MyTurn && _app.Root.Q(className: "cover-tip") != null);
            yield return Frames(SettleFrames);
            yield return Capture("tip");
            Press(_app.Root.Q<Button>("hint-tip"));
            Assert.That(_app.Root.Q<Button>("play"), Is.Not.Null, "the light bulb works while a tip is shown");
            Press(_app.Root.Q<Button>("play"));
            int tips = 0;
            for (int turn = 0; turn < 6; turn++)
            {
                yield return Until(() => MyTurn && Hand().Count == Session.State.Hand.Count);
                yield return Frames(3);
                bool tip = _app.Root.Q(className: "cover-tip") != null;
                CardView card = Hand().FirstOrDefault(v => MoveRules.Legal(Session.State.Turn, v.Card).Count > 0 && MoveDraft.Start(Session.State.Turn, v.Card).Decided != null);
                if (!tip || card == null)
                {
                    PlayTurn();
                    continue;
                }
                tips++;
                int plays = Session.State.PlayCount;
                Tap(card);
                Assert.That(Session.State.PlayCount, Is.EqualTo(plays + 1), "a card can be played over a tip at once");
            }
            Assert.That(tips, Is.GreaterThan(0));
        }

        [UnityTest]
        public IEnumerator NothingCanBePlayedOnAnotherPlayersTurn()
        {
            yield return Launch(waitScale: 0.3f);
            StartGame("HBBB", 3);
            for (int i = 0; i < 2; i++)
            {
                yield return Until(() => MyTurn);
                PlayTurn();
            }
            yield return Until(() => Session.Phase == SessionPhase.BotTurn && Hand().Count > 0);
            int cards = Session.State.Hand.Count;
            Tap(Hand()[0]);
            Assert.That(Table.BeginDrag(Hand()[0]), Is.False);
            Assert.That((Session.State.Hand.Count, _app.Root.Q("choice")), Is.EqualTo((cards, (VisualElement)null)));
        }

        [UnityTest]
        public IEnumerator TheLightBulbShowsAGoodMoveAndPlaysIt()
        {
            yield return Launch(360, 640);
            StartGame("HBBB", 3);
            yield return Until(() => MyTurn);
            yield return Frames(SettleFrames);
            Press(_app.Root.Q<Button>("hint"));
            yield return Capture("hint-bid");
            Press(_app.Root.Q<Button>("play"));
            Assert.That(Session.State.Phase, Is.EqualTo(MatchPhase.FirstTurn));
            for (int i = 0; i < 3; i++)
            {
                yield return Until(() => MyTurn && Hand().Count == Session.State.Hand.Count);
                yield return Frames(SettleFrames);
                int plays = Session.State.PlayCount;
                Press(_app.Root.Q<Button>("hint"));
                yield return Frames(3);
                Assert.That(_app.Root.Q(className: "cover").Query<Label>().ToList().All(l => l.text.Length > 0), Is.True);
                if (i == 2) yield return Capture("hint");
                AssertNothingOverlaps();
                Press(_app.Root.Q<Button>("play"));
                Assert.That(Session.State.PlayCount, Is.EqualTo(plays + 1));
            }
            _app.Data.Settings.Hints = false;
            _app.ShowHome();
            StartGame("HBBB", 3);
            Assert.That(_app.Root.Q("hint").ClassListContains("hidden"), Is.True, "hints can be switched off");
        }

        [UnityTest]
        public IEnumerator LeavingTheTutorialKeepsTheSavedGameAndTheScore()
        {
            yield return Launch();
            StartGame("HBBB", 3);
            yield return Until(() => MyTurn);
            _app.ShowHome();
            Assert.That(_app.Data.Match, Is.Not.Null);
            _app.ShowTutorial();
            yield return Until(() => MyTurn);
            _app.Back();
            yield return Capture("pause-tutorial");
            string[] texts = _app.Root.Q(className: "menu-buttons").Query<Label>().ToList().Select(l => l.text).Concat(_app.Root.Q(className: "menu-buttons").Query<Button>().ToList().Select(b => b.text)).ToArray();
            Assert.That(texts, Has.None.EqualTo(Strings.Get("restart")).And.None.EqualTo(Strings.Get("giveUp")), "a lesson cannot be lost");
            Click("home");
            Assert.That(_app.CurrentScreen, Is.InstanceOf<HomeScreen>());
            Assert.That((_app.Data.Profile.Games, _app.Data.Match != null), Is.EqualTo((0, true)));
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
            for (int seat = 0; seat < 4; seat++)
            {
                keyboard = 0;
                Press(_app.Root.Q<Button>("seat-" + seat));
                yield return Frames(3);
                TextField field = _app.Root.Q<TextField>();
                field.Focus();
                keyboard = keyboardDp * PixelScale;
                yield return Frames(5);
                Assert.That(field.worldBound.yMax, Is.LessThanOrEqualTo(visibleDp));
                field.value = "Name" + seat;
                if (seat == 1) yield return Capture("seat-sheet");
                Press(_app.Root.Q<Button>("seat-done"));
                yield return Frames(3);
                Assert.That(_app.Root.Q("seat-" + seat).Query<Label>().ToList().Any(l => l.text == "Name" + seat), Is.True, "the table shows the new name");
            }
            keyboard = 0;
            yield return Frames(5);
            // Partners sit opposite: the second and the third player change places.
            Press(_app.Root.Q<Button>("swap"));
            yield return Frames(3);
            Assert.That(_app.Root.Q("seat-1").Query<Label>().ToList().Any(l => l.text == "Name2"), Is.True);
        }

        [UnityTest]
        public IEnumerator TableAndCardBackAreChosenByColour()
        {
            yield return Launch();
            _app.ShowSettings();
            yield return null;
            Press(_app.Root.Q<Button>("theme-Royal"));
            Press(_app.Root.Q<Button>("back-Navy"));
            yield return null;
            VisualElement page = _app.Root;
            while (page != null && !page.ClassListContains("theme-royal")) page = page.parent;
            Assert.That(page, Is.Not.Null, "the new table is shown at once");
            Assert.That(page.ClassListContains("backs-navy") && !page.ClassListContains("theme-peacock"), Is.True);
            Assert.That((_app.Data.Settings.Theme, _app.Data.Settings.CardBack), Is.EqualTo((TableTheme.Royal, CardBackStyle.Navy)));
            yield return Capture("looks-settings");
            StartGame("HBBB", 3);
            yield return Until(() => MyTurn);
            yield return Frames(SettleFrames);
            yield return Capture("looks-table");
        }

        // ---- Dragging cards, and who sits where ----

        private GameScreen Table => (GameScreen)_app.CurrentScreen;

        /// <summary>A place on the felt with no card, house or player under it.</summary>
        private Vector2 FreeSpot()
        {
            Rect table = _app.Root.Q(className: "table").worldBound;
            List<Rect> taken = _app.Root.Query(className: "table-item").ToList().Concat(_app.Root.Q(className: "table").Query(className: "seat").ToList()).Select(e => e.worldBound).ToList();
            for (float y = table.yMax - 12; y > table.yMin; y -= 10)
                for (float x = table.xMin + 12; x < table.xMax; x += 10)
                    if (!taken.Any(r => r.Contains(new Vector2(x, y)))) return new Vector2(x, y);
            throw new InvalidOperationException("the table is full");
        }

        /// <summary>Turns go clockwise from every seat: the next player on the left, the partner opposite, the last one on the right.</summary>
        [UnityTest]
        public IEnumerator PlayersSitClockwiseFromEverySeat([Values(0, 1, 2, 3)] int viewer, [Values("320x568", "390x844", "844x390")] string size)
        {
            int[] wh = size.Split('x').Select(int.Parse).ToArray();
            yield return Launch(wh[0], wh[1], 0.1f);
            StartGame(string.Concat(Enumerable.Range(0, 4).Select(i => i == viewer ? 'H' : 'B')), 3, dealer: (viewer + 3) % 4);
            int seen = 0;
            for (int turn = 0; turn < 3; turn++)
            {
                float end = Time.realtimeSinceStartup + 20;
                while (!MyTurn)
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(end));
                    // The ring, the words and the next player always tell the same.
                    List<VisualElement> ringed = _app.Root.Query(className: "seat-turn").ToList();
                    string title = _app.Root.Q<Label>(className: "turn-title").text, next = _app.Root.Q<Label>(className: "turn-next").text;
                    if (ringed.Count > 0)
                    {
                        Assert.That(ringed, Has.Count.EqualTo(1));
                        int seat = Session.Seats.ToList().FindIndex(x => x.Name == ringed[0].Q<Label>(className: "seat-name").text);
                        if (seat != viewer) Assert.That(title, Does.Contain(Session.Seats[seat].Name));
                        if (next.StartsWith("Next: ")) Assert.That(next, Is.EqualTo("Next: " + Session.Seats[(seat + 1) % 4].Name));
                        seen++;
                    }
                    yield return null;
                }
                yield return Frames(SettleFrames);
                // New cards get their size in the next frame.
                yield return Until(() => _app.Root.Query(className: "table-item").ToList().All(i => !float.IsNaN(i.worldBound.width)));
                Rect table = _app.Root.Q(className: "table").worldBound;
                List<VisualElement> seats = _app.Root.Q(className: "table").Query(className: "seat").ToList().Where(x => !x.ClassListContains("seat-me")).OrderBy(x => x.worldBound.center.x).ToList();
                Assert.That(seats.Select(x => x.Q<Label>(className: "seat-name").text), Is.EqualTo(new[] { 1, 2, 3 }.Select(i => Session.Seats[(viewer + i) % 4].Name)), "left, opposite, right");
                Assert.That(Mathf.Abs(seats[1].worldBound.center.x - table.center.x), Is.LessThan(2), "the partner sits opposite");
                Rect me = _app.Root.Q(className: "seat-me").worldBound;
                Assert.That(Mathf.Abs(me.center.x - table.center.x), Is.LessThan(2), "the player sits below");
                foreach (int side in new[] { 0, 2 })
                {
                    Assert.That(seats[side].worldBound.yMin, Is.GreaterThan(seats[1].worldBound.yMax), "never three players in one row");
                    Assert.That(seats[side].worldBound.yMax, Is.LessThan(me.yMin));
                }
                Assert.That(seats[0].worldBound.xMin - table.xMin, Is.LessThan(4));
                Assert.That(table.xMax - seats[2].worldBound.xMax, Is.LessThan(4));
                Assert.That(_app.Root.Q(className: "seat-me").ClassListContains("seat-turn"), Is.True);
                Assert.That(_app.Root.Q<Label>(className: "turn-title").text, Is.EqualTo(Strings.Get(Session.State.Phase == MatchPhase.Bidding ? "yourBid" : "yourTurn")));
                AssertNothingOverlaps();
                if (turn == 2) yield return Capture($"seat{viewer}-{size}");
                PlayTurn();
            }
            Assert.That(seen, Is.GreaterThan(5));
        }

        [UnityTest]
        public IEnumerator TheGameFitsInEveryLanguageLookAndDirection([Values] Language language, [Values] Look look, [Values("360x640", "640x360")] string size, [Values] bool large)
        {
            int[] wh = size.Split('x').Select(int.Parse).ToArray();
            yield return Launch(wh[0], wh[1]);
            (_app.Data.Settings.Language, _app.Data.Settings.Look, _app.Data.Settings.LargeText) = (language, look, large);
            _app.ApplySettings();
            Fit();
            yield return Frames(3);
            string name = $"{size}-{language}-{look}{(large ? "-large" : string.Empty)}";
            _app.Data.Settings.TutorialOffered = false;
            _app.ShowHome();
            yield return Frames(3);
            yield return Capture("home-" + name);
            StartGame("HBBB", 11);
            for (int turn = 0; turn < 8; turn++)
            {
                yield return Until(() => MyTurn);
                yield return Frames(SettleFrames);
                AssertNothingOverlaps();
                if (turn == 0) yield return Capture("bid-" + name);
                if (turn == 7)
                {
                    yield return Capture("game-" + name);
                    Press(_app.Root.Q<Button>("hint"));
                    yield return Capture("hint-" + name);
                    Press(_app.Root.Q<Button>("talk"));
                    yield return Frames(SettleFrames);
                    AssertNothingOverlaps();
                    yield return Capture("talk-" + name);
                    _app.Back();
                    yield return null;
                    _app.Back();
                    yield return Capture("menu-" + name);
                    break;
                }
                PlayTurn();
            }
        }

        // ---- Messages ----

        [UnityTest]
        public IEnumerator MessagesTakeOneTapAndCoverNothing([Values("360x640", "390x844", "844x390")] string size)
        {
            int[] wh = size.Split('x').Select(int.Parse).ToArray();
            yield return Launch(wh[0], wh[1]);
            StartGame("HBBB", 11);
            for (int turn = 0; turn < 5; turn++)
            {
                yield return Until(() => MyTurn);
                PlayTurn();
            }
            yield return Until(() => MyTurn);
            yield return Frames(SettleFrames);
            string[] wanted = { "That was my house!", "Time to sweep!", "I have worst cards", "I have good cards", "Nice house", "Sweep!", "Partner help", "Sorry", "Well played", "Ha ha!" };
            Press(_app.Root.Q<Button>("talk"));
            yield return Frames(SettleFrames);
            AssertNothingOverlaps();
            Assert.That(_app.Root.Query<Label>(className: "talk-label").ToList().Select(l => l.text), Is.EqualTo(wanted));
            yield return Capture("messages-" + size);
            Press(_app.Root.Q<Button>("say-HaHa"));
            Assert.That(_app.Root.Q(className: "talk"), Is.Null, "one tap sends it and closes the messages");
            yield return Frames(3);
            VisualElement bubble = _app.Root.Q(className: "seat-me").Q(className: "bubble");
            Assert.That((bubble.resolvedStyle.display, bubble.Q<Label>(className: "bubble-text").text, ScreenReader.Last), Is.EqualTo((DisplayStyle.Flex, "Ha ha!", "Asha says: Ha ha!")));
            Assert.That(_app.Root.Query(className: "table-item").ToList().Any(i => i.worldBound.Overlaps(bubble.worldBound)) || Hand().Any(c => c.worldBound.Overlaps(bubble.worldBound)), Is.False);
            yield return Capture("said-" + size);
            foreach (string talk in new[] { "say-Sorry", "say-FaceLaugh" })
            {
                Press(_app.Root.Q<Button>("talk"));
                yield return Frames(2);
                Press(_app.Root.Q<Button>(talk));
            }
            Press(_app.Root.Q<Button>("talk"));
            yield return Frames(3);
            Assert.That(_app.Root.Q<Label>(className: "talk-wait").text, Does.StartWith("Please wait a moment"));
            Assert.That(_app.Root.Q<Button>("say-Sorry").enabledSelf, Is.False);
            yield return Capture("messages-wait-" + size);
            int plays = Session.State.PlayCount;
            PlayTurn();
            Assert.That(Session.State.PlayCount, Is.EqualTo(plays + 1), "playing goes on");
        }

        [UnityTest]
        public IEnumerator AMutedPlayerStaysMutedOnlyWhenWanted()
        {
            yield return Launch();
            StartGame("HBBB", 11);
            yield return Until(() => MyTurn);
            void Open() => Tap(_app.Root.Q(className: "table").Query(className: "seat").ToList().First(x => x.Q<Label>(className: "seat-name").text == "Priya"));
            Open();
            yield return Frames(2);
            Press(_app.Root.Q("mute").Q<Button>());
            yield return Capture("player-muted");
            Assert.That(_app.Root.Query(className: "seat-mute").ToList().Count(m => !m.ClassListContains("hidden")), Is.EqualTo(1));
            Assert.That(_app.Data.Settings.Muted, Is.Empty, "for this game only");
            Press(_app.Root.Q("mute-always").Q<Button>());
            Assert.That(_app.Data.Settings.Muted, Is.EqualTo(new[] { "Priya" }));
            _app.Back();
            _app.ShowSettings();
            yield return null;
            Press(_app.Root.Q<Button>("hidden-players"));
            yield return Capture("hidden-players");
            Click("unmute");
            Assert.That(_app.Data.Settings.Muted, Is.Empty);
        }

        [UnityTest]
        public IEnumerator LettingGoOfADraggedCardPlaysIt([Values("390x844", "844x390")] string size)
        {
            int[] wh = size.Split('x').Select(int.Parse).ToArray();
            yield return Launch(wh[0], wh[1]);
            StartGame("HB", 4);
            yield return Until(() => MyTurn);
            PlayTurn();
            bool onCard = false, onPile = false, back = false, refused = false, wrong = false, thrown = false, undone = false;
            for (int turn = 0; turn < 60 && !(onCard && onPile && back && refused && wrong && thrown && undone); turn++)
            {
                yield return Until(() => !(_app.CurrentScreen is GameScreen) || (MyTurn && Session.State.IsPlaying && Hand().Count == Session.State.Hand.Count));
                if (!(_app.CurrentScreen is GameScreen))
                {
                    StartGame("HB", 40 + turn);
                    yield return Until(() => MyTurn);
                    PlayTurn();
                    continue;
                }
                yield return Frames(SettleFrames);
                TurnContext rules = Session.State.Turn;
                int plays = Session.State.PlayCount;
                Rect table = _app.Root.Q(className: "table").worldBound;
                Vector2 pile = _app.Root.Q("pile").worldBound.center;
                VisualElement cover = _app.Root.Q(className: "cover");
                CardView dead = Hand().FirstOrDefault(v => MoveRules.Legal(rules, v.Card).Count == 0);
                if (dead != null && !refused)
                {
                    Assert.That(Table.BeginDrag(dead), Is.False, "a card without a move stays in the hand");
                    Assert.That(cover.ClassListContains("cover-reason"), Is.True, "and the game says why");
                    refused = true;
                }
                CardView card = Hand().First(v => MoveRules.Legal(rules, v.Card).Count > 0);
                if (!back)
                {
                    Vector2 home = card.worldBound.center;
                    Assert.That(Table.BeginDrag(card), Is.True);
                    Table.DragTo(FreeSpot());
                    yield return Frames(2);
                    Assert.That(card.worldBound.Overlaps(table), Is.True, "the card follows the finger");
                    yield return Capture("drag-" + size);
                    Table.Drop(_app.Root.Q(className: "hand").worldBound.center);
                    yield return new WaitForSecondsRealtime(0.3f);
                    Assert.That((Session.State.PlayCount, _app.Root.Query(className: "card-hint").ToList().Count), Is.EqualTo((plays, 0)), "let go over the hand: nothing happens");
                    Assert.That(Vector2.Distance(card.worldBound.center, home), Is.LessThan(1), "and the card is where it was");
                    back = true;
                }
                // A card that it cannot be used with: it goes back, and the reason is shown.
                CardView noPair = null;
                foreach (CardView own in Hand().Where(v => MoveRules.Legal(rules, v.Card).Count > 0))
                    foreach (Card loose in Session.State.Table.Loose)
                        if (!wrong && noPair == null && MoveDraft.Start(rules, own.Card).With(loose) == null) (noPair, card) = (_app.Root.Query<CardView>(className: "table-item").ToList().First(v => v.Card == loose), own);
                if (noPair != null)
                {
                    Assert.That(Table.BeginDrag(card), Is.True);
                    Table.Drop(noPair.worldBound.center);
                    yield return Frames(3);
                    Assert.That((Session.State.PlayCount, cover.ClassListContains("cover-reason")), Is.EqualTo((plays, true)), "not possible: says why");
                    yield return Capture("drag-refused-" + size);
                    wrong = true;
                }
                // On a card, on the pile and on the empty felt: letting go is the move. Real time, until the test has seen "Undo".
                App.WaitScale = undone ? 0.02f : 1;
                foreach (CardView own in Hand())
                {
                    if (Session.State.PlayCount != plays) break;
                    MoveDraft draft = MoveDraft.Start(rules, own.Card);
                    if (draft.Options.Count == 0) continue;
                    Card? on = onCard ? null : Session.State.Table.Loose.Where(c => draft.With(c)?.Decided != null).Select(c => (Card?)c).FirstOrDefault();
                    if (on.HasValue)
                    {
                        Move expected = draft.With(on.Value).Decided;
                        CardView target = _app.Root.Query<CardView>(className: "table-item").ToList().First(v => v.Card == on.Value);
                        Assert.That(Table.BeginDrag(own), Is.True);
                        Table.DragTo(target.worldBound.center);
                        yield return Frames(2);
                        Assert.That(target.ClassListContains("card-target"), Is.True, "what the card is over lights up");
                        Assert.That(_app.Root.Q<Label>(className: "ghost-text").text, Is.EqualTo(Strings.Describe(expected, Session.State.Table)), "and the words say what will happen");
                        yield return Capture("drag-over-" + size);
                        Table.Drop(target.worldBound.center);
                        onCard = true;
                    }
                    else if (!onPile && draft.Captures.Count == 1)
                    {
                        Assert.That(Table.BeginDrag(own), Is.True);
                        Table.DragTo(pile);
                        Assert.That(_app.Root.Q("pile").ClassListContains("pile-target"), Is.True, "the pile shows that it takes the card");
                        Table.Drop(pile);
                        onPile = true;
                    }
                    else if (!thrown && draft.OnFelt != null)
                    {
                        Assert.That(Table.BeginDrag(own), Is.True);
                        Table.Drop(FreeSpot());
                        thrown = true;
                    }
                    else continue;
                    if (_app.Root.Q<Button>("undo") != null && !undone)
                    {
                        // A pickup is shown at once and can be taken back for a moment.
                        Assert.That(Session.State.PlayCount, Is.EqualTo(plays));
                        yield return Capture("undo-" + size);
                        Press(_app.Root.Q<Button>("undo"));
                        yield return Until(() => _app.Root.Q<Button>("undo") == null);
                        yield return Frames(3);
                        Assert.That((Session.State.PlayCount, Hand().Count, _app.Root.Query<CardView>(className: "table-item").ToList().Count), Is.EqualTo((plays, Session.State.Hand.Count, Session.State.Table.Loose.Count)), "nothing has happened");
                        undone = true;
                        onPile = false;
                        break;
                    }
                    yield return Until(() => _app.Root.Q<Button>("undo") == null);
                    Assert.That(Session.State.PlayCount, Is.GreaterThanOrEqualTo(plays + 1), "no tick and no second tap");
                }
                if (Session.State.PlayCount == plays && MyTurn) PlayTurn();
            }
            Assert.That((onCard, onPile, back, refused, wrong, thrown, undone), Is.EqualTo((true, true, true, true, true, true, true)));
        }

        /// <summary>Like at a real table: loose cards are put together first, then a card from the hand goes on all of them.</summary>
        /// <summary>A quick flick that ends before the table throws the card, a slow one puts it back. Straight and lying cards look right.</summary>
        [UnityTest]
        public IEnumerator AFlickOutOfTheHandPlaysTheCard()
        {
            yield return Launch();
            StartGame("HBBB", 11);
            bool Throwable(CardView v) => MoveDraft.Start(Session.State.Turn, v.Card).Decided is { Kind: MoveKind.Throw };
            while (!(MyTurn && Session.State.IsPlaying && Hand().Any(Throwable)))
            {
                if (MyTurn) PlayTurn();
                yield return null;
            }
            yield return Frames(SettleFrames);
            CardView card = Hand().First(Throwable);
            Card played = card.Card;
            Vector2 from = card.worldBound.center;
            Send(card, EventType.MouseDown, from);
            for (int i = 1; i <= 6; i++)
            {
                yield return new WaitForSecondsRealtime(.03f);
                Send(card, EventType.MouseDrag, from + new Vector2(i * 9, -i * 2));
            }
            Assert.That(card.Lifted && card.Tilt > 1, Is.True, "a held card leans: " + card.Tilt);
            yield return Capture("card-held");
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(Mathf.Abs(card.Tilt), Is.LessThan(1), "and hangs straight again");
            Send(card, EventType.MouseUp, from + new Vector2(54, -12));
            Assert.That(MyTurn && !card.Lifted, Is.True, "a slow one goes back");
            yield return new WaitForSecondsRealtime(.3f);
            from = card.worldBound.center;
            Send(card, EventType.MouseDown, from);
            yield return new WaitForSecondsRealtime(.02f);
            Send(card, EventType.MouseDrag, from + new Vector2(0, -35));
            yield return new WaitForSecondsRealtime(.02f);
            Send(card, EventType.MouseDrag, from + new Vector2(0, -75));
            Send(card, EventType.MouseUp, from + new Vector2(0, -76));
            yield return Until(() => Session.State.Table.Loose.Contains(played) || !Session.State.Hand.Contains(played));

            static void Send(CardView card, EventType type, Vector2 at)
            {
                var source = new Event { type = type, mousePosition = at, button = 0, clickCount = 1 };
                using EventBase e = type == EventType.MouseDown ? PointerDownEvent.GetPooled(source) : type == EventType.MouseUp ? PointerUpEvent.GetPooled(source) : (EventBase)PointerMoveEvent.GetPooled(source);
                card.panel.visualTree.SendEvent(e);
            }
        }

        [UnityTest]
        public IEnumerator TurningThePhoneAndBackKeepsTheHandLarge()
        {
            yield return Launch(390, 844);
            StartGame("HBBB", 11);
            yield return Until(() => MyTurn);
            yield return Frames(SettleFrames);
            float Height() => _app.Root.Query<CardView>(className: "hand-card").ToList().First().worldBound.height;
            float before = Height();
            RenderTexture upright = _target, sideways = new RenderTexture(844 * PixelScale, 390 * PixelScale, 24);
            yield return Turn(sideways);
            Assert.That(_app.Root.Q(className: "game").ClassListContains("wide"), Is.True);
            AssertNothingOverlaps();
            yield return Turn(upright);
            Object.DestroyImmediate(sideways);
            Assert.That(Height(), Is.EqualTo(before).Within(1));
            AssertNothingOverlaps();
            yield return Capture("turned-back");

            IEnumerator Turn(RenderTexture to)
            {
                App.CaptureTarget = _target = to;
                _app.GetComponent<UIDocument>().panelSettings.targetTexture = to;
                Fit();
                _app.ApplySettings();
                yield return Frames(SettleFrames);
                yield return new WaitForSecondsRealtime(.4f);
            }
        }

        /// <summary>The finger is far from the card in the first frame after the touch, and nothing in between was seen.</summary>
        [UnityTest]
        public IEnumerator AFlickThatLeavesTheCardAtOnceStillDragsIt()
        {
            yield return Launch();
            StartGame("HBBB", 11);
            while (true)
            {
                yield return Until(() => MyTurn);
                yield return Frames(SettleFrames);
                if (_app.Root.Q(className: "bid") == null) break;
                PlayTurn();
                yield return null;
            }
            CardView card = _app.Root.Query<CardView>(className: "hand-card").ToList().First();
            Vector2 from = card.worldBound.center, to = _app.Root.Q(className: "table").worldBound.center;
            Send(EventType.MouseDown, from);
            yield return null;
            Send(EventType.MouseDrag, to);
            Assert.That(card.ClassListContains("card-drag"), Is.True, "the card follows");
            yield return null;
            Assert.That(Vector2.Distance(card.worldBound.center, to), Is.LessThan(60));
            // Back in the hand: nothing is played.
            Send(EventType.MouseDrag, from);
            Send(EventType.MouseUp, from);
            yield return null;
            Assert.That(card.ClassListContains("card-drag"), Is.False);
            Assert.That(card.panel.GetCapturingElement(PointerId.mousePointerId), Is.Null, "the finger is free again");
            Assert.That(MyTurn, Is.True);

            void Send(EventType type, Vector2 at)
            {
                var source = new Event { type = type, mousePosition = at, button = 0, clickCount = 1 };
                using EventBase e = type == EventType.MouseDown ? PointerDownEvent.GetPooled(source) : type == EventType.MouseUp ? PointerUpEvent.GetPooled(source) : (EventBase)PointerMoveEvent.GetPooled(source);
                card.panel.visualTree.SendEvent(e);
            }
        }

        [UnityTest]
        public IEnumerator CardsOnTheTableCanBePutTogether([Values("390x844", "844x390")] string size)
        {
            int[] wh = size.Split('x').Select(int.Parse).ToArray();
            yield return Launch(wh[0], wh[1]);
            bool together = false, refused = false;
            StartGame("HBBB", 7);
            int seed = 7;
            float end = Time.realtimeSinceStartup + 100;
            while (!(together && refused))
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"together {together}, refused {refused}");
                yield return null;
                if (!(_app.CurrentScreen is GameScreen))
                {
                    StartGame("HBBB", ++seed);
                    continue;
                }
                if (!MyTurn) continue;
                if (!Session.State.IsPlaying)
                {
                    PlayTurn();
                    continue;
                }
                yield return Frames(SettleFrames);
                TurnContext rules = Session.State.Turn;
                int plays = Session.State.PlayCount;
                CardView ViewOf(Card card) => _app.Root.Query<CardView>(className: "table-item").ToList().First(v => v.Card == card);
                IReadOnlyList<Card> loose = Session.State.Table.Loose;
                foreach (Card first in loose)
                    foreach (Card second in loose.Where(c => c != first))
                    {
                        if (Session.State.PlayCount != plays || !MyTurn) continue;
                        MoveDraft Both(Card c) => MoveDraft.Start(rules, c).With(first)?.With(second);
                        List<CardView> fitting = Hand().Where(v => Both(v.Card) != null).ToList();
                        if (fitting.Count == 0 && refused) continue;
                        CardView hand = fitting.FirstOrDefault(v => Both(v.Card).Decided != null);
                        if (fitting.Count > 0 && (hand == null || together)) continue;
                        Vector2 home = ViewOf(second).worldBound.center;
                        Assert.That(Table.PutOnTable(ViewOf(second), ViewOf(first).worldBound.center), Is.True);
                        yield return new WaitForSecondsRealtime(0.25f);
                        Assert.That(Session.State.PlayCount, Is.EqualTo(plays), "gathering cards is not a move");
                        if (hand == null)
                        {
                            Assert.That(Vector2.Distance(ViewOf(second).worldBound.center, home), Is.LessThan(2), "it goes back when no card of the hand takes both");
                            refused = true;
                            continue;
                        }
                        Assert.That(ViewOf(second).worldBound.Overlaps(ViewOf(first).worldBound), Is.True, "they lie on one pile");
                        yield return Capture("pile-" + size);
                        Move expected = Both(hand.Card).Decided;
                        Assert.That(Table.BeginDrag(hand), Is.True);
                        Table.DragTo(ViewOf(first).worldBound.center);
                        yield return Frames(2);
                        Assert.That(_app.Root.Q<Label>(className: "ghost-text").text, Is.EqualTo(Strings.Describe(expected, Session.State.Table)));
                        Table.Drop(ViewOf(first).worldBound.center);
                        yield return Until(() => Session.State.PlayCount > plays);
                        together = true;
                    }
                if (Session.State.PlayCount == plays && MyTurn) PlayTurn();
                yield return Until(() => !(_app.CurrentScreen is GameScreen) || Session.State.PlayCount > plays);
            }
        }

        /// <summary>A card that could mean two things on one place: the side it is let go on decides, without another tap.</summary>
        [UnityTest]
        public IEnumerator TheSideOfTheDropChooses([Values("360x640", "844x390")] string size)
        {
            int[] wh = size.Split('x').Select(int.Parse).ToArray();
            yield return Launch(wh[0], wh[1]);
            int seed = 7;
            StartGame("HBBB", seed);
            bool side = false, middle = false, longHouse = false, below = false;
            float end = Time.realtimeSinceStartup + 100;
            while (!(side && middle && longHouse && below))
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"side {side}, middle {middle}, long house {longHouse}, below {below}");
                yield return null;
                if (!(_app.CurrentScreen is GameScreen))
                {
                    StartGame("HBBB", ++seed);
                    continue;
                }
                if (!MyTurn) continue;
                if (!Session.State.IsPlaying)
                {
                    PlayTurn();
                    continue;
                }
                yield return Frames(SettleFrames);
                int plays = Session.State.PlayCount;
                foreach (House house in Session.State.Table.Houses)
                {
                    int drawn = TableLayout.LastCards(house).Sum(s => s.Count);
                    Assert.That(drawn, Is.InRange(1, 4), "only the last cards that make the house");
                    Assert.That(TableLayout.LastCards(house).Last().Sum(c => c.Value) == house.Value || house.Sets.Last().Count > 4, Is.True);
                    longHouse |= house.Cards.Count > 4;
                }
                foreach (CardView own in Hand())
                {
                    // Just below a house that does not take the card is the felt.
                    if (below || Session.State.PlayCount != plays) break;
                    MoveDraft draft = MoveDraft.Start(Session.State.Turn, own.Card);
                    HouseView house = _app.Root.Query<HouseView>().ToList().FirstOrDefault(h => draft.OnFelt != null && draft.Houses.Count == 0 && draft.With(Session.State.Table.HouseOf(h.Value)) == null);
                    if (house == null) continue;
                    Vector2 at = new Vector2(house.worldBound.center.x, house.worldBound.yMax + own.worldBound.height * 0.3f);
                    Rect dropped = new Rect(at - own.worldBound.size / 2, own.worldBound.size);
                    if (_app.Root.Query(className: "table-item").ToList().Any(i => i != house && i.worldBound.Overlaps(dropped)) || !_app.Root.Q(className: "table").worldBound.Contains(at)) continue;
                    Assert.That(Table.BeginDrag(own), Is.True);
                    Table.Drop(at);
                    yield return Until(() => Session.State.PlayCount > plays);
                    below = true;
                }
                foreach (CardView own in Hand())
                {
                    if (Session.State.PlayCount != plays || side && middle) break;
                    MoveDraft draft = MoveDraft.Start(Session.State.Turn, own.Card);
                    if (draft.Options.Count == 0) continue;
                    CardView on = _app.Root.Query<CardView>(className: "table-item").ToList().FirstOrDefault(v => draft.With(v.Card) is { Decided: null } d && d.Options.Count == 2);
                    if (on == null) continue;
                    Vector2 centre = on.worldBound.center;
                    Assert.That(Table.BeginDrag(own), Is.True);
                    Table.DragTo(centre);
                    yield return Frames(2);
                    List<Label> pads = _app.Root.Query<Label>(className: "drop-pad").ToList();
                    Assert.That((pads.Count, pads.Count(p => p.ClassListContains("drop-pad-on"))), Is.EqualTo((2, 0)), "both meanings are shown, none is chosen in the middle");
                    foreach (Label pad in pads) Assert.That((pad.worldBound.xMin >= 0, pad.worldBound.xMax <= _app.Root.worldBound.xMax, pad.worldBound.yMin >= 0), Is.EqualTo((true, true, true)), "the words stay on the screen");
                    if (!middle)
                    {
                        Table.Drop(centre);
                        yield return Frames(2);
                        Assert.That((Session.State.PlayCount, _app.Root.Query<Button>("choice").ToList().Count), Is.EqualTo((plays, 2)), "let go in the middle: it asks");
                        Press(_app.Root.Q(className: "cover").Query<Button>().ToList().First(b => b.name != "choice"));
                        yield return Frames(3);
                        middle = true;
                        continue;
                    }
                    Table.DragTo(centre + new Vector2(on.worldBound.width * 0.3f, 0));
                    yield return Frames(2);
                    Assert.That((pads[0].ClassListContains("drop-pad-on"), pads[1].ClassListContains("drop-pad-on")), Is.EqualTo((false, true)));
                    yield return Capture("side-" + size);
                    Vector2 word = pads[0].worldBound.center;
                    Table.DragTo(word);
                    Assert.That(pads[0].ClassListContains("drop-pad-on"), Is.True, "the words themselves take the card too");
                    Table.Drop(word);
                    yield return Until(() => Session.State.PlayCount > plays);
                    side = true;
                }
                if (Session.State.PlayCount == plays && MyTurn) PlayTurn();
                yield return Until(() => !(_app.CurrentScreen is GameScreen) || Session.State.PlayCount > plays);
            }
        }

        // ---- New versions ----

        /// <summary>Google Play, played by the test.</summary>
        private sealed class FakeStore : IUpdateSource
        {
            public UpdateState? State { get; set; }
            public UpdateOutcome Outcome { get; set; }
            public List<string> Calls { get; } = new List<string>();

            public void Check() => Calls.Add("check");

            public void Start(bool immediate)
            {
                Calls.Add(immediate ? "immediate" : "flexible");
                Outcome = UpdateOutcome.Running;
            }

            public void Install() => Calls.Add("install");

            public void OpenStore() => Calls.Add("store");
        }

        private static UpdateState NewVersion(int priority = 0, bool downloading = false, bool downloaded = false) => new UpdateState(true, downloading, downloaded, 7, priority);

        private bool DialogShown => _app.Root.Q("dialog") != null;

        /// <summary>Longer than the app waits between two looks at the store.</summary>
        private static IEnumerator Poll() { yield return new WaitForSecondsRealtime(0.7f); }

        private IEnumerator LaunchWith(FakeStore store, int width = 390, int height = 844)
        {
            App.UpdateSourceOverride = store;
            yield return Launch(width, height);
            Assert.That(store.Calls, Is.EqualTo(new[] { "check" }), "asked at launch");
        }

        [UnityTest]
        public IEnumerator WithoutANewVersionNothingIsShown([Values] bool answered)
        {
            var store = new FakeStore();
            if (answered) store.State = default(UpdateState);
            yield return LaunchWith(store);
            yield return Poll();
            Assert.That(DialogShown, Is.False);
        }

        [UnityTest]
        public IEnumerator AnOrdinaryUpdateCanWait()
        {
            var store = new FakeStore { State = NewVersion() };
            yield return LaunchWith(store);
            yield return Until(() => DialogShown);
            yield return Capture("update-offer");
            Click("later");
            yield return Poll();
            Assert.That(DialogShown, Is.False);
            _app.ShowSetup(false);
            _app.ShowHome();
            yield return Poll();
            Assert.That(DialogShown, Is.False, "not asked again");
            yield return KillAndReopen();
            yield return Poll();
            Assert.That(DialogShown, Is.False, "not after a restart either");
            Assert.That(store.Calls, Has.None.EqualTo("flexible"));
        }

        [UnityTest]
        public IEnumerator AnOrdinaryUpdateLoadsDuringPlayAndThenRestarts()
        {
            var store = new FakeStore { State = NewVersion() };
            yield return LaunchWith(store);
            yield return Until(() => DialogShown);
            Click("updateNow");
            Assert.That(store.Calls.Last(), Is.EqualTo("flexible"));
            (store.State, store.Outcome) = (NewVersion(downloading: true), UpdateOutcome.Accepted);
            StartGame("HBBB", 3);
            yield return Until(() => MyTurn);
            store.State = NewVersion(downloaded: true);
            yield return Poll();
            Assert.That(DialogShown, Is.False, "a match is not interrupted");
            PlayTurn();
            _app.ShowHome();
            yield return Until(() => DialogShown);
            yield return Capture("update-ready");
            Click("updateRestart");
            Assert.That(store.Calls.Last(), Is.EqualTo("install"));
            Assert.That(_app.Data.Match, Is.Not.Null, "the match is still there");
        }

        [UnityTest]
        public IEnumerator SayingNoInGooglePlayCountsAsLater()
        {
            var store = new FakeStore { State = NewVersion() };
            yield return LaunchWith(store);
            yield return Until(() => DialogShown);
            Click("updateNow");
            store.Outcome = UpdateOutcome.Declined;
            yield return Poll();
            Assert.That(DialogShown, Is.False);
        }

        [UnityTest]
        public IEnumerator ACriticalUpdateCannotBePassed()
        {
            int quits = 0;
            App.Quit = () => quits++;
            var store = new FakeStore();
            yield return LaunchWith(store);
            StartGame("HBBB", 3);
            yield return Until(() => MyTurn);
            store.State = NewVersion(5);
            yield return Poll();
            Assert.That(DialogShown, Is.False, "a running match may be finished");
            _app.ShowHome();
            yield return Until(() => DialogShown);
            yield return Capture("update-needed");
            Assert.That(_app.Root.Q("dialog").Query<Button>().ToList(), Has.Count.EqualTo(1), "no way around it");
            _app.Back();
            Assert.That((quits, DialogShown), Is.EqualTo((1, true)));
            Click("updateNow");
            Assert.That(store.Calls.Last(), Is.EqualTo("immediate"));
            store.Outcome = UpdateOutcome.Declined;
            yield return Until(() => DialogShown);
            Click("updateNow");
            store.Outcome = UpdateOutcome.Failed;
            yield return Until(() => DialogShown);
            yield return Capture("update-failed");
            Click("tryAgain");
            Assert.That(store.Calls.Last(), Is.EqualTo("immediate"));
            store.Outcome = UpdateOutcome.Failed;
            yield return Until(() => DialogShown);
            Click("openStore");
            Assert.That(store.Calls.Last(), Is.EqualTo("store"));
            yield return Until(() => DialogShown);
            // Updated in Google Play.
            store.State = default(UpdateState);
            yield return Poll();
            Assert.That(DialogShown, Is.False);
        }

        [UnityTest]
        public IEnumerator TheUpdateOfferFitsInEveryLanguage([Values] Language language)
        {
            var store = new FakeStore { State = NewVersion() };
            yield return Launch(360, 640);
            _app.Data.Settings.Language = language;
            _app.Save();
            App.UpdateSourceOverride = store;
            yield return KillAndReopen();
            yield return Until(() => DialogShown);
            yield return Capture("update-offer-" + language);
            Click("updateNow");
            store.Outcome = UpdateOutcome.Failed;
            yield return Until(() => DialogShown);
            yield return Capture("update-failed-" + language);
        }

        /// <summary>Needs a running server: SEEP_TEST_SERVER=http://127.0.0.1:port.</summary>
        [UnityTest]
        public IEnumerator OnlineVersionNotesComeFromTheServer()
        {
            App.ServerOverride = Environment.GetEnvironmentVariable("SEEP_TEST_SERVER");
            if (string.IsNullOrEmpty(App.ServerOverride)) Assert.Ignore("SEEP_TEST_SERVER is not set");
            yield return LaunchWith(new FakeStore { State = NewVersion() }, 360, 640);
            yield return Until(() => DialogShown);
            Assert.That(_app.Root.Q("dialog").Query<Label>().ToList().Any(l => l.text.StartsWith("•")), Is.True);
            yield return Capture("update-notes");
        }

        [UnityTest]
        public IEnumerator AServerThatDoesNotAnswerDoesNotStopTheOffer()
        {
            App.ServerOverride = "http://127.0.0.1:9";
            yield return LaunchWith(new FakeStore { State = NewVersion() });
            yield return Until(() => DialogShown);
            Assert.That(_app.Root.Q("dialog").Query<Label>().ToList().Any(l => l.text == Strings.Get("updateBody")), Is.True);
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
            Click("online");
            yield return Capture("online-consent");
            Click("terms");
            Assert.That(_app.CurrentScreen, Is.InstanceOf<DocumentScreen>());
            _app.Back();
            yield return Frames(3);
            Click("onlineFirstYes");
            yield return Until(() => _app.Online.Account != null);
            yield return Capture("online-home");
            long coins = _app.Online.Account.Coins;
            Assert.That(_app.Data.Settings.OnlineTab, Is.True);
            // The line around the button opens the week, and the coins can be taken there, too.
            using (var click = ClickEvent.GetPooled())
            {
                click.target = _app.Root.Q("status");
                _app.Root.Q("status").SendEvent(click);
            }
            yield return Capture("online-daily");
            Press(_app.Root.Q("dialog").Q<Button>("claim"));
            yield return Until(() => _app.Online.Account.Coins > coins);
            Assert.That(_app.Root.Q("dialog"), Is.Null);
            coins = _app.Online.Account.Coins;
            Press(_app.Root.Q<Button>("profile"));
            yield return Capture("online-account");
            _app.ShowOnlineSetup();
            yield return Capture("online-setup");
            _app.ShowAccount();
            Press(_app.Root.Q<Button>("edit"));
            yield return Frames(3);
            _app.Root.Q<TextField>().value = "Asha";
            yield return Capture("online-name");
            // Closed while the name is still being typed: it is kept all the same.
            Press(_app.Root.Q<Button>("profile-done"));
            yield return Until(() => _app.Online.Account.Name == "Asha");
            yield return Frames(3);
            Assert.That(_app.Root.Q<Button>("edit").Q<Label>().text, Is.EqualTo("Asha"));
            Press(_app.Root.Q<Button>("history"));
            yield return Until(() => _app.Root.Query(className: "sum-row").ToList().Count == 2);
            yield return Capture("online-history");
            _app.Back();
            Assert.That(_app.Root.Q<Button>("history"), Is.Not.Null, "back to the account");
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
            yield return Frames(3);
            yield return Capture("online-waiting");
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
                        friend.Say(TableTalk.NiceHouse);
                        VisualElement Bubble(string c) => _app.Root.Q(className: "table").Query(className: "seat").ToList().First(x => x.ClassListContains("seat-me") == (c == "me")).Q(className: "bubble");
                        yield return Both(() => Bubble("friend").resolvedStyle.display == DisplayStyle.Flex);
                        yield return Capture("online-game");
                        Press(_app.Root.Q<Button>("talk"));
                        yield return Frames(2);
                        Press(_app.Root.Q<Button>("say-WellPlayed"));
                        yield return Both(() => Bubble("me").resolvedStyle.display == DisplayStyle.Flex);
                    }
                    if (turns == 10)
                    {
                        friend.Disconnect();
                        yield return Until(() => _app.Root.Q(className: "seat-away") != null);
                        friend.Connect("Bela");
                        yield return Both(() => _app.Root.Q(className: "seat-away") == null);
                        Assert.That(screen.Game.Phase, Is.EqualTo(SessionPhase.HumanTurn), "seen during the own turn");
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
            Click("sameRoom");
            yield return Both(() => _app.CurrentScreen is RoomScreen);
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
