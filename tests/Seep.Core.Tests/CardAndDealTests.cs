using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Randomness;
using Seep.Core.Table;

namespace Seep.Core.Tests
{
    public sealed class CardAndDealTests
    {
        [Test]
        public void DeckHas52DifferentCardsWorth100Points()
        {
            Assert.That(Deck.IsComplete(Deck.All), Is.True);
            Assert.That(Deck.All.Sum(c => c.Points), Is.EqualTo(100));
            Assert.That(Deck.All.Where(c => c.Suit == Suit.Spades).Sum(c => c.Points), Is.EqualTo(91));
        }

        [TestCase("AS", 1, 1)]
        [TestCase("7S", 7, 7)]
        [TestCase("JS", 11, 11)]
        [TestCase("QS", 12, 12)]
        [TestCase("KS", 13, 13)]
        [TestCase("AH", 1, 1)]
        [TestCase("AD", 1, 1)]
        [TestCase("AC", 1, 1)]
        [TestCase("10D", 10, 6)]
        [TestCase("10H", 10, 0)]
        [TestCase("KD", 13, 0)]
        [TestCase("5C", 5, 0)]
        public void CardValuesAndPoints(string text, int value, int points)
        {
            Card c = Rig.C(text);
            Assert.That((c.Value, c.Points, c.ToString()), Is.EqualTo((value, points, text)));
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("1S")]
        [TestCase("14S")]
        [TestCase("KX")]
        [TestCase("S")]
        public void BadCardTextIsRefused(string text) => Assert.That(Card.TryParse(text, out _), Is.False);

        [Test]
        public void SameSeedGivesTheSameShuffle() =>
            Assert.That(Deck.Shuffled(new SeededRandomSource(9)), Is.EqualTo(Deck.Shuffled(new SeededRandomSource(9))));

        [Test]
        public void EveryOtherPlayerCountIsRefused([Values(0, 1, 3, 5, 6)] int players) =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new MatchSettings(players));

        [Test]
        public void SeatsGoRoundToTheRightAndPartnersSitOpposite()
        {
            var four = new MatchSettings(4);
            Assert.That(Enumerable.Range(0, 4).Select(four.Next), Is.EqualTo(new[] { 1, 2, 3, 0 }));
            Assert.That(Enumerable.Range(0, 4).Select(four.PartnerOf), Is.EqualTo(new[] { 2, 3, 0, 1 }));
            var two = new MatchSettings(2);
            Assert.That((two.Next(0), two.Next(1), two.PartnerOf(0), two.PartnerOf(1)), Is.EqualTo((1, 0, -1, -1)));
        }

        [Test]
        public void OnlyTheBidderHasCardsBeforeTheBidAndTheTableIsHidden([Values(2, 4)] int players)
        {
            MatchEngine e = Rig.Engine(new MatchSettings(players, dealer: 1), "9S 2H 3H 4H 5H 6H 7H 8H");
            Assert.That(e.Bidder, Is.EqualTo(players == 2 ? 0 : 2));
            Assert.That(Enumerable.Range(0, players).Select(s => e.HandOf(s).Count).Sum(), Is.EqualTo(4));
            Assert.That(e.Table.IsEmpty && e.OpenedCards.Count == 0, Is.True);
        }

        [Test]
        public void TheRestIsDealtAfterTheFirstTurn([Values(2, 4)] int players)
        {
            MatchEngine e = Rig.Engine(new MatchSettings(players, dealer: players - 1), "9S 2H 3H 4H 5H 6H 7H 8H");
            e.MakeBid(0, 9);
            Assert.That(e.HandOf(1), Is.Empty, "the first turn comes before the rest is dealt");
            Assert.That(e.Table.Loose, Is.EqualTo(Rig.Cs("5H 6H 7H 8H")));
            Assert.That(e.Play(0, Move.Throw(Rig.C("9S"))), Is.EqualTo(MoveError.None));
            Assert.That(Enumerable.Range(0, players).Select(s => e.HandOf(s).Count), Is.EqualTo(players == 4 ? new[] { 11, 12, 12, 12 } : new[] { 11, 12 }));
            Assert.That((e.SecondHandCount(0), e.SecondHandCount(1)), Is.EqualTo(players == 2 ? (12, 12) : (0, 0)));
        }

        [Test]
        public void TwoPlayersTakeSecondHandsAfterTwelveCardsEachAndTheLooseCardsStay()
        {
            for (long seed = 0; seed < 50; seed++)
            {
                MatchEngine e = Rig.Random(new MatchSettings(2, MatchMode.Normal), seed);
                Rig.PlayRandomly(e, seed, x => x.PlayCount == 23);
                Move last = e.LegalMoves()[0];
                TableState expected = e.Table.Apply(last, e.CurrentSeat, -1);
                int next = e.Settings.Next(e.CurrentSeat);
                e.Play(e.CurrentSeat, last);
                Assert.That((e.HandOf(0).Count, e.HandOf(1).Count, e.SecondHandCount(0), e.SecondHandCount(1)), Is.EqualTo((12, 12, 0, 0)));
                Assert.That(e.Table.Loose, Is.EqualTo(expected.Loose));
                Assert.That(e.Table.Houses, Is.Empty, "every house was picked up before the hands ran out");
                Assert.That((e.CurrentSeat, e.Phase), Is.EqualTo((next, MatchPhase.Turn)), "play goes on in turn, with no second bid");
            }
        }
    }
}
