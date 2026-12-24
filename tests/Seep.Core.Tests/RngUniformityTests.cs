using System;
using System.Collections.Generic;
using System.Linq;
using Seep.Core.Cards;
using Seep.Core.Randomness;
using NUnit.Framework;

namespace Seep.Core.Tests
{
    [TestFixture]
    public sealed class RngUniformityTests
    {
        [TestCase(0)]
        [TestCase(25)]
        [TestCase(51)]
        public void EveryCardIsEquallyLikelyAtAPosition(int position)
        {
            const int samples = 20_000;
            var counts = new Dictionary<Card, int>();
            for (int i = 0; i < samples; i++)
            {
                Card c = Deck.Shuffled(new SeededRandomSource(i))[position];
                counts[c] = counts.TryGetValue(c, out int k) ? k + 1 : 1;
            }
            double mean = samples / 52.0;
            double chiSquare = Deck.All.Sum(c => Math.Pow(counts.GetValueOrDefault(c) - mean, 2) / mean);
            Assert.That(chiSquare, Is.LessThan(100), "df=51, p<0.0001 above ~100");
        }

        [Test]
        public void SourcesStayInRangeAndCoverIt([Values(1, 2, 3, 7, 52)] int max, [Values] bool secure)
        {
            IRandomSource rng = secure ? new SecureRandomSource() : new SeededRandomSource(max);
            var seen = new HashSet<int>();
            for (int i = 0; i < 5_000; i++) seen.Add(rng.NextNonNegativeBelow(max));
            Assert.That(seen, Is.EquivalentTo(Enumerable.Range(0, max)));
        }

        [Test]
        public void NonPositiveBoundThrows([Values(0, -1)] int max)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SeededRandomSource(1).NextNonNegativeBelow(max));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SecureRandomSource().NextNonNegativeBelow(max));
        }
    }
}
