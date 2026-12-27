using System.Diagnostics;
using System.Security.Cryptography;
using Seep.Core.Engine;
using Seep.Core.Logging;
using Seep.Core.Online;
using Seep.Core.Profile;
using Seep.Core.Randomness;
using Seep.Core.Session;
using LogLevel = Seep.Core.Logging.LogLevel;

namespace Seep.Server;

/// <summary>Everyone who is connected and every room. All commands run one after another under one lock.</summary>
public sealed class Hub(Store store, Economy economy, ServerOptions options, Logins logins, Push push, TimeProvider time, ServerLog log)
{
    private const int AvatarCount = 6;
    private const int CodeLength = 6;
    private const int HistoryPage = 20;
    private const int MaxPushToken = 1000;

    /// <summary>No vowels, 0, 1, I, L or O: easy to read aloud and no accidental words.</summary>
    private const string CodeLetters = "23456789BCDFGHJKMNPQRSTVWXYZ";

    private static readonly TimeSpan PatienceForBots = TimeSpan.FromMilliseconds(500);

    private readonly Lock _gate = new();
    private readonly Dictionary<string, Connection> _connections = [];
    private readonly Dictionary<string, Room> _rooms = [];
    private readonly Dictionary<string, Room> _roomOf = [];
    private readonly Limiter _guests = new(options.GuestsPerHourAndAddress, TimeSpan.FromHours(1), time);
    private readonly Limiter _joins = new(options.JoinsPerMinute, TimeSpan.FromMinutes(1), time);
    /// <summary>By account, so leaving the room or connecting again does not help.</summary>
    private readonly Dictionary<string, TalkLimit> _talk = [];
    private readonly Limiter _reports = new(options.ReportsPerDay, TimeSpan.FromDays(1), time);
    private readonly IRandomSource _rng = new SecureRandomSource();
    private readonly SemaphoreSlim _thinking = new(Math.Max(1, Environment.ProcessorCount - 1));

    public int RoomCount
    {
        get { lock (_gate) return _rooms.Count; }
    }

    private Room.Services RoomServices => new(store, economy, options, time, Send, _connections.ContainsKey, push.YourTurn, Think);

    /// <summary>
    /// Bots think outside the lock, and never on all processors at once, so that people are answered quickly.
    /// When the server is so busy that a bot had to wait, it plays a simpler move instead of holding up its table.
    /// </summary>
    private async Task<MatchCommand> Think(Func<bool, MatchCommand> choose)
    {
        long asked = Stopwatch.GetTimestamp();
        await _thinking.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(() => choose(Stopwatch.GetElapsedTime(asked) > PatienceForBots)).ConfigureAwait(false);
        }
        finally
        {
            _thinking.Release();
        }
    }

    /// <summary>Continues the matches that ran when the server stopped. One that cannot go on is refunded.</summary>
    public void RestoreMatches()
    {
        lock (_gate)
        {
            foreach (StoredMatch stored in store.RunningMatches())
            {
                Room? room = Room.Restore(stored, RoomServices, _rng);
                if (room == null || _rooms.ContainsKey(room.Code) || room.Players.Any(_roomOf.ContainsKey))
                {
                    log.Write(LogLevel.ERROR, $"match {stored.Id} cannot be continued, entries refunded");
                    store.Refund(stored.Id);
                    continue;
                }
                _rooms[room.Code] = room;
                foreach (string player in room.Players) _roomOf[player] = room;
            }
            log.Write(LogLevel.INFO, $"{_rooms.Count} running matches restored");
        }
    }

    public void Tick()
    {
        lock (_gate)
        {
            foreach (Room room in _rooms.Values.ToArray())
            {
                try
                {
                    room.TickLobby();
                    room.TickQuick(_rng, BotName);
                    room.Tick();
                }
                catch (Exception e)
                {
                    // One broken match must not stop the others. The players get their coins back.
                    log.Write(LogLevel.ERROR, $"match {room.MatchId} failed and was refunded", e);
                    if (room.MatchId != null) store.Refund(room.MatchId);
                    Close(room);
                    continue;
                }
                if (room.IsDone) Close(room);
            }
        }
    }

    /// <summary>Runs one request and answers it. Every request leaves one log line with its name, status and duration.</summary>
    public void Handle(Connection connection, JsonObject wire)
    {
        long started = time.GetTimestamp();
        JsonObject request = Envelope.Open(wire), data = new();
        string action = request.Text("do") ?? "", correlationId = CleanId(wire.Text("correlationId"));
        string? error = null;
        using IDisposable scope = ServerLog.Begin(correlationId, connection.AccountId);
        lock (_gate)
        {
            try
            {
                if (connection.AccountId == null && action != "hello") throw new Refused("signedOut");
                Run(connection, action, request, data);
            }
            catch (Refused e)
            {
                error = e.Code;
                if (error == "stale" && connection.AccountId != null && _roomOf.TryGetValue(connection.AccountId, out Room? room)) data["game"] = room.GameFor(connection.AccountId, [], true);
            }
            catch (Exception e)
            {
                error = "serverError";
                log.Write(LogLevel.ERROR, $"{Name(action)} failed", e);
            }
            if (connection.AccountId != null) data["account"] = Describe(connection.AccountId);
            connection.Send(Envelope.Response(wire.Number("id"), correlationId, data, error));
            ServerLog.SetUser(connection.AccountId);
            if (connection.AccountId == null) connection.Close();
        }
        int status = error == null ? Envelope.Ok : Envelope.StatusOf(error);
        log.Write(LogLevel.INFO, $"{Name(action)} {status}{(error == null ? "" : " " + error)} {time.GetElapsedTime(started).TotalMilliseconds:0.0}ms");
    }

    /// <summary>The app makes the ID. Anything else than a short ID gets a new one, so that nobody can write into the log.</summary>
    private static string CleanId(string? id) => id is { Length: 8 } && id.All(char.IsAsciiHexDigitLower) ? id : Envelope.NewCorrelationId();

    private static string Name(string action) => action.Length is > 0 and <= 20 && action.All(char.IsAsciiLetter) ? action : "unknown";

    public void Closed(Connection connection)
    {
        lock (_gate)
        {
            string? id = connection.AccountId;
            if (id == null || !_connections.TryGetValue(id, out Connection? current) || current != connection) return;
            _connections.Remove(id);
            if (_roomOf.TryGetValue(id, out Room? room)) room.ConnectionChanged();
        }
    }

    /// <summary>Deletes from outside the app, such as the web page. False while the player is in a room.</summary>
    public bool Delete(string id)
    {
        lock (_gate)
        {
            if (_roomOf.ContainsKey(id)) return false;
            store.Delete(id);
            SignOut(id);
            return true;
        }
    }

    public void LeaveAndDelete(string id)
    {
        lock (_gate)
        {
            if (_roomOf.ContainsKey(id)) Leave(id);
            store.Delete(id);
            SignOut(id);
        }
    }

    private void Run(Connection connection, string action, JsonObject request, JsonObject answer)
    {
        if (action == "hello")
        {
            Hello(connection, request, answer);
            return;
        }
        string id = connection.AccountId!;
        switch (action)
        {
            case "profile":
                Account a = store.Find(id)!;
                store.SetProfile(id, PlayerNames.Clean(request.Text("name")) ?? a.Name, Math.Clamp(request.Int("avatar", a.Avatar), 0, AvatarCount - 1));
                if (_roomOf.TryGetValue(id, out Room? mine)) mine.Rename(store.Find(id)!);
                break;
            case "daily": store.ClaimDaily(id); break;
            case "history": History(id, request.Text("cursor"), answer); break;
            case "refill": store.ClaimRefill(id); break;
            case "create": Create(id, request); break;
            case "quick": Quick(id, request); break;
            case "join": Join(id, request.Text("code")); break;
            case "seat": RoomOf(id).Move(id, request.Int("seat", -1)); break;
            case "bot": RoomOf(id).SetBot(id, request.Int("seat", -1), request.Flag("bot"), BotName); break;
            case "ready": RoomOf(id).SetReady(id, request.Flag("ready")); break;
            case "start": RoomOf(id).Start(id, _rng, request.Flag("fill") ? BotName : null); break;
            case "act":
                if (!MatchCommand.TryParse(request.Text("command"), out MatchCommand command)) throw new Refused("badRequest");
                RoomOf(id).Act(id, request.Text("match"), request.Int("deal"), request.Int("plays"), command);
                break;
            case "say":
                Say(id, request.Choice("message", TableTalk.Hello), answer);
                break;
            case "block": store.Block(id, RoomOf(id).PersonAt(id, request.Int("seat", -1))); break;
            case "unblock": store.Unblock(id, request.Int("index", -1)); break;
            case "report":
                if (!_reports.Allow(id)) throw new Refused("tooMany");
                string person = RoomOf(id).PersonAt(id, request.Int("seat", -1));
                store.Report(id, person, request.Choice("reason", ReportReason.Name).ToString(), RoomOf(id).MatchId ?? RoomOf(id).Code, RoomOf(id).SaidBy(person));
                break;
            case "pushToken":
                string? token = request.Text("token");
                if (token is { Length: > MaxPushToken }) throw new Refused("badRequest");
                store.SetPushToken(id, token);
                break;
            case "leave": Leave(id); break;
            case "login":
                answer["url"] = logins.Begin(request.Text("provider") ?? "", id) ?? throw new Refused("noLogin");
                break;
            case "loginCode": FinishLogin(connection, request, answer); break;
            case "delete":
                if (_roomOf.ContainsKey(id)) throw new Refused("inRoom");
                store.Delete(id);
                _connections.Remove(id);
                connection.AccountId = null;
                break;
            default: throw new Refused("badRequest");
        }
    }

    /// <summary>A few messages in a short time, then a pause. The answer says how long it is. The same message again at once is dropped quietly.</summary>
    private void Say(string id, TableTalk message, JsonObject answer)
    {
        Room room = RoomOf(id);
        double now = time.GetUtcNow().ToUnixTimeMilliseconds() / 1000.0;
        foreach (string idle in _talk.Where(t => !_connections.ContainsKey(t.Key) && t.Value.Wait(now) <= 0).Select(t => t.Key).ToArray()) _talk.Remove(idle);
        if (!_talk.TryGetValue(id, out TalkLimit? limit)) _talk[id] = limit = new TalkLimit(options.TalkBurst, options.TalkSeconds);
        if (limit.Allow(message, now))
        {
            room.Say(id, message);
            return;
        }
        if (limit.Wait(now) <= 0) return;
        answer["wait"] = (int)Math.Ceiling(limit.Wait(now));
        throw new Refused("tooMany");
    }

    private void History(string id, string? cursor, JsonObject answer)
    {
        (IReadOnlyList<LedgerRow> rows, string? next, string? previous) = store.History(id, cursor, HistoryPage);
        answer["items"] = rows.Select(r => new JsonObject { ["type"] = r.Type, ["amount"] = r.Amount, ["balance"] = r.Balance, ["at"] = r.At });
        answer["pagination"] = new JsonObject { ["limit"] = HistoryPage, ["next"] = next, ["previous"] = previous };
    }

    private void Hello(Connection connection, JsonObject request, JsonObject answer)
    {
        if (connection.AccountId != null) throw new Refused("badRequest");
        if (request.Int("version") != Protocol.Version) throw new Refused("update");
        Account account;
        if (request.Text("token") is { } token) account = store.FindByToken(token) ?? throw new Refused("signedOut");
        else
        {
            if (!_guests.Allow(connection.Address)) throw new Refused("tooMany");
            (account, string newToken) = store.CreateGuest(PlayerNames.Clean(request.Text("name")) ?? PlayerProfile.DefaultName);
            answer["token"] = newToken;
        }
        Attach(connection, account.Id);
        answer["logins"] = logins.Available;
        answer["notifications"] = push.ForApp;
        if (!_roomOf.TryGetValue(account.Id, out Room? room)) return;
        room.Returned(account.Id);
        answer["room"] = room.DescribeFor(account.Id);
        answer["game"] = room.IsRunning ? room.GameFor(account.Id, [], true) : null;
    }

    /// <summary>One connection per account: an older one ends quietly, because it is the same phone coming back.</summary>
    private void Attach(Connection connection, string id)
    {
        if (_connections.Remove(id, out Connection? old)) old.Close();
        connection.AccountId = id;
        _connections[id] = connection;
    }

    private void SignOut(string id)
    {
        if (!_connections.Remove(id, out Connection? old)) return;
        old.Send(Envelope.Event(ServerLog.CorrelationId, new JsonObject { ["push"] = "signedOut" }));
        old.Close();
    }

    private void Create(string id, JsonObject request)
    {
        if (_roomOf.ContainsKey(id)) throw new Refused("inRoom");
        Room room = Open(id, GameCodec.DecodeSettings(request.Object("settings")), request.Int("entry"), false);
        _roomOf[id] = room;
        if (!request.Flag("bots")) return;
        try
        {
            for (int seat = 1; seat < room.Seats.Length; seat++) room.SetBot(id, seat, true, BotName);
        }
        catch (Refused)
        {
            Close(room);
            throw;
        }
    }

    /// <summary>Sits down at an open quick table of the same kind, or opens one.</summary>
    private void Quick(string id, JsonObject request)
    {
        if (_roomOf.ContainsKey(id)) throw new Refused("inRoom");
        MatchSettings settings = GameCodec.DecodeSettings(request.Object("settings"));
        int entry = request.Int("entry");
        Room? room = _rooms.Values.FirstOrDefault(r => r.CanJoinQuickly(id, settings, entry));
        if (room == null) room = Open(id, settings, entry, true);
        else room.Join(store.Find(id)!);
        _roomOf[id] = room;
    }

    private Room Open(string id, MatchSettings settings, int entry, bool isPublic)
    {
        if (economy.TableOf(entry) == null) throw new Refused("badRequest");
        string code;
        do code = RandomNumberGenerator.GetString(CodeLetters, CodeLength);
        while (_rooms.ContainsKey(code));
        var room = new Room(code, settings, entry, RoomServices) { IsPublic = isPublic };
        room.Join(store.Find(id)!);
        _rooms[code] = room;
        return room;
    }

    private void Join(string id, string? code)
    {
        if (!_joins.Allow(id)) throw new Refused("tooMany");
        code = new string((code ?? "").ToUpperInvariant().Where(CodeLetters.Contains).ToArray());
        if (_roomOf.TryGetValue(id, out Room? current))
        {
            if (current.Code == code) return;
            throw new Refused("inRoom");
        }
        if (!_rooms.TryGetValue(code, out Room? room)) throw new Refused("noRoom");
        room.Join(store.Find(id)!);
        _roomOf[id] = room;
    }

    private void Leave(string id)
    {
        Room room = RoomOf(id);
        room.Leave(id);
        _roomOf.Remove(id);
        Send(id, new JsonObject { ["push"] = "closed" });
        if (room.IsDone) Close(room);
    }

    private void Close(Room room)
    {
        _rooms.Remove(room.Code);
        foreach ((string id, Room _) in _roomOf.Where(p => p.Value == room).ToArray())
        {
            _roomOf.Remove(id);
            Send(id, new JsonObject { ["push"] = "closed" });
        }
    }

    /// <summary>
    /// Links the login to this account, or opens the account it already belongs to. Balances are never added together.
    /// </summary>
    private void FinishLogin(Connection connection, JsonObject request, JsonObject answer)
    {
        string id = connection.AccountId!, code = request.Text("code") ?? "";
        Logins.Person person = logins.Find(code, id) ?? throw new Refused("loginExpired");
        string? owner = store.FindByLogin(person.Provider, person.Subject);
        if (owner == null)
        {
            logins.Used(code);
            if (!store.Link(id, person.Provider, person.Subject)) throw new Refused("loginTaken");
            Account account = store.Find(id)!;
            if (account.Name == PlayerProfile.DefaultName && PlayerNames.Clean(person.Name) is { } name) store.SetProfile(id, name, account.Avatar);
            return;
        }
        if (owner == id)
        {
            logins.Used(code);
            return;
        }
        if (!request.Flag("switch"))
        {
            Account other = store.Find(owner)!;
            answer["other"] = new JsonObject { ["name"] = other.Name, ["coins"] = other.Coins };
            return;
        }
        if (_roomOf.ContainsKey(id)) throw new Refused("inRoom");
        logins.Used(code);
        _connections.Remove(id);
        if (store.ProvidersOf(id).Length == 0) store.Delete(id);
        SignOut(owner);
        answer["token"] = store.SignIn(owner);
        connection.AccountId = null;
        Attach(connection, owner);
        if (!_roomOf.TryGetValue(owner, out Room? room)) return;
        room.Returned(owner);
        answer["room"] = room.DescribeFor(owner);
        answer["game"] = room.IsRunning ? room.GameFor(owner, [], true) : null;
    }

    private JsonObject Describe(string id)
    {
        Account a = store.Find(id)!;
        (int day, int coins, bool canClaim) = store.Daily(a);
        return new JsonObject
        {
            ["id"] = a.Id,
            ["name"] = a.Name,
            ["avatar"] = a.Avatar,
            ["coins"] = a.Coins,
            ["providers"] = store.ProvidersOf(id),
            ["streakDay"] = day,
            ["dailyCoins"] = coins,
            ["canClaimDaily"] = canClaim,
            ["streakRewards"] = economy.StreakRewards,
            ["refillCoins"] = economy.RefillTo,
            ["refillSeconds"] = store.RefillWait(a) ?? -1,
            ["tables"] = economy.Tables.Select(t => new JsonObject { ["entry"] = t.Entry, ["min"] = t.MinCoins, ["prize"] = economy.Payout(t.Entry, 2).Prize, ["bots"] = t.Entry == 0 || (t.Entry <= economy.BotEntryMax && a.Coins < economy.BotBalanceMax) }),
            ["stats"] = Room.DescribeStats(a.Stats),
            ["blocked"] = store.BlockedBy(id).Select(b => b.Name),
        };
    }

    /// <summary>Pushes carry the account when coins may have changed with them.</summary>
    private void Send(string id, JsonObject message)
    {
        if (!_connections.TryGetValue(id, out Connection? connection)) return;
        if (message.Object("game")?.Has("coinChange") == true || message.Object("game")?.Object("state")?.Int("plays") == 0) message["account"] = Describe(id);
        connection.Send(Envelope.Event(ServerLog.CorrelationId, message));
    }

    private Room RoomOf(string id) => _roomOf.TryGetValue(id, out Room? room) ? room : throw new Refused("noRoom");

    private string BotName(IEnumerable<string> taken) => PlayerNames.PickRandom(8, _rng, "").First(n => !taken.Contains(n));
}

/// <summary>At most a number of uses per key in each window.</summary>
public sealed class Limiter(int limit, TimeSpan window, TimeProvider time)
{
    private const int CleanAt = 10_000;

    private readonly Dictionary<string, (DateTimeOffset Start, int Count)> _uses = [];

    public bool Allow(string key)
    {
        DateTimeOffset now = time.GetUtcNow();
        if (_uses.Count > CleanAt) foreach (string old in _uses.Where(u => now - u.Value.Start > window).Select(u => u.Key).ToArray()) _uses.Remove(old);
        (DateTimeOffset start, int count) = _uses.GetValueOrDefault(key, (now, 0));
        if (now - start > window) (start, count) = (now, 0);
        _uses[key] = (start, count + 1);
        return count < limit;
    }
}
