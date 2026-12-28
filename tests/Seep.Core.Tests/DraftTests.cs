using Seep.Core.Bots;
using Seep.Core.Cards;
using Seep.Core.Engine;
using Seep.Core.Online;
using Seep.Core.Randomness;
using Seep.Core.Session;
using Seep.Core.Table;
using Seep.UI;

namespace Seep.Core.Tests
{
    /// <summary>Putting a move together by dragging or tapping, and what the screen says about it (SEEP-54).</summary>
    public sealed class DraftTests
    {
        private static string Text(TableState table, Move move) => Strings.Describe(move, table, true);

        private static Move Dropped(string hand, TableState table, string card, params string[] on)
        {
            MoveDraft draft = MoveDraft.Start(Rig.Turn(hand, table), Rig.C(card));
            foreach (string target in on) draft = draft?.With(Rig.C(target));
            return draft?.Decided;
        }

        [Test]
        public void ATenTakesATenWithOneTap()
        {
            TableState table = Rig.Lay("10D 5C");
            Assert.That(MoveDraft.Start(Rig.Turn("10S KH", table), Rig.C("10S")).Decided, Is.EqualTo(Move.Capture(Rig.C("10S"), Rig.C("10D"))));
        }

        [Test]
        public void SixAndFourJoinTheTenOnTheTable()
        {
            TableState table = Rig.Lay("10C 6D 5H");
            Move move = Dropped("4D 10S KH", table, "4D", "6D");
            Assert.That(move, Is.EqualTo(Move.Build(Rig.C("4D"), 10, Rig.C("6D"), Rig.C("10C"))));
            Assert.That(Text(table, move), Is.EqualTo("House 10 = (6+4) + 10"));
            House house = table.Apply(move, 0, 2).HouseOf(10);
            Assert.That((house.IsPakka, SumText.Of(house.Sets)), Is.EqualTo((true, "(6+4) + 10")));
        }

        [Test]
        public void AceAndTenMakeAJackHouse()
        {
            TableState table = Rig.Lay("10C 5H");
            Move move = Dropped("AD JS KH", table, "AD", "10C");
            Assert.That((move?.HouseValue, Text(table, move)), Is.EqualTo(((int?)11, "House J = 10 + A")));
        }

        [TestCase("6H 2C", "6H", "2C")]
        [TestCase("6H 2C", "2C", "6H")]
        [TestCase("6H 2C", "6H")]
        public void TwoAndTwoAndSixMakeTen(string loose, params string[] on)
        {
            Assert.That(Dropped("2S 10S KH", Rig.Lay(loose), "2S", on)?.HouseValue, Is.EqualTo(10));
        }

        [Test]
        public void ElevenWithoutAJackSaysWhyAndChangesNothing()
        {
            TableState table = Rig.Lay("7H 2C");
            MoveDraft draft = MoveDraft.Start(Rig.Turn("4D 10S QH", table), Rig.C("4D"));
            Assert.That(draft.With(Rig.C("7H")), Is.Null);
            Assert.That(draft.WhyNot(Rig.C("7H")), Is.EqualTo((MoveError.NeedCard, 11)));
            Assert.That(table.Loose, Is.EqualTo(Rig.Cs("7H 2C")));
        }

        [Test]
        public void TheGameAsksOnlyForARealChoice()
        {
            TableState table = Rig.Lay("5H 3C 5C");
            MoveDraft draft = MoveDraft.Start(Rig.Turn("8S QH", table), Rig.C("8S"));
            Assert.That(draft.Captures.Select(m => Text(table, m)), Is.EquivalentTo(new[] { "Pick up 5 + 3", "Pick up 5 + 3" }));
            Assert.That(draft.Captures.Select(m => Strings.Describe(m, table, true, true)), Is.EquivalentTo(new[] { "Pick up 5♥ + 3♣", "Pick up 5♣ + 3♣" }));
            Assert.That(Strings.DescribeAll(draft.Captures.ToArray(), table), Is.EquivalentTo(new[] { "Pick up 5♥ + 3♣", "Pick up 5♣ + 3♣" }), "two choices never read the same");
            Assert.That(draft.With(Rig.C("5C")).Decided, Is.EqualTo(Move.Capture(Rig.C("8S"), Rig.C("5C"), Rig.C("3C"))));
        }

        /// <summary>
        /// 100,000 positions from random games: every draft offers exactly the moves that a second, independent version of the rules
        /// allows, in any order of picking, and every label shows groups that really add up.
        /// </summary>
        [Test]
        public void HundredThousandPositionsAgreeWithTheIndependentRules()
        {
            const int wanted = 100_000;
            long positions = 0, moves = 0, tried = 0, decided = 0, questions = 0;
            Parallel.For(0, int.MaxValue, (game, loop) =>
            {
                var rng = new SeededRandomSource(540_000 + game);
                var settings = new MatchSettings(game % 3 == 0 ? 2 : 4, game % 2 == 0 ? MatchMode.Baazi : MatchMode.Normal, game % 5 == 0 ? HouseRule.FixTwo : HouseRule.Multiple);
                MatchEngine engine = Rig.Random(settings, game);
                Rig.PlayRandomly(engine, game, e =>
                {
                    if (e.IsOver || Interlocked.Read(ref positions) >= wanted) return true;
                    if (!e.IsPlaying) return false;
                    Interlocked.Increment(ref positions);
                    CheckPosition(TableSnapshot.For(e, e.CurrentSeat), rng, ref moves, ref tried, ref decided, ref questions);
                    return false;
                });
                if (Interlocked.Read(ref positions) >= wanted) loop.Stop();
            });
            TestContext.Out.WriteLine($"{positions} positions, {moves} legal moves, {tried} other moves refused by both, {decided} drops decided at once, {questions} asked");
            Assert.That(positions, Is.GreaterThanOrEqualTo(wanted));
        }

        private static void CheckPosition(TableSnapshot state, IRandomSource rng, ref long moves, ref long tried, ref long decided, ref long questions)
        {
            TurnContext turn = state.Turn;
            string before = string.Join(" ", turn.Table.Cards) + "/" + string.Join(" ", turn.Hand);
            Card card = Rig.Pick(turn.Hand, rng);
            string Where() => $"{card} in {string.Join(" ", turn.Hand)} on {string.Join(" ", turn.Table.Loose)} + {string.Join(" ", turn.Table.Houses.Select(h => h.Value + ":" + SumText.Of(h.Sets)))}";

            MoveDraft draft = MoveDraft.Start(turn, card);
            var offered = new HashSet<Move>(draft.Options);
            foreach (Move move in draft.Options)
            {
                Interlocked.Increment(ref moves);
                if (!SlowRules.IsLegal(turn, move)) Assert.Fail($"{move} is offered but not legal: {Where()}");
                CheckLabel(turn, move, Where);
            }
            // Every other move that can be written down for a random part of the table must be refused by both.
            for (int i = 0; i < 6; i++)
            {
                Card[] some = turn.Table.Loose.Where(_ => rng.NextNonNegativeBelow(2) == 0).ToArray();
                House target = turn.Table.Houses.Count == 0 ? null : Rig.Pick(turn.Table.Houses, rng);
                int value = House.MinValue + rng.NextNonNegativeBelow(5);
                House there = turn.Table.HouseOf(value);
                Move wild = rng.NextNonNegativeBelow(4) switch
                {
                    0 => Move.Throw(card),
                    1 => Move.Capture(card, some),
                    2 when target != null => Move.Raise(card, target.Value, some),
                    _ => there == null ? Move.Build(card, value, some) : there.IsPakka ? Move.Add(card, value, some) : Move.Cement(card, value, some),
                };
                bool legal = SlowRules.IsLegal(turn, wild);
                if (legal != offered.Contains(wild) || legal != (MoveRules.Validate(turn, wild) == MoveError.None)) Assert.Fail($"{wild}: legal {legal}, offered {offered.Contains(wild)}, {MoveRules.Validate(turn, wild)}: {Where()}");
                if (!legal) Interlocked.Increment(ref tried);
            }

            // Pick cards and houses in a random order until the move is decided, or a card is refused with a reason.
            while (draft.Decided == null && draft.Options.Count > 0 && (draft.Loose.Count < turn.Table.Loose.Count || draft.Houses.Count < turn.Table.Houses.Count))
            {
                bool useHouse = draft.Houses.Count < turn.Table.Houses.Count && (draft.Loose.Count == turn.Table.Loose.Count || rng.NextNonNegativeBelow(4) == 0);
                House house = useHouse ? Rig.Pick(turn.Table.Houses.Where(h => !draft.Houses.Contains(h.Value)).ToArray(), rng) : null;
                Card loose = useHouse ? default : Rig.Pick(turn.Table.Loose.Where(c => !draft.Loose.Contains(c)).ToArray(), rng);
                List<Move> left = draft.Options.Where(m => useHouse ? MoveDraft.Uses(m, house.Value) : m.Loose.Contains(loose)).ToList();
                MoveDraft next = useHouse ? draft.With(house) : draft.With(loose);
                MoveError why = (useHouse ? draft.WhyNot(house) : draft.WhyNot(loose)).Reason;
                if ((next == null) != (left.Count == 0) || (next == null) == (why == MoveError.None)) Assert.Fail($"{(useHouse ? "house " + house.Value : loose.ToString())} after {string.Join(" ", draft.Loose)}: {why}: {Where()}");
                if (next == null) break;
                if (!next.Options.ToHashSet().SetEquals(left)) Assert.Fail("a pick changed the moves in another way: " + Where());
                if (next.Decided == null) Interlocked.Increment(ref questions);
                draft = next;
            }
            if (draft.Decided != null)
            {
                Interlocked.Increment(ref decided);
                if (MoveRules.Validate(turn, draft.Decided) != MoveError.None) Assert.Fail("decided on a forbidden move: " + Where());
            }
            if (before != string.Join(" ", turn.Table.Cards) + "/" + string.Join(" ", turn.Hand)) Assert.Fail("a draft changed the table: " + Where());

            Hint hint = Hint.For(state);
            if (!SlowRules.IsLegal(turn, hint.Move)) Assert.Fail("the hint is not legal: " + Where());
        }

        private static void CheckLabel(TurnContext turn, Move move, Func<string> where)
        {
            IReadOnlyList<IReadOnlyList<Card>> sets = turn.Table.SetsAfter(move);
            if (move.Kind == MoveKind.Throw) return;
            int value = move.IsHouseMove ? move.HouseValue : move.Card.Value;
            if (sets.Any(s => s.Sum(c => c.Value) != value)) Assert.Fail($"{SumText.Of(sets)} is not made of groups of {value}: {where()}");
            IEnumerable<Card> all = move.Loose;
            if (move.IsHouseMove)
            {
                all = all.Append(move.Card).Concat(turn.Table.HouseOf(value)?.Cards ?? Array.Empty<Card>());
                if (move.Kind == MoveKind.Raise) all = all.Concat(turn.Table.HouseOf(move.RaisedFrom).Cards);
                House made = turn.Table.Apply(move, turn.Seat, turn.Partner).HouseOf(value);
                if (SumText.Of(made.Sets) != SumText.Of(sets)) Assert.Fail("the label before and after differ: " + where());
            }
            if (!sets.SelectMany(s => s).ToHashSet().SetEquals(all)) Assert.Fail($"{SumText.Of(sets)} leaves cards out: {where()}");
        }

        [Test]
        public void HintsGiveAReason()
        {
            MatchEngine engine = Rig.Random(new MatchSettings(4, MatchMode.Normal), 3);
            Assert.That(Hint.For(TableSnapshot.For(engine, engine.CurrentSeat)).Bid, Is.AnyOf(engine.LegalBids().Cast<object>().ToArray()));
            Assert.Throws<ArgumentException>(() => Hint.For(TableSnapshot.For(engine, (engine.CurrentSeat + 1) % 4)), "only on one's own turn");
        }

        [Test]
        public void ThreeMessagesAndThenAPause()
        {
            var limit = new TalkLimit();
            Assert.That(limit.Allow(TableTalk.Sorry, 0) && limit.Allow(TableTalk.HaHa, 1) && limit.Allow(TableTalk.FaceWow, 2), Is.True);
            Assert.That((limit.Allow(TableTalk.Sweep, 3), limit.Wait(3)), Is.EqualTo((false, 7.0)));
            Assert.That((limit.Allow(TableTalk.Sweep, 10), limit.Allow(TableTalk.Sorry, 10.5), limit.Allow(TableTalk.Sorry, 11)), Is.EqualTo((true, false, true)), "one place is free again after ten seconds, the next after eleven");
        }

        [Test]
        public void TheSameMessageTwiceInARowIsDroppedWithoutCounting()
        {
            var limit = new TalkLimit();
            Assert.That((limit.Allow(TableTalk.HaHa, 0), limit.Allow(TableTalk.HaHa, 1), limit.Allow(TableTalk.HaHa, 5), limit.Allow(TableTalk.Sorry, 6)), Is.EqualTo((true, false, true, true)));
        }

        [Test]
        public void TheTenMessagesAreInTheRightOrderAndSpelling()
        {
            Assert.That(TalkMenu.Messages.Select(m => Strings.Get("say" + m)), Is.EqualTo(new[]
            {
                "That was my house!", "Time to sweep!", "I have worst cards", "I have good cards", "Nice house", "Sweep!", "Partner help", "Sorry", "Well played", "Ha ha!",
            }));
        }
    }
}
