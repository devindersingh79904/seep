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
    /// <summary>What the home page and the room share: asking the server, and the account.</summary>
    internal abstract class OnlinePage : AppScreen
    {
        private bool _busy;

        protected OnlinePage(App app) : base(app) { }

        protected OnlineClient Online => App.Online;
        protected GameSettings Settings => App.Data.Settings;
        protected bool IsConnected => Online?.Account != null && Online.Connection == ConnectionState.Online;

        /// <summary>Sends one request at a time and shows the reason when it is refused.</summary>
        protected void Do(Action<Action<JsonObject>> request, Action onDone = null)
        {
            if (_busy) return;
            _busy = true;
            request(answer =>
            {
                _busy = false;
                if (App.CurrentScreen != this) return;
                if (answer.Flag("ok")) onDone?.Invoke();
                else Notice(T("sorry"), Strings.OnlineError(answer.Text("error")));
            });
        }

        public void Join(string code) => Do(done => Online.JoinRoom(code, done), App.ShowOnline);

        protected void Notice(string title, string text) => Ui.Dialog(App.Root, title, text, T("ok"), "btn-primary", () => { });

        /// <summary>"4 players · Baazi", and the houses only when their number is limited.</summary>
        protected static string Describe(MatchSettings s) => T(s.Players == 2 ? "players2" : "players4") + " · " + T(s.Mode.ToString()) + (s.Houses == HouseRule.FixTwo ? " · " + T("houses") + ": 2" : string.Empty);

        protected static string Stakes(int entry, int prize) => entry == 0 ? T("free") : T("entryPrize", Strings.Amount(entry), Strings.Amount(prize));

        // ---- Account ----

        protected void ShowAccount()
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
            parts.Add(Ui.Button(T("coinHistory"), "btn-secondary", App.ShowHistory));
            parts.Add(Ui.Button(T("changeName"), "btn-secondary", App.ShowScore));
            parts.Add(Ui.Button(T("deleteAccount"), "btn-danger", () =>
            {
                sheet.RemoveFromHierarchy();
                Ui.Dialog(App.Root, T("deleteTitle"), T("deleteBody"), T("deleteAccount"), "btn-danger", () => Do(Online.DeleteAccount), T("cancel"));
            }));
            sheet = Ui.Sheet(App.Root, me.Name, Ui.Box("stack", parts.ToArray()));
        }

        private static string ProviderName(string provider) => char.ToUpperInvariant(provider[0]) + provider.Substring(1);

        /// <summary>Back from the browser. When this login already has an account, the player decides which one to keep.</summary>
        public void FinishLogin(string code, bool change) => Online.FinishLogin(code, change, answer =>
        {
            if (!answer.Flag("ok")) Notice(T("sorry"), Strings.OnlineError(answer.Text("error")));
            else if (answer.Object("other") is JsonObject other)
                Ui.Dialog(App.Root, T("switchTitle"), T("switchBody", other.Text("name"), Strings.Amount(other.Number("coins")), Strings.Amount(Online.Account.Coins)), T("switchYes"), "btn-primary", () => FinishLogin(code, true), T("switchNo"));
            else App.Sounds.Play(Sound.Win);
        });
    }

    /// <summary>
    /// The room while waiting: the code, and a table where every seat has its place as in the game. Nothing scrolls and nothing
    /// moves when somebody comes or goes. The same page shows a table of strangers that is still filling.
    /// </summary>
    internal sealed class RoomScreen : OnlinePage
    {
        private VisualElement _screen;
        private Label _count;
        private string _shown;
        private bool _closed;

        public RoomScreen(App app) : base(app) { }

        public override VisualElement Build()
        {
            _screen = Ui.Box("screen");
            Fill();
            return _screen;
        }

        public override void OnBack() => Ui.Dialog(App.Root, T("leaveRoomTitle"), T("leaveRoomBody"), T("leaveRoom"), "btn-danger", Leave, T("stay"));

        public override void OnOnlineChanged() => Fill();

        public override void Tick(float seconds) => ShowCountdown();

        private void Leave()
        {
            Online.LeaveRoom();
            Close();
        }

        private void Close()
        {
            if (_closed) return;
            _closed = true;
            App.ShowHomeSide(true);
        }

        private void Fill()
        {
            if (_closed) return;
            RoomState room = Online.Room;
            if (room == null || room.IsOver)
            {
                if (room != null) Online.LeaveRoom();
                Close();
                return;
            }
            // Only a real change draws the page again, so that no tap gets lost.
            string now = string.Join("|", room.Seats.Select(s => s.IsFree ? "-" : s.Name + s.Avatar + s.IsBot + s.IsHost + s.IsReady + s.IsAway)) + room.MySeat + room.Code + IsConnected + Online.Account?.Coins + room.AllowsBots;
            if (now == _shown) return;
            _shown = now;
            _screen.Clear();
            _screen.Add(Ui.Header(T(room.IsQuick ? "finding" : "room"), OnBack, Ui.Coins(Strings.Amount(Online.Account?.Coins ?? 0))));
            VisualElement side = Ui.Box("room-side"), table = Ui.Box("room-table", new Felt(Settings.Theme, Settings.Look == Look.Light));
            if (!room.IsQuick) side.Add(CodePanel(room));
            side.Add(Ui.Text(Describe(room.Settings) + " · " + Stakes(room.Entry, room.Prize), "caption center room-info"));
            for (int seat = 0; seat < room.Seats.Count; seat++) table.Add(Seat(room, seat));
            _count = Ui.Text(string.Empty, "room-count");
            if (room.IsQuick) table.Add(Ui.Box("room-middle", _count, Ui.Text(T(room.AllowsBots ? "botsTakeSeats" : "waitFull"), "caption center")));
            VisualElement buttons = Buttons(room);
            bool wide = App.Root.ClassListContains("sideways");
            VisualElement page = Ui.Box("room-page", side, table);
            if (wide) side.Add(buttons);
            else page.Add(buttons);
            _screen.Add(page);
            ShowCountdown();
        }

        private void ShowCountdown()
        {
            if (_count == null || Online.Room == null) return;
            int left = Math.Max(0, (int)Math.Ceiling(Online.Room.BotsAt - RemoteGame.Clock()));
            string text = Online.Room.IsQuick && Online.Room.AllowsBots && left > 0 ? "0:" + left.ToString("00") : string.Empty;
            if (_count.text != text) _count.text = text;
        }

        private VisualElement CodePanel(RoomState room)
        {
            Button copy = Ui.IconButton(Glyph.Copy, string.Empty, "btn-round", () =>
            {
                GUIUtility.systemCopyBuffer = RoomState.Pretty(room.Code);
                App.Haptics.Tick();
            });
            copy.name = "copy";
            return Ui.Box("panel room-code", Ui.Box("room-code-text", Ui.Text(T("roomCode"), "caption"), Ui.Text(RoomState.Pretty(room.Code), "code")), copy,
                Ui.IconButton(Glyph.Share, T("share"), "btn-primary btn-small", () => Share(room)));
        }

        /// <summary>One button and one line, always of the same height.</summary>
        private VisualElement Buttons(RoomState room)
        {
            int free = room.Seats.Count(s => s.IsFree);
            bool ready = room.Seats.All(s => s.IsFree || s.IsHost || s.IsReady), iAmReady = room.Seats[room.MySeat].IsReady;
            Button main;
            string hint;
            if (room.IsQuick) (main, hint) = (Ui.Button(T("cancel"), "btn-secondary btn-big", Leave), string.Empty);
            else if (room.IAmHost)
            {
                bool full = free == 0 || room.AllowsBots;
                string text = !full ? T("waitFull") : !ready ? T("waitReady") : free == 0 ? T("start") : free == 1 ? T("startBot") : T("startBots", free);
                main = Ui.Button(text, "btn-primary btn-big", () => Do(done => Online.StartGame(true, done)));
                main.name = "start";
                main.SetEnabled(full && ready && IsConnected);
                hint = free == 0 ? string.Empty : T(room.AllowsBots ? "orWait" : "noBotsHere");
            }
            else if (room.Entry == 0)
            {
                main = Ui.Button(T("hostStarts"), "btn-secondary btn-big", () => { });
                main.SetEnabled(false);
                hint = string.Empty;
            }
            else
            {
                main = Ui.Button(T(iAmReady ? "notReadyButton" : "readyButton"), iAmReady ? "btn-secondary btn-big" : "btn-primary btn-big", () => Online.SetReady(!iAmReady));
                main.name = "ready";
                hint = T("guestHint");
            }
            Label line = Ui.Text(IsConnected ? hint : T("connectingAgain"), "caption center room-hint");
            line.EnableInClassList("room-lost", !IsConnected);
            return Ui.Box("room-buttons", main, line);
        }

        private VisualElement Seat(RoomState room, int index)
        {
            RoomSeat seat = room.Seats[index];
            int place = (index - room.MySeat + room.Seats.Count) % room.Seats.Count;
            bool own = place % 2 == 0 && room.Seats.Count == 4 || place == 0;
            VisualElement view = Ui.Box("room-seat room-seat-" + (room.Seats.Count == 2 ? place * 2 : place));
            VisualElement Words(string name, string state) => Ui.Box("room-seat-text", Ui.Text(name, "room-seat-name"), Ui.Text(state, "room-seat-state"));
            if (seat.IsFree)
            {
                // Beside the partner or an opponent: only a seat in the other team makes a difference.
                bool canSit = !room.IsQuick && !own && room.Seats.Count == 4;
                VisualElement chair = Ui.Box("room-free " + (own ? "room-free-own" : "room-free-theirs"), room.IsQuick ? new Spinner(!Settings.ReduceMotion) : (VisualElement)new Icon(Glyph.Plus));
                chair.pickingMode = PickingMode.Ignore;
                view.Add(chair);
                view.Add(Words(T("freeSeat"), T(room.IsQuick ? "searchingSeat" : canSit ? "sitHere" : room.AllowsBots ? "botJoins" : "waitFull")));
                if (canSit) view.RegisterCallback<ClickEvent>(e => { if (!(e.target is Button)) Online.TakeSeat(index); });
                if (!room.IsQuick && room.IAmHost && room.AllowsBots)
                {
                    Button bot = Ui.IconButton(Glyph.Robot, string.Empty, string.Empty, () => Online.SetBot(index, true));
                    bot.name = "bot-" + index;
                    view.Add(bot);
                }
                return view;
            }
            string state = seat.IsBot ? T("bot") : seat.IsAway ? T("away") : room.IsQuick ? string.Empty : seat.IsHost ? T("host") : T(seat.IsReady ? "isReady" : "notReadyYet");
            if (own && place != 0) state = state.Length > 0 ? T("partner") + " · " + state : T("partner");
            view.Add(new Portrait(seat.Name, seat.Avatar, own));
            view.Add(Words(place == 0 ? T("you") : seat.Name, state));
            if (seat.IsBot && room.IAmHost && !room.IsQuick) view.Add(Ui.IconButton(Glyph.Close, string.Empty, string.Empty, () => Online.SetBot(index, false)));
            else if (!seat.IsBot) view.RegisterCallback<ClickEvent>(_ => PlayerSheet.Show(App, seat.Name, seat, state, index, place == 0, null));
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
            Notice(T("room"), T("copied"));
#endif
        }
    }

    /// <summary>A player: their record, and mute, block and report for other people.</summary>
    internal static class PlayerSheet
    {
        public static VisualElement Stats(OnlineStats s)
        {
            VisualElement Stat(string value, string key) => Ui.Box("stat", Ui.Text(value, "stat-value"), Ui.Text(Strings.Get(key), "caption center"));
            return Ui.Box("stats", Stat(s.WinPercent + "%", "statWon"), Stat(s.LeavePercent + "%", "statLeft"), Stat(s.Games.ToString(), "statPlayed"),
                Stat(s.Leaves.ToString(), "statLeaves"), Stat(s.BestStreak.ToString(), "statBestStreak"), Stat(s.Seeps.ToString(), "statSeeps"));
        }

        /// <param name="player">Null for a bot and for a game on this phone.</param>
        /// <param name="muted">Seats whose messages are hidden in this match, or null outside a match.</param>
        /// <param name="changed">Called after muting.</param>
        public static void Show(App app, string name, RoomSeat player, string info, int seat, bool own, HashSet<int> muted, Action changed = null)
        {
            var parts = new List<VisualElement> { Ui.Text(info, "body player-info") };
            if (player?.Stats != null) parts.Add(Stats(player.Stats));
            VisualElement sheet = null;
            void Done(JsonObject answer, string key) =>
                Ui.Dialog(app.Root, name, answer.Flag("ok") ? Strings.Get(key) : Strings.OnlineError(answer.Text("error")), Strings.Get("ok"), "btn-primary", () => { });
            if (!own && muted != null)
            {
                List<string> always = app.Data.Settings.Muted;
                VisualElement later = null;
                void Always(bool on)
                {
                    always.Remove(name);
                    if (on) always.Add(name);
                    app.Save();
                }
                VisualElement mute = Ui.Box("player-row", new Icon(Glyph.Mute), Ui.Switch(Strings.Get("mute"), muted.Contains(seat), on =>
                {
                    if (on) muted.Add(seat);
                    else
                    {
                        muted.Remove(seat);
                        Always(false);
                    }
                    later.EnableInClassList("hidden", !on);
                    changed?.Invoke();
                }));
                mute.name = "mute";
                later = Ui.Box("player-row", Ui.Switch(Strings.Get("muteAlways"), always.Contains(name), Always));
                later.name = "mute-always";
                later.EnableInClassList("hidden", !muted.Contains(seat));
                parts.Add(mute);
                parts.Add(later);
            }
            if (!own && player != null)
                parts.Add(Ui.Box("pair",
                    Ui.IconButton(Glyph.Block, Strings.Get("block"), "btn-secondary btn-small", () =>
                    {
                        sheet.RemoveFromHierarchy();
                        Ui.Dialog(app.Root, Strings.Get("blockTitle", name), Strings.Get("blockBody"), Strings.Get("block"), "btn-danger", () => app.Online.Block(seat, a =>
                        {
                            if (a.Flag("ok")) muted?.Add(seat);
                            changed?.Invoke();
                            Done(a, "blocked");
                        }), Strings.Get("cancel"));
                    }),
                    Ui.IconButton(Glyph.Flag, Strings.Get("report"), "btn-secondary btn-small", () =>
                    {
                        sheet.RemoveFromHierarchy();
                        VisualElement reasons = Ui.Box("stack");
                        VisualElement question = Ui.Sheet(app.Root, Strings.Get("reportTitle", name), reasons);
                        foreach (ReportReason reason in TalkMenu.Reasons)
                            reasons.Add(Ui.Button(Strings.Get("report" + reason), "btn-secondary", () =>
                            {
                                question.RemoveFromHierarchy();
                                app.Online.Report(seat, reason, a => Done(a, "reported"));
                            }));
                    })));
            sheet = Ui.Sheet(app.Root, name, parts.ToArray());
        }

        /// <summary>Everybody who is blocked or always muted, each with a button to undo it.</summary>
        public static void ShowHidden(App app)
        {
            VisualElement list = Ui.Box("stack");
            VisualElement sheet = Ui.Sheet(app.Root, Strings.Get("hiddenPlayers"), list);
            void Again()
            {
                sheet.RemoveFromHierarchy();
                ShowHidden(app);
            }
            void Row(string text, string undo, Action onUndo) => list.Add(Ui.Box("player-row", Ui.Text(text, "body grow"), Ui.Button(Strings.Get(undo), "btn-secondary btn-small", onUndo)));
            foreach (string name in app.Data.Settings.Muted.ToArray())
                Row(Strings.Get("mutedPlayer", name), "unmute", () =>
                {
                    app.Data.Settings.Muted.Remove(name);
                    app.Save();
                    Again();
                });
            bool online = app.Online?.Account != null;
            IReadOnlyList<string> blocked = online ? app.Online.Account.Blocked : Array.Empty<string>();
            for (int i = 0; i < blocked.Count; i++)
            {
                int index = i;
                Row(Strings.Get("blockedPlayer", blocked[i]), "unblock", () => app.Online.Unblock(index, _ => Again()));
            }
            if (list.childCount == 0 && online) list.Add(Ui.Text(Strings.Get("nobodyHidden"), "body"));
            if (!online) list.Add(Ui.Text(Strings.Get("blockedOnline"), "caption"));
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
