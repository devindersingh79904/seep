using System;

namespace Seep.Core.Engine
{
    public enum MatchMode { Normal, Baazi }

    public enum HouseRule { Multiple, FixTwo }

    /// <summary>The options of one match (game-rules.md section 1) and who deals first.</summary>
    public sealed class MatchSettings
    {
        private const int FixedHouses = 2;

        public MatchSettings(int players, MatchMode mode = MatchMode.Baazi, HouseRule houses = HouseRule.Multiple, bool underNineLoses = true, int dealer = 0)
        {
            if (players != 2 && players != 4) throw new ArgumentOutOfRangeException(nameof(players), players, "Seep is played by 2 or 4 players");
            if (dealer < 0 || dealer >= players) throw new ArgumentOutOfRangeException(nameof(dealer));
            Players = players;
            Mode = mode;
            Houses = houses;
            UnderNineLoses = underNineLoses;
            Dealer = dealer;
        }

        public int Players { get; }
        public MatchMode Mode { get; }
        public HouseRule Houses { get; }

        /// <summary>Baazi only: a side below 9 points in a deal loses at once.</summary>
        public bool UnderNineLoses { get; }

        public int Dealer { get; }

        public int HouseLimit => Houses == HouseRule.FixTwo ? FixedHouses : int.MaxValue;

        /// <summary>Anticlockwise: the player on the right.</summary>
        public int Next(int seat) => (seat + 1) % Players;

        /// <summary>The seat opposite, or -1 with two players.</summary>
        public int PartnerOf(int seat) => Players == 4 ? (seat + 2) % 4 : -1;

        /// <summary>Side 0 or 1. Opposite seats share a side.</summary>
        public static int SideOf(int seat) => seat % 2;

        public MatchSettings WithDealer(int dealer) => new MatchSettings(Players, Mode, Houses, UnderNineLoses, dealer);
    }
}
