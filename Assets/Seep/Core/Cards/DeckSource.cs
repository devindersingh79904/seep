using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Randomness;

namespace Seep.Core.Cards
{
    /// <summary>
    /// Hands out shuffled decks and remembers them, so a saved match can be replayed with the same cards.
    /// Prepared decks (from a save, a test or the tutorial) are used first.
    /// </summary>
    public sealed class DeckSource
    {
        private readonly IRandomSource _rng;
        private readonly Queue<IReadOnlyList<Card>> _prepared;
        private readonly List<IReadOnlyList<Card>> _used = new List<IReadOnlyList<Card>>();

        public DeckSource(IRandomSource rng, IEnumerable<IReadOnlyList<Card>> prepared = null)
        {
            _rng = rng;
            _prepared = new Queue<IReadOnlyList<Card>>(prepared ?? Enumerable.Empty<IReadOnlyList<Card>>());
            if (_prepared.Any(d => !Deck.IsComplete(d))) throw new ArgumentException("a prepared deck needs 52 different cards", nameof(prepared));
        }

        public IReadOnlyList<IReadOnlyList<Card>> Used => _used;

        internal bool AllPreparedUsed => _prepared.Count == 0;

        public IReadOnlyList<Card> Next()
        {
            IReadOnlyList<Card> deck = _prepared.Count > 0 ? _prepared.Dequeue() : Deck.Shuffled(_rng);
            _used.Add(deck);
            return deck;
        }
    }
}
