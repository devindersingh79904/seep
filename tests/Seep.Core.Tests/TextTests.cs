using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Profile;
using Seep.Core.Table;
using Seep.Core.Tutorial;
using Seep.UI;

namespace Seep.Core.Tests
{
    [NonParallelizable]
    public sealed class TextTests
    {
        private static string Root([CallerFilePath] string file = "") => Path.Combine(Path.GetDirectoryName(file), "..", "..");

        private static IEnumerable<string> Sources => Directory.EnumerateFiles(Path.Combine(Root(), "Assets", "Seep"), "*.cs", SearchOption.AllDirectories);

        [TearDown]
        public void BackToEnglish() => Strings.Language = Language.English;

        [Test]
        public void EveryTextExistsInEveryLanguageWithTheSameBlanks()
        {
            foreach (string key in Strings.Keys)
            {
                string[] texts = Enum.GetValues<Language>().Select(l => { Strings.Language = l; return Strings.Get(key); }).ToArray();
                string[] blanks = texts.Select(t => string.Join(",", Regex.Matches(t, @"\{\d\}").Select(m => m.Value).Distinct().Order())).ToArray();
                Assert.That(texts, Has.None.Empty, key);
                Assert.That(blanks.Distinct().Count(), Is.EqualTo(1), key);
                Assert.That(texts[2].Any(c => c is >= '\u0A00' and <= '\u0A7F') || texts[3].Any(c => c is >= '\u0900' and <= '\u0963') || texts[1].Any(c => c is >= '\u0400' and <= '\u0DFF'), Is.False, key + " mixes scripts");
            }
        }

        [Test]
        public void EveryTextTheScreensAskForExists()
        {
            var asked = new HashSet<string>();
            foreach (string file in Sources.Where(f => f.Contains("UI")))
            {
                string code = File.ReadAllText(file);
                foreach (Match call in Regex.Matches(code, @"\b(?:T|Strings\.Get)\(([^;]*)"))
                    foreach (Match text in Regex.Matches(call.Groups[1].Value.Split(')')[0], "^\"(\\w+)\"|[?:] \"(\\w+)\"")) asked.Add(text.Groups[1].Value + text.Groups[2].Value);
                foreach (Match stat in Regex.Matches(code, "Stat\\(.*?, \"(\\w+)\"\\)|Toggle\\(\"(\\w+)\"")) asked.Add(stat.Groups[1].Value + stat.Groups[2].Value);
            }
            void Each<TEnum>(string prefix) where TEnum : struct, Enum { foreach (TEnum value in Enum.GetValues<TEnum>()) asked.Add(prefix + value); }
            Each<TableTalk>("say");
            Each<ReportReason>("report");
            Each<HintReason>("hint");
            Each<BotLevel>(string.Empty);
            Each<MatchMode>(string.Empty);
            Each<HouseRule>(string.Empty);
            foreach (string type in new[] { "signup_bonus", "daily_reward", "refill", "purchase", "entry_fee", "prize", "refund" }) asked.Add("coin_" + type);
            for (int i = 1; i <= TutorialMatch.StepCount; i++) { asked.Add($"t{i}t"); asked.Add($"t{i}b"); }
            for (int i = 1; i <= 9; i++) { asked.Add($"r{i}t"); asked.Add($"r{i}b"); }
            asked.RemoveWhere(k => k is "" or "hint" or "coin_" or "say" or "report" or "why" or "r" or "t");
            Assert.That(asked.Except(Strings.Keys), Is.Empty);
            Assert.That(asked.Count, Is.GreaterThan(200));
        }

        /// <summary>These cannot be caused by touching the screen, so they share one general text.</summary>
        [Test]
        public void EveryRuleSaysWhyAMoveIsRefused()
        {
            MoveError[] impossible = { MoveError.None, MoveError.WrongPhase, MoveError.Busy, MoveError.CardNotInHand, MoveError.CardNotOnTable, MoveError.NoSuchHouse };
            Assert.That(Enum.GetValues<MoveError>().Except(impossible).Where(e => !Strings.Has("why" + e)), Is.Empty);
        }

        [Test]
        public void MovesAreDescribedInWords()
        {
            Card C(string text) { Card.TryParse(text, out Card card); return card; }
            TableState table = Rig.Lay("9C 2D 3C", Rig.House(11, "6H 5D", 0), Rig.House(12, "10S 2H", 1));
            Assert.That(new[]
            {
                Strings.Describe(Move.Throw(C("10D")), table), Strings.Describe(Move.Capture(C("JH"), C("9C"), C("2D")), table), Strings.Describe(Move.Capture(C("QH")), table),
                Strings.Describe(Move.Build(C("7H"), 10, C("3C")), table), Strings.Describe(Move.Raise(C("AC"), 12), table), Strings.Describe(Move.Cement(C("8D"), 11, C("3C"), C("9C"), C("2D")), table),
            }, Is.EqualTo(new[] { "Throw 10♦", "Pick up house J and 9 + 2", "Pick up house Q", "Build house 10", "Raise house Q to K", "Make house J pakka" }));
            Assert.That((Strings.Describe(Move.Build(C("7H"), 10, C("3C")), table, true), Strings.Describe(Move.Cement(C("8D"), 11, C("3C"), C("9C"), C("2D")), table, true)), Is.EqualTo(("House 10 = 7 + 3", "Pakka house J = (6+5) + (8+3) + (9+2)")));
            Assert.That((Strings.Amount(100000), Strings.Amount(-500)), Is.EqualTo(("1,00,000", "-500")));
        }

        [Test]
        public void NothingIsLeftOfTheSisterGame()
        {
            string[] folders = { "Assets", "server", "src", "tests", "ProjectSettings" };
            string[] kinds = { ".cs", ".uss", ".json", ".asmdef", ".asset", ".unity", ".md", ".txt", ".csproj", ".yml" };
            IEnumerable<string> found = folders.SelectMany(f => Directory.EnumerateFiles(Path.Combine(Root(), f), "*", SearchOption.AllDirectories))
                .Where(f => kinds.Contains(Path.GetExtension(f)) && !f.Contains("obj") && !f.EndsWith("TextTests.cs"))
                .Where(f => File.ReadAllText(f).Contains("bhabhi", StringComparison.OrdinalIgnoreCase));
            Assert.That(found, Is.Empty);
        }
    }
}
