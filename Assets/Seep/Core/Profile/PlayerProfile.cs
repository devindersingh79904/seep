using System;
using System.Linq;
using Seep.Core.Engine;

namespace Seep.Core.Profile
{
    /// <summary>Local player identity and lifetime statistics of solo games.</summary>
    public sealed class PlayerProfile
    {
        public const string DefaultName = "Player";
        public const int MaxNameLength = 16;

        private string _name = DefaultName;

        public string Name
        {
            get => _name;
            set => _name = PlayerNames.Clean(value) ?? DefaultName;
        }

        public int Avatar { get; set; }
        public int Games { get; set; }
        public int Wins { get; set; }
        public int Deals { get; set; }
        public int WinStreak { get; set; }
        public int BestStreak { get; set; }
        public int LossStreak { get; set; }
        public int WorstStreak { get; set; }
        public int Seeps { get; set; }
        public int BestDeal { get; set; }
        public int Conceded { get; set; }

        /// <summary>Share of games won, from 0 to 100.</summary>
        public double WinPercent() => Games == 0 ? 0 : 100.0 * Wins / Games;

        /// <summary>Adds a finished solo match. A draw counts as a game and leaves the streaks alone.</summary>
        public void Record(MatchResult result, int seat)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            int side = MatchSettings.SideOf(seat);
            Games++;
            Deals += result.Deals.Count;
            Seeps += result.Deals.Sum(d => d.Seeps[side]);
            BestDeal = result.Deals.Select(d => d.Total(side)).Append(BestDeal).Max();
            if (result.Winner == MatchResult.Draw) return;
            if (result.Winner == side)
            {
                Wins++;
                LossStreak = 0;
                BestStreak = Math.Max(BestStreak, ++WinStreak);
                return;
            }
            if (result.Reason == EndReason.Conceded) Conceded++;
            WinStreak = 0;
            WorstStreak = Math.Max(WorstStreak, ++LossStreak);
        }

        /// <summary>Clears statistics but keeps the name and avatar.</summary>
        public void ResetStats() => Games = Wins = Deals = WinStreak = BestStreak = LossStreak = WorstStreak = Seeps = BestDeal = Conceded = 0;
    }
}
