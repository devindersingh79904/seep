using Microsoft.AspNetCore.HttpOverrides;
using Seep.Server;

await ServerApp.Build(args).RunAsync();

namespace Seep.Server
{
    /// <summary>Builds the web application. Tests build it with their own settings.</summary>
    public static class ServerApp
    {
        public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null, TimeProvider? time = null, TextWriter? output = null)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
            builder.Configuration.AddJsonFile("economy.json", optional: false).AddEnvironmentVariables("SEEP_").AddCommandLine(args);
            var log = new ServerLog(output ?? Console.Out);
            builder.Logging.ClearProviders().AddProvider(log);
            builder.Services.AddSingleton(log);
            configure?.Invoke(builder);

            Economy economy = builder.Configuration.GetRequiredSection("Economy").Get<Economy>()!;
            economy.Check();
            ServerOptions options = builder.Configuration.GetSection("Server").Get<ServerOptions>() ?? new ServerOptions();
            var providers = builder.Configuration.GetSection("Logins").Get<Dictionary<string, LoginProvider>>() ?? [];

            builder.Services.AddSingleton(builder.Configuration.GetSection("Push").Get<PushOptions>() ?? new PushOptions()).AddSingleton<Push>();
            builder.Services.AddSingleton(economy).AddSingleton(options).AddSingleton<IReadOnlyDictionary<string, LoginProvider>>(providers);
            builder.Services.AddSingleton(time ?? TimeProvider.System).AddHttpClient();
            builder.Services.AddSingleton(s => new Store(options.DatabasePath, economy, s.GetRequiredService<TimeProvider>()));
            builder.Services.AddSingleton<Logins>().AddSingleton<Hub>().AddHostedService<Clock>();
            builder.WebHost.ConfigureKestrel(k =>
            {
                k.AddServerHeader = false;
                k.Limits.MaxRequestBodySize = 16 * 1024;
            });

            WebApplication app = builder.Build();
            if (options.BehindProxy)
            {
                var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
                forwarded.KnownIPNetworks.Clear();
                forwarded.KnownProxies.Clear();
                app.UseForwardedHeaders(forwarded);
            }
            app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15), KeepAliveTimeout = TimeSpan.FromSeconds(15) });
            app.Map("/play", Play);
            Pages.Map(app);
            app.Services.GetRequiredService<Hub>().RestoreMatches();
            return app;
        }

        private static async Task Play(HttpContext context, Hub hub, ServerOptions options, TimeProvider time, IHostApplicationLifetime life)
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            var connection = new Connection(socket, context.Connection.RemoteIpAddress?.ToString() ?? "", options.MessagesPerSecond, time);
            try
            {
                await connection.Run(request => hub.Handle(connection, request), life.ApplicationStopping);
            }
            finally
            {
                hub.Closed(connection);
            }
        }
    }

    /// <summary>Lets bots play and time run out, and makes the daily backup.</summary>
    public sealed class Clock(Hub hub, Store store, ServerOptions options, TimeProvider time, ServerLog log) : BackgroundService
    {
        private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(50);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            DateTimeOffset nextBackup = default;
            using var timer = new PeriodicTimer(Step);
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    hub.Tick();
                    if (options.BackupFolder.Length == 0 || time.GetUtcNow() < nextBackup) continue;
                    nextBackup = time.GetUtcNow().AddHours(1);
                    store.Backup(options.BackupFolder, options.BackupsKept);
                }
                catch (Exception e)
                {
                    log.Write(Seep.Core.Logging.LogLevel.ERROR, "tick failed", e);
                }
            }
        }
    }
}
