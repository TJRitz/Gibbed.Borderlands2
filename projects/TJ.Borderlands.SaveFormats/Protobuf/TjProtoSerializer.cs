using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace TJ.Borderlands.SaveFormats.Protobuf
{
    // Engine cutover, model gate phase 1: TJ's own protobuf serializer
    // for the WillowTwo save models, replacing protobuf-net. The model
    // classes still carry their existing property surface (SaveEdit
    // binds them everywhere); this phase swaps the wire engine and the
    // attributes underneath them, proven byte-identical by the
    // editor's own re-encode check on every save it opens.
    //
    // Semantics matched to what the models declare:
    // - IsRequired fields always write, even at default value.
    // - Optional fields write only when non-default, unless a
    //   ShouldSerialize<Property> method says otherwise.
    // - IsPacked numeric lists write one length-delimited field.
    // - DataFormat.FixedSize writes fixed32.
    // - Fields write in field-number order.
    // - Unknown fields on read are skipped, exactly as before (the
    //   models never preserved extensions).
    // - [TjProtoAfterDeserialization] methods run after a message
    //   finishes reading, nested messages first.

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
    public sealed class TjProtoContractAttribute : Attribute
    {
    }

    public enum TjDataFormat
    {
        Default = 0,
        FixedSize = 1,
    }

    [AttributeUsage(AttributeTargets.Property)]
    public sealed class TjProtoMemberAttribute : Attribute
    {
        public TjProtoMemberAttribute(int tag)
        {
            this.Tag = tag;
        }

        public int Tag { get; private set; }
        public bool IsRequired { get; set; }
        public bool IsPacked { get; set; }
        public TjDataFormat DataFormat { get; set; }
    }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TjProtoAfterDeserializationAttribute : Attribute
    {
    }

    public static class TjProtoSerializer
    {
        private sealed class Member
        {
            public PropertyInfo Property;
            public TjProtoMemberAttribute Attribute;
            public MethodInfo ShouldSerialize;
        }

        private static readonly Dictionary<Type, List<Member>> Cache =
            new Dictionary<Type, List<Member>>();

        private static List<Member> MembersOf(Type type)
        {
            lock (Cache)
            {
                List<Member> members;
                if (Cache.TryGetValue(type, out members) == true)
                {
                    return members;
                }

                members = new List<Member>();
                foreach (var property in type.GetProperties(
                    BindingFlags.Public | BindingFlags.Instance))
                {
                    var attribute = (TjProtoMemberAttribute)Attribute
                        .GetCustomAttribute(
                            property, typeof(TjProtoMemberAttribute));
                    if (attribute == null)
                    {
                        continue;
                    }

                    members.Add(new Member
                    {
                        Property = property,
                        Attribute = attribute,
                        ShouldSerialize = type.GetMethod(
                            "ShouldSerialize" + property.Name,
                            BindingFlags.Instance |
                            BindingFlags.Public |
                            BindingFlags.NonPublic,
                            null, Type.EmptyTypes, null),
                    });
                }

                members.Sort((a, b) =>
                    a.Attribute.Tag.CompareTo(b.Attribute.Tag));
                Cache[type] = members;
                return members;
            }
        }

        public static void Serialize(Stream output, object value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            WriteMessage(output, value);
        }

        public static T Deserialize<T>(Stream input)
        {
            var data = ReadAll(input);
            return (T)ReadMessage(data, 0, data.Length, typeof(T));
        }

        private static byte[] ReadAll(Stream input)
        {
            using (var memory = new MemoryStream())
            {
                input.CopyTo(memory);
                return memory.ToArray();
            }
        }

        // ---- writing ----

        private static void WriteMessage(Stream output, object value)
        {
            foreach (var member in MembersOf(value.GetType()))
            {
                var propertyValue = member.Property.GetValue(value, null);
                if (propertyValue == null)
                {
                    // Null reference fields never write, required or
                    // not: that is what the old serializer did, and
                    // real TPS saves carry a null required string.
                    continue;
                }
                if (member.ShouldSerialize != null)
                {
                    if ((bool)member.ShouldSerialize.Invoke(value, null)
                        == false)
                    {
                        continue;
                    }
                }
                else if (member.Attribute.IsRequired == false &&
                         IsDefault(propertyValue, member.Property.PropertyType))
                {
                    continue;
                }

                WriteMember(output, member, propertyValue);
            }
        }

        private static bool IsDefault(object value, Type type)
        {
            if (value == null)
            {
                return true;
            }

            if (type == typeof(string) || type == typeof(byte[]))
            {
                return false;
            }

            var list = value as IList;
            if (list != null)
            {
                return list.Count == 0;
            }

            if (Nullable.GetUnderlyingType(type) != null)
            {
                return false;
            }

            if (type.IsValueType == true)
            {
                return value.Equals(Activator.CreateInstance(type));
            }

            return false;
        }

        private static void WriteMember(
            Stream output, Member member, object value)
        {
            var tag = member.Attribute.Tag;
            var type = member.Property.PropertyType;

            if (IsList(type) == true)
            {
                var list = (IList)value;
                if (list == null)
                {
                    return;
                }

                var elementType = type.GetGenericArguments()[0];
                if (member.Attribute.IsPacked == true)
                {
                    using (var packed = new MemoryStream())
                    {
                        foreach (var item in list)
                        {
                            WriteScalar(packed, elementType, item,
                                member.Attribute);
                        }

                        var bytes = packed.ToArray();
                        WriteTag(output, tag, 2);
                        WriteVarint(output, (ulong)bytes.Length);
                        output.Write(bytes, 0, bytes.Length);
                    }

                    return;
                }

                foreach (var item in list)
                {
                    WriteSingle(output, tag, elementType, item,
                        member.Attribute);
                }

                return;
            }

            WriteSingle(output, tag, type, value, member.Attribute);
        }

        private static void WriteSingle(
            Stream output, int tag, Type type, object value,
            TjProtoMemberAttribute attribute)
        {
            var underlying = Nullable.GetUnderlyingType(type);
            if (underlying != null)
            {
                type = underlying;
            }

            if (type == typeof(string))
            {
                var bytes = Encoding.UTF8.GetBytes((string)value ?? "");
                WriteTag(output, tag, 2);
                WriteVarint(output, (ulong)bytes.Length);
                output.Write(bytes, 0, bytes.Length);
                return;
            }

            if (type == typeof(byte[]))
            {
                var bytes = (byte[])value ?? new byte[0];
                WriteTag(output, tag, 2);
                WriteVarint(output, (ulong)bytes.Length);
                output.Write(bytes, 0, bytes.Length);
                return;
            }

            if (IsScalar(type) == true)
            {
                WriteTag(output, tag,
                    WireTypeOf(type, attribute));
                WriteScalar(output, type, value, attribute);
                return;
            }

            // Nested message.
            using (var nested = new MemoryStream())
            {
                if (value != null)
                {
                    WriteMessage(nested, value);
                }

                var bytes = nested.ToArray();
                WriteTag(output, tag, 2);
                WriteVarint(output, (ulong)bytes.Length);
                output.Write(bytes, 0, bytes.Length);
            }
        }

        private static int WireTypeOf(
            Type type, TjProtoMemberAttribute attribute)
        {
            if (type == typeof(float) ||
                attribute.DataFormat == TjDataFormat.FixedSize)
            {
                return 5;
            }

            return 0;
        }

        private static void WriteScalar(
            Stream output, Type type, object value,
            TjProtoMemberAttribute attribute)
        {
            if (type == typeof(float))
            {
                var bytes = BitConverter.GetBytes((float)value);
                if (BitConverter.IsLittleEndian == false)
                {
                    Array.Reverse(bytes);
                }

                output.Write(bytes, 0, 4);
                return;
            }

            if (attribute.DataFormat == TjDataFormat.FixedSize)
            {
                var fixedValue = Convert.ToUInt32(value);
                output.WriteByte((byte)(fixedValue & 0xFF));
                output.WriteByte((byte)((fixedValue >> 8) & 0xFF));
                output.WriteByte((byte)((fixedValue >> 16) & 0xFF));
                output.WriteByte((byte)((fixedValue >> 24) & 0xFF));
                return;
            }

            ulong varint;
            if (type == typeof(bool))
            {
                varint = (bool)value ? 1UL : 0UL;
            }
            else if (type.IsEnum == true)
            {
                varint = (ulong)(long)Convert.ToInt64(value);
            }
            else if (type == typeof(int) || type == typeof(byte))
            {
                // Negative ints sign-extend to 10-byte varints.
                varint = (ulong)(long)Convert.ToInt32(value);
            }
            else
            {
                varint = Convert.ToUInt64(value);
            }

            WriteVarint(output, varint);
        }

        private static void WriteTag(Stream output, int tag, int wireType)
        {
            WriteVarint(output, (ulong)((tag << 3) | wireType));
        }

        private static void WriteVarint(Stream output, ulong value)
        {
            while (value >= 0x80)
            {
                output.WriteByte((byte)((value & 0x7F) | 0x80));
                value >>= 7;
            }

            output.WriteByte((byte)value);
        }

        // ---- reading ----

        private static object ReadMessage(
            byte[] data, int offset, int length, Type type)
        {
            var value = Activator.CreateInstance(type);
            var members = MembersOf(type);
            var byTag = new Dictionary<int, Member>();
            foreach (var member in members)
            {
                byTag[member.Attribute.Tag] = member;
            }

            var end = offset + length;
            var position = offset;
            while (position < end)
            {
                var key = ReadVarint(data, ref position, end);
                var tag = (int)(key >> 3);
                var wireType = (int)(key & 7);

                Member member;
                if (byTag.TryGetValue(tag, out member) == false)
                {
                    SkipField(data, ref position, end, wireType);
                    continue;
                }

                ReadMember(data, ref position, end, wireType, value, member);
            }

            foreach (var method in type.GetMethods(
                BindingFlags.Instance |
                BindingFlags.Public |
                BindingFlags.NonPublic))
            {
                if (Attribute.GetCustomAttribute(
                        method,
                        typeof(TjProtoAfterDeserializationAttribute))
                    != null)
                {
                    method.Invoke(value, null);
                }
            }

            return value;
        }

        private static void ReadMember(
            byte[] data, ref int position, int end, int wireType,
            object target, Member member)
        {
            var type = member.Property.PropertyType;

            if (IsList(type) == true)
            {
                var elementType = type.GetGenericArguments()[0];
                var list = (IList)member.Property.GetValue(target, null);
                if (list == null)
                {
                    list = (IList)Activator.CreateInstance(type);
                    member.Property.SetValue(target, list, null);
                }

                if (wireType == 2 && IsScalar(elementType) == true &&
                    elementType != typeof(string))
                {
                    // Packed numeric list.
                    var packedLength = (int)ReadVarint(data, ref position, end);
                    var packedEnd = position + packedLength;
                    while (position < packedEnd)
                    {
                        list.Add(ReadScalar(
                            data, ref position, packedEnd,
                            WireTypeOf(elementType, member.Attribute),
                            elementType, member.Attribute));
                    }

                    position = packedEnd;
                    return;
                }

                list.Add(ReadSingle(
                    data, ref position, end, wireType,
                    elementType, member.Attribute));
                return;
            }

            var single = ReadSingle(
                data, ref position, end, wireType, type, member.Attribute);
            member.Property.SetValue(target, single, null);
        }

        private static object ReadSingle(
            byte[] data, ref int position, int end, int wireType,
            Type type, TjProtoMemberAttribute attribute)
        {
            var underlying = Nullable.GetUnderlyingType(type);
            if (underlying != null)
            {
                type = underlying;
            }

            if (type == typeof(string) || type == typeof(byte[]) ||
                IsScalar(type) == false)
            {
                if (wireType != 2)
                {
                    throw new InvalidDataException(
                        "Expected length-delimited field for " + type.Name);
                }

                var length = (int)ReadVarint(data, ref position, end);
                if (position + length > end)
                {
                    throw new InvalidDataException(
                        "Length-delimited field overruns message");
                }

                object result;
                if (type == typeof(string))
                {
                    result = Encoding.UTF8.GetString(data, position, length);
                }
                else if (type == typeof(byte[]))
                {
                    var bytes = new byte[length];
                    Array.Copy(data, position, bytes, 0, length);
                    result = bytes;
                }
                else
                {
                    result = ReadMessage(data, position, length, type);
                }

                position += length;
                return result;
            }

            return ReadScalar(data, ref position, end, wireType, type, attribute);
        }

        private static object ReadScalar(
            byte[] data, ref int position, int end, int wireType,
            Type type, TjProtoMemberAttribute attribute)
        {
            if (type == typeof(float))
            {
                if (position + 4 > end)
                {
                    throw new InvalidDataException("Truncated float");
                }

                var bytes = new byte[4];
                Array.Copy(data, position, bytes, 0, 4);
                if (BitConverter.IsLittleEndian == false)
                {
                    Array.Reverse(bytes);
                }

                position += 4;
                return BitConverter.ToSingle(bytes, 0);
            }

            if (attribute.DataFormat == TjDataFormat.FixedSize ||
                wireType == 5)
            {
                if (position + 4 > end)
                {
                    throw new InvalidDataException("Truncated fixed32");
                }

                var fixedValue =
                    (uint)data[position] |
                    ((uint)data[position + 1] << 8) |
                    ((uint)data[position + 2] << 16) |
                    ((uint)data[position + 3] << 24);
                position += 4;
                return ConvertScalar(fixedValue, type);
            }

            var varint = ReadVarint(data, ref position, end);
            return ConvertScalar(varint, type);
        }

        private static object ConvertScalar(ulong value, Type type)
        {
            if (type == typeof(bool))
            {
                return value != 0;
            }

            if (type.IsEnum == true)
            {
                return Enum.ToObject(type, (int)value);
            }

            if (type == typeof(int))
            {
                return (int)value;
            }

            if (type == typeof(byte))
            {
                return (byte)value;
            }

            if (type == typeof(uint))
            {
                return (uint)value;
            }

            return Convert.ChangeType(value, type);
        }

        private static ulong ReadVarint(byte[] data, ref int position, int end)
        {
            ulong result = 0;
            var shift = 0;
            while (position < end)
            {
                var current = data[position++];
                result |= (ulong)(current & 0x7F) << shift;
                if ((current & 0x80) == 0)
                {
                    return result;
                }

                shift += 7;
                if (shift >= 70)
                {
                    throw new InvalidDataException("Varint too long");
                }
            }

            throw new InvalidDataException("Truncated varint");
        }

        private static void SkipField(
            byte[] data, ref int position, int end, int wireType)
        {
            switch (wireType)
            {
                case 0:
                    ReadVarint(data, ref position, end);
                    break;
                case 1:
                    position += 8;
                    break;
                case 2:
                    var length = (int)ReadVarint(data, ref position, end);
                    position += length;
                    break;
                case 5:
                    position += 4;
                    break;
                default:
                    throw new InvalidDataException(
                        "Unknown wire type " + wireType);
            }

            if (position > end)
            {
                throw new InvalidDataException("Field overruns message");
            }
        }

        private static bool IsList(Type type)
        {
            return type.IsGenericType == true &&
                   type.GetGenericTypeDefinition() == typeof(List<>);
        }

        private static bool IsScalar(Type type)
        {
            return type == typeof(int) || type == typeof(uint) ||
                   type == typeof(byte) || type == typeof(bool) ||
                   type == typeof(float) || type.IsEnum == true;
        }
    }
}
