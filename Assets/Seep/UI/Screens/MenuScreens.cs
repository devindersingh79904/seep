using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Audio;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Profile;
using Seep.Core.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>
    /// The first page. Online and offline each have their own side with one large button, their own unfinished game and their own
    /// options. The line about the connection always has its place, so nothing moves when it changes.
    /// </summary>
    internal sealed class HomeScreen : OnlinePage
    {
        private const float FanHeight = 160;
        private const float LeastFanHeight = 70;
        private static readonly string[] FanCards = { "KH", "AS", "10D", "9C" };

        private VisualElement _screen;
        private string _shown;
        private string _leftRoom;

        public HomeScreen(App app) : base(app) { }

        private bool OnlineSide => Settings.OnlineTab && Settings.OnlineAccepted && Online != null;

        public override VisualElement Build()
        {
            _screen = Ui.Box("screen");
            if (OnlineSide) Online.Connect(App.PlayerName);
            Fill();
            return _screen;
        }

        public override void OnBack() => Ui.Dialog(App.Root, T("exitTitle"), T("exitBody"), T("continueGame"), "btn-primary", () => { }, T("exit"), App.Quit);

        public override void OnOnlineChanged() => Fill();

        private void Fill()
        {
            if (OnlineSide && IsConnected && Online.Room is { IsOver: true } over && _leftRoom != over.Code)
            {
                // The match ended while the app was closed. Its room would keep every online button switched off.
                _leftRoom = over.Code;
                Online.LeaveRoom();
            }
            // Only a real change draws the page again, so that no tap gets lost.
            OnlineAccount me = Online?.Account;
            string now = $"{OnlineSide} {Online?.Connection} {me?.Coins} {me?.Name} {me?.Avatar} {me?.CanClaimDaily} {me?.RefillSeconds == 0} {Online?.Room?.Code}";
            if (now == _shown) return;
            _shown = now;
            Vector2 scroll = _screen.Q<ScrollView>()?.scrollOffset ?? Vector2.zero;
            _screen.Clear();
            _screen.Add(Top());
            _screen.Add(Ui.Pills(new[] { true, false }, OnlineSide, online => T(online ? "online" : "offline"), online =>
            {
                if (online && !OnlineSide) App.PlayOnline();
                else if (!online) App.ShowHomeSide(false);
                if (App.CurrentScreen == this) Again();
            }).With("home-tabs"));
            if (OnlineSide) _screen.Add(Status(me));
            ScrollView body = Ui.Scroll((OnlineSide ? OnlineParts() : OfflineParts()).ToArray());
            body.RemoveFromClassList("grow");
            body.AddToClassList("home-body");
            _screen.Add(Ui.Box("home-main", OnlineSide ? OnlineTable() : OfflineTable(), body));
            _screen.Add(Ui.Box("pair home-links",
                Ui.IconButton(Glyph.Star, T("learn"), "home-link", App.ShowTutorial),
                Ui.IconButton(Glyph.Book, T("rules"), "home-link", App.ShowRules),
                Ui.IconButton(Glyph.Chart, T("score"), "home-link", App.ShowScore)));
            if (scroll != Vector2.zero) body.schedule.Execute(() => body.scrollOffset = scroll);
        }

        /// <summary>The page opens at a card table: the cards in the middle, and "Play" right below them.</summary>
        private VisualElement TableWith(Button play, string line, Action change)
        {
            return Ui.Box("home-table", new Felt(Settings.Theme, Settings.Look == Look.Light), Fan(), play, Line(line, change));
        }

        /// <summary>Four cards where the page has room for them. They breathe a little.</summary>
        private VisualElement Fan()
        {
            VisualElement fan = Ui.Box("home-fan");
            fan.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < FanCards.Length; i++)
            {
                Card.TryParse(FanCards[i], out Card card);
                fan.Add(new CardView(card, Settings.FourColourCards, "home-card") { pickingMode = PickingMode.Ignore });
                fan[i].style.rotate = new Rotate(-15 + 10 * i);
            }
            void Move(float time)
            {
                for (int i = 0; i < fan.childCount; i++) fan[i].style.translate = new Translate(0, Mathf.Abs(i - 1.5f) * 8 + Mathf.Sin(time * 1.6f + i * 0.9f) * 3);
            }
            Move(0);
            if (!Settings.ReduceMotion) fan.schedule.Execute(() => Move(Time.realtimeSinceStartup)).Every(33);
            fan.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float size = Mathf.Min(1, e.newRect.height / FanHeight);
                fan.style.visibility = e.newRect.height < LeastFanHeight ? Visibility.Hidden : Visibility.Visible;
                fan.style.scale = new Scale(new Vector3(size, size, 1));
            });
            return fan;
        }

        private void Again()
        {
            _shown = null;
            Fill();
        }

        private VisualElement Top()
        {
            bool account = OnlineSide && Online.Account != null;
            string name = account ? Online.Account.Name : App.PlayerName;
            Button profile = Ui.Button(string.Empty, "chip", account ? App.ShowAccount : (Action)App.ShowScore);
            profile.name = "profile";
            profile.Add(new Portrait(name, account ? Online.Account.Avatar : App.Data.Profile.Avatar, true));
            profile.Add(Ui.Text(name, "chip-text"));
            Button settings = Ui.IconButton(Glyph.Gear, string.Empty, "btn-round", App.ShowSettings);
            settings.name = "settings";
            VisualElement top = Ui.Box("home-top", Ui.Box("home-logo", Ui.Text("Seep", "home-name")), profile);
            if (account)
            {
                Button coins = Ui.Button(string.Empty, "chip chip-coins", () => App.ShowHistory(App.ShowHome));
                coins.name = "coins";
                coins.Add(new Icon(Glyph.Coin, "coin"));
                coins.Add(Ui.Text(Strings.Amount(Online.Account.Coins), "coins-text"));
                top.Add(coins);
            }
            top.Add(settings);
            return top;
        }

        // ---- Offline ----

        private VisualElement OfflineTable()
        {
            Button play = PlayButton(() => App.Play(false));
            play.name = "playSolo";
            return TableWith(play, Describe(Settings.ToMatchSettings(0)) + " · " + T("botsLine", T(Settings.Level.ToString())), () => App.ShowSetup(false));
        }

        private IEnumerable<VisualElement> OfflineParts()
        {
            SavedMatch saved = App.Data.Match;
            if (saved != null)
            {
                yield return Ui.Text(T("resumeOffline"), "home-section");
                using GameSession session = App.OpenSavedMatch();
                if (session != null)
                {
                    MatchEngine engine = session.Engine;
                    string title = engine.Settings.Mode == MatchMode.Baazi ? T("Baazi") + " · " + T("dealNumber", engine.DealNumber) : T("Normal");
                    yield return Ui.Row(Glyph.Play, "resume", title, T("leadLine", engine.PointsOf(0), engine.PointsOf(1)), "home-row-new", App.ResumeMatch);
                }
            }
            yield return Ui.Row(Glyph.Phone, "playFamily", T("playFamily"), T("playFamilyInfo"), string.Empty, () => App.Play(true));
            if (!Settings.TutorialOffered) yield return TutorialOffer();
        }

        /// <summary>Offered once, until the player takes it or says no.</summary>
        private VisualElement TutorialOffer()
        {
            void Answered(Action next)
            {
                Settings.TutorialOffered = true;
                App.Save();
                next();
            }
            return Ui.Box("panel home-offer", Ui.Text(T("tutorialOffer"), "home-offer-text"), Ui.Box("home-offer-buttons",
                Ui.Button(T("skip"), "btn-quiet btn-small", () => Answered(Again)),
                Ui.Button(T("startTutorial"), "btn-secondary btn-small", () => Answered(App.ShowTutorial))));
        }

        // ---- Online ----

        private CoinTable Stake => Online.Account?.Tables.FirstOrDefault(t => t.Entry == Settings.Entry) ?? Online.Account?.Tables[0];

        private VisualElement OnlineTable()
        {
            CoinTable table = Stake;
            bool enough = IsConnected && Online.Account.Coins >= table.MinCoins;
            Button play = PlayButton(() => Do(done => Online.QuickPlay(Match, table.Entry, done), App.ShowOnline));
            play.name = "quick";
            play.SetEnabled(enough && Online.Room == null);
            return TableWith(play, Describe(Match) + (table == null ? string.Empty : " · " + Stakes(table.Entry, table.Prize)), App.ShowOnlineSetup);
        }

        private IEnumerable<VisualElement> OnlineParts()
        {
            CoinTable table = Stake;
            bool enough = IsConnected && Online.Account.Coins >= table.MinCoins;
            if (IsConnected && !enough) yield return Ui.Text(T("minCoins", Strings.Amount(table.MinCoins)), "caption warn gap");
            Button friends = Ui.IconButton(Glyph.People, T("withFriends"), "btn-secondary", () => Do(done => Online.CreateRoom(Match, table.Entry, false, done), App.ShowOnline));
            Button code = Ui.IconButton(Glyph.Phone, T("enterCode"), "btn-secondary", AskCode);
            (friends.name, code.name) = ("create", "code");
            friends.SetEnabled(enough && Online.Room == null);
            code.SetEnabled(IsConnected && Online.Room == null);
            yield return Ui.Box("pair home-pair", friends, code);
            if (Online.Room is { IsOver: false } room)
            {
                yield return Ui.Text(T("resumeOnline"), "home-section");
                yield return Ui.Row(Glyph.Play, "resume", room.IsQuick ? T("quickPlay") : T("roomNamed", RoomState.Pretty(room.Code)), T(room.IsPlaying ? "gameRuns" : "roomWaits"), "home-row-new", App.ShowOnline);
            }
            if (!IsConnected)
            {
                Button offline = Ui.Button(T("playOffline"), "btn-link", () => App.ShowHomeSide(false));
                offline.name = "playOffline";
                yield return offline;
            }
            yield return Ui.Text(T("coinsInfo"), "caption center");
        }

        private MatchSettings Match => new MatchSettings(Settings.Players, Settings.Mode, Settings.Houses, Settings.UnderNineLoses);

        /// <summary>One line in one place: connecting, no connection, the daily reward or the free refill.</summary>
        private VisualElement Status(OnlineAccount me)
        {
            VisualElement line = Ui.Box("home-status");
            line.name = "status";
            void Fill(VisualElement sign, string text, Button button)
            {
                line.Add(sign);
                line.Add(Ui.Text(text, "home-status-text"));
                if (button != null) line.Add(button);
            }
            if (Online.Connection == ConnectionState.Off) Fill(new Icon(Glyph.Globe), T("offlineOff"), Ui.Button(T("tryAgain"), "btn-secondary", () => Online.Connect(App.PlayerName)));
            else if (!IsConnected) Fill(new Spinner(!Settings.ReduceMotion), T(me == null ? "connecting" : "connectingAgain"), null);
            else if (me.RefillSeconds == 0) Fill(new Icon(Glyph.Gift), T("refill", Strings.Amount(me.RefillCoins)), Claim(Online.ClaimRefill));
            else if (me.CanClaimDaily) Fill(new Icon(Glyph.Gift), me.DailyCoins == 0 ? T("dailyRich") : T("daily", Strings.Amount(me.DailyCoins)), Claim(Online.ClaimDaily));
            else Fill(new Icon(Glyph.Check), me.RefillSeconds > 0 ? T("refillWait", me.RefillSeconds / 3600, me.RefillSeconds / 60 % 60) : T("dailyDone"), null);
            if (IsConnected) line.RegisterCallback<ClickEvent>(e => { if (!(e.target is Button)) ShowDays(me); });
            return line;
        }

        private Button Claim(Action<Action<JsonObject>> request, Action pressed = null)
        {
            Button claim = Ui.Button(T("claim"), "btn-primary", () =>
            {
                pressed?.Invoke();
                Do(request, () =>
                {
                    App.Sounds.Play(Sound.Coins);
                    App.Haptics.Thud();
                });
            });
            claim.name = "claim";
            return claim;
        }

        private void ShowDays(OnlineAccount me)
        {
            VisualElement days = Ui.Box("days");
            int last = me.StreakRewards.Count, today = Math.Min(me.StreakDay, last);
            for (int day = 1; day <= last; day++)
            {
                bool done = day < today || (day == today && !me.CanClaimDaily);
                VisualElement box = Ui.Box("day" + (day == today ? " day-today" : string.Empty) + (done ? " day-done" : string.Empty), Ui.Text(day == last ? day + "+" : day.ToString(), "day-number"));
                box.Add(done ? (VisualElement)new Icon(Glyph.Check, "icon icon-small") : Ui.Text(me.StreakRewards[day - 1].ToString(), "day-coins"));
                days.Add(box);
            }
            string text = !me.CanClaimDaily ? T("dailyDone") : me.DailyCoins == 0 ? T("dailyRich") : T("daily", Strings.Amount(me.DailyCoins));
            VisualElement sheet = null;
            var content = new List<VisualElement> { Ui.Text(text, "body"), days };
            if (me.CanClaimDaily) content.Add(Claim(Online.ClaimDaily, () => sheet.RemoveFromHierarchy()));
            sheet = Ui.Sheet(App.Root, T("coin_daily_reward"), content.ToArray());
        }

        private void AskCode()
        {
            var code = new TextField { maxLength = 9 }.With("field code-field");
            code.name = "code-field";
            code.textEdition.placeholder = "K7M-4QX";
            VisualElement sheet = null;
            void Go()
            {
                string typed = code.value;
                // Else the keyboard stays open over the next page.
                if (code.textEdition.touchScreenKeyboard is TouchScreenKeyboard keyboard) keyboard.active = false;
                code.Blur();
                sheet.RemoveFromHierarchy();
                Join(typed);
            }
            // The sixth letter joins by itself.
            code.RegisterValueChangedCallback(e => { if (e.newValue.Count(char.IsLetterOrDigit) == RoomCodeLength) Go(); });
            Button join = Ui.Button(T("join"), "btn-primary btn-big", Go);
            join.name = "join";
            sheet = Ui.Sheet(App.Root, T("enterCode"), code, join);
            code.schedule.Execute(() => code.Focus());
        }

        private const int RoomCodeLength = 6;

        // ---- Parts ----

        private static Button PlayButton(Action onClick) => Ui.IconButton(Glyph.Play, T("play"), "btn-primary home-play", onClick);

        /// <summary>What "Play" will start, and a way to change it.</summary>
        private static VisualElement Line(string text, Action onChange)
        {
            Button change = Ui.Button(T("change"), "btn-link", onChange);
            change.name = "change";
            return Ui.Box("home-line", Ui.Text(text, "caption"), change);
        }
    }

    /// <summary>The privacy policy or the terms: the same text as in docs; the project setup copies it.</summary>
    internal sealed class DocumentScreen : AppScreen
    {
        private readonly string _title;
        private readonly string _resource;
        private readonly Action _back;

        public DocumentScreen(App app, string title, string resource, Action back) : base(app) => (_title, _resource, _back) = (title, resource, back);

        public override VisualElement Build()
        {
            var parts = new List<VisualElement>();
            foreach (string line in Resources.Load<TextAsset>(_resource).text.Split('\n').Skip(1).Select(l => l.Trim()).Where(l => l.Length > 0))
            {
                if (line.StartsWith("## ", StringComparison.Ordinal)) parts.Add(Ui.Text(line.Substring(3), "heading gold policy-head"));
                else parts.Add(Ui.Text(line.StartsWith("- ", StringComparison.Ordinal) ? "•  " + line.Substring(2) : line, "body policy-line"));
            }
            return Ui.Box("screen", Ui.Header(T(_title), OnBack), Ui.Scroll(Ui.Box("panel", parts.ToArray())));
        }

        public override void OnBack() => _back();
    }

    internal sealed class SettingsScreen : AppScreen
    {
        public SettingsScreen(App app) : base(app) { }

        public override VisualElement Build() => Ui.Box("screen", Ui.Header(T("settings"), OnBack),
            Ui.Scroll(Content(App, App.ShowSettings, false).Prepend(ProfileSheet.Panel(App)).Append(Ui.IconButton(Glyph.Shield, T("privacy"), "btn-secondary", App.ShowPrivacy)).Append(Ui.IconButton(Glyph.Book, T("terms"), "btn-secondary btn-gap", App.ShowTerms)).ToArray()));

        public static string LanguageName(Language language) => language switch
        {
            Language.Hindi => "हिन्दी",
            Language.Punjabi => "ਪੰਜਾਬੀ",
            _ => language.ToString(),
        };

        /// <summary>Shared with the in-game menu. <paramref name="rebuild"/> refreshes the texts after a language change.</summary>
        public static VisualElement[] Content(App app, Action rebuild, bool inGame)
        {
            GameSettings s = app.Data.Settings;
            VisualElement Toggle(string key, bool value, Action<bool> set) => Ui.Switch(T(key), value, v =>
            {
                set(v);
                app.SettingsChanged();
            });
            // Looks are chosen by their colour, so no names have to be read or translated.
            VisualElement Looks<TValue>(string name, TValue[] values, TValue selected, Func<TValue, Color> colour, Action<TValue> set)
            {
                VisualElement row = Ui.Box("swatches swatches-left");
                foreach (TValue value in values)
                {
                    Button swatch = null;
                    swatch = Ui.Button(string.Empty, "swatch", () =>
                    {
                        set(value);
                        foreach (VisualElement other in row.Children()) other.EnableInClassList("swatch-on", other == swatch);
                        app.SettingsChanged();
                    });
                    swatch.name = name + "-" + value;
                    swatch.style.backgroundColor = colour(value);
                    swatch.EnableInClassList("swatch-on", Equals(value, selected));
                    row.Add(swatch);
                }
                return row;
            }
            VisualElement Choice<TValue>(TValue[] values, TValue selected, Func<TValue, string> label, Action<TValue> set) => Ui.Pills(values, selected, label, v =>
            {
                set(v);
                app.SettingsChanged();
            });

            VisualElement alerts = Ui.Box("panel set-list", Toggle("sound", s.Sound, v => s.Sound = v), Toggle("vibration", s.Vibration, v => s.Vibration = v));
            VisualElement rules = Ui.Box("set-rule", Toggle("underNine", s.UnderNineLoses, v => s.UnderNineLoses = v), Ui.Text(T("underNineInfo"), "caption help"));
            var parts = new List<VisualElement>
            {
                Ui.Text(T("setLook"), "set-title"),
                Ui.Box("panel",
                    Ui.Text(T("language"), "label"),
                    Choice(new[] { Language.English, Language.Hinglish, Language.Hindi, Language.Punjabi }, s.Language, LanguageName, l =>
                    {
                        s.Language = l;
                        app.SettingsChanged();
                        rebuild();
                    }),
                    Ui.Text(T("languageInfo"), "caption help"),
                    Ui.Text(T("look"), "label"),
                    Choice(new[] { Look.Dark, Look.Light }, s.Look, l => T(l == Look.Dark ? "lookDark" : "lookLight"), l => s.Look = l),
                    Ui.Text(T("theme"), "label"),
                    Looks("theme", (TableTheme[])Enum.GetValues(typeof(TableTheme)), s.Theme, t => Palette.Felt(t).inner, t =>
                    {
                        bool wasLight = s.Look == Look.Light;
                        // The colours of the table belong to the dark look.
                        (s.Theme, s.Look) = (t, Look.Dark);
                        if (wasLight) rebuild();
                    }),
                    Ui.Text(T("cardBack"), "label"),
                    Looks("back", (CardBackStyle[])Enum.GetValues(typeof(CardBackStyle)), s.CardBack, Palette.Back, b => s.CardBack = b)),
                Ui.Text(T("setGame"), "set-title"),
                Ui.Box("panel set-list",
                    Toggle("hints", s.Hints, v => s.Hints = v),
                    Toggle("askFirst", s.AskFirst, v => s.AskFirst = v),
                    Toggle("fastGame", s.Fast, v => s.Fast = v)),
                Ui.Text(T("setCards"), "set-title"),
                Ui.Box("panel set-list",
                    Toggle("largeText", s.LargeText, v => s.LargeText = v),
                    Toggle("fourColour", s.FourColourCards, v => s.FourColourCards = v),
                    Toggle("reduceMotion", s.ReduceMotion, v => s.ReduceMotion = v)),
                Ui.Text(T("setSound"), "set-title"),
                alerts,
            };
            if (!inGame) parts[3].Add(rules);
            if (!inGame)
            {
                Button hidden = Ui.Button(T("hiddenPlayers"), "btn-secondary", () => PlayerSheet.ShowHidden(app));
                hidden.name = "hidden-players";
                hidden.style.marginBottom = 12;
                parts.Add(hidden);
            }
            if (app.Push?.IsAvailable == true) alerts.Add(Toggle("notifications", s.Notifications, v => s.Notifications = v));
            return parts.ToArray();
        }
    }
}
