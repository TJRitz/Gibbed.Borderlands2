/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.IO;
using System.Text;

namespace TJ.Borderlands.SaveFormats
{
    public enum Endian
    {
        Little,
        Big,
    }

    /// <summary>
    /// Bounds-checked cursor over a byte array. Every read that
    /// would run past the end throws SaveCorruptionException with
    /// the offset, so a truncated save fails loud instead of
    /// reading garbage.
    /// </summary>
    public sealed class ByteReader
    {
        private readonly byte[] _Data;
        private int _Position;

        public ByteReader(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            this._Data = data;
            this._Position = 0;
        }

        public int Length
        {
            get { return this._Data.Length; }
        }

        public int Position
        {
            get { return this._Position; }
            set
            {
                if (value < 0 || value > this._Data.Length)
                {
                    throw new SaveCorruptionException(
                        "seek to offset " + value + " is outside the save (length " +
                        this._Data.Length + ")");
                }
                this._Position = value;
            }
        }

        public int Remaining
        {
            get { return this._Data.Length - this._Position; }
        }

        public byte[] Data
        {
            get { return this._Data; }
        }

        private void Need(int count, string what)
        {
            if (count < 0 || this._Position + count > this._Data.Length)
            {
                throw new SaveCorruptionException(
                    "save ends early reading " + what + " at offset " +
                    this._Position + " (needs " + count + " bytes, " +
                    this.Remaining + " left)");
            }
        }

        public byte ReadByte()
        {
            this.Need(1, "a byte");
            return this._Data[this._Position++];
        }

        public byte[] ReadBytes(int count)
        {
            this.Need(count, count + " bytes");
            var result = new byte[count];
            Array.Copy(this._Data, this._Position, result, 0, count);
            this._Position += count;
            return result;
        }

        public byte[] ReadRemaining()
        {
            return this.ReadBytes(this.Remaining);
        }

        public ushort ReadU16(Endian endian)
        {
            this.Need(2, "a 16-bit value");
            ushort value = endian == Endian.Little
                ? (ushort)(this._Data[this._Position] | (this._Data[this._Position + 1] << 8))
                : (ushort)((this._Data[this._Position] << 8) | this._Data[this._Position + 1]);
            this._Position += 2;
            return value;
        }

        public uint ReadU32(Endian endian)
        {
            this.Need(4, "a 32-bit value");
            uint value;
            if (endian == Endian.Little)
            {
                value = (uint)(this._Data[this._Position] |
                               (this._Data[this._Position + 1] << 8) |
                               (this._Data[this._Position + 2] << 16) |
                               (this._Data[this._Position + 3] << 24));
            }
            else
            {
                value = (uint)((this._Data[this._Position] << 24) |
                               (this._Data[this._Position + 1] << 16) |
                               (this._Data[this._Position + 2] << 8) |
                               this._Data[this._Position + 3]);
            }
            this._Position += 4;
            return value;
        }

        public int ReadS32(Endian endian)
        {
            return (int)this.ReadU32(endian);
        }

        public ulong ReadU64(Endian endian)
        {
            this.Need(8, "a 64-bit value");
            ulong value = 0;
            if (endian == Endian.Little)
            {
                for (int i = 7; i >= 0; i--)
                {
                    value = (value << 8) | this._Data[this._Position + i];
                }
            }
            else
            {
                for (int i = 0; i < 8; i++)
                {
                    value = (value << 8) | this._Data[this._Position + i];
                }
            }
            this._Position += 8;
            return value;
        }

        public string ReadAscii(int count)
        {
            var bytes = this.ReadBytes(count);
            return Encoding.ASCII.GetString(bytes, 0, bytes.Length);
        }

        /// <summary>
        /// Unreal FString: s32 length (LE), then that many bytes
        /// including a NUL terminator; negative length means UTF-16.
        /// Returns the text without the terminator.
        /// </summary>
        public string ReadFString()
        {
            int length = this.ReadS32(Endian.Little);
            if (length == 0)
            {
                return string.Empty;
            }
            if (length > 0)
            {
                var bytes = this.ReadBytes(length);
                int textLength = bytes.Length;
                if (textLength > 0 && bytes[textLength - 1] == 0)
                {
                    textLength--;
                }
                return Encoding.UTF8.GetString(bytes, 0, textLength);
            }
            int charCount = -length;
            var wide = this.ReadBytes(charCount * 2);
            int wideLength = wide.Length;
            if (wideLength >= 2 && wide[wideLength - 1] == 0 && wide[wideLength - 2] == 0)
            {
                wideLength -= 2;
            }
            return Encoding.Unicode.GetString(wide, 0, wideLength);
        }
    }

    /// <summary>
    /// Growable byte sink with endian-aware writers.
    /// </summary>
    public sealed class ByteWriter
    {
        private readonly MemoryStream _Stream = new MemoryStream();

        public int Length
        {
            get { return (int)this._Stream.Length; }
        }

        public void WriteByte(byte value)
        {
            this._Stream.WriteByte(value);
        }

        public void WriteBytes(byte[] data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            this._Stream.Write(data, 0, data.Length);
        }

        public void WriteBytes(byte[] data, int offset, int count)
        {
            this._Stream.Write(data, offset, count);
        }

        public void WriteU16(ushort value, Endian endian)
        {
            if (endian == Endian.Little)
            {
                this._Stream.WriteByte((byte)(value & 0xFF));
                this._Stream.WriteByte((byte)((value >> 8) & 0xFF));
            }
            else
            {
                this._Stream.WriteByte((byte)((value >> 8) & 0xFF));
                this._Stream.WriteByte((byte)(value & 0xFF));
            }
        }

        public void WriteU32(uint value, Endian endian)
        {
            if (endian == Endian.Little)
            {
                this._Stream.WriteByte((byte)(value & 0xFF));
                this._Stream.WriteByte((byte)((value >> 8) & 0xFF));
                this._Stream.WriteByte((byte)((value >> 16) & 0xFF));
                this._Stream.WriteByte((byte)((value >> 24) & 0xFF));
            }
            else
            {
                this._Stream.WriteByte((byte)((value >> 24) & 0xFF));
                this._Stream.WriteByte((byte)((value >> 16) & 0xFF));
                this._Stream.WriteByte((byte)((value >> 8) & 0xFF));
                this._Stream.WriteByte((byte)(value & 0xFF));
            }
        }

        public void WriteS32(int value, Endian endian)
        {
            this.WriteU32((uint)value, endian);
        }

        public void WriteU64(ulong value, Endian endian)
        {
            if (endian == Endian.Little)
            {
                for (int i = 0; i < 8; i++)
                {
                    this._Stream.WriteByte((byte)((value >> (8 * i)) & 0xFF));
                }
            }
            else
            {
                for (int i = 7; i >= 0; i--)
                {
                    this._Stream.WriteByte((byte)((value >> (8 * i)) & 0xFF));
                }
            }
        }

        public void WriteAscii(string text)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            this.WriteBytes(bytes);
        }

        public void WriteFString(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                this.WriteS32(0, Endian.Little);
                return;
            }
            var bytes = Encoding.UTF8.GetBytes(text);
            this.WriteS32(bytes.Length + 1, Endian.Little);
            this.WriteBytes(bytes);
            this.WriteByte(0);
        }

        public byte[] ToArray()
        {
            return this._Stream.ToArray();
        }
    }

    public static class ByteArrayExtensions
    {
        public static bool BytesEqual(byte[] left, byte[] right)
        {
            if (ReferenceEquals(left, right) == true)
            {
                return true;
            }
            if (left == null || right == null)
            {
                return false;
            }
            if (left.Length != right.Length)
            {
                return false;
            }
            for (int i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// First offset where two arrays differ, or -1 when equal.
        /// When one is a prefix of the other, returns the shorter
        /// length (the offset where the longer one keeps going).
        /// </summary>
        public static int FirstDifference(byte[] left, byte[] right)
        {
            int count = Math.Min(left.Length, right.Length);
            for (int i = 0; i < count; i++)
            {
                if (left[i] != right[i])
                {
                    return i;
                }
            }
            return left.Length == right.Length ? -1 : count;
        }
    }
}
