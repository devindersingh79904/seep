using Seep.Core.Cards;
using Seep.Core.Table;
using static Seep.Core.Tests.Rig;

namespace Seep.Core.Tests
{
    /// <summary>Capturing, throwing and houses (game-rules.md sections 5 and 6). Seat 0 plays, seat 2 is the partner.</summary>
    public sealed class MoveTests
    {
        private static void Allowed(TurnContext turn, Move move)
        {
            Assert.That(MoveRules.Validate(turn, move), Is.EqualTo(MoveError.None), move.ToString());
            Assert.That(MoveRules.Legal(turn), Does.Contain(move));
        }

        private static void Refused(TurnContext turn, Move move, MoveError reason)
        {
            Assert.That(MoveRules.Validate(turn, move), Is.EqualTo(reason), move.ToString());
            Assert.That(MoveRules.Legal(turn), Does.Not.Contain(move));
        }

        private static TableState After(TurnContext turn, Move move)
        {
            Allowed(turn, move);
            return turn.Table.Apply(move, turn.Seat, turn.Partner);
        }

        // ---- Capture and throw ----

        [Test]
        public void ACaptureTakesEverySeparateGroup()
        {
            TurnContext turn = Turn("8S KH", Lay("5H 3C 6D 2S 8D"));
            Assert.That(MoveRules.Legal(turn, C("8S")).Where(m => !m.IsHouseMove), Is.EqualTo(new[] { Move.Capture(C("8S"), Cs("5H 3C 6D 2S 8D")) }));
            Assert.That(After(turn, Move.Capture(C("8S"), Cs("5H 3C 6D 2S 8D"))).IsEmpty, Is.True);
        }

        [Test]
        public void NoCompleteGroupMayBeLeftBehind()
        {
            TurnContext turn = Turn("8S", Lay("5H 3C 6D 2S 8D"));
            Refused(turn, Move.Capture(C("8S"), Cs("8D")), MoveError.LeftBehind);
            Refused(turn, Move.Capture(C("8S"), Cs("5H 3C")), MoveError.LeftBehind);
        }

        [Test]
        public void GroupsThatShareACardAreAChoice()
        {
            TurnContext turn = Turn("JS", Lay("2H 3C 5D 6S"));
            Assert.That(MoveRules.Legal(turn), Is.EquivalentTo(new[] { Move.Capture(C("JS"), Cs("5D 6S")), Move.Capture(C("JS"), Cs("2H 3C 6S")) }));
        }

        [Test]
        public void ACaptureTakesTheHouseAndTheGroups()
        {
            TurnContext turn = Turn("JS 4H", Lay("2H 4C 6D 9S", House(11, "10H AC", 1)));
            Assert.That(MoveRules.Legal(turn, C("JS")).Where(m => !m.IsHouseMove), Is.EqualTo(new[] { Move.Capture(C("JS"), Cs("2H 9S")) }));
            TableState after = After(turn, Move.Capture(C("JS"), Cs("2H 9S")));
            Assert.That((after.Houses.Count, string.Join(" ", after.Loose)), Is.EqualTo((0, "4C 6D")));
            Assert.That(turn.Table.TakenBy(Move.Capture(C("JS"), Cs("2H 9S"))), Is.EquivalentTo(Cs("2H 9S 10H AC")));
            Refused(turn, Move.Capture(C("JS")), MoveError.LeftBehind);
        }

        [Test]
        public void AHouseIsNeverPartOfASum()
        {
            TurnContext turn = Turn("QS", Lay("3C", House(9, "5H 4C", 1)));
            Assert.That(MoveRules.Legal(turn), Is.EqualTo(new[] { Move.Throw(C("QS")) }));
            Refused(turn, Move.Capture(C("QS"), Cs("3C")), MoveError.WrongTotal);
            Refused(turn, Move.Capture(C("QS"), Cs("5H 4C 3C")), MoveError.CardNotOnTable);
        }

        [Test]
        public void ACardIsThrownOnlyWhenItCapturesNothing()
        {
            Allowed(Turn("7S", Lay("5H 3C")), Move.Throw(C("7S")));
            Refused(Turn("8S", Lay("5H 3C")), Move.Throw(C("8S")), MoveError.MustPickUp);
            Refused(Turn("9S", Lay("", House(9, "5H 4C", 1))), Move.Throw(C("9S")), MoveError.MustPickUp);
            Refused(Turn("7S", Lay("5H 3C")), Move.Of(MoveKind.Throw, C("7S"), Cs("5H"), 0, 0), MoveError.WrongTotal);
        }

        [Test]
        public void WrongCardsAreRefused()
        {
            TurnContext turn = Turn("8S", Lay("5H 3C 4D"));
            Refused(turn, Move.Capture(C("8D"), Cs("5H 3C")), MoveError.CardNotInHand);
            Refused(turn, Move.Capture(C("8S"), Cs("6H 2C")), MoveError.CardNotOnTable);
            Refused(turn, Move.Capture(C("8S"), Cs("4D 4D")), MoveError.CardNotOnTable);
            Refused(turn, Move.Capture(C("8S"), Cs("5H 4D")), MoveError.WrongTotal);
            Refused(turn, Move.Capture(C("8S")), MoveError.LeftBehind);
            Refused(Turn("8S", Lay("5H")), Move.Capture(C("8S")), MoveError.WrongTotal);
        }

        [Test]
        public void AThrownCardMayLeaveGroupsWorthAHouse()
        {
            TableState after = After(Turn("4H", Lay("8D", House(12, "QH", 1))), Move.Throw(C("4H")));
            Assert.That(after.Loose, Is.EqualTo(Cs("8D 4H")));
        }

        // ---- Build ----

        [Test]
        public void BuildingNeedsTheMatchingCardAfterThePlay()
        {
            House built = After(Turn("7S 9H", Lay("2C KD")), Move.Build(C("7S"), 9, Cs("2C"))).HouseOf(9);
            Assert.That((built.IsPakka, built.Owners.Single()), Is.EqualTo((false, 0)));
            Refused(Turn("7S 8H", Lay("2C KD")), Move.Build(C("7S"), 9, Cs("2C")), MoveError.NeedCard);
        }

        [Test]
        public void HousesAreWorthNineToThirteen()
        {
            Refused(Turn("5S 8H", Lay("3C")), Move.Build(C("5S"), 8, Cs("3C")), MoveError.HouseValue);
            Refused(Turn("KS KH", Lay("AC")), Move.Build(C("KS"), 14, Cs("AC")), MoveError.HouseValue);
            Allowed(Turn("QS KH", Lay("AC")), Move.Build(C("QS"), 13, Cs("AC")));
        }

        [Test]
        public void ACardOnItsOwnValueMakesAPakkaHouseAtOnce()
        {
            House built = After(Turn("KS KH", Lay("KC 4D")), Move.Build(C("KS"), 13, Cs("KC"))).HouseOf(13);
            Assert.That((built.IsPakka, built.Sets.Count), Is.EqualTo((true, 2)));
            Refused(Turn("KS 2H", Lay("KC 4D")), Move.Build(C("KS"), 13, Cs("KC")), MoveError.NeedCard);
        }

        [Test]
        public void EveryGroupOfTheSameValueJoinsANewHouse()
        {
            TurnContext turn = Turn("8H JS", Lay("3C 5D 6S JD 2H"));
            House built = After(turn, Move.Build(C("8H"), 11, Cs("3C 5D 6S JD"))).HouseOf(11);
            Assert.That(built.Sets.Count, Is.EqualTo(3));
            Refused(turn, Move.Build(C("8H"), 11, Cs("3C")), MoveError.LeftBehind);
            Refused(turn, Move.Build(C("8H"), 11, Cs("3C 5D")), MoveError.WrongTotal);
        }

        [Test]
        public void ASecondHouseOfTheSameValueCannotBeBuilt() =>
            Refused(Turn("7S 9H", Lay("2C", House(9, "5H 4C", 1))), Move.Build(C("7S"), 9, Cs("2C")), MoveError.NoSuchHouse);

        // ---- Fix House 2 ----

        [Test]
        public void FixHouseTwoStopsOnlyAThirdHouse()
        {
            TableState two = Lay("2C 6D", House(9, "5H 4C", 1), House(12, "QH", 3));
            TurnContext turn = Turn("8S 10H AS 3S QD 9S", two, limit: 2);
            Refused(turn, Move.Build(C("8S"), 10, Cs("2C")), MoveError.HouseLimit);
            Allowed(turn, Move.Raise(C("AS"), 9));
            Allowed(turn, Move.Raise(C("3S"), 9));
            Allowed(turn, Move.Cement(C("AS"), 9, Cs("6D 2C")));
            Allowed(Turn("8S 10H", two), Move.Build(C("8S"), 10, Cs("2C")));
            Allowed(Turn("8S 10H", Lay("2C", House(9, "5H 4C", 1)), limit: 2), Move.Build(C("8S"), 10, Cs("2C")));
        }

        // ---- Raise ----

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void AnyoneButTheOwnerMayRaiseAndBecomesTheOnlyOwner(int owner)
        {
            TableState after = After(Turn("4H KS", Lay("", House(9, "5H 4C", owner))), Move.Raise(C("4H"), 9));
            Assert.That(after.HouseOf(9), Is.Null);
            Assert.That((after.HouseOf(13).Owners.Single(), after.HouseOf(13).IsPakka), Is.EqualTo((0, false)));
        }

        [Test]
        public void RaisingIsRefusedForOwnPakkaTooHighOrWithoutTheCard()
        {
            Refused(Turn("4H KS 9S", Lay("", House(9, "5H 4C", 0))), Move.Raise(C("4H"), 9), MoveError.OwnHouse);
            Refused(Turn("4H KS", Lay("", House(9, "5H 4C|9D", 1))), Move.Raise(C("4H"), 9), MoveError.PakkaHouse);
            Refused(Turn("4H QS", Lay("", House(9, "5H 4C", 1))), Move.Raise(C("4H"), 9), MoveError.NeedCard);
            Refused(Turn("5S KS", Lay("", House(9, "6H 3C", 1))), Move.Raise(C("5S"), 9), MoveError.HouseValue);
            Refused(Turn("4H KS", Lay("")), Move.Raise(C("4H"), 9), MoveError.NoSuchHouse);
        }

        [Test]
        public void ATableCardCannotBeUsedToRaise() =>
            Refused(Turn("2H KS", Lay("2C", House(9, "5H 4C", 1))), Move.Of(MoveKind.Raise, C("2H"), Cs("2C"), 13, 9), MoveError.WrongTotal);

        [Test]
        public void ARaisedHouseTakesInLooseCardsOfItsNewValue()
        {
            TurnContext turn = Turn("4H KS", Lay("KD 10H 3C", House(9, "5H 4C", 1)));
            House raised = After(turn, Move.Raise(C("4H"), 9, Cs("KD 10H 3C"))).HouseOf(13);
            Assert.That((raised.Sets.Count, raised.Owners.Single()), Is.EqualTo((3, 0)));
            Refused(turn, Move.Raise(C("4H"), 9), MoveError.LeftBehind);
        }

        [Test]
        public void RaisingToTheValueOfAnotherHouseJoinsThem()
        {
            House joined = After(Turn("3H QS", Lay("", House(9, "5H 4C", 1), House(12, "QH", 0))), Move.Raise(C("3H"), 9)).HouseOf(12);
            Assert.That((joined.IsPakka, string.Join(",", joined.Owners)), Is.EqualTo((true, "0")));

            joined = After(Turn("3H 2S", Lay("", House(9, "5H 4C", 1), House(12, "QH", 2))), Move.Raise(C("3H"), 9)).HouseOf(12);
            Assert.That(string.Join(",", joined.Owners), Is.EqualTo("2"), "joining the partner's house needs no card");

            joined = After(Turn("3H QS", Lay("", House(9, "5H 4C", 1), House(12, "QH", 3))), Move.Raise(C("3H"), 9)).HouseOf(12);
            Assert.That(string.Join(",", joined.Owners), Is.EqualTo("3,0"));
            Refused(Turn("3H 2S", Lay("", House(9, "5H 4C", 1), House(12, "QH", 3))), Move.Raise(C("3H"), 9), MoveError.NeedCard);
        }

        // ---- Cement and add ----

        [Test]
        public void CementingYourOwnHouseWithAMatchingCardNeedsTwo()
        {
            TableState table = Lay("", House(13, "8S 5H", 0));
            Allowed(Turn("KS KH", table), Move.Cement(C("KS"), 13));
            Refused(Turn("KS 2H", table), Move.Cement(C("KS"), 13), MoveError.KeepCard);
            Allowed(Turn("KS 2H", table), Move.Capture(C("KS")));
        }

        [Test]
        public void AddingToAnOpponentsHouseMakesASecondOwnerWhoNeedsTheCard()
        {
            TableState normal = Lay("4S", House(11, "6C 5D", 1));
            House cemented = After(Turn("7C JH", normal), Move.Cement(C("7C"), 11, Cs("4S"))).HouseOf(11);
            Assert.That((cemented.IsPakka, string.Join(",", cemented.Owners)), Is.EqualTo((true, "1,0")));
            Refused(Turn("7C 2H", normal), Move.Cement(C("7C"), 11, Cs("4S")), MoveError.NeedCard);

            TableState pakka = Lay("4S", House(11, "6C 5D|JD", 1));
            Assert.That(After(Turn("7C JH", pakka), Move.Add(C("7C"), 11, Cs("4S"))).HouseOf(11).Sets.Count, Is.EqualTo(3));
            Refused(Turn("7C 2H", pakka), Move.Add(C("7C"), 11, Cs("4S")), MoveError.NeedCard);
            Refused(Turn("7C JH", pakka), Move.Cement(C("7C"), 11, Cs("4S")), MoveError.NoSuchHouse);
        }

        [Test]
        public void AddingToAPartnersHouseNeedsNoCardAndGivesNoOwnership()
        {
            foreach (string sets in new[] { "6C 5D", "6C 5D|JD" })
            {
                MoveKind kind = sets.Contains('|') ? MoveKind.Add : MoveKind.Cement;
                TableState after = After(Turn("7C 2H", Lay("4S", House(11, sets, 2))), Move.Of(kind, C("7C"), Cs("4S"), 11, 0));
                Assert.That(after.HouseOf(11).Owners, Is.EqualTo(new[] { 2 }));
            }
        }

        [Test]
        public void WithTwoPlayersNobodyIsAPartner() =>
            Refused(Turn("7C 2H", Lay("4S", House(11, "6C 5D", 1)), partner: -1), Move.Cement(C("7C"), 11, Cs("4S")), MoveError.NeedCard);

        [Test]
        public void GroupsAlsoJoinWhenAHouseIsCemented()
        {
            TurnContext turn = Turn("7C JH", Lay("4S 9D 2D", House(11, "6C 5D", 0)));
            Assert.That(After(turn, Move.Cement(C("7C"), 11, Cs("4S 9D 2D"))).HouseOf(11).Sets.Count, Is.EqualTo(3));
            Refused(turn, Move.Cement(C("7C"), 11, Cs("4S")), MoveError.LeftBehind);
        }

        [Test]
        public void ACardNeededForYourHouseCannotGoIntoAnotherOne()
        {
            TableState table = Lay("3D", House(10, "6H 4C", 0));
            Refused(Turn("10S KS", table), Move.Build(C("10S"), 13, Cs("3D")), MoveError.KeepCard);
            Allowed(Turn("10S 10H KS", table), Move.Build(C("10S"), 13, Cs("3D")));
        }

        [Test]
        public void EveryOwnerKeepsACard()
        {
            TableState shared = Lay("AD", House(12, "QH|8H 4H", 1, 0));
            Refused(Turn("QS KS", shared), Move.Build(C("QS"), 13, Cs("AD")), MoveError.KeepCard);
            Allowed(Turn("QS KS", shared), Move.Capture(C("QS")));
        }

        // ---- Explaining ----

        [Test]
        public void TheReasonForALooseCardIsGiven()
        {
            // 7 + 6 = 13, but there is no K in the hand to keep for the house.
            Assert.That(MoveRules.WhyNot(Turn("7H 2C", Lay("6S")), C("7H"), C("6S")), Is.EqualTo((MoveError.NeedCard, 13)));
            Assert.That(MoveRules.WhyNot(Turn("7H KC", Lay("6S")), C("7H"), C("6S")), Is.EqualTo((MoveError.None, 0)));
            Assert.That(MoveRules.WhyNot(Turn("7H KC", Lay("AS")), C("7H"), C("AS")), Is.EqualTo((MoveError.WrongTotal, 0)));
            Assert.That(MoveRules.WhyNot(Turn("4H 9C", Lay("5S", House(10, "6H 4C", 1), House(11, "JH|JD", 1)), 0, -1, 2), C("4H"), C("5S")), Is.EqualTo((MoveError.HouseLimit, 9)));
        }

        [Test]
        public void TheReasonForAHouseIsGiven()
        {
            House own = House(9, "5H 4C", 0), pakka = House(12, "QH|QD", 1);
            TurnContext turn = Turn("4H 9S KS 10S", Lay("", own, pakka));
            Assert.That(MoveRules.WhyNot(turn, C("4H"), own), Is.EqualTo(MoveError.OwnHouse));
            Assert.That(MoveRules.WhyNot(turn, C("9S"), own), Is.EqualTo(MoveError.None));
            Assert.That(MoveRules.WhyNot(turn, C("10S"), pakka), Is.EqualTo(MoveError.WrongTotal));
            Assert.That(MoveRules.Blocked(turn, C("9S")).Select(b => b.Reason), Is.EqualTo(new[] { MoveError.KeepCard }));
        }

        [Test]
        public void MovesSurviveBeingSavedAsText()
        {
            foreach (Move move in new[] { Move.Throw(C("10D")), Move.Capture(C("8S"), Cs("5H 3C")), Move.Build(C("4H"), 9, Cs("5S")), Move.Raise(C("AC"), 12, Cs("KD")), Move.Cement(C("KS"), 13), Move.Add(C("7C"), 11, Cs("4S")) })
            {
                Assert.That(Move.TryParse(move.ToString(), out Move read), Is.True);
                Assert.That(read, Is.EqualTo(move));
                Assert.That(read.GetHashCode(), Is.EqualTo(move.GetHashCode()));
            }
            foreach (string bad in new[] { null, "", "Throw", "Throw/XX/0/0/", "Fly/KS/0/0/", "9/KS/0/0/", "Build/KS/x/0/", "Build/KS/13/-1/", "Build/KS/13/0/ZZ" })
                Assert.That(Move.TryParse(bad, out _), Is.False, bad);
        }

        /// <summary>
        /// Tries every subset of the table for every kind of move on random tables. A slow, separate statement of the rules decides
        /// what is legal, and both the list and the single check must agree with it.
        /// </summary>
        [Test]
        public void TheMoveListIsExactlyWhatTheRulesAllow()
        {
            int compared = 0, legalMoves = 0;
            for (long seed = 0; seed < 250; seed++)
            {
                var settings = new Core.Engine.MatchSettings(seed % 3 == 0 ? 2 : 4, houses: seed % 2 == 0 ? Core.Engine.HouseRule.FixTwo : Core.Engine.HouseRule.Multiple);
                var engine = Rig.Random(settings, seed);
                Rig.PlayRandomly(engine, seed, e => e.IsPlaying && (e.PlayCount >= 1 + seed % 40) && e.Table.Loose.Count <= 7);
                TurnContext turn = engine.Turn;
                var expected = new HashSet<Move>();
                foreach (Card card in turn.Hand)
                {
                    for (int mask = 0; mask < 1 << turn.Table.Loose.Count; mask++)
                    {
                        Card[] loose = turn.Table.Loose.Where((_, i) => (mask & (1 << i)) != 0).ToArray();
                        foreach (Move move in Variants(card, loose, turn.Table))
                        {
                            compared++;
                            bool legal = SlowRules.IsLegal(turn, move);
                            Assert.That(MoveRules.Validate(turn, move) == MoveError.None, Is.EqualTo(legal), $"seed {seed} {move}");
                            if (legal) expected.Add(move);
                        }
                    }
                }
                legalMoves += expected.Count;
                Assert.That(MoveRules.Legal(turn), Is.EquivalentTo(expected), "seed " + seed);
            }
            Assert.That(compared, Is.GreaterThan(100_000));
            Assert.That(legalMoves, Is.GreaterThan(2_000));
        }

        private static IEnumerable<Move> Variants(Card card, Card[] loose, TableState table)
        {
            if (loose.Length == 0) yield return Move.Throw(card);
            yield return Move.Capture(card, loose);
            for (int value = 8; value <= 14; value++)
            {
                yield return Move.Build(card, value, loose);
                yield return Move.Cement(card, value, loose);
                yield return Move.Add(card, value, loose);
            }
            foreach (House h in table.Houses) yield return Move.Raise(card, h.Value, loose);
        }
    }
}
