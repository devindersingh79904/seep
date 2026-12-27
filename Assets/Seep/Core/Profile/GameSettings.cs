using Seep.Core.Bots;
using Seep.Core.Engine;

namespace Seep.Core.Profile
{
    public enum Language { English, Hinglish, Hindi, Punjabi }
    public enum TableTheme { Peacock, Green, Midnight, Maroon, Royal }
    public enum Look { Dark, Light }
    public enum CardBackStyle { Maroon, Navy, Emerald }

    /// <summary>Persistent preferences, and the last choices on the setup page.</summary>
    public sealed class GameSettings
    {
        public Language Language { get; set; } = Language.English;
        public Look Look { get; set; } = Look.Dark;

        /// <summary>Everything a step larger. The first start takes it from the phone's own text size.</summary>
        public bool LargeText { get; set; }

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

        /// <summary>The light bulb, the tips for new players and what to do instead after a move that is not allowed.</summary>
        public bool Hints { get; set; } = true;

        /// <summary>The tips that were already shown, one bit each.</summary>
        public int TipsSeen { get; set; }

        /// <summary>Show every move for a tap before it is played. Off, because one tap or drag is enough.</summary>
        public bool AskFirst { get; set; }

        /// <summary>The home page opens on the online side.</summary>
        public bool OnlineTab { get; set; }

        /// <summary>The coins for the next online game. The server says which tables there are.</summary>
        public int Entry { get; set; }

        /// <summary>Names of players whose messages stay hidden in later games too.</summary>
        public System.Collections.Generic.List<string> Muted { get; } = new System.Collections.Generic.List<string>();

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
