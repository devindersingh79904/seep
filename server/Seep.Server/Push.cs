using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Seep.Core.Online;
using LogLevel = Seep.Core.Logging.LogLevel;

namespace Seep.Server;

/// <summary>A Firebase project. The first three values are secret and stay here; the others are sent to the app.</summary>
public sealed class PushOptions
{
    public string ProjectId { get; set; } = "";
    public string ClientEmail { get; set; } = "";
    public string PrivateKey { get; set; } = "";
    public string AppId { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string SenderId { get; set; } = "";
    public string TokenUrl { get; set; } = "https://oauth2.googleapis.com/token";
    public string SendUrl { get; set; } = "https://fcm.googleapis.com";

    public bool IsConfigured => new[] { ProjectId, ClientEmail, PrivateKey, AppId, ApiKey, SenderId }.All(v => v.Length > 0);
}

/// <summary>Tells players who left the app that it is their turn. Sending never delays or fails a match.</summary>
public sealed class Push(PushOptions options, Store store, IHttpClientFactory http, TimeProvider time, ServerLog log)
{
    private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";
    private static readonly TimeSpan KeyLifetime = TimeSpan.FromHours(1);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private string _key = "";
    private DateTimeOffset _keyUntil;

    /// <summary>What the app needs to receive notifications, or null when they are not set up.</summary>
    public JsonObject? ForApp => !options.IsConfigured ? null
        : new JsonObject { ["projectId"] = options.ProjectId, ["appId"] = options.AppId, ["apiKey"] = options.ApiKey, ["senderId"] = options.SenderId };

    public void YourTurn(string accountId)
    {
        if (!options.IsConfigured || store.PushTokenOf(accountId) is not { } token) return;
        _ = Task.Run(() => Send(accountId, token));
    }

    private async Task Send(string accountId, string token)
    {
        try
        {
            using HttpClient client = http.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(10);
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{options.SendUrl}/v1/projects/{options.ProjectId}/messages:send");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await Key(client));
            // Only a signal: the phone shows its own text in the player's language. Late is useless, so it expires with the turn.
            request.Content = JsonContent.Create(new { message = new { token, data = new { kind = "turn" }, android = new { priority = "HIGH", ttl = "30s" } } });
            using HttpResponseMessage answer = await client.SendAsync(request);
            if (answer.StatusCode == HttpStatusCode.NotFound) store.SetPushToken(accountId, null);
            log.Write(answer.IsSuccessStatusCode ? LogLevel.INFO : LogLevel.WARN, $"notification {(int)answer.StatusCode}");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or CryptographicException or ArgumentException)
        {
            log.Write(LogLevel.WARN, $"notification failed: {e.GetType().Name}");
        }
    }

    /// <summary>An access key for one hour, bought with a request signed by the service account.</summary>
    private async Task<string> Key(HttpClient client)
    {
        await _gate.WaitAsync();
        try
        {
            DateTimeOffset now = time.GetUtcNow();
            if (now < _keyUntil) return _key;
            string body = Part(new { alg = "RS256", typ = "JWT" }) + "." + Part(new
            {
                iss = options.ClientEmail, scope = Scope, aud = options.TokenUrl, iat = now.ToUnixTimeSeconds(), exp = (now + KeyLifetime).ToUnixTimeSeconds(),
            });
            using var rsa = RSA.Create();
            rsa.ImportFromPem(options.PrivateKey.Replace("\\n", "\n"));
            string signed = body + "." + Base64(rsa.SignData(Encoding.ASCII.GetBytes(body), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
            using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer", ["assertion"] = signed });
            using HttpResponseMessage answer = await client.PostAsync(options.TokenUrl, form);
            answer.EnsureSuccessStatusCode();
            using JsonDocument json = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
            _key = json.RootElement.GetProperty("access_token").GetString()!;
            _keyUntil = now + KeyLifetime - TimeSpan.FromMinutes(5);
            return _key;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static string Part(object value) => Base64(JsonSerializer.SerializeToUtf8Bytes(value));

    private static string Base64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
