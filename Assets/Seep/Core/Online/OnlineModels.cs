using System.Collections.Generic;
using System.Linq;
using Seep.Core.Engine;

namespace Seep.Core.Online
{
    /// <summary>The signed-in player as the server describes them. Coins are only ever shown, never calculated here.</summary>
    public sealed class OnlineAccount
    {
        internal OnlineAccount(JsonObject o)
        {
            Id = o.Text("id");
            Name = o.Text("name");
            Avatar = o.Int("avatar");
            Coins = o.Number("coins");
            Providers = o.Texts("providers");
            StreakDay = o.Int("streakDay");
            DailyCoins = o.Int("dailyCoins");
            CanClaimDaily = o.Flag("canClaimDaily");
            StreakRewards = o.Ints("streakRewards");
            RefillCoins = o.Int("refillCoins");
            RefillSeconds = o.Int("refillSeconds", -1);
            Tables = o.Objects("tables").Select(t => new CoinTable(t)).ToArray();
            Stats = new OnlineStats(o.Object("stats"));
            Blocked = o.Texts("blocked");
        }

        public string Id { get; }
        public string Name { get; }
        public int Avatar { get; }
        public long Coins { get; }

        /// <summary>Linked logins, such as "facebook". Empty for a guest.</summary>
        public IReadOnlyList<string> Providers { get; }

        public bool IsGuest => Providers.Count == 0;

        /// <summary>The day of the streak that the next claim, or today's claim, counts as. Starts at 1.</summary>
        public int StreakDay { get; }

        public int DailyCoins { get; }
        public bool CanClaimDaily { get; }
        public IReadOnlyList<int> StreakRewards { get; }
        public int RefillCoins { get; }

        /// <summary>0 when a refill can be taken now, the wait otherwise, or -1 when the player has enough coins.</summary>
        public int RefillSeconds { get; }

        public IReadOnlyList<CoinTable> Tables { get; }

        public OnlineStats Stats { get; }

        /// <summary>Names of the players this player has blocked.</summary>
        public IReadOnlyList<string> Blocked { get; }
    }

    /// <summary>A player's record in online games, which everybody at the table may see.</summary>
    public sealed class OnlineStats
    {
        internal OnlineStats(JsonObject o)
        {
            Games = o.Int("games");
            Wins = o.Int("wins");
            Leaves = o.Int("leaves");
            BestStreak = o.Int("bestStreak");
            Seeps = o.Int("seeps");
        }

        public int Games { get; }
        public int Wins { get; }

        /// <summary>Matches left before the end.</summary>
        public int Leaves { get; }

        public int BestStreak { get; }
        public int Seeps { get; }
        public int WinPercent => Games == 0 ? 0 : (200 * Wins + Games) / (2 * Games);
        public int LeavePercent => Games == 0 ? 0 : (200 * Leaves + Games) / (2 * Games);
    }

    /// <summary>One page of coin movements.</summary>
    public sealed class CoinHistory
    {
        internal CoinHistory(JsonObject o)
        {
            Items = o.Objects("items").Select(i => new CoinMovement(i.Text("type"), i.Number("amount"), i.Number("balance"), i.Text("at"))).ToArray();
            Next = o.Object("pagination")?.Text("next");
            Previous = o.Object("pagination")?.Text("previous");
        }

        public IReadOnlyList<CoinMovement> Items { get; }

        /// <summary>Opens the page with older movements; null on the last page.</summary>
        public string Next { get; }

        /// <summary>Opens the page with newer movements; null on the first page.</summary>
        public string Previous { get; }
    }

    public sealed class CoinMovement
    {
        internal CoinMovement(string type, long amount, long balance, string at) => (Type, Amount, Balance, At) = (type, amount, balance, at);

        /// <summary>Such as "entry_fee" or "prize".</summary>
        public string Type { get; }

        public long Amount { get; }
        public long Balance { get; }

        /// <summary>ISO 8601.</summary>
        public string At { get; }
    }

    public sealed class CoinTable
    {
        internal CoinTable(JsonObject o)
        {
            Entry = o.Int("entry");
            MinCoins = o.Int("min");
            Prize = o.Int("prize");
            AllowsBots = o.Flag("bots");
        }

        /// <summary>0 for a free table.</summary>
        public int Entry { get; }

        public int MinCoins { get; }

        /// <summary>What each winner receives.</summary>
        public int Prize { get; }

        public bool AllowsBots { get; }
    }

    public sealed class RoomSeat
    {
        internal RoomSeat(JsonObject o)
        {
            Name = o.Text("name");
            Avatar = o.Int("avatar");
            IsBot = o.Flag("bot");
            IsHost = o.Flag("host");
            IsReady = o.Flag("ready");
            IsAway = o.Flag("away");
            if (o.Has("stats")) Stats = new OnlineStats(o.Object("stats"));
        }

        /// <summary>Null for bots and free seats.</summary>
        public OnlineStats Stats { get; }

        /// <summary>Null while the seat is free.</summary>
        public string Name { get; }

        public int Avatar { get; }
        public bool IsFree => Name == null;
        public bool IsBot { get; }
        public bool IsHost { get; }
        public bool IsReady { get; }

        /// <summary>Not connected, or a bot is playing for them.</summary>
        public bool IsAway { get; }
    }

    public sealed class RoomState
    {
        internal RoomState(JsonObject o)
        {
            Code = o.Text("code");
            Settings = GameCodec.DecodeSettings(o.Object("settings"));
            Entry = o.Int("entry");
            Prize = o.Int("prize");
            MySeat = o.Int("seat");
            IsPlaying = o.Flag("playing");
            IsQuick = o.Flag("quick");
            IsOver = o.Flag("over");
            AllowsBots = o.Flag("bots");
            BotsAt = RemoteGame.Clock() + o.Number("botsInMs") / 1000.0;
            Seats = o.Objects("seats").Select(s => new RoomSeat(s)).ToArray();
        }

        public string Code { get; }
        public MatchSettings Settings { get; }
        public int Entry { get; }

        /// <summary>What each winning player receives.</summary>
        public int Prize { get; }

        public int MySeat { get; }
        public bool IsPlaying { get; }

        /// <summary>A table of quick play, which starts by itself.</summary>
        public bool IsQuick { get; }

        /// <summary>A quick table is for one match. Afterwards there is nothing to wait for.</summary>
        public bool IsOver { get; }

        /// <summary>Whether bots may take the free seats. They may not where many coins are at stake.</summary>
        public bool AllowsBots { get; }

        /// <summary>When bots take the free seats of a quick table, on <see cref="RemoteGame.Clock"/>.</summary>
        public double BotsAt { get; }

        public IReadOnlyList<RoomSeat> Seats { get; }
        public bool IAmHost => Seats[MySeat].IsHost;
        public bool IsFull => Seats.All(s => !s.IsFree);

        /// <summary>"K7M4QX" is shown as "K7M-4QX".</summary>
        public static string Pretty(string code) => code?.Length == 6 ? code.Substring(0, 3) + "-" + code.Substring(3) : code;
    }
}
