using System;
using System.IO;
using System.Text.RegularExpressions;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Logging;
using Seep.Core.Randomness;
using NUnit.Framework;

namespace Seep.Core.Tests
{
    [TestFixture]
    public sealed class LogFormatGrammarTests
    {
        private static readonly Regex Grammar = new Regex(
            @"^\[\d{4}-\d{2}-\d{2}\] \[\d{2}:\d{2}:\d{2}\.\d{3} IST\] \[(DEBUG|INFO|WARN|ERROR|FATAL)\] \[([a-f0-9]{8}|-)\] \[([^\[\]]+)\] \[([A-Za-z0-9_.]+\.cs:\d+|-)\] (.*)$");

        private StringWriter _out;

        [SetUp]
        public void SetUp() => _out = new StringWriter();

        [TearDown]
        public void TearDown() => _out.Dispose();

        [Test]
        public void MatchLinesCarryCorrelationUserAndCallSite()
        {
            var logger = new SimpleConsoleLogger(_out, "a1b2c3d4", "u-7f3e");
            _ = new MatchEngine(new MatchSettings(4), new DeckSource(new SeededRandomSource(5)), logger);
            Match m = OnlyLine();
            Assert.That(m.Groups[1].Value, Is.EqualTo("INFO"));
            Assert.That(m.Groups[2].Value, Is.EqualTo("a1b2c3d4"));
            Assert.That(m.Groups[3].Value, Is.EqualTo("u-7f3e"));
            Assert.That(m.Groups[4].Value, Does.StartWith("MatchEngine.cs:"));
        }

        [Test]
        public void MissingValuesRenderAsSingleBracketedDash()
        {
            new SimpleConsoleLogger(_out).Write(LogLevel.DEBUG, "probe", "", 0);
            Assert.That(OnlyLineText(), Does.EndWith("[DEBUG] [-] [-] [-] probe"));
            OnlyLine();
        }

        [Test]
        public void LongMessagesAreCappedAt240Characters()
        {
            new SimpleConsoleLogger(_out).Write(LogLevel.WARN, new string('x', 500));
            Assert.That(OnlyLine().Groups[5].Value, Has.Length.EqualTo(240));
        }

        [Test]
        public void ClockUsesFixedIndianOffset() =>
            Assert.That(IstClock.ResolveZone().GetUtcOffset(DateTime.UtcNow), Is.EqualTo(TimeSpan.FromMinutes(330)));

        private string OnlyLineText() => _out.ToString().TrimEnd('\r', '\n');

        private Match OnlyLine()
        {
            Match m = Grammar.Match(OnlyLineText());
            Assert.That(m.Success, Is.True, OnlyLineText());
            return m;
        }
    }
}
