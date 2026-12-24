using System;
using System.IO;
using System.Threading;

namespace Seep.Core.Logging
{
    /// <summary>
    /// Console-backed implementation of <see cref="IScoreLogger"/> emitting the fixed grammar from
    /// docs/logging.md: `[yyyy-MM-dd] [HH:mm:ss.SSS IST] [LEVEL] [correlation-id] [user-id] [File.cs:line] message`.
    /// Correlation-id and user-id are bound once per match lifetime at construction (architecture.md §2)
    /// and stamped verbatim on every line this instance writes; null/empty context renders as literal `[-]`.
    /// Thread-safe for headless sims via a lock around writer flushes.
    /// </summary>
    public sealed class SimpleConsoleLogger : IScoreLogger
    {
        private readonly TextWriter _writer;
        private readonly string _correlationIdOrDash;
        private readonly string _userIdOrDash;
        private readonly object _syncRoot = new object();

        /// <summary>Correlation-id/user-id bound here travel verbatim onto every line written through this instance for its whole match lifetime.</summary>
        public SimpleConsoleLogger(TextWriter writer, string correlationId = null, string userId = null)
        {
            if (writer == null) throw new ArgumentNullException(nameof(writer));
            _writer = writer;
            _correlationIdOrDash = Normalize(correlationId);
            _userIdOrDash = Normalize(userId);
        }

        /// <summary>The bound correlation-id token or "-" placeholder.</summary>
        public string CorrelationToken => _correlationIdOrDash;

        /// <summary>The bound user-id token or "-" placeholder.</summary>
        public string UserToken => _userIdOrDash;

        private static string Normalize(string value) =>
            string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();

        public void Write(LogLevel level, string message, [System.Runtime.CompilerServices.CallerFilePath] string filePath = "", [System.Runtime.CompilerServices.CallerLineNumber] int lineNumber = 0)
        {
            string line = LogLine.Format(level, message, CorrelationToken, UserToken, filePath, lineNumber);
            lock (_syncRoot)
            {
                _writer.Write(line);
                _writer.WriteLine();
                _writer.Flush();
            }
        }
    }
}
