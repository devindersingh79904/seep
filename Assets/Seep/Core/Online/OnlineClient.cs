using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Seep.Core.Engine;
using Seep.Core.Logging;

namespace Seep.Core.Online
{
    public enum ConnectionState { Off, Connecting, Online, Lost }

    /// <summary>
    /// The connection to the game server. Network work happens in the background; everything is reported from
    /// <see cref="Update"/>, which the app calls once per frame, so screens never see another thread.
    /// </summary>
    public sealed class OnlineClient : IDisposable
    {
        private const int BufferSize = 16 * 1024;
        private const int MaxMessage = 512 * 1024;
        private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(12);
        private static readonly double[] RetrySeconds = { 0.5, 1, 2, 4, 8 };

        private readonly Uri _server;
        private readonly Log _log;
        private readonly ConcurrentQueue<(int connection, JsonObject message)> _received = new ConcurrentQueue<(int, JsonObject)>();
        private readonly Dictionary<long, Waiting> _waiting = new Dictionary<long, Waiting>();
        private Link _link;
        private int _connection;
        private long _nextId = 1;
        private int _attempt;
        private double _retryAt;
        private string _name;

        /// <summary>Writes one line to the app's logger: level, message, correlation ID and user ID.</summary>
        public delegate void Log(LogLevel level, string message, string correlationId, string userId, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0);

        /// <param name="token">The stored sign-in from last time, or null for a new guest.</param>
        public OnlineClient(Uri server, string token, Log log = null)
        {
            _log = log;
            _server = server;
            Token = token;
        }

        /// <summary>The account, room, game or connection changed.</summary>
        public event Action Changed;

        /// <summary>The token changed and must be stored on the device.</summary>
        public event Action<string> TokenChanged;

        /// <summary>The same account was opened on another phone, or the sign-in is no longer valid.</summary>
        public event Action SignedOut;

        public event Action<RemoteGame> GameStarted;

        /// <summary>A player at this table sent a ready-made message.</summary>
        public event Action<int, TableTalk> Said;

        /// <summary>The public Firebase settings of this server, or null when it sends no notifications.</summary>
        public JsonObject PushSetup { get; private set; }

        /// <summary>The logins this server offers, such as "facebook" and "google".</summary>
        public IReadOnlyList<string> Logins { get; private set; } = Array.Empty<string>();

        public ConnectionState Connection { get; private set; }
        public string Token { get; private set; }
        public OnlineAccount Account { get; private set; }
        public RoomState Room { get; private set; }
        public RemoteGame Game { get; private set; }

        /// <summary>Connects and signs in, as a new guest when there is no token yet.</summary>
        public void Connect(string guestName)
        {
            _name = guestName;
            if (Connection == ConnectionState.Connecting || Connection == ConnectionState.Online) return;
            _attempt = 0;
            Open();
        }

        public void Disconnect()
        {
            CloseLink();
            FailWaiting("offline");
            Connection = ConnectionState.Off;
        }

        public void Dispose() => Disconnect();

        /// <summary>Sends a request. The answer always arrives, as {"ok":false,"error":"offline"} when the server cannot be reached.</summary>
        public void Ask(JsonObject request, Action<JsonObject> done = null)
        {
            if (Connection != ConnectionState.Online)
            {
                done?.Invoke(Failure("offline"));
                return;
            }
            Send(request, done);
        }

        public void ClaimDaily(Action<JsonObject> done) => Ask(new JsonObject { ["do"] = "daily" }, done);

        /// <summary>One page of the player's coin movements, newest first.</summary>
        /// <param name="cursor">Null for the first page, otherwise <see cref="CoinHistory.Next"/> or <see cref="CoinHistory.Previous"/>.</param>
        public void ShowHistory(string cursor, Action<CoinHistory> done) =>
            Ask(new JsonObject { ["do"] = "history", ["cursor"] = cursor }, answer => done(answer.Flag("ok") ? new CoinHistory(answer) : null));

        public void ClaimRefill(Action<JsonObject> done) => Ask(new JsonObject { ["do"] = "refill" }, done);

        public void Rename(string name, int avatar, Action<JsonObject> done = null) => Ask(new JsonObject { ["do"] = "profile", ["name"] = name, ["avatar"] = avatar }, done);

        public void CreateRoom(MatchSettings settings, int entry, bool fillWithBots, Action<JsonObject> done) =>
            Ask(new JsonObject { ["do"] = "create", ["settings"] = GameCodec.Encode(settings), ["entry"] = entry, ["bots"] = fillWithBots }, done);

        /// <summary>Plays with whoever is looking for the same game; bots join when nobody comes.</summary>
        public void QuickPlay(MatchSettings settings, int entry, Action<JsonObject> done) =>
            Ask(new JsonObject { ["do"] = "quick", ["settings"] = GameCodec.Encode(settings), ["entry"] = entry }, done);

        public void JoinRoom(string code, Action<JsonObject> done) => Ask(new JsonObject { ["do"] = "join", ["code"] = code }, done);

        public void SetReady(bool ready) => Ask(new JsonObject { ["do"] = "ready", ["ready"] = ready });

        public void TakeSeat(int seat) => Ask(new JsonObject { ["do"] = "seat", ["seat"] = seat });

        public void SetBot(int seat, bool bot) => Ask(new JsonObject { ["do"] = "bot", ["seat"] = seat, ["bot"] = bot });

        public void StartGame(Action<JsonObject> done) => StartGame(false, done);

        /// <param name="fill">Bots take the seats that are still free.</param>
        public void StartGame(bool fill, Action<JsonObject> done) => Ask(new JsonObject { ["do"] = "start", ["fill"] = fill }, done);

        public void Say(TableTalk message, Action<JsonObject> done = null) => Ask(new JsonObject { ["do"] = "say", ["message"] = message }, done);

        /// <summary>No more messages from this player, and quick play never seats them together again.</summary>
        public void Block(int seat, Action<JsonObject> done) => Ask(new JsonObject { ["do"] = "block", ["seat"] = seat }, done);

        /// <param name="index">The position in <see cref="OnlineAccount.Blocked"/>.</param>
        public void Unblock(int index, Action<JsonObject> done) => Ask(new JsonObject { ["do"] = "unblock", ["index"] = index }, done);

        public void Report(int seat, ReportReason reason, Action<JsonObject> done) => Ask(new JsonObject { ["do"] = "report", ["seat"] = seat, ["reason"] = reason }, done);

        /// <summary>Where to send "your turn" while the app is closed. Null switches it off.</summary>
        public void SetPushToken(string token, Action<JsonObject> done = null) => Ask(new JsonObject { ["do"] = "pushToken", ["token"] = token }, done);

        public void LeaveRoom() => Ask(new JsonObject { ["do"] = "leave" }, _ => ClearRoom());

        public void BeginLogin(string provider, Action<JsonObject> done) => Ask(new JsonObject { ["do"] = "login", ["provider"] = provider }, done);

        /// <param name="switchAccount">Open the account that this login already has, instead of keeping the current one.</param>
        public void FinishLogin(string code, bool switchAccount, Action<JsonObject> done) =>
            Ask(new JsonObject { ["do"] = "loginCode", ["code"] = code, ["switch"] = switchAccount }, done);

        public void DeleteAccount(Action<JsonObject> done) => Ask(new JsonObject { ["do"] = "delete" }, answer =>
        {
            if (answer.Flag("ok")) Forget();
            done(answer);
        });

        /// <summary>Forgets the finished match so the room is shown again.</summary>
        public void CloseGame()
        {
            Game?.Dispose();
            Game = null;
        }

        /// <summary>Handles everything that arrived. Call once per frame.</summary>
        public void Update()
        {
            while (_received.TryDequeue(out (int connection, JsonObject message) item))
            {
                if (item.connection != _connection) continue;
                if (item.message == null) Lost();
                else Handle(Envelope.Open(item.message), item.message.Text("correlationId"));
            }
            double now = RemoteGame.Clock();
            if (Connection == ConnectionState.Lost && now >= _retryAt) Open();
            foreach (Waiting waiting in _waiting.Values)
            {
                if (now - waiting.Since < AnswerTimeout.TotalSeconds) continue;
                Lost();
                break;
            }
        }

        private void Open()
        {
            CloseLink();
            Connection = ConnectionState.Connecting;
            int connection = ++_connection;
            _link = new Link(_server, message => _received.Enqueue((connection, message)));
            var hello = new JsonObject { ["do"] = "hello", ["token"] = Token, ["name"] = _name, ["version"] = Protocol.Version };
            Send(hello, Welcome);
            Changed?.Invoke();
        }

        private void Welcome(JsonObject answer)
        {
            if (!answer.Flag("ok"))
            {
                string error = answer.Text("error");
                if (error == "signedOut") Forget();
                if (error == "offline") return;
                Disconnect();
                Changed?.Invoke();
                return;
            }
            _attempt = 0;
            Connection = ConnectionState.Online;
            KeepToken(answer);
            PushSetup = answer.Object("notifications");
            Logins = answer.Texts("logins");
            if (!answer.Has("room")) ClearRoom();
            if (!answer.Has("game")) CloseGame();
            Changed?.Invoke();
        }

        private void Handle(JsonObject message, string correlationId)
        {
            if (message.Has("push")) _log?.Invoke(LogLevel.DEBUG, "event " + message.Text("push"), correlationId, Account?.Id);
            if (message.Has("account")) Account = new OnlineAccount(message.Object("account"));
            if (message.Has("room")) Room = new RoomState(message.Object("room"));
            if (message.Has("game")) TakeGame(message.Object("game"));
            switch (message.Text("push"))
            {
                case "signedOut":
                    Forget();
                    return;
                case "closed":
                    ClearRoom();
                    break;
                case "said":
                    Said?.Invoke(message.Int("seat"), message.Choice("message", TableTalk.Hello));
                    break;
            }
            if (_waiting.Remove(message.Number("re"), out Waiting waiting))
            {
                Report(waiting, message);
                KeepToken(message);
                if (!message.Flag("ok")) Game?.Unlock();
                waiting.Done?.Invoke(message);
            }
            Changed?.Invoke();
        }

        private void TakeGame(JsonObject push)
        {
            if (Game != null && Game.Id == push.Text("match"))
            {
                Game.Take(push);
                return;
            }
            Game?.Dispose();
            Game = new RemoteGame(push, request => Ask(request));
            GameStarted?.Invoke(Game);
        }

        private void KeepToken(JsonObject answer)
        {
            string token = answer.Text("token");
            if (token == null || token == Token) return;
            Token = token;
            TokenChanged?.Invoke(token);
        }

        private void Forget()
        {
            Token = null;
            Account = null;
            TokenChanged?.Invoke(null);
            ClearRoom();
            Disconnect();
            SignedOut?.Invoke();
            Changed?.Invoke();
        }

        private void ClearRoom() => Room = null;

        private void Send(JsonObject request, Action<JsonObject> done)
        {
            long id = _nextId++;
            var waiting = new Waiting(request.Text("do"), Envelope.NewCorrelationId(), done);
            _waiting[id] = waiting;
            _link.Send(Envelope.Request(id, waiting.CorrelationId, request).ToString());
        }

        private void Lost()
        {
            CloseLink();
            _connection++;
            Connection = ConnectionState.Lost;
            _retryAt = RemoteGame.Clock() + RetrySeconds[Math.Min(_attempt++, RetrySeconds.Length - 1)];
            Game?.Unlock();
            FailWaiting("offline");
            Changed?.Invoke();
        }

        private void FailWaiting(string error)
        {
            var all = new List<Waiting>(_waiting.Values);
            _waiting.Clear();
            foreach (Waiting waiting in all)
            {
                Report(waiting, Failure(error));
                waiting.Done?.Invoke(Failure(error));
            }
        }

        /// <summary>One line per request. The server writes one with the same correlation ID.</summary>
        private void Report(Waiting waiting, JsonObject answer)
        {
            bool ok = answer.Flag("ok");
            string error = answer.Text("error");
            _log?.Invoke(ok ? LogLevel.INFO : LogLevel.WARN, $"{waiting.Action} {(ok ? Envelope.Ok : Envelope.StatusOf(error))}{(ok ? string.Empty : " " + error)} {(RemoteGame.Clock() - waiting.Since) * 1000:0}ms", waiting.CorrelationId, Account?.Id);
        }

        private static JsonObject Failure(string error) => new JsonObject { ["ok"] = false, ["error"] = error };

        private void CloseLink()
        {
            _link?.Dispose();
            _link = null;
        }

        private sealed class Waiting
        {
            public Waiting(string action, string correlationId, Action<JsonObject> done) => (Action, CorrelationId, Done, Since) = (action, correlationId, done, RemoteGame.Clock());

            public string Action { get; }
            public string CorrelationId { get; }
            public Action<JsonObject> Done { get; }
            public double Since { get; }
        }

        /// <summary>One WebSocket. Reports each message, and null once when it ends for any reason.</summary>
        private sealed class Link : IDisposable
        {
            private readonly CancellationTokenSource _stop = new CancellationTokenSource();
            private readonly ConcurrentQueue<string> _outgoing = new ConcurrentQueue<string>();
            private readonly SemaphoreSlim _pending = new SemaphoreSlim(0);
            private readonly Action<JsonObject> _report;

            public Link(Uri server, Action<JsonObject> report)
            {
                _report = report;
                Task.Run(() => Run(server));
            }

            public void Send(string text)
            {
                _outgoing.Enqueue(text);
                _pending.Release();
            }

            public void Dispose() => _stop.Cancel();

            private async Task Run(Uri server)
            {
                using var socket = new ClientWebSocket();
                socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                try
                {
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token))
                    {
                        timeout.CancelAfter(ConnectTimeout);
                        await socket.ConnectAsync(server, timeout.Token).ConfigureAwait(false);
                    }
                    Task receive = Receive(socket), send = SendAll(socket);
                    await Task.WhenAny(receive, send).ConfigureAwait(false);
                    _stop.Cancel();
                    await Task.WhenAll(receive, send).ConfigureAwait(false);
                }
                catch (Exception e) when (e is WebSocketException || e is OperationCanceledException || e is IOException || e is InvalidOperationException || e is System.Net.Sockets.SocketException || e is System.Net.Http.HttpRequestException)
                {
                    // Every kind of failure is treated the same: report the end and let the client retry.
                }
                finally
                {
                    _report(null);
                }
            }

            private async Task SendAll(ClientWebSocket socket)
            {
                while (true)
                {
                    await _pending.WaitAsync(_stop.Token).ConfigureAwait(false);
                    if (_outgoing.TryDequeue(out string text))
                        await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(text)), WebSocketMessageType.Text, true, _stop.Token).ConfigureAwait(false);
                }
            }

            private async Task Receive(ClientWebSocket socket)
            {
                var buffer = new byte[BufferSize];
                using var message = new MemoryStream();
                while (true)
                {
                    WebSocketReceiveResult part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), _stop.Token).ConfigureAwait(false);
                    if (part.MessageType == WebSocketMessageType.Close) return;
                    message.Write(buffer, 0, part.Count);
                    if (message.Length > MaxMessage) return;
                    if (!part.EndOfMessage) continue;
                    JsonObject parsed = Json.Parse(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length));
                    message.SetLength(0);
                    if (parsed != null) _report(parsed);
                }
            }
        }
    }

    public static class Protocol
    {
        /// <summary>Raised when old apps can no longer talk to the server; they are then asked to update.</summary>
        public const int Version = 1;
    }
}
