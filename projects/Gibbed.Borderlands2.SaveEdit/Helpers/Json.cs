/* Copyright (c) 2019 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

// Added 2026-11-29: a minimal JSON value model, parser and writer for the
// backpack/bank JSON import/export (#178). This project targets net40 and
// references no JSON library, so JSON support lives here instead of in a
// NuGet package. Only what the import/export engine needs is implemented:
// objects, arrays, strings (with \u escapes), numbers, booleans and null.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal abstract class JsonValue
    {
    }

    internal sealed class JsonObject : JsonValue
    {
        private readonly List<KeyValuePair<string, JsonValue>> _Members =
            new List<KeyValuePair<string, JsonValue>>();

        public void Add(string name, JsonValue value)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            for (int i = 0; i < this._Members.Count; i++)
            {
                if (this._Members[i].Key == name)
                {
                    this._Members[i] = new KeyValuePair<string, JsonValue>(name, value);
                    return;
                }
            }

            this._Members.Add(new KeyValuePair<string, JsonValue>(name, value));
        }

        public bool TryGetValue(string name, out JsonValue value)
        {
            foreach (var member in this._Members)
            {
                if (member.Key == name)
                {
                    value = member.Value;
                    return true;
                }
            }

            value = null;
            return false;
        }

        public IEnumerable<KeyValuePair<string, JsonValue>> Members
        {
            get { return this._Members; }
        }
    }

    internal sealed class JsonArray : JsonValue
    {
        private readonly List<JsonValue> _Items = new List<JsonValue>();

        public void Add(JsonValue value)
        {
            this._Items.Add(value);
        }

        public IList<JsonValue> Items
        {
            get { return this._Items; }
        }

        public int Count
        {
            get { return this._Items.Count; }
        }
    }

    internal sealed class JsonString : JsonValue
    {
        public JsonString(string value)
        {
            this.Value = value;
        }

        public string Value { get; private set; }
    }

    internal sealed class JsonNumber : JsonValue
    {
        public JsonNumber(int value)
            : this((double)value, value.ToString(CultureInfo.InvariantCulture))
        {
        }

        public JsonNumber(double value, string raw)
        {
            this.Value = value;
            this.Raw = raw;
        }

        public double Value { get; private set; }

        // The original lexeme, so the writer reproduces numbers exactly.
        public string Raw { get; private set; }

        public bool TryGetInt32(out int value)
        {
            if (double.IsNaN(this.Value) == true ||
                double.IsInfinity(this.Value) == true ||
                this.Value != Math.Truncate(this.Value) ||
                this.Value < int.MinValue ||
                this.Value > int.MaxValue)
            {
                value = 0;
                return false;
            }

            value = (int)this.Value;
            return true;
        }
    }

    internal sealed class JsonBool : JsonValue
    {
        public JsonBool(bool value)
        {
            this.Value = value;
        }

        public bool Value { get; private set; }
    }

    internal sealed class JsonNull : JsonValue
    {
        public static readonly JsonNull Instance = new JsonNull();

        private JsonNull()
        {
        }
    }

    internal sealed class JsonParseException : Exception
    {
        public JsonParseException(string message)
            : base(message)
        {
        }
    }

    internal static class JsonParser
    {
        public static JsonValue Parse(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            var parser = new Parser(text);
            var value = parser.ParseValue();
            parser.SkipWhitespace();
            if (parser.HasMore == true)
            {
                throw new JsonParseException(
                    "unexpected trailing characters at offset " + parser.Position);
            }
            return value;
        }

        private sealed class Parser
        {
            private readonly string _Text;
            private int _Position;

            public Parser(string text)
            {
                this._Text = text;
                this._Position = 0;
            }

            public int Position
            {
                get { return this._Position; }
            }

            public bool HasMore
            {
                get { return this._Position < this._Text.Length; }
            }

            public void SkipWhitespace()
            {
                while (this._Position < this._Text.Length)
                {
                    var c = this._Text[this._Position];
                    if (c != ' ' && c != '\t' && c != '\n' && c != '\r')
                    {
                        break;
                    }
                    this._Position++;
                }
            }

            private JsonParseException Error(string message)
            {
                return new JsonParseException(message + " at offset " + this._Position);
            }

            private char Peek()
            {
                return this._Position < this._Text.Length ? this._Text[this._Position] : '\0';
            }

            private bool Take(char c)
            {
                if (this.Peek() != c)
                {
                    return false;
                }
                this._Position++;
                return true;
            }

            private void Expect(char c)
            {
                if (this.Take(c) == false)
                {
                    throw this.Error("expected '" + c + "'");
                }
            }

            public JsonValue ParseValue()
            {
                this.SkipWhitespace();
                if (this._Position >= this._Text.Length)
                {
                    throw this.Error("unexpected end of JSON text");
                }

                var c = this._Text[this._Position];
                switch (c)
                {
                    case '{':
                        return this.ParseObject();
                    case '[':
                        return this.ParseArray();
                    case '"':
                        return new JsonString(this.ParseString());
                    case 't':
                        this.ParseLiteral("true");
                        return new JsonBool(true);
                    case 'f':
                        this.ParseLiteral("false");
                        return new JsonBool(false);
                    case 'n':
                        this.ParseLiteral("null");
                        return JsonNull.Instance;
                    default:
                        return this.ParseNumber();
                }
            }

            private void ParseLiteral(string literal)
            {
                foreach (var c in literal)
                {
                    if (this._Position >= this._Text.Length || this._Text[this._Position] != c)
                    {
                        throw this.Error("expected '" + literal + "'");
                    }
                    this._Position++;
                }
            }

            private JsonObject ParseObject()
            {
                var obj = new JsonObject();
                this.Expect('{');
                this.SkipWhitespace();
                if (this.Take('}') == true)
                {
                    return obj;
                }

                while (true)
                {
                    this.SkipWhitespace();
                    if (this.Peek() != '"')
                    {
                        throw this.Error("expected a string object key");
                    }
                    var key = this.ParseString();
                    this.SkipWhitespace();
                    this.Expect(':');
                    var value = this.ParseValue();
                    obj.Add(key, value);
                    this.SkipWhitespace();
                    if (this.Take(',') == true)
                    {
                        continue;
                    }
                    this.Expect('}');
                    return obj;
                }
            }

            private JsonArray ParseArray()
            {
                var array = new JsonArray();
                this.Expect('[');
                this.SkipWhitespace();
                if (this.Take(']') == true)
                {
                    return array;
                }

                while (true)
                {
                    var value = this.ParseValue();
                    array.Add(value);
                    this.SkipWhitespace();
                    if (this.Take(',') == true)
                    {
                        continue;
                    }
                    this.Expect(']');
                    return array;
                }
            }

            private string ParseString()
            {
                this.Expect('"');
                var sb = new StringBuilder();
                while (true)
                {
                    if (this._Position >= this._Text.Length)
                    {
                        throw this.Error("unterminated string");
                    }

                    var c = this._Text[this._Position++];
                    if (c == '"')
                    {
                        return sb.ToString();
                    }

                    if (c == '\\')
                    {
                        if (this._Position >= this._Text.Length)
                        {
                            throw this.Error("unterminated escape sequence");
                        }
                        var escape = this._Text[this._Position++];
                        switch (escape)
                        {
                            case '"':
                                sb.Append('"');
                                break;
                            case '\\':
                                sb.Append('\\');
                                break;
                            case '/':
                                sb.Append('/');
                                break;
                            case 'b':
                                sb.Append('\b');
                                break;
                            case 'f':
                                sb.Append('\f');
                                break;
                            case 'n':
                                sb.Append('\n');
                                break;
                            case 'r':
                                sb.Append('\r');
                                break;
                            case 't':
                                sb.Append('\t');
                                break;
                            case 'u':
                            {
                                var codeUnit = this.ParseHex4();
                                if (char.IsHighSurrogate((char)codeUnit) == true)
                                {
                                    if (this._Position + 1 < this._Text.Length &&
                                        this._Text[this._Position] == '\\' &&
                                        this._Text[this._Position + 1] == 'u')
                                    {
                                        this._Position += 2;
                                        var low = this.ParseHex4();
                                        if (char.IsLowSurrogate((char)low) == true)
                                        {
                                            sb.Append(char.ConvertFromUtf32(
                                                0x10000 + ((codeUnit - 0xD800) << 10) + (low - 0xDC00)));
                                            break;
                                        }
                                        throw this.Error("invalid low surrogate in string escape");
                                    }
                                    throw this.Error("unpaired high surrogate in string escape");
                                }
                                sb.Append((char)codeUnit);
                                break;
                            }
                            default:
                                throw this.Error("invalid escape sequence '\\" + escape + "'");
                        }
                        continue;
                    }

                    if (c < 0x20)
                    {
                        throw this.Error("unescaped control character in string");
                    }
                    sb.Append(c);
                }
            }

            private int ParseHex4()
            {
                var value = 0;
                for (int i = 0; i < 4; i++)
                {
                    if (this._Position >= this._Text.Length)
                    {
                        throw this.Error("truncated unicode escape in string");
                    }
                    var c = this._Text[this._Position++];
                    value <<= 4;
                    if (c >= '0' && c <= '9')
                    {
                        value |= c - '0';
                    }
                    else if (c >= 'a' && c <= 'f')
                    {
                        value |= c - 'a' + 10;
                    }
                    else if (c >= 'A' && c <= 'F')
                    {
                        value |= c - 'A' + 10;
                    }
                    else
                    {
                        throw this.Error("invalid hex digit '" + c + "' in unicode escape");
                    }
                }
                return value;
            }

            private JsonNumber ParseNumber()
            {
                var start = this._Position;
                this.Take('-');
                if (this.Peek() == '0')
                {
                    this._Position++;
                }
                else if (this.Peek() >= '1' && this.Peek() <= '9')
                {
                    while (this.Peek() >= '0' && this.Peek() <= '9')
                    {
                        this._Position++;
                    }
                }
                else
                {
                    throw this.Error("invalid number");
                }

                if (this.Peek() == '.')
                {
                    this._Position++;
                    if (this.Peek() < '0' || this.Peek() > '9')
                    {
                        throw this.Error("invalid number");
                    }
                    while (this.Peek() >= '0' && this.Peek() <= '9')
                    {
                        this._Position++;
                    }
                }

                if (this.Peek() == 'e' || this.Peek() == 'E')
                {
                    this._Position++;
                    if (this.Peek() == '+' || this.Peek() == '-')
                    {
                        this._Position++;
                    }
                    if (this.Peek() < '0' || this.Peek() > '9')
                    {
                        throw this.Error("invalid number");
                    }
                    while (this.Peek() >= '0' && this.Peek() <= '9')
                    {
                        this._Position++;
                    }
                }

                var raw = this._Text.Substring(start, this._Position - start);
                double value;
                if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value) == false)
                {
                    throw this.Error("invalid number '" + raw + "'");
                }
                return new JsonNumber(value, raw);
            }
        }
    }

    internal static class JsonWriter
    {
        public static string Write(JsonValue value)
        {
            var sb = new StringBuilder();
            WriteValue(sb, value, 0);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, JsonValue value, int indent)
        {
            var obj = value as JsonObject;
            if (obj != null)
            {
                WriteObject(sb, obj, indent);
                return;
            }

            var array = value as JsonArray;
            if (array != null)
            {
                WriteArray(sb, array, indent);
                return;
            }

            var str = value as JsonString;
            if (str != null)
            {
                WriteString(sb, str.Value);
                return;
            }

            var num = value as JsonNumber;
            if (num != null)
            {
                sb.Append(num.Raw);
                return;
            }

            var boolean = value as JsonBool;
            if (boolean != null)
            {
                sb.Append(boolean.Value == true ? "true" : "false");
                return;
            }

            if (value is JsonNull)
            {
                sb.Append("null");
                return;
            }

            throw new ArgumentException("unsupported JSON value", nameof(value));
        }

        private static void WriteObject(StringBuilder sb, JsonObject obj, int indent)
        {
            var members = new List<KeyValuePair<string, JsonValue>>(obj.Members);
            if (members.Count == 0)
            {
                sb.Append("{}");
                return;
            }

            sb.Append('{');
            sb.Append(Environment.NewLine);
            for (int i = 0; i < members.Count; i++)
            {
                Indent(sb, indent + 1);
                WriteString(sb, members[i].Key);
                sb.Append(": ");
                WriteValue(sb, members[i].Value, indent + 1);
                if (i + 1 < members.Count)
                {
                    sb.Append(',');
                }
                sb.Append(Environment.NewLine);
            }
            Indent(sb, indent);
            sb.Append('}');
        }

        private static void WriteArray(StringBuilder sb, JsonArray array, int indent)
        {
            if (array.Count == 0)
            {
                sb.Append("[]");
                return;
            }

            sb.Append('[');
            sb.Append(Environment.NewLine);
            for (int i = 0; i < array.Count; i++)
            {
                Indent(sb, indent + 1);
                WriteValue(sb, array.Items[i], indent + 1);
                if (i + 1 < array.Count)
                {
                    sb.Append(',');
                }
                sb.Append(Environment.NewLine);
            }
            Indent(sb, indent);
            sb.Append(']');
        }

        private static void Indent(StringBuilder sb, int indent)
        {
            for (int i = 0; i < indent; i++)
            {
                sb.Append("  ");
            }
        }

        private static void WriteString(StringBuilder sb, string text)
        {
            sb.Append('"');
            if (text != null)
            {
                foreach (var c in text)
                {
                    switch (c)
                    {
                        case '"':
                            sb.Append("\\\"");
                            break;
                        case '\\':
                            sb.Append("\\\\");
                            break;
                        case '\b':
                            sb.Append("\\b");
                            break;
                        case '\f':
                            sb.Append("\\f");
                            break;
                        case '\n':
                            sb.Append("\\n");
                            break;
                        case '\r':
                            sb.Append("\\r");
                            break;
                        case '\t':
                            sb.Append("\\t");
                            break;
                        default:
                            if (c < 0x20)
                            {
                                sb.Append("\\u");
                                sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            }
                            else
                            {
                                sb.Append(c);
                            }
                            break;
                    }
                }
            }
            sb.Append('"');
        }
    }
}
