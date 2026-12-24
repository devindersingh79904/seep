using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Logging;
using Seep.Core.Randomness;
using Seep.Core.Session;
using Seep.Core.Table;

namespace Seep.Core.Online
{
    /// <summary>A match as the server runs it: every seat acts through a command, and all commands are kept so it can be rebuilt.</summary>
    public sealed class HostedMatch
    {
        private readonly string _secret;
        private readonly DeckSource _decks;
        private readonly IBot _bot;
        private readonly IBot _quickBot;
        private readonly List<MatchCommand> _commands = new List<MatchCommand>();
        private readonly List<GameEvent> _events = new List<GameEvent>();

        /// <param name="secret">Random text that only the server knows, for <see cref="ShuffleProof"/>.</param>
        public HostedMatch(MatchSettings settings, string secret, IRandomSource rng, IScoreLogger log = null) : this(settings, secret, new DeckSource(rng), rng, log) { }

        private HostedMatch(MatchSettings settings, string secret, DeckSource decks, IRandomSource rng, IScoreLogger log)
        {
            _secret = secret;
            _decks = decks;
            _bot = BotFactory.Create(BotLevel.Hard, rng);
            _quickBot = BotFactory.Create(BotLevel.Medium, rng);
            Engine = new MatchEngine(settings, decks, log);
            _events.AddRange(Engine.TakeOpeningEvents());
            SeepsBySeat = new int[settings.Players];
            Engine.EventRaised += e =>
            {
                _events.Add(e);
                if (e.Kind == GameEventKind.Seep) SeepsBySeat[e.Seat]++;
            };
        }

        public MatchEngine Engine { get; }

        /// <summary>Seeps each seat made in the whole match.</summary>
        public int[] SeepsBySeat { get; }

        public MoveError Run(int seat, MatchCommand command)
        {
            bool next = command.Bid == 0 && command.Move == null;
            if (!next && seat != Engine.CurrentSeat) return MoveError.NotYourTurn;
            MoveError error = command.Run(Engine);
            if (error == MoveError.None) _commands.Add(command);
            return error;
        }

        /// <summary>What a bot would do for the current seat, seeing only what that seat may see.</summary>
        /// <returns>The thinking itself, which may run on another thread: it works on a copy of the table. True asks for a quick, simpler answer.</returns>
        public Func<bool, MatchCommand> BotChoice()
        {
            BotView view = BotView.For(Engine, Engine.CurrentSeat);
            bool bidding = Engine.Phase == MatchPhase.Bidding;
            return quick =>
            {
                IBot bot = quick ? _quickBot : _bot;
                return bidding ? MatchCommand.OfBid(bot.ChooseBid(view)) : MatchCommand.OfMove(bot.ChooseMove(view));
            };
        }

        /// <summary>The fingerprint of the deck in play, and the deck itself once the deal is over.</summary>
        public JsonObject Proof()
        {
            int last = _decks.Used.Count - 1;
            string secret = ShuffleProof.SecretFor(_secret, last);
            var proof = new JsonObject { ["deal"] = Engine.DealNumber, ["fingerprint"] = ShuffleProof.Fingerprint(secret, _decks.Used[last]) };
            if (Engine.IsOver || Engine.Phase == MatchPhase.DealScored)
            {
                proof["secret"] = secret;
                proof["deck"] = _decks.Used[last].Select(c => c.ToString());
            }
            return proof;
        }

        public void Concede(int seat) => Engine.Concede(seat);

        /// <summary>What happened since the last call.</summary>
        public IReadOnlyList<GameEvent> TakeEvents()
        {
            GameEvent[] events = _events.ToArray();
            _events.Clear();
            return events;
        }

        public SavedMatch Save(IEnumerable<string> names) => new SavedMatch(Engine.Settings, names.Select(SeatConfig.Human), _decks.Used, _commands, 0);

        /// <summary>Null when the saved commands do not fit the rules.</summary>
        public static HostedMatch Resume(SavedMatch saved, string secret, IRandomSource rng, IScoreLogger log = null)
        {
            if (saved.Decks.Count == 0 || saved.Decks.Any(d => !Deck.IsComplete(d))) return null;
            var decks = new DeckSource(rng, saved.Decks);
            var match = new HostedMatch(saved.Settings, secret, decks, rng, log);
            foreach (MatchCommand command in saved.Commands)
                if (match.Run(match.Engine.CurrentSeat, command) != MoveError.None) return null;
            match.TakeEvents();
            return decks.AllPreparedUsed ? match : null;
        }
    }
}
