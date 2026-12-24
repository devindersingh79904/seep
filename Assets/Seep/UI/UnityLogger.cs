using Seep.Core.Config;
using Seep.Core.Logging;
using UnityEngine;

namespace Seep.UI
{
    /// <summary>The only logger of the app. Sends the docs/logging.md line format to the Unity log (logcat on Android).</summary>
    internal sealed class UnityLogger : IScoreLogger
    {
        private readonly string _correlationId;
        private readonly string _userId;

        private readonly Core.Logging.LogLevel _minimum;

        public UnityLogger(AppConfig config, string correlationId = null, string userId = null)
        {
            _userId = userId;
            _correlationId = config.LogCorrelationId ? correlationId : null;
            _minimum = config.LogLevel;
        }

        public void Write(Core.Logging.LogLevel level, string message, string filePath = "", int lineNumber = 0)
        {
            if (level < _minimum) return;
            LogType type = level >= Core.Logging.LogLevel.ERROR ? LogType.Error
                : level == Core.Logging.LogLevel.WARN ? LogType.Warning
                : LogType.Log;
            Debug.unityLogger.Log(type, LogLine.Format(level, message, _correlationId, _userId, filePath, lineNumber));
        }
    }
}
