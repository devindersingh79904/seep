using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Randomness;
using Seep.Core.Table;

namespace Seep.Core.Tests
{
    /// <summary>Short ways to set up a table or a prepared deal.</summary>
    internal static class Rig
    {
        public static Card C(string text) => Card.TryParse(text, out Card c) ? c : throw new ArgumentException(text);

        public static Card[] Cs(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(C).ToArray();

        /// <summary>One set, or several separated by "|". Owners are seats.</summary>
        public static House House(int value, string sets, params int[] owners) =>
            new House(value, sets.Split('|').Select(s => (IReadOnlyList<Card>)Cs(s)), owners);

        public static TableState Lay(string loose, params House[] houses) => new TableState(Cs(loose), houses);

        public static TurnContext Turn(string hand, TableState table, int seat = 0, int partner = 2, int limit = int.MaxValue, int bid = 0) =>
            new TurnContext(Cs(hand), table, seat, partner, limit, bid);

        /// <summary>A deck that starts with these cards; the rest follows in a fixed order.</summary>
        public static IReadOnlyList<Card> Deck(string first)
        {
            Card[] known = Cs(first);
            return known.Concat(Cards.Deck.All.Except(known)).ToArray();
        }

        public static MatchEngine Engine(MatchSettings settings, params string[] decks) =>
            new MatchEngine(settings, new DeckSource(new SeededRandomSource(1), decks.Select(Deck)));

        public static MatchEngine Random(MatchSettings settings, long seed) => new MatchEngine(settings, new DeckSource(new SeededRandomSource(seed)));

        /// <summary>Plays random legal commands until <paramref name="stop"/>.</summary>
        public static void PlayRandomly(MatchEngine engine, long seed, Func<MatchEngine, bool> stop)
        {
            var rng = new SeededRandomSource(seed);
            while (!stop(engine))
            {
                MoveError error;
                if (engine.Phase == MatchPhase.Bidding) error = engine.MakeBid(engine.CurrentSeat, Pick(engine.LegalBids(), rng));
                else if (engine.Phase == MatchPhase.DealScored) error = engine.NextDeal();
                else error = engine.Play(engine.CurrentSeat, Pick(engine.LegalMoves(), rng));
                Assert.That(error, Is.EqualTo(MoveError.None));
                Assert.That(engine.FindFault(), Is.Null, "seed " + seed);
            }
        }

        public static T Pick<T>(IReadOnlyList<T> list, IRandomSource rng) => list[rng.NextNonNegativeBelow(list.Count)];

        /// <summary>Everything that can change, as text, to prove that a refused command changes nothing.</summary>
        public static string State(MatchEngine e) => string.Join("|", e.Phase, e.DealNumber, e.Dealer, e.Bid, e.CurrentSeat, e.PlayCount, e.Lead, e.PointsOf(0), e.PointsOf(1),
            string.Join(" ", e.Table.Loose), string.Join(" ", e.Table.Houses.Select(h => h.Value + ":" + string.Join(",", h.Cards) + ":" + string.Join(",", h.Owners))),
            string.Join("/", Enumerable.Range(0, e.Settings.Players).Select(s => string.Join(" ", e.HandOf(s)))));
    }
}
