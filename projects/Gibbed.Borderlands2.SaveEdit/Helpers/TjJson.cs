/* TJ Ritz's Borderlands Save Editor
 * Copyright (c) 2026 TJ Ritz
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 */

// Added 2026-12-17: my JSON entry point, replacing the hand-rolled
// Helpers/Json.cs parser, writer and value model (709 lines written
// when this project targeted .NET Framework 4.0 and referenced no JSON
// library). Newtonsoft.Json does the parsing and writing now; this
// file only pins the behavior my editor depends on:
//   - strict JSON: no comments, no trailing commas, no trailing text
//   - date-looking strings stay strings (no date conversion)
//   - numbers keep their integer/float kind
//   - writing is two-space indented, ": " after keys, empty objects
//     and arrays inline, no trailing newline — byte-for-byte the
//     format SaveEdit.settings.json and my other JSON files already
//     have in the wild. The parser changed; the format did not.

using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class TjJson
    {
        public static JToken Parse(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            RejectNonStrictJson(text);

            using (var stringReader = new StringReader(text))
            using (var reader = new JsonTextReader(stringReader))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.FloatParseHandling = FloatParseHandling.Double;
                var value = JToken.ReadFrom(reader);
                if (reader.Read() == true)
                {
                    throw new JsonReaderException(
                        "unexpected trailing characters");
                }

                return value;
            }
        }

        // Newtonsoft's reader tolerates comments and trailing
        // commas; the old hand-rolled parser rejected both, and
        // settings files are strict JSON, so keep rejecting them.
        // String-aware scan: comment and comma shapes inside
        // string literals are data, not syntax.
        private static void RejectNonStrictJson(string text)
        {
            var inString = false;
            var escaped = false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (inString == true)
                {
                    if (escaped == true)
                    {
                        escaped = false;
                    }
                    else if (c == '\\')
                    {
                        escaped = true;
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }

                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                }
                else if (c == '/' && i + 1 < text.Length &&
                         (text[i + 1] == '/' || text[i + 1] == '*'))
                {
                    throw new JsonReaderException(
                        "comments are not strict JSON");
                }
                else if (c == ',')
                {
                    var j = i + 1;
                    while (j < text.Length &&
                           (text[j] == ' ' || text[j] == '\t' ||
                            text[j] == '\r' || text[j] == '\n'))
                    {
                        j++;
                    }

                    if (j < text.Length && (text[j] == '}' || text[j] == ']'))
                    {
                        throw new JsonReaderException(
                            "trailing comma is not strict JSON");
                    }
                }
            }
        }

        public static string Write(JToken value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            using (var stringWriter = new StringWriter(CultureInfo.InvariantCulture))
            using (var writer = new JsonTextWriter(stringWriter))
            {
                writer.Formatting = Formatting.Indented;
                writer.Indentation = 2;
                writer.IndentChar = ' ';
                value.WriteTo(writer);
                writer.Flush();
                return stringWriter.ToString();
            }
        }

        // Whole numbers stay whole in the written JSON (2, not 2.0),
        // matching what the old writer produced from its raw lexeme.
        public static JValue Number(double value)
        {
            if (value == Math.Truncate(value) &&
                value >= long.MinValue &&
                value <= long.MaxValue)
            {
                return new JValue((long)value);
            }

            return new JValue(value);
        }

        public static bool TryGetInt32(double? number, out int value)
        {
            value = 0;
            if (number.HasValue == false ||
                double.IsNaN(number.Value) == true ||
                double.IsInfinity(number.Value) == true ||
                number.Value != Math.Truncate(number.Value) ||
                number.Value < int.MinValue ||
                number.Value > int.MaxValue)
            {
                return false;
            }

            value = (int)number.Value;
            return true;
        }
    }

    internal static class TjJsonExtensions
    {
        public static string JsonStringOrNull(this JToken token)
        {
            return token != null && token.Type == JTokenType.String
                ? token.Value<string>()
                : null;
        }

        public static bool? JsonBoolOrNull(this JToken token)
        {
            return token != null && token.Type == JTokenType.Boolean
                ? token.Value<bool>()
                : (bool?)null;
        }

        public static double? JsonNumberOrNull(this JToken token)
        {
            return token != null &&
                   (token.Type == JTokenType.Integer ||
                    token.Type == JTokenType.Float)
                ? token.Value<double>()
                : (double?)null;
        }
    }
}
