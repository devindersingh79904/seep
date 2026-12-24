using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Seep.Core.Cards;

namespace Seep.Core.Table
{
    public enum MoveKind { Throw, Capture, Build, Raise, Cement, Add }

    /// <summary>One turn: the card played and what it is used for. Whether it is legal is decided by <see cref="MoveRules"/>.</summary>
    public sealed class Move : IEquatable<Move>
    {
        private Move(MoveKind kind, Card card, IEnumerable<Card> loose, int houseValue = 0, int raisedFrom = 0)
        {
            Kind = kind;
            Card = card;
            Loose = loose.OrderByDescending(c => c.Value).ThenBy(c => c.Suit).ToArray();
            HouseValue = houseValue;
            RaisedFrom = raisedFrom;
        }

        public MoveKind Kind { get; }
        public Card Card { get; }

        /// <summary>The loose table cards that are picked up or go into the house.</summary>
        public IReadOnlyList<Card> Loose { get; }

        /// <summary>The value of the house that results; 0 for a throw or capture.</summary>
        public int HouseValue { get; }

        /// <summary>For a raise, the house's value before.</summary>
        public int RaisedFrom { get; }

        public bool IsHouseMove => Kind >= MoveKind.Build;

        public static Move Throw(Card card) => new Move(MoveKind.Throw, card, Array.Empty<Card>());

        /// <summary>Picks up these loose cards, and the house of the card's value if there is one.</summary>
        public static Move Capture(Card card, params Card[] loose) => new Move(MoveKind.Capture, card, loose);

        public static Move Build(Card card, int value, params Card[] loose) => new Move(MoveKind.Build, card, loose, value);

        public static Move Raise(Card card, int from, params Card[] loose) => new Move(MoveKind.Raise, card, loose, from + card.Value, from);

        public static Move Cement(Card card, int value, params Card[] loose) => new Move(MoveKind.Cement, card, loose, value);

        public static Move Add(Card card, int value, params Card[] loose) => new Move(MoveKind.Add, card, loose, value);

        internal static Move Of(MoveKind kind, Card card, IEnumerable<Card> loose, int value, int from) => new Move(kind, card, loose, value, from);

        /// <summary>Text form for saves and logs, such as "Build/4H/9/0/5S".</summary>
        public override string ToString() => string.Join("/", Kind, Card, HouseValue.ToString(CultureInfo.InvariantCulture),
            RaisedFrom.ToString(CultureInfo.InvariantCulture), string.Join(",", Loose));

        public static bool TryParse(string text, out Move move)
        {
            move = null;
            string[] parts = text?.Split('/');
            if (parts == null || parts.Length != 5
                || !Enum.TryParse(parts[0], out MoveKind kind) || !Enum.IsDefined(typeof(MoveKind), kind)
                || !Card.TryParse(parts[1], out Card card)
                || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                || !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out int from)) return false;
            var loose = new List<Card>();
            foreach (string part in parts[4].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Card.TryParse(part, out Card c)) return false;
                loose.Add(c);
            }
            move = new Move(kind, card, loose, value, from);
            return true;
        }

        public bool Equals(Move other) => other != null && Kind == other.Kind && Card == other.Card && HouseValue == other.HouseValue
            && RaisedFrom == other.RaisedFrom && Loose.SequenceEqual(other.Loose);

        public override bool Equals(object obj) => Equals(obj as Move);

        public override int GetHashCode() => ((int)Kind * 31 + Card.GetHashCode()) * 31 + HouseValue + Loose.Sum(c => c.GetHashCode()) * 7;
    }
}
