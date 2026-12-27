using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Seep.Audio;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Profile;
using UnityEngine;
using UnityEngine.UIElements;

namespace Seep.UI.Screens
{
    /// <summary>Online play: coins, daily reward, finding a game, and the room while waiting. It always shows what the server last said.</summary>
    internal sealed class OnlineScreen : AppScreen
    {
        private VisualElement _screen;
        private string _code = string.Empty;
        private int _entry = -1;
        private bool _choosing;
        private bool _busy;
        private bool _playing;

        public OnlineScreen(App app) : base(app) { }

        private bool _leaving;

        private OnlineClient Online => App.Online;
        private GameSettings Settings => App.Data.Settings;

        public override VisualElement Build()
        {
            _screen = Ui.Box("screen");
            Fill();
            return _screen;
        }

        public override void OnBack()
        {
            if (Online.Room is { IsOver: false }) ConfirmLeaveRoom();
            else App.ShowHome();
        }

        public override void OnOnlineChanged()
        {
            // Rebuilding would close the keyboard while a code is being typed.
            if (_screen.focusController?.focusedElement is TextField && Online.Room == null && Online.Connection == ConnectionState.Online) return;
            Fill();
            App.FollowLink();
        }

        private void Fill()
        {
            if (Online.Game != null && !_playing)
            {
                // Coming back to a match that went on without this phone.
                _playing = true;
                App.ResumeRemoteGame();
                return;
            }
            float scroll = _screen.Q<ScrollView>()?.scrollOffset.y ?? 0;
            _screen.Clear();
            if (Online.Account == null || Online.Connection != ConnectionState.Online)
            {
                _screen.Add(Ui.Header(T("online"), OnBack));
                _screen.Add(Ui.Box("grow center-column", new Icon(Glyph.Globe, "icon icon-huge"),
                    Ui.Text(T(Online.Connection == ConnectionState.Off ? "offlineOff" : "connecting"), "heading center"),
                    Ui.Text(T("offlineHint"), "body center gap"),
                    Online.Connection == ConnectionState.Off ? Ui.Button(T("tryAgain"), "btn-primary", () => { Online.Connect(App.PlayerName); Fill(); }) : Ui.Box("hidden")));
                return;
            }
            if (Online.Room?.IsOver == true && !_leaving)
            {
                _leaving = true;
                Online.LeaveRoom();
            }
            if (Online.Room is { IsOver: false }) ShowRoom(Online.Room);
            else ShowLobby(Online.Account);
            if (_screen.Q<ScrollView>() is ScrollView view) view.schedule.Execute(() => view.scrollOffset = new Vector2(0, scroll));
        }

        // ---- Finding a game ----

        private void ShowLobby(OnlineAccount me)
        {
            Button profile = Ui.Button(string.Empty, "profile", ShowAccount);
            profile.Add(new Portrait(me.Name, me.Avatar, true));
            profile.Add(Ui.Box("profile-text", Ui.Text(me.Name, "heading clip"), Ui.Text(T("onlineLine", me.Stats.WinPercent, me.Stats.Games), "caption")));
            Button coins = Ui.Button(string.Empty, "coins-button", App.ShowHistory);
            coins.Add(Ui.Coins(Strings.Amount(me.Coins)));
            _screen.Add(Ui.Box("home-top", Ui.IconButton(Glyph.Back, string.Empty, "btn-quiet", OnBack), profile, coins));

            if (_entry < 0 || me.Tables.All(t => t.Entry != _entry)) _entry = me.Tables[0].Entry;
            CoinTable table = me.Tables.First(t => t.Entry == _entry);
            VisualElement stakes = Ui.Box("panel", Ui.Text(T("entry"), "label"),
                Ui.Pills(me.Tables.Select(t => t.Entry).ToArray(), _entry, e => e == 0 ? T("free") : Strings.Amount(e), e => { _entry = e; Fill(); }),
                Ui.Text(table.Entry == 0 ? T("freeInfo") : T(Settings.Players == 2 ? "prize2" : "prize4", Strings.Amount(table.Prize)), "caption help"));
            if (me.Coins < table.MinCoins) stakes.Add(Ui.Text(T("minCoins", Strings.Amount(table.MinCoins)), "caption warn"));

            var code = new TextField { value = _code, maxLength = 9 }.With("field");
            code.name = "code";
            code.textEdition.placeholder = "K7M-4QX";
            code.RegisterValueChangedCallback(e => _code = e.newValue);
            VisualElement join = Ui.Box("panel", Ui.Text(T("haveCode"), "label"), Ui.Box("seat-row", code, Ui.Button(T("join"), "btn-secondary seat-kind", () => Join(_code))));

            // The table is one line; its choices open only when the player wants another table.
            Button change = Ui.Button(T(_choosing ? "ok" : "change"), "btn-small btn-secondary", () => { _choosing = !_choosing; Fill(); });
            change.name = "change";
            string game = string.Join(" · ", T(Settings.Players == 2 ? "players2" : "players4"), T(Settings.Mode.ToString()), T(Settings.Houses.ToString()));
            string coinLine = table.Entry == 0 ? T("free") : T("entryPrize", Strings.Amount(table.Entry), Strings.Amount(table.Prize));
            VisualElement summary = Ui.Box("panel row table-line", Ui.Box("grow table-line-text", Ui.Text(game, "label clip"), Ui.Text(coinLine, "caption table-line-coins")), change);
            var content = new List<VisualElement> { Reward(me), summary };
            if (_choosing)
            {
                content.Add(SetupScreen.Options(Settings, () => { App.Save(); Fill(); }));
                content.Add(stakes);
            }
            else if (me.Coins < table.MinCoins) summary.Q(className: "table-line-text").Add(Ui.Text(T("minCoins", Strings.Amount(table.MinCoins)), "caption warn"));
            content.Add(join);
            content.Add(Ui.Text(T("coinsInfo"), "caption center gap"));
            _screen.Add(Ui.Scroll(content.ToArray()));
            Button quick = Ui.IconButton(Glyph.Globe, T("quickPlay"), "btn-primary btn-big", () => Do(done => Online.QuickPlay(Match, _entry, done)));
            quick.name = "quick";
            Button create = Ui.IconButton(Glyph.People, T("createRoom"), "btn-secondary", () => Do(done => Online.CreateRoom(Match, _entry, false, done)));
            create.name = "create";
            quick.SetEnabled(me.Coins >= table.MinCoins && !_busy);
            create.SetEnabled(me.Coins >= table.MinCoins && !_busy);
            _screen.Add(Ui.Box("stack", quick, create));
        }

        private MatchSettings Match => new MatchSettings(Settings.Players, Settings.Mode, Settings.Houses, Settings.UnderNineLoses);

        private VisualElement Reward(OnlineAccount me)
        {
            if (me.RefillSeconds == 0) return Ui.Box("panel reward", new Icon(Glyph.Gift, "icon icon-big", Palette.Gold), Ui.Text(T("refill", Strings.Amount(me.RefillCoins)), "body grow"),
                Ui.Button(T("claim"), "btn-small btn-primary", () => Claim(Online.ClaimRefill)));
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
            VisualElement row = Ui.Box("row", new Icon(Glyph.Gift, "icon icon-big", Palette.Gold), Ui.Text(text, "body grow reward-text"));
            if (me.CanClaimDaily)
            {
                Button claim = Ui.Button(T("claim"), "btn-small btn-primary", () => Claim(Online.ClaimDaily));
                claim.name = "claim";
                row.Add(claim);
            }
            VisualElement panel = Ui.Box("panel", row, days);
            if (me.RefillSeconds > 0) panel.Add(Ui.Text(T("refillWait", me.RefillSeconds / 3600, (me.RefillSeconds / 60) % 60), "caption help"));
            return panel;
        }

        private void Claim(Action<Action<JsonObject>> request) => Do(request, () =>
        {
            App.Sounds.Play(Sound.Coins);
            App.Haptics.Thud();
        });

        public void Join(string code) => Do(done => Online.JoinRoom(code, done));

        /// <summary>Sends one request at a time and shows the reason when it is refused.</summary>
        private void Do(Action<Action<JsonObject>> request, Action onDone = null)
        {
            if (_busy) return;
            _busy = true;
            request(answer =>
            {
                _busy = false;
                if (answer.Flag("ok")) onDone?.Invoke();
                else Notice(Strings.OnlineError(answer.Text("error")));
            });
        }

        private void Notice(string text) => Ui.Dialog(App.Root, T("sorry"), text, T("ok"), "btn-primary", () => { });

        // ---- The room ----

        private void ShowRoom(RoomState room)
        {
            _screen.Add(Ui.Header(T(room.IsQuick ? "quickPlay" : "room"), OnBack, Ui.Coins(Strings.Amount(Online.Account.Coins))));
            string kind = $"{T(room.Settings.Players == 2 ? "players2" : "players4")} · {T(room.Settings.Mode.ToString())} · {T(room.Settings.Houses.ToString())}";
            VisualElement info = Ui.Box("panel center-column", Ui.Text(kind, "body center"), Ui.Text(room.Entry == 0 ? T("free") : T("entryPrize", Strings.Amount(room.Entry), Strings.Amount(room.Prize)), "body center gold"));
            VisualElement seats = Ui.Box("panel room-table", new Felt(Settings.Theme));
            foreach (int side in new[] { 0, 1 })
            {
                bool own = side == MatchSettings.SideOf(room.MySeat);
                VisualElement team = Ui.Box("room-team");
                if (room.Seats.Count == 4) team.Add(Ui.Box("team-head", new TeamMark(own), Ui.Text(T(own ? "yourTeam" : "theirTeam"), "caption")));
                for (int seat = side; seat < room.Seats.Count; seat += 2) team.Add(RoomSeatView(room, seat, own));
                seats.Add(team);
            }

            VisualElement buttons = Ui.Box("stack");
            if (room.IsQuick && !room.IsFull) buttons.Add(Ui.Text(T("searching"), "heading center searching"));
            else if (room.IAmHost)
            {
                Button start = Ui.Button(T(!room.IsFull ? "waitFull" : room.Seats.All(s => s.IsHost || s.IsReady) ? "start" : "waitReady"), "btn-primary btn-big", () => Do(Online.StartGame));
                start.name = "start";
                start.SetEnabled(room.IsFull && room.Seats.All(s => s.IsHost || s.IsReady));
                buttons.Add(start);
            }
            else
            {
                bool ready = room.Seats[room.MySeat].IsReady;
                Button toggle = Ui.Button(T(ready ? "notReadyButton" : "readyButton"), ready ? "btn-secondary btn-big" : "btn-primary btn-big", () => Online.SetReady(!ready));
                toggle.name = "ready";
                buttons.Add(toggle);
            }

            if (room.IsQuick) _screen.Add(Ui.Scroll(info, seats));
            else
            {
                VisualElement code = Ui.Box("panel center-column", Ui.Text(T("roomCode"), "caption"), Ui.Text(RoomState.Pretty(room.Code), "code"),
                    Ui.Box("pair", Ui.IconButton(Glyph.Copy, T("copy"), "btn-secondary btn-small", () => { GUIUtility.systemCopyBuffer = RoomState.Pretty(room.Code); App.Haptics.Tick(); }),
                        Ui.IconButton(Glyph.Share, T("share"), "btn-primary btn-small", () => Share(room))));
                _screen.Add(Ui.Scroll(code, info, seats, Ui.Text(T(room.IAmHost ? "hostHint" : "guestHint"), "caption center gap")));
            }
            _screen.Add(buttons);
        }

        private VisualElement RoomSeatView(RoomState room, int index, bool own)
        {
            RoomSeat seat = room.Seats[index];
            bool mine = index == room.MySeat;
            if (seat.IsFree)
            {
                VisualElement free = Ui.Box("room-seat room-seat-free", Ui.Text(T(room.IsQuick ? "searchingSeat" : "freeSeat"), "body center"));
                if (room.IsQuick) return free;
                VisualElement actions = Ui.Box("pair");
                if (room.Seats.Count == 4 && MatchSettings.SideOf(index) != MatchSettings.SideOf(room.MySeat)) actions.Add(Ui.Button(T("sitHere"), "btn-tiny btn-secondary", () => Online.TakeSeat(index)));
                if (room.IAmHost) actions.Add(Ui.IconButton(Glyph.Robot, T("addBot"), "btn-tiny btn-secondary", () => Do(done => Online.Ask(new JsonObject { ["do"] = "bot", ["seat"] = index, ["bot"] = true }, done))));
                free.Add(actions);
                return free;
            }
            string state = seat.IsBot ? T("bot") : seat.IsHost ? T("host") : seat.IsAway ? T("away") : T(seat.IsReady ? "isReady" : "notReadyYet");
            var view = Ui.Box("room-seat", new Portrait(seat.Name, seat.Avatar, own), Ui.Box("profile-text", Ui.Text(mine ? T("youNamed", seat.Name) : seat.Name, "label clip"), Ui.Text(state, "caption")));
            if (seat.IsBot && room.IAmHost && !room.IsQuick) view.Add(Ui.IconButton(Glyph.Close, string.Empty, "btn-quiet", () => Online.SetBot(index, false)));
            else if (!seat.IsBot) view.RegisterCallback<ClickEvent>(_ => PlayerSheet.Show(App, seat, index, mine, null));
            return view;
        }

        private void Share(RoomState room)
        {
            string text = T("shareText", RoomState.Pretty(room.Code), App.ServerAddress + "/r/" + room.Code);
#if UNITY_ANDROID && !UNITY_EDITOR
            using var intentClass = new AndroidJavaClass("android.content.Intent");
            using var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND");
            using (intent.Call<AndroidJavaObject>("setType", "text/plain")) { }
            using (intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text)) { }
            using AndroidJavaObject chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, null);
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            activity.Call("startActivity", chooser);
#else
            GUIUtility.systemCopyBuffer = text;
            Notice(T("copied"));
#endif
        }

        private void ConfirmLeaveRoom() => Ui.Dialog(App.Root, T("leaveRoomTitle"), T("leaveRoomBody"), T("leaveRoom"), "btn-danger", Online.LeaveRoom, T("stay"));

        // ---- Account ----

        private void ShowAccount()
        {
            OnlineAccount me = Online.Account;
            VisualElement sheet = null;
            var parts = new List<VisualElement> { PlayerSheet.Stats(me.Stats) };
            if (me.IsGuest)
            {
                parts.Add(Ui.Text(T(Online.Logins.Count > 0 ? "guestInfo" : "guestOnly"), "body gap"));
                foreach (string provider in Online.Logins)
                {
                    parts.Add(Ui.Button(T("loginWith", ProviderName(provider)), "btn-" + provider, () =>
                    {
                        sheet.RemoveFromHierarchy();
                        Do(done => Online.BeginLogin(provider, answer =>
                        {
                            if (answer.Flag("ok")) Application.OpenURL(answer.Text("url"));
                            done(answer);
                        }));
                    }));
                }
            }
            else parts.Add(Ui.Box("shuffle", new Icon(Glyph.Check, "icon icon-small", Palette.Gold), Ui.Text(T("linked", string.Join(", ", me.Providers.Select(ProviderName))), "body")));
            for (int i = 0; i < me.Blocked.Count; i++)
            {
                int index = i;
                parts.Add(Ui.Box("seat-row row", Ui.Text(T("blockedPlayer", me.Blocked[i]), "body grow"), Ui.Button(T("unblock"), "btn-tiny btn-secondary", () =>
                {
                    sheet.RemoveFromHierarchy();
                    Do(done => Online.Unblock(index, done));
                })));
            }
            parts.Add(Ui.Button(T("changeName"), "btn-secondary", App.ShowScore));
            parts.Add(Ui.Button(T("deleteAccount"), "btn-danger", () =>
            {
                sheet.RemoveFromHierarchy();
                Ui.Dialog(App.Root, T("deleteTitle"), T("deleteBody"), T("deleteAccount"), "btn-danger", () => Do(Online.DeleteAccount), T("cancel"));
            }));
            sheet = Ui.Sheet(App.Root, me.Name, Ui.Scroll(Ui.Box("stack", parts.ToArray())));
        }

        private static string ProviderName(string provider) => char.ToUpperInvariant(provider[0]) + provider.Substring(1);

        /// <summary>Back from the browser. When this login already has an account, the player decides which one to keep.</summary>
        public void FinishLogin(string code, bool change) => Online.FinishLogin(code, change, answer =>
        {
            if (!answer.Flag("ok")) Notice(Strings.OnlineError(answer.Text("error")));
            else if (answer.Object("other") is JsonObject other)
                Ui.Dialog(App.Root, T("switchTitle"), T("switchBody", other.Text("name"), Strings.Amount(other.Number("coins")), Strings.Amount(Online.Account.Coins)), T("switchYes"), "btn-primary", () => FinishLogin(code, true), T("switchNo"));
            else App.Sounds.Play(Sound.Win);
        });
    }

    /// <summary>A player's online record, with mute, block and report for other people.</summary>
    internal static class PlayerSheet
    {
        public static VisualElement Stats(OnlineStats s)
        {
            VisualElement Stat(string value, string key) => Ui.Box("stat", Ui.Text(value, "stat-value"), Ui.Text(Strings.Get(key), "caption center"));
            return Ui.Box("stats", Stat(s.WinPercent + "%", "statWon"), Stat(s.LeavePercent + "%", "statLeft"), Stat(s.Games.ToString(), "statPlayed"),
                Stat(s.Leaves.ToString(), "statLeaves"), Stat(s.BestStreak.ToString(), "statBestStreak"), Stat(s.Seeps.ToString(), "statSeeps"));
        }

        /// <param name="muted">Seats whose messages are hidden in this match, or null outside a match.</param>
        public static void Show(App app, RoomSeat player, int seat, bool own, HashSet<int> muted)
        {
            var parts = new List<VisualElement>();
            if (player.Stats != null) parts.Add(Stats(player.Stats));
            VisualElement sheet = null;
            void Done(JsonObject answer, string key) =>
                Ui.Dialog(app.Root, player.Name, answer.Flag("ok") ? Strings.Get(key) : Strings.OnlineError(answer.Text("error")), Strings.Get("ok"), "btn-primary", () => { });
            if (!own)
            {
                if (muted != null) parts.Add(Ui.Switch(Strings.Get("mute"), muted.Contains(seat), on =>
                {
                    if (on) muted.Add(seat);
                    else muted.Remove(seat);
                }));
                parts.Add(Ui.Box("pair",
                    Ui.Button(Strings.Get("block"), "btn-secondary btn-small", () =>
                    {
                        sheet.RemoveFromHierarchy();
                        Ui.Dialog(app.Root, Strings.Get("blockTitle", player.Name), Strings.Get("blockBody"), Strings.Get("block"), "btn-danger", () => app.Online.Block(seat, a => Done(a, "blocked")), Strings.Get("cancel"));
                    }),
                    Ui.Button(Strings.Get("report"), "btn-danger btn-small", () =>
                    {
                        sheet.RemoveFromHierarchy();
                        VisualElement reasons = Ui.Box("stack");
                        VisualElement question = Ui.Sheet(app.Root, Strings.Get("reportTitle", player.Name), reasons);
                        foreach (ReportReason reason in Enum.GetValues(typeof(ReportReason)))
                            reasons.Add(Ui.Button(Strings.Get("report" + reason), "btn-secondary", () =>
                            {
                                question.RemoveFromHierarchy();
                                app.Online.Report(seat, reason, a => Done(a, "reported"));
                            }));
                    })));
            }
            sheet = Ui.Sheet(app.Root, player.Name, parts.ToArray());
        }
    }

    /// <summary>Every change of the coin balance, a page at a time.</summary>
    internal sealed class HistoryScreen : AppScreen
    {
        private VisualElement _screen;

        public HistoryScreen(App app) : base(app) { }

        public override VisualElement Build()
        {
            _screen = Ui.Box("screen");
            Open(null);
            return _screen;
        }

        public override void OnBack() => App.ShowOnline();

        private void Open(string cursor)
        {
            Show(null, "connecting");
            App.Online.ShowHistory(cursor, page =>
            {
                if (App.CurrentScreen == this) Show(page, "sorry");
            });
        }

        private void Show(CoinHistory page, string otherwise)
        {
            _screen.Clear();
            _screen.Add(Ui.Header(T("coinHistory"), OnBack, App.Online.Account == null ? null : Ui.Coins(Strings.Amount(App.Online.Account.Coins))));
            if (page == null)
            {
                _screen.Add(Ui.Text(T(otherwise), "body center grow"));
                return;
            }
            VisualElement list = Ui.Box("panel");
            foreach (CoinMovement m in page.Items)
            {
                DateTimeOffset.TryParse(m.At, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset at);
                list.Add(Ui.Box("sum-row", Ui.Box("grow", Ui.Text(T("coin_" + m.Type), "body"), Ui.Text(at.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture), "caption")),
                    Ui.Text((m.Amount > 0 ? "+" : string.Empty) + Strings.Amount(m.Amount), "sum-value " + (m.Amount > 0 ? "gold" : string.Empty)), Ui.Text(Strings.Amount(m.Balance), "sum-value muted")));
            }
            _screen.Add(Ui.Scroll(list));
            Button newer = Ui.Button(T("newer"), "btn-secondary grow", () => Open(page.Previous)), older = Ui.Button(T("older"), "btn-secondary grow", () => Open(page.Next));
            newer.SetEnabled(page.Previous != null);
            older.SetEnabled(page.Next != null);
            _screen.Add(Ui.Box("pair", newer, older));
        }
    }
}
