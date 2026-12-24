using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Session;
using Seep.Core.Table;

namespace Seep.Core.Online
{
    /// <summary>A match that runs on the server. It knows only what the server sent for this seat.</summary>
    public sealed class RemoteGame : IGame
    {
        private readonly Action<JsonObject> _send;
        private readonly Queue<GameEvent> _events = new Queue<GameEvent>();
        private readonly HashSet<Card> _mine = new HashSet<Card>();
        private bool _sending;
        private int _promisedDeal;
        private string _promised;

        internal RemoteGame(JsonObject push, Action<JsonObject> send)
        {
            _send = send;
            Id = push.Text("match");
            Take(push);
        }

        /// <summary>Raised when anything changed, such as another player's turn or connection.</summary>
        public event Action Changed;

        public string Id { get; }
        public TableSnapshot State { get; private set; }
        public IReadOnlyList<RoomSeat> Players { get; private set; }
        public IReadOnlyList<SeatConfig> Seats { get; private set; }

        /// <summary>Whether the last finished deal was played with the deck the server had fixed before the first bid.</summary>
        public ShuffleCheck Shuffle { get; private set; }

        /// <summary>When the current player's time is up, on this device's steady clock in seconds.</summary>
        public double Deadline { get; private set; }

        /// <summary>The time each player gets for a turn.</summary>
        public int TurnSeconds { get; private set; }

        /// <summary>Coins won or lost, once the match is settled. Includes the entry, so a win of 1,000 from 500 is +500.</summary>
        public long? CoinChange { get; private set; }

        public bool HasStarted => State.PlayCount > 0 || State.Bid > 0 || State.DealNumber > 1;
        public bool IsPassAndPlay => false;
        public int VisibleSeat => State.Seat;
        public int HomeSeat => State.Seat;

        public SessionPhase Phase
        {
            get
            {
                if (_events.Count > 0) return SessionPhase.Replaying;
                if (State.IsOver) return CoinChange.HasValue ? SessionPhase.Over : SessionPhase.Waiting;
                if (_sending) return SessionPhase.Waiting;
                if (State.Phase == MatchPhase.DealScored) return SessionPhase.DealOver;
                return State.IsMyTurn ? SessionPhase.HumanTurn : SessionPhase.Waiting;
            }
        }

        public bool TryNextEvent(out GameEvent e) => _events.TryDequeue(out e);

        public MoveError MakeBid(int value)
        {
            if (Phase != SessionPhase.HumanTurn || State.Phase != MatchPhase.Bidding) return MoveError.NotYourTurn;
            if (!State.LegalBids.Contains(value)) return MoveError.BidNotAllowed;
            return Send(MatchCommand.OfBid(value));
        }

        /// <summary>Checked here first for a quick answer; the server checks again and decides.</summary>
        public MoveError Play(Move move)
        {
            if (Phase != SessionPhase.HumanTurn || !State.IsPlaying) return MoveError.NotYourTurn;
            MoveError error = MoveRules.Validate(State.Turn, move);
            return error != MoveError.None ? error : Send(MatchCommand.OfMove(move));
        }

        /// <summary>Tells the server that this player has seen the score.</summary>
        public MoveError NextDeal()
        {
            if (Phase != SessionPhase.DealOver) return MoveError.WrongPhase;
            return Send(MatchCommand.NextDeal);
        }

        /// <summary>Leaves for good: the entry is lost and a bot finishes, or the other player wins at once.</summary>
        public void Concede() => _send(new JsonObject { ["do"] = "leave" });

        public void ConfirmShield() { }

        public void HideHands() { }

        public int BotDelayMs(bool fast) => 0;

        public System.Threading.Tasks.Task ThinkAhead() => System.Threading.Tasks.Task.CompletedTask;

        public void PlayBotTurn() { }

        public void Dispose()
        {
            _events.Clear();
            Changed = null;
        }

        /// <summary>A push from the server. After a lost connection it carries no events: the snapshot alone is shown.</summary>
        internal void Take(JsonObject push)
        {
            _sending = false;
            State = GameCodec.DecodeState(push.Object("state"));
            Players = push.Objects("players").Select(p => new RoomSeat(p)).ToArray();
            Seats = Players.Select(p => p.IsBot ? SeatConfig.Computer(p.Name, BotLevel.Hard) : SeatConfig.Human(p.Name)).ToArray();
            Deadline = Clock() + push.Number("msLeft") / 1000.0;
            TurnSeconds = push.Int("turnSeconds", 30);
            if (push.Has("coinChange")) CoinChange = push.Number("coinChange");
            if (push.Flag("resync")) _events.Clear();
            foreach (JsonObject e in push.Objects("events")) _events.Enqueue(GameCodec.DecodeEvent(e));
            CheckShuffle(push.Object("proof"));
            Changed?.Invoke();
        }

        private void CheckShuffle(JsonObject proof)
        {
            if (proof == null) return;
            if (_promisedDeal != proof.Int("deal"))
            {
                // Seeing the deck and its fingerprint for the first time together proves nothing.
                (_promisedDeal, _promised) = (proof.Int("deal"), proof.Has("deck") ? null : proof.Text("fingerprint"));
                _mine.Clear();
            }
            _mine.UnionWith(State.Hand);
            if (proof.Has("deck"))
                Shuffle = ShuffleProof.Check(_promised, proof.Text("secret"), GameCodec.Cards(proof.Texts("deck")), State.Settings, State.Bidder, State.Seat, _mine);
        }

        /// <summary>The server refused or the connection broke: the player may act again.</summary>
        internal void Unlock() => _sending = false;

        public static double Clock() => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

        private MoveError Send(MatchCommand command)
        {
            _sending = true;
            _send(new JsonObject { ["do"] = "act", ["match"] = Id, ["deal"] = State.DealNumber, ["plays"] = State.PlayCount, ["command"] = command.ToString() });
            return MoveError.None;
        }
    }
}
