using Seep.Core.Online;
namespace Seep.Server;

/// <summary>Every number of the coin economy. Values come from economy.json; nothing else in the code names an amount.</summary>
public sealed class Economy
{
    public int StartingCoins { get; set; }

    /// <summary>The kinds of table. An entry of 0 is a free table: with only that one, the server plays without coins.</summary>
    public CoinTable[] Tables { get; set; } = [];

    public int RakePercent { get; set; }

    /// <summary>Coins for each day of a streak. The last value repeats while the streak goes on.</summary>
    public int[] StreakRewards { get; set; } = [];

    /// <summary>From this balance the daily reward is halved, so that coins do not pile up without end.</summary>
    public int DailyHalfFrom { get; set; }

    /// <summary>From this balance there is no daily reward; the streak still goes on.</summary>
    public int DailyNoneFrom { get; set; }

    public int RefillBelow { get; set; }
    public int RefillTo { get; set; }
    public int RefillCooldownMinutes { get; set; }
    public int RefillsPerDay { get; set; }

    /// <summary>Tables with bots create coins when a human wins, so they are limited to small entries and balances.</summary>
    public int BotEntryMax { get; set; }

    public int BotBalanceMax { get; set; }

    public int RewardFor(int streakDay, long balance)
    {
        int full = StreakRewards[Math.Clamp(streakDay, 1, StreakRewards.Length) - 1];
        return balance >= DailyNoneFrom ? 0 : balance >= DailyHalfFrom ? full / 2 : full;
    }

    public CoinTable? TableOf(int entry) => Tables.FirstOrDefault(t => t.Entry == entry);

    /// <summary>
    /// What each winning player receives. The two sides are equally large, so the winners share the pot equally; anything that
    /// does not divide goes to the rake. Prize times winners plus rake is always exactly the pot.
    /// </summary>
    public (int Prize, int Rake) Payout(int entry, int players)
    {
        int pot = entry * players, winners = players / 2;
        int prize = (pot - pot * RakePercent / 100) / winners;
        return (prize, pot - prize * winners);
    }

    public void Check()
    {
        bool good = StartingCoins >= 0 && Tables.Length > 0 && Tables.All(t => t.Entry >= 0 && t.MinCoins >= t.Entry) && DailyNoneFrom >= DailyHalfFrom && RakePercent is >= 0 and < 50 && StreakRewards.Length > 0
            && StreakRewards.All(r => r > 0) && RefillTo >= RefillBelow && RefillCooldownMinutes >= 0 && RefillsPerDay >= 0;
        if (!good) throw new InvalidOperationException("economy.json has a missing or impossible value");
    }
}

public sealed class CoinTable
{
    public int Entry { get; set; }

    /// <summary>What a player must have to sit down.</summary>
    public int MinCoins { get; set; }
}

/// <summary>Timing and limits. Tests shorten the times.</summary>
public sealed class ServerOptions
{
    public string DatabasePath { get; set; } = "seep.db";

    /// <summary>Where a copy of the database is written once a day. Empty for none.</summary>
    public string BackupFolder { get; set; } = "";

    public int BackupsKept { get; set; } = 14;

    /// <summary>The address players use, such as https://play.example.com. Login pages and links are built from it.</summary>
    public string PublicUrl { get; set; } = "http://localhost:5080";

    public int TurnSeconds { get; set; } = 30;
    public int ScoreSeconds { get; set; } = 15;
    public int BotDelayMs { get; set; } = 1000;

    /// <summary>Scales the time the phones need to show what happened before the next clock starts.</summary>
    public double AnimationScale { get; set; } = 1;

    /// <summary>After this many missed turns in a row a bot plays on until the player is back.</summary>
    public int MissedTurns { get; set; } = 2;

    /// <summary>How long quick play waits for people before bots take the free seats.</summary>
    public int QuickSeconds { get; set; } = 15;

    public int LobbyMinutes { get; set; } = 15;

    /// <summary>Between matches, somebody gone this long loses the seat to let the others play. Long enough to send the code in another app.</summary>
    public int LobbyAwaySeconds { get; set; } = 180;

    /// <summary>Mobile networks put many phones behind one address, so this must not be tight.</summary>
    public int GuestsPerHourAndAddress { get; set; } = 300;
    public int JoinsPerMinute { get; set; } = 10;

    /// <summary>Ready-made messages and faces together: this many in <see cref="TalkSeconds"/>, then a pause.</summary>
    public int TalkBurst { get; set; } = TalkLimit.Burst;
    public double TalkSeconds { get; set; } = TalkLimit.WindowSeconds;

    public int ReportsPerDay { get; set; } = 20;
    public int MessagesPerSecond { get; set; } = 20;

    /// <summary>Set when a proxy in front adds X-Forwarded-For; otherwise the header is ignored.</summary>
    public bool BehindProxy { get; set; }
}

/// <summary>One login service that speaks the OAuth code flow. The secret comes from the environment.</summary>
public sealed class LoginProvider
{
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string AuthorizeUrl { get; set; } = "";
    public string TokenUrl { get; set; } = "";
    public string UserUrl { get; set; } = "";
    public string Scope { get; set; } = "";

    /// <summary>The field of the user answer that identifies the person: such as "id" for Facebook.</summary>
    public string IdField { get; set; } = "id";

    public bool IsConfigured => ClientId.Length > 0 && ClientSecret.Length > 0;
}
