/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>
    /// LZO1X compression as used by the WillowTwo outer wrapper.
    /// The decompressor implements the standard LZO1X stream
    /// format (literal runs, M1–M4 matches, end marker
    /// 11 00 00). The compressor emits LZO1X-1 streams, matching
    /// the output existing writers produce; the game accepts any
    /// valid LZO1X stream.
    /// </summary>
    public static class Lzo1x
    {
        public static byte[] Decompress(byte[] input, int offset, int count, int expectedLength)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }
            if (count <= 0)
            {
                throw new SaveCorruptionException("LZO stream is empty");
            }
            if (offset < 0 || offset + count > input.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }
            var output = new byte[expectedLength];
            int ip = offset;
            int ipEnd = offset + count;
            int op = 0;
            int t = 0;

            // States: 0 loop top, 1 first literal run, 2 match,
            // 3 match next (t = pending literals), 4 match done.
            int state;
            if (input[ip] > 17)
            {
                t = input[ip++] - 17;
                if (t < 4)
                {
                    state = 3;
                }
                else
                {
                    CopyLiterals(input, ref ip, ipEnd, output, ref op, t);
                    state = 1;
                }
            }
            else
            {
                state = 0;
            }

            while (true)
            {
                if (state == 0)
                {
                    t = NextByte(input, ref ip, ipEnd, offset);
                    if (t >= 16)
                    {
                        state = 2;
                        continue;
                    }
                    if (t == 0)
                    {
                        while (true)
                        {
                            int b = NextByte(input, ref ip, ipEnd, offset);
                            if (b != 0)
                            {
                                t += 15 + b;
                                break;
                            }
                            t += 255;
                        }
                    }
                    CopyLiterals(input, ref ip, ipEnd, output, ref op, t + 3);
                    state = 1;
                    continue;
                }
                if (state == 1)
                {
                    t = NextByte(input, ref ip, ipEnd, offset);
                    if (t >= 16)
                    {
                        state = 2;
                        continue;
                    }
                    int mpos = op - (1 + 0x0800) - (t >> 2) -
                               (NextByte(input, ref ip, ipEnd, offset) << 2);
                    CopyMatch(output, ref op, mpos, 3);
                    state = 4;
                    continue;
                }
                if (state == 3)
                {
                    CopyLiterals(input, ref ip, ipEnd, output, ref op, t);
                    t = NextByte(input, ref ip, ipEnd, offset);
                    state = 2;
                    continue;
                }
                if (state == 4)
                {
                    t = input[ip - 2] & 3;
                    state = t == 0 ? 0 : 3;
                    continue;
                }
                // state == 2: match, t is the control byte.
                if (t >= 64)
                {
                    int mpos = op - 1 - ((t >> 2) & 7) -
                               (NextByte(input, ref ip, ipEnd, offset) << 3);
                    int length = (t >> 5) - 1 + 2;
                    CopyMatch(output, ref op, mpos, length);
                }
                else if (t >= 32)
                {
                    int tt = t & 31;
                    if (tt == 0)
                    {
                        while (true)
                        {
                            int b = NextByte(input, ref ip, ipEnd, offset);
                            if (b != 0)
                            {
                                tt += 31 + b;
                                break;
                            }
                            tt += 255;
                        }
                    }
                    int b0 = NextByte(input, ref ip, ipEnd, offset);
                    int b1 = NextByte(input, ref ip, ipEnd, offset);
                    int mpos = op - 1 - (b0 >> 2) - (b1 << 6);
                    CopyMatch(output, ref op, mpos, tt + 2);
                }
                else if (t >= 16)
                {
                    int tt = t & 7;
                    if (tt == 0)
                    {
                        while (true)
                        {
                            int b = NextByte(input, ref ip, ipEnd, offset);
                            if (b != 0)
                            {
                                tt += 7 + b;
                                break;
                            }
                            tt += 255;
                        }
                    }
                    int b0 = NextByte(input, ref ip, ipEnd, offset);
                    int b1 = NextByte(input, ref ip, ipEnd, offset);
                    int offPart = ((t & 8) << 11) + (b0 >> 2) + (b1 << 6);
                    if (offPart == 0)
                    {
                        if (op != expectedLength)
                        {
                            throw new SaveCorruptionException(
                                "LZO stream produced " + op + " bytes, expected " + expectedLength);
                        }
                        return output;
                    }
                    int mpos = op - 0x4000 - offPart;
                    CopyMatch(output, ref op, mpos, tt + 2);
                }
                else
                {
                    int mpos = op - 1 - (t >> 2) -
                               (NextByte(input, ref ip, ipEnd, offset) << 2);
                    CopyMatch(output, ref op, mpos, 2);
                }
                state = 4;
            }
        }

        private static int NextByte(byte[] input, ref int ip, int ipEnd, int offset)
        {
            if (ip >= ipEnd)
            {
                throw new SaveCorruptionException(
                    "LZO stream ends early at input offset " + (ip - offset));
            }
            return input[ip++];
        }

        private static void CopyLiterals(
            byte[] input, ref int ip, int ipEnd, byte[] output, ref int op, int count)
        {
            if (count < 0 || op + count > output.Length || ip + count > ipEnd)
            {
                throw new SaveCorruptionException("LZO literal run overruns the stream");
            }
            for (int i = 0; i < count; i++)
            {
                output[op++] = input[ip++];
            }
        }

        private static void CopyMatch(byte[] output, ref int op, int mpos, int length)
        {
            if (mpos < 0 || op + length > output.Length)
            {
                throw new SaveCorruptionException("LZO match offset out of range");
            }
            for (int i = 0; i < length; i++)
            {
                output[op++] = output[mpos++];
            }
        }

        private const int M1MaxOffset = 0x0400;
        private const int M2MaxOffset = 0x0800;
        private const int M3MaxOffset = 0x4000;
        private const int M4MaxOffset = 0xBFFF;
        private const int HashBits = 14;

        private static int Hash(byte[] data, int pos)
        {
            uint v = (uint)((data[pos] << 5) ^ data[pos + 1] ^
                            (data[pos + 2] << 5) ^ data[pos + 3]);
            return (int)(((v * 0x21u) >> 5) & ((1u << HashBits) - 1u));
        }

        /// <summary>
        /// Compresses to a valid LZO1X stream (greedy hash-table
        /// search, LZO1X-1 style). The game accepts any valid
        /// LZO1X stream; byte-identity with a specific writer's
        /// stream is not required for edited saves, and untouched
        /// saves keep their original stream through preservation.
        /// </summary>
        public static byte[] Compress(byte[] input, int offset, int count)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }
            if (offset < 0 || count < 0 || offset + count > input.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }
            var output = new System.Collections.Generic.List<byte>();
            int n = count;
            int end = offset + n;
            if (n == 0)
            {
                output.Add(17);
                output.Add(0);
                output.Add(0);
                return output.ToArray();
            }

            var table = new int[1 << HashBits];
            for (int i = 0; i < table.Length; i++)
            {
                table[i] = -1;
            }

            int ii = offset; // start of pending literals
            int ip = offset; // search position
            bool first = true; // no match emitted yet

            while (ip <= end - 4)
            {
                int hash = Hash(input, ip);
                int candidate = table[hash];
                table[hash] = ip;
                if (candidate >= offset && ip - candidate <= M4MaxOffset &&
                    input[candidate] == input[ip] &&
                    input[candidate + 1] == input[ip + 1] &&
                    input[candidate + 2] == input[ip + 2] &&
                    input[candidate + 3] == input[ip + 3])
                {
                    int length = 4;
                    int maxLength = end - ip;
                    while (length < maxLength &&
                           input[candidate + length] == input[ip + length])
                    {
                        length++;
                    }
                    int state = FlushLiterals(output, input, ii, ip, first);
                    first = false;
                    EmitMatch(output, length, ip - candidate, state);
                    ip += length;
                    ii = ip;
                    Store(table, input, ip - 2, offset, end);
                    Store(table, input, ip - 1, offset, end);
                    continue;
                }
                ip++;
            }
            if (ii < end)
            {
                FlushLiterals(output, input, ii, end, first);
            }
            output.Add(17);
            output.Add(0);
            output.Add(0);
            return output.ToArray();
        }

        private static void Store(int[] table, byte[] input, int pos, int offset, int end)
        {
            if (pos >= offset && pos <= end - 4)
            {
                table[Hash(input, pos)] = pos;
            }
        }

        // Returns the decoder state the following match is read
        // in: 0 = loop top (no literals), 1 = first literal run
        // (M1 len-3 allowed), 2 = match next (trailing literals).
        private static int FlushLiterals(
            System.Collections.Generic.List<byte> output,
            byte[] input, int start, int upto, bool first)
        {
            int count = upto - start;
            if (count == 0)
            {
                return 0;
            }
            if (first == true)
            {
                EmitLiteralRun(output, input, start, count, true);
                return 1;
            }
            if (count <= 3)
            {
                output[output.Count - 2] |= (byte)count;
                for (int i = 0; i < count; i++)
                {
                    output.Add(input[start + i]);
                }
                return 2;
            }
            EmitLiteralRun(output, input, start, count, false);
            return 1;
        }

        private static void EmitLiteralRun(
            System.Collections.Generic.List<byte> output,
            byte[] input, int start, int count, bool first)
        {
            if (first == true && count <= 238)
            {
                output.Add((byte)(17 + count));
            }
            else if (first == false && count <= 18)
            {
                output.Add((byte)(count - 3));
            }
            else
            {
                output.Add(0);
                int t = count - 18;
                while (t > 255)
                {
                    output.Add(0);
                    t -= 255;
                }
                output.Add((byte)t);
            }
            for (int i = 0; i < count; i++)
            {
                output.Add(input[start + i]);
            }
        }

        private static void EmitMatch(
            System.Collections.Generic.List<byte> output,
            int length, int matchOffset, int state)
        {
            if (length == 3 && state == 1 &&
                matchOffset > M2MaxOffset && matchOffset <= M2MaxOffset + M1MaxOffset)
            {
                int o = matchOffset - M2MaxOffset;
                output.Add((byte)(((o - 1) & 3) << 2));
                output.Add((byte)((o - 1) >> 2));
                return;
            }
            if (length <= 8 && matchOffset <= M2MaxOffset)
            {
                output.Add((byte)(((length - 1) << 5) | (((matchOffset - 1) & 7) << 2)));
                output.Add((byte)((matchOffset - 1) >> 3));
                return;
            }
            if (matchOffset <= M3MaxOffset)
            {
                if (length <= 33)
                {
                    output.Add((byte)(32 | (length - 2)));
                }
                else
                {
                    output.Add(32);
                    int t = length - 33;
                    while (t > 255)
                    {
                        output.Add(0);
                        t -= 255;
                    }
                    output.Add((byte)t);
                }
                output.Add((byte)(((matchOffset - 1) & 63) << 2));
                output.Add((byte)((matchOffset - 1) >> 6));
                return;
            }
            int o4 = matchOffset - M3MaxOffset;
            if (length <= 9)
            {
                output.Add((byte)(16 | ((o4 >> 11) & 8) | (length - 2)));
            }
            else
            {
                output.Add((byte)(16 | ((o4 >> 11) & 8)));
                int t = length - 9;
                while (t > 255)
                {
                    output.Add(0);
                    t -= 255;
                }
                output.Add((byte)t);
            }
            output.Add((byte)((o4 & 63) << 2));
            output.Add((byte)((o4 >> 6) & 0xFF));
        }
    }
}
