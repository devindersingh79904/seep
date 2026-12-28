using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Bots;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Profile;
using Seep.Core.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>
    /// Chooses the kind of game. The table on top shows who will sit where, or online the coins to play for; a tap on a player
    /// changes them. The choices below take one line each, so that all of it is seen at once.
    /// </summary>
    internal sealed class SetupScreen : AppScreen
    {
        public enum Kind { Solo, Family, Online }

        private const int DeckCards = 3;
        /// <summary>Below this height the hint has no room between the players.</summary>
        private const float HintHeight = 250;
        /// <summary>Below this width the button between the players shows only its icon.</summary>
        private const float SwapWidth = 300;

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
            Vector2 scroll = _screen.Q<ScrollView>()?.scrollOffset ?? Vector2.zero;
            _screen.Clear();
            ScrollView options = Ui.Scroll(Options().ToArray());
            options.RemoveFromClassList("grow");
            options.AddToClassList("home-body");
            options.schedule.Execute(() => options.scrollOffset = scroll);
            Button start = Ui.Button(T(_kind == Kind.Online ? "ok" : "start"), "btn-primary btn-big setup-start", Start);
            start.name = "start";
            _screen.Add(Ui.Header(T(_kind == Kind.Family ? "playFamily" : _kind == Kind.Solo ? "playSolo" : "playOnline"), OnBack));
            _screen.Add(Ui.Box("home-main", _kind == Kind.Online ? Stakes() : Seats(), options));
            _screen.Add(start);
        }

        // ---- Choices ----

        private IEnumerable<VisualElement> Options()
        {
            GameSettings s = Settings;
            yield return Option("players", new[] { 2, 4 }, s.Players, n => n.ToString(), n => s.Players = n);
            yield return Option("match", new[] { MatchMode.Normal, MatchMode.Baazi }, s.Mode, m => T(m.ToString()), m => s.Mode = m, s.Mode == MatchMode.Normal ? "normalInfo" : "baaziInfo");
            yield return Option("houses", new[] { HouseRule.Multiple, HouseRule.FixTwo }, s.Houses, h => T(h.ToString()), h => s.Houses = h, s.Houses == HouseRule.Multiple ? "multipleInfo" : "fixTwoInfo");
            if (_kind == Kind.Solo) yield return Option("botLevel", new[] { BotLevel.Easy, BotLevel.Medium, BotLevel.Hard }, s.Level, l => T(l.ToString()), l => s.Level = l, "botsFair");
            if (_kind == Kind.Family) yield return Ui.Text(T("passInfo"), "caption option-info");
        }

        private VisualElement Option<TValue>(string label, TValue[] values, TValue selected, Func<TValue, string> name, Action<TValue> set, string info = null)
        {
            VisualElement option = Ui.Box("option", Ui.Box("option-line", Ui.Text(T(label), "label option-name"), Ui.Pills(values, selected, name, value =>
            {
                set(value);
                App.Save();
                Fill();
            })));
            option.name = label;
            if (info != null) option.Add(Ui.Text(T(info), "caption option-info"));
            return option;
        }

        // ---- Who sits where ----

        private VisualElement Seats()
        {
            VisualElement table = Ui.Box("setup-table", new Felt(Settings.Theme, Settings.Look == Look.Light));
            for (int seat = 0; seat < Settings.Players; seat++) table.Add(Seat(seat));
            if (_kind == Kind.Family)
            {
                VisualElement middle = Ui.Box("setup-middle", Ui.Text(T("tapPlayer"), "setup-hint"));
                if (Settings.Players == 4)
                {
                    Button swap = Ui.IconButton(Glyph.Refresh, T("swapPartners"), "btn-secondary btn-small", () =>
                    {
                        (_names[1], _names[2]) = (_names[2], _names[1]);
                        (_kinds[1], _kinds[2]) = (_kinds[2], _kinds[1]);
                        Fill();
                    });
                    swap.name = "swap";
                    middle.Insert(0, swap);
                }
                table.Add(middle);
            }
            else
            {
                VisualElement deck = Ui.Box("setup-middle setup-deck");
                for (int i = 0; i < DeckCards; i++)
                {
                    VisualElement back = Ui.Box("card card-back mini setup-card");
                    back.style.rotate = new Rotate(-12 + 12 * i);
                    deck.Add(back);
                }
                deck.pickingMode = PickingMode.Ignore;
                table.Add(deck);
            }
            table.RegisterCallback<GeometryChangedEvent>(e =>
            {
                table.EnableInClassList("setup-low", e.newRect.height < HintHeight);
                table.EnableInClassList("setup-narrow", e.newRect.width < SwapWidth);
            });
            return table;
        }

        private VisualElement Seat(int seat)
        {
            int place = Settings.Players == 2 ? seat * 2 : seat;
            bool family = _kind == Kind.Family, own = MatchSettings.SideOf(seat) == 0;
            string name = family ? Named(seat) : seat == 0 ? App.PlayerName : T("bot");
            string info = family ? KindName(_kinds[seat]) : seat == 0 ? T("you") : own ? T("partner") : T(Settings.Level.ToString());
            var parts = new VisualElement[] { new Portrait(name, !family && seat == 0 ? App.Data.Profile.Avatar : seat + 1, own), Ui.Box("setup-seat-text", Ui.Text(name, "setup-seat-name"), Ui.Text(info, "setup-seat-info")) };
            if (!family && seat > 0) return Ui.Box("setup-seat setup-seat-" + place, parts);
            Button button = Ui.Button(string.Empty, "setup-seat setup-seat-" + place, () =>
            {
                if (family) Change(seat);
                else ProfileSheet.Open(App, Again);
            });
            button.name = "seat-" + seat;
            parts[0].Add(Ui.Box("setup-edit", new Icon(Glyph.Edit, "setup-edit-icon")));
            foreach (VisualElement part in parts) button.Add(part);
            button.Query().ForEach(e => { if (e != button) e.pickingMode = PickingMode.Ignore; });
            return button;
        }

        private string Named(int seat) => string.IsNullOrWhiteSpace(_names[seat]) ? T("defaultName") : _names[seat].Trim();

        private void Again()
        {
            if (App.CurrentScreen != this) return;
            _names[0] = App.PlayerName;
            Fill();
        }

        /// <summary>The name, and whether a person or a bot plays.</summary>
        private void Change(int seat)
        {
            var field = new TextField { value = _names[seat], maxLength = PlayerProfile.MaxNameLength }.With("field");
            field.RegisterValueChangedCallback(e => _names[seat] = e.newValue);
            VisualElement levels = Ui.Box("stack", Ui.Text(T("botLevel"), "label"), Ui.Pills(new[] { BotLevel.Easy, BotLevel.Medium, BotLevel.Hard }, _kinds[seat] ?? BotLevel.Medium, l => T(l.ToString()), l => _kinds[seat] = l));
            void Show() => levels.EnableInClassList("hidden", _kinds[seat] == null);
            VisualElement who = Ui.Pills(new[] { true, false }, _kinds[seat] == null, person => T(person ? "Human" : "bot"), person =>
            {
                if (person != (_kinds[seat] == null)) _kinds[seat] = person ? (BotLevel?)null : BotLevel.Medium;
                Show();
            });
            Show();
            VisualElement sheet = null;
            Button done = Ui.Button(T("ok"), "btn-primary btn-big sheet-done", () => sheet.RemoveFromHierarchy());
            done.name = "seat-done";
            sheet = Ui.Sheet(App.Root, T("whoPlays"), field, Ui.Text(string.Empty, "sheet-space"), who, levels, done);
            // However it is closed, the table shows the change.
            sheet.RegisterCallback<DetachFromPanelEvent>(_ => _screen.schedule.Execute(() => { if (App.CurrentScreen == this) Fill(); }));
        }

        private static string KindName(BotLevel? level) => level == null ? T("Human") : T("botKind", T(level.ToString()));

        // ---- Coins ----

        /// <summary>The coins that every player puts in, and what the winner gets.</summary>
        private VisualElement Stakes()
        {
            VisualElement felt = Ui.Box("setup-table setup-coins", new Felt(Settings.Theme, Settings.Look == Look.Light));
            OnlineAccount me = App.Online?.Account;
            if (me == null) return felt;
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
            felt.Add(Ui.Box("row setup-coins-head", Ui.Text(T("prize"), "label grow on-felt"), Ui.Coins(Strings.Amount(me.Coins))));
            felt.Add(cards);
            if (me.Coins < table.MinCoins) felt.Add(Ui.Text(T("minCoins", Strings.Amount(table.MinCoins)), "caption on-felt"));
            else if (table.Entry > 0) felt.Add(Ui.Text(T(Settings.Players == 2 ? "prize2" : "prize4", Strings.Amount(table.Prize)) + (table.AllowsBots ? string.Empty : " " + T("noBotsHere")), "caption on-felt"));
            return felt;
        }

        // ---- Start ----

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
}
