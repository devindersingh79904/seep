using System.Net.WebSockets;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Randomness;
using Seep.Core.Session;
using Seep.Server;

[assembly: Parallelizable(ParallelScope.All)]
[assembly: LevelOfParallelism(6)]
[assembly: FixtureLifeCycle(LifeCycle.InstancePerTestCase)]

namespace Seep.Server.Tests
{
    /// <summary>A clock that tests can move. It otherwise runs normally.</summary>
    public sealed class TestTime : TimeProvider
    {
        public TimeSpan Offset { get; set; }

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
    }

    /// <summary>The real server on a real port with a real database file, and a stand-in for Facebook that speaks the same protocol.</summary>
    public sealed class Rig : IAsyncDisposable
    {
        private readonly string _folder = Directory.CreateTempSubdirectory("seep-server-").FullName;
        private readonly Dictionary<string, string> _settings;
        private readonly List<Phone> _phones = new();
        private WebApplication _app;
        private WebApplication _facebook;

        private Rig(Dictionary<string, string> settings) => _settings = settings;

        public TestTime Time { get; } = new();

        /// <summary>Everything the server logged.</summary>
        public StringWriter Log { get; } = new();

        public string Url { get; private set; }
        public Store Store => _app.Services.GetRequiredService<Store>();
        public Hub Hub => _app.Services.GetRequiredService<Hub>();
        public Economy Economy => _app.Services.GetRequiredService<Economy>();
        /// <summary>Notifications that the stand-in for Firebase received, as the phone they were for.</summary>
        public System.Collections.Concurrent.ConcurrentQueue<string> Notified { get; } = new();

        /// <summary>The secret of the service account.</summary>
        public System.Security.Cryptography.RSA PushKey { get; } = System.Security.Cryptography.RSA.Create(2048);

        public HttpClient Browser { get; } = new(new HttpClientHandler { AllowAutoRedirect = false });

        /// <summary>Who logs in at the stand-in for Facebook next.</summary>
        public (string Id, string Name) FacebookUser { get; set; } = ("fb-1", "Asha");

        public static async Task<Rig> Start(params (string Key, string Value)[] settings)
        {
            var values = new Dictionary<string, string>
            {
                ["Server:BotDelayMs"] = "0", ["Server:AnimationScale"] = "0", ["Server:TurnSeconds"] = "60", ["Server:ScoreSeconds"] = "60", ["Server:MessagesPerSecond"] = "5000",
            };
            foreach ((string key, string value) in settings) values[key] = value;
            var rig = new Rig(values);
            await rig.StartFacebook();
            await rig.StartServer();
            return rig;
        }

        public async Task Restart()
        {
            await StopServer();
            await StartServer();
        }

        public async Task StopServer()
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }

        public async Task StartServer()
        {
            int port = Url == null ? 0 : new Uri(Url).Port;
            _app = ServerApp.Build([], builder =>
            {
                builder.WebHost.UseUrls("http://127.0.0.1:" + port);
                _settings["Server:DatabasePath"] = Path.Combine(_folder, "test.db");
                _settings["Server:PublicUrl"] = "http://seep.test";
                builder.Configuration.AddInMemoryCollection(_settings);
            }, Time, TextWriter.Synchronized(Log));
            await _app.StartAsync();
            Url = Address(_app);
        }

        public Phone NewPhone(string name = "Guest", string token = null)
        {
            var phone = new Phone(this, name, token);
            _phones.Add(phone);
            return phone;
        }

        /// <summary>What the browser does: log in at Facebook and come back. Returns the one-time code for the app.</summary>
        public async Task<string> LogInWithBrowser(string url)
        {
            HttpResponseMessage back = await Browser.GetAsync(url);
            string callback = back.Headers.Location!.ToString().Replace("http://seep.test", Url);
            string page = await Browser.GetStringAsync(callback);
            int at = page.IndexOf("login?code=", StringComparison.Ordinal);
            return at < 0 ? null : page.Substring(at + 11, 48);
        }

        public async ValueTask DisposeAsync()
        {
            foreach (Phone phone in _phones) phone.Client.Dispose();
            await StopServer();
            await _facebook.DisposeAsync();
            Browser.Dispose();
            Directory.Delete(_folder, true);
        }

        private async Task StartFacebook()
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            _facebook = builder.Build();
            _facebook.MapGet("/dialog", (string redirect_uri, string state, string client_id, string scope) =>
                client_id == "app-id" && scope is "public_profile" or "openid profile" ? Results.Redirect($"{redirect_uri}?code=fb-code&state={state}") : Results.BadRequest());
            _facebook.MapPost("/token", async (HttpRequest r) =>
            {
                IFormCollection form = await r.ReadFormAsync();
                bool good = form["code"] == "fb-code" && form["client_secret"] == "app-secret" && form["redirect_uri"].ToString() is "http://seep.test/auth/facebook/callback" or "http://seep.test/auth/google/callback";
                return good ? Results.Json(new { access_token = "fb-token", token_type = "bearer" }) : Results.BadRequest();
            });
            _facebook.MapGet("/me", (HttpRequest r) => r.Headers.Authorization == "Bearer fb-token" ? Results.Json(new { id = FacebookUser.Id, name = FacebookUser.Name }) : Results.Unauthorized());
            _facebook.MapGet("/userinfo", (HttpRequest r) => r.Headers.Authorization == "Bearer fb-token" ? Results.Json(new { sub = "google-7", name = "Asha" }) : Results.Unauthorized());
            _facebook.MapPost("/push-token", async (HttpRequest r) =>
            {
                string[] parts = (await r.ReadFormAsync())["assertion"].ToString().Split('.');
                bool good = PushKey.VerifyData(Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]), System.Buffers.Text.Base64Url.DecodeFromChars(parts[2]),
                    System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
                return good ? Results.Json(new { access_token = "push-key" }) : Results.Unauthorized();
            });
            _facebook.MapPost("/v1/projects/seep-test/messages:send", async (HttpRequest r) =>
            {
                if (r.Headers.Authorization != "Bearer push-key") return Results.Unauthorized();
                using var body = await System.Text.Json.JsonDocument.ParseAsync(r.Body);
                string phone = body.RootElement.GetProperty("message").GetProperty("token").GetString();
                Notified.Enqueue(phone + " " + body.RootElement.GetProperty("message").GetProperty("data").GetProperty("kind").GetString());
                return phone == "gone" ? Results.NotFound() : Results.Json(new { name = "1" });
            });
            await _facebook.StartAsync();
            string url = Address(_facebook);
            foreach ((string key, string value) in new[] { ("ProjectId", "seep-test"), ("ClientEmail", "push@seep.test"), ("PrivateKey", PushKey.ExportPkcs8PrivateKeyPem().Replace("\n", "\\n")),
                ("AppId", "1:2:android:3"), ("ApiKey", "public"), ("SenderId", "2"), ("TokenUrl", url + "/push-token"), ("SendUrl", url) })
                _settings.TryAdd("Push:" + key, value);
            foreach ((string key, string value) in new[] { ("ClientId", "app-id"), ("ClientSecret", "app-secret"), ("AuthorizeUrl", url + "/dialog"), ("TokenUrl", url + "/token"), ("UserUrl", url + "/me") })
                _settings.TryAdd("Logins:facebook:" + key, value);
            // The rest of the Google settings is the real appsettings.json.
            foreach ((string key, string value) in new[] { ("ClientId", "app-id"), ("ClientSecret", "app-secret"), ("AuthorizeUrl", url + "/dialog"), ("TokenUrl", url + "/token"), ("UserUrl", url + "/userinfo") })
                _settings.TryAdd("Logins:google:" + key, value);
        }

        private static string Address(WebApplication app) => app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
    }

    /// <summary>A player with the app's own online client.</summary>
    public sealed class Phone
    {
        private readonly SeededRandomSource _rng = new(7);

        public Phone(Rig rig, string name, string token)
        {
            Name = name;
            Client = new OnlineClient(new Uri(rig.Url.Replace("http", "ws") + "/play"), token);
            Client.SignedOut += () => WasSignedOut = true;
        }

        public string Name { get; }
        public OnlineClient Client { get; }
        public bool WasSignedOut { get; private set; }
        public long Coins => Client.Account.Coins;
        public RemoteGame Game => Client.Game;

        public async Task<Phone> Connect()
        {
            Client.Connect(Name);
            await Until(() => Client.Connection == ConnectionState.Online && Client.Account != null);
            return this;
        }

        public Task Until(Func<bool> done, int seconds = 20) => Until([this], done, seconds);

        public static async Task Until(Phone[] phones, Func<bool> done, int seconds = 20)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            while (true)
            {
                foreach (Phone phone in phones) phone.Client.Update();
                if (done()) return;
                if (DateTime.UtcNow > end) Assert.Fail("waited too long: " + string.Join("; ", phones.Select(p => p.Describe())));
                await Task.Delay(1);
            }
        }

        /// <summary>Sends and waits for the answer. Returns "ok" or the error code.</summary>
        public async Task<string> Ask(Action<Action<JsonObject>> request) => Error(await Answer(request));

        public async Task<JsonObject> Answer(Action<Action<JsonObject>> request)
        {
            JsonObject answer = null;
            request(a => answer = a);
            await Until(() => answer != null);
            return answer;
        }

        public Task<string> Send(JsonObject request) => Ask(done => Client.Ask(request, done));

        public static string Error(JsonObject answer) => answer.Flag("ok") ? "ok" : answer.Text("error");

        /// <summary>Plays one random legal command if it is this player's turn.</summary>
        public void PlayRandomly()
        {
            RemoteGame g = Game;
            if (g == null) return;
            while (g.TryNextEvent(out _)) { }
            if (g.Phase == SessionPhase.DealOver) g.NextDeal();
            if (g.Phase != SessionPhase.HumanTurn) return;
            if (g.State.Phase == MatchPhase.Bidding) g.MakeBid(g.State.LegalBids[_rng.NextNonNegativeBelow(g.State.LegalBids.Count)]);
            else
            {
                var moves = Seep.Core.Table.MoveRules.Legal(g.State.Turn);
                g.Play(moves[_rng.NextNonNegativeBelow(moves.Count)]);
            }
        }

        private string Describe() => $"{Name} {Client.Connection} game={(Game == null ? "none" : Game.Phase + " " + Game.State.Phase + " play " + Game.State.PlayCount)}";
    }

    /// <summary>A bare connection for messages the app would never send, and to look at everything the server says.</summary>
    public sealed class RawPhone : IDisposable
    {
        private readonly ClientWebSocket _socket = new();

        public List<string> Heard { get; } = new();

        public static async Task<RawPhone> Open(Rig rig)
        {
            var phone = new RawPhone();
            await phone._socket.ConnectAsync(new Uri(rig.Url.Replace("http", "ws") + "/play"), CancellationToken.None);
            return phone;
        }

        public Task Say(string text) => _socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);

        /// <summary>The next message, or null when the server closed the connection.</summary>
        public async Task<JsonObject> Hear()
        {
            var buffer = new byte[1 << 19];
            int length = 0;
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (true)
            {
                WebSocketReceiveResult part;
                try
                {
                    part = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer, length, buffer.Length - length), stop.Token);
                }
                catch (WebSocketException)
                {
                    return null;
                }
                if (part.MessageType == WebSocketMessageType.Close) return null;
                length += part.Count;
                if (!part.EndOfMessage) continue;
                Heard.Add(Encoding.UTF8.GetString(buffer, 0, length));
                return Envelope.Open(Json.Parse(Heard[^1]));
            }
        }

        public async Task<JsonObject> Ask(JsonObject request)
        {
            await Say(Envelope.Request(77, "0badcafe", request).ToString());
            JsonObject answer;
            do answer = await Hear();
            while (answer != null && answer.Number("re") != 77);
            return answer;
        }

        public void Dispose() => _socket.Dispose();
    }
}
