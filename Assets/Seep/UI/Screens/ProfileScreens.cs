using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Seep.Core.Online;
using Seep.Core.Profile;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>What the score and the account have in common: the player on the table with their win rate, and small tiles.</summary>
    internal static class ProfileView
    {
        public static VisualElement Hero(App app, string name, int avatar, int percent, int wins, int games, Action onEdit)
        {
            Button edit = Ui.IconButton(Glyph.Edit, name, "hero-name", onEdit);
            edit.name = "edit";
            VisualElement hero = Ui.Box("hero", new Felt(app.Data.Settings.Theme, app.Data.Settings.Look == Look.Light), new Portrait(name, avatar, true), edit);
            if (games > 0) hero.Add(Ui.Text(percent + "%", "result-points result-ours"));
            hero.Add(Ui.Text(games > 0 ? Strings.Get("ofGames", wins, games) : Strings.Get("noGames"), "body on-felt"));
            return hero;
        }

        public static VisualElement Tiles(params (string value, string key)[] all) =>
            Ui.Box("stats", all.Select(t => Ui.Box("stat", Ui.Text(t.value, "stat-value"), Ui.Text(Strings.Get(t.key), "caption center"))).ToArray());
    }

    /// <summary>Name and picture.</summary>
    internal static class ProfileSheet
    {
        public static void Open(App app, Action changed)
        {
            VisualElement sheet = null;
            Button done = Ui.Button(Strings.Get("ok"), "btn-primary btn-big sheet-done", () => sheet.RemoveFromHierarchy());
            done.name = "profile-done";
            sheet = Ui.Sheet(app.Root, Strings.Get("changeName"), Fields(app, changed), done);
        }

        /// <summary>The same in the settings.</summary>
        public static VisualElement Panel(App app) => Ui.Box("panel", Fields(app, () => { }));

        private static VisualElement Fields(App app, Action changed)
        {
            PlayerProfile p = app.Data.Profile;
            var field = new TextField { value = app.PlayerName, maxLength = PlayerProfile.MaxNameLength }.With("field");
            void Changed()
            {
                app.Save();
                if (app.Online?.Account != null) app.Online.Rename(app.PlayerName, p.Avatar);
                // Not during the event: the page behind is drawn again.
                app.Root.schedule.Execute(changed);
            }
            void KeepName()
            {
                if (field.value.Trim() == app.PlayerName) return;
                p.Name = field.value;
                field.SetValueWithoutNotify(app.PlayerName);
                Changed();
            }
            field.RegisterCallback<FocusOutEvent>(_ => KeepName());
            // The sheet may close while the name is still being typed.
            field.RegisterCallback<DetachFromPanelEvent>(_ => KeepName());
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
                swatch.name = "colour-" + i;
                swatch.style.backgroundColor = App.AvatarColour(i);
                swatch.EnableInClassList("swatch-on", i == p.Avatar);
                colours.Add(swatch);
            }
            return Ui.Box("stack", Ui.Text(Strings.Get("yourName"), "label"), field, Ui.Text(Strings.Get("yourColour"), "label"), colours);
        }
    }

    /// <summary>The record of the solo games on this phone.</summary>
    internal sealed class ScoreScreen : AppScreen
    {
        private VisualElement _screen;

        public ScoreScreen(App app) : base(app) { }

        public override VisualElement Build()
        {
            PlayerProfile p = App.Data.Profile;
            var parts = new List<VisualElement>
            {
                Hero(),
                ProfileView.Tiles((p.WinStreak > 0 ? p.WinStreak.ToString() : p.LossStreak > 0 ? "-" + p.LossStreak : "0", "statStreak"), (p.BestStreak.ToString(), "statBestStreak"), (p.Seeps.ToString(), "statSeeps"),
                    (p.BestDeal.ToString(), "statBestDeal"), (p.Deals.ToString(), "statDeals"), (p.Conceded.ToString(), "statConceded")),
                Ui.Text(T("scoreInfo"), "caption center gap"),
            };
            if (p.Games > 0)
                parts.Add(Ui.Button(T("resetScore"), "btn-danger-quiet", () => Ui.Dialog(App.Root, T("resetTitle"), T("resetBody"), T("resetScore"), "btn-danger", () =>
                {
                    p.ResetStats();
                    App.Save();
                    App.ShowScore();
                }, T("cancel"))));
            _screen = Ui.Box("screen", Ui.Header(T("score"), OnBack), Ui.Scroll(parts.ToArray()));
            return _screen;
        }

        private VisualElement Hero()
        {
            PlayerProfile p = App.Data.Profile;
            return ProfileView.Hero(App, App.PlayerName, p.Avatar, (int)Math.Round(p.WinPercent(), MidpointRounding.AwayFromZero), p.Wins, p.Games, () => ProfileSheet.Open(App, Refresh));
        }

        /// <summary>Only the name and the picture can have changed.</summary>
        private void Refresh()
        {
            if (App.CurrentScreen != this) return;
            VisualElement old = _screen.Q(className: "hero"), parent = old.parent;
            parent.Insert(parent.IndexOf(old), Hero());
            old.RemoveFromHierarchy();
        }
    }

    /// <summary>The online player: record, coins, login and the way to delete it all.</summary>
    internal sealed class AccountScreen : OnlinePage
    {
        private VisualElement _screen;
        private string _shown;

        public AccountScreen(App app) : base(app) { }

        public override VisualElement Build()
        {
            _screen = Ui.Box("screen");
            Fill();
            return _screen;
        }

        public override void OnOnlineChanged()
        {
            // After deleting there is nothing to show here.
            if (Online.Account == null) App.ShowHome();
            else Fill();
        }

        private void Fill()
        {
            OnlineAccount me = Online.Account;
            if (me == null) return;
            string now = $"{me.Name} {me.Avatar} {me.Coins} {me.IsGuest} {string.Join(",", me.Providers)} {string.Join(",", Online.Logins)} {me.Stats.Games} {me.Stats.Wins}";
            if (now == _shown) return;
            _shown = now;
            Vector2 scroll = _screen.Q<ScrollView>()?.scrollOffset ?? Vector2.zero;
            OnlineStats s = me.Stats;
            Button delete = Ui.Button(T("deleteAccount"), "btn-danger-quiet", () =>
                Ui.Dialog(App.Root, T("deleteTitle"), T("deleteBody"), T("deleteAccount"), "btn-danger", () => Do(Online.DeleteAccount), T("cancel")));
            delete.name = "delete";
            ScrollView body = Ui.Scroll(
                ProfileView.Hero(App, me.Name, me.Avatar, s.WinPercent, s.Wins, s.Games, () => ProfileSheet.Open(App, () => { })),
                ProfileView.Tiles((s.BestStreak.ToString(), "statBestStreak"), (s.Seeps.ToString(), "statSeeps"), (s.LeavePercent + "%", "statLeft")),
                Login(me),
                Ui.Row(Glyph.Coin, "history", T("coinHistory"), null, string.Empty, () => App.ShowHistory(App.ShowAccount)),
                delete);
            body.schedule.Execute(() => body.scrollOffset = scroll);
            _screen.Clear();
            _screen.Add(Ui.Header(T("account"), OnBack, Ui.Coins(Strings.Amount(me.Coins))));
            _screen.Add(body);
        }

        private VisualElement Login(OnlineAccount me)
        {
            if (!me.IsGuest) return Ui.Box("panel row", new Icon(Glyph.Check, "icon account-check", Palette.Gold), Ui.Text(T("linked", string.Join(", ", me.Providers.Select(ProviderName))), "body grow"));
            VisualElement panel = Ui.Box("panel", Ui.Text(T(Online.Logins.Count > 0 ? "guestInfo" : "guestOnly"), "body center"));
            foreach (string provider in Online.Logins)
                panel.Add(Ui.Button(T("loginWith", ProviderName(provider)), "account-login btn-" + provider, () => Do(done => Online.BeginLogin(provider, answer =>
                {
                    if (answer.Flag("ok")) Application.OpenURL(answer.Text("url"));
                    done(answer);
                }))));
            return panel;
        }
    }

    /// <summary>Every change of the coin balance, a page at a time.</summary>
    internal sealed class HistoryScreen : AppScreen
    {
        private readonly Action _back;
        private VisualElement _screen;

        public HistoryScreen(App app, Action back) : base(app) => _back = back;

        public override VisualElement Build()
        {
            _screen = Ui.Box("screen");
            Open(null);
            return _screen;
        }

        public override void OnBack() => _back();

        private void Open(string cursor)
        {
            Show(null, Ui.Box("grow center-column", new Spinner(!App.Data.Settings.ReduceMotion)));
            App.Online.ShowHistory(cursor, page =>
            {
                if (App.CurrentScreen == this) Show(page, Ui.Text(T("sorry"), "body center grow"));
            });
        }

        private void Show(CoinHistory page, VisualElement otherwise)
        {
            _screen.Clear();
            _screen.Add(Ui.Header(T("coinHistory"), OnBack, App.Online.Account == null ? null : Ui.Coins(Strings.Amount(App.Online.Account.Coins))));
            if (page == null)
            {
                _screen.Add(otherwise);
                return;
            }
            VisualElement list = Ui.Box("panel set-list");
            foreach (CoinMovement m in page.Items)
            {
                DateTimeOffset.TryParse(m.At, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset at);
                bool plus = m.Amount > 0;
                list.Add(Ui.Box("sum-row coin-row",
                    Ui.Box("coin-text", Ui.Text(T("coin_" + m.Type), "home-row-title"), Ui.Text(at.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture), "caption")),
                    Ui.Box("coin-amounts", Ui.Text((plus ? "+" : string.Empty) + Strings.Amount(m.Amount), "coin-amount" + (plus ? " gold" : string.Empty)), Ui.Text(Strings.Amount(m.Balance), "caption"))));
            }
            _screen.Add(Ui.Scroll(list));
            if (page.Previous == null && page.Next == null) return;
            Button newer = Ui.Button(T("newer"), "btn-secondary grow", () => Open(page.Previous)), older = Ui.Button(T("older"), "btn-secondary grow", () => Open(page.Next));
            newer.SetEnabled(page.Previous != null);
            older.SetEnabled(page.Next != null);
            _screen.Add(Ui.Box("pair", newer, older));
        }
    }
}
