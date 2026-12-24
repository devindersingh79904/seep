using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Seep.Core.Cards;
using Seep.Core.Engine;

namespace Seep.Core.Online
{
    public enum ShuffleCheck
    {
        /// <summary>Nothing to compare yet, for example after joining in the middle of a deal.</summary>
        Unknown,
        Fair,
        Broken,
    }

    /// <summary>
    /// Proves that the server fixed the order of all 52 cards before the first bid. It shows a fingerprint of the deck when the
    /// deal starts, and the deck itself when the deal is over. The secret keeps anybody from guessing the deck from the fingerprint.
    /// </summary>
    public static class ShuffleProof
    {
        public static string Fingerprint(string secret, IEnumerable<Card> deck) => Hash(secret + ":" + string.Join(",", deck));

        /// <summary>A different secret for each deck, so that showing one tells nothing about the next.</summary>
        internal static string SecretFor(string matchSecret, int deck) => Hash(matchSecret + "#" + deck);

        /// <param name="mine">Every card this phone was dealt in the deal.</param>
        internal static ShuffleCheck Check(string promised, string secret, IReadOnlyList<Card> deck, MatchSettings settings, int bidder, int seat, IEnumerable<Card> mine)
        {
            if (promised == null) return ShuffleCheck.Unknown;
            bool fair = Deck.IsComplete(deck) && Fingerprint(secret, deck) == promised && !mine.Except(MatchEngine.DealtTo(deck, settings.Players, bidder, seat)).Any();
            return fair ? ShuffleCheck.Fair : ShuffleCheck.Broken;
        }

        private static string Hash(string text)
        {
            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", string.Empty).ToLowerInvariant();
        }
    }
}
