using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;

namespace Seep.Core.Table
{
    /// <summary>What decides whether a move is legal: public facts and the player's own hand, nothing else.</summary>
    public sealed class TurnContext
    {
        public TurnContext(IReadOnlyList<Card> hand, TableState table, int seat, int partner = -1, int houseLimit = int.MaxValue, int mustUseBid = 0)
        {
            Hand = hand;
            Table = table;
            Seat = seat;
            Partner = partner;
            HouseLimit = houseLimit;
            MustUseBid = mustUseBid;
        }

        public IReadOnlyList<Card> Hand { get; }
        public TableState Table { get; }
        public int Seat { get; }

        /// <summary>The partner's seat, or -1.</summary>
        public int Partner { get; }

        public int HouseLimit { get; }

        /// <summary>The bid on the bidder's first turn, otherwise 0.</summary>
        public int MustUseBid { get; }
    }

    /// <summary>A move whose cards fit together, and the rule that forbids it.</summary>
    public readonly struct BlockedMove
    {
        public BlockedMove(Move move, MoveError reason)
        {
            Move = move;
            Reason = reason;
        }

        public Move Move { get; }
        public MoveError Reason { get; }
    }

    /// <summary>The rules of a turn (game-rules.md sections 5 and 6). Screens and bots only use this.</summary>
    public static class MoveRules
    {
        public static List<Move> Legal(TurnContext turn) => turn.Hand.SelectMany(card => Legal(turn, card)).ToList();

        public static List<Move> Legal(TurnContext turn, Card card) =>
            Candidates(turn.Table, card).Where(m => Check(turn, m) == MoveError.None).ToList();

        /// <summary>Moves that would fit but are forbidden, for explaining them to the player.</summary>
        public static List<BlockedMove> Blocked(TurnContext turn, Card card) =>
            Candidates(turn.Table, card).Select(m => new BlockedMove(m, Check(turn, m))).Where(b => b.Reason != MoveError.None).ToList();

        /// <summary>Why <paramref name="card"/> has no legal move with this house, or None when it has one.</summary>
        public static MoveError WhyNot(TurnContext turn, Card card, House house)
        {
            bool Uses(Move m) => m.RaisedFrom == house.Value || m.HouseValue == house.Value || (m.Kind == MoveKind.Capture && card.Value == house.Value);
            if (Legal(turn, card).Any(Uses)) return MoveError.None;
            List<BlockedMove> blocked = Blocked(turn, card).Where(b => Uses(b.Move)).ToList();
            return blocked.Count > 0 ? blocked[0].Reason : MoveError.WrongTotal;
        }

        /// <summary>
        /// Why <paramref name="card"/> has no legal move with this loose card, and the house value the reason is about (0 when none).
        /// None when it has one. WrongTotal when the two fit no move at all.
        /// </summary>
        public static (MoveError Reason, int HouseValue) WhyNot(TurnContext turn, Card card, Card loose)
        {
            if (Legal(turn, card).Any(m => m.Loose.Contains(loose))) return (MoveError.None, 0);
            // The move with the fewest other cards is the one the player most likely means.
            List<BlockedMove> blocked = Blocked(turn, card).Where(b => b.Move.Loose.Contains(loose)).OrderBy(b => b.Move.Loose.Count).ToList();
            return blocked.Count > 0 ? (blocked[0].Reason, blocked[0].Move.HouseValue) : (MoveError.WrongTotal, 0);
        }

        /// <summary>None when the move is legal. Changes nothing.</summary>
        public static MoveError Validate(TurnContext turn, Move move)
        {
            TableState table = turn.Table;
            int value = move.Card.Value;
            if (!turn.Hand.Contains(move.Card)) return MoveError.CardNotInHand;
            if (move.Loose.Any(c => !table.Loose.Contains(c)) || move.Loose.Distinct().Count() != move.Loose.Count) return MoveError.CardNotOnTable;

            if (!move.IsHouseMove)
            {
                MoveError bid = CheckBid(turn, move);
                if (bid != MoveError.None) return bid;
                bool capturesSomething = table.HouseOf(value) != null || Sums.Groups(table.Loose, value).Count > 0;
                if (move.Kind == MoveKind.Throw) return move.Loose.Count > 0 ? MoveError.WrongTotal : capturesSomething ? MoveError.MustPickUp : MoveError.None;
                if (!capturesSomething || Sums.Split(move.Loose, value, value) == null) return MoveError.WrongTotal;
                return LeavesGroup(table, move, value) ? MoveError.LeftBehind : MoveError.None;
            }

            if (!House.IsValidValue(move.HouseValue)) return MoveError.HouseValue;
            House target = table.HouseOf(move.HouseValue);
            if (move.Kind == MoveKind.Raise)
            {
                if (table.HouseOf(move.RaisedFrom) == null) return MoveError.NoSuchHouse;
                if (move.RaisedFrom + value != move.HouseValue || Sums.Split(move.Loose, move.HouseValue, move.HouseValue) == null) return MoveError.WrongTotal;
            }
            else
            {
                MoveKind expected = target == null ? MoveKind.Build : target.IsPakka ? MoveKind.Add : MoveKind.Cement;
                if (move.Kind != expected || move.RaisedFrom != 0) return MoveError.NoSuchHouse;
                if (value > move.HouseValue || Sums.Split(move.Loose, move.HouseValue - value, move.HouseValue) == null) return MoveError.WrongTotal;
                if (target == null && move.Loose.Count == 0) return MoveError.WrongTotal;
            }
            MoveError error = Check(turn, move);
            return error != MoveError.None ? error : LeavesGroup(table, move, move.HouseValue) ? MoveError.LeftBehind : MoveError.None;
        }

        private static bool LeavesGroup(TableState table, Move move, int total) =>
            Sums.Groups(table.Loose.Where(c => !move.Loose.Contains(c)).ToArray(), total).Count > 0;

        /// <summary>Every move whose cards add up and that leaves no group behind. Ownership and limits are not checked yet.</summary>
        private static IEnumerable<Move> Candidates(TableState table, Card card)
        {
            IReadOnlyList<Card> loose = table.Loose;
            int value = card.Value;
            HashSet<ulong> picks = Sums.CompletePicks(loose, value);
            if (table.HouseOf(value) == null && picks.Contains(0)) yield return Move.Throw(card);
            else foreach (ulong pick in picks) yield return Move.Of(MoveKind.Capture, card, Sums.Pick(loose, pick), 0, 0);

            for (int total = System.Math.Max(House.MinValue, value); total <= House.MaxValue; total++)
            {
                House existing = table.HouseOf(total);
                MoveKind kind = existing == null ? MoveKind.Build : existing.IsPakka ? MoveKind.Add : MoveKind.Cement;
                foreach (ulong used in WithPlayedCard(loose, total - value, total))
                    if (used != 0 || existing != null) yield return Move.Of(kind, card, Sums.Pick(loose, used), total, 0);
            }

            foreach (House house in table.Houses)
            {
                int total = house.Value + value;
                if (total > House.MaxValue) continue;
                foreach (ulong pick in Sums.CompletePicks(loose, total)) yield return Move.Of(MoveKind.Raise, card, Sums.Pick(loose, pick), total, house.Value);
            }
        }

        /// <summary>Cards that join the played card to reach the house value, plus every further complete group.</summary>
        private static HashSet<ulong> WithPlayedCard(IReadOnlyList<Card> loose, int missing, int total)
        {
            var results = new HashSet<ulong>();
            foreach (ulong start in missing == 0 ? new List<ulong> { 0 } : Sums.Groups(loose, missing))
                foreach (ulong rest in Sums.CompletePicks(loose, total, ~start)) results.Add(start | rest);
            return results;
        }

        private static MoveError CheckBid(TurnContext turn, Move move) =>
            turn.MustUseBid != 0 && (move.IsHouseMove ? move.HouseValue : move.Card.Value) != turn.MustUseBid ? MoveError.MustUseBid : MoveError.None;

        /// <summary>The bid, house limit, raising and kept-card rules for a move whose cards add up.</summary>
        private static MoveError Check(TurnContext turn, Move move)
        {
            MoveError bid = CheckBid(turn, move);
            // A capture or throw never breaks the kept-card rule: the card kept for a house always picks it up.
            if (bid != MoveError.None || !move.IsHouseMove) return bid;
            if (move.Kind == MoveKind.Raise)
            {
                House source = turn.Table.HouseOf(move.RaisedFrom);
                if (source.IsPakka) return MoveError.PakkaHouse;
                if (source.IsOwnedBy(turn.Seat)) return MoveError.OwnHouse;
            }
            if (move.Kind == MoveKind.Build && turn.Table.Houses.Count >= turn.HouseLimit) return MoveError.HouseLimit;

            foreach (House house in turn.Table.Apply(move, turn.Seat, turn.Partner).Houses.Where(h => h.IsOwnedBy(turn.Seat)))
            {
                if (turn.Hand.Any(c => c.Value == house.Value && c != move.Card)) continue;
                bool ownedBefore = turn.Table.HouseOf(house.Value)?.IsOwnedBy(turn.Seat) == true;
                return ownedBefore ? MoveError.KeepCard : MoveError.NeedCard;
            }
            return MoveError.None;
        }
    }
}
