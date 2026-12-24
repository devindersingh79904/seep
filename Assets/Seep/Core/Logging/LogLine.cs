using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;

namespace Seep.Core.Logging
{
    /// <summary>The one line format of docs/logging.md, used by the app and the server alike.</summary>
    public static class LogLine
    {
        private const int MaxMessageChars = 240;
        private const string Missing = "-";

        public static string Format(LogLevel level, string message, string correlationId = null, string userId = null,
            [CallerFilePath] string filePath = "", [CallerLineNumber] int lineNumber = 0)
        {
            // Both kinds of slash: the server may have been built on another system.
            string source = string.IsNullOrEmpty(filePath) || lineNumber <= 0 ? Missing
                : filePath.Substring(filePath.LastIndexOfAny(new[] { '/', '\\' }) + 1) + ":" + lineNumber.ToString(CultureInfo.InvariantCulture);
            return $"{IstClock.FormatTimestampBracketed()} [{level}] [{Or(correlationId)}] [{Or(userId)}] [{source}] {Clean(message)}";
        }

        private static string Or(string value) => string.IsNullOrWhiteSpace(value) ? Missing : value.Trim();

        /// <summary>One line only, so text from outside can never pretend to be another log line.</summary>
        private static string Clean(string message)
        {
            if (string.IsNullOrEmpty(message)) return string.Empty;
            message = message.Replace('\r', ' ').Replace('\n', ' ');
            return message.Length <= MaxMessageChars ? message : message.Substring(0, MaxMessageChars - 3) + "...";
        }
    }
}
