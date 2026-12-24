using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Table;

namespace Seep.Core.Session
{
    /// <summary>
    /// Everything one seat may see of a match: the public table and that seat's own hand. The server sends exactly this, and a
    /// screen draws exactly this, so a hidden card cannot reach either.
    /// </summary>
    public sealed class TableSnapshot
    {
        public const int NoSeat = -1;

        public MatchSettings Settings { get; internal set; }

        /// <summary>Whose hand is included, or <see cref="NoSeat"/>.</summary>
        public int Seat { get; internal set; }

        public MatchPhase Phase { get; internal set; }
        public int DealNumber { get; internal set; }
        public int Dealer { get; internal set; }
        public int Bidder { get; internal set; }
        public int Bid { get; internal set; }
        public int CurrentSeat { get; internal set; }
        public int PlayCount { get; internal set; }
        public TableState Table { get; internal set; }
        public IReadOnlyList<Card> Hand { get; internal set; }
        public IReadOnlyList<int> HandCounts { get; internal set; }
        public IReadOnlyList<int> SecondHandCounts { get; internal set; }
        public IReadOnlyList<int> Points { get; internal set; }
        public IReadOnlyList<int> Seeps { get; internal set; }
        public IReadOnlyList<DealScore> Deals { get; internal set; }

        /// <summary>Null until the match is over.</summary>
        public MatchResult Result { get; internal set; }

        public int Lead => Deals.Count == 0 ? 0 : Deals[Deals.Count - 1].Lead;
        public bool IsOver => Phase == MatchPhase.Over;
        public bool IsMyTurn => Seat != NoSeat && Seat == CurrentSeat && (Phase == MatchPhase.Bidding || IsPlaying);
        public bool IsPlaying => Phase == MatchPhase.FirstTurn || Phase == MatchPhase.Turn;

        /// <summary>The turn as the rules see it. Only meaningful for the viewing seat.</summary>
        public TurnContext Turn => new TurnContext(Hand, Table, Seat, Settings.PartnerOf(Seat), Settings.HouseLimit, Phase == MatchPhase.FirstTurn ? Bid : 0);

        public IReadOnlyList<int> LegalBids => IsMyTurn && Phase == MatchPhase.Bidding ? MatchEngine.Bids(Hand) : Array.Empty<int>();

        public static TableSnapshot For(MatchEngine e, int seat)
        {
            int[] seats = Enumerable.Range(0, e.Settings.Players).ToArray();
            return new TableSnapshot
            {
                Settings = e.Settings,
                Seat = seat,
                Phase = e.Phase,
                DealNumber = e.DealNumber,
                Dealer = e.Dealer,
                Bidder = e.Bidder,
                Bid = e.Bid,
                CurrentSeat = e.CurrentSeat,
                PlayCount = e.PlayCount,
                Table = e.Table,
                Hand = seat == NoSeat ? Array.Empty<Card>() : e.HandOf(seat).ToArray(),
                HandCounts = seats.Select(s => e.HandOf(s).Count).ToArray(),
                SecondHandCounts = seats.Select(e.SecondHandCount).ToArray(),
                Points = new[] { e.PointsOf(0), e.PointsOf(1) },
                Seeps = new[] { e.SeepsOf(0), e.SeepsOf(1) },
                Deals = e.Deals.ToArray(),
                Result = e.Result,
            };
        }
    }

    /// <summary>A match on the table screen: played on this phone, or on the server.</summary>
    public interface IGame : IDisposable
    {
        SessionPhase Phase { get; }
        TableSnapshot State { get; }
        IReadOnlyList<SeatConfig> Seats { get; }
        bool HasStarted { get; }
        bool IsPassAndPlay { get; }

        /// <summary>The seat whose cards may be drawn face up, or -1 while every hand must stay hidden.</summary>
        int VisibleSeat { get; }

        /// <summary>The seat drawn at the bottom when nobody's hand is visible.</summary>
        int HomeSeat { get; }

        bool TryNextEvent(out GameEvent e);
        void ConfirmShield();
        void HideHands();
        MoveError MakeBid(int value);
        MoveError Play(Move move);
        MoveError NextDeal();
        int BotDelayMs(bool fast);
        System.Threading.Tasks.Task ThinkAhead();
        void PlayBotTurn();
        void Concede();
    }
}
