using Seep.Core.Bots;
using Seep.Core.Engine;

namespace Seep.Core.Profile
{
    public enum Language { English, Hinglish, Hindi, Punjabi }
    public enum TableTheme { Peacock, Green, Midnight, Maroon, Royal }
    public enum CardBackStyle { Maroon, Navy, Emerald }

    /// <summary>Persistent preferences, and the last choices on the setup page.</summary>
    public sealed class GameSettings
    {
        public Language Language { get; set; } = Language.English;
        public TableTheme Theme { get; set; } = TableTheme.Peacock;
        public CardBackStyle CardBack { get; set; } = CardBackStyle.Maroon;
        public bool Sound { get; set; } = true;
        public bool Vibration { get; set; } = true;

        /// <summary>"Your turn" from an online match while the app is closed.</summary>
        public bool Notifications { get; set; } = true;
        public bool ReduceMotion { get; set; }
        public bool FourColourCards { get; set; }
        public bool Fast { get; set; }
        public bool TutorialOffered { get; set; }

        /// <summary>The hand is ordered by value instead of by suit.</summary>
        public bool SortByValue { get; set; }

        /// <summary>The player confirmed to be 18 and accepted the terms for online play.</summary>
        public bool OnlineAccepted { get; set; }

        /// <summary>A rule: read when a match starts, so it never changes one in progress.</summary>
        public bool UnderNineLoses { get; set; } = true;

        public int Players { get; set; } = 4;
        public MatchMode Mode { get; set; } = MatchMode.Baazi;
        public HouseRule Houses { get; set; } = HouseRule.Multiple;
        public BotLevel Level { get; set; } = BotLevel.Medium;

        public MatchSettings ToMatchSettings(int dealer) => new MatchSettings(Players, Mode, Houses, UnderNineLoses, dealer);
    }
}
