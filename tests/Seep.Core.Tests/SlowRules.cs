using Seep.Core.Cards;
using Seep.Core.Table;

namespace Seep.Core.Tests
{
    /// <summary>The rules of a turn written a second time, simply and slowly, sharing no code with MoveRules.</summary>
    internal static class SlowRules
    {
        public static bool IsLegal(TurnContext t, Move m)
        {
            List<Card> left = t.Table.Loose.Where(c => !m.Loose.Contains(c)).ToList();
            List<int> looseValues = m.Loose.Select(c => c.Value).ToList();
            List<int> handAfter = t.Hand.Where(c => c != m.Card).Select(c => c.Value).ToList();
            int v = m.Card.Value;
            House HouseAt(int value) => t.Table.Houses.SingleOrDefault(h => h.Value == value);

            if (m.Kind == MoveKind.Throw) return (t.MustUseBid == 0 || v == t.MustUseBid) && HouseAt(v) == null && !HasGroup(left, v);
            if (m.Kind == MoveKind.Capture)
                return (t.MustUseBid == 0 || v == t.MustUseBid) && (HouseAt(v) != null || m.Loose.Count > 0) && Splits(looseValues, v) && !HasGroup(left, v);

            int h = m.HouseValue;
            if (h < 9 || h > 13 || (t.MustUseBid != 0 && h != t.MustUseBid)) return false;
            House there = HouseAt(h);
            var others = t.Table.Houses.Where(x => x != there).ToList();
            if (m.Kind == MoveKind.Raise)
            {
                House from = HouseAt(m.RaisedFrom);
                if (from.Sets.Count > 1 || from.Owners.Contains(t.Seat) || from.Value + v != h || !Splits(looseValues, h)) return false;
                others.Remove(from);
            }
            else
            {
                if (m.Kind == MoveKind.Build && (there != null || m.Loose.Count == 0 || t.Table.Houses.Count >= t.HouseLimit)) return false;
                if (m.Kind == MoveKind.Cement && there?.Sets.Count != 1) return false;
                if (m.Kind == MoveKind.Add && !(there?.Sets.Count > 1)) return false;
                if (!Splits(looseValues.Append(v).ToList(), h)) return false;
            }
            if (HasGroup(left, h)) return false;
            bool partnersHouse = there != null && !there.Owners.Contains(t.Seat) && there.Owners.Contains(t.Partner);
            if (!partnersHouse && !handAfter.Contains(h)) return false;
            return others.Where(x => x.Owners.Contains(t.Seat)).All(x => handAfter.Contains(x.Value));
        }

        private static bool HasGroup(List<Card> cards, int total)
        {
            for (int mask = 1; mask < 1 << cards.Count; mask++)
                if (cards.Where((_, i) => (mask & (1 << i)) != 0).Sum(c => c.Value) == total) return true;
            return false;
        }

        private static bool Splits(List<int> values, int total)
        {
            if (values.Count == 0) return true;
            for (int mask = 1; mask < 1 << values.Count; mask += 2)
                if (values.Where((_, i) => (mask & (1 << i)) != 0).Sum() == total && Splits(values.Where((_, i) => (mask & (1 << i)) == 0).ToList(), total)) return true;
            return false;
        }
    }
}
