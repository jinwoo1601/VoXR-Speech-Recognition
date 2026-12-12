// ============================================================================
// Purpose:  The minimal JSON the recorder needs: a reader for the prompt list and
//           the grammar pin, and a writer for the session log whose strings are
//           escaped as Python's json.dumps escapes them
// Layer:    R5Recorder.Core
// Owns:     Json (static class), JsonWriter (class)
// Depends:  (none)
// ============================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace R5Recorder
{
    // A parsed value is a Dictionary<string, object>, a List<object>, a string, a
    // double, a bool or null. Malformed text throws FormatException.
    public static class Json
    {
        public static object Parse(string text)
        {
            var reader = new Reader(text ?? "");
            object value = reader.Value();
            reader.End();
            return value;
        }

        // Python's json.dumps with ensure_ascii: printable ASCII stays, every other
        // character is escaped, \uXXXX in lowercase hex. The grammar hash depends on it.
        public static string Quote(string s)
        {
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < ' ' || c > '~')
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        public static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        sealed class Reader
        {
            readonly string _s;
            int _i;

            public Reader(string s) => _s = s;

            public object Value()
            {
                Space();
                if (_i >= _s.Length)
                    throw Error("a value");
                switch (_s[_i])
                {
                    case '{': return Object();
                    case '[': return Array();
                    case '"': return String();
                    case 't': Word("true"); return true;
                    case 'f': Word("false"); return false;
                    case 'n': Word("null"); return null;
                    default: return Number();
                }
            }

            public void End()
            {
                Space();
                if (_i != _s.Length)
                    throw Error("the end of the text");
            }

            Dictionary<string, object> Object()
            {
                var o = new Dictionary<string, object>();
                _i++;
                Space();
                if (Take('}'))
                    return o;
                while (true)
                {
                    Space();
                    if (_i >= _s.Length || _s[_i] != '"')
                        throw Error("a key");
                    string key = String();
                    Space();
                    Expect(':');
                    o[key] = Value();
                    Space();
                    if (Take(','))
                        continue;
                    Expect('}');
                    return o;
                }
            }

            List<object> Array()
            {
                var a = new List<object>();
                _i++;
                Space();
                if (Take(']'))
                    return a;
                while (true)
                {
                    a.Add(Value());
                    Space();
                    if (Take(','))
                        continue;
                    Expect(']');
                    return a;
                }
            }

            string String()
            {
                var sb = new StringBuilder();
                _i++;
                while (true)
                {
                    if (_i >= _s.Length)
                        throw Error("a closing quote");
                    char c = _s[_i++];
                    if (c == '"')
                        return sb.ToString();
                    if (c < ' ')
                        throw Error("no control character in a string");
                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }
                    if (_i >= _s.Length)
                        throw Error("an escape");
                    char e = _s[_i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (_i + 4 > _s.Length
                                || !int.TryParse(_s.Substring(_i, 4), NumberStyles.AllowHexSpecifier,
                                    CultureInfo.InvariantCulture, out int code))
                                throw Error("four hex digits after \\u");
                            sb.Append((char)code);
                            _i += 4;
                            break;
                        default:
                            throw Error("a known escape");
                    }
                }
            }

            double Number()
            {
                int start = _i;
                while (_i < _s.Length && "+-0123456789.eE".IndexOf(_s[_i]) >= 0)
                    _i++;
                if (_i == start
                    || !double.TryParse(_s.Substring(start, _i - start), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out double value))
                {
                    _i = start;
                    throw Error("a value");
                }
                return value;
            }

            void Word(string word)
            {
                if (string.CompareOrdinal(_s, _i, word, 0, word.Length) != 0)
                    throw Error(word);
                _i += word.Length;
            }

            void Space()
            {
                while (_i < _s.Length && (_s[_i] == ' ' || _s[_i] == '\t' || _s[_i] == '\n' || _s[_i] == '\r'))
                    _i++;
            }

            bool Take(char c)
            {
                if (_i < _s.Length && _s[_i] == c)
                {
                    _i++;
                    return true;
                }
                return false;
            }

            void Expect(char c)
            {
                if (!Take(c))
                    throw Error($"'{c}'");
            }

            FormatException Error(string expected) =>
                new FormatException($"JSON: expected {expected} at character {_i}");
        }
    }

    // One JSON object on one line, keys in the order written, separators as
    // Python's json.dumps writes them.
    public sealed class JsonWriter
    {
        readonly StringBuilder _sb = new StringBuilder("{");

        public JsonWriter String(string key, string value) => Put(key, value == null ? "null" : Json.Quote(value));

        public JsonWriter Integer(string key, long value) =>
            Put(key, value.ToString(CultureInfo.InvariantCulture));

        public JsonWriter IntegerOrNull(string key, long? value) =>
            Put(key, value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : "null");

        public JsonWriter Boolean(string key, bool value) => Put(key, value ? "true" : "false");

        public JsonWriter Number(string key, double value) => Put(key, Json.Number(value));

        public JsonWriter Strings(string key, IEnumerable<string> values)
        {
            var sb = new StringBuilder("[");
            foreach (string v in values)
            {
                if (sb.Length > 1)
                    sb.Append(", ");
                sb.Append(Json.Quote(v));
            }
            return Put(key, sb.Append(']').ToString());
        }

        // A value already in JSON form, or null.
        public JsonWriter Raw(string key, string json) => Put(key, json ?? "null");

        public override string ToString() => _sb + "}";

        JsonWriter Put(string key, string json)
        {
            if (_sb.Length > 1)
                _sb.Append(", ");
            _sb.Append(Json.Quote(key)).Append(": ").Append(json);
            return this;
        }
    }
}
