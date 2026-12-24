using System.Reflection;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Randomness;
using Seep.Core.Table;

namespace Seep.Core.Tests
{
    [Parallelizable(ParallelScope.All)]
    public sealed class BotTests
    {
        /// <summary>Every match has its own seed, so running them side by side gives the same results as one after another.</summary>
        internal static T[] Spread<T>(int count, Func<int, T> play) =>
            Enumerable.Range(0, count).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(play).ToArray();

        internal static MatchEngine Play(MatchSettings settings, IReadOnlyList<IBot> bots, long seed)
        {
            MatchEngine e = Rig.Random(settings, seed);
            for (int commands = 0; !e.IsOver; commands++)
            {
                Assert.That(commands, Is.LessThan(20_000), "stuck, seed " + seed);
                int seat = e.CurrentSeat;
                MoveError error = e.Phase == MatchPhase.Bidding ? e.MakeBid(seat, bots[seat].ChooseBid(BotView.For(e, seat)))
                    : e.Phase == MatchPhase.DealScored ? e.NextDeal()
                    : e.Play(seat, bots[seat].ChooseMove(BotView.For(e, seat)));
                Assert.That(error, Is.EqualTo(MoveError.None), "seed " + seed);
                Assert.That(e.FindFault(), Is.Null, "seed " + seed);
            }
            return e;
        }

        /// <summary>
        /// Shuffles every card the bot cannot see and replays the same public moves. The bot must get an identical view and choose
        /// the same move, so nothing hidden can reach it.
        /// </summary>
        [Test]
        public void HiddenCardsNeverChangeWhatABotDoes([Values] BotLevel level, [Values(2, 4)] int players)
        {
            int compared = 0;
            for (long seed = 0; seed < 150; seed++)
            {
                var settings = new MatchSettings(players, MatchMode.Normal);
                IReadOnlyList<Card> deck = Deck.Shuffled(new SeededRandomSource(seed));
                if (MatchEngine.Bids(deck.Take(4)).Length == 0) continue;
                var original = new MatchEngine(settings, new DeckSource(null, new[] { deck }));
                var commands = new List<(int bid, Move move)>();
                var rng = new SeededRandomSource(seed);
                int stopAt = 1 + (int)(seed * 7 % 44);
                original.MakeBid(original.CurrentSeat, original.LegalBids()[0]);
                commands.Add((original.Bid, null));
                while (original.PlayCount < stopAt)
                {
                    Move move = Rig.Pick(original.LegalMoves(), rng);
                    commands.Add((0, move));
                    original.Play(original.CurrentSeat, move);
                }
                int seat = original.CurrentSeat;
                BotView view = BotView.For(original, seat);
                Move choice = BotFactory.Create(level, new SeededRandomSource(5)).ChooseMove(view);

                var seen = new HashSet<Card>(view.SeenCards.Concat(view.Hand));
                int[] hidden = Enumerable.Range(0, 52).Where(i => !seen.Contains(deck[i])).ToArray();
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    Card[] changed = deck.ToArray();
                    int[] order = hidden.OrderBy(_ => rng.NextNonNegativeBelow(1_000_000)).ToArray();
                    for (int i = 0; i < hidden.Length; i++) changed[hidden[i]] = deck[order[i]];
                    if (MatchEngine.Bids(changed.Take(4)).Length == 0) continue;
                    var other = new MatchEngine(settings, new DeckSource(null, new[] { changed }));
                    if (commands.Any(c => (c.move == null ? other.MakeBid(other.CurrentSeat, c.bid) : other.Play(other.CurrentSeat, c.move)) != MoveError.None)) continue;
                    if (Enumerable.Range(0, players).All(s => other.HandOf(s).SequenceEqual(original.HandOf(s)))) continue;
                    compared++;
                    BotView otherView = BotView.For(other, seat);
                    Assert.That(Describe(otherView), Is.EqualTo(Describe(view)));
                    Assert.That(BotFactory.Create(level, new SeededRandomSource(5)).ChooseMove(otherView), Is.EqualTo(choice), "seed " + seed);
                }
            }
            Assert.That(compared, Is.GreaterThan(100));
        }

        private static string Describe(BotView v) => string.Join("|", v.Seat, string.Join(" ", v.Hand), string.Join(" ", v.Table.Loose),
            string.Join(" ", v.Table.Houses.Select(h => h.Value + ":" + string.Join(",", h.Cards) + string.Join(",", h.Owners))), string.Join(",", v.HandCounts), v.HiddenSecondHands,
            v.Bid, v.Bidder, v.PlayCount, string.Join(",", v.Points), v.Lead, string.Join(" ", v.Turns.Select(t => t.Seat + ":" + t.Move)), string.Join(" ", v.SeenCards), v.IsFirstTurn);

        [Test]
        public void ABotViewHoldsNoWayBackToTheEngine()
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type[] forbidden = { typeof(MatchEngine), typeof(DeckSource), typeof(Delegate) };
            Assert.That(typeof(BotView).GetFields(all).Where(f => forbidden.Any(t => t.IsAssignableFrom(f.FieldType))), Is.Empty);
            foreach (Type bot in typeof(IBot).Assembly.GetTypes().Where(t => typeof(IBot).IsAssignableFrom(t) && !t.IsInterface))
                Assert.That(bot.GetFields(all).Where(f => forbidden.Any(t => t.IsAssignableFrom(f.FieldType))), Is.Empty, bot.Name);
        }

        [Test]
        public void ABotOnlyLooksOnItsOwnTurn()
        {
            MatchEngine e = Rig.Random(new MatchSettings(4), 1);
            Assert.Throws<ArgumentException>(() => BotView.For(e, e.Settings.Next(e.CurrentSeat)));
        }

        [Test]
        public void ThinkingTimeLooksHuman()
        {
            var rng = new SeededRandomSource(1);
            for (int i = 0; i < 200; i++) Assert.That(BotPacing.DelayMs(5, rng, false), Is.InRange(700, 1200));
            Assert.That((BotPacing.DelayMs(1, rng, false), BotPacing.DelayMs(1, rng, true)), Is.EqualTo((400, 200)));
        }

        [TestCase(BotLevel.Medium, BotLevel.Easy, 4, 600, 0.65)]
        [TestCase(BotLevel.Hard, BotLevel.Easy, 4, 200, 0.75)]
        [TestCase(BotLevel.Hard, BotLevel.Medium, 2, 400, 0.62)]
        [TestCase(BotLevel.Hard, BotLevel.Medium, 4, 400, 0.58)]
        [TestCase(BotLevel.Medium, BotLevel.Easy, 2, 600, 0.65)]
        [TestCase(BotLevel.Hard, BotLevel.Easy, 2, 200, 0.75)]
        public void AHigherLevelWinsMore(BotLevel better, BotLevel worse, int players, int matches, double atLeast)
        {
            (double won, long points)[] results = Spread(matches, i =>
            {
                var rng = new SeededRandomSource(i);
                int side = i % 2;
                IBot[] bots = Enumerable.Range(0, players).Select(s => BotFactory.Create(s % 2 == side ? better : worse, rng)).ToArray();
                MatchEngine e = Play(new MatchSettings(players, MatchMode.Normal, dealer: i / 2 % players), bots, i / 2);
                return (e.Result.Winner == side ? 1 : e.Result.Winner == MatchResult.Draw ? 0.5 : 0, side == 0 ? e.Deals[0].Difference : -(long)e.Deals[0].Difference);
            });
            double won = results.Sum(r => r.won);
            long points = results.Sum(r => r.points);
            TestContext.Out.WriteLine($"{players}p {better} v {worse}: {won / matches:P1} of {matches}, {(double)points / matches:F1} points per deal");
            Assert.That(won / matches, Is.GreaterThan(atLeast));
        }
    }

    /// <summary>The long run of SEEP-23. Set SEEP_SIM_MATCHES for the size of each of the eight option sets.</summary>
    [Parallelizable(ParallelScope.All)]
    public sealed class SimulationTests
    {
        [Test]
        public void BotMatchesAlwaysFinishCleanly([Values(2, 4)] int players, [Values] MatchMode mode, [Values] HouseRule houses)
        {
            int matches = int.TryParse(Environment.GetEnvironmentVariable("SEEP_SIM_MATCHES"), out int n) ? n : 60;
            MatchResult[] results = BotTests.Spread(matches, i =>
            {
                var rng = new SeededRandomSource(i + 1_000_000);
                IBot[] bots = Enumerable.Range(0, players).Select(s => BotFactory.Create((BotLevel)((s + i) % 3), rng)).ToArray();
                return BotTests.Play(new MatchSettings(players, mode, houses, i % 4 != 0, i % players), bots, i).Result;
            });
            DealScore[] all = results.SelectMany(r => r.Deals).ToArray();
            Assert.That(all.All(d => d.CardPoints.Sum() == 100), Is.True);
            int deals = all.Length, seeps = all.Sum(d => d.Seeps.Sum()), longest = results.Max(r => r.Deals.Count);
            int ends = results.Count(r => r.Reason == EndReason.UnderNine);
            TestContext.Out.WriteLine($"{players}p {mode} {houses}: {matches} matches, {deals} deals, longest {longest} deals, {(double)seeps / deals:F2} seeps per deal, {ends} ended below nine");
        }
    }
}
