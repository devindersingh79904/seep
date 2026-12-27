using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Seep.Server;

public sealed record Account(string Id, string Name, int Avatar, long Coins, int StreakDay, string? LastDaily, DateTimeOffset? LastRefill, int RefillsToday, PlayerStats Stats);

/// <summary>What other players may see about somebody. Coins are never part of it.</summary>
public sealed record PlayerStats(int Games, int Wins, int Leaves, int BestStreak, int Seeps);

/// <summary>One coin movement.</summary>
public sealed record LedgerRow(long Id, string Type, long Amount, long Balance, string At);

public sealed record Finisher(string Id, bool Won, int Seeps);

public sealed record StoredMatch(string Id, string Room, string Save);

/// <summary>Why a wallet action was refused. The text is the error code sent to the app.</summary>
public sealed class Refused(string code) : Exception(code)
{
    public string Code { get; } = code;
}

/// <summary>
/// The database: accounts, sign-ins, the coin ledger and running matches. Every method is one transaction. A balance only ever
/// changes together with its ledger row, and each row has a unique key, so repeating a request can never charge or pay twice.
/// </summary>
public sealed class Store : IDisposable
{
    private const string Schema = """
        PRAGMA journal_mode = WAL;
        PRAGMA synchronous = NORMAL;
        PRAGMA foreign_keys = ON;
        CREATE TABLE IF NOT EXISTS blocks (account_id TEXT NOT NULL, blocked_id TEXT NOT NULL, PRIMARY KEY (account_id, blocked_id)) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS reports (
            id INTEGER PRIMARY KEY, reporter_id TEXT NOT NULL, reported_id TEXT NOT NULL, reported_name TEXT NOT NULL,
            reason TEXT NOT NULL, match_id TEXT, created_at TEXT NOT NULL, messages TEXT);
        CREATE TABLE IF NOT EXISTS accounts (
            id TEXT PRIMARY KEY, name TEXT NOT NULL, avatar INTEGER NOT NULL, coins INTEGER NOT NULL CHECK (coins >= 0),
            streak_day INTEGER NOT NULL DEFAULT 0, last_daily TEXT, last_refill TEXT, refill_day TEXT, refills INTEGER NOT NULL DEFAULT 0,
            games INTEGER NOT NULL DEFAULT 0, wins INTEGER NOT NULL DEFAULT 0, leaves INTEGER NOT NULL DEFAULT 0,
            streak INTEGER NOT NULL DEFAULT 0, best_streak INTEGER NOT NULL DEFAULT 0, seeps INTEGER NOT NULL DEFAULT 0, created_at TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS sessions (account_id TEXT PRIMARY KEY REFERENCES accounts(id), token_hash TEXT NOT NULL UNIQUE);
        CREATE TABLE IF NOT EXISTS push_tokens (account_id TEXT PRIMARY KEY REFERENCES accounts(id), token TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS identities (
            provider TEXT NOT NULL, subject TEXT NOT NULL, account_id TEXT NOT NULL REFERENCES accounts(id),
            PRIMARY KEY (provider, subject), UNIQUE (provider, account_id));
        CREATE TABLE IF NOT EXISTS ledger (
            id INTEGER PRIMARY KEY, key TEXT NOT NULL UNIQUE, account_id TEXT NOT NULL REFERENCES accounts(id), amount INTEGER NOT NULL,
            type TEXT NOT NULL CHECK (type IN ('signup_bonus', 'entry_fee', 'prize', 'daily_reward', 'refill', 'refund', 'purchase', 'deleted')),
            reference TEXT NOT NULL, created_at TEXT NOT NULL, balance_after INTEGER NOT NULL);
        CREATE INDEX IF NOT EXISTS ledger_account ON ledger (account_id, id);
        CREATE TABLE IF NOT EXISTS matches (
            id TEXT PRIMARY KEY, status TEXT NOT NULL CHECK (status IN ('running', 'settled', 'refunded')), room TEXT NOT NULL, save TEXT NOT NULL,
            pot INTEGER NOT NULL, rake INTEGER NOT NULL DEFAULT 0, house INTEGER NOT NULL DEFAULT 0, created_at TEXT NOT NULL, ended_at TEXT);
        """;

    /// <summary>India has one time zone and no daylight saving, so the day for rewards is simply UTC plus 5:30.</summary>
    private static readonly TimeSpan India = new(5, 30, 0);

    private readonly SqliteConnection _db;
    private readonly Economy _economy;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();

    public Store(string path, Economy economy, TimeProvider time)
    {
        _economy = economy;
        _time = time;
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        _db.Open();
        Execute(null, Schema);
        AddColumn("reports", "messages", "TEXT");
    }

    /// <summary>For a database that an earlier version of the server made.</summary>
    private void AddColumn(string table, string column, string type)
    {
        using SqliteCommand find = Command(null, "SELECT COUNT(*) FROM pragma_table_info($0) WHERE name = $1", [table, column]);
        if (Convert.ToInt64(find.ExecuteScalar()) == 0) Execute(null, $"ALTER TABLE {table} ADD COLUMN {column} {type}");
    }

    public void Dispose() => _db.Dispose();

    // ---- Accounts and sign-in ----

    public (Account Account, string Token) CreateGuest(string name) => Transact(tx =>
    {
        string id = NewId();
        Execute(tx, "INSERT INTO accounts (id, name, avatar, coins, created_at) VALUES ($0, $1, 0, 0, $2)", id, name, Now());
        Change(tx, id, _economy.StartingCoins, "signup_bonus", id, "signup:" + id);
        return (Load(tx, id)!, NewSession(tx, id));
    });

    public Account? FindByToken(string token) => Transact(tx =>
        Scalar(tx, "SELECT account_id FROM sessions WHERE token_hash = $0", Hash(token)) is string id ? Load(tx, id) : null);

    public Account? Find(string id) => Transact(tx => Load(tx, id));

    /// <summary>Signs the account in here and nowhere else: the token of any other phone stops working.</summary>
    public string SignIn(string id) => Transact(tx => NewSession(tx, id));

    public string? FindByLogin(string provider, string subject) => Transact(tx =>
        Scalar(tx, "SELECT account_id FROM identities WHERE provider = $0 AND subject = $1", provider, subject) as string);

    public string[] ProvidersOf(string id) => Transact(tx => Rows(tx, "SELECT provider FROM identities WHERE account_id = $0 ORDER BY provider", r => r.GetString(0), id).ToArray());

    /// <summary>False when the login or the account already belongs to another pair.</summary>
    public bool Link(string id, string provider, string subject) => Transact(tx =>
    {
        Execute(tx, "INSERT OR IGNORE INTO identities (provider, subject, account_id) VALUES ($0, $1, $2)", provider, subject, id);
        return id.Equals(Scalar(tx, "SELECT account_id FROM identities WHERE provider = $0 AND subject = $1", provider, subject));
    });

    public void SetProfile(string id, string name, int avatar) => Transact(tx => Execute(tx, "UPDATE accounts SET name = $1, avatar = $2 WHERE id = $0", id, name, avatar));

    /// <summary>Removes the name, sign-ins and coins. Ledger rows stay without any personal data, so the books still add up.</summary>
    public void Delete(string id) => Transact(tx =>
    {
        if (Load(tx, id) is not { } account) return 0;
        Execute(tx, "DELETE FROM sessions WHERE account_id = $0", id);
        Execute(tx, "DELETE FROM identities WHERE account_id = $0", id);
        Execute(tx, "DELETE FROM push_tokens WHERE account_id = $0", id);
        Execute(tx, "DELETE FROM blocks WHERE account_id = $0 OR blocked_id = $0", id);
        Execute(tx, "DELETE FROM reports WHERE reporter_id = $0 OR reported_id = $0", id);
        if (account.Coins > 0) Change(tx, id, -account.Coins, "deleted", id, "deleted:" + id);
        return Execute(tx, "UPDATE accounts SET name = '', avatar = 0, streak_day = 0, last_daily = NULL, games = 0, wins = 0, leaves = 0, streak = 0, best_streak = 0, seeps = 0 WHERE id = $0", id);
    });

    /// <summary>Where to send this player's notifications. Null for nowhere.</summary>
    public void SetPushToken(string id, string? token) => Transact(tx => token == null
        ? Execute(tx, "DELETE FROM push_tokens WHERE account_id = $0", id)
        : Execute(tx, "INSERT INTO push_tokens (account_id, token) VALUES ($0, $1) ON CONFLICT (account_id) DO UPDATE SET token = $1", id, token));

    public string? PushTokenOf(string id) => Transact(tx => Scalar(tx, "SELECT token FROM push_tokens WHERE account_id = $0", id) as string);

    // ---- Blocking and reporting ----

    public void Block(string id, string other) => Transact(tx => Execute(tx, "INSERT OR IGNORE INTO blocks (account_id, blocked_id) VALUES ($0, $1)", id, other));

    public bool HasBlocked(string id, string other) => Transact(tx => Scalar(tx, "SELECT 1 FROM blocks WHERE account_id = $0 AND blocked_id = $1", id, other) != null);

    public IReadOnlyList<(string Id, string Name)> BlockedBy(string id) => Transact(tx =>
        Rows(tx, "SELECT b.blocked_id, a.name FROM blocks b JOIN accounts a ON a.id = b.blocked_id WHERE b.account_id = $0 ORDER BY a.name, a.id", r => (r.GetString(0), r.GetString(1)), id));

    /// <summary>What was reported about one person, oldest first.</summary>
    public IReadOnlyList<(string Reason, string Messages)> ReportsAbout(string id) => Transact(tx =>
        Rows(tx, "SELECT reason, COALESCE(messages, '') FROM reports WHERE reported_id = $0 ORDER BY id", r => (r.GetString(0), r.GetString(1)), id));

    /// <param name="index">The position in <see cref="BlockedBy"/>, because account numbers are never sent to other players.</param>
    public void Unblock(string id, int index)
    {
        IReadOnlyList<(string Id, string Name)> blocked = BlockedBy(id);
        if (index < 0 || index >= blocked.Count) throw new Refused("badRequest");
        Transact(tx => Execute(tx, "DELETE FROM blocks WHERE account_id = $0 AND blocked_id = $1", id, blocked[index].Id));
    }

    /// <summary>For the owner to look at: SELECT reported_id, reported_name, reason, COUNT(*) FROM reports GROUP BY 1, 3.</summary>
    /// <param name="messages">What the reported person said lately; there are only ready-made messages.</param>
    public void Report(string id, string other, string reason, string where, string messages) => Transact(tx =>
    {
        // One report about a person and a reason per game is enough.
        if (Convert.ToInt64(Scalar(tx, "SELECT COUNT(*) FROM reports WHERE reporter_id = $0 AND reported_id = $1 AND reason = $2 AND match_id = $3", id, other, reason, where)) > 0) return 0;
        return Execute(tx, "INSERT INTO reports (reporter_id, reported_id, reported_name, reason, match_id, created_at, messages) VALUES ($0, $1, $2, $3, $4, $5, $6)", id, other, Load(tx, other)!.Name, reason, where, Now(), messages);
    });

    // ---- Backup ----

    /// <summary>Writes today's copy while the game goes on, unless there is one, and removes the oldest copies.</summary>
    public void Backup(string folder, int keep)
    {
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, $"seep-{Today(0)}.db"), unfinished = file + ".tmp";
        if (File.Exists(file)) return;
        File.Delete(unfinished);
        lock (_gate) Execute(null, "VACUUM INTO $0", unfinished);
        File.Move(unfinished, file);
        foreach (string old in Directory.GetFiles(folder, "seep-*.db").OrderDescending().Skip(keep)) File.Delete(old);
    }

    // ---- Coins ----

    /// <summary>The streak day and coins of the next claim, and whether it can be made today.</summary>
    public (int Day, int Coins, bool CanClaim) Daily(Account a)
    {
        string today = Today(0);
        int day = a.LastDaily == today ? a.StreakDay : a.LastDaily == Today(-1) ? a.StreakDay + 1 : 1;
        return (day, _economy.RewardFor(day, a.Coins), a.LastDaily != today);
    }

    public Account ClaimDaily(string id) => Transact(tx =>
    {
        (int day, int coins, bool canClaim) = Daily(Load(tx, id)!);
        if (!canClaim) throw new Refused("alreadyClaimed");
        string today = Today(0);
        Change(tx, id, coins, "daily_reward", today, $"daily:{id}:{today}");
        Execute(tx, "UPDATE accounts SET streak_day = $1, last_daily = $2 WHERE id = $0", id, day, today);
        return Load(tx, id)!;
    });

    /// <summary>0 when a refill can be taken now, otherwise the seconds to wait. Null when the balance is high enough.</summary>
    public int? RefillWait(Account a)
    {
        if (a.Coins >= _economy.RefillBelow) return null;
        DateTimeOffset now = _time.GetUtcNow();
        DateTimeOffset at = a.LastRefill?.AddMinutes(_economy.RefillCooldownMinutes) ?? now;
        if (a.RefillsToday >= _economy.RefillsPerDay)
        {
            DateTimeOffset local = now.ToOffset(India);
            DateTimeOffset tomorrow = new DateTimeOffset(local.Date, India).AddDays(1);
            if (tomorrow > at) at = tomorrow;
        }
        return Math.Max(0, (int)Math.Ceiling((at - now).TotalSeconds));
    }

    public Account ClaimRefill(string id) => Transact(tx =>
    {
        Account a = Load(tx, id)!;
        if (RefillWait(a) != 0) throw new Refused(RefillWait(a) == null ? "enoughCoins" : "notYet");
        string now = Now();
        Change(tx, id, _economy.RefillTo - a.Coins, "refill", Today(0), $"refill:{id}:{now}");
        Execute(tx, "UPDATE accounts SET last_refill = $1, refill_day = $2, refills = $3 WHERE id = $0", id, now, Today(0), a.RefillsToday + 1);
        return Load(tx, id)!;
    });

    /// <summary>
    /// For later: credits coins bought in a store. The key is the store's own order number, so one purchase counts once.
    /// Nothing calls this yet; purchases are not part of the app.
    /// </summary>
    internal Account CreditPurchase(string id, string order, int coins) => Transact(tx =>
    {
        Change(tx, id, coins, "purchase", order, "purchase:" + order);
        return Load(tx, id)!;
    });

    // ---- Matches ----

    /// <summary>Takes every entry and creates the match, or does neither.</summary>
    public void StartMatch(string matchId, string room, string save, int entry, int players, IEnumerable<string> humans) => Transact(tx =>
    {
        Execute(tx, "INSERT INTO matches (id, status, room, save, pot, created_at) VALUES ($0, 'running', $1, $2, $3, $4)", matchId, room, save, entry * players, Now());
        foreach (string id in humans) Change(tx, id, -entry, "entry_fee", matchId, $"entry:{matchId}:{id}");
        return 0;
    });

    public void SaveMatch(string matchId, string room, string save) => Transact(tx =>
        Execute(tx, "UPDATE matches SET room = $1, save = $2 WHERE id = $0 AND status = 'running'", matchId, room, save));

    public IReadOnlyList<StoredMatch> RunningMatches() => Transact(tx =>
        Rows(tx, "SELECT id, room, save FROM matches WHERE status = 'running'", r => new StoredMatch(r.GetString(0), r.GetString(1), r.GetString(2))));

    /// <summary>Pays the winners once. What bots and players who left would have won stays with the house. A second call changes nothing.</summary>
    public void Settle(string matchId, int prize, int rake, IReadOnlyCollection<string> paid, IEnumerable<Finisher> players) => Transact(tx =>
    {
        if (Execute(tx, "UPDATE matches SET status = 'settled', rake = $1, house = pot - $1 - $2, save = '', ended_at = $3 WHERE id = $0 AND status = 'running'",
                matchId, rake, prize * paid.Count, Now()) == 0) return 0;
        foreach (Finisher p in players)
            Execute(tx, """
                UPDATE accounts SET games = games + 1, wins = wins + $1, seeps = seeps + $2, streak = CASE WHEN $1 = 1 THEN streak + 1 ELSE 0 END,
                    best_streak = MAX(best_streak, CASE WHEN $1 = 1 THEN streak + 1 ELSE 0 END) WHERE id = $0
                """, p.Id, p.Won ? 1 : 0, p.Seeps);
        foreach (string id in paid) Change(tx, id, prize, "prize", matchId, $"prize:{matchId}:{id}");
        return 0;
    });

    public void CountLeave(string id) => Transact(tx => Execute(tx, "UPDATE accounts SET leaves = leaves + 1 WHERE id = $0", id));

    /// <summary>Gives every entry back: after a draw, or when a match cannot go on because of the server.</summary>
    public void Refund(string matchId) => Transact(tx =>
    {
        if (Execute(tx, "UPDATE matches SET status = 'refunded', save = '', ended_at = $1 WHERE id = $0 AND status = 'running'", matchId, Now()) == 0) return 0;
        foreach ((string id, long amount) in Rows(tx, "SELECT account_id, amount FROM ledger WHERE type = 'entry_fee' AND reference = $0", r => (r.GetString(0), r.GetInt64(1)), matchId))
            Change(tx, id, -amount, "refund", matchId, $"refund:{matchId}:{id}");
        return 0;
    });

    /// <summary>What this match changed for the player so far, including the entry.</summary>
    public long CoinChange(string matchId, string id) => Transact(tx =>
        (long)Scalar(tx, "SELECT COALESCE(SUM(amount), 0) FROM ledger WHERE reference = $0 AND account_id = $1", matchId, id)!);

    /// <summary>One page of a player's coin movements, newest first, with the cursors of the pages beside it.</summary>
    /// <param name="cursor">"older:ID" or "newer:ID" as given out before, or null for the newest.</param>
    public (IReadOnlyList<LedgerRow> Rows, string? Next, string? Previous) History(string id, string? cursor, int limit) => Transact(tx =>
    {
        bool newer = cursor?.StartsWith("newer:", StringComparison.Ordinal) == true;
        long from = long.MaxValue;
        if (cursor != null && !((newer || cursor.StartsWith("older:", StringComparison.Ordinal)) && long.TryParse(cursor.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out from))) throw new Refused("badRequest");
        List<LedgerRow> rows = Rows(tx, $"SELECT id, type, amount, balance_after, created_at FROM ledger WHERE account_id = $0 AND id {(newer ? ">" : "<")} $1 ORDER BY id {(newer ? "ASC" : "DESC")} LIMIT $2",
            r => new LedgerRow(r.GetInt64(0), r.GetString(1), r.GetInt64(2), r.GetInt64(3), r.GetString(4)), id, from, limit).ToList();
        if (newer) rows.Reverse();
        bool Any(string side, long of) => Scalar(tx, $"SELECT 1 FROM ledger WHERE account_id = $0 AND id {side} $1 LIMIT 1", id, of) != null;
        if (rows.Count == 0) return ((IReadOnlyList<LedgerRow>)rows, (string?)null, (string?)null);
        return (rows, Any("<", rows[^1].Id) ? "older:" + rows[^1].Id : null, Any(">", rows[0].Id) ? "newer:" + rows[0].Id : null);
    });

    /// <summary>For tests and monitoring: null when every balance equals the sum and the last row of its ledger.</summary>
    internal string? FindLedgerFault() => Transact(tx => Scalar(tx, """
        SELECT a.id FROM accounts a WHERE a.coins <> (SELECT COALESCE(SUM(amount), 0) FROM ledger l WHERE l.account_id = a.id)
            OR a.coins <> COALESCE((SELECT balance_after FROM ledger l WHERE l.account_id = a.id ORDER BY id DESC LIMIT 1), 0) LIMIT 1
        """) as string);

    internal IReadOnlyList<(string Type, long Amount, long After)> LedgerOf(string id) => Transact(tx =>
        Rows(tx, "SELECT type, amount, balance_after FROM ledger WHERE account_id = $0 ORDER BY id", r => (r.GetString(0), r.GetInt64(1), r.GetInt64(2)), id));

    // ---- Helpers ----

    public static string NewId() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    /// <summary>The only place where a balance changes.</summary>
    private void Change(SqliteTransaction tx, string id, long amount, string type, string reference, string key)
    {
        if (amount == 0) return;
        if (Scalar(tx, "SELECT 1 FROM ledger WHERE key = $0", key) != null) throw new Refused("repeated");
        if (Execute(tx, "UPDATE accounts SET coins = coins + $1 WHERE id = $0 AND coins + $1 >= 0", id, amount) == 0) throw new Refused("noCoins");
        Execute(tx, "INSERT INTO ledger (key, account_id, amount, type, reference, created_at, balance_after) SELECT $1, id, $2, $3, $4, $5, coins FROM accounts WHERE id = $0",
            id, key, amount, type, reference, Now());
    }

    private string NewSession(SqliteTransaction tx, string id)
    {
        string token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        Execute(tx, "INSERT INTO sessions (account_id, token_hash) VALUES ($0, $1) ON CONFLICT (account_id) DO UPDATE SET token_hash = $1", id, Hash(token));
        // The phone that was signed in before must not get notifications any more.
        Execute(tx, "DELETE FROM push_tokens WHERE account_id = $0", id);
        return token;
    }

    private static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private string Now() => _time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);

    private string Today(int offset) => _time.GetUtcNow().ToOffset(India).AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Account? Load(SqliteTransaction tx, string id) => Rows(tx, "SELECT id, name, avatar, coins, streak_day, last_daily, last_refill, refill_day, refills, games, wins, leaves, best_streak, seeps FROM accounts WHERE id = $0 AND name <> ''", r =>
        new Account(r.GetString(0), r.GetString(1), r.GetInt32(2), r.GetInt64(3), r.GetInt32(4), r.IsDBNull(5) ? null : r.GetString(5),
            r.IsDBNull(6) ? null : DateTimeOffset.Parse(r.GetString(6), CultureInfo.InvariantCulture), !r.IsDBNull(7) && r.GetString(7) == Today(0) ? r.GetInt32(8) : 0,
            new PlayerStats(r.GetInt32(9), r.GetInt32(10), r.GetInt32(11), r.GetInt32(12), r.GetInt32(13))), id).FirstOrDefault();

    private T Transact<T>(Func<SqliteTransaction, T> work)
    {
        lock (_gate)
        {
            using SqliteTransaction tx = _db.BeginTransaction();
            T result = work(tx);
            tx.Commit();
            return result;
        }
    }

    private SqliteCommand Command(SqliteTransaction? tx, string sql, object?[] values)
    {
        SqliteCommand command = _db.CreateCommand();
        command.Transaction = tx;
        command.CommandText = sql;
        for (int i = 0; i < values.Length; i++) command.Parameters.AddWithValue("$" + i, values[i] ?? DBNull.Value);
        return command;
    }

    private int Execute(SqliteTransaction? tx, string sql, params object?[] values)
    {
        using SqliteCommand command = Command(tx, sql, values);
        return command.ExecuteNonQuery();
    }

    private object? Scalar(SqliteTransaction tx, string sql, params object?[] values)
    {
        using SqliteCommand command = Command(tx, sql, values);
        return command.ExecuteScalar();
    }

    private List<T> Rows<T>(SqliteTransaction tx, string sql, Func<SqliteDataReader, T> read, params object?[] values)
    {
        using SqliteCommand command = Command(tx, sql, values);
        using SqliteDataReader reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read()) rows.Add(read(reader));
        return rows;
    }
}
