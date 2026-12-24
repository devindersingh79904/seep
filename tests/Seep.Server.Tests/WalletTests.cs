using System.Security.Cryptography;
using System.Text;
using Seep.Core.Engine;
using Seep.Core.Online;

namespace Seep.Server.Tests
{
    /// <summary>The coin rules directly on the database.</summary>
    public sealed class WalletTests
    {
        private static readonly DateTimeOffset Noon = new(2026, 12, 24, 12, 0, 0, new TimeSpan(5, 30, 0));

        private readonly string _path = Path.Combine(Path.GetTempPath(), "seep-wallet-" + Guid.NewGuid().ToString("N") + ".db");
        private readonly FixedTime _time = new(Noon);
        private Store _store;

        private sealed class FixedTime(DateTimeOffset now) : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = now;

            public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
        }

        private static Economy Numbers() => new()
        {
            StartingCoins = 10000, Tables = [new CoinTable { Entry = 500, MinCoins = 500 }, new CoinTable { Entry = 1000, MinCoins = 5000 }],
            StreakRewards = [500, 600, 700, 800, 900, 1000, 1200], DailyHalfFrom = 50000, DailyNoneFrom = 100000,
            RefillBelow = 500, RefillTo = 1000, RefillCooldownMinutes = 240, RefillsPerDay = 3, BotEntryMax = 500, BotBalanceMax = 100000,
        };

        [SetUp]
        public void Open() => _store = new Store(_path, Numbers(), _time);

        [TearDown]
        public void Close()
        {
            Assert.That(_store.FindLedgerFault(), Is.Null, "every balance equals its ledger");
            _store.Dispose();
            foreach (string file in Directory.GetFiles(Path.GetDirectoryName(_path)!, Path.GetFileName(_path) + "*")) File.Delete(file);
        }

        private string NewPlayer() => _store.CreateGuest("P").Account.Id;

        private long Coins(string id) => _store.Find(id).Coins;

        private static string Refusal(Action action) => Assert.Throws<Refused>(() => action()).Code;

        [Test]
        public void ANewPlayerStartsWith10000Coins()
        {
            string id = NewPlayer();
            Assert.That(Coins(id), Is.EqualTo(10000));
            Assert.That(_store.LedgerOf(id), Is.EqualTo(new[] { ("signup_bonus", 10000L, 10000L) }));
        }

        [Test]
        public void PrizesAndRakeAlwaysAddUpToThePot()
        {
            foreach (int players in new[] { 2, 4 })
                foreach (int rake in new[] { 0, 5, 7, 10, 33 })
                    foreach (int entry in new[] { 0, 1, 3, 499, 500, 1000, 7777 })
                    {
                        var economy = Numbers();
                        economy.RakePercent = rake;
                        (int prize, int cut) = economy.Payout(entry, players);
                        Assert.That(prize * (players / 2) + cut, Is.EqualTo(entry * players));
                        Assert.That(cut, Is.GreaterThanOrEqualTo(0));
                        if (rake == 0) Assert.That((prize, cut), Is.EqualTo((2 * entry, 0)));
                    }
        }

        [Test]
        public void AMatchTakesEveryEntryOrNone()
        {
            string rich = NewPlayer(), poor = NewPlayer();
            _store.StartMatch("spend", "", "", 9800, 2, [poor]);
            Assert.That(Refusal(() => _store.StartMatch("m", "", "", 500, 2, [rich, poor])), Is.EqualTo("noCoins"));
            Assert.That((Coins(rich), Coins(poor)), Is.EqualTo((10000, 200)), "nobody was charged");
            Assert.That(_store.RunningMatches().Select(m => m.Id), Is.EqualTo(new[] { "spend" }));
        }

        [Test]
        public void SettlingTwicePaysOnce()
        {
            string a = NewPlayer(), b = NewPlayer();
            _store.StartMatch("m", "", "", 500, 2, [a, b]);
            for (int i = 0; i < 3; i++) _store.Settle("m", 1000, 0, [a], [new Finisher(a, true, 2), new Finisher(b, false, 0)]);
            _store.Refund("m");
            Assert.That((Coins(a), Coins(b), _store.CoinChange("m", a), _store.CoinChange("m", b)), Is.EqualTo((10500, 9500, 500, -500)));
            Assert.That((_store.Find(a).Stats, _store.Find(b).Stats), Is.EqualTo((new PlayerStats(1, 1, 0, 1, 2), new PlayerStats(1, 0, 0, 0, 0))));
        }

        [Test]
        public void ARefundGivesEverythingBackOnce()
        {
            string a = NewPlayer(), b = NewPlayer();
            _store.StartMatch("m", "", "", 500, 2, [a, b]);
            _store.Refund("m");
            _store.Refund("m");
            _store.Settle("m", 1000, 0, [a], [new Finisher(a, true, 2), new Finisher(b, false, 0)]);
            Assert.That((Coins(a), Coins(b), _store.Find(a).Stats.Games), Is.EqualTo((10000, 10000, 0)));
        }

        [Test]
        public void TheSameMatchCannotChargeTwice()
        {
            string a = NewPlayer();
            _store.StartMatch("m", "", "", 500, 2, [a]);
            Assert.That(() => _store.StartMatch("m", "", "", 500, 2, [a]), Throws.Exception);
            Assert.That(Coins(a), Is.EqualTo(9500));
        }

        [Test]
        public void TheDailyStreakGrowsAndStaysAtTheTop()
        {
            string id = NewPlayer();
            var rewards = new List<long>();
            for (int day = 0; day < 9; day++)
            {
                long before = Coins(id);
                rewards.Add(_store.ClaimDaily(id).Coins - before);
                Assert.That(Refusal(() => _store.ClaimDaily(id)), Is.EqualTo("alreadyClaimed"));
                _time.Now = _time.Now.AddDays(1);
            }
            Assert.That(rewards, Is.EqualTo(new[] { 500, 600, 700, 800, 900, 1000, 1200, 1200, 1200 }));
        }

        [Test]
        public void AMissedDayStartsTheStreakAgain()
        {
            string id = NewPlayer();
            _store.ClaimDaily(id);
            _time.Now = _time.Now.AddDays(1);
            Assert.That(_store.ClaimDaily(id).StreakDay, Is.EqualTo(2));
            _time.Now = _time.Now.AddDays(2);
            Assert.That(_store.ClaimDaily(id).StreakDay, Is.EqualTo(1));
        }

        [Test]
        public void TheDayChangesAtMidnightInIndia()
        {
            string id = NewPlayer();
            _time.Now = new DateTimeOffset(2026, 12, 24, 23, 59, 0, new TimeSpan(5, 30, 0));
            _store.ClaimDaily(id);
            Assert.That(_store.Daily(_store.Find(id)).CanClaim, Is.False);
            _time.Now = _time.Now.AddMinutes(2);
            Assert.That(_store.ClaimDaily(id).StreakDay, Is.EqualTo(2));
        }

        [TestCase(49_999, 500)]
        [TestCase(50_000, 250)]
        [TestCase(99_999, 250)]
        [TestCase(100_000, 0)]
        public void LargeBalancesEarnASmallerReward(int balance, int reward)
        {
            string id = NewPlayer();
            _store.CreditPurchase(id, "order", balance - 10_000);
            Assert.That(_store.ClaimDaily(id).Coins - balance, Is.EqualTo(reward));
            Assert.That(Refusal(() => _store.ClaimDaily(id)), Is.EqualTo("alreadyClaimed"));
        }

        [Test]
        public void ARefillNeedsAnEmptyWalletAndTime()
        {
            string id = NewPlayer();
            Assert.That(Refusal(() => _store.ClaimRefill(id)), Is.EqualTo("enoughCoins"));
            _time.Now = new DateTimeOffset(2026, 12, 25, 0, 30, 0, new TimeSpan(5, 30, 0));
            for (int i = 0; i < 3; i++)
            {
                _store.StartMatch("spend" + i, "", "", (int)Coins(id) - 100, 2, [id]);
                Assert.That(_store.ClaimRefill(id).Coins, Is.EqualTo(1000));
                _store.StartMatch("more" + i, "", "", 900, 2, [id]);
                Assert.That(Refusal(() => _store.ClaimRefill(id)), Is.EqualTo("notYet"));
                _time.Now = _time.Now.AddHours(4);
            }
            Assert.That(Refusal(() => _store.ClaimRefill(id)), Is.EqualTo("notYet"), "three a day");
            _time.Now = _time.Now.AddSeconds(_store.RefillWait(_store.Find(id))!.Value);
            Assert.That(_store.ClaimRefill(id).Coins, Is.EqualTo(1000));
        }

        [Test]
        public void ParallelRequestsCountOnce()
        {
            string id = NewPlayer();
            int claimed = 0;
            Parallel.For(0, 40, i =>
            {
                try
                {
                    _store.ClaimDaily(id);
                    Interlocked.Increment(ref claimed);
                }
                catch (Refused)
                {
                    // Expected for all but one.
                }
            });
            Assert.That((claimed, Coins(id)), Is.EqualTo((1, 10500)));
        }

        [Test]
        public void ABoughtOrderIsCreditedOnce()
        {
            string id = NewPlayer();
            _store.CreditPurchase(id, "GPA.1", 100);
            Assert.That(Refusal(() => _store.CreditPurchase(id, "GPA.1", 100)), Is.EqualTo("repeated"));
            Assert.That(Coins(id), Is.EqualTo(10100));
        }

        [Test]
        public void ABackupCanBeOpenedAndOldOnesGo()
        {
            string id = NewPlayer(), folder = Directory.CreateTempSubdirectory("seep-backup-").FullName;
            for (int day = 0; day < 4; day++)
            {
                _store.Backup(folder, 3);
                _store.Backup(folder, 3);
                _time.Now = _time.Now.AddDays(1);
            }
            string[] files = Directory.GetFiles(folder);
            Assert.That(files.Select(Path.GetFileName), Is.EquivalentTo(new[] { "seep-2026-12-25.db", "seep-2026-12-26.db", "seep-2026-12-27.db" }));
            using (var copy = new Store(files[0], Numbers(), _time)) Assert.That(copy.Find(id).Coins, Is.EqualTo(10000));
            Directory.Delete(folder, true);
        }

        [Test]
        public void DeletingRemovesThePersonAndKeepsTheBooks()
        {
            (Account account, string token) = _store.CreateGuest("Asha");
            _store.Link(account.Id, "facebook", "fb-9");
            _store.Delete(account.Id);
            Assert.That((_store.Find(account.Id), _store.FindByToken(token), _store.FindByLogin("facebook", "fb-9")), Is.EqualTo(((Account)null, (Account)null, (string)null)));
            Assert.That(_store.LedgerOf(account.Id).Last(), Is.EqualTo(("deleted", -10000L, 0L)));
            using var file = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(file, Encoding.Latin1);
            Assert.That(reader.ReadToEnd(), Does.Not.Contain(token), "the sign-in key itself is never stored");
        }
    }
}
