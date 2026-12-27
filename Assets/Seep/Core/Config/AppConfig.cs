using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Seep.Core.Logging;
using Seep.Core.Randomness;

namespace Seep.Core.Config
{
    /// <summary>Developer settings from a .env file. Missing or invalid values keep their safe defaults.</summary>
    public sealed class AppConfig
    {
        public string PackageId { get; private set; } = "com.devinderpanesar.seep";
        public int MinSdk { get; private set; } = 26;
        public int VersionCode { get; private set; } = 1;

        /// <summary>The version that players see, such as 1.2.0.</summary>
        public string VersionName { get; private set; } = "1.0.0";
        public LogLevel LogLevel { get; private set; } = LogLevel.INFO;
        public bool LogCorrelationId { get; private set; } = true;
        public bool SeededRng { get; private set; }
        public long RngSeed { get; private set; } = 1;
        public int DefaultPlayers { get; private set; } = 4;

        /// <summary>The address of the game server, such as https://play.example.com. Empty while there is none.</summary>
        public string ServerUrl { get; private set; } = string.Empty;

        public static AppConfig Load(string path) => File.Exists(path) ? Parse(File.ReadAllText(path)) : new AppConfig();

        public static AppConfig Parse(string text)
        {
            var values = new Dictionary<string, string>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                int split = line.IndexOf('=');
                if (split > 0 && line[0] != '#') values[line.Substring(0, split).Trim()] = line.Substring(split + 1).Trim().Trim('"');
            }

            string Get(string key) => values.TryGetValue("SEEP_" + key, out string v) ? v : string.Empty;
            bool TryInt(string key, out int number) => int.TryParse(Get(key), NumberStyles.None, CultureInfo.InvariantCulture, out number);

            var config = new AppConfig();
            if (Get("PACKAGE_ID").Contains(".")) config.PackageId = Get("PACKAGE_ID");
            if (TryInt("MIN_SDK", out int sdk) && sdk >= config.MinSdk) config.MinSdk = sdk;
            if (TryInt("VERSION_CODE", out int version) && version > 0) config.VersionCode = version;
            if (System.Text.RegularExpressions.Regex.IsMatch(Get("VERSION_NAME"), @"^\d+(\.\d+){1,3}$")) config.VersionName = Get("VERSION_NAME");
            if (Enum.TryParse(Get("LOG_LEVEL"), true, out LogLevel level) && Enum.IsDefined(typeof(LogLevel), level)) config.LogLevel = level;
            if (bool.TryParse(Get("LOG_CORRELATION_ID"), out bool correlate)) config.LogCorrelationId = correlate;
            config.SeededRng = Get("RNG_MODE").Equals("seed", StringComparison.OrdinalIgnoreCase);
            if (long.TryParse(Get("RNG_SEED"), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long seed)) config.RngSeed = seed;
            if (TryInt("DEFAULT_PLAYERS", out int players) && (players == 2 || players == 4)) config.DefaultPlayers = players;
            if (Uri.TryCreate(Get("SERVER_URL"), UriKind.Absolute, out Uri server) && (server.Scheme == "https" || server.Scheme == "http")) config.ServerUrl = server.GetLeftPart(UriPartial.Authority);
            return config;
        }

        public IRandomSource CreateRandom() => SeededRng ? new SeededRandomSource(RngSeed) : (IRandomSource)new SecureRandomSource();
    }
}
