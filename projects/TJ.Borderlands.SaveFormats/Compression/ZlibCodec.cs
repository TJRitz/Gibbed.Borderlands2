/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.IO;
using System.IO.Compression;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>
    /// zlib streams (RFC 1950) for the PS3/PSVita/Shield
    /// compression scheme: 2-byte header, raw DEFLATE body,
    /// Adler-32 trailer. Built on the framework's raw
    /// DeflateStream; the header/trailer framing is done here.
    /// </summary>
    public static class ZlibCodec
    {
        public static byte[] Compress(byte[] data, int offset, int count)
        {
            using (var output = new MemoryStream())
            {
                output.WriteByte(0x78);
                output.WriteByte(0x9C);
                using (var deflate = new DeflateStream(output, CompressionMode.Compress, true))
                {
                    deflate.Write(data, offset, count);
                }
                uint adler = Adler32(data, offset, count);
                output.WriteByte((byte)((adler >> 24) & 0xFF));
                output.WriteByte((byte)((adler >> 16) & 0xFF));
                output.WriteByte((byte)((adler >> 8) & 0xFF));
                output.WriteByte((byte)(adler & 0xFF));
                return output.ToArray();
            }
        }

        public static byte[] Decompress(byte[] input, int offset, int count, int expectedLength)
        {
            if (count < 6)
            {
                throw new SaveCorruptionException("zlib stream is too short");
            }
            if ((input[offset] & 0x0F) != 8)
            {
                throw new SaveCorruptionException("zlib stream has an invalid header");
            }
            var output = new byte[expectedLength];
            using (var inputStream = new MemoryStream(input, offset + 2, count - 6))
            using (var deflate = new DeflateStream(inputStream, CompressionMode.Decompress))
            {
                int total = 0;
                while (total < expectedLength)
                {
                    int read = deflate.Read(output, total, expectedLength - total);
                    if (read <= 0)
                    {
                        break;
                    }
                    total += read;
                }
                if (total != expectedLength)
                {
                    throw new SaveCorruptionException(
                        "zlib stream produced " + total + " bytes, expected " + expectedLength);
                }
            }
            uint storedAdler = (uint)((input[offset + count - 4] << 24) |
                                      (input[offset + count - 3] << 16) |
                                      (input[offset + count - 2] << 8) |
                                      input[offset + count - 1]);
            if (Adler32(output, 0, output.Length) != storedAdler)
            {
                throw new SaveCorruptionException("zlib Adler-32 mismatch");
            }
            return output;
        }

        private static uint Adler32(byte[] data, int offset, int count)
        {
            const uint mod = 65521;
            uint a = 1;
            uint b = 0;
            for (int i = offset; i < offset + count; i++)
            {
                a = (a + data[i]) % mod;
                b = (b + a) % mod;
            }
            return (b << 16) | a;
        }
    }
}
