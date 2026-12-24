using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Seep.Server;

/// <summary>
/// Login with Facebook or Google in the phone's browser. The browser gets a one-time code that only the app and account that
/// started the login can use, so a login link sent to somebody else is worthless.
/// </summary>
public sealed class Logins(IReadOnlyDictionary<string, LoginProvider> providers, ServerOptions options, IHttpClientFactory http, TimeProvider time, ServerLog log)
{
    public const string DeletePurpose = "delete";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly Lock _gate = new();
    private readonly Dictionary<string, (string Provider, string Purpose, DateTimeOffset Until)> _started = [];
    private readonly Dictionary<string, (Person Person, string Purpose, DateTimeOffset Until)> _finished = [];

    public sealed record Person(string Provider, string Subject, string Name);

    public string[] Available => providers.Where(p => p.Value.IsConfigured).Select(p => p.Key).Order().ToArray();

    /// <param name="purpose">The account that logs in, or <see cref="DeletePurpose"/> for the web page.</param>
    /// <returns>The address to open, or null when this login is not set up.</returns>
    public string? Begin(string provider, string purpose)
    {
        if (!providers.TryGetValue(provider, out LoginProvider? p) || !p.IsConfigured) return null;
        string state = NewCode();
        lock (_gate)
        {
            DateTimeOffset now = time.GetUtcNow();
            foreach (string old in _started.Where(s => s.Value.Until < now).Select(s => s.Key).ToArray()) _started.Remove(old);
            foreach (string old in _finished.Where(s => s.Value.Until < now).Select(s => s.Key).ToArray()) _finished.Remove(old);
            _started[state] = (provider, purpose, now + Lifetime);
        }
        return $"{p.AuthorizeUrl}?response_type=code&client_id={Uri.EscapeDataString(p.ClientId)}&redirect_uri={Uri.EscapeDataString(Callback(provider))}&scope={Uri.EscapeDataString(p.Scope)}&state={state}";
    }

    /// <summary>Handles the browser coming back. Returns a one-time code, or null when anything does not fit.</summary>
    public async Task<(string Code, string Purpose)?> Complete(string provider, string? state, string? code, CancellationToken stop)
    {
        if (state == null || string.IsNullOrEmpty(code)) return null;
        (string Provider, string Purpose, DateTimeOffset Until) started;
        lock (_gate)
            if (!_started.Remove(state, out started) || started.Provider != provider || started.Until < time.GetUtcNow()) return null;
        try
        {
            Person person = await Ask(provider, providers[provider], code, stop);
            string oneTime = NewCode();
            lock (_gate) _finished[oneTime] = (person, started.Purpose, time.GetUtcNow() + Lifetime);
            return (oneTime, started.Purpose);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // Never log the answer: it can contain a token.
            log.Write(Seep.Core.Logging.LogLevel.WARN, $"login with {provider} failed: {e.GetType().Name}");
            return null;
        }
    }

    public Person? Find(string code, string purpose)
    {
        lock (_gate) return _finished.TryGetValue(code, out var f) && f.Purpose == purpose && f.Until >= time.GetUtcNow() ? f.Person : null;
    }

    public void Used(string code)
    {
        lock (_gate) _finished.Remove(code);
    }

    /// <summary>The person in Facebook's signed deletion request, or null when the signature is wrong.</summary>
    public string? ReadSignedRequest(string? signed)
    {
        string[] parts = signed?.Split('.') ?? [];
        if (parts.Length != 2 || !providers.TryGetValue("facebook", out LoginProvider? facebook) || !facebook.IsConfigured) return null;
        try
        {
            byte[] expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(facebook.ClientSecret), Encoding.UTF8.GetBytes(parts[1]));
            if (!CryptographicOperations.FixedTimeEquals(expected, Base64(parts[0]))) return null;
            using JsonDocument body = JsonDocument.Parse(Base64(parts[1]));
            return body.RootElement.GetProperty("user_id").ToString();
        }
        catch (Exception e) when (e is FormatException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    private static byte[] Base64(string text)
    {
        text = text.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(text.PadRight((text.Length + 3) / 4 * 4, '='));
    }

    private async Task<Person> Ask(string name, LoginProvider p, string code, CancellationToken stop)
    {
        using HttpClient client = http.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(10);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code", ["code"] = code, ["client_id"] = p.ClientId, ["client_secret"] = p.ClientSecret, ["redirect_uri"] = Callback(name),
        });
        using HttpResponseMessage tokenAnswer = await client.PostAsync(p.TokenUrl, form, stop);
        tokenAnswer.EnsureSuccessStatusCode();
        using JsonDocument token = JsonDocument.Parse(await tokenAnswer.Content.ReadAsStringAsync(stop));

        using var request = new HttpRequestMessage(HttpMethod.Get, p.UserUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.RootElement.GetProperty("access_token").GetString());
        using HttpResponseMessage userAnswer = await client.SendAsync(request, stop);
        userAnswer.EnsureSuccessStatusCode();
        using JsonDocument user = JsonDocument.Parse(await userAnswer.Content.ReadAsStringAsync(stop));
        string subject = user.RootElement.GetProperty(p.IdField).ToString();
        if (subject.Length == 0) throw new KeyNotFoundException();
        return new Person(name, subject, user.RootElement.TryGetProperty("name", out JsonElement n) ? n.ToString() : "");
    }

    private string Callback(string provider) => $"{options.PublicUrl.TrimEnd('/')}/auth/{provider}/callback";

    private static string NewCode() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
}
