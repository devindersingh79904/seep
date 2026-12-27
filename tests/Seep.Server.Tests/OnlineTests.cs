using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Session;

namespace Seep.Server.Tests
{
    /// <summary>End to end: the app's own client against the real server over real connections.</summary>
    public sealed class OnlineTests
    {
        private static readonly MatchSettings Two = new(2, MatchMode.Normal), Four = new(4, MatchMode.Normal);

        private static async Task<Phone[]> Table(Rig rig, MatchSettings settings, int humans, int entry = 500, bool start = true)
        {
            Phone[] phones = Enumerable.Range(0, humans).Select(i => rig.NewPhone("P" + i)).ToArray();
            foreach (Phone p in phones) await p.Connect();
            Assert.That(await phones[0].Ask(d => phones[0].Client.CreateRoom(settings, entry, humans == 1, d)), Is.EqualTo("ok"));
            foreach (Phone p in phones.Skip(1))
            {
                Assert.That(await p.Ask(d => p.Client.JoinRoom(phones[0].Client.Room.Code, d)), Is.EqualTo("ok"));
            }
            if (!start) return phones;
            for (int seat = humans; seat < settings.Players && humans > 1; seat++) phones[0].Client.SetBot(seat, true);
            await Phone.Until(phones, () => phones[0].Client.Room.IsFull);
            foreach (Phone p in phones.Skip(1)) p.Client.SetReady(true);
            await Phone.Until(phones, () => phones[0].Client.Room.Seats.All(s => s.IsHost || s.IsReady));
            Assert.That(await phones[0].Ask(phones[0].Client.StartGame), Is.EqualTo("ok"));
            await Phone.Until(phones, () => phones.All(p => p.Game != null));
            return phones;
        }

        private static Task PlayOut(params Phone[] phones) => Phone.Until(phones, () =>
        {
            foreach (Phone p in phones) p.PlayRandomly();
            return phones.All(p => p.Game != null && p.Game.Phase == SessionPhase.Over);
        }, 60);

        [Test]
        public async Task EveryKindOfTableIsPlayedToTheEndAndPaid([Values(2, 4)] int players, [Values] MatchMode mode, [Values] HouseRule houses, [Values(1, 2, 4)] int humans)
        {
            if (humans > players) Assert.Ignore("more people than seats");
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, new MatchSettings(players, mode, houses), humans);
            Assert.That(phones.Select(p => p.Coins), Is.All.EqualTo(9500), "the entry is taken at the start and shown at once");
            await PlayOut(phones);
            int winner = phones[0].Game.State.Result.Winner;
            foreach (Phone p in phones)
            {
                Assert.That(p.Game.State.Result.Winner, Is.EqualTo(winner));
                Assert.That(p.Game.State.Deals.All(d => d.CardPoints.Sum() == 100), Is.True);
                long change = winner == MatchResult.Draw ? 0 : winner == p.Game.State.Seat % 2 ? 500 : -500;
                Assert.That((p.Game.CoinChange, p.Coins), Is.EqualTo(((long?)change, 10000 + change)));
            }
            Assert.That(rig.Store.FindLedgerFault(), Is.Null);
            Assert.That(rig.Store.RunningMatches(), Is.Empty);
        }

        [Test]
        public async Task TheSameTableCanPlayAgain()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, Two, 2);
            await PlayOut(phones);
            string first = phones[0].Game.Id;
            foreach (Phone p in phones) p.Client.CloseGame();
            Assert.That(await phones[0].Ask(phones[0].Client.StartGame), Is.EqualTo("notReady"));
            phones[1].Client.SetReady(true);
            await Phone.Until(phones, () => phones[0].Client.Room.Seats[1].IsReady);
            Assert.That(await phones[0].Ask(phones[0].Client.StartGame), Is.EqualTo("ok"));
            await Phone.Until(phones, () => phones.All(p => p.Game != null));
            Assert.That(phones[0].Game.Id, Is.Not.EqualTo(first));
            await PlayOut(phones);
            Assert.That(phones.Sum(p => p.Coins), Is.EqualTo(20000));
        }

        /// <summary>Reads every raw message one phone receives during a match and checks that nothing about other hands or coins is in it.</summary>
        [Test]
        public async Task NobodyIsSentOtherPeoplesCardsOrCoins([Values(2, 4)] int players)
        {
            await using Rig rig = await Rig.Start();
            Phone host = await rig.NewPhone("Host").Connect();
            await host.Ask(d => host.Client.CreateRoom(new MatchSettings(players, MatchMode.Normal), 500, false, d));
            using RawPhone spy = await RawPhone.Open(rig);
            await spy.Ask(new JsonObject { ["do"] = "hello", ["name"] = "Spy", ["version"] = Protocol.Version });
            Assert.That((await spy.Ask(new JsonObject { ["do"] = "join", ["code"] = host.Client.Room.Code })).Flag("ok"), Is.True);
            await host.Until(() => !host.Client.Room.Seats[1].IsFree);
            for (int seat = 2; seat < players; seat++) host.Client.SetBot(seat, true);
            await host.Until(() => host.Client.Room.IsFull);
            await spy.Ask(new JsonObject { ["do"] = "ready", ["ready"] = true });
            await host.Until(() => host.Client.Room.Seats[1].IsReady);
            Assert.That(await host.Ask(host.Client.StartGame), Is.EqualTo("ok"));

            int checkedStates = 0;
            var shown = new HashSet<string>();
            for (bool over = false; !over;)
            {
                host.Client.Update();
                host.PlayRandomly();
                Task<JsonObject> next = spy.Hear();
                while (!next.IsCompleted)
                {
                    host.Client.Update();
                    host.PlayRandomly();
                    await Task.Delay(1);
                }
                JsonObject message = await next;
                string text = spy.Heard[^1];
                Assert.That(message, Is.Not.Null);
                if (message.Object("game") is not { } game) continue;
                TableSnapshot state = GameCodec.DecodeState(game.Object("state"));
                foreach (GameEvent e in game.Objects("events").Select(GameCodec.DecodeEvent)) shown.UnionWith(e.Cards.Concat(e.Table.Cards).Select(c => c.ToString()));
                shown.UnionWith(state.Table.Cards.Concat(state.Hand).Select(c => c.ToString()));
                Assert.That(state.Seat, Is.EqualTo(1));
                foreach (Card card in Deck.All)
                    if (!shown.Contains(card.ToString())) Assert.That(text, Does.Not.Match("[\"/,]" + card + "[\"/,]"), card + " is hidden and must not be sent");
                checkedStates++;
                over = state.IsOver;
                if (!state.IsMyTurn) continue;
                MatchCommand command = state.Phase == MatchPhase.Bidding ? MatchCommand.OfBid(state.LegalBids[0]) : MatchCommand.OfMove(Seep.Core.Table.MoveRules.Legal(state.Turn)[0]);
                await spy.Say(Envelope.Request(1, null, new JsonObject { ["do"] = "act", ["match"] = game.Text("match"), ["deal"] = state.DealNumber, ["plays"] = state.PlayCount, ["command"] = command.ToString() }).ToString());
            }
            Assert.That(checkedStates, Is.GreaterThan(48));
            string id = host.Client.Account.Id;
            Assert.That(spy.Heard, Has.None.Contains(id), "another player's account number is private");
            foreach (string text in spy.Heard)
                if (Envelope.Open(Json.Parse(text)) is { } m) Assert.That(m.Object("room")?.ToString() + m.Object("game")?.Objects("players").Length, Does.Not.Contain("coins"));
        }

        [Test]
        public async Task WrongCommandsAreRefusedAndChangeNothing()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, Two, 2);
            Phone waiting = phones.Single(p => !p.Game.State.IsMyTurn), playing = phones.Single(p => p.Game.State.IsMyTurn);
            string match = playing.Game.Id;
            JsonObject Act(string command, int plays = 0, string id = null) => new() { ["do"] = "act", ["match"] = id ?? match, ["deal"] = 1, ["plays"] = plays, ["command"] = command };
            Assert.That(await waiting.Send(Act("Bid:9")), Is.EqualTo("NotYourTurn"));
            Assert.That(await playing.Send(Act("Bid:8")), Is.EqualTo("BidNotAllowed"));
            Assert.That(await playing.Send(Act("Throw/KS/0/0/")), Is.EqualTo("WrongPhase"));
            Assert.That(await playing.Send(Act("nonsense")), Is.EqualTo("badRequest"));
            Assert.That(await playing.Send(Act("Bid:9", 5)), Is.EqualTo("stale"));
            Assert.That(await playing.Send(Act("Bid:9", 0, "other")), Is.EqualTo("stale"));
            Assert.That(await playing.Send(new JsonObject { ["do"] = "prize", ["amount"] = 1000000 }), Is.EqualTo("badRequest"));
            await PlayOut(phones);
            Assert.That(phones.Sum(p => p.Coins), Is.EqualTo(20000));
        }

        [Test]
        public async Task ADoubleTapPlaysOnce()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, Two, 2);
            Phone p = phones.Single(x => x.Game.State.IsMyTurn);
            var bid = new JsonObject { ["do"] = "act", ["match"] = p.Game.Id, ["deal"] = 1, ["plays"] = 0, ["command"] = "Bid:" + p.Game.State.LegalBids[0] };
            JsonObject first = null, second = null;
            p.Client.Ask(bid, a => first = a);
            p.Client.Ask(Json.Parse(bid.ToString()), a => second = a);
            await p.Until(() => first != null && second != null);
            Assert.That((Phone.Error(first), Phone.Error(second)), Is.EqualTo(("ok", "WrongPhase")));
        }

        [Test]
        public async Task JoiningChecksTheCodeTheSeatsAndTheCoins()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, Two, 2, start: false);
            string code = phones[0].Client.Room.Code;
            Assert.That(code, Does.Match("^[2-9BCDFGHJKMNP-TV-Z]{6}$"));
            Phone late = await rig.NewPhone("Late").Connect();
            Assert.That(await late.Ask(d => late.Client.JoinRoom("ZZZZZZ", d)), Is.EqualTo("noRoom"));
            Assert.That(await late.Ask(d => late.Client.JoinRoom(null, d)), Is.EqualTo("noRoom"));
            Assert.That(await late.Ask(d => late.Client.JoinRoom(code, d)), Is.EqualTo("roomFull"));
            phones[1].Client.LeaveRoom();
            await Phone.Until(phones, () => phones[0].Client.Room.Seats[1].IsFree);
            rig.Store.StartMatch("spend", "", "", 9600, 2, [late.Client.Account.Id]);
            Assert.That(await late.Ask(d => late.Client.JoinRoom(code, d)), Is.EqualTo("noCoins"));
            Assert.That(await phones[1].Ask(d => phones[1].Client.JoinRoom(RoomState.Pretty(code).ToLowerInvariant() + " ", d)), Is.EqualTo("ok"), "typed with a dash, a space and small letters");
            Assert.That(await phones[1].Ask(d => phones[1].Client.CreateRoom(Two, 500, false, d)), Is.EqualTo("inRoom"));
            Assert.That(await late.Ask(d => late.Client.CreateRoom(Two, 123, false, d)), Is.EqualTo("badRequest"));
        }

        [Test]
        public async Task GuessingCodesIsSlowedDown()
        {
            await using Rig rig = await Rig.Start(("Server:JoinsPerMinute", "3"));
            Phone p = await rig.NewPhone().Connect();
            var errors = new List<string>();
            for (int i = 0; i < 4; i++) errors.Add(await p.Ask(d => p.Client.JoinRoom("ZZZZZZ", d)));
            Assert.That(errors, Is.EqualTo(new[] { "noRoom", "noRoom", "noRoom", "tooMany" }));
        }

        [Test]
        public async Task SeatsBotsAndHostWorkInTheLobby()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, Four, 2, start: false);
            Phone host = phones[0], guest = phones[1];
            guest.Client.TakeSeat(2);
            await Phone.Until(phones, () => host.Client.Room.Seats[2].Name == "P1" && guest.Client.Room.MySeat == 2);
            Assert.That(await guest.Send(new JsonObject { ["do"] = "seat", ["seat"] = 0 }), Is.EqualTo("seatTaken"));
            Assert.That(await guest.Send(new JsonObject { ["do"] = "bot", ["seat"] = 1, ["bot"] = true }), Is.EqualTo("notHost"));
            Assert.That(await host.Ask(host.Client.StartGame), Is.EqualTo("notFull"));
            host.Client.SetBot(1, true);
            host.Client.SetBot(3, true);
            await Phone.Until(phones, () => host.Client.Room.IsFull);
            Phone friend = await rig.NewPhone("Friend").Connect();
            Assert.That(await friend.Ask(d => friend.Client.JoinRoom(host.Client.Room.Code, d)), Is.EqualTo("ok"), "a person takes the place of a bot");
            host.Client.LeaveRoom();
            await Phone.Until([guest, friend, host], () => guest.Client.Room.Seats[0].IsFree && friend.Client.Room.IAmHost && host.Client.Room == null);
        }

        [Test]
        public async Task BotTablesAreLimited()
        {
            await using Rig rig = await Rig.Start();
            Phone p = await rig.NewPhone().Connect();
            Assert.That(await p.Ask(d => p.Client.CreateRoom(Two, 1000, true, d)), Is.EqualTo("botLimit"));
            Assert.That(p.Client.Room, Is.Null);
            rig.Store.CreditPurchase(p.Client.Account.Id, "x", 90_000);
            Assert.That(await p.Ask(d => p.Client.CreateRoom(Two, 500, true, d)), Is.EqualTo("botLimit"));
            Assert.That(await p.Ask(d => p.Client.CreateRoom(Two, 1000, false, d)), Is.EqualTo("ok"));
        }

        [Test]
        public async Task AFreeTableServerPlaysWithoutCoins()
        {
            await using Rig rig = await Rig.Start(("Economy:Tables:0:Entry", "0"), ("Economy:Tables:0:MinCoins", "0"));
            Phone[] phones = await Table(rig, Two, 1, 0);
            await PlayOut(phones);
            Assert.That((phones[0].Coins, phones[0].Game.CoinChange), Is.EqualTo((10000, (long?)0)));
        }

        [Test]
        public async Task QuickPlayBringsStrangersTogether()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = { rig.NewPhone("A"), rig.NewPhone("B"), rig.NewPhone("C") };
            foreach (Phone p in phones) await p.Connect();
            Assert.That(await phones[0].Ask(d => phones[0].Client.QuickPlay(Two, 500, d)), Is.EqualTo("ok"));
            Assert.That(await phones[2].Ask(d => phones[2].Client.QuickPlay(new MatchSettings(2, MatchMode.Baazi), 500, d)), Is.EqualTo("ok"));
            Assert.That(phones[2].Client.Room.Code, Is.Not.EqualTo(phones[0].Client.Room.Code), "another kind of game");
            Assert.That(await phones[1].Ask(d => phones[1].Client.QuickPlay(Two, 500, d)), Is.EqualTo("ok"));
            Phone[] pair = phones[..2];
            await Phone.Until(pair, () => pair.All(p => p.Game != null));
            Assert.That(pair[0].Game.Players.Select(s => s.Name), Is.EqualTo(new[] { "A", "B" }));
            await PlayOut(pair);
            Assert.That(pair.Sum(p => p.Coins), Is.EqualTo(20000));
            Assert.That(pair.Select(p => p.Client.Account.Stats.Games), Is.All.EqualTo(1));
            // The room, with the other player's new record, arrives a moment after the own account.
            await Phone.Until(pair, () => pair[0].Client.Room.Seats[1].Stats.Games == 1);
            Assert.That(pair[0].Client.Room.Seats[1].Stats.Games, Is.EqualTo(1), "players see each other's record");
            Assert.That(pair.All(p => p.Client.Room.IsOver), "a quick table is for one match");
            pair[0].Client.LeaveRoom();
            await Phone.Until(pair, () => pair[0].Client.Room == null);
            Assert.That(await pair[0].Ask(d => pair[0].Client.QuickPlay(Two, 500, d)), Is.EqualTo("ok"), "and the next one can be looked for at once");
            Assert.That((pair[0].Client.Room.IsOver, pair[0].Client.Account.Stats.Leaves), Is.EqualTo((false, 0)));
        }

        [Test]
        public async Task SomebodyGoneFromTheLobbyDoesNotBlockTheOthers([Values(0, 60)] int seconds)
        {
            await using Rig rig = await Rig.Start(("Server:LobbyAwaySeconds", seconds.ToString()));
            Phone[] phones = await Table(rig, Two, 2, start: false);
            Phone host = phones[0], guest = phones[1];
            host.Client.Disconnect();
            if (seconds == 0) await guest.Until(() => guest.Client.Room.Seats[0].IsFree && guest.Client.Room.IAmHost);
            else
            {
                await guest.Until(() => guest.Client.Room.Seats[0].IsAway);
                await Task.Delay(400);
                await guest.Send(new JsonObject { ["do"] = "ready", ["ready"] = true });
                Assert.That((guest.Client.Room.Seats[0].IsFree, guest.Client.Room.IAmHost), Is.EqualTo((false, false)), "a short absence costs nothing");
            }
        }

        [Test]
        public async Task QuickPlayStartsWithBotsWhenNobodyComes([Values(2, 4)] int players)
        {
            await using Rig rig = await Rig.Start(("Server:QuickSeconds", "1"));
            Phone p = await rig.NewPhone("Alone").Connect();
            Assert.That(await p.Ask(d => p.Client.QuickPlay(new MatchSettings(players, MatchMode.Normal), 500, d)), Is.EqualTo("ok"));
            await p.Until(() => p.Game != null);
            Assert.That(p.Game.Players.Count(s => s.IsBot), Is.EqualTo(players - 1), "bots are always marked");
            await PlayOut(p);
        }

        [Test]
        public async Task QuickPlayWithoutBotsKeepsWaiting()
        {
            await using Rig rig = await Rig.Start(("Server:QuickSeconds", "0"));
            Phone p = await rig.NewPhone("Alone").Connect();
            Assert.That(await p.Ask(d => p.Client.QuickPlay(Two, 1000, d)), Is.EqualTo("ok"));
            await Task.Delay(400);
            await p.Send(new JsonObject { ["do"] = "ready", ["ready"] = true });
            Assert.That((p.Game, p.Client.Room.Seats[1].IsFree, p.Coins), Is.EqualTo(((RemoteGame)null, true, 10000)));
        }

        [Test]
        public async Task PlayersCanCheckThatTheShuffleWasFixedBeforehand([Values(2, 4)] int players)
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, new MatchSettings(players, MatchMode.Baazi), 2);
            var checks = new HashSet<ShuffleCheck>();
            await Phone.Until(phones, () =>
            {
                foreach (Phone p in phones)
                {
                    if (p.Game.Phase == SessionPhase.DealOver || p.Game.State.IsOver) checks.Add(p.Game.Shuffle);
                    p.PlayRandomly();
                }
                return phones.All(p => p.Game.Phase == SessionPhase.Over);
            }, 60);
            Assert.That(checks, Is.EqualTo(new[] { ShuffleCheck.Fair }));
        }

        [Test]
        public void AChangedDeckIsNoticed()
        {
            var deck = Deck.All.ToList();
            string promise = ShuffleProof.Fingerprint("s", deck);
            Card[] mine = { deck[0], deck[8] };
            Assert.That(ShuffleProof.Check(promise, "s", deck, Four, 0, 0, mine), Is.EqualTo(ShuffleCheck.Fair));
            Assert.That(ShuffleProof.Check(promise, "s", deck, Four, 1, 0, mine), Is.EqualTo(ShuffleCheck.Broken), "I hold cards that this deck gives to somebody else");
            (deck[20], deck[30]) = (deck[30], deck[20]);
            Assert.That(ShuffleProof.Check(promise, "s", deck, Four, 0, 0, mine), Is.EqualTo(ShuffleCheck.Broken));
        }

        [Test]
        public async Task MessagesReachTheTableUnlessBlocked()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, Two, 2);
            var heard = new List<(int, TableTalk)>();
            phones[1].Client.Said += (seat, message) => heard.Add((seat, message));
            Assert.That(await phones[0].Ask(d => phones[0].Client.Say(TableTalk.MyHouse, d)), Is.EqualTo("ok"));
            await Phone.Until(phones, () => heard.Count == 1);
            Assert.That(heard[0], Is.EqualTo((0, TableTalk.MyHouse)));
            Assert.That(await phones[1].Ask(d => phones[1].Client.Block(0, d)), Is.EqualTo("ok"));
            Assert.That(phones[1].Client.Account.Blocked, Is.EqualTo(new[] { "P0" }));
            await phones[0].Ask(d => phones[0].Client.Say(TableTalk.Sorry, d));
            await phones[1].Ask(d => phones[1].Client.Rename("P1", 0, d));
            Assert.That(heard, Has.Count.EqualTo(1));
            Assert.That(await phones[1].Ask(d => phones[1].Client.Unblock(0, d)), Is.EqualTo("ok"));
            Assert.That(phones[1].Client.Account.Blocked, Is.Empty);
        }

        [Test]
        public async Task TooManyMessagesHaveToWaitAlsoAfterReconnecting()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, Two, 2);
            var heard = new List<TableTalk>();
            phones[1].Client.Said += (_, message) => heard.Add(message);
            Phone sender = phones[0];
            foreach (TableTalk talk in new[] { TableTalk.HaHa, TableTalk.HaHa, TableTalk.FaceLaugh, TableTalk.Sweep }) Assert.That(await sender.Ask(d => sender.Client.Say(talk, d)), Is.EqualTo("ok"));
            JsonObject refused = await sender.Answer(d => sender.Client.Say(TableTalk.Sorry, d));
            Assert.That((Phone.Error(refused), refused.Int("wait")), Is.EqualTo(("tooMany", 10)).Or.EqualTo(("tooMany", 9)));
            sender.Client.Disconnect();
            await sender.Connect();
            Assert.That(await sender.Ask(d => sender.Client.Say(TableTalk.Sorry, d)), Is.EqualTo("tooMany"), "connecting again does not help");
            if (sender.Game.Phase == SessionPhase.HumanTurn || phones[1].Game.Phase == SessionPhase.HumanTurn) foreach (Phone p in phones) p.PlayRandomly();
            rig.Time.Offset += TimeSpan.FromSeconds(10);
            Assert.That(await sender.Ask(d => sender.Client.Say(TableTalk.Sorry, d)), Is.EqualTo("ok"));
            await Phone.Until(phones, () => heard.Count == 4);
            Assert.That(heard, Is.EqualTo(new[] { TableTalk.HaHa, TableTalk.FaceLaugh, TableTalk.Sweep, TableTalk.Sorry }), "the repeated one was dropped");
        }

        /// <summary>Two people and two bots: the room starts with one tap of the host.</summary>
        [Test]
        public async Task TheHostStartsWithBotsOnTheFreeSeats()
        {
            await using Rig rig = await Rig.Start(("Economy:Tables:0:Entry", "0"), ("Economy:Tables:0:MinCoins", "0"));
            Phone host = await rig.NewPhone("P0").Connect(), guest = await rig.NewPhone("P1").Connect();
            Assert.That(await host.Ask(d => host.Client.CreateRoom(Four, 0, false, d)), Is.EqualTo("ok"));
            Assert.That(await guest.Ask(d => guest.Client.JoinRoom(host.Client.Room.Code, d)), Is.EqualTo("ok"));
            await Phone.Until([host, guest], () => host.Client.Room.Seats[1].IsReady);
            Assert.That(await guest.Ask(d => guest.Client.StartGame(true, d)), Is.EqualTo("notHost"));
            Assert.That(await host.Ask(d => host.Client.StartGame(true, d)), Is.EqualTo("ok"));
            await Phone.Until([host, guest], () => host.Game != null && guest.Game != null);
            Assert.That(host.Game.Players.Select(p => p.IsBot), Is.EqualTo(new[] { false, false, true, true }));
            Assert.That(host.Game.Players.Select(p => p.Name).Distinct().Count(), Is.EqualTo(4));
            await PlayOut([host, guest]);
        }

        [Test]
        public async Task CoinsAtStakeNeedEverybodysYesAndDearTablesNoBots()
        {
            await using Rig rig = await Rig.Start();
            Phone host = await rig.NewPhone("P0").Connect(), guest = await rig.NewPhone("P1").Connect();
            Assert.That(await host.Ask(d => host.Client.CreateRoom(Four, 500, false, d)), Is.EqualTo("ok"));
            Assert.That(host.Client.Room.AllowsBots, Is.True);
            await guest.Ask(d => guest.Client.JoinRoom(host.Client.Room.Code, d));
            Assert.That(await host.Ask(d => host.Client.StartGame(true, d)), Is.EqualTo("notReady"));
            guest.Client.SetReady(true);
            await Phone.Until([host, guest], () => host.Client.Room.Seats[1].IsReady);
            Assert.That(await host.Ask(d => host.Client.StartGame(true, d)), Is.EqualTo("ok"));
            Phone rich = await rig.NewPhone("P2").Connect();
            Assert.That(await rich.Ask(d => rich.Client.CreateRoom(Two, 1000, false, d)), Is.EqualTo("ok"));
            Assert.That(rich.Client.Room.AllowsBots, Is.False);
            Assert.That(await rich.Ask(d => rich.Client.StartGame(true, d)), Is.EqualTo("botLimit"));
            Assert.That(rich.Client.Room.Seats[1].IsFree, Is.True, "nothing changed");
        }

        [Test]
        public async Task ReportsAreKeptAndBlockedPeopleAreNotSeatedTogether()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, Two, 2, start: false);
            Assert.That(await phones[1].Ask(d => phones[1].Client.Report(0, ReportReason.Cheating, d)), Is.EqualTo("ok"));
            Assert.That(await phones[1].Ask(d => phones[1].Client.Report(1, ReportReason.Cheating, d)), Is.EqualTo("badRequest"), "not oneself");
            await phones[0].Ask(d => phones[0].Client.Say(TableTalk.HaHa, d));
            for (int i = 0; i < 2; i++) Assert.That(await phones[1].Ask(d => phones[1].Client.Report(0, ReportReason.Spam, d)), Is.EqualTo("ok"));
            IReadOnlyList<(string Reason, string Messages)> kept = rig.Store.ReportsAbout(phones[0].Client.Account.Id);
            Assert.That(kept.Select(r => r.Reason), Is.EqualTo(new[] { "Cheating", "Spam" }), "the same report twice counts once");
            Assert.That(kept[1].Messages, Does.EndWith(" HaHa"));
            await phones[1].Ask(d => phones[1].Client.Block(0, d));
            foreach (Phone p in phones) p.Client.LeaveRoom();
            await Phone.Until(phones, () => phones.All(p => p.Client.Room == null));
            foreach (Phone p in phones) Assert.That(await p.Ask(d => p.Client.QuickPlay(Two, 500, d)), Is.EqualTo("ok"));
            Assert.That(phones[0].Client.Room.Code, Is.Not.EqualTo(phones[1].Client.Room.Code));
        }

        // ---- Leaving and lost connections ----

        [Test]
        public async Task LeavingATwoPlayerMatchLosesIt()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, Two, 2);
            phones[0].Game.Concede();
            await Phone.Until(phones, () => phones[1].Game.State.IsOver && phones[0].Client.Room == null && phones[1].Coins == 10500);
            Assert.That((phones[0].Coins, phones[1].Game.State.Result.Reason), Is.EqualTo((9500, EndReason.Conceded)));
            Assert.That((phones[0].Client.Account.Stats.Games, phones[0].Client.Account.Stats.Leaves), Is.EqualTo((1, 1)));
        }

        [Test]
        public async Task ALeaverWinsNothingAndABotFinishes()
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                await using Rig rig = await Rig.Start();
                Phone[] phones = await Table(rig, Four, 4);
                phones[2].Game.Concede();
                await Phone.Until(phones, () => phones[2].Client.Room == null);
                Phone[] rest = [phones[0], phones[1], phones[3]];
                await PlayOut(rest);
                Assert.That(rig.Store.Find(phones[2].Client.Account.Id).Coins, Is.EqualTo(9500));
                if (rest[0].Game.State.Result.Winner != 0) continue;
                Assert.That(phones[0].Coins, Is.EqualTo(10500), "the partner still gets their own half");
                return;
            }
            Assert.Fail("the leaver's side never won");
        }

        [Test]
        public async Task ABotPlaysForSomebodyWhoIsAwayUntilTheyReturn()
        {
            await using Rig rig = await Rig.Start(("Server:TurnSeconds", "1"));
            Phone[] phones = await Table(rig, Two, 2);
            Phone gone = phones[1], here = phones[0];
            gone.Client.Disconnect();
            await Phone.Until([here], () =>
            {
                here.PlayRandomly();
                return here.Game.State.PlayCount >= 12 && here.Game.Players[1].IsAway;
            });
            Assert.That(here.Game.State.HandCounts[here.Game.State.Seat], Is.LessThanOrEqualTo(12));
            await gone.Connect();
            await Phone.Until(phones, () => !here.Game.Players[1].IsAway);
            Assert.That(gone.Game.State.PlayCount, Is.GreaterThanOrEqualTo(12), "the returning phone sees where the match stands");
            await PlayOut(phones);
            Assert.That(phones.Sum(p => p.Coins), Is.EqualTo(20000));
        }

        [Test]
        public async Task SomebodyWhoLeftTheAppIsToldOnceThatItIsTheirTurn()
        {
            await using Rig rig = await Rig.Start(("Server:MissedTurns", "50"), ("Server:TurnSeconds", "1"));
            Phone[] phones = await Table(rig, Two, 2);
            Phone gone = phones[1], here = phones[0];
            Assert.That(gone.Client.PushSetup.Text("senderId"), Is.EqualTo("2"));
            Assert.That(gone.Client.PushSetup.ToString(), Does.Not.Contain("PRIVATE").And.Not.Contain("push@"), "secrets stay on the server");
            Assert.That(await gone.Ask(d => gone.Client.SetPushToken("phone-1", d)), Is.EqualTo("ok"));
            async Task PlayOn(int plays) => await Phone.Until([here], () =>
            {
                here.PlayRandomly();
                return here.Game.State.PlayCount >= plays;
            }, 40);
            await PlayOn(1);
            Assert.That(rig.Notified, Is.Empty, "nobody left");
            gone.Client.Disconnect();
            await PlayOn(8);
            await here.Until(() => rig.Notified.Count > 0);
            Assert.That(rig.Notified, Is.EqualTo(new[] { "phone-1 turn" }), "once, however many turns pass");
            await gone.Connect();
            Assert.That(await gone.Ask(d => gone.Client.SetPushToken(null, d)), Is.EqualTo("ok"));
            gone.Client.Disconnect();
            await PlayOn(12);
            Assert.That(rig.Notified, Has.Count.EqualTo(1), "switched off");
        }

        [Test]
        public async Task ServersWithoutFirebaseSendNoNotifications()
        {
            await using Rig rig = await Rig.Start(("Push:PrivateKey", ""));
            Phone phone = await rig.NewPhone().Connect();
            Assert.That(phone.Client.PushSetup, Is.Null);
        }

        [Test]
        public async Task AMatchSurvivesARestartOfTheServer([Values(2, 4)] int players)
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, new MatchSettings(players, MatchMode.Baazi), 2);
            await Phone.Until(phones, () =>
            {
                foreach (Phone p in phones) p.PlayRandomly();
                return phones[0].Game.State.PlayCount >= 9;
            });
            await rig.StopServer();
            int plays = 0;
            await Phone.Until(phones, () => phones.All(p => p.Client.Connection == ConnectionState.Lost));
            plays = phones[0].Game.State.PlayCount;
            await rig.StartServer();
            await Phone.Until(phones, () => phones.All(p => p.Client.Connection == ConnectionState.Online));
            Assert.That(phones[0].Game.State.PlayCount, Is.GreaterThanOrEqualTo(plays));
            await PlayOut(phones);
            Assert.That(rig.Store.FindLedgerFault(), Is.Null);
            Assert.That(phones.Sum(p => p.Coins), players == 2 ? Is.EqualTo(20000) : Is.EqualTo(21000).Or.EqualTo(20000).Or.EqualTo(19000));
        }

        [Test]
        public async Task AMatchThatCannotGoOnIsRefunded()
        {
            await using Rig rig = await Rig.Start();
            Phone[] phones = await Table(rig, Two, 2);
            string match = phones[0].Game.Id;
            rig.Store.SaveMatch(match, "{}", "damaged");
            await rig.StopServer();
            await rig.StartServer();
            await Phone.Until(phones, () => phones.All(p => p.Client.Connection == ConnectionState.Online && p.Game == null && p.Client.Room == null));
            Assert.That(phones.Select(p => p.Coins), Is.All.EqualTo(10000));
        }

        // ---- Accounts ----

        [Test]
        public async Task AGuestComesBackWithTheSameAccount()
        {
            await using Rig rig = await Rig.Start();
            Phone p = await rig.NewPhone("Asha").Connect();
            await p.Ask(p.Client.ClaimDaily);
            Assert.That((p.Coins, p.Client.Account.IsGuest, p.Client.Account.CanClaimDaily), Is.EqualTo((10500, true, false)));
            Assert.That(await p.Ask(p.Client.ClaimDaily), Is.EqualTo("alreadyClaimed"));
            Phone again = await rig.NewPhone("Other", p.Client.Token).Connect();
            Assert.That((again.Client.Account.Id, again.Client.Account.Name, again.Coins), Is.EqualTo((p.Client.Account.Id, "Asha", 10500)));
        }

        [Test]
        public async Task FacebookKeepsTheCoinsAndWorksOnAnotherPhone()
        {
            await using Rig rig = await Rig.Start();
            Phone old = await rig.NewPhone("Asha").Connect();
            await old.Ask(old.Client.ClaimDaily);
            JsonObject begin = await old.Answer(d => old.Client.BeginLogin("facebook", d));
            string code = await rig.LogInWithBrowser(begin.Text("url"));
            Assert.That(await old.Ask(d => old.Client.FinishLogin(code, false, d)), Is.EqualTo("ok"));
            Assert.That((old.Client.Account.IsGuest, old.Coins), Is.EqualTo((false, 10500)));

            Phone fresh = await rig.NewPhone("New").Connect();
            string guest = fresh.Client.Account.Id;
            begin = await fresh.Answer(d => fresh.Client.BeginLogin("facebook", d));
            code = await rig.LogInWithBrowser(begin.Text("url"));
            JsonObject asked = await fresh.Answer(d => fresh.Client.FinishLogin(code, false, d));
            Assert.That((asked.Object("other").Text("name"), asked.Object("other").Number("coins"), fresh.Client.Account.Id), Is.EqualTo(("Asha", 10500L, guest)), "the player is asked first");
            Assert.That(await fresh.Ask(d => fresh.Client.FinishLogin(code, true, d)), Is.EqualTo("ok"));
            Assert.That((fresh.Client.Account.Id, fresh.Coins), Is.EqualTo((old.Client.Account.Id, 10500)), "balances are not added");
            await old.Until(() => old.WasSignedOut);
            Assert.That(old.Client.Token, Is.Null, "only one phone at a time");
            Assert.That(rig.Store.Find(guest), Is.Null);
            Assert.That(await fresh.Ask(d => fresh.Client.FinishLogin(code, true, d)), Is.EqualTo("loginExpired"), "a code works once");
        }

        [Test]
        public async Task GoogleLoginWorksTheSameWay()
        {
            await using Rig rig = await Rig.Start();
            Phone p = await rig.NewPhone("Asha").Connect();
            Assert.That(p.Client.Logins, Is.EqualTo(new[] { "facebook", "google" }));
            JsonObject begin = await p.Answer(d => p.Client.BeginLogin("google", d));
            Assert.That(await p.Ask(async d => p.Client.FinishLogin(await rig.LogInWithBrowser(begin.Text("url")), false, d)), Is.EqualTo("ok"));
            Assert.That(p.Client.Account.Providers, Is.EqualTo(new[] { "google" }));
            Assert.That(rig.Store.FindByLogin("google", "google-7"), Is.EqualTo(p.Client.Account.Id));
        }

        [Test]
        public async Task ALoginThatIsNotSetUpIsNotOffered()
        {
            await using Rig rig = await Rig.Start(("Logins:facebook:ClientId", ""), ("Logins:google:ClientId", ""));
            Phone p = await rig.NewPhone("Asha").Connect();
            Assert.That(p.Client.Logins, Is.Empty);
            Assert.That(await p.Ask(d => p.Client.BeginLogin("google", d)), Is.EqualTo("noLogin"));
        }

        [Test]
        public async Task ALoginCodeIsWorthlessToAnybodyElse()
        {
            await using Rig rig = await Rig.Start();
            Phone victim = await rig.NewPhone("Victim").Connect(), thief = await rig.NewPhone("Thief").Connect();
            JsonObject begin = await victim.Answer(d => victim.Client.BeginLogin("facebook", d));
            string code = await rig.LogInWithBrowser(begin.Text("url"));
            Assert.That(await thief.Ask(d => thief.Client.FinishLogin(code, true, d)), Is.EqualTo("loginExpired"));
            Assert.That(await rig.LogInWithBrowser(begin.Text("url")), Is.Null, "the login link works once");
            rig.Time.Offset = TimeSpan.FromMinutes(11);
            Assert.That(await victim.Ask(d => victim.Client.FinishLogin(code, false, d)), Is.EqualTo("loginExpired"));
            Assert.That(await victim.Ask(d => victim.Client.BeginLogin("myspace", d)), Is.EqualTo("noLogin"));
        }

        [Test]
        public async Task AnAccountCanBeDeletedInTheAppAndOnTheWeb()
        {
            await using Rig rig = await Rig.Start();
            Phone p = await rig.NewPhone("Asha").Connect();
            string id = p.Client.Account.Id;
            await p.Ask(p.Client.DeleteAccount);
            Assert.That((p.WasSignedOut, p.Client.Token, rig.Store.Find(id)), Is.EqualTo((true, (string)null, (Account)null)));

            Phone second = await rig.NewPhone("Ravi").Connect();
            JsonObject begin = await second.Answer(d => second.Client.BeginLogin("facebook", d));
            await second.Ask(async d => second.Client.FinishLogin(await rig.LogInWithBrowser(begin.Text("url")), false, d));
            HttpResponseMessage start = await rig.Browser.GetAsync(rig.Url + "/delete/facebook");
            HttpResponseMessage back = await rig.Browser.GetAsync(start.Headers.Location);
            string page = await rig.Browser.GetStringAsync(back.Headers.Location!.ToString().Replace("http://seep.test", rig.Url));
            string code = page.Substring(page.IndexOf("value='", StringComparison.Ordinal) + 7, 48);
            HttpResponseMessage done = await rig.Browser.PostAsync(rig.Url + "/delete", new FormUrlEncodedContent(new Dictionary<string, string> { ["code"] = code }));
            Assert.That(await done.Content.ReadAsStringAsync(), Does.Contain("Account deleted"));
            await second.Until(() => second.WasSignedOut);
        }

        [Test]
        public async Task FacebookCanAskForDeletionWithItsSignatureOnly()
        {
            await using Rig rig = await Rig.Start();
            Phone p = await rig.NewPhone("Asha").Connect();
            JsonObject begin = await p.Answer(d => p.Client.BeginLogin("facebook", d));
            string code = await rig.LogInWithBrowser(begin.Text("url"));
            await p.Ask(d => p.Client.FinishLogin(code, false, d));
            async Task<HttpStatusCode> Post(string secret)
            {
                string body = Url64(Encoding.UTF8.GetBytes("{\"user_id\":\"fb-1\"}"));
                string signature = Url64(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body)));
                return (await rig.Browser.PostAsync(rig.Url + "/facebook/delete", new FormUrlEncodedContent(new Dictionary<string, string> { ["signed_request"] = signature + "." + body }))).StatusCode;
            }
            Assert.That(await Post("wrong"), Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(rig.Store.Find(p.Client.Account.Id), Is.Not.Null);
            Assert.That(await Post("app-secret"), Is.EqualTo(HttpStatusCode.OK));
            await p.Until(() => p.WasSignedOut);
        }

        private static string Url64(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        [Test]
        public async Task ARequestCanBeFollowedThroughBothLogs()
        {
            await using Rig rig = await Rig.Start();
            var lines = new List<(string Text, string Correlation, string User)>();
            using var client = new OnlineClient(new Uri(rig.Url.Replace("http", "ws") + "/play"), null, (_, text, correlation, user, file, _) => lines.Add((text, correlation, user)));
            client.Connect("Asha");
            JsonObject answer = null;
            bool asked = false;
            for (int i = 0; i < 4000 && answer == null; i++)
            {
                client.Update();
                // Asked once: on a slow machine the answer, and with it the log line, takes several rounds.
                if (client.Account != null && !asked)
                {
                    asked = true;
                    client.JoinRoom("ZZZZZZ", a => answer = a);
                }
                await Task.Delay(1);
            }
            (string text, string correlation, string user) = lines.Single(l => l.Text.StartsWith("join"));
            Assert.That(text, Does.Match(@"^join 404 noRoom \d+ms$"));
            Assert.That(user, Is.EqualTo(client.Account.Id));
            Assert.That(rig.Log.ToString(), Does.Match($@"(?m)^\[\d{{4}}-\d\d-\d\d\] \[\d\d:\d\d:\d\d\.\d{{3}} IST\] \[INFO\] \[{correlation}\] \[{user}\] \[Hub\.cs:\d+\] join 404 noRoom [\d.]+ms\r?$"));
            Assert.That(rig.Log.ToString(), Does.Not.Contain(client.Token), "sign-in keys never reach the log");
        }

        [Test]
        public async Task EveryAnswerHasTheSameShape()
        {
            await using Rig rig = await Rig.Start();
            using RawPhone phone = await RawPhone.Open(rig);
            await phone.Ask(new JsonObject { ["do"] = "hello", ["version"] = 1 });
            await phone.Ask(new JsonObject { ["do"] = "start" });
            JsonObject good = Json.Parse(phone.Heard[0]), bad = Json.Parse(phone.Heard[1]);
            Assert.That((good.Int("status"), good.Text("correlationId"), good.Has("data"), good.Has("error")), Is.EqualTo((200, "0badcafe", true, false)));
            Assert.That((bad.Int("status"), bad.Object("error").Text("code"), bad.Object("error").Text("message")), Is.EqualTo((404, "noRoom", "There is no such room.")));
            await phone.Say("{\"id\":5,\"action\":\"evil\\n[2026]\",\"correlationId\":\"x\\ny\",\"data\":{}}");
            await phone.Hear();
            Assert.That(rig.Log.ToString(), Does.Contain("unknown 400 badRequest").And.Not.Contain("evil"), "nobody can write lines into the log");
        }

        [Test]
        public async Task CoinHistoryComesInPages()
        {
            await using Rig rig = await Rig.Start();
            Phone p = await rig.NewPhone().Connect();
            for (int i = 0; i < 44; i++) rig.Store.CreditPurchase(p.Client.Account.Id, "o" + i, 1);
            var pages = new List<CoinHistory>();
            async Task Open(string cursor)
            {
                int before = pages.Count;
                p.Client.ShowHistory(cursor, pages.Add);
                await p.Until(() => pages.Count > before);
            }
            await Open(null);
            await Open(pages[0].Next);
            await Open(pages[1].Next);
            await Open(pages[2].Previous);
            await Open("older:x");
            Assert.That(pages.Select(x => x?.Items.Count), Is.EqualTo(new int?[] { 20, 20, 5, 20, null }));
            Assert.That((pages[0].Previous, pages[2].Next, pages[2].Items[^1].Type), Is.EqualTo(((string)null, (string)null, "signup_bonus")));
            Assert.That(pages[3].Items.Select(x => x.Balance), Is.EqualTo(pages[1].Items.Select(x => x.Balance)));
        }

        [Test, Repeat(5)]
        public async Task BadConnectionsAreTurnedAway()
        {
            await using Rig rig = await Rig.Start(("Server:GuestsPerHourAndAddress", "2"));
            using (RawPhone rude = await RawPhone.Open(rig))
            {
                await rude.Say("not json");
                Assert.That(await rude.Hear(), Is.Null);
            }
            using (RawPhone early = await RawPhone.Open(rig)) Assert.That((await early.Ask(new JsonObject { ["do"] = "daily" })).Text("error"), Is.EqualTo("signedOut"));
            using (RawPhone old = await RawPhone.Open(rig)) Assert.That((await old.Ask(new JsonObject { ["do"] = "hello", ["version"] = 0 })).Text("error"), Is.EqualTo("update"));
            using (RawPhone forged = await RawPhone.Open(rig)) Assert.That((await forged.Ask(new JsonObject { ["do"] = "hello", ["version"] = 1, ["token"] = "x" })).Text("error"), Is.EqualTo("signedOut"));
            using (RawPhone big = await RawPhone.Open(rig))
            {
                await big.Say("{\"action\":\"" + new string('x', 9000) + "\"}");
                Assert.That(await big.Hear(), Is.Null);
            }
            await rig.NewPhone().Connect();
            await rig.NewPhone().Connect();
            using RawPhone third = await RawPhone.Open(rig);
            Assert.That((await third.Ask(new JsonObject { ["do"] = "hello", ["version"] = 1 })).Text("error"), Is.EqualTo("tooMany"));
        }

        private static string WhatsNew(string language) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "whatsnew", "whatsnew-" + language));

        [Test]
        public async Task ThePagesAnswer()
        {
            await using Rig rig = await Rig.Start();
            foreach ((string path, string text) in new[] { ("/", "Seep"), ("/privacy", "Who can see what"), ("/terms", "Who may play"), ("/delete", "Continue with Facebook"), ("/r/K7M4QX", "K7M-4QX"), ("/whatsnew", WhatsNew("en-IN")), ("/whatsnew?lang=Hindi", WhatsNew("hi-IN")), ("/whatsnew?lang=Punjabi", WhatsNew("pa")), ("/whatsnew?lang=../terms.md", WhatsNew("en-IN")), ("/health", "\"status\":200"), ("/r/<script>", "SCR-IPT") })
                Assert.That(await rig.Browser.GetStringAsync(rig.Url + path), Does.Contain(text), path);
            Assert.That(await rig.Browser.GetStringAsync(rig.Url + "/auth/facebook/callback?state=x&code=y"), Does.Contain("did not work"));
        }
    }
}
