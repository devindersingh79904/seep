using System.Collections.Generic;
using System.Linq;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Logging;
using Seep.Core.Randomness;
using Seep.Core.Session;
using Seep.Core.Table;

namespace Seep.Core.Tutorial
{
    /// <summary>
    /// A prepared two-player deal that teaches one thing per turn. It is played on the real engine, so it can never teach a move
    /// the game refuses. The texts are "t1t", "t1b" and so on; the last step only explains the score.
    /// </summary>
    public sealed class TutorialMatch
    {
        private const int Bid = 11;

        // Bidder's first four, the open table, the bidder's other eight, then the opponent's twelve.
        private const string KnownCards =
            "JH 8H 4D KS  3C 10S 9C 6H  9D AD AC 8D 3S 7S QD 4H  2D 5C 2C 2H QS 9H 5D 6C 7H 10H 4S JS";

        private static readonly Move[] Lessons =
        {
            Move.Build(C("8H"), 11, C("3C")),
            Move.Capture(C("JH"), C("9C"), C("2D")),
            Move.Build(C("4D"), 9, C("5C")),
            Move.Cement(C("AD"), 9, C("6H"), C("2C")),
            Move.Raise(C("AC"), 12),
            Move.Throw(C("8D")),
            Move.Capture(C("KS"), C("8D"), C("5D")),
        };

        private static readonly Move[] OpponentMoves =
        {
            Move.Throw(C("2D")),
            Move.Throw(C("5C")),
            Move.Throw(C("2C")),
            Move.Build(C("2H"), 12, C("10S")),
            Move.Capture(C("9H")),
            Move.Throw(C("5D")),
        };

        public TutorialMatch(string playerName, string opponentName, IScoreLogger log = null)
        {
            var settings = new MatchSettings(2, MatchMode.Normal, dealer: 1);
            SeatConfig[] seats = { SeatConfig.Human(playerName), SeatConfig.Computer(opponentName, BotLevel.Easy) };
            var rng = new SeededRandomSource(1);
            Session = new GameSession(settings, seats, rng, new DeckSource(rng, new[] { PreparedDeck() }), log, new Script());
        }

        public static int StepCount => Lessons.Length + 2;

        public GameSession Session { get; }

        /// <summary>1 for the bid, then one per turn, and the last one after the seep.</summary>
        public int Step => Session.Engine.Bid == 0 ? 1 : 2 + (Session.Engine.PlayCount + 1) / 2;

        public bool IsFinished => Step == StepCount;

        /// <summary>The move this step teaches, or null for the bid and the last step.</summary>
        public Move Lesson => Step >= 2 && !IsFinished ? Lessons[Step - 2] : null;

        public bool Teaches(int bid) => Step == 1 && bid == Bid;

        public bool Teaches(Move move) => Lesson != null && Lesson.Equals(move);

        private static IReadOnlyList<Card> PreparedDeck()
        {
            List<Card> known = KnownCards.Split(' ').Where(t => t.Length > 0).Select(C).ToList();
            return known.Concat(Deck.All.Except(known)).ToArray();
        }

        private static Card C(string text)
        {
            Card.TryParse(text, out Card card);
            return card;
        }

        private sealed class Script : IBot
        {
            public int ChooseBid(BotView view) => throw new System.InvalidOperationException("the player bids in the tutorial");

            public Move ChooseMove(BotView view) => OpponentMoves[view.PlayCount / 2];
        }
    }
}
