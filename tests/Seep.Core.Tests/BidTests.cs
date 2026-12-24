using Seep.Core.Engine;
using Seep.Core.Table;

namespace Seep.Core.Tests
{
    public sealed class BidTests
    {
        private static readonly MatchSettings Four = new MatchSettings(4, dealer: 3);

        [TestCase("9S", 9)]
        [TestCase("10C", 10)]
        [TestCase("JH", 11)]
        [TestCase("QD", 12)]
        [TestCase("KC", 13)]
        public void EachValueCanBeBidWithItsCard(string card, int value)
        {
            MatchEngine e = Rig.Engine(Four, card + " 2S 3S 4S 5S 6S 7S 8S");
            Assert.That(e.LegalBids(), Is.EqualTo(new[] { value }));
            Assert.That(e.MakeBid(0, value), Is.EqualTo(MoveError.None));
            Assert.That((e.Bid, e.Phase, e.CurrentSeat), Is.EqualTo((value, MatchPhase.FirstTurn, 0)));
        }

        [TestCase(0, 10)]
        [TestCase(0, 8)]
        [TestCase(0, 14)]
        [TestCase(0, 0)]
        public void OtherValuesAreRefusedAndChangeNothing(int seat, int value)
        {
            MatchEngine e = Rig.Engine(Four, "9S 8S 3S 4S 5S 6S 7S 2S");
            string before = Rig.State(e);
            Assert.That(e.MakeBid(seat, value), Is.EqualTo(MoveError.BidNotAllowed));
            Assert.That(Rig.State(e), Is.EqualTo(before));
        }

        [Test]
        public void OnlyTheBidderBidsAndOnlyOnce()
        {
            MatchEngine e = Rig.Engine(Four, "9S 8S 3S 4S 5S 6S 7S 2S");
            Assert.That(e.MakeBid(1, 9), Is.EqualTo(MoveError.NotYourTurn));
            Assert.That(e.Play(0, Move.Throw(Rig.C("9S"))), Is.EqualTo(MoveError.WrongPhase), "a bid is compulsory");
            e.MakeBid(0, 9);
            Assert.That(e.MakeBid(0, 9), Is.EqualTo(MoveError.WrongPhase));
        }

        [Test]
        public void WithoutABidTheCardsAreShownAndTheSameDealerDealsAgain()
        {
            MatchEngine e = Rig.Engine(Four, "8S 2S 3S 4S", "AS 2S 3S 4S", "KS 2S 3S 4S 5S 6S 7S 8S");
            IReadOnlyList<GameEvent> events = e.TakeOpeningEvents();
            Assert.That(events.Select(x => x.Kind), Is.EqualTo(new[] { GameEventKind.DealStarted, GameEventKind.Redeal, GameEventKind.DealStarted, GameEventKind.Redeal, GameEventKind.DealStarted }));
            Assert.That(events[1].Cards, Is.EqualTo(Rig.Cs("8S 2S 3S 4S")));
            Assert.That((e.Dealer, e.Bidder, e.DealNumber), Is.EqualTo((3, 0, 1)));
            Assert.That(e.LegalBids(), Is.EqualTo(new[] { 13 }));
        }

        [Test]
        public void ABrokenRandomSourceEndsInsteadOfLoopingForever() =>
            Assert.Throws<InvalidOperationException>(() => new MatchEngine(Four, new Cards.DeckSource(new Zero(), null)));

        /// <summary>Always gives a shuffle whose first four cards are low.</summary>
        private sealed class Zero : Randomness.IRandomSource
        {
            private int _call;

            public int NextNonNegativeBelow(int exclusiveMax) => _call++ % 51 < 48 ? exclusiveMax - 1 : exclusiveMax - 1;
        }

        private static MatchEngine AfterBid(string deck, int bid)
        {
            MatchEngine e = Rig.Engine(Four, deck);
            Assert.That(e.MakeBid(0, bid), Is.EqualTo(MoveError.None));
            return e;
        }

        [Test]
        public void FirstTurnMayBuildTheBidHouse()
        {
            MatchEngine e = AfterBid("JH 8H 4D KS 3C 10S 9C 6H", 11);
            Assert.That(e.Play(0, Move.Build(Rig.C("8H"), 11, Rig.Cs("3C"))), Is.EqualTo(MoveError.None));
            Assert.That(e.Table.HouseOf(11).Owners, Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void FirstTurnMayCaptureOrThrowWithABidCard()
        {
            Assert.That(AfterBid("JH 8H 4D KS 5C 10S 9C 6H", 11).Play(0, Move.Capture(Rig.C("JH"), Rig.Cs("5C 6H"))), Is.EqualTo(MoveError.None));
            Assert.That(AfterBid("JH 8H 4D KS 7C 10S 9C 6H", 11).Play(0, Move.Throw(Rig.C("JH"))), Is.EqualTo(MoveError.None));
        }

        [Test]
        public void FirstTurnRefusesEverythingElse()
        {
            MatchEngine e = AfterBid("JH 8H 4D KS 3C 10S 9C 6H", 11);
            string before = Rig.State(e);
            Assert.That(e.Play(0, Move.Throw(Rig.C("8H"))), Is.EqualTo(MoveError.MustUseBid));
            Assert.That(e.Play(0, Move.Capture(Rig.C("KS"), Rig.Cs("10S 3C"))), Is.EqualTo(MoveError.MustUseBid));
            Assert.That(e.Play(0, Move.Build(Rig.C("4D"), 13, Rig.Cs("9C"))), Is.EqualTo(MoveError.MustUseBid));
            Assert.That(e.Play(0, Move.Build(Rig.C("JH"), 11)), Is.EqualTo(MoveError.WrongTotal));
            Assert.That(Rig.State(e), Is.EqualTo(before));
            Assert.That(AfterBid("JH 8H 4D KS 5C 10S 9C 6H", 11).Play(0, Move.Throw(Rig.C("JH"))), Is.EqualTo(MoveError.MustPickUp), "a bid card that captures must capture");
        }

        [Test]
        public void TheBidNoLongerBindsAfterTheFirstTurn()
        {
            MatchEngine e = AfterBid("JH 8H 4D KS 7C 10S 9C 6H AS", 11);
            e.Play(0, Move.Throw(Rig.C("JH")));
            Assert.That(e.Turn.MustUseBid, Is.Zero);
        }
    }
}
