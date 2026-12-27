using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Randomness;
using Seep.Core.Session;
using Seep.Core.Table;
using Seep.Persistence;

namespace Seep.Server;

public sealed class Seat
{
    /// <summary>A notification was sent since the player was last here.</summary>
    public bool WasTold { get; set; }

    /// <summary>Null for a bot or a free seat.</summary>
    public string? AccountId { get; set; }

    /// <summary>Null while the seat is free.</summary>
    public string? Name { get; set; }

    public int Avatar { get; set; }
    public bool Ready { get; set; }

    /// <summary>Left the running match for good. A bot plays on and the seat wins nothing.</summary>
    public bool Left { get; set; }

    /// <summary>A bot plays until the player acts again or reconnects.</summary>
    public bool Away { get; set; }

    /// <summary>Since when the player is disconnected between matches.</summary>
    public DateTimeOffset? GoneSince { get; set; }

    public bool SawScore { get; set; }
    public int Missed { get; set; }
    public bool IsFree => Name == null;
    public bool IsBot => Name != null && AccountId == null;
    public bool IsPlaying => AccountId != null && !Left;
}

/// <summary>One private table: the lobby, then the match. The hub calls it under one lock, so nothing here runs in parallel.</summary>
public sealed class Room
{
    private readonly Store _store;
    private readonly Economy _economy;
    private readonly ServerOptions _options;
    private readonly TimeProvider _time;
    private readonly Action<string, JsonObject> _send;
    private readonly Func<string, bool> _isConnected;
    private readonly Action<string> _tellTurn;
    private readonly Func<Func<bool, MatchCommand>, Task<MatchCommand>> _think;

    /// <summary>What a bot will do now, while it is thinking or waiting for its turn.</summary>
    private Task<MatchCommand>? _choice;
    private HostedMatch? _match;
    private string _secret = "";
    private bool _settled;

    /// <summary>Who paid for the running match, by seat, also those who left it. Null for bots.</summary>
    private string?[] _started = [];

    private const int KeptMessages = 40;

    /// <summary>What was said here lately, for a report.</summary>
    private readonly Queue<(string Id, TableTalk Message, DateTimeOffset At)> _said = new();

    private readonly DateTimeOffset _opened;

    private DateTimeOffset _actAt;
    private DateTimeOffset _lastUsed;

    public Room(string code, MatchSettings settings, int entry, Services services)
    {
        (_store, _economy, _options, _time, _send, _isConnected, _tellTurn, _think) = (services.Store, services.Economy, services.Options, services.Time, services.Send, services.IsConnected, services.TellTurn, services.Think);
        Code = code;
        Settings = settings;
        Entry = entry;
        Seats = Enumerable.Range(0, settings.Players).Select(_ => new Seat()).ToArray();
        _lastUsed = _opened = _time.GetUtcNow();
    }

    public sealed record Services(Store Store, Economy Economy, ServerOptions Options, TimeProvider Time, Action<string, JsonObject> Send, Func<string, bool> IsConnected, Action<string> TellTurn, Func<Func<bool, MatchCommand>, Task<MatchCommand>> Think);

    public string Code { get; }
    public MatchSettings Settings { get; private set; }
    public int Entry { get; }
    public Seat[] Seats { get; }
    public string? HostId { get; private set; }
    public string? MatchId { get; private set; }
    public bool IsRunning => _match != null && !_settled;
    /// <summary>Quick play: strangers sit down by themselves, there is nothing to agree on, and it starts on its own.</summary>
    public bool IsPublic { get; init; }

    public bool HasBots => Seats.Any(s => s.IsBot);
    public IEnumerable<string> Players => Seats.Where(s => s.IsPlaying).Select(s => s.AccountId!);

    /// <summary>Nobody is here any more, or the lobby was left open too long.</summary>
    public bool IsDone => !IsRunning && (!Players.Any() || (!Players.Any(_isConnected) && _time.GetUtcNow() - _lastUsed > TimeSpan.FromMinutes(_options.LobbyMinutes)));

    // ---- Lobby ----

    public void Join(Account account)
    {
        if (IsRunning) throw new Refused("started");
        CheckCoins(account, HasBots);
        // A person takes a free seat first, and otherwise the place of a bot.
        Seat seat = Seats.FirstOrDefault(s => s.IsFree) ?? Seats.FirstOrDefault(s => s.IsBot) ?? throw new Refused("roomFull");
        Sit(seat, account);
        HostId ??= account.Id;
        LobbyChanged();
    }

    public void Move(string id, int target)
    {
        Seat from = SeatOf(id);
        if (IsRunning || target < 0 || target >= Seats.Length || Seats[target].IsPlaying) throw new Refused("seatTaken");
        int source = Array.IndexOf(Seats, from);
        (Seats[source], Seats[target]) = (Seats[target], from);
        LobbyChanged();
    }

    public void SetBot(string id, int target, bool bot, Func<IEnumerable<string>, string> pickName)
    {
        CheckHost(id);
        if (IsRunning || target < 0 || target >= Seats.Length || Seats[target].IsPlaying) throw new Refused("seatTaken");
        if (bot) foreach (string player in Players.ToArray()) CheckCoins(_store.Find(player)!, true);
        Seats[target] = bot ? NewBot(target, pickName) : new Seat();
        LobbyChanged();
    }

    private Seat NewBot(int seat, Func<IEnumerable<string>, string> pickName) => new() { Name = pickName(Seats.Where(s => !s.IsFree).Select(s => s.Name!)), Avatar = seat + 1, Ready = true };

    public void SetReady(string id, bool ready)
    {
        SeatOf(id).Ready = ready;
        Touch();
        SendRoom();
    }

    public void Rename(Account account)
    {
        if (IsRunning) return;
        Seat seat = SeatOf(account.Id);
        (seat.Name, seat.Avatar) = (account.Name, account.Avatar);
        SendRoom();
    }

    public bool CanJoinQuickly(string id, MatchSettings wanted, int entry) => IsPublic && !IsRunning && _match == null && Entry == entry && Seats.Any(s => s.IsFree)
        && !Players.Any(p => _store.HasBlocked(p, id) || _store.HasBlocked(id, p))
        && (Settings.Players, Settings.Mode, Settings.Houses, Settings.UnderNineLoses) == (wanted.Players, wanted.Mode, wanted.Houses, wanted.UnderNineLoses);

    /// <summary>Frees the seats of people who disappeared between matches, as long as somebody is here waiting.</summary>
    public void TickLobby()
    {
        if (IsRunning || !Players.Any(_isConnected)) return;
        DateTimeOffset now = _time.GetUtcNow();
        foreach (Seat seat in Seats.Where(s => s.IsPlaying).ToArray())
        {
            if (_isConnected(seat.AccountId!)) seat.GoneSince = null;
            else if ((seat.GoneSince ??= now) <= now - TimeSpan.FromSeconds(_options.LobbyAwaySeconds)) Leave(seat.AccountId!);
        }
    }

    /// <summary>Starts a quick game when everybody is here, or with bots when nobody else came in time.</summary>
    public void TickQuick(IRandomSource rng, Func<IEnumerable<string>, string> pickName)
    {
        if (!IsPublic || _match != null || HostId == null) return;
        if (Seats.Any(s => s.IsFree) && _time.GetUtcNow() - _opened < TimeSpan.FromSeconds(_options.QuickSeconds)) return;
        try
        {
            for (int i = 0; i < Seats.Length; i++) if (Seats[i].IsFree) SetBot(HostId, i, true, pickName);
            foreach (Seat seat in Seats) seat.Ready = true;
            Start(HostId, rng);
        }
        catch (Refused)
        {
            // Bots are not allowed at this table, or somebody spent their coins elsewhere: go on waiting for people.
            for (int i = 0; i < Seats.Length; i++) if (Seats[i].IsBot) Seats[i] = new Seat();
        }
    }

    /// <summary>Takes the entries and deals. The host counts as ready by starting.</summary>
    /// <param name="pickName">Names for the bots that take the free seats, or null to refuse a table that is not full.</param>
    public void Start(string id, IRandomSource rng, Func<IEnumerable<string>, string>? pickName = null)
    {
        CheckHost(id);
        if (IsRunning) throw new Refused("started");
        bool fill = Seats.Any(s => s.IsFree);
        if (fill && pickName == null) throw new Refused("notFull");
        if (Seats.Any(s => s.IsPlaying && s.AccountId != id && !s.Ready)) throw new Refused("notReady");
        foreach (string player in Players) CheckCoins(_store.Find(player)!, HasBots || fill);
        for (int i = 0; fill && i < Seats.Length; i++) if (Seats[i].IsFree) Seats[i] = NewBot(i, pickName!);

        int dealer = _match?.Engine.NextMatchDealer ?? rng.NextNonNegativeBelow(Settings.Players);
        string secret = Store.NewId() + Store.NewId();
        var match = new HostedMatch(Settings.WithDealer(dealer), secret, rng);
        string matchId = Store.NewId();
        _secret = secret;
        _store.StartMatch(matchId, Describe(), SaveText(match), Entry, Settings.Players, Players);
        _started = Seats.Select(s => s.AccountId).ToArray();
        (_match, MatchId, _settled, Settings) = (match, matchId, false, match.Engine.Settings);
        foreach (Seat seat in Seats) (seat.Away, seat.Missed, seat.SawScore, seat.GoneSince) = (false, 0, false, null);
        Publish();
    }

    // ---- Match ----

    /// <param name="deal">With <paramref name="plays"/>, the position the player saw, so a repeated or late command is refused.</param>
    public void Act(string id, string? matchId, int deal, int plays, MatchCommand command)
    {
        Seat seat = SeatOf(id);
        if (!IsRunning || matchId != MatchId || deal != _match!.Engine.DealNumber || plays != _match.Engine.PlayCount) throw new Refused("stale");
        Touch();
        (seat.Away, seat.Missed, seat.WasTold) = (false, 0, false);
        if (_match.Engine.Phase == MatchPhase.DealScored)
        {
            if (command.Bid != 0 || command.Move != null) throw new Refused("stale");
            seat.SawScore = true;
            if (!Seats.Any(s => s.IsPlaying && !s.Away && !s.SawScore && _isConnected(s.AccountId!))) Run(seat, command);
            else SendGame(id, [], false);
            return;
        }
        Run(seat, command);
    }

    /// <summary>Out of the lobby, or out of the match for good.</summary>
    public void Leave(string id)
    {
        Seat seat = SeatOf(id);
        int index = Array.IndexOf(Seats, seat);
        if (!IsRunning)
        {
            Seats[index] = new Seat();
            PickHost();
            LobbyChanged();
            return;
        }
        seat.Left = true;
        _store.CountLeave(id);
        PickHost();
        if (Settings.Players == 2 || !Players.Any())
        {
            _match!.Concede(index);
            Publish();
        }
        else
        {
            if (_match!.Engine.CurrentSeat == index) SetClock(0);
            Publish();
        }
    }

    /// <summary>A phone connected again: show it where the match stands.</summary>
    public void Returned(string id)
    {
        Seat seat = SeatOf(id);
        (seat.Away, seat.Missed, seat.WasTold) = (false, 0, false);
        Touch();
        SendRoom();
        if (IsRunning) foreach (string other in Players.Where(p => p != id)) SendGame(other, [], false);
    }

    public void ConnectionChanged()
    {
        SendRoom();
        if (!IsRunning) return;
        foreach (string player in Players) SendGame(player, [], false);
        TellTurn();
    }

    /// <summary>Plays for bots and for players whose time is up. Called several times a second.</summary>
    public void Tick()
    {
        if (!IsRunning || _time.GetUtcNow() < _actAt) return;
        MatchEngine engine = _match!.Engine;
        Seat seat = Seats[engine.CurrentSeat];
        if (engine.Phase == MatchPhase.DealScored)
        {
            Run(seat, MatchCommand.NextDeal);
            return;
        }
        _choice ??= _think(_match.BotChoice());
        if (!_choice.IsCompleted) return;
        MatchCommand choice = _choice.GetAwaiter().GetResult();
        if (seat.IsPlaying && !seat.Away && ++seat.Missed >= _options.MissedTurns) seat.Away = true;
        Run(seat, choice);
    }

    private void Run(Seat seat, MatchCommand command)
    {
        MoveError error = _match!.Run(Array.IndexOf(Seats, seat), command);
        if (error != MoveError.None) throw new Refused(error.ToString());
        foreach (Seat s in Seats) s.SawScore = false;
        Publish();
    }

    /// <summary>Stores the new position first, then tells everybody.</summary>
    private void Publish()
    {
        IReadOnlyList<GameEvent> events = _match!.TakeEvents();
        MatchEngine engine = _match.Engine;
        if (engine.IsOver) Settle(engine.Result);
        else _store.SaveMatch(MatchId!, Describe(), SaveText(_match));
        SetClock(events.Sum(ShowMs) * _options.AnimationScale);
        foreach (string player in Players) SendGame(player, events, false);
        if (_settled)
        {
            foreach (Seat seat in Seats.Where(s => s.Left)) (seat.AccountId, seat.Name, seat.Left) = (null, null, false);
            foreach (Seat seat in Seats) seat.Ready = seat.IsBot;
            Touch();
        }
        SendRoom();
    }

    private void Settle(MatchResult result)
    {
        if (result.Winner == MatchResult.Draw) _store.Refund(MatchId!);
        else
        {
            (int prize, int rake) = _economy.Payout(Entry, Settings.Players);
            string[] paid = Seats.Where((s, i) => MatchSettings.SideOf(i) == result.Winner && s.IsPlaying).Select(s => s.AccountId!).ToArray();
            Finisher[] players = _started.Select((id, i) => (id, i)).Where(p => p.id != null)
                .Select(p => new Finisher(p.id!, MatchSettings.SideOf(p.i) == result.Winner && !Seats[p.i].Left, _match!.SeepsBySeat[p.i])).ToArray();
            _store.Settle(MatchId!, prize, rake, paid, players);
        }
        _settled = true;
    }

    private void SetClock(double showMs)
    {
        MatchEngine engine = _match!.Engine;
        Seat seat = Seats[engine.CurrentSeat];
        double wait = engine.Phase == MatchPhase.DealScored ? _options.ScoreSeconds * 1000.0
            : seat.IsPlaying && !seat.Away ? _options.TurnSeconds * 1000.0 : _options.BotDelayMs;
        _actAt = _time.GetUtcNow().AddMilliseconds(showMs + wait);
        // Bots use the time the phones need for the animation. A choice for an earlier position is dropped.
        _choice = !_settled && (engine.IsPlaying || engine.Phase == MatchPhase.Bidding) && (!seat.IsPlaying || seat.Away) ? _think(_match.BotChoice()) : null;
        TellTurn();
    }

    /// <summary>A notification for a player who left the app, once until they are back.</summary>
    private void TellTurn()
    {
        MatchEngine engine = _match!.Engine;
        Seat seat = Seats[engine.CurrentSeat];
        if (_settled || engine.Phase is MatchPhase.DealScored or MatchPhase.Over || !seat.IsPlaying || seat.Away || seat.WasTold || _isConnected(seat.AccountId!)) return;
        seat.WasTold = true;
        _tellTurn(seat.AccountId!);
    }

    /// <summary>About how long the phones animate an event, so nobody's time runs while they are still watching.</summary>
    private static double ShowMs(GameEvent e) => e.Kind switch
    {
        GameEventKind.DealStarted => 1800,
        GameEventKind.Redeal => 2200,
        GameEventKind.BidMade => 1000,
        GameEventKind.CardPlayed => 500,
        GameEventKind.CardsDealt => e.Value == 2 ? 2500 : 1000,
        GameEventKind.Seep => 1800,
        GameEventKind.Leftovers => 900,
        GameEventKind.TurnChanged => 0,
        _ => 350,
    };

    // ---- Messages ----

    /// <summary>Shows a ready-made message to everybody at the table who did not block the sender.</summary>
    public void Say(string id, TableTalk message)
    {
        int seat = Array.IndexOf(Seats, SeatOf(id));
        _said.Enqueue((id, message, _time.GetUtcNow()));
        if (_said.Count > KeptMessages) _said.Dequeue();
        foreach (string other in Players.Where(p => p == id || !_store.HasBlocked(p, id)).ToArray())
            _send(other, new JsonObject { ["push"] = "said", ["seat"] = seat, ["message"] = message });
    }

    /// <summary>The latest messages of one person, such as "14:03:07 HaHa".</summary>
    public string SaidBy(string id) => string.Join(", ", _said.Where(s => s.Id == id).TakeLast(10).Select(s => $"{s.At:HH:mm:ss} {s.Message}"));

    /// <summary>The person in a seat, for blocking or reporting them.</summary>
    public string PersonAt(string asker, int seat)
    {
        SeatOf(asker);
        string? person = seat >= 0 && seat < Seats.Length ? Seats[seat].AccountId : null;
        return person == null || person == asker ? throw new Refused("badRequest") : person;
    }

    public JsonObject DescribeFor(string id) => new()
    {
        ["code"] = Code,
        ["settings"] = GameCodec.Encode(Settings),
        ["entry"] = Entry,
        ["prize"] = _economy.Payout(Entry, Settings.Players).Prize,
        ["seat"] = Array.IndexOf(Seats, SeatOf(id)),
        ["playing"] = IsRunning,
        ["quick"] = IsPublic,
        ["over"] = IsPublic && _match != null && !IsRunning,
        ["bots"] = Entry == 0 || (Entry <= _economy.BotEntryMax && Players.All(p => _store.Find(p)!.Coins < _economy.BotBalanceMax)),
        ["botsInMs"] = IsPublic && _match == null ? (long)Math.Max(0, (_opened.AddSeconds(_options.QuickSeconds) - _time.GetUtcNow()).TotalMilliseconds) : 0,
        ["seats"] = DescribeSeats(),
    };

    /// <summary>Only this player's own hand is ever put into the message. Null when there is no match to show.</summary>
    public JsonObject? GameFor(string id, IReadOnlyList<GameEvent> events, bool resync)
    {
        if (_match == null) return null;
        var game = new JsonObject
        {
            ["match"] = MatchId,
            ["state"] = GameCodec.Encode(TableSnapshot.For(_match.Engine, Array.IndexOf(Seats, SeatOf(id)))),
            ["players"] = DescribeSeats(),
            ["msLeft"] = (long)Math.Max(0, (_actAt - _time.GetUtcNow()).TotalMilliseconds),
            ["events"] = events.Select(GameCodec.Encode),
            ["resync"] = resync,
            ["turnSeconds"] = _options.TurnSeconds,
            ["proof"] = _match.Proof(),
        };
        if (_settled) game["coinChange"] = _store.CoinChange(MatchId!, id);
        return game;
    }

    private IEnumerable<JsonObject> DescribeSeats() => Seats.Select(s => new JsonObject
    {
        ["name"] = s.Name,
        ["avatar"] = s.Avatar,
        ["stats"] = s.IsPlaying ? DescribeStats(_store.Find(s.AccountId!)!.Stats) : null,
        ["bot"] = s.IsBot || s.Left,
        ["host"] = s.AccountId != null && s.AccountId == HostId,
        ["ready"] = s.Ready,
        ["away"] = s.IsPlaying && (s.Away || !_isConnected(s.AccountId!)),
    }).ToArray();

    public static JsonObject DescribeStats(PlayerStats s) =>
        new() { ["games"] = s.Games, ["wins"] = s.Wins, ["leaves"] = s.Leaves, ["bestStreak"] = s.BestStreak, ["seeps"] = s.Seeps };

    private void SendRoom()
    {
        foreach (string player in Players) _send(player, new JsonObject { ["push"] = "room", ["room"] = DescribeFor(player) });
    }

    private void SendGame(string id, IReadOnlyList<GameEvent> events, bool resync) => _send(id, new JsonObject { ["push"] = "game", ["game"] = GameFor(id, events, resync) });

    // ---- Saving ----

    /// <summary>Who sits where, for after a restart of the server.</summary>
    private string Describe() => new JsonObject
    {
        ["code"] = Code,
        ["entry"] = Entry,
        ["host"] = HostId,
        ["secret"] = _secret,
        ["seats"] = Seats.Select(s => new JsonObject { ["id"] = s.AccountId, ["name"] = s.Name, ["avatar"] = s.Avatar, ["left"] = s.Left }),
    }.ToString();

    private string SaveText(HostedMatch match) => MatchText.Encode(match.Save(Seats.Select(s => s.Name!)));

    /// <summary>Null when the stored match cannot be continued.</summary>
    public static Room? Restore(StoredMatch stored, Services services, IRandomSource rng)
    {
        JsonObject? o = Json.Parse(stored.Room);
        SavedMatch? saved = MatchText.Decode(stored.Save);
        HostedMatch? match = saved == null || o == null ? null : HostedMatch.Resume(saved, o.Text("secret") ?? "", rng);
        JsonObject[] seats = o?.Objects("seats") ?? [];
        if (o == null || match == null || seats.Length != match.Engine.Settings.Players) return null;
        var room = new Room(o.Text("code"), match.Engine.Settings, o.Int("entry"), services) { HostId = o.Text("host"), MatchId = stored.Id, _match = match, _secret = o.Text("secret") ?? "" };
        for (int i = 0; i < seats.Length; i++)
            (room.Seats[i].AccountId, room.Seats[i].Name, room.Seats[i].Avatar, room.Seats[i].Left) = (seats[i].Text("id"), seats[i].Text("name"), seats[i].Int("avatar"), seats[i].Flag("left"));
        room._started = room.Seats.Select(s => s.AccountId).ToArray();
        room.SetClock(0);
        return room;
    }

    // ---- Helpers ----

    private Seat SeatOf(string id) => Seats.FirstOrDefault(s => s.AccountId == id && !s.Left) ?? throw new Refused("noRoom");

    private void CheckHost(string id)
    {
        if (HostId != id) throw new Refused("notHost");
    }

    private void CheckCoins(Account account, bool withBots)
    {
        if (account.Coins < (_economy.TableOf(Entry)?.MinCoins ?? Entry)) throw new Refused("noCoins");
        if (withBots && Entry > 0 && (Entry > _economy.BotEntryMax || account.Coins >= _economy.BotBalanceMax)) throw new Refused("botLimit");
    }

    private static void Sit(Seat seat, Account account) =>
        (seat.AccountId, seat.Name, seat.Avatar) = (account.Id, account.Name, account.Avatar);

    private void PickHost()
    {
        if (!Players.Contains(HostId)) HostId = Players.FirstOrDefault(_isConnected) ?? Players.FirstOrDefault();
    }

    /// <summary>Where coins are at stake, everybody has to agree again when the table changes.</summary>
    private void LobbyChanged()
    {
        foreach (Seat seat in Seats) seat.Ready = seat.IsBot || (Entry == 0 && seat.IsPlaying);
        Touch();
        SendRoom();
    }

    private void Touch() => _lastUsed = _time.GetUtcNow();
}
