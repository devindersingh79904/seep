using System.IO;
using Seep.Core.Config;
using Seep.Core.Logging;
using Seep.Core.Randomness;
using NUnit.Framework;

namespace Seep.Core.Tests
{
    public sealed class AppConfigTests
    {
        private static object Values(AppConfig c) =>
            (c.PackageId, c.MinSdk, c.VersionCode, c.LogLevel, c.LogCorrelationId, c.SeededRng, c.RngSeed, (c.DefaultPlayers, c.ServerUrl));

        [Test]
        public void ReadsEveryValue()
        {
            AppConfig c = AppConfig.Parse("# note\r\nSEEP_PACKAGE_ID=a.b\r\nSEEP_MIN_SDK=30\nSEEP_VERSION_CODE=12\nSEEP_VERSION_NAME=2.4.1\nSEEP_LOG_LEVEL=warn\nSEEP_LOG_CORRELATION_ID=false\nSEEP_RNG_MODE=seed\nSEEP_RNG_SEED=-7\nSEEP_DEFAULT_PLAYERS=\"2\"\nSEEP_SERVER_URL=https://play.example.com/x?y=1");
            Assert.That(Values(c), Is.EqualTo((object)("a.b", 30, 12, LogLevel.WARN, false, true, -7L, (2, "https://play.example.com"))));
            Assert.That(c.CreateRandom(), Is.InstanceOf<SeededRandomSource>());
            Assert.That((c.VersionName, AppConfig.Parse("SEEP_VERSION_NAME=1.0; echo").VersionName, AppConfig.Parse("SEEP_VERSION_NAME=v2").VersionName), Is.EqualTo(("2.4.1", "1.0.0", "1.0.0")));
        }

        [TestCase("")]
        [TestCase("SEEP_PACKAGE_ID=\nSEEP_MIN_SDK=5\nSEEP_VERSION_CODE=0\nSEEP_LOG_LEVEL=99\nSEEP_LOG_CORRELATION_ID=x\nSEEP_RNG_MODE=?\nSEEP_RNG_SEED=x\nSEEP_DEFAULT_PLAYERS=9\nSEEP_SERVER_URL=ftp://x\n=\nnonsense")]
        public void BadValuesKeepDefaults(string text) => Assert.That(Values(AppConfig.Parse(text)), Is.EqualTo(Values(new AppConfig())));

        [Test]
        public void MissingFileAndExampleFileGiveDefaults()
        {
            Assert.That(Values(AppConfig.Load(Path.GetRandomFileName())), Is.EqualTo(Values(new AppConfig())));
            string source = Path.GetDirectoryName(ThisFile());
            string example = Path.Combine(source, "..", "..", ".env.example");
            Assert.That(File.Exists(example), Is.True);
            Assert.That(Values(AppConfig.Load(example)), Is.EqualTo(Values(new AppConfig())));
        }

        private static string ThisFile([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
    }
}
