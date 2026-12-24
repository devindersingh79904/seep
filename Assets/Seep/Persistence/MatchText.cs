using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Seep.Core.Session;

namespace Seep.Persistence
{
    /// <summary>One match as text, in the same format as inside the save file. Used by the server.</summary>
    public static class MatchText
    {
        public static string Encode(SavedMatch match)
        {
            var text = new StringBuilder();
            MatchCodec.Encode(match, (key, value) => text.Append(key).Append('=').Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append('\n'));
            return text.ToString();
        }

        /// <summary>Null when the text is damaged.</summary>
        public static SavedMatch Decode(string text)
        {
            var values = new Dictionary<string, string>();
            foreach (string line in (text ?? string.Empty).Split('\n').Where(l => l.Contains("="))) values[line.Substring(0, line.IndexOf('='))] = line.Substring(line.IndexOf('=') + 1);
            return MatchCodec.Decode(values);
        }
    }
}
