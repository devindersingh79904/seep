using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Logging;
using Seep.Core.Table;

namespace Seep.Core.Engine
{
    public enum MatchPhase { Bidding, FirstTurn, Turn, DealScored, Over }

    /// <summary>
    /// One match as a deterministic state machine (game-rules.md section 3). A command is resolved completely before its
    /// events are raised, and a refused command changes nothing.
    /// </summary>
    public sealed class MatchEngine
    {
        public const int PlaysPerDeal = 48;
        public const int CardPointsPerDeal = 100;
        public const int WinningLead = 100;
        public const int MinimumScore = 9;
        public const int SeepBonus = 50;
        public const int FirstPlaySeepBonus = 25;
        private const int FirstCards = 4;
        private const int HandSize = 12;
        private const int MaxRedeals = 1000;
        private const int NoSide = -1;

        private readonly IScoreLogger _log;
        private readonly DeckSource _decks;
        private readonly List<GameEvent> _pending = new List<GameEvent>();
        private readonly List<DealScore> _deals = new List<DealScore>();
        private readonly List<PlayedTurn> _turns = new List<PlayedTurn>();
        private readonly List<Card>[] _hands;
        private readonly List<Card>[] _reserves;
        private readonly List<Card>[] _captured = { new List<Card>(), new List<Card>() };
        private readonly int[] _bonus = new int[2];
        private readonly int[] _seeps = new int[2];
        private IReadOnlyList<Card> _undealt = Array.Empty<Card>();
        private IReadOnlyList<Card> _faceDown = Array.Empty<Card>();
        private int _lastCapture;
        private bool _busy;

        /// <summary>Deals at once. Read <see cref="TakeOpeningEvents"/> for what happened before anyone could listen.</summary>
        public MatchEngine(MatchSettings settings, DeckSource decks, IScoreLogger log = null)
        {
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _decks = decks ?? throw new ArgumentNullException(nameof(decks));
            _log = log;
            _hands = Enumerable.Range(0, settings.Players).Select(_ => new List<Card>()).ToArray();
            _reserves = Enumerable.Range(0, settings.Players).Select(_ => new List<Card>()).ToArray();
            Dealer = settings.Dealer;
            _log?.Write(LogLevel.INFO, $"match started players={settings.Players} mode={settings.Mode} houses={settings.Houses} underNine={settings.UnderNineLoses} dealer={Dealer}");
            StartDeal();
        }

        public event Action<GameEvent> EventRaised;

        public MatchSettings Settings { get; }
        public MatchPhase Phase { get; private set; }
        public int DealNumber { get; private set; }
        public int Dealer { get; private set; }
        public int Bidder { get; private set; }

        /// <summary>0 until the bid is made.</summary>
        public int Bid { get; private set; }

        public int CurrentSeat { get; private set; }

        /// <summary>Cards played in this deal, 0 to 48.</summary>
        public int PlayCount => _turns.Count;

        public TableState Table { get; private set; } = TableState.Empty;

        /// <summary>The four table cards as they were opened; empty before the bid.</summary>
        public IReadOnlyList<Card> OpenedCards { get; private set; } = Array.Empty<Card>();

        /// <summary>Everything played in this deal, in order.</summary>
        public IReadOnlyList<PlayedTurn> Turns => _turns;

        public IReadOnlyList<DealScore> Deals => _deals;

        /// <summary>Positive for side 0, negative for side 1.</summary>
        public int Lead => _deals.Count == 0 ? 0 : _deals[_deals.Count - 1].Lead;

        public MatchResult Result { get; private set; }
        public bool IsOver => Phase == MatchPhase.Over;

        /// <summary>Who deals the next match if the same players go on. Valid once the match is over.</summary>
        public int NextMatchDealer { get; private set; }

        public IReadOnlyList<Card> HandOf(int seat) => _hands[seat];

        public int SecondHandCount(int seat) => _reserves[seat].Count;

        /// <summary>Card points plus seep bonuses so far in this deal.</summary>
        public int PointsOf(int side) => CardPoints(side) + _bonus[side];

        public int SeepsOf(int side) => _seeps[side];

        /// <summary>What the rules need to judge the current player's moves.</summary>
        public TurnContext Turn => new TurnContext(_hands[CurrentSeat], Table, CurrentSeat, Settings.PartnerOf(CurrentSeat), Settings.HouseLimit,
            Phase == MatchPhase.FirstTurn ? Bid : 0);

        public bool IsPlaying => Phase == MatchPhase.FirstTurn || Phase == MatchPhase.Turn;

        public IReadOnlyList<Move> LegalMoves() => IsPlaying ? MoveRules.Legal(Turn) : (IReadOnlyList<Move>)Array.Empty<Move>();

        public IReadOnlyList<int> LegalBids() => Phase == MatchPhase.Bidding ? Bids(_hands[CurrentSeat]) : Array.Empty<int>();

        internal static int[] Bids(IEnumerable<Card> hand) => hand.Select(c => c.Value).Where(House.IsValidValue).Distinct().OrderBy(v => v).ToArray();

        /// <summary>Events of the first deal, which happened inside the constructor.</summary>
        public IReadOnlyList<GameEvent> TakeOpeningEvents()
        {
            GameEvent[] events = _pending.ToArray();
            _pending.Clear();
            return events;
        }

        public MoveError ValidateBid(int seat, int value)
        {
            if (_busy) return MoveError.Busy;
            if (Phase != MatchPhase.Bidding) return MoveError.WrongPhase;
            if (seat != CurrentSeat) return MoveError.NotYourTurn;
            return LegalBids().Contains(value) ? MoveError.None : MoveError.BidNotAllowed;
        }

        public MoveError MakeBid(int seat, int value)
        {
            MoveError error = ValidateBid(seat, value);
            if (error != MoveError.None) return error;
            Bid = value;
            OpenedCards = _faceDown;
            Table = TableState.Open(_faceDown);
            _faceDown = Array.Empty<Card>();
            Phase = MatchPhase.FirstTurn;
            _log?.Write(LogLevel.DEBUG, $"seat {seat} bid {value}");
            Queue(GameEventKind.BidMade, seat, OpenedCards, value: value);
            Finish();
            return MoveError.None;
        }

        public MoveError ValidatePlay(int seat, Move move)
        {
            if (_busy) return MoveError.Busy;
            if (!IsPlaying) return MoveError.WrongPhase;
            if (seat != CurrentSeat) return MoveError.NotYourTurn;
            return MoveRules.Validate(Turn, move ?? throw new ArgumentNullException(nameof(move)));
        }

        public MoveError Play(int seat, Move move)
        {
            MoveError error = ValidatePlay(seat, move);
            if (error != MoveError.None) return error;

            int side = MatchSettings.SideOf(seat);
            IReadOnlyList<Card> taken = Table.TakenBy(move);
            _hands[seat].Remove(move.Card);
            _turns.Add(new PlayedTurn(seat, move));
            _log?.Write(LogLevel.DEBUG, $"play {PlayCount} seat {seat} {move}");
            Queue(GameEventKind.CardPlayed, seat, new[] { move.Card }, move);
            Table = Table.Apply(move, seat, Settings.PartnerOf(seat));
            if (move.Kind == MoveKind.Capture)
            {
                _captured[side].Add(move.Card);
                _captured[side].AddRange(taken);
                _lastCapture = side;
            }
            Queue(EventFor(move.Kind), seat, taken, move, move.HouseValue);

            if (move.Kind == MoveKind.Capture && Table.IsEmpty)
            {
                int bonus = PlayCount == 1 ? FirstPlaySeepBonus : PlayCount == PlaysPerDeal ? 0 : SeepBonus;
                _bonus[side] += bonus;
                _seeps[side]++;
                Queue(GameEventKind.Seep, seat, taken, move, bonus);
            }

            if (PlayCount == PlaysPerDeal) EndDeal(side);
            else
            {
                if (Phase == MatchPhase.FirstTurn) DealRest();
                else if (_hands.All(h => h.Count == 0)) DealSecondHands();
                Phase = MatchPhase.Turn;
                CurrentSeat = Settings.Next(seat);
                Queue(GameEventKind.TurnChanged, CurrentSeat);
            }
            Finish();
            return MoveError.None;
        }

        /// <summary>Baazi only: goes on after a deal was scored.</summary>
        public MoveError NextDeal()
        {
            if (_busy) return MoveError.Busy;
            if (Phase != MatchPhase.DealScored) return MoveError.WrongPhase;
            Dealer = DealerAfter(Lead);
            StartDeal();
            Finish();
            return MoveError.None;
        }

        /// <summary>The side of this seat gives up the match.</summary>
        public MoveError Concede(int seat)
        {
            if (_busy) return MoveError.Busy;
            if (IsOver) return MoveError.WrongPhase;
            int winner = 1 - MatchSettings.SideOf(seat);
            NextMatchDealer = DealerAfter(winner == 0 ? 1 : -1);
            End(winner, EndReason.Conceded);
            Finish();
            return MoveError.None;
        }

        /// <summary>The first broken rule of game-rules.md section 11, or null. Checked after every command.</summary>
        internal string FindFault()
        {
            var all = _undealt.Concat(_faceDown).Concat(Table.Cards).Concat(_hands.SelectMany(h => h)).Concat(_reserves.SelectMany(r => r)).Concat(_captured.SelectMany(c => c)).ToList();
            if (!Deck.IsComplete(all)) return "cards are missing or doubled: " + all.Count;
            if (Table.Houses.Count > Settings.HouseLimit) return "too many houses";
            for (int i = 0; i < Table.Houses.Count; i++)
            {
                House house = Table.Houses[i];
                if (!House.IsValidValue(house.Value) || (i > 0 && Table.Houses[i - 1].Value == house.Value)) return "bad house value " + house.Value;
                if (house.Sets.Any(s => s.Sum(c => c.Value) != house.Value)) return "a set does not add up in house " + house.Value;
                if (Table.Loose.Any(c => c.Value == house.Value)) return "a loose card has the value of house " + house.Value;
                if (house.Owners.Count < 1 || house.Owners.Count > 2 || house.Owners.Select(MatchSettings.SideOf).Distinct().Count() != house.Owners.Count) return "bad owners of house " + house.Value;
                if (IsPlaying && house.Owners.Any(o => _hands[o].All(c => c.Value != house.Value))) return "an owner cannot pick up house " + house.Value;
            }
            if (IsPlaying && LegalMoves().Count == 0) return "no legal move";
            if (Phase == MatchPhase.DealScored && !Table.IsEmpty) return "cards left on the table";
            return null;
        }

        private int CardPoints(int side) => _captured[side].Sum(c => c.Points);

        private void StartDeal()
        {
            Phase = MatchPhase.Bidding;
            DealNumber++;
            Bid = 0;
            Bidder = CurrentSeat = Settings.Next(Dealer);
            OpenedCards = Array.Empty<Card>();
            Table = TableState.Empty;
            _turns.Clear();
            _lastCapture = NoSide;
            for (int side = 0; side < 2; side++)
            {
                _captured[side].Clear();
                _bonus[side] = _seeps[side] = 0;
            }

            for (int attempt = 0; attempt < MaxRedeals; attempt++)
            {
                IReadOnlyList<Card> deck = _decks.Next();
                _hands[Bidder].Clear();
                _hands[Bidder].AddRange(deck.Take(FirstCards));
                _faceDown = deck.Skip(FirstCards).Take(FirstCards).ToArray();
                _undealt = deck.Skip(2 * FirstCards).ToArray();
                Queue(GameEventKind.DealStarted, Bidder);
                if (Bids(_hands[Bidder]).Length > 0) return;
                Queue(GameEventKind.Redeal, Bidder, _hands[Bidder].ToArray());
            }
            throw new InvalidOperationException("no deal allowed a bid: the random source is broken");
        }

        /// <summary>After the first turn: 12 cards for everyone, counting the bidder's played card. Two players also get a face-down second hand.</summary>
        private void DealRest()
        {
            int next = 0;
            void Give(List<Card> hand, int count)
            {
                hand.AddRange(_undealt.Skip(next).Take(count));
                next += count;
            }
            for (int i = 0; i < Settings.Players; i++) Give(_hands[(Bidder + i) % Settings.Players], i == 0 ? HandSize - FirstCards : HandSize);
            if (Settings.Players == 2)
                for (int i = 0; i < 2; i++) Give(_reserves[(Bidder + i) % 2], HandSize);
            _undealt = Array.Empty<Card>();
            Queue(GameEventKind.CardsDealt, Bidder);
        }

        /// <summary>Every card of a deck that a seat is dealt during the deal, in the same order as above.</summary>
        internal static IEnumerable<Card> DealtTo(IReadOnlyList<Card> deck, int players, int bidder, int seat)
        {
            int place = (seat - bidder + players) % players;
            IEnumerable<Card> rest = deck.Skip(2 * FirstCards);
            IEnumerable<Card> hand = place == 0 ? deck.Take(FirstCards).Concat(rest.Take(HandSize - FirstCards)) : rest.Skip(place * HandSize - FirstCards).Take(HandSize);
            return players == 4 ? hand : hand.Concat(rest.Skip((2 + place) * HandSize - FirstCards).Take(HandSize));
        }

        private void DealSecondHands()
        {
            for (int i = 0; i < Settings.Players; i++)
            {
                _hands[i].AddRange(_reserves[i]);
                _reserves[i].Clear();
            }
            Queue(GameEventKind.CardsDealt, Bidder, value: 2);
        }

        private void EndDeal(int lastSide)
        {
            if (!Table.IsEmpty)
            {
                int side = _lastCapture == NoSide ? lastSide : _lastCapture;
                Card[] left = Table.Cards.ToArray();
                _captured[side].AddRange(left);
                Table = TableState.Empty;
                Queue(GameEventKind.Leftovers, side, left);
            }

            var score = new DealScore(DealNumber, new[] { CardPoints(0), CardPoints(1) }, _bonus.ToArray(), _seeps.ToArray(), Lead);
            _deals.Add(score);
            if (score.CardPoints.Sum() != CardPointsPerDeal) _log?.Write(LogLevel.ERROR, $"deal {DealNumber} has {score.CardPoints.Sum()} card points instead of {CardPointsPerDeal}");
            _log?.Write(LogLevel.INFO, $"deal {DealNumber} scored cards={score.CardPoints[0]}-{score.CardPoints[1]} bonus={score.Bonus[0]}-{score.Bonus[1]} lead={score.Lead}");
            Phase = MatchPhase.DealScored;
            Queue(GameEventKind.DealScored, CurrentSeat, value: score.Difference);

            if (Settings.Mode == MatchMode.Normal)
            {
                NextMatchDealer = DealerAfter(score.Difference);
                End(Ahead(score.Difference), EndReason.Score);
                return;
            }
            int below = !Settings.UnderNineLoses ? NoSide : score.Total(0) < MinimumScore ? 0 : score.Total(1) < MinimumScore ? 1 : NoSide;
            if (below == NoSide && Math.Abs(score.Lead) < WinningLead) return;
            int winner = below == NoSide ? Ahead(score.Lead) : 1 - below;
            int dealer = DealerAfter(winner == 0 ? 1 : -1);
            int partner = Settings.PartnerOf(dealer);
            NextMatchDealer = partner < 0 ? dealer : partner;
            End(winner, below == NoSide ? EndReason.Lead : EndReason.UnderNine);
        }

        private void End(int winner, EndReason reason)
        {
            Result = new MatchResult(winner, reason, _deals.ToArray());
            Phase = MatchPhase.Over;
            _log?.Write(LogLevel.INFO, $"match over winner={(winner == MatchResult.Draw ? "draw" : "side " + winner)} reason={reason} deals={_deals.Count}");
            Queue(GameEventKind.MatchOver, CurrentSeat, value: winner);
        }

        private static int Ahead(int difference) => difference > 0 ? 0 : difference < 0 ? 1 : MatchResult.Draw;

        /// <summary>The dealer always comes from the side that is behind; when level the same dealer goes on.</summary>
        private int DealerAfter(int difference) => Ahead(difference) == MatchSettings.SideOf(Dealer) ? Settings.Next(Dealer) : Dealer;

        private static GameEventKind EventFor(MoveKind kind) => kind switch
        {
            MoveKind.Capture => GameEventKind.Captured,
            MoveKind.Build => GameEventKind.HouseBuilt,
            MoveKind.Raise => GameEventKind.HouseRaised,
            MoveKind.Cement => GameEventKind.HouseCemented,
            MoveKind.Add => GameEventKind.HouseAdded,
            _ => GameEventKind.Thrown,
        };

        private void Queue(GameEventKind kind, int seat, IReadOnlyList<Card> cards = null, Move move = null, int value = 0) =>
            _pending.Add(new GameEvent(kind, seat, Table, _hands.Select(h => h.Count).ToArray(), new[] { PointsOf(0), PointsOf(1) }, cards, move, value));

        private void Finish()
        {
            string fault = FindFault();
            if (fault != null) _log?.Write(LogLevel.FATAL, fault);
            IReadOnlyList<GameEvent> events = TakeOpeningEvents();
            _busy = true;
            try
            {
                foreach (GameEvent e in events) EventRaised?.Invoke(e);
            }
            finally
            {
                _busy = false;
            }
        }
    }
}
