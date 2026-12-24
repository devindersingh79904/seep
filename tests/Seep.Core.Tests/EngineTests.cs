using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Randomness;
using Seep.Core.Table;

namespace Seep.Core.Tests
{
    /// <summary>Turn order, seep, end of deal, scoring and the next dealer (game-rules.md sections 3, 7 and 8).</summary>
    public sealed class EngineTests
    {
        private const string Quiet = "9S 2H 3H 4H 5H 6H 7H 8H";

        private static MatchEngine Started(MatchSettings settings)
        {
            MatchEngine e = Rig.Engine(settings, Quiet);
            e.MakeBid(e.CurrentSeat, 9);
            return e;
        }

        [Test]
        public void CommandsAtTheWrongTimeChangeNothing()
        {
            MatchEngine e = Started(new MatchSettings(4, dealer: 3));
            string before = Rig.State(e);
            Assert.That(e.Play(1, Move.Throw(Rig.C("9S"))), Is.EqualTo(MoveError.NotYourTurn));
            Assert.That(e.NextDeal(), Is.EqualTo(MoveError.WrongPhase));
            Assert.That(e.Play(0, Move.Throw(Rig.C("KS"))), Is.EqualTo(MoveError.CardNotInHand));
            Assert.That(Rig.State(e), Is.EqualTo(before));
        }

        [Test]
        public void ACommandFromInsideAnEventIsRefused()
        {
            MatchEngine e = Rig.Engine(new MatchSettings(4, dealer: 3), Quiet);
            var inside = new List<MoveError>();
            e.EventRaised += _ => inside.AddRange(new[] { e.MakeBid(0, 9), e.Play(0, Move.Throw(Rig.C("9S"))), e.NextDeal(), e.Concede(0) });
            e.MakeBid(0, 9);
            Assert.That(inside, Is.Not.Empty.And.All.EqualTo(MoveError.Busy));
        }

        [Test]
        public void EveryDealHas48TurnsInOrder([Values(2, 4)] int players)
        {
            MatchEngine e = Rig.Random(new MatchSettings(players, MatchMode.Normal, dealer: 1), 3);
            Rig.PlayRandomly(e, 3, x => x.IsOver);
            Assert.That(e.Turns.Count, Is.EqualTo(48));
            for (int i = 0; i < 48; i++) Assert.That(e.Turns[i].Seat, Is.EqualTo((e.Bidder + i) % players));
        }

        // ---- Seep ----

        [Test]
        public void ASeepOnTheVeryFirstPlayIsWorth25()
        {
            MatchEngine e = Rig.Engine(new MatchSettings(4, dealer: 3), "KS 2H 3H 4H 10C 3D 8C 5D");
            var events = new List<GameEvent>();
            e.EventRaised += events.Add;
            e.MakeBid(0, 13);
            Assert.That(e.Play(0, Move.Capture(Rig.C("KS"), Rig.Cs("10C 3D 8C 5D"))), Is.EqualTo(MoveError.None));
            Assert.That(events.Single(x => x.Kind == GameEventKind.Seep).Value, Is.EqualTo(25));
            Assert.That((e.PointsOf(0), e.SeepsOf(0), e.Table.IsEmpty), Is.EqualTo((38, 1, true)));
            Assert.That(e.LegalMoves().All(m => m.Kind == MoveKind.Throw), Is.True, "the next player must put a card on the empty table");
        }

        [Test]
        public void SeepsLaterAreWorth50AndTheLastPlayEarnsNothing()
        {
            int fifty = 0, last = 0;
            for (long seed = 0; seed < 600; seed++)
            {
                MatchEngine e = Rig.Random(new MatchSettings(seed % 2 == 0 ? 2 : 4, MatchMode.Normal), seed);
                e.EventRaised += x =>
                {
                    if (x.Kind != GameEventKind.Seep) return;
                    Assert.That(x.Table.IsEmpty, Is.True);
                    int expected = e.PlayCount == 1 ? 25 : e.PlayCount == 48 ? 0 : 50;
                    Assert.That(x.Value, Is.EqualTo(expected));
                    if (expected == 50) fifty++;
                    if (expected == 0) last++;
                };
                var rng = new SeededRandomSource(seed);
                e.MakeBid(e.CurrentSeat, e.LegalBids()[0]);
                while (!e.IsOver)
                {
                    IReadOnlyList<Move> moves = e.LegalMoves();
                    Move clear = moves.FirstOrDefault(m => m.Kind == MoveKind.Capture && e.Table.Apply(m, 0, -1).IsEmpty);
                    e.Play(e.CurrentSeat, clear ?? Rig.Pick(moves, rng));
                }
            }
            Assert.That(fifty, Is.GreaterThan(100));
            Assert.That(last, Is.GreaterThan(5));
        }

        [Test]
        public void TakingEverythingButOneCardIsNoSeep()
        {
            MatchEngine e = Rig.Engine(new MatchSettings(4, dealer: 3), "KS 2H 3H 4H 10C 3D 8C 7D");
            e.MakeBid(0, 13);
            e.Play(0, Move.Capture(Rig.C("KS"), Rig.Cs("10C 3D")));
            Assert.That((e.PointsOf(0), e.SeepsOf(0)), Is.EqualTo((13, 0)));
        }

        // ---- End of the deal ----

        [Test]
        public void LeftoversGoToTheSideThatCapturedLast()
        {
            int seen = 0;
            for (long seed = 0; seed < 200; seed++)
            {
                MatchEngine e = Rig.Random(new MatchSettings(4, MatchMode.Normal), seed);
                int lastSide = -1;
                e.EventRaised += x =>
                {
                    if (x.Kind == GameEventKind.Captured) lastSide = x.Seat % 2;
                    if (x.Kind != GameEventKind.Leftovers) return;
                    seen++;
                    Assert.That(x.Seat, Is.EqualTo(lastSide));
                    Assert.That(x.Cards, Is.Not.Empty);
                };
                Rig.PlayRandomly(e, seed, x => x.IsOver);
            }
            Assert.That(seen, Is.GreaterThan(50));
        }

        [Test]
        public void EveryDealIsWorth100BeforeBonuses([Values(2, 4)] int players, [Values] MatchMode mode, [Values] HouseRule houses)
        {
            for (long seed = 0; seed < 100; seed++)
            {
                MatchEngine e = Rig.Random(new MatchSettings(players, mode, houses), seed);
                Rig.PlayRandomly(e, seed, x => x.IsOver);
                foreach (DealScore d in e.Result.Deals)
                {
                    Assert.That(d.CardPoints.Sum(), Is.EqualTo(100));
                    Assert.That(d.Total(0) + d.Total(1), Is.EqualTo(100 + d.Bonus.Sum()));
                }
            }
        }

        // ---- Results ----

        [Test]
        public void NormalIsOneDealAndTheHigherScoreWins([Values(2, 4)] int players)
        {
            var winners = new HashSet<int>();
            for (long seed = 0; seed < 2000 && winners.Count < 3; seed++)
            {
                MatchEngine e = Rig.Random(new MatchSettings(players, MatchMode.Normal), seed);
                Rig.PlayRandomly(e, seed, x => x.IsOver);
                DealScore d = e.Result.Deals.Single();
                int expected = d.Total(0) > d.Total(1) ? 0 : d.Total(1) > d.Total(0) ? 1 : MatchResult.Draw;
                Assert.That((e.Result.Winner, e.Result.Reason), Is.EqualTo((expected, EndReason.Score)));
                Assert.That(e.NextDeal(), Is.EqualTo(MoveError.WrongPhase));
                winners.Add(expected);
            }
            Assert.That(winners, Is.EquivalentTo(new[] { 0, 1, MatchResult.Draw }), "a draw is possible");
        }

        [Test]
        public void BaaziEndsAtALeadOf100OrBelowNine([Values(2, 4)] int players, [Values] bool underNine)
        {
            var reasons = new HashSet<EndReason>();
            for (long seed = 0; seed < 400; seed++)
            {
                MatchEngine e = Rig.Random(new MatchSettings(players, MatchMode.Baazi, underNineLoses: underNine), seed);
                Rig.PlayRandomly(e, seed, x => x.IsOver);
                int lead = 0;
                for (int i = 0; i < e.Deals.Count; i++)
                {
                    DealScore d = e.Deals[i];
                    lead += d.Total(0) - d.Total(1);
                    Assert.That(d.Lead, Is.EqualTo(lead));
                    int low = Math.Min(d.Total(0), d.Total(1));
                    bool ends = (underNine && low < 9) || Math.Abs(lead) >= 100;
                    Assert.That(ends, Is.EqualTo(i == e.Deals.Count - 1));
                    if (!ends) continue;
                    int winner = underNine && low < 9 ? (d.Total(0) < 9 ? 1 : 0) : lead > 0 ? 0 : 1;
                    Assert.That(e.Result.Winner, Is.EqualTo(winner));
                }
                reasons.Add(e.Result.Reason);
            }
            Assert.That(reasons, Is.EquivalentTo(underNine ? new[] { EndReason.Lead, EndReason.UnderNine } : new[] { EndReason.Lead }));
        }

        [Test]
        public void TheDealerComesFromTheSideThatIsBehind([Values(2, 4)] int players)
        {
            int stayed = 0, moved = 0;
            for (long seed = 0; seed < 200; seed++)
            {
                MatchEngine e = Rig.Random(new MatchSettings(players, dealer: (int)seed % players), seed);
                while (true)
                {
                    Rig.PlayRandomly(e, seed, x => x.Phase == MatchPhase.DealScored || x.IsOver);
                    if (e.IsOver) break;
                    int dealer = e.Dealer;
                    bool ahead = e.Lead != 0 && dealer % 2 == (e.Lead > 0 ? 0 : 1);
                    e.NextDeal();
                    Assert.That(e.Dealer, Is.EqualTo(ahead ? (dealer + 1) % players : dealer));
                    Assert.That(e.Bidder, Is.EqualTo((e.Dealer + 1) % players));
                    if (ahead) moved++; else stayed++;
                }
                int loser = 1 - e.Result.Winner;
                int wouldDeal = e.Dealer % 2 == loser ? e.Dealer : (e.Dealer + 1) % players;
                Assert.That(e.NextMatchDealer, Is.EqualTo(players == 4 ? (wouldDeal + 2) % 4 : wouldDeal));
            }
            Assert.That((stayed > 20, moved > 20), Is.EqualTo((true, true)));
        }

        [Test]
        public void ConcedingGivesTheMatchToTheOtherSide([Values(2, 4)] int players)
        {
            foreach (int seat in Enumerable.Range(0, players))
            {
                MatchEngine e = Rig.Engine(new MatchSettings(players), Quiet);
                Assert.That(e.Concede(seat), Is.EqualTo(MoveError.None));
                Assert.That((e.Result.Winner, e.Result.Reason, e.Phase), Is.EqualTo((1 - seat % 2, EndReason.Conceded, MatchPhase.Over)));
                Assert.That(e.Concede(seat), Is.EqualTo(MoveError.WrongPhase));
                Assert.That(e.LegalMoves(), Is.Empty);
            }
        }

        [Test]
        public void EventsTellTheWholeStoryInOrder()
        {
            MatchEngine e = Rig.Random(new MatchSettings(4, MatchMode.Normal), 12);
            var kinds = e.TakeOpeningEvents().Select(x => x.Kind).ToList();
            e.EventRaised += x => kinds.Add(x.Kind);
            Rig.PlayRandomly(e, 12, x => x.IsOver);
            Assert.That(kinds.Count(k => k == GameEventKind.CardPlayed), Is.EqualTo(48));
            Assert.That(kinds.Count(k => k == GameEventKind.TurnChanged), Is.EqualTo(47));
            Assert.That(kinds.Count(k => k == GameEventKind.CardsDealt), Is.EqualTo(1));
            Assert.That(kinds.TakeLast(2), Is.EqualTo(new[] { GameEventKind.DealScored, GameEventKind.MatchOver }));
        }
    }
}
