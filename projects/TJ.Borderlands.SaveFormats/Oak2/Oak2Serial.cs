/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Borderlands 4 (Oak2) item serial codec: the "@U..." text
 * form of an item. The serial is a custom base-85 wrapping
 * (bit-reversed bytes, "/" standing in for the alphabet's
 * "|") around a bit-packed token stream: separators,
 * varints, varbits, part references and strings. Decoding
 * and re-encoding a real serial reproduces it exactly,
 * which is the proof this codec reads the format the game
 * writes; the editor shows the decoded token text and
 * validates an edited serial by that same round-trip
 * before anything is written.
 *
 * Format facts were established in TJ's Borderlands 4
 * research against Squiggs' Scooters Toolbox (MIT) serial
 * work and proven on thousands of real item serials from
 * donated saves; this is TJ's own implementation of those
 * facts. Part names and stat tables are a later stream —
 * tokens are shown as stored, never guessed at.
 */

using System;
using System.Collections.Generic;
using System.Text;

namespace TJ.Borderlands.SaveFormats
{
    public enum Oak2SerialTokenKind
    {
        Separator1,
        Separator2,
        VarInt,
        VarBit,
        Part,
        Text,
    }

    public enum Oak2SerialPartKind
    {
        None,
        Integer,
        List,
    }

    /// <summary>One value inside a part's list payload.</summary>
    public sealed class Oak2SerialPartValue
    {
        public bool IsVarBit { get; set; }
        public long Value { get; set; }
    }

    /// <summary>One token of a decoded Borderlands 4 item serial.</summary>
    public sealed class Oak2SerialToken
    {
        public Oak2SerialTokenKind Kind { get; set; }

        // VarInt / VarBit payload.
        public long Value { get; set; }

        // Part payload.
        public Oak2SerialPartKind PartKind { get; set; }
        public long PartIndex { get; set; }
        public long PartValue { get; set; }
        public List<Oak2SerialPartValue> PartValues { get; set; }

        // Text payload.
        public string Text { get; set; }
    }

    /// <summary>
    /// Decode, re-encode and validate Borderlands 4 item
    /// serials. A serial this codec cannot round-trip
    /// exactly is refused plainly instead of written.
    /// </summary>
    public static class Oak2Serial
    {
        private const string Alphabet =
            "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz" +
            "!#$%&()*+-;<=>?@^_`{|}~";

        private static readonly int[] _Reverse8 = BuildReverse8();

        private static int[] BuildReverse8()
        {
            var table = new int[256];
            for (int b = 0; b < 256; b++)
            {
                int reversed = 0;
                for (int i = 0; i < 8; i++)
                {
                    if ((b & (1 << i)) != 0)
                    {
                        reversed |= 1 << (7 - i);
                    }
                }
                table[b] = reversed;
            }
            return table;
        }

        // ---- Base-85 wrapping ----

        public static byte[] Base85Decode(string serial)
        {
            if (serial == null)
            {
                throw new ArgumentNullException(nameof(serial));
            }
            var text = serial.Trim();
            if (text.StartsWith("@U", StringComparison.Ordinal) == true ||
                text.StartsWith("@u", StringComparison.Ordinal) == true)
            {
                text = text.Substring(2);
            }
            var compact = new StringBuilder();
            foreach (var c in text)
            {
                if (char.IsWhiteSpace(c) == false)
                {
                    compact.Append(c == '/' ? '|' : c);
                }
            }
            text = compact.ToString();
            if (text.Length == 0)
            {
                return new byte[0];
            }

            int pad = (5 - text.Length % 5) % 5;
            var padded = text + new string(Alphabet[Alphabet.Length - 1], pad);
            var output = new List<byte>();
            for (int i = 0; i < padded.Length; i += 5)
            {
                uint acc = 0;
                for (int j = 0; j < 5; j++)
                {
                    int index = Alphabet.IndexOf(padded[i + j]);
                    if (index < 0)
                    {
                        throw new FormatException(
                            "That item serial has a character the Borderlands 4 serial alphabet does not use.");
                    }
                    acc = unchecked(acc * 85u + (uint)index);
                }
                output.Add((byte)_Reverse8[(acc >> 24) & 0xFF]);
                output.Add((byte)_Reverse8[(acc >> 16) & 0xFF]);
                output.Add((byte)_Reverse8[(acc >> 8) & 0xFF]);
                output.Add((byte)_Reverse8[acc & 0xFF]);
            }
            int usable = pad > 0 ? output.Count - pad : output.Count;
            return output.GetRange(0, usable).ToArray();
        }

        public static string Base85Encode(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            int pad = (4 - data.Length % 4) % 4;
            var padded = new byte[data.Length + pad];
            for (int i = 0; i < data.Length; i++)
            {
                padded[i] = (byte)_Reverse8[data[i]];
            }
            var output = new StringBuilder();
            for (int i = 0; i < padded.Length; i += 4)
            {
                uint acc = ((uint)padded[i] << 24) |
                           ((uint)padded[i + 1] << 16) |
                           ((uint)padded[i + 2] << 8) |
                           padded[i + 3];
                var chars = new char[5];
                for (int j = 4; j >= 0; j--)
                {
                    chars[j] = Alphabet[(int)(acc % 85u)];
                    acc /= 85u;
                }
                output.Append(chars);
            }
            var text = output.ToString();
            if (pad > 0)
            {
                text = text.Substring(0, text.Length - pad * 5 / 4);
            }
            // Stored form: the game writes "/" where the
            // alphabet has "|".
            return "@U" + text.Replace('|', '/');
        }

        // ---- Bit stream ----

        private sealed class BitReader
        {
            private readonly byte[] _Data;
            private int _Pos;

            public BitReader(byte[] data)
            {
                this._Data = data;
            }

            public int Read()
            {
                if (this._Pos >= this._Data.Length * 8)
                {
                    return -1;
                }
                int bit = (this._Data[this._Pos >> 3] >> (7 - (this._Pos & 7))) & 1;
                this._Pos++;
                return bit;
            }

            public int ReadN(int count)
            {
                int value = 0;
                for (int i = 0; i < count; i++)
                {
                    int bit = this.Read();
                    if (bit < 0)
                    {
                        return -1;
                    }
                    value = (value << 1) | bit;
                }
                return value;
            }
        }

        private sealed class BitWriter
        {
            private readonly List<int> _Bits = new List<int>();

            public void Write(params int[] bits)
            {
                foreach (var bit in bits)
                {
                    this._Bits.Add(bit & 1);
                }
            }

            public byte[] ToBytes()
            {
                var bytes = new byte[(this._Bits.Count + 7) / 8];
                for (int i = 0; i < this._Bits.Count; i++)
                {
                    if (this._Bits[i] != 0)
                    {
                        bytes[i >> 3] |= (byte)(1 << (7 - (i & 7)));
                    }
                }
                return bytes;
            }
        }

        private static int Mirror4(int value)
        {
            return ((value >> 3) & 1) | ((value >> 1) & 2) |
                   ((value << 1) & 4) | ((value << 3) & 8);
        }

        private static int Mirror5(int value)
        {
            int result = 0;
            for (int i = 0; i < 5; i++)
            {
                result = (result << 1) | ((value >> i) & 1);
            }
            return result;
        }

        private static long ReadVarInt(BitReader reader)
        {
            long output = 0;
            int shift = 0;
            for (int i = 0; i < 4; i++)
            {
                int nibble = reader.ReadN(4);
                if (nibble < 0)
                {
                    return -1;
                }
                output |= (long)Mirror4(nibble & 15) << shift;
                shift += 4;
                int continuation = reader.Read();
                if (continuation < 0)
                {
                    return -1;
                }
                if (continuation == 0)
                {
                    break;
                }
            }
            return output;
        }

        private static long ReadVarBit(BitReader reader)
        {
            int rawLength = reader.ReadN(5);
            if (rawLength < 0)
            {
                return -1;
            }
            int length = Mirror5(rawLength & 31);
            if (length == 0)
            {
                return 0;
            }
            long value = 0;
            for (int i = 0; i < length; i++)
            {
                int bit = reader.Read();
                if (bit < 0)
                {
                    return -1;
                }
                value |= (long)bit << i;
            }
            return value;
        }

        // Token tags: 00 / 01 are the separators, then a
        // third bit picks varint (100), part (101), varbit
        // (110) or string (111). -1 means the stream ended.
        private static int NextTokenTag(BitReader reader)
        {
            int first = reader.Read();
            int second = reader.Read();
            if (first < 0 || second < 0)
            {
                return -1;
            }
            int tag = (first << 1) | second;
            if (tag == 0 || tag == 1)
            {
                return tag;
            }
            int third = reader.Read();
            if (third < 0)
            {
                return -1;
            }
            return (tag << 1) | third;
        }

        private static Oak2SerialToken ReadPart(BitReader reader)
        {
            long index = ReadVarInt(reader);
            if (index < 0)
            {
                return null;
            }
            int flag1 = reader.Read();
            if (flag1 < 0)
            {
                return null;
            }
            if (flag1 == 1)
            {
                long value = ReadVarInt(reader);
                if (value < 0)
                {
                    return null;
                }
                reader.Read();
                reader.Read();
                reader.Read();
                return new Oak2SerialToken
                {
                    Kind = Oak2SerialTokenKind.Part,
                    PartKind = Oak2SerialPartKind.Integer,
                    PartIndex = index,
                    PartValue = value,
                };
            }
            int flag2 = reader.ReadN(2);
            if (flag2 < 0)
            {
                return null;
            }
            if (flag2 == 2)
            {
                return new Oak2SerialToken
                {
                    Kind = Oak2SerialTokenKind.Part,
                    PartKind = Oak2SerialPartKind.None,
                    PartIndex = index,
                };
            }
            if (flag2 == 1)
            {
                if (NextTokenTag(reader) != 1)
                {
                    return null;
                }
                var values = new List<Oak2SerialPartValue>();
                while (true)
                {
                    int tag = NextTokenTag(reader);
                    if (tag < 0)
                    {
                        return null;
                    }
                    if (tag == 0)
                    {
                        break;
                    }
                    if (tag == 4)
                    {
                        long value = ReadVarInt(reader);
                        if (value < 0)
                        {
                            return null;
                        }
                        values.Add(new Oak2SerialPartValue { IsVarBit = false, Value = value });
                    }
                    else if (tag == 6)
                    {
                        long value = ReadVarBit(reader);
                        if (value < 0)
                        {
                            return null;
                        }
                        values.Add(new Oak2SerialPartValue { IsVarBit = true, Value = value });
                    }
                    else
                    {
                        return null;
                    }
                }
                return new Oak2SerialToken
                {
                    Kind = Oak2SerialTokenKind.Part,
                    PartKind = Oak2SerialPartKind.List,
                    PartIndex = index,
                    PartValues = values,
                };
            }
            return null;
        }

        private static string ReadText(BitReader reader)
        {
            long length = ReadVarInt(reader);
            if (length < 0 || length > 4096)
            {
                return null;
            }
            var builder = new StringBuilder();
            for (long i = 0; i < length; i++)
            {
                int code = 0;
                for (int bit = 0; bit < 7; bit++)
                {
                    int value = reader.Read();
                    if (value < 0)
                    {
                        return null;
                    }
                    code |= value << bit;
                }
                builder.Append((char)code);
            }
            return builder.ToString();
        }

        /// <summary>
        /// Decodes a serial into its token stream. Throws
        /// FormatException with a plain reason when the text
        /// is not a Borderlands 4 serial this codec reads.
        /// </summary>
        public static List<Oak2SerialToken> Decode(string serial)
        {
            var data = Base85Decode(serial);
            if (data.Length == 0)
            {
                throw new FormatException("That item serial is empty.");
            }
            var reader = new BitReader(data);
            // Seven header bits precede the token stream.
            for (int i = 0; i < 7; i++)
            {
                if (reader.Read() < 0)
                {
                    throw new FormatException("That item serial is too short to be a Borderlands 4 item.");
                }
            }
            var tokens = new List<Oak2SerialToken>();
            while (true)
            {
                int tag = NextTokenTag(reader);
                if (tag < 0)
                {
                    break;
                }
                switch (tag)
                {
                    case 0:
                        tokens.Add(new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator1 });
                        break;
                    case 1:
                        tokens.Add(new Oak2SerialToken { Kind = Oak2SerialTokenKind.Separator2 });
                        break;
                    case 4:
                    {
                        long value = ReadVarInt(reader);
                        if (value < 0) { return tokens; }
                        tokens.Add(new Oak2SerialToken { Kind = Oak2SerialTokenKind.VarInt, Value = value });
                        break;
                    }
                    case 6:
                    {
                        long value = ReadVarBit(reader);
                        if (value < 0) { return tokens; }
                        tokens.Add(new Oak2SerialToken { Kind = Oak2SerialTokenKind.VarBit, Value = value });
                        break;
                    }
                    case 5:
                    {
                        var part = ReadPart(reader);
                        if (part == null) { return tokens; }
                        tokens.Add(part);
                        break;
                    }
                    case 7:
                    {
                        var text = ReadText(reader);
                        if (text == null) { return tokens; }
                        tokens.Add(new Oak2SerialToken { Kind = Oak2SerialTokenKind.Text, Text = text });
                        break;
                    }
                    default:
                        return tokens;
                }
            }
            return tokens;
        }

        private static void WriteVarInt(BitWriter writer, long value)
        {
            uint remaining = (uint)(value & 0xFFFFFFFFL);
            int bits = 0;
            uint probe = remaining;
            while (probe != 0)
            {
                bits++;
                probe >>= 1;
            }
            if (bits == 0)
            {
                bits = 1;
            }
            if (bits > 16)
            {
                bits = 16;
            }
            while (bits > 4)
            {
                for (int i = 0; i < 4; i++)
                {
                    writer.Write((int)(remaining & 1));
                    remaining >>= 1;
                    bits--;
                }
                writer.Write(1);
            }
            if (bits > 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (bits > 0)
                    {
                        writer.Write((int)(remaining & 1));
                        remaining >>= 1;
                        bits--;
                    }
                    else
                    {
                        writer.Write(0);
                    }
                }
                writer.Write(0);
            }
        }

        private static void WriteVarBit(BitWriter writer, long value)
        {
            uint remaining = (uint)(value & 0xFFFFFFFFL);
            int bits = 0;
            uint probe = remaining;
            while (probe != 0)
            {
                bits++;
                probe >>= 1;
            }
            if (bits > 31)
            {
                bits = 31;
            }
            int length = bits;
            for (int i = 0; i < 5; i++)
            {
                writer.Write(length & 1);
                length >>= 1;
            }
            for (int i = 0; i < bits; i++)
            {
                writer.Write((int)(remaining & 1));
                remaining >>= 1;
            }
        }

        private static void WritePart(BitWriter writer, Oak2SerialToken token)
        {
            WriteVarInt(writer, token.PartIndex);
            switch (token.PartKind)
            {
                case Oak2SerialPartKind.None:
                    writer.Write(0, 1, 0);
                    break;
                case Oak2SerialPartKind.Integer:
                    writer.Write(1);
                    WriteVarInt(writer, token.PartValue);
                    writer.Write(0, 0, 0);
                    break;
                case Oak2SerialPartKind.List:
                    writer.Write(0, 0, 1);
                    writer.Write(0, 1);
                    if (token.PartValues != null)
                    {
                        foreach (var value in token.PartValues)
                        {
                            if (value.IsVarBit == true)
                            {
                                writer.Write(1, 1, 0);
                                WriteVarBit(writer, value.Value);
                            }
                            else
                            {
                                writer.Write(1, 0, 0);
                                WriteVarInt(writer, value.Value);
                            }
                        }
                    }
                    writer.Write(0, 0);
                    break;
            }
        }

        /// <summary>Re-encodes a token stream to its "@U..." serial text.</summary>
        public static string Encode(List<Oak2SerialToken> tokens)
        {
            var writer = new BitWriter();
            writer.Write(0, 0, 1, 0, 0, 0, 0);
            foreach (var token in tokens)
            {
                switch (token.Kind)
                {
                    case Oak2SerialTokenKind.Separator1:
                        writer.Write(0, 0);
                        break;
                    case Oak2SerialTokenKind.Separator2:
                        writer.Write(0, 1);
                        break;
                    case Oak2SerialTokenKind.VarInt:
                        writer.Write(1, 0, 0);
                        WriteVarInt(writer, token.Value);
                        break;
                    case Oak2SerialTokenKind.VarBit:
                        writer.Write(1, 1, 0);
                        WriteVarBit(writer, token.Value);
                        break;
                    case Oak2SerialTokenKind.Part:
                        writer.Write(1, 0, 1);
                        WritePart(writer, token);
                        break;
                    case Oak2SerialTokenKind.Text:
                    {
                        writer.Write(1, 1, 1);
                        var text = token.Text ?? string.Empty;
                        WriteVarInt(writer, text.Length);
                        foreach (var c in text)
                        {
                            int code = c & 0x7F;
                            for (int bit = 0; bit < 7; bit++)
                            {
                                writer.Write((code >> bit) & 1);
                            }
                        }
                        break;
                    }
                }
            }
            return Base85Encode(writer.ToBytes());
        }

        /// <summary>
        /// The decoded token text players share ("1, 2, 3 |
        /// {12} {34:5}"), as stored — part indices, not
        /// invented part names.
        /// </summary>
        public static string DecodeToText(string serial)
        {
            return TokensToText(Decode(serial));
        }

        public static string TokensToText(List<Oak2SerialToken> tokens)
        {
            var blocks = new List<string>();
            var current = new List<string>();
            var parts = new List<string>();
            foreach (var token in tokens)
            {
                switch (token.Kind)
                {
                    case Oak2SerialTokenKind.Separator1:
                        if (current.Count > 0)
                        {
                            blocks.Add(string.Join(", ", current.ToArray()));
                        }
                        blocks.Add("|");
                        current = new List<string>();
                        break;
                    case Oak2SerialTokenKind.Separator2:
                        break;
                    case Oak2SerialTokenKind.VarInt:
                    case Oak2SerialTokenKind.VarBit:
                        current.Add(token.Value.ToString());
                        break;
                    case Oak2SerialTokenKind.Part:
                        if (token.PartKind == Oak2SerialPartKind.None)
                        {
                            parts.Add("{" + token.PartIndex + "}");
                        }
                        else if (token.PartKind == Oak2SerialPartKind.Integer)
                        {
                            parts.Add("{" + token.PartIndex + ":" + token.PartValue + "}");
                        }
                        else
                        {
                            var values = new List<string>();
                            if (token.PartValues != null)
                            {
                                foreach (var value in token.PartValues)
                                {
                                    values.Add(value.Value.ToString());
                                }
                            }
                            parts.Add("{" + token.PartIndex + ":[" +
                                      string.Join(" ", values.ToArray()) + "]}");
                        }
                        break;
                    case Oak2SerialTokenKind.Text:
                        parts.Add("\"" + token.Text + "\"");
                        break;
                }
            }
            var nonPipe = new List<string>();
            int empties = 0;
            foreach (var block in blocks)
            {
                if (block != "|")
                {
                    nonPipe.Add(block);
                    if (block.Length == 0)
                    {
                        empties++;
                    }
                }
            }
            var kept = new List<string>();
            foreach (var block in nonPipe)
            {
                if (block.Length > 0)
                {
                    kept.Add(block);
                }
            }
            var output = string.Join("| ", kept.ToArray());
            output += new string('|', empties);
            if (parts.Count > 0)
            {
                output += (output.Length > 0 ? " " : string.Empty) +
                          string.Join(" ", parts.ToArray());
            }
            output += "|";
            return output.Trim();
        }

        /// <summary>
        /// True when the serial decodes and re-encodes to
        /// itself exactly (the "/" and "|" spellings count as
        /// the same serial). The editor only writes serials
        /// that pass this; anything else is refused with the
        /// plain reason in error.
        /// </summary>
        public static bool TryValidate(string serial, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(serial) == true ||
                serial.Trim().Length == 0)
            {
                error = "That item serial is empty.";
                return false;
            }
            try
            {
                var tokens = Decode(serial);
                if (tokens.Count == 0)
                {
                    error = "That item serial has no item data in it.";
                    return false;
                }
                var reencoded = Encode(tokens);
                if (Normalize(reencoded) != Normalize(serial.Trim()))
                {
                    error = "That item serial does not round-trip through the Borderlands 4 serial codec, so I will not write it and risk the game deleting the item.";
                    return false;
                }
                return true;
            }
            catch (FormatException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static string Normalize(string serial)
        {
            return serial.Replace('/', '|');
        }
    }
}
