/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.Collections.Generic;
using System.Text;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>
    /// One protobuf field exactly as it sits on the wire. The raw
    /// tag+value span is kept verbatim so an untouched field
    /// re-emits byte-for-byte (non-canonical varints, packed vs
    /// unpacked repeats and explicit defaults all survive). A
    /// field is only re-encoded when its value is set through the
    /// typed helpers.
    /// </summary>
    public sealed class ProtoField
    {
        private byte[] _Raw;
        private bool _Dirty;

        public int Number { get; private set; }
        public int WireType { get; private set; }

        // Value views; only the one matching WireType is meaningful.
        public ulong VarintValue { get; private set; }
        public byte[] BytesValue { get; private set; }
        public uint Fixed32Value { get; private set; }
        public ulong Fixed64Value { get; private set; }

        private ProtoField()
        {
        }

        public bool IsDirty
        {
            get { return this._Dirty; }
        }

        internal static ProtoField FromRaw(
            int number, int wireType, byte[] raw,
            ulong varintValue, byte[] bytesValue,
            uint fixed32Value, ulong fixed64Value)
        {
            return new ProtoField
            {
                Number = number,
                WireType = wireType,
                _Raw = raw,
                _Dirty = false,
                VarintValue = varintValue,
                BytesValue = bytesValue,
                Fixed32Value = fixed32Value,
                Fixed64Value = fixed64Value,
            };
        }

        public static ProtoField CreateVarint(int number, ulong value)
        {
            var field = new ProtoField
            {
                Number = number,
                WireType = 0,
                VarintValue = value,
            };
            field._Dirty = true;
            return field;
        }

        public static ProtoField CreateBytes(int number, byte[] value)
        {
            var field = new ProtoField
            {
                Number = number,
                WireType = 2,
                BytesValue = value == null ? new byte[0] : (byte[])value.Clone(),
            };
            field._Dirty = true;
            return field;
        }

        public static ProtoField CreateString(int number, string value)
        {
            return CreateBytes(number, Encoding.UTF8.GetBytes(value ?? string.Empty));
        }

        public static ProtoField CreateMessage(int number, ProtoMessage message)
        {
            return CreateBytes(number, message.Serialize());
        }

        public static ProtoField CreateFixed32(int number, uint value)
        {
            var field = new ProtoField
            {
                Number = number,
                WireType = 5,
                Fixed32Value = value,
            };
            field._Dirty = true;
            return field;
        }

        public static ProtoField CreateFixed64(int number, ulong value)
        {
            var field = new ProtoField
            {
                Number = number,
                WireType = 1,
                Fixed64Value = value,
            };
            field._Dirty = true;
            return field;
        }

        public void SetVarint(ulong value)
        {
            if (this.WireType != 0)
            {
                throw new InvalidOperationException(
                    "field " + this.Number + " is not a varint field");
            }
            if (this.VarintValue != value)
            {
                this.VarintValue = value;
                this._Dirty = true;
            }
        }

        public void SetBytes(byte[] value)
        {
            if (this.WireType != 2)
            {
                throw new InvalidOperationException(
                    "field " + this.Number + " is not a length-delimited field");
            }
            var copy = value == null ? new byte[0] : (byte[])value.Clone();
            if (ByteArrayExtensions.BytesEqual(this.BytesValue, copy) == false)
            {
                this.BytesValue = copy;
                this._Dirty = true;
            }
        }

        public void SetString(string value)
        {
            this.SetBytes(Encoding.UTF8.GetBytes(value ?? string.Empty));
        }

        public void SetMessage(ProtoMessage message)
        {
            this.SetBytes(message.Serialize());
        }

        public string GetString()
        {
            if (this.WireType != 2 || this.BytesValue == null)
            {
                return null;
            }
            return Encoding.UTF8.GetString(this.BytesValue, 0, this.BytesValue.Length);
        }

        public ProtoMessage GetMessage()
        {
            if (this.WireType != 2 || this.BytesValue == null)
            {
                return null;
            }
            return ProtoMessage.Parse(this.BytesValue);
        }

        internal byte[] Encode()
        {
            if (this._Dirty == false && this._Raw != null)
            {
                return (byte[])this._Raw.Clone();
            }
            var writer = new ByteWriter();
            ProtoWire.WriteVarint(writer, ((ulong)(uint)this.Number << 3) | (uint)this.WireType);
            switch (this.WireType)
            {
                case 0:
                    ProtoWire.WriteVarint(writer, this.VarintValue);
                    break;
                case 2:
                    var bytes = this.BytesValue ?? new byte[0];
                    ProtoWire.WriteVarint(writer, (ulong)bytes.Length);
                    writer.WriteBytes(bytes);
                    break;
                case 5:
                    writer.WriteU32(this.Fixed32Value, Endian.Little);
                    break;
                case 1:
                    writer.WriteU64(this.Fixed64Value, Endian.Little);
                    break;
                default:
                    throw new SaveFormatException(
                        "cannot encode protobuf wire type " + this.WireType);
            }
            return writer.ToArray();
        }
    }

    /// <summary>
    /// A protobuf message as an ordered list of raw-preserving
    /// fields. Parse requires exact consumption of the input —
    /// trailing garbage is corruption, never silently dropped.
    /// </summary>
    public sealed class ProtoMessage
    {
        private readonly List<ProtoField> _Fields = new List<ProtoField>();

        public List<ProtoField> Fields
        {
            get { return this._Fields; }
        }

        public static ProtoMessage Parse(byte[] data)
        {
            return Parse(data, 0, data.Length);
        }

        public static ProtoMessage Parse(byte[] data, int offset, int count)
        {
            var message = new ProtoMessage();
            int position = offset;
            int end = offset + count;
            while (position < end)
            {
                int fieldStart = position;
                ulong tag = ProtoWire.ReadVarint(data, ref position, end);
                int number = (int)(tag >> 3);
                int wireType = (int)(tag & 7);
                if (number <= 0)
                {
                    throw new SaveCorruptionException(
                        "protobuf field number 0 at offset " + fieldStart);
                }

                ulong varintValue = 0;
                byte[] bytesValue = null;
                uint fixed32Value = 0;
                ulong fixed64Value = 0;

                switch (wireType)
                {
                    case 0:
                        varintValue = ProtoWire.ReadVarint(data, ref position, end);
                        break;
                    case 2:
                        ulong length = ProtoWire.ReadVarint(data, ref position, end);
                        if (length > (ulong)(end - position))
                        {
                            throw new SaveCorruptionException(
                                "protobuf field " + number + " at offset " + fieldStart +
                                " claims " + length + " bytes with only " +
                                (end - position) + " left");
                        }
                        bytesValue = new byte[(int)length];
                        Array.Copy(data, position, bytesValue, 0, (int)length);
                        position += (int)length;
                        break;
                    case 5:
                        if (position + 4 > end)
                        {
                            throw new SaveCorruptionException(
                                "protobuf field " + number + " at offset " + fieldStart +
                                " is truncated (fixed32)");
                        }
                        fixed32Value = (uint)(data[position] |
                                              (data[position + 1] << 8) |
                                              (data[position + 2] << 16) |
                                              (data[position + 3] << 24));
                        position += 4;
                        break;
                    case 1:
                        if (position + 8 > end)
                        {
                            throw new SaveCorruptionException(
                                "protobuf field " + number + " at offset " + fieldStart +
                                " is truncated (fixed64)");
                        }
                        fixed64Value = 0;
                        for (int i = 7; i >= 0; i--)
                        {
                            fixed64Value = (fixed64Value << 8) | data[position + i];
                        }
                        position += 8;
                        break;
                    default:
                        throw new SaveCorruptionException(
                            "protobuf field " + number + " at offset " + fieldStart +
                            " has unsupported wire type " + wireType);
                }

                var raw = new byte[position - fieldStart];
                Array.Copy(data, fieldStart, raw, 0, raw.Length);
                message._Fields.Add(ProtoField.FromRaw(
                    number, wireType, raw,
                    varintValue, bytesValue, fixed32Value, fixed64Value));
            }
            if (position != end)
            {
                throw new SaveCorruptionException(
                    "protobuf message does not consume its input exactly");
            }
            return message;
        }

        public byte[] Serialize()
        {
            var writer = new ByteWriter();
            foreach (var field in this._Fields)
            {
                writer.WriteBytes(field.Encode());
            }
            return writer.ToArray();
        }

        public bool IsDirty
        {
            get
            {
                foreach (var field in this._Fields)
                {
                    if (field.IsDirty == true)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public List<ProtoField> GetFields(int number)
        {
            var result = new List<ProtoField>();
            foreach (var field in this._Fields)
            {
                if (field.Number == number)
                {
                    result.Add(field);
                }
            }
            return result;
        }

        public ProtoField GetField(int number)
        {
            foreach (var field in this._Fields)
            {
                if (field.Number == number)
                {
                    return field;
                }
            }
            return null;
        }

        public bool HasField(int number)
        {
            return this.GetField(number) != null;
        }

        public long GetVarint(int number, long defaultValue)
        {
            var field = this.GetField(number);
            if (field == null || field.WireType != 0)
            {
                return defaultValue;
            }
            return (long)field.VarintValue;
        }

        public int GetInt32(int number, int defaultValue)
        {
            return (int)this.GetVarint(number, defaultValue);
        }

        public bool GetBool(int number, bool defaultValue)
        {
            var field = this.GetField(number);
            if (field == null || field.WireType != 0)
            {
                return defaultValue;
            }
            return field.VarintValue != 0;
        }

        public string GetString(int number, string defaultValue)
        {
            var field = this.GetField(number);
            if (field == null || field.WireType != 2)
            {
                return defaultValue;
            }
            return field.GetString();
        }

        public byte[] GetBytes(int number)
        {
            var field = this.GetField(number);
            if (field == null || field.WireType != 2)
            {
                return null;
            }
            return (byte[])field.BytesValue.Clone();
        }

        public ProtoMessage GetMessage(int number)
        {
            var field = this.GetField(number);
            return field == null ? null : field.GetMessage();
        }

        public float GetFloat(int number, float defaultValue)
        {
            var field = this.GetField(number);
            if (field == null || field.WireType != 5)
            {
                return defaultValue;
            }
            return BitConverter.ToSingle(BitConverter.GetBytes(field.Fixed32Value), 0);
        }

        /// <summary>
        /// Sets a varint field: edits the existing field in place
        /// when present (keeping its position), appends otherwise.
        /// </summary>
        public void SetVarint(int number, ulong value)
        {
            var field = this.GetField(number);
            if (field == null)
            {
                this._Fields.Add(ProtoField.CreateVarint(number, value));
            }
            else
            {
                field.SetVarint(value);
            }
        }

        public void SetInt32(int number, int value)
        {
            // Protobuf int32 negatives encode as 10-byte varints of
            // the sign-extended 64-bit value.
            this.SetVarint(number, (ulong)(long)value);
        }

        public void SetBool(int number, bool value)
        {
            this.SetVarint(number, value == true ? 1UL : 0UL);
        }

        public void SetString(int number, string value)
        {
            var field = this.GetField(number);
            if (field == null)
            {
                this._Fields.Add(ProtoField.CreateString(number, value));
            }
            else
            {
                field.SetString(value);
            }
        }

        public void SetBytes(int number, byte[] value)
        {
            var field = this.GetField(number);
            if (field == null)
            {
                this._Fields.Add(ProtoField.CreateBytes(number, value));
            }
            else
            {
                field.SetBytes(value);
            }
        }

        public void SetMessage(int number, ProtoMessage message)
        {
            var field = this.GetField(number);
            if (field == null)
            {
                this._Fields.Add(ProtoField.CreateMessage(number, message));
            }
            else
            {
                field.SetMessage(message);
            }
        }

        public void SetFloat(int number, float value)
        {
            uint bits = BitConverter.ToUInt32(BitConverter.GetBytes(value), 0);
            var field = this.GetField(number);
            if (field == null)
            {
                this._Fields.Add(ProtoField.CreateFixed32(number, bits));
            }
            else
            {
                if (field.WireType != 5)
                {
                    throw new InvalidOperationException(
                        "field " + number + " is not a fixed32 field");
                }
                if (field.Fixed32Value != bits)
                {
                    // Rebuild through a fresh field to mark dirty.
                    int index = this._Fields.IndexOf(field);
                    this._Fields[index] = ProtoField.CreateFixed32(number, bits);
                }
            }
        }

        /// <summary>
        /// Reads a packed repeated varint field (wire type 2
        /// holding concatenated varints) or a single unpacked
        /// varint, returning every value in order.
        /// </summary>
        public List<ulong> GetPackedVarints(int number)
        {
            var result = new List<ulong>();
            foreach (var field in this.GetFields(number))
            {
                if (field.WireType == 0)
                {
                    result.Add(field.VarintValue);
                }
                else if (field.WireType == 2)
                {
                    var bytes = field.BytesValue;
                    int position = 0;
                    while (position < bytes.Length)
                    {
                        result.Add(ProtoWire.ReadVarint(bytes, ref position, bytes.Length));
                    }
                }
            }
            return result;
        }

        public void SetPackedVarints(int number, IList<ulong> values)
        {
            var writer = new ByteWriter();
            foreach (var value in values)
            {
                ProtoWire.WriteVarint(writer, value);
            }
            this.SetBytes(number, writer.ToArray());
        }
    }

    public static class ProtoWire
    {
        public static ulong ReadVarint(byte[] data, ref int position, int end)
        {
            ulong result = 0;
            int shift = 0;
            while (true)
            {
                if (position >= end)
                {
                    throw new SaveCorruptionException(
                        "protobuf varint runs past the end of the message");
                }
                byte current = data[position++];
                result |= (ulong)(current & 0x7F) << shift;
                if ((current & 0x80) == 0)
                {
                    return result;
                }
                shift += 7;
                if (shift > 63)
                {
                    throw new SaveCorruptionException(
                        "protobuf varint is longer than 10 bytes");
                }
            }
        }

        public static void WriteVarint(ByteWriter writer, ulong value)
        {
            while (true)
            {
                if (value < 0x80)
                {
                    writer.WriteByte((byte)value);
                    return;
                }
                writer.WriteByte((byte)((value & 0x7F) | 0x80));
                value >>= 7;
            }
        }

        public static byte[] EncodeVarint(ulong value)
        {
            var writer = new ByteWriter();
            WriteVarint(writer, value);
            return writer.ToArray();
        }
    }
}
