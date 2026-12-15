using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace RoadsterRace.Tests.EditMode
{
    /// <summary>
    /// A strict JSON reader for the diagnostics tests, so the export is checked by something other than its own writer.
    /// Objects are Dictionary&lt;string, object&gt;, arrays List&lt;object&gt;, numbers double, plus string, bool and null.
    /// Rejects trailing commas, duplicate keys, bad escapes, control characters in strings and trailing text.
    /// </summary>
    public static class MiniJson
    {
        public static object Parse(string text)
        {
            var reader = new Reader(text);
            reader.SkipWhitespace();
            object value = reader.ReadValue();
            reader.SkipWhitespace();
            if (!reader.AtEnd)
            {
                throw reader.Error("trailing text");
            }
            return value;
        }

        private sealed class Reader
        {
            private readonly string _text;
            private int _index;

            public Reader(string text)
            {
                _text = text;
            }

            public bool AtEnd => _index >= _text.Length;

            public FormatException Error(string message)
            {
                return new FormatException("JSON " + message + " at " + _index);
            }

            public void SkipWhitespace()
            {
                while (_index < _text.Length && (_text[_index] == ' ' || _text[_index] == '\n' || _text[_index] == '\r' || _text[_index] == '\t'))
                {
                    _index++;
                }
            }

            public object ReadValue()
            {
                if (AtEnd)
                {
                    throw Error("unexpected end");
                }
                char c = _text[_index];
                if (c == '{') return ReadObject();
                if (c == '[') return ReadArray();
                if (c == '"') return ReadString();
                if (Match("true")) return true;
                if (Match("false")) return false;
                if (Match("null")) return null;
                return ReadNumber();
            }

            private bool Match(string word)
            {
                if (string.CompareOrdinal(_text, _index, word, 0, word.Length) == 0)
                {
                    _index += word.Length;
                    return true;
                }
                return false;
            }

            private Dictionary<string, object> ReadObject()
            {
                var result = new Dictionary<string, object>();
                _index++;
                SkipWhitespace();
                if (Peek('}'))
                {
                    _index++;
                    return result;
                }
                while (true)
                {
                    SkipWhitespace();
                    if (AtEnd || _text[_index] != '"')
                    {
                        throw Error("expected a key");
                    }
                    string key = ReadString();
                    if (result.ContainsKey(key))
                    {
                        throw Error("duplicate key " + key);
                    }
                    SkipWhitespace();
                    Expect(':');
                    SkipWhitespace();
                    result[key] = ReadValue();
                    SkipWhitespace();
                    if (Peek(','))
                    {
                        _index++;
                        continue;
                    }
                    Expect('}');
                    return result;
                }
            }

            private List<object> ReadArray()
            {
                var result = new List<object>();
                _index++;
                SkipWhitespace();
                if (Peek(']'))
                {
                    _index++;
                    return result;
                }
                while (true)
                {
                    SkipWhitespace();
                    result.Add(ReadValue());
                    SkipWhitespace();
                    if (Peek(','))
                    {
                        _index++;
                        continue;
                    }
                    Expect(']');
                    return result;
                }
            }

            private string ReadString()
            {
                var builder = new StringBuilder();
                _index++;
                while (true)
                {
                    if (AtEnd)
                    {
                        throw Error("unterminated string");
                    }
                    char c = _text[_index++];
                    if (c == '"')
                    {
                        return builder.ToString();
                    }
                    if (c < 0x20)
                    {
                        throw Error("control character in string");
                    }
                    if (c != '\\')
                    {
                        builder.Append(c);
                        continue;
                    }
                    if (AtEnd)
                    {
                        throw Error("bad escape");
                    }
                    char e = _text[_index++];
                    switch (e)
                    {
                        case '"': builder.Append('"'); break;
                        case '\\': builder.Append('\\'); break;
                        case '/': builder.Append('/'); break;
                        case 'n': builder.Append('\n'); break;
                        case 'r': builder.Append('\r'); break;
                        case 't': builder.Append('\t'); break;
                        case 'b': builder.Append('\b'); break;
                        case 'f': builder.Append('\f'); break;
                        case 'u':
                            if (_index + 4 > _text.Length)
                            {
                                throw Error("bad unicode escape");
                            }
                            builder.Append((char)int.Parse(_text.Substring(_index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                            _index += 4;
                            break;
                        default:
                            throw Error("bad escape");
                    }
                }
            }

            private double ReadNumber()
            {
                int start = _index;
                while (_index < _text.Length && "+-0123456789.eE".IndexOf(_text[_index]) >= 0)
                {
                    _index++;
                }
                double value;
                if (_index == start || !double.TryParse(_text.Substring(start, _index - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                {
                    throw Error("bad number");
                }
                return value;
            }

            private bool Peek(char c)
            {
                return _index < _text.Length && _text[_index] == c;
            }

            private void Expect(char c)
            {
                if (!Peek(c))
                {
                    throw Error("expected '" + c + "'");
                }
                _index++;
            }
        }
    }
}
