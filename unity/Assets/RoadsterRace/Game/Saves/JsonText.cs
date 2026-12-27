using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RoadsterRace.Game.Saves
{
    /// <summary>
    /// The JSON of the save files, read as strictly as JSON.parse on the web: a damaged file must not half load. Values are
    /// Dictionary (the last of repeated members wins), List, string, double, bool and null.
    /// </summary>
    public static class JsonText
    {
        // Far beyond any save; it keeps a damaged file from ending the app by a stack overflow.
        private const int DeepestNesting = 64;

        /// <summary>False for anything that is not exactly one JSON value.</summary>
        public static bool TryParse(string text, out object value)
        {
            value = null;
            if (text == null) return false;
            int at = 0;
            if (!Value(text, ref at, 0, out value)) return false;
            Space(text, ref at);
            return at == text.Length;
        }

        /// <summary>The member of an object, or null when there is none or the value is not an object.</summary>
        public static object Member(object value, string name) =>
            value is Dictionary<string, object> members && members.TryGetValue(name, out var member) ? member : null;

        /// <summary>True when the object has the member, also with the value null.</summary>
        public static bool Has(object value, string name) => value is Dictionary<string, object> members && members.ContainsKey(name);

        /// <summary>A whole number that fits an int, as Number.isInteger on the web judges it.</summary>
        public static bool Whole(object value, out int number)
        {
            number = value is double d && d == Math.Floor(d) && Math.Abs(d) <= int.MaxValue ? (int)d : 0;
            return value is double same && same == number;
        }

        /// <summary>Appends a string as JSON.stringify writes it.</summary>
        public static StringBuilder AppendQuoted(this StringBuilder text, string value)
        {
            text.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': text.Append("\\\""); break;
                    case '\\': text.Append("\\\\"); break;
                    case '\b': text.Append("\\b"); break;
                    case '\f': text.Append("\\f"); break;
                    case '\n': text.Append("\\n"); break;
                    case '\r': text.Append("\\r"); break;
                    case '\t': text.Append("\\t"); break;
                    default:
                        if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) text.Append(c).Append(value[++i]);
                        else if (c < ' ' || char.IsSurrogate(c)) text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else text.Append(c);
                        break;
                }
            }
            return text.Append('"');
        }

        private static void Space(string s, ref int at)
        {
            while (at < s.Length && (s[at] == ' ' || s[at] == '\t' || s[at] == '\n' || s[at] == '\r')) at++;
        }

        private static bool Take(string s, ref int at, char c)
        {
            Space(s, ref at);
            if (at >= s.Length || s[at] != c) return false;
            at++;
            return true;
        }

        private static bool Word(string s, ref int at, string word)
        {
            if (string.CompareOrdinal(s, at, word, 0, word.Length) != 0) return false;
            at += word.Length;
            return true;
        }

        private static bool Value(string s, ref int at, int depth, out object value)
        {
            value = null;
            Space(s, ref at);
            if (at >= s.Length || depth > DeepestNesting) return false;
            switch (s[at])
            {
                case '{': return Members(s, ref at, depth, out value);
                case '[': return Items(s, ref at, depth, out value);
                case '"':
                    if (!Text(s, ref at, out string text)) return false;
                    value = text;
                    return true;
                case 't': value = true; return Word(s, ref at, "true");
                case 'f': value = false; return Word(s, ref at, "false");
                case 'n': return Word(s, ref at, "null");
                default: return Number(s, ref at, out value);
            }
        }

        private static bool Members(string s, ref int at, int depth, out object value)
        {
            var members = new Dictionary<string, object>(StringComparer.Ordinal);
            value = members;
            at++;
            if (Take(s, ref at, '}')) return true;
            do
            {
                Space(s, ref at);
                if (at >= s.Length || s[at] != '"' || !Text(s, ref at, out string name) || !Take(s, ref at, ':') ||
                    !Value(s, ref at, depth + 1, out object member)) return false;
                members[name] = member;
            }
            while (Take(s, ref at, ','));
            return Take(s, ref at, '}');
        }

        private static bool Items(string s, ref int at, int depth, out object value)
        {
            var items = new List<object>();
            value = items;
            at++;
            if (Take(s, ref at, ']')) return true;
            do
            {
                if (!Value(s, ref at, depth + 1, out object item)) return false;
                items.Add(item);
            }
            while (Take(s, ref at, ','));
            return Take(s, ref at, ']');
        }

        private static bool Text(string s, ref int at, out string value)
        {
            value = null;
            var text = new StringBuilder();
            for (at++; at < s.Length; at++)
            {
                char c = s[at];
                if (c == '"')
                {
                    at++;
                    value = text.ToString();
                    return true;
                }
                if (c < ' ') return false;
                if (c != '\\') { text.Append(c); continue; }
                if (++at >= s.Length) return false;
                switch (s[at])
                {
                    case '"': case '\\': case '/': text.Append(s[at]); break;
                    case 'b': text.Append('\b'); break;
                    case 'f': text.Append('\f'); break;
                    case 'n': text.Append('\n'); break;
                    case 'r': text.Append('\r'); break;
                    case 't': text.Append('\t'); break;
                    case 'u':
                        int code = 0;
                        for (int i = 0; i < 4; i++)
                        {
                            int digit = ++at < s.Length ? "0123456789abcdef".IndexOf(char.ToLowerInvariant(s[at])) : -1;
                            if (digit < 0) return false;
                            code = code * 16 + digit;
                        }
                        text.Append((char)code);
                        break;
                    default: return false;
                }
            }
            return false;
        }

        private static bool Digits(string s, ref int at)
        {
            int start = at;
            while (at < s.Length && s[at] >= '0' && s[at] <= '9') at++;
            return at > start;
        }

        private static bool Number(string s, ref int at, out object value)
        {
            value = null;
            int start = at;
            if (s[at] == '-') at++;
            int first = at;
            if (!Digits(s, ref at) || s[first] == '0' && at > first + 1) return false;
            if (at < s.Length && s[at] == '.') { at++; if (!Digits(s, ref at)) return false; }
            if (at < s.Length && (s[at] == 'e' || s[at] == 'E'))
            {
                at++;
                if (at < s.Length && (s[at] == '+' || s[at] == '-')) at++;
                if (!Digits(s, ref at)) return false;
            }
            value = ToDouble(s.Substring(start, at - start));
            return true;
        }

        /// <summary>A decimal number that is known to be well formed. Mono throws where JavaScript gives infinity.</summary>
        internal static double ToDouble(string number)
        {
            try { return double.Parse(number, NumberStyles.Float, CultureInfo.InvariantCulture); }
            catch (OverflowException) { return number[0] == '-' ? double.NegativeInfinity : double.PositiveInfinity; }
        }
    }
}
