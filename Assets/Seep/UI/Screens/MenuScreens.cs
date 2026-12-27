using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Profile;
using Seep.Core.Session;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    internal sealed class HomeScreen : AppScreen
    {
        private static readonly string[] Fan = { "KH", "AS", "10D", "9C" };

        private VisualElement _screen;

        public HomeScreen(App app) : base(app) { }

        public override VisualElement Build()
        {
            _screen = Ui.Box("screen");
            Fill();
            return _screen;
        }

        public override void OnBack() => Ui.Dialog(App.Root, T("exitTitle"), T("exitBody"), T("continueGame"), "btn-primary", () => { }, T("exit"), App.Quit);

        public override void OnOnlineChanged()
        {
            _screen.Clear();
            Fill();
        }

        private void Fill()
        {
            PlayerProfile p = App.Data.Profile;
            Button profile = Ui.Button(string.Empty, "profile", App.ShowScore);
            profile.Add(new Portrait(App.PlayerName, p.Avatar, true));
            profile.Add(Ui.Box("profile-text", Ui.Text(App.PlayerName, "heading clip"), Ui.Text(p.Games == 0 ? T("noGames") : T("winLine", ScoreScreen.Percent(p), p.Wins, p.Games), "caption")));
            VisualElement top = Ui.Box("home-top", profile);
            if (App.Online?.Account != null) top.Add(Ui.Coins(Strings.Amount(App.Online.Account.Coins)));

            VisualElement fan = Ui.Box("home-fan");
            for (int i = 0; i < Fan.Length; i++)
            {
                Card.TryParse(Fan[i], out Card card);
                var view = new CardView(card, App.Data.Settings.FourColourCards, "home-card");
                view.style.rotate = new Rotate(-15 + 10 * i);
                view.style.translate = new Translate(0, Mathf.Abs(i - 1.5f) * 8);
                fan.Add(view);
            }
            // The cards breathe a little, so the page does not look frozen.
            if (!App.Data.Settings.ReduceMotion)
                fan.schedule.Execute(() =>
                {
                    for (int i = 0; i < fan.childCount; i++) fan[i].style.translate = new Translate(0, Mathf.Abs(i - 1.5f) * 8 + Mathf.Sin(Time.realtimeSinceStartup * 1.6f + i * 0.9f) * 3);
                }).Every(33);
            VisualElement table = Ui.Box("home-table", new Felt(App.Data.Settings.Theme), fan, Ui.Text("Seep", "title"), Ui.Text(T("tagline"), "body center"));

            VisualElement modes = Ui.Box("stack");
            if (App.Data.Match != null) modes.Add(Mode(Glyph.Clock, "resumeYes", "resumeTitle", "mode-continue", App.ResumeMatch));
            modes.Add(Mode(Glyph.Globe, "playOnline", "playOnlineInfo", "mode-online", App.PlayOnline));
            modes.Add(Mode(Glyph.Robot, "playSolo", "playSoloInfo", "mode-solo", () => App.Play(false)));
            modes.Add(Mode(Glyph.Phone, "playFamily", "playFamilyInfo", "mode-family", () => App.Play(true)));
            modes.Add(Ui.Box("pair pair-small",
                Ui.IconButton(Glyph.Book, T("rules"), "btn-tile", App.ShowRules),
                Ui.IconButton(Glyph.Chart, T("score"), "btn-tile", App.ShowScore),
                Ui.IconButton(Glyph.Gear, T("settings"), "btn-tile", App.ShowSettings)));
            _screen.Add(top);
            if (!App.Data.Settings.TutorialOffered) _screen.Add(TutorialOffer());
            _screen.Add(table);
            _screen.Add(modes);
        }

        /// <summary>One way to play: a large coloured button with a picture, a name and one line about it.</summary>
        private static VisualElement Mode(Glyph glyph, string title, string info, string classes, Action onClick)
        {
            Button mode = Ui.Button(string.Empty, "mode " + classes, onClick);
            mode.Add(Ui.Box("mode-icon", new Icon(glyph, "icon icon-big")));
            mode.Add(Ui.Box("mode-text", Ui.Text(T(title), "mode-title"), Ui.Text(T(info), "caption")));
            return mode;
        }

        /// <summary>Offered once, until the player takes it or says no.</summary>
        private VisualElement TutorialOffer()
        {
            void Answered(Action next)
            {
                App.Data.Settings.TutorialOffered = true;
                App.Save();
                next();
            }
            return Ui.Box("panel offer", Ui.Text(T("tutorialOffer"), "body grow"),
                Ui.Button(T("skip"), "btn-small btn-quiet", () => Answered(App.ShowHome)),
                Ui.Button(T("startTutorial"), "btn-small btn-primary", () => Answered(App.ShowTutorial)));
        }
    }

    /// <summary>Chooses the kind of game and, on a shared phone, who sits where.</summary>
    internal sealed class SetupScreen : AppScreen
    {
        private readonly bool _family;
        private readonly string[] _names = new string[4];
        private readonly BotLevel?[] _kinds = { null, null, BotLevel.Medium, BotLevel.Medium };
        private VisualElement _screen;

        public SetupScreen(App app, bool family) : base(app)
        {
            _family = family;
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
            if (_family) content.Add(Seats());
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
            _screen.Add(Ui.Header(T(_family ? "playFamily" : "playSolo"), OnBack));
            _screen.Add(Ui.Scroll(content.ToArray()));
            Button start = Ui.Button(T("start"), "btn-primary btn-big", Start);
            start.name = "start";
            _screen.Add(start);
        }

        /// <summary>Players, match and houses. Shared with the online page.</summary>
        public static VisualElement Options(GameSettings s, Action changed)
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
            if (!_family)
            {
                IEnumerable<SeatConfig> bots = App.RandomNames(Settings.Players - 1).Select(n => SeatConfig.Computer(n, Settings.Level));
                App.StartMatch(bots.Prepend(SeatConfig.Human(App.PlayerName)).ToList());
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

        public override VisualElement Build() => Ui.Box("screen", Ui.Header(T("rules"), OnBack), Ui.IconButton(Glyph.Star, T("startTutorial"), "btn-primary gap", App.ShowTutorial), Content());

        /// <summary>Shared with the in-game menu.</summary>
        public static VisualElement Content() => Ui.Scroll(Enumerable.Range(1, Sections)
            .Select(i => Ui.Box("panel", Ui.Text(T("r" + i + "t"), "heading gold"), Ui.Text(T("r" + i + "b"), "body"))).ToArray());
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

            VisualElement rules = Ui.Box("panel", Toggle("underNine", s.UnderNineLoses, v => s.UnderNineLoses = v), Ui.Text(T("underNineInfo"), "caption help"));
            var parts = new List<VisualElement>
            {
                Ui.Box("panel",
                    Ui.Text(T("language"), "label"),
                    Choice(new[] { Language.English, Language.Hinglish, Language.Hindi, Language.Punjabi }, s.Language, LanguageName, l =>
                    {
                        s.Language = l;
                        app.SettingsChanged();
                        rebuild();
                    }),
                    Ui.Text(T("theme"), "label"),
                    Looks("theme", (TableTheme[])Enum.GetValues(typeof(TableTheme)), s.Theme, t => Palette.Felt(t).inner, t => s.Theme = t),
                    Ui.Text(T("cardBack"), "label"),
                    Looks("back", (CardBackStyle[])Enum.GetValues(typeof(CardBackStyle)), s.CardBack, Palette.Back, b => s.CardBack = b),
                    Ui.Text(T("speed"), "label"),
                    Choice(new[] { false, true }, s.Fast, f => f ? "2x" : "1x", f => s.Fast = f)),
                Ui.Box("panel",
                    Toggle("sound", s.Sound, v => s.Sound = v),
                    Toggle("vibration", s.Vibration, v => s.Vibration = v),
                    Toggle("fourColour", s.FourColourCards, v => s.FourColourCards = v),
                    Toggle("reduceMotion", s.ReduceMotion, v => s.ReduceMotion = v)),
            };
            if (app.Push?.IsAvailable == true) parts[1].Insert(2, Toggle("notifications", s.Notifications, v => s.Notifications = v));
            if (!inGame) parts.Add(rules);
            return parts.ToArray();
        }
    }
}
