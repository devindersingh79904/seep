using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Seep.Core.Online
{
    /// <summary>A JSON object with forgiving reads: a missing or wrong value gives the default, never an exception.</summary>
    public sealed class JsonObject
    {
        internal readonly Dictionary<string, object> Values = new Dictionary<string, object>();

        public object this[string key]
        {
            set => Values[key] = value;
        }

        public JsonObject Without(params string[] keys)
        {
            var copy = new JsonObject();
            foreach (KeyValuePair<string, object> pair in Values)
                if (Array.IndexOf(keys, pair.Key) < 0) copy.Values[pair.Key] = pair.Value;
            return copy;
        }

        public bool Has(string key) => Values.TryGetValue(key, out object v) && v != null;

        public string Text(string key) => Values.TryGetValue(key, out object v) ? v as string : null;

        public long Number(string key, long fallback = 0) => Values.TryGetValue(key, out object v) && v is long n ? n : fallback;

        public int Int(string key, int fallback = 0)
        {
            long n = Number(key, fallback);
            return n < int.MinValue || n > int.MaxValue ? fallback : (int)n;
        }

        public bool Flag(string key) => Values.TryGetValue(key, out object v) && v is bool b && b;

        public JsonObject Object(string key) => Values.TryGetValue(key, out object v) ? v as JsonObject : null;

        public IReadOnlyList<object> List(string key) => Values.TryGetValue(key, out object v) && v is List<object> l ? l : (IReadOnlyList<object>)Array.Empty<object>();

        public JsonObject[] Objects(string key) => List(key).OfType<JsonObject>().ToArray();

        public string[] Texts(string key) => List(key).OfType<string>().ToArray();

        public int[] Ints(string key) => List(key).OfType<long>().Select(n => (int)n).ToArray();

        public T Choice<T>(string key, T fallback) where T : struct, Enum =>
            Enum.TryParse(Text(key), out T value) && Enum.IsDefined(typeof(T), value) ? value : fallback;

        public override string ToString() => Json.Write(this);
    }

    /// <summary>
    /// A small JSON reader and writer without reflection, so code stripping in the Android build cannot break it. Numbers are
    /// whole numbers only; the protocol has no others.
    /// </summary>
    public static class Json
    {
        private const int MaxDepth = 24;

        public static string Write(object value)
        {
            var text = new StringBuilder();
            Write(text, value);
            return text.ToString();
        }

        /// <summary>Null when the text is not one valid JSON object.</summary>
        public static JsonObject Parse(string text)
        {
            if (text == null) return null;
            var reader = new Reader(text);
            try
            {
                return reader.Value(0) is JsonObject o && reader.AtEnd() ? o : null;
            }
            catch (FormatException)
            {
                return null;
            }
        }

        private static void Write(StringBuilder text, object value)
        {
            switch (value)
            {
                case null: text.Append("null"); break;
                case string s: WriteText(text, s); break;
                case bool b: text.Append(b ? "true" : "false"); break;
                case Enum e: WriteText(text, e.ToString()); break;
                case int n: text.Append(n.ToString(CultureInfo.InvariantCulture)); break;
                case long n: text.Append(n.ToString(CultureInfo.InvariantCulture)); break;
                case JsonObject o:
                    text.Append('{');
                    foreach (KeyValuePair<string, object> pair in o.Values)
                    {
                        if (text[text.Length - 1] != '{') text.Append(',');
                        WriteText(text, pair.Key);
                        text.Append(':');
                        Write(text, pair.Value);
                    }
                    text.Append('}');
                    break;
                case System.Collections.IEnumerable list:
                    text.Append('[');
                    bool first = true;
                    foreach (object item in list)
                    {
                        if (!first) text.Append(',');
                        first = false;
                        Write(text, item);
                    }
                    text.Append(']');
                    break;
                default: WriteText(text, value.ToString()); break;
            }
        }

        private static void WriteText(StringBuilder text, string s)
        {
            text.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') text.Append('\\').Append(c);
                else if (c < ' ' || c == '\u2028' || c == '\u2029') text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else text.Append(c);
            }
            text.Append('"');
        }

        private sealed class Reader
        {
            private readonly string _text;
            private int _at;

            public Reader(string text) => _text = text;

            public bool AtEnd()
            {
                Space();
                return _at == _text.Length;
            }

            public object Value(int depth)
            {
                if (depth > MaxDepth) throw new FormatException();
                Space();
                switch (Peek())
                {
                    case '{': return Object(depth);
                    case '[': return List(depth);
                    case '"': return Text();
                    case 't': return Word("true", true);
                    case 'f': return Word("false", false);
                    case 'n': return Word("null", null);
                    default: return Number();
                }
            }

            private char Peek() => _at < _text.Length ? _text[_at] : throw new FormatException();

            private void Space()
            {
                while (_at < _text.Length && (_text[_at] == ' ' || _text[_at] == '\n' || _text[_at] == '\r' || _text[_at] == '\t')) _at++;
            }

            private bool Take(char c)
            {
                Space();
                if (Peek() != c) return false;
                _at++;
                return true;
            }

            private void Expect(char c)
            {
                if (!Take(c)) throw new FormatException();
            }

            private JsonObject Object(int depth)
            {
                var result = new JsonObject();
                Expect('{');
                if (Take('}')) return result;
                do
                {
                    Space();
                    string key = Text();
                    Expect(':');
                    result[key] = Value(depth + 1);
                }
                while (Take(','));
                Expect('}');
                return result;
            }

            private List<object> List(int depth)
            {
                var result = new List<object>();
                Expect('[');
                if (Take(']')) return result;
                do result.Add(Value(depth + 1));
                while (Take(','));
                Expect(']');
                return result;
            }

            private string Text()
            {
                if (Peek() != '"') throw new FormatException();
                _at++;
                var text = new StringBuilder();
                while (Peek() != '"')
                {
                    char c = _text[_at++];
                    if (c < ' ') throw new FormatException();
                    if (c != '\\')
                    {
                        text.Append(c);
                        continue;
                    }
                    char escape = Peek();
                    _at++;
                    int simple = "\"\\/bfnrt".IndexOf(escape);
                    if (simple >= 0) text.Append("\"\\/\b\f\n\r\t"[simple]);
                    else if (escape == 'u' && _at + 4 <= _text.Length && int.TryParse(_text.Substring(_at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code))
                    {
                        text.Append((char)code);
                        _at += 4;
                    }
                    else throw new FormatException();
                }
                _at++;
                return text.ToString();
            }

            private object Word(string word, object value)
            {
                if (string.CompareOrdinal(_text, _at, word, 0, word.Length) != 0) throw new FormatException();
                _at += word.Length;
                return value;
            }

            private object Number()
            {
                int start = _at;
                while (_at < _text.Length && (char.IsDigit(_text[_at]) || _text[_at] == '-')) _at++;
                return long.TryParse(_text.Substring(start, _at - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long n) ? n : throw new FormatException();
            }
        }
    }
}
