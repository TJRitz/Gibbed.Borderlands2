/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * Endian-aware primitive stream reads/writes for the WillowTwo
 * shell, replacing the inherited stream helpers.
 */

using System;
using System.IO;
using System.Text;

namespace TJ.Borderlands.SaveFormats
{
    public static class StreamValueIO
    {
        private static byte[] ReadExact(Stream input, int count)
        {
            var buffer = new byte[count];
            var offset = 0;
            while (offset < count)
            {
                var read = input.Read(buffer, offset, count - offset);
                if (read <= 0)
                {
                    throw new EndOfStreamException();
                }
                offset += read;
            }
            return buffer;
        }

        private static uint Assemble(byte[] bytes, Endian endian)
        {
            uint value = 0;
            if (endian == Endian.Little)
            {
                for (var i = bytes.Length - 1; i >= 0; i--)
                {
                    value = (value << 8) | bytes[i];
                }
            }
            else
            {
                for (var i = 0; i < bytes.Length; i++)
                {
                    value = (value << 8) | bytes[i];
                }
            }
            return value;
        }

        private static void WriteAssembled(Stream output, uint value, int count, Endian endian)
        {
            var buffer = new byte[count];
            for (var i = 0; i < count; i++)
            {
                var shift = endian == Endian.Little ? i * 8 : (count - 1 - i) * 8;
                buffer[i] = (byte)(value >> shift);
            }
            output.Write(buffer, 0, count);
        }


        public static byte[] ReadBytes(this Stream input, int count)
        {
            return ReadExact(input, count);
        }

        public static void WriteBytes(this Stream output, byte[] bytes)
        {
            output.Write(bytes, 0, bytes.Length);
        }

        public static string ReadString(this Stream input, int count)
        {
            return Encoding.ASCII.GetString(ReadExact(input, count));
        }

        public static string ReadString(this Stream input, int count, bool trimNull, Encoding encoding)
        {
            var value = encoding.GetString(ReadExact(input, count));
            return trimNull ? value.TrimEnd('\0') : value;
        }

        public static MemoryStream ReadToMemoryStream(this Stream input, int count)
        {
            return new MemoryStream(ReadExact(input, count));
        }

        public static void WriteString(this Stream output, string value)
        {
            var bytes = Encoding.ASCII.GetBytes(value);
            output.Write(bytes, 0, bytes.Length);
        }

        public static byte ReadValueU8(this Stream input)
        {
            var value = input.ReadByte();
            if (value < 0)
            {
                throw new EndOfStreamException();
            }
            return (byte)value;
        }

        public static ushort ReadValueU16(this Stream input, Endian endian)
        {
            return (ushort)Assemble(ReadExact(input, 2), endian);
        }

        public static uint ReadValueU32(this Stream input, Endian endian)
        {
            return Assemble(ReadExact(input, 4), endian);
        }

        public static int ReadValueS32(this Stream input, Endian endian)
        {
            return unchecked((int)Assemble(ReadExact(input, 4), endian));
        }

        public static void WriteValueU8(this Stream output, byte value)
        {
            output.WriteByte(value);
        }

        public static void WriteValueU16(this Stream output, ushort value, Endian endian)
        {
            WriteAssembled(output, value, 2, endian);
        }

        public static void WriteValueU32(this Stream output, uint value, Endian endian)
        {
            WriteAssembled(output, value, 4, endian);
        }

        public static void WriteValueS32(this Stream output, int value, Endian endian)
        {
            WriteAssembled(output, unchecked((uint)value), 4, endian);
        }
    }

    public static class TjSwapExtensions
    {
        public static ushort Swap(this ushort value)
        {
            return (ushort)((value >> 8) | (value << 8));
        }

        public static uint Swap(this uint value)
        {
            return ((value & 0x000000FFu) << 24)
                 | ((value & 0x0000FF00u) << 8)
                 | ((value & 0x00FF0000u) >> 8)
                 | ((value & 0xFF000000u) >> 24);
        }
    }
}
