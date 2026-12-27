using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Table;

namespace Seep.Core.Session
{
    /// <summary>
    /// A move that is being put together: a hand card and the table cards or houses the player put it on so far. When only one
    /// legal move is left it can be played at once; otherwise the player adds another card or picks one of the options.
    /// Immutable, and it never changes the game.
    /// </summary>
    public sealed class MoveDraft
    {
        private readonly TurnContext _turn;

        private MoveDraft(TurnContext turn, Card card, IReadOnlyList<Card> loose, IReadOnlyList<int> houses, IEnumerable<Move> legal)
        {
            _turn = turn;
            Card = card;
            Loose = loose;
            Houses = houses;
            Options = legal.Where(m => loose.All(m.Loose.Contains) && houses.All(h => Uses(m, h)))
                .OrderBy(m => m.Loose.Count).ThenBy(m => m.Kind).ThenBy(m => m.HouseValue).ToArray();
        }

        /// <param name="only">Leaves out legal moves, for a lesson that teaches one of them.</param>
        public static MoveDraft Start(TurnContext turn, Card card, Func<Move, bool> only = null) =>
            new MoveDraft(turn, card, Array.Empty<Card>(), Array.Empty<int>(), MoveRules.Legal(turn, card).Where(m => only == null || only(m)));

        public Card Card { get; }

        /// <summary>The loose table cards picked so far, in the order they were picked.</summary>
        public IReadOnlyList<Card> Loose { get; }

        /// <summary>The values of the houses picked so far.</summary>
        public IReadOnlyList<int> Houses { get; }

        /// <summary>Every legal move that uses all that was picked, the one with the fewest other cards first.</summary>
        public IReadOnlyList<Move> Options { get; }

        public bool HasPicks => Loose.Count + Houses.Count > 0;

        /// <summary>The value of the hand card and everything picked.</summary>
        public int Total => Card.Value + Loose.Sum(c => c.Value) + Houses.Sum();

        /// <summary>The only thing the player can mean, or null when the game has to ask.</summary>
        public Move Decided => Options.Count == 1 ? Options[0] : null;

        /// <summary>Letting go over the bare table only ever throws. A pickup needs a card, a house or the own pile, so it never surprises.</summary>
        public Move OnFelt => Options.FirstOrDefault(m => m.Kind == MoveKind.Throw);

        /// <summary>The ways to pick up, for a card that is put on the own pile.</summary>
        public IReadOnlyList<Move> Captures => Options.Where(m => m.Kind == MoveKind.Capture).ToArray();

        /// <summary>Null when no legal move uses this card together with what was picked.</summary>
        public MoveDraft With(Card loose) => Loose.Contains(loose) ? this : Usable(new MoveDraft(_turn, Card, Loose.Append(loose).ToArray(), Houses, Options));

        /// <summary>Null when no legal move uses this house together with what was picked.</summary>
        public MoveDraft With(House house) => Houses.Contains(house.Value) ? this : Usable(new MoveDraft(_turn, Card, Loose, Houses.Append(house.Value).ToArray(), Options));

        /// <summary>
        /// Why this card cannot be added, and the house value the reason is about (0 when none). None when it can. WrongTotal when
        /// the cards fit no move at all.
        /// </summary>
        public (MoveError Reason, int HouseValue) WhyNot(Card loose)
        {
            if (With(loose) != null) return (MoveError.None, 0);
            return Reason(m => m.Loose.Contains(loose));
        }

        public (MoveError Reason, int HouseValue) WhyNot(House house)
        {
            if (With(house) != null) return (MoveError.None, 0);
            return Reason(m => Uses(m, house.Value));
        }

        /// <summary>Whether a move takes, raises or adds to the house of this value.</summary>
        public static bool Uses(Move move, int house) =>
            move.HouseValue == house || move.RaisedFrom == house || (move.Kind == MoveKind.Capture && move.Card.Value == house);

        /// <summary>The move with the fewest other cards is the one the player most likely meant.</summary>
        private (MoveError, int) Reason(Func<Move, bool> uses)
        {
            List<BlockedMove> blocked = MoveRules.Blocked(_turn, Card).Where(b => uses(b.Move) && Loose.All(b.Move.Loose.Contains) && Houses.All(h => Uses(b.Move, h)))
                .OrderBy(b => b.Move.Loose.Count).ToList();
            return blocked.Count > 0 ? (blocked[0].Reason, blocked[0].Move.HouseValue) : (MoveError.WrongTotal, 0);
        }

        private static MoveDraft Usable(MoveDraft draft) => draft.Options.Count > 0 ? draft : null;
    }
}
