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
            Button profile = Ui.Button(string.Empty, "chip", account ? ShowAccount : (Action)App.ShowScore);
            profile.name = "profile";
            profile.Add(new Portrait(name, account ? Online.Account.Avatar : App.Data.Profile.Avatar, true));
            profile.Add(Ui.Text(name, "chip-text"));
            Button settings = Ui.IconButton(Glyph.Gear, string.Empty, "btn-round", App.ShowSettings);
            settings.name = "settings";
            VisualElement top = Ui.Box("home-top", Ui.Box("home-logo", Ui.Text("Seep", "home-name")), profile);
            if (account)
            {
                Button coins = Ui.Button(string.Empty, "chip chip-coins", App.ShowHistory);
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
                    yield return Row(Glyph.Play, "resume", title, T("leadLine", engine.PointsOf(0), engine.PointsOf(1)), "home-row-new", App.ResumeMatch);
                }
            }
            yield return Row(Glyph.Phone, "playFamily", T("playFamily"), T("playFamilyInfo"), string.Empty, () => App.Play(true));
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
                yield return Row(Glyph.Play, "resume", room.IsQuick ? T("quickPlay") : T("roomNamed", RoomState.Pretty(room.Code)), T(room.IsPlaying ? "gameRuns" : "roomWaits"), "home-row-new", App.ShowOnline);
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
            Button Claim(Action<Action<JsonObject>> request)
            {
                Button claim = Ui.Button(T("claim"), "btn-primary", () => Do(request, () =>
                {
                    App.Sounds.Play(Sound.Coins);
                    App.Haptics.Thud();
                }));
                claim.name = "claim";
                return claim;
            }
            if (Online.Connection == ConnectionState.Off) Fill(new Icon(Glyph.Globe), T("offlineOff"), Ui.Button(T("tryAgain"), "btn-secondary", () => Online.Connect(App.PlayerName)));
            else if (!IsConnected) Fill(new Spinner(!Settings.ReduceMotion), T(me == null ? "connecting" : "connectingAgain"), null);
            else if (me.RefillSeconds == 0) Fill(new Icon(Glyph.Gift), T("refill", Strings.Amount(me.RefillCoins)), Claim(Online.ClaimRefill));
            else if (me.CanClaimDaily) Fill(new Icon(Glyph.Gift), me.DailyCoins == 0 ? T("dailyRich") : T("daily", Strings.Amount(me.DailyCoins)), Claim(Online.ClaimDaily));
            else Fill(new Icon(Glyph.Check), me.RefillSeconds > 0 ? T("refillWait", me.RefillSeconds / 3600, me.RefillSeconds / 60 % 60) : T("dailyDone"), null);
            if (IsConnected) line.RegisterCallback<ClickEvent>(e => { if (!(e.target is Button)) ShowDays(me); });
            return line;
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
            Ui.Sheet(App.Root, T("coin_daily_reward"), Ui.Text(text, "body"), days);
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

        private static VisualElement Row(Glyph glyph, string name, string title, string info, string classes, Action onClick)
        {
            Button row = Ui.Button(string.Empty, "home-row " + classes, onClick);
            row.name = name;
            row.Add(new Icon(glyph));
            row.Add(Ui.Box("home-row-text", Ui.Text(title, "home-row-title"), Ui.Text(info, "caption")));
            row.Add(new Icon(Glyph.Next));
            return row;
        }
    }

    /// <summary>Chooses the kind of game, the coins online and, on a shared phone, who sits where.</summary>
    internal sealed class SetupScreen : AppScreen
    {
        public enum Kind { Solo, Family, Online }

        private readonly Kind _kind;
        private readonly string[] _names = new string[4];
        private readonly BotLevel?[] _kinds = { null, null, BotLevel.Medium, BotLevel.Medium };
        private VisualElement _screen;

        public SetupScreen(App app, Kind kind) : base(app)
        {
            _kind = kind;
            IReadOnlyList<string> random = app.RandomNames(3);
            _names[0] = app.PlayerName;
            for (int i = 1; i < _names.Length; i++) _names[i] = random[i - 1];
        }

        private GameSettings Settings => App.Data.Settings;

        public override VisualElement Build()
        {
            _screen = Ui.Box("screen");
            Fill();
            return _screen;
        }

        private void Fill()
        {
            _screen.Clear();
            var content = new List<VisualElement> { Options(Settings, () => { App.Save(); Fill(); }) };
            if (_kind == Kind.Family) content.Add(Seats());
            else if (_kind == Kind.Online) content.Add(Stakes());
            else
            {
                content.Add(Ui.Box("panel", Ui.Text(T("botLevel"), "label"),
                    Ui.Pills(new[] { BotLevel.Easy, BotLevel.Medium, BotLevel.Hard }, Settings.Level, l => T(l.ToString()), l =>
                    {
                        Settings.Level = l;
                        App.Save();
                    }),
                    Ui.Text(T("botsFair"), "caption help")));
            }
            _screen.Add(Ui.Header(T(_kind == Kind.Family ? "playFamily" : _kind == Kind.Solo ? "playSolo" : "playOnline"), OnBack));
            ScrollView body = Ui.Scroll(content.ToArray());
            _screen.Add(body);
            if (_kind == Kind.Solo)
            {
                body.RemoveFromClassList("grow");
                body.AddToClassList("setup-body");
                _screen.Add(Places());
            }
            Button start = Ui.Button(T(_kind == Kind.Online ? "ok" : "start"), "btn-primary btn-big", Start);
            start.name = "start";
            _screen.Add(start);
        }

        /// <summary>The table as it will be: the partner opposite, the others left and right. Only where the page has room for it.</summary>
        private VisualElement Places()
        {
            VisualElement table = Ui.Box("setup-table", new Felt(Settings.Theme, Settings.Look == Look.Light));
            for (int place = 0; place < 4; place++)
            {
                if (Settings.Players == 2 && place % 2 == 1) continue;
                bool own = place == 0 || (place == 2 && Settings.Players == 4);
                string name = place == 0 ? App.PlayerName : T("bot");
                table.Add(Ui.Box("setup-seat setup-seat-" + place, new Portrait(name, place == 0 ? App.Data.Profile.Avatar : place + 1, own), Ui.Text(place == 0 ? T("you") : own ? T("partner") : T("bot"), string.Empty)));
            }
            table.RegisterCallback<GeometryChangedEvent>(e => table.style.visibility = e.newRect.height < 132 ? Visibility.Hidden : Visibility.Visible);
            return table;
        }

        /// <summary>The coins that every player puts in.</summary>
        private VisualElement Stakes()
        {
            OnlineAccount me = App.Online?.Account;
            if (me == null) return Ui.Box("hidden");
            CoinTable table = me.Tables.FirstOrDefault(t => t.Entry == Settings.Entry) ?? me.Tables[0];
            VisualElement cards = Ui.Box("stakes");
            foreach (CoinTable each in me.Tables)
            {
                int entry = each.Entry;
                Button card = Ui.Button(string.Empty, "stake" + (each == table ? " stake-on" : string.Empty), () => { Settings.Entry = entry; App.Save(); Fill(); });
                card.name = "stake-" + entry;
                card.Add(entry == 0 ? Ui.Text(T("free"), "stake-prize") : (VisualElement)Ui.Box("stake-row", new Icon(Glyph.Coin, "coin"), Ui.Text(Strings.Amount(each.Prize), "stake-prize")));
                bool few = me.Coins < each.MinCoins;
                card.Add(Ui.Text(entry == 0 ? T("freeInfo") : T("entry") + ": " + Strings.Amount(entry), "stake-entry" + (few ? " stake-few" : string.Empty)));
                card.Query().ForEach(e => { if (e != card) e.pickingMode = PickingMode.Ignore; });
                cards.Add(card);
            }
            VisualElement panel = Ui.Box("panel", Ui.Box("row", Ui.Text(T("prize"), "label grow"), Ui.Coins(Strings.Amount(me.Coins))), cards);
            if (table.Entry > 0) panel.Add(Ui.Text(T(Settings.Players == 2 ? "prize2" : "prize4", Strings.Amount(table.Prize)), "caption help"));
            if (!table.AllowsBots) panel.Add(Ui.Text(T("noBotsHere"), "caption help"));
            if (me.Coins < table.MinCoins) panel.Add(Ui.Text(T("minCoins", Strings.Amount(table.MinCoins)), "caption warn"));
            return panel;
        }

        /// <summary>Players, match and houses.</summary>
        private static VisualElement Options(GameSettings s, Action changed)
        {
            VisualElement panel = Ui.Box("panel",
                Ui.Text(T("players"), "label"),
                Ui.Pills(new[] { 2, 4 }, s.Players, n => T(n == 2 ? "players2" : "players4"), n => { s.Players = n; changed(); }),
                Ui.Text(T("match"), "label"),
                Ui.Pills(new[] { MatchMode.Normal, MatchMode.Baazi }, s.Mode, m => T(m.ToString()), m => { s.Mode = m; changed(); }),
                Ui.Text(T(s.Mode == MatchMode.Normal ? "normalInfo" : "baaziInfo"), "caption help"),
                Ui.Text(T("houses"), "label"),
                Ui.Pills(new[] { HouseRule.Multiple, HouseRule.FixTwo }, s.Houses, h => T(h.ToString()), h => { s.Houses = h; changed(); }),
                Ui.Text(T(s.Houses == HouseRule.Multiple ? "multipleInfo" : "fixTwoInfo"), "caption help"));
            return panel;
        }

        private VisualElement Seats()
        {
            VisualElement panel = Ui.Box("panel", Ui.Text(T("whoPlays"), "label"));
            for (int side = 0; side < 2; side++)
            {
                if (Settings.Players == 4) panel.Add(Ui.Box("team-head", new TeamMark(side == 0), Ui.Text(T("teamNumber", side + 1), "caption")));
                for (int seat = side; seat < Settings.Players; seat += 2) panel.Add(SeatRow(seat));
            }
            if (Settings.Players == 4) panel.Add(Ui.Button(T("swapPartners"), "btn-secondary btn-small", () =>
            {
                (_names[1], _names[2]) = (_names[2], _names[1]);
                (_kinds[1], _kinds[2]) = (_kinds[2], _kinds[1]);
                Fill();
            }));
            panel.Add(Ui.Text(T("passInfo"), "caption help"));
            return panel;
        }

        private VisualElement SeatRow(int seat)
        {
            var field = new TextField { value = _names[seat], maxLength = PlayerProfile.MaxNameLength }.With("field");
            field.RegisterValueChangedCallback(e => _names[seat] = e.newValue);
            BotLevel?[] order = { null, BotLevel.Easy, BotLevel.Medium, BotLevel.Hard };
            Button kind = null;
            kind = Ui.Button(KindName(_kinds[seat]), "btn-secondary seat-kind", () =>
            {
                _kinds[seat] = order[(Array.IndexOf(order, _kinds[seat]) + 1) % order.Length];
                kind.text = KindName(_kinds[seat]);
            });
            return Ui.Box("seat-row", field, kind);
        }

        private static string KindName(BotLevel? level) => level == null ? T("Human") : T("botKind", T(level.ToString()));

        private void Start()
        {
            if (_kind == Kind.Online)
            {
                App.ShowHome();
                return;
            }
            if (_kind == Kind.Solo)
            {
                App.StartSolo();
                return;
            }
            if (_kinds.Take(Settings.Players).Count(k => k == null) < 2)
            {
                Ui.Dialog(App.Root, T("whoPlays"), T("needHumans"), T("ok"), "btn-primary", () => { });
                return;
            }
            IReadOnlyList<string> names = PlayerNames.Resolve(_names.Take(Settings.Players).ToList());
            App.StartMatch(names.Select((n, i) => _kinds[i] is BotLevel level ? SeatConfig.Computer(n, level) : SeatConfig.Human(n)).ToList());
        }
    }

    internal sealed class RulesScreen : AppScreen
    {
        private const int Sections = 9;

        public RulesScreen(App app) : base(app) { }

        public override VisualElement Build() => Ui.Box("screen", Ui.Header(T("howToPlay"), OnBack), Ui.IconButton(Glyph.Star, T("startTutorial"), "btn-primary gap", App.ShowTutorial), Content());

        /// <summary>First the short tips that a new player sees during the game, then the rules. Shared with the in-game menu.</summary>
        public static VisualElement Content() => Ui.Scroll(Enumerable.Range(1, Sections)
            .Select(i => Ui.Box("panel", Ui.Text(T("r" + i + "t"), "heading gold"), Ui.Text(T("r" + i + "b"), "body")))
            .Prepend(Ui.Box("panel", Ui.Text(T("tip"), "heading gold"), Ui.Text(string.Join("\n", new[] { T("tip0"), T("tip1"), T("tip2", 10), T("tip3") }.Select(t => "•  " + t)), "body"))).ToArray());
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

    internal sealed class ScoreScreen : AppScreen
    {
        public ScoreScreen(App app) : base(app) { }

        public static int Percent(PlayerProfile p) => (int)Math.Round(p.WinPercent(), MidpointRounding.AwayFromZero);

        public override VisualElement Build()
        {
            PlayerProfile p = App.Data.Profile;
            VisualElement Stat(string value, string key) => Ui.Box("stat", Ui.Text(value, "stat-value"), Ui.Text(T(key), "caption center"));
            VisualElement stats = Ui.Box("stats",
                Stat(Percent(p) + "%", "statWon"), Stat(p.Wins + " / " + p.Games, "statGames"),
                Stat(p.WinStreak > 0 ? p.WinStreak.ToString() : p.LossStreak > 0 ? "-" + p.LossStreak : "0", "statStreak"), Stat(p.BestStreak.ToString(), "statBestStreak"),
                Stat(p.Seeps.ToString(), "statSeeps"), Stat(p.BestDeal.ToString(), "statBestDeal"),
                Stat(p.Deals.ToString(), "statDeals"), Stat(p.Conceded.ToString(), "statConceded"));
            return Ui.Box("screen", Ui.Header(T("score"), OnBack), Ui.Scroll(
                ProfilePanel(App), stats, Ui.Text(T("scoreInfo"), "caption center gap"),
                Ui.Button(T("resetScore"), "btn-danger", () => Ui.Dialog(App.Root, T("resetTitle"), T("resetBody"), T("resetScore"), "btn-danger", () =>
                {
                    p.ResetStats();
                    App.Save();
                    App.ShowScore();
                }, T("cancel")))));
        }

        /// <summary>Name and picture. Also shown in the settings.</summary>
        public static VisualElement ProfilePanel(App app)
        {
            PlayerProfile p = app.Data.Profile;
            var field = new TextField { value = app.PlayerName, maxLength = PlayerProfile.MaxNameLength }.With("field");
            void Changed()
            {
                app.Save();
                if (app.Online?.Account != null) app.Online.Rename(app.PlayerName, p.Avatar);
            }
            field.RegisterCallback<FocusOutEvent>(_ =>
            {
                if (field.value.Trim() == app.PlayerName) return;
                p.Name = field.value;
                field.SetValueWithoutNotify(app.PlayerName);
                Changed();
            });
            VisualElement colours = Ui.Box("swatches");
            for (int i = 0; i < App.AvatarColourCount; i++)
            {
                int index = i;
                Button swatch = null;
                swatch = Ui.Button(string.Empty, "swatch", () =>
                {
                    p.Avatar = index;
                    foreach (VisualElement other in colours.Children()) other.EnableInClassList("swatch-on", other == swatch);
                    Changed();
                });
                swatch.style.backgroundColor = App.AvatarColour(i);
                swatch.EnableInClassList("swatch-on", i == p.Avatar);
                colours.Add(swatch);
            }
            return Ui.Box("panel", Ui.Text(T("yourName"), "label"), field, Ui.Text(T("yourColour"), "label"), colours);
        }
    }

    internal sealed class SettingsScreen : AppScreen
    {
        public SettingsScreen(App app) : base(app) { }

        public override VisualElement Build() => Ui.Box("screen", Ui.Header(T("settings"), OnBack),
            Ui.Scroll(Content(App, App.ShowSettings, false).Prepend(ScoreScreen.ProfilePanel(App)).Append(Ui.IconButton(Glyph.Shield, T("privacy"), "btn-secondary", App.ShowPrivacy)).Append(Ui.IconButton(Glyph.Book, T("terms"), "btn-secondary btn-gap", App.ShowTerms)).ToArray()));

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
