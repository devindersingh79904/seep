using System.Net;
using Seep.Core.Online;

namespace Seep.Server;

/// <summary>The few web pages: coming back from a login, a shared room link, the privacy policy and account deletion.</summary>
public static class Pages
{
    /// <summary>The app answers to this scheme; see AppManifest in the Unity project.</summary>
    private const string AppScheme = "seepgame";

    public static void Map(WebApplication app)
    {
        app.MapGet("/health", (Hub hub) => Results.Text(Envelope.Response(0, Envelope.NewCorrelationId(), new JsonObject { ["rooms"] = hub.RoomCount }).ToString(), "application/json"));
        app.MapGet("/", () => Page("Seep", "<p>Seep is a card game for 2 or 4 players. Bid. Build. Sweep.</p><p><a href='/privacy'>Privacy policy</a> · <a href='/terms'>Terms and conditions</a> · <a href='/delete'>Delete your account</a></p>"));
        app.MapGet("/privacy", () => Page("Privacy policy", DocumentHtml("privacy-policy.md")));
        app.MapGet("/terms", () => Page("Terms and conditions", DocumentHtml("terms.md")));

        app.MapGet("/whatsnew", (string? lang) => Results.Text(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "whatsnew", WhatsNewFile(lang)))));

        app.MapGet("/r/{code}", (string code) =>
        {
            string clean = new(code.Where(char.IsAsciiLetterOrDigit).Take(6).ToArray());
            return Page("Join my Seep table", $"<p>Your room code</p><p class='code'>{WebUtility.HtmlEncode(RoomState.Pretty(clean.ToUpperInvariant()))}</p><a class='button' href='{AppScheme}://room?code={clean}'>Open Seep</a><p>No app yet? Install Seep, choose Join room and type the code.</p>");
        });

        app.MapGet("/auth/{provider}/callback", async (string provider, string? state, string? code, Logins logins, CancellationToken stop) =>
        {
            if (await logins.Complete(provider, state, code, stop) is not var (oneTime, purpose))
                return Page("Login did not work", "<p>Nothing was changed. Go back to the app and try again.</p>");
            return purpose == Logins.DeletePurpose
                ? Page("Delete your account?", $"<p>Your name, login, coins and statistics are removed for good.</p><form method='post' action='/delete'><input type='hidden' name='code' value='{oneTime}'><button class='button danger'>Delete my account</button></form>")
                : Page("You are logged in", $"<p>Go back to the game to finish.</p><a class='button' id='go' href='{AppScheme}://login?code={oneTime}'>Back to Seep</a><script>location.href = document.getElementById('go').href;</script>");
        });

        app.MapGet("/delete", (Logins logins) => Page("Delete your account",
            "<p><b>In the app:</b> Play online, then your profile, then Delete account. This is the only way for guests, because a guest account exists only on that phone.</p>"
            + (logins.Available.Length == 0 ? "" : "<p><b>Here:</b> log in to show that the account is yours.</p>")
            + string.Concat(logins.Available.Select(p => $"<a class='button' href='/delete/{p}'>Continue with {char.ToUpperInvariant(p[0])}{p[1..]}</a>"))
            + "<p>Deleted at once: name, avatar, login, coins, statistics. Kept: coin movements without any name or login, so that the books still add up.</p>"));
        app.MapGet("/delete/{provider}", (string provider, Logins logins) =>
            logins.Begin(provider, Logins.DeletePurpose) is { } url ? Results.Redirect(url) : Results.NotFound());
        app.MapPost("/delete", async (HttpRequest request, Logins logins, Store store, Hub hub) =>
        {
            string code = (await request.ReadFormAsync())["code"].ToString();
            if (logins.Find(code, Logins.DeletePurpose) is not { } person) return Page("This link is too old", "<p><a href='/delete'>Start again</a></p>");
            string? id = store.FindByLogin(person.Provider, person.Subject);
            if (id == null) return Page("No account found", "<p>There is no Seep account with this login.</p>");
            if (!hub.Delete(id)) return Page("You are in a game", "<p>Leave the room in the app first, then try again.</p>");
            logins.Used(code);
            return Page("Account deleted", "<p>Everything was removed.</p>");
        });

        // Facebook calls this when somebody removes the app in their Facebook settings and asks for deletion.
        app.MapPost("/facebook/delete", async (HttpRequest request, Logins logins, Store store, Hub hub, ServerOptions options) =>
        {
            if (logins.ReadSignedRequest((await request.ReadFormAsync())["signed_request"]) is not { } subject) return Results.BadRequest();
            // A player in the middle of a match is deleted as well; the bot finishes as for anybody who leaves.
            if (store.FindByLogin("facebook", subject) is { } id) hub.LeaveAndDelete(id);
            string receipt = Store.NewId();
            return Results.Json(new { url = $"{options.PublicUrl.TrimEnd('/')}/deleted/{receipt}", confirmation_code = receipt });
        });
        app.MapGet("/deleted/{receipt}", () => Page("Deletion finished", "<p>The Seep account of this Facebook login was deleted when the request arrived.</p>"));
    }

    /// <summary>The same texts as on Google Play. The app sends the name of its language.</summary>
    private static string WhatsNewFile(string? language) => language switch
    {
        "Hindi" => "whatsnew-hi-IN",
        "Punjabi" => "whatsnew-pa",
        _ => "whatsnew-en-IN",
    };

    private static string DocumentHtml(string file)
    {
        string path = Path.Combine(AppContext.BaseDirectory, file);
        var html = new System.Text.StringBuilder();
        bool list = false;
        foreach (string line in File.ReadLines(path).Skip(1).Select(l => WebUtility.HtmlEncode(l.Trim())).Where(l => l.Length > 0))
        {
            bool item = line.StartsWith("- ", StringComparison.Ordinal);
            if (item != list) html.Append(item ? "<ul>" : "</ul>");
            list = item;
            html.Append(item ? $"<li>{line[2..]}</li>" : line.StartsWith("## ", StringComparison.Ordinal) ? $"<h2>{line[3..]}</h2>" : $"<p>{line}</p>");
        }
        return html.Append(list ? "</ul>" : "").ToString();
    }

    private static IResult Page(string title, string body) => Results.Content($$"""
        <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <meta name="referrer" content="no-referrer"><title>{{title}}</title><style>
        body{margin:0;background:#06262D;color:#FFFDF8;font:17px/1.5 system-ui,sans-serif}main{max-width:600px;margin:0 auto;padding:32px 20px}
        h1{font-size:28px}h2{font-size:20px;margin-top:28px}a{color:#F5C443}.code{font-size:40px;font-weight:700;letter-spacing:4px;color:#F5C443;margin:0}
        .button{display:block;box-sizing:border-box;width:100%;margin:12px 0;padding:14px;border:0;border-radius:26px;background:#F5C443;color:#06262D;font:600 17px system-ui;text-align:center;text-decoration:none}
        .danger{background:#F2A0A0}</style></head><body><main><h1>{{title}}</h1>{{body}}</main></body></html>
        """, "text/html; charset=utf-8");
}
