using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Logging;
using Seep.Core.Randomness;
using Seep.Core.Table;

namespace Seep.Core.Session
{
    public enum SessionPhase
    {
        /// <summary>Events wait to be shown.</summary>
        Replaying,
        BotTurn,
        /// <summary>Online only: somebody else has to act, or an answer from the server is on its way.</summary>
        Waiting,
        PrivacyShield,
        HumanTurn,
        /// <summary>A baazi deal was scored; <see cref="GameSession.NextDeal"/> goes on.</summary>
        DealOver,
        Over,
    }

    /// <summary>
    /// One match as the game screen sees it: queues events for animation, runs bots, and decides whose hand may be shown.
    /// The screen polls <see cref="Phase"/> and never contains rules itself.
    /// </summary>
    public sealed class GameSession : IGame
    {
        public const int Nobody = -1;

        private readonly IRandomSource _rng;
        private readonly DeckSource _decks;
        private readonly IBot[] _bots;
        private readonly Queue<GameEvent> _events = new Queue<GameEvent>();
        private readonly List<MatchCommand> _commands = new List<MatchCommand>();
        private int _revealedSeat = Nobody;
        private Task<MatchCommand> _thought;

        public GameSession(MatchSettings settings, IReadOnlyList<SeatConfig> seats, IRandomSource rng, IScoreLogger log = null)
            : this(settings, seats, rng, new DeckSource(rng), log)
        {
        }

        internal GameSession(MatchSettings settings, IReadOnlyList<SeatConfig> seats, IRandomSource rng, DeckSource decks, IScoreLogger log, IBot scripted = null)
        {
            if (seats.Count != settings.Players) throw new ArgumentException("one seat config per player is required", nameof(seats));
            if (!seats.Any(s => s.IsHuman)) throw new ArgumentException("at least one human is required", nameof(seats));
            Seats = seats;
            _rng = rng;
            _decks = decks;
            _bots = seats.Select(s => s.IsHuman ? null : scripted ?? BotFactory.Create(s.Bot.Value, rng)).ToArray();
            Engine = new MatchEngine(settings, decks, log);
            foreach (GameEvent e in Engine.TakeOpeningEvents()) _events.Enqueue(e);
            Engine.EventRaised += _events.Enqueue;
        }

        /// <summary>Raised after every accepted command, when the match is ready to be saved.</summary>
        public event Action Moved;

        public MatchEngine Engine { get; }

        public TableSnapshot State => TableSnapshot.For(Engine, VisibleSeat);

        public int HomeSeat => IsPassAndPlay && CurrentIsHuman ? Engine.CurrentSeat : FirstHuman;

        public IReadOnlyList<SeatConfig> Seats { get; }

        /// <summary>Whether anything was bid or played yet.</summary>
        public bool HasStarted => _commands.Count > 0;

        public bool IsPassAndPlay => Seats.Count(s => s.IsHuman) > 1;

        public SessionPhase Phase
        {
            get
            {
                if (_events.Count > 0) return SessionPhase.Replaying;
                if (Engine.IsOver) return SessionPhase.Over;
                if (Engine.Phase == MatchPhase.DealScored) return SessionPhase.DealOver;
                if (!CurrentIsHuman) return SessionPhase.BotTurn;
                return HumanMustReveal ? SessionPhase.PrivacyShield : SessionPhase.HumanTurn;
            }
        }

        /// <summary>The seat whose cards may be drawn face up, or <see cref="Nobody"/> while every hand must stay hidden.</summary>
        public int VisibleSeat
        {
            get
            {
                if (!IsPassAndPlay) return FirstHuman;
                return Engine.IsOver || HumanMustReveal ? Nobody : _revealedSeat;
            }
        }

        public int FirstHuman => Seats.TakeWhile(s => !s.IsHuman).Count();

        private bool CurrentIsHuman => Seats[Engine.CurrentSeat].IsHuman;

        private bool HumanMustReveal => IsPassAndPlay && CurrentIsHuman && _revealedSeat != Engine.CurrentSeat;

        public bool TryNextEvent(out GameEvent e) => _events.TryDequeue(out e);

        /// <summary>The named player confirms that they are holding the phone.</summary>
        public void ConfirmShield()
        {
            if (Phase == SessionPhase.PrivacyShield) _revealedSeat = Engine.CurrentSeat;
        }

        /// <summary>Call when the app loses focus so a shared phone never resumes with cards showing.</summary>
        public void HideHands() => _revealedSeat = Nobody;

        public MoveError MakeBid(int value) => Phase == SessionPhase.HumanTurn ? Run(MatchCommand.OfBid(value)) : MoveError.NotYourTurn;

        public MoveError Play(Move move) => Phase == SessionPhase.HumanTurn ? Run(MatchCommand.OfMove(move)) : MoveError.NotYourTurn;

        public MoveError NextDeal()
        {
            if (Phase != SessionPhase.DealOver) return MoveError.WrongPhase;
            _revealedSeat = Nobody;
            return Run(MatchCommand.NextDeal);
        }

        public int BotDelayMs(bool fast) =>
            BotPacing.DelayMs(Engine.Phase == MatchPhase.Bidding ? Engine.LegalBids().Count : Engine.LegalMoves().Count, _rng, fast);

        /// <summary>Lets the bot decide on another thread, so that animations keep running. <see cref="PlayBotTurn"/> then plays its choice.</summary>
        public Task ThinkAhead() => Phase == SessionPhase.BotTurn ? _thought ??= Think() : Task.CompletedTask;

        private Task<MatchCommand> Think()
        {
            IBot bot = _bots[Engine.CurrentSeat];
            BotView view = BotView.For(Engine, Engine.CurrentSeat);
            bool bidding = Engine.Phase == MatchPhase.Bidding;
            return Task.Run(() => bidding ? MatchCommand.OfBid(bot.ChooseBid(view)) : MatchCommand.OfMove(bot.ChooseMove(view)));
        }

        public void PlayBotTurn()
        {
            if (Phase != SessionPhase.BotTurn) return;
            int seat = Engine.CurrentSeat;
            MatchCommand choice = (_thought ?? Think()).Result;
            _thought = null;
            MoveError error = Run(choice);
            if (error != MoveError.None) throw new InvalidOperationException("a bot chose an illegal move: " + error);
        }

        /// <summary>Everything needed to continue later with <see cref="TryResume"/>.</summary>
        public SavedMatch Save(int playedSeconds) => new SavedMatch(Engine.Settings, Seats, _decks.Used, _commands, playedSeconds);

        /// <summary>Rebuilds a saved match by replaying it through the rules. False when it does not fit them, for example after damage.</summary>
        public static bool TryResume(SavedMatch saved, IReadOnlyList<SeatConfig> seats, IRandomSource rng, IScoreLogger log, out GameSession session)
        {
            session = null;
            if (seats.Count != saved.Settings.Players || !seats.Any(s => s.IsHuman) || saved.Decks.Count == 0 || saved.Decks.Any(d => !Deck.IsComplete(d))) return false;
            var decks = new DeckSource(rng, saved.Decks);
            var resumed = new GameSession(saved.Settings, seats, rng, decks, log);
            if (saved.Commands.Any(c => resumed.Execute(c) != MoveError.None) || !decks.AllPreparedUsed)
            {
                resumed.Dispose();
                return false;
            }
            resumed._events.Clear();
            session = resumed;
            return true;
        }

        /// <summary>
        /// Gives up the match: the solo player, or on a shared phone the human whose turn it is, otherwise the first human.
        /// Waiting animations are dropped.
        /// </summary>
        public void Concede()
        {
            if (Engine.IsOver) return;
            Engine.Concede(CurrentIsHuman ? Engine.CurrentSeat : FirstHuman);
            _events.Clear();
        }

        public void Dispose()
        {
            Engine.EventRaised -= _events.Enqueue;
            _events.Clear();
        }

        private MoveError Run(MatchCommand command)
        {
            MoveError error = Execute(command);
            if (error == MoveError.None) Moved?.Invoke();
            return error;
        }

        private MoveError Execute(MatchCommand command)
        {
            MoveError error = command.Run(Engine);
            if (error == MoveError.None) _commands.Add(command);
            return error;
        }
    }
}
