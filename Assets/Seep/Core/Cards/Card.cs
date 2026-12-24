using System;

namespace Seep.Core.Cards
{
    /// <summary>The order is also the display order of a sorted hand.</summary>
    public enum Suit { Spades, Hearts, Diamonds, Clubs }

    /// <summary>Each rank's number is its capture value.</summary>
    public enum Rank { Ace = 1, Two, Three, Four, Five, Six, Seven, Eight, Nine, Ten, Jack, Queen, King }

    /// <summary>An immutable playing card with its Seep value and points (game-rules.md section 2).</summary>
    public readonly struct Card : IEquatable<Card>
    {
        private const string SuitLetters = "SHDC";
        private const int TenOfDiamondsPoints = 6;

        public Card(Suit suit, Rank rank)
        {
            Suit = suit;
            Rank = rank;
        }

        public Suit Suit { get; }
        public Rank Rank { get; }

        /// <summary>Capture value, 1 to 13.</summary>
        public int Value => (int)Rank;

        public int Points =>
            Suit == Suit.Spades ? Value
            : Rank == Rank.Ace ? 1
            : Suit == Suit.Diamonds && Rank == Rank.Ten ? TenOfDiamondsPoints : 0;

        /// <summary>Short rank for a capture value: A, 2-10, J, Q, K.</summary>
        public static string RankText(int value) => value switch
        {
            1 => "A",
            11 => "J",
            12 => "Q",
            13 => "K",
            _ => value.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

        public string RankLabel => RankText(Value);

        /// <summary>Stable text form used in saves and logs, such as "10D" or "KS".</summary>
        public override string ToString() => RankLabel + SuitLetters[(int)Suit];

        public static bool TryParse(string text, out Card card)
        {
            card = default;
            if (string.IsNullOrEmpty(text) || text.Length < 2) return false;
            int suit = SuitLetters.IndexOf(text[text.Length - 1]);
            string rank = text.Substring(0, text.Length - 1);
            for (int value = 1; suit >= 0 && value <= 13; value++)
            {
                if (RankText(value) != rank) continue;
                card = new Card((Suit)suit, (Rank)value);
                return true;
            }
            return false;
        }

        public bool Equals(Card other) => Suit == other.Suit && Rank == other.Rank;

        public override bool Equals(object obj) => obj is Card c && Equals(c);

        public override int GetHashCode() => (int)Suit * 13 + Value;

        public static bool operator ==(Card a, Card b) => a.Equals(b);

        public static bool operator !=(Card a, Card b) => !a.Equals(b);
    }
}
