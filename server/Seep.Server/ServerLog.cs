using System.Runtime.CompilerServices;
using Seep.Core.Logging;
using Level = Seep.Core.Logging.LogLevel;

namespace Seep.Server;

/// <summary>
/// The only logger of the server. Everything, also from the web framework, goes to the console in the format of docs/logging.md.
/// The correlation and user ID of the request being handled are added to every line by themselves.
/// </summary>
public sealed class ServerLog(TextWriter output) : ILoggerProvider
{
    private static readonly AsyncLocal<(string? Correlation, string? User)> Context = new();

    private readonly Lock _gate = new();

    /// <summary>The ID the app gave to the request being handled; null for work the server started itself.</summary>
    public static string? CorrelationId => Context.Value.Correlation;

    /// <summary>Everything logged until the result is disposed belongs to this request.</summary>
    public static IDisposable Begin(string? correlationId, string? userId)
    {
        (string?, string?) before = Context.Value;
        Context.Value = (correlationId, userId);
        return new Scope(() => Context.Value = before);
    }

    /// <summary>For when a request has just signed somebody in.</summary>
    public static void SetUser(string? userId) => Context.Value = (Context.Value.Correlation, userId);

    public void Write(Level level, string message, Exception? error = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        (string? correlation, string? user) = Context.Value;
        string text = LogLine.Format(level, message, correlation, user, file, line);
        lock (_gate) output.WriteLine(error == null ? text : text + Environment.NewLine + error);
    }

    ILogger ILoggerProvider.CreateLogger(string categoryName) => new Framework(this, categoryName);

    void IDisposable.Dispose() { }

    private sealed class Scope(Action end) : IDisposable
    {
        public void Dispose() => end();
    }

    /// <summary>Lines of the web framework. They have no file and line of ours, so the category is named in the message.</summary>
    private sealed class Framework(ServerLog log, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => logLevel != Microsoft.Extensions.Logging.LogLevel.None;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Level level = logLevel switch
            {
                <= Microsoft.Extensions.Logging.LogLevel.Debug => Level.DEBUG,
                Microsoft.Extensions.Logging.LogLevel.Information => Level.INFO,
                Microsoft.Extensions.Logging.LogLevel.Warning => Level.WARN,
                Microsoft.Extensions.Logging.LogLevel.Error => Level.ERROR,
                _ => Level.FATAL,
            };
            log.Write(level, category + ": " + formatter(state, exception), exception, "", 0);
        }
    }
}
