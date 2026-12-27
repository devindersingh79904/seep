using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Profile;
using Seep.Core.Randomness;
using Seep.Core.Session;
using Seep.Core.Table;
using Seep.Core.Tutorial;
using Seep.Persistence;

namespace Seep.Core.Tests
{
    public sealed class SessionTests
    {
        private static SeatConfig[] Seats(int players, params int[] humans) => Enumerable.Range(0, players)
            .Select(s => humans.Contains(s) ? SeatConfig.Human("P" + s) : SeatConfig.Computer("B" + s, BotLevel.Easy)).ToArray();

        /// <summary>One step of the loop a screen runs. Humans play random legal moves.</summary>
        private static void Step(GameSession s, IRandomSource rng)
        {
            switch (s.Phase)
            {
                case SessionPhase.Replaying: Assert.That(s.TryNextEvent(out _), Is.True); break;
                case SessionPhase.BotTurn: s.PlayBotTurn(); break;
                case SessionPhase.PrivacyShield: s.ConfirmShield(); break;
                case SessionPhase.DealOver: Assert.That(s.NextDeal(), Is.EqualTo(MoveError.None)); break;
                case SessionPhase.HumanTurn:
                    Assert.That(s.Engine.Phase == MatchPhase.Bidding ? s.MakeBid(Rig.Pick(s.Engine.LegalBids(), rng)) : s.Play(Rig.Pick(s.Engine.LegalMoves(), rng)), Is.EqualTo(MoveError.None));
                    break;
            }
        }

        private static IEnumerable<TestCaseData> HumanSeats() => new[]
        {
            new TestCaseData(2, new[] { 0, 1 }), new TestCaseData(4, new[] { 0, 1 }), new TestCaseData(4, new[] { 0, 2 }),
            new TestCaseData(4, new[] { 0, 1, 3 }), new TestCaseData(4, new[] { 0, 1, 2, 3 }),
        };

        [TestCaseSource(nameof(HumanSeats))]
        public void PassAndPlayNeverShowsAnotherPlayersCards(int players, int[] humans)
        {
            var rng = new SeededRandomSource(4);
            var s = new GameSession(new MatchSettings(players), Seats(players, humans), rng);
            int shields = 0, turns = 0;
            while (s.Phase != SessionPhase.Over)
            {
                if (s.Phase == SessionPhase.PrivacyShield)
                {
                    shields++;
                    Assert.That(s.VisibleSeat, Is.EqualTo(GameSession.Nobody), "everything is hidden while the phone changes hands");
                    Assert.That(s.Play(Move.Throw(Rig.C("AS"))), Is.EqualTo(MoveError.NotYourTurn));
                }
                if (s.Phase == SessionPhase.HumanTurn)
                {
                    turns++;
                    Assert.That(s.VisibleSeat, Is.EqualTo(s.Engine.CurrentSeat));
                    if (turns % 5 == 0)
                    {
                        s.HideHands();
                        Assert.That((s.Phase, s.VisibleSeat), Is.EqualTo((SessionPhase.PrivacyShield, GameSession.Nobody)));
                    }
                }
                Step(s, rng);
            }
            Assert.That(s.VisibleSeat, Is.EqualTo(GameSession.Nobody));
            Assert.That((shields > 10, turns > 10), Is.EqualTo((true, true)));
        }

        [Test]
        public void ASoloPlayerSeesOnlyTheirOwnHandAndNoShield([Values(2, 4)] int players)
        {
            var rng = new SeededRandomSource(8);
            var s = new GameSession(new MatchSettings(players), Seats(players, 0), rng);
            while (s.Phase != SessionPhase.Over)
            {
                Assert.That(s.Phase, Is.Not.EqualTo(SessionPhase.PrivacyShield));
                Assert.That(s.VisibleSeat, Is.Zero);
                Step(s, rng);
            }
        }

        [Test]
        public void EveryMatchCanBeSavedAndResumedAfterEveryCommand([Values(2, 4)] int players, [Values] HouseRule houses)
        {
            var rng = new SeededRandomSource(21);
            SeatConfig[] seats = Seats(players, 0, 1);
            var s = new GameSession(new MatchSettings(players, MatchMode.Baazi, houses, dealer: 1), seats, rng);
            int saves = 0;
            s.Moved += () =>
            {
                var data = new SaveData { Match = s.Save(77) };
                Assert.That(SaveCodec.TryDecode(SaveCodec.Encode(data), out SaveData read), Is.True);
                Assert.That(GameSession.TryResume(read.Match, read.Match.Seats, new SeededRandomSource(99), null, out GameSession again), Is.True);
                Assert.That(Rig.State(again.Engine), Is.EqualTo(Rig.State(s.Engine)));
                Assert.That((read.Match.PlayedSeconds, again.Phase), Is.Not.EqualTo((77, SessionPhase.Replaying)));
                saves++;
            };
            for (int i = 0; i < 700 && s.Phase != SessionPhase.Over; i++) Step(s, rng);
            Assert.That(saves, Is.GreaterThan(48));
        }

        [Test]
        public void ASaveThatBreaksTheRulesIsNotResumed()
        {
            var rng = new SeededRandomSource(3);
            var s = new GameSession(new MatchSettings(4), Seats(4, 0), rng);
            while (s.Engine.PlayCount < 6) Step(s, rng);
            SavedMatch good = s.Save(0);
            bool Resumes(IEnumerable<IReadOnlyList<Card>> decks, IEnumerable<MatchCommand> commands) =>
                GameSession.TryResume(new SavedMatch(good.Settings, good.Seats, decks, commands, 0), good.Seats, rng, null, out _);
            Assert.That(Resumes(good.Decks, good.Commands), Is.True);
            Assert.That(Resumes(good.Decks, good.Commands.Skip(1)), Is.False);
            Assert.That(Resumes(good.Decks, good.Commands.Append(good.Commands[2])), Is.False);
            Assert.That(Resumes(good.Decks.Append(Deck.All), good.Commands), Is.False);
            Assert.That(Resumes(new[] { Deck.All.Take(51).ToArray() }, good.Commands), Is.False);
            Assert.That(Resumes(Array.Empty<IReadOnlyList<Card>>(), good.Commands), Is.False);
        }

        [Test]
        public void ConcedingDropsWaitingAnimationsAndCountsAsALoss()
        {
            var s = new GameSession(new MatchSettings(4), Seats(4, 0), new SeededRandomSource(1));
            s.Concede();
            Assert.That((s.Phase, s.Engine.Result.Winner), Is.EqualTo((SessionPhase.Over, 1)));
        }

        [Test]
        public void TheTutorialTeachesEveryStepWithRealMoves()
        {
            var t = new TutorialMatch("You", "Teacher");
            var kinds = new HashSet<MoveKind>();
            int seeps = 0;
            for (int guard = 0; !t.IsFinished; guard++)
            {
                Assert.That(guard, Is.LessThan(500));
                switch (t.Session.Phase)
                {
                    case SessionPhase.Replaying:
                        t.Session.TryNextEvent(out GameEvent e);
                        if (e.Kind == GameEventKind.Seep) seeps++;
                        break;
                    case SessionPhase.BotTurn: t.Session.PlayBotTurn(); break;
                    case SessionPhase.HumanTurn when t.Step == 1:
                        Assert.That(t.Teaches(11), Is.True);
                        Assert.That(t.Session.MakeBid(11), Is.EqualTo(MoveError.None));
                        break;
                    case SessionPhase.HumanTurn:
                        Assert.That(t.Session.Engine.LegalMoves(), Does.Contain(t.Lesson), "step " + t.Step + ": " + t.Lesson);
                        kinds.Add(t.Lesson.Kind);
                        t.Session.Play(t.Lesson);
                        break;
                }
            }
            while (t.Session.TryNextEvent(out GameEvent e)) if (e.Kind == GameEventKind.Seep) seeps++;
            Assert.That(kinds, Is.EquivalentTo(new[] { MoveKind.Build, MoveKind.Capture, MoveKind.Cement, MoveKind.Raise, MoveKind.Throw }));
            Assert.That((seeps, t.Session.Engine.SeepsOf(0)), Is.EqualTo((1, 1)));
        }

        [Test]
        public void EveryHandFitsASmallPhoneWithTouchableCards()
        {
            foreach (float room in new[] { 304f, 344, 374, 544, 640, 828 })
            {
                float scale = HandLayout.For(1, room).Scale, height = HandLayout.For(1, room).Height;
                float width = HandLayout.CardWidth * scale, tall = HandLayout.CardHeight * scale;
                Assert.That(width, Is.GreaterThanOrEqualTo(47), "wide enough for a finger");
                for (int count = 0; count <= 12; count++)
                {
                    HandLayout l = HandLayout.For(count, room);
                    Assert.That((l.Positions.Count, l.Scale, l.Height), Is.EqualTo((count, scale, height)), "cards keep their size");
                    Assert.That(l.Positions.All(p => p.X >= -0.01f && p.Y >= 0 && p.X + width <= room + 0.01f && p.Y + tall <= height + 0.01f), Is.True, "inside");
                    for (int i = 0; i < count; i++)
                        for (int k = i + 1; k < count; k++)
                            Assert.That(l.Positions[k].X - l.Positions[i].X >= 47 || l.Positions[k].Y - l.Positions[i].Y >= 47 || l.Positions[i].X - l.Positions[k].X >= width - 0.01f || l.Positions[i].X >= l.Positions[k].X + 47, Is.True, "the corner with the rank stays free");
                }
            }
        }
    }

    public sealed class ProfileAndSaveTests
    {
        private string _folder;

        private string SavePath => Path.Combine(_folder, "seep.save");

        [SetUp]
        public void MakeFolder() => _folder = Directory.CreateTempSubdirectory("seep-test-").FullName;

        [TearDown]
        public void RemoveFolder() => Directory.Delete(_folder, true);

        private static MatchResult Result(int winner, EndReason reason = EndReason.Score, int points = 60) =>
            new MatchResult(winner, reason, new[] { new DealScore(1, new[] { points, 100 - points }, new[] { 50, 0 }, new[] { 1, 0 }, 0) });

        [Test]
        public void StatisticsCountWinsLossesDrawsAndStreaks()
        {
            var p = new PlayerProfile();
            foreach (int winner in new[] { 0, 0, MatchResult.Draw, 1, 1, 0 }) p.Record(Result(winner), 0);
            Assert.That((p.Games, p.Wins, p.WinStreak, p.BestStreak, p.LossStreak, p.WorstStreak, p.Seeps, p.BestDeal), Is.EqualTo((6, 3, 1, 2, 0, 2, 6, 110)));
            p.Record(Result(1, EndReason.Conceded), 0);
            Assert.That((p.Conceded, p.WinStreak, p.LossStreak), Is.EqualTo((1, 0, 1)));
            p.Name = "Asha";
            p.ResetStats();
            Assert.That((p.Games, p.BestDeal, p.WinPercent(), p.Name), Is.EqualTo((0, 0, 0.0, "Asha")));
        }

        [Test]
        public void EverythingSurvivesARestart()
        {
            var data = new SaveData();
            data.Profile.Name = "Asha";
            data.Profile.Record(Result(0), 0);
            GameSettings s = data.Settings;
            (s.Language, s.Theme, s.Sound, s.Vibration, s.ReduceMotion, s.FourColourCards) = (Language.Punjabi, TableTheme.Royal, false, false, true, true);
            (s.CardBack, s.Fast, s.TutorialOffered, s.UnderNineLoses, s.Notifications) = (CardBackStyle.Emerald, true, true, false, false);
            (s.Players, s.Mode, s.Houses, s.Level) = (2, MatchMode.Normal, HouseRule.FixTwo, BotLevel.Hard);
            (s.SortByValue, s.OnlineAccepted) = (!s.SortByValue, true);
            (s.Look, s.LargeText, s.Hints, s.TipsSeen, s.AskFirst, s.OnlineTab, s.Entry) = (Look.Light, true, false, 5, true, true, 1000);
            s.Muted.AddRange(new[] { "Bela", "Ravi K" });
            Assert.That(new FileSaveStore(SavePath).Save(data), Is.True);
            SaveData read = new FileSaveStore(SavePath).Load();
            foreach (var property in typeof(GameSettings).GetProperties()) Assert.That(property.GetValue(read.Settings), Is.EqualTo(property.GetValue(s)), property.Name);
            foreach (var property in typeof(PlayerProfile).GetProperties()) Assert.That(property.GetValue(read.Profile), Is.EqualTo(property.GetValue(data.Profile)), property.Name);
        }

        [Test]
        public void ADamagedFileFallsBackToTheLastGoodOne()
        {
            var store = new FileSaveStore(SavePath);
            var data = new SaveData();
            data.Profile.Games = 1;
            store.Save(data);
            data.Profile.Games = 2;
            store.Save(data);
            File.WriteAllText(SavePath, File.ReadAllText(SavePath).Replace("games=2", "games=9"));
            Assert.That(store.Load().Profile.Games, Is.EqualTo(1));
            File.WriteAllText(SavePath + ".bak", "rubbish");
            Assert.That(store.Load().Profile.Games, Is.Zero);
        }

        [Test]
        public void ADamagedMatchNeverCostsTheProfile()
        {
            var session = new GameSession(new MatchSettings(4), new[] { SeatConfig.Human("A"), SeatConfig.Computer("B", BotLevel.Easy), SeatConfig.Computer("C", BotLevel.Hard), SeatConfig.Computer("D", BotLevel.Medium) }, new SeededRandomSource(1));
            var data = new SaveData { Match = session.Save(5) };
            data.Profile.Games = 4;
            string text = SaveCodec.Encode(data);
            foreach ((string from, string to) in new[] { ("match.players=4", "match.players=3"), ("match.kind1=Easy", "match.kind1=Robot"), ("match.dealer=0", "match.dealer=7"), ("match.decks=1", "match.decks=2"), ("match.mode=Baazi", "match.mode=5") })
            {
                Assert.That(text, Does.Contain(from));
                Assert.That(SaveCodec.TryDecode(Resign(text.Replace(from, to)), out SaveData read), Is.True);
                Assert.That((read.Match, read.Profile.Games), Is.EqualTo(((SavedMatch)null, 4)), to);
            }
        }

        /// <summary>Recomputes the checksum, as if a buggy version had written the file.</summary>
        private static string Resign(string text)
        {
            string body = text.Substring(0, text.LastIndexOf("checksum=", StringComparison.Ordinal));
            uint hash = 2166136261;
            foreach (byte b in System.Text.Encoding.UTF8.GetBytes(body)) hash = unchecked((hash ^ b) * 16777619);
            return body + "checksum=" + hash.ToString("x8") + "\n";
        }
    }
}
