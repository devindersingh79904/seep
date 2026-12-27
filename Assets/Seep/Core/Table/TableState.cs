using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;

namespace Seep.Core.Table
{
    /// <summary>The open table: loose cards and houses. Immutable; a move gives a new table.</summary>
    public sealed class TableState
    {
        public static readonly TableState Empty = new TableState(Array.Empty<Card>(), Array.Empty<House>());

        internal TableState(IEnumerable<Card> loose, IEnumerable<House> houses)
        {
            Loose = loose.ToArray();
            Houses = houses.OrderBy(h => h.Value).ToArray();
        }

        public IReadOnlyList<Card> Loose { get; }

        /// <summary>At most one per value, lowest first.</summary>
        public IReadOnlyList<House> Houses { get; }

        public bool IsEmpty => Loose.Count == 0 && Houses.Count == 0;

        public IEnumerable<Card> Cards => Loose.Concat(Houses.SelectMany(h => h.Cards));

        public static TableState Open(IEnumerable<Card> cards) => new TableState(cards, Array.Empty<House>());

        public House HouseOf(int value)
        {
            foreach (House h in Houses) if (h.Value == value) return h;
            return null;
        }

        /// <summary>The table cards a capture takes, without the played card.</summary>
        public IReadOnlyList<Card> TakenBy(Move move) => move.Kind != MoveKind.Capture ? Array.Empty<Card>()
            : move.Loose.Concat(HouseOf(move.Card.Value)?.Cards ?? Array.Empty<Card>()).ToArray();

        /// <summary>
        /// How the cards of a move belong together: for a house every set it then has, also the ones that were there before; for a
        /// capture the groups of loose cards it takes. The cards of the move must add up.
        /// </summary>
        public IReadOnlyList<IReadOnlyList<Card>> SetsAfter(Move move)
        {
            if (move.Kind == MoveKind.Throw) return Array.Empty<IReadOnlyList<Card>>();
            if (move.Kind == MoveKind.Capture) return Sums.Split(move.Loose, move.Card.Value, move.Card.Value);
            var sets = new List<IReadOnlyList<Card>>(HouseOf(move.HouseValue)?.Sets ?? Array.Empty<IReadOnlyList<Card>>());
            if (move.Kind == MoveKind.Raise)
            {
                sets.Add(HouseOf(move.RaisedFrom).Cards.Append(move.Card).ToArray());
                sets.AddRange(Sums.Split(move.Loose, move.HouseValue, move.HouseValue));
                return sets;
            }
            List<IReadOnlyList<Card>> groups = Sums.Split(move.Loose, move.HouseValue - move.Card.Value, move.HouseValue);
            sets.Add(groups[0].Append(move.Card).ToArray());
            sets.AddRange(groups.Skip(1));
            return sets;
        }

        /// <summary>The table after a move whose cards add up. <paramref name="partner"/> is -1 without a partner.</summary>
        internal TableState Apply(Move move, int seat, int partner)
        {
            IEnumerable<Card> left = Loose.Where(c => !move.Loose.Contains(c));
            if (move.Kind == MoveKind.Throw) return new TableState(Loose.Append(move.Card), Houses);
            if (move.Kind == MoveKind.Capture) return new TableState(left, Houses.Where(h => h.Value != move.Card.Value));

            House target = HouseOf(move.HouseValue);
            House source = move.Kind == MoveKind.Raise ? HouseOf(move.RaisedFrom) : null;
            IEnumerable<int> owners = target == null ? new[] { seat }
                : target.IsOwnedBy(seat) || target.IsOwnedBy(partner) ? target.Owners
                : target.Owners.Append(seat);
            return new TableState(left, Houses.Where(h => h != target && h != source).Append(new House(move.HouseValue, SetsAfter(move), owners)));
        }
    }
}
