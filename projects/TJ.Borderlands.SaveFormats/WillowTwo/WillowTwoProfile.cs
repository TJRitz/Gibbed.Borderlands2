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
    public enum ProfileRecordKind
    {
        Int,
        String,
        Array,
        Flag,
    }

    /// <summary>
    /// One typed property record from a profile.bin payload.
    ///
    /// Layout: [u16 LE id][u32 BE value-or-length][payload]
    /// [0x00 separator][u32 LE trailer]. The trailer is omitted
    /// on the last record; flags are [u16 LE id][u16 0x0000]
    /// [u32 LE trailer] with no separator. Int records carry the
    /// value in the u32 BE slot itself. The trailer is almost
    /// always 2 (one known record carries 0x01000002) and is
    /// reproduced exactly per record.
    ///
    /// An unchanged record re-encodes from its original bytes, so
    /// untouched profiles round-trip byte-for-byte at the payload
    /// layer; only edited records are rebuilt.
    /// </summary>
    public sealed class ProfileRecord
    {
        private readonly byte[] _RawData;
        private bool _IsDirty;
        private uint _IntValue;
        private string _StringValue;
        private byte[] _Payload;

        public ushort Id { get; private set; }
        public ProfileRecordKind Kind { get; private set; }
        public bool HasTrailer { get; private set; }
        public uint Trailer { get; private set; }

        internal ProfileRecord(
            ushort id, ProfileRecordKind kind, bool hasTrailer, uint trailer,
            byte[] rawData, uint intValue, string stringValue, byte[] payload)
        {
            this.Id = id;
            this.Kind = kind;
            this.HasTrailer = hasTrailer;
            this.Trailer = trailer;
            this._RawData = rawData;
            this._IntValue = intValue;
            this._StringValue = stringValue;
            this._Payload = payload;
            this._IsDirty = false;
        }

        public bool IsDirty
        {
            get { return this._IsDirty; }
        }

        public uint IntValue
        {
            get
            {
                if (this.Kind != ProfileRecordKind.Int)
                {
                    throw new InvalidOperationException("profile record is not an int record");
                }
                return this._IntValue;
            }
            set
            {
                if (this.Kind != ProfileRecordKind.Int)
                {
                    throw new InvalidOperationException("profile record is not an int record");
                }
                if (this._IntValue != value)
                {
                    this._IntValue = value;
                    this._IsDirty = true;
                }
            }
        }

        public string StringValue
        {
            get { return this._StringValue; }
        }

        public void SetStringValue(string value)
        {
            if (this.Kind != ProfileRecordKind.String)
            {
                throw new InvalidOperationException(
                    "only string profile records can have their text set");
            }
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            if (string.Equals(this._StringValue, value, StringComparison.Ordinal) == true)
            {
                return;
            }
            this._StringValue = value;
            this._IsDirty = true;
        }

        public byte[] Payload
        {
            get { return this._Payload == null ? null : (byte[])this._Payload.Clone(); }
        }

        public void SetPayload(byte[] payload)
        {
            if (this.Kind != ProfileRecordKind.Array)
            {
                throw new InvalidOperationException(
                    "only array profile records can have their payload set");
            }
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }
            if (ByteArrayExtensions.BytesEqual(this._Payload, payload) == true)
            {
                return;
            }
            this._Payload = (byte[])payload.Clone();
            this._IsDirty = true;
        }

        public byte[] Encode()
        {
            if (this._IsDirty == false)
            {
                return (byte[])this._RawData.Clone();
            }
            if (this.Kind == ProfileRecordKind.Flag)
            {
                throw new InvalidOperationException("flag profile records cannot be modified");
            }
            var writer = new ByteWriter();
            writer.WriteU16(this.Id, Endian.Little);
            if (this.Kind == ProfileRecordKind.Int)
            {
                writer.WriteU32(this._IntValue, Endian.Big);
            }
            else if (this.Kind == ProfileRecordKind.String)
            {
                var bytes = Encoding.UTF8.GetBytes(this._StringValue);
                writer.WriteU32((uint)bytes.Length, Endian.Big);
                writer.WriteBytes(bytes);
            }
            else
            {
                writer.WriteU32((uint)this._Payload.Length, Endian.Big);
                writer.WriteBytes(this._Payload);
            }
            writer.WriteByte(0);
            if (this.HasTrailer == true)
            {
                writer.WriteU32(this.Trailer, Endian.Little);
            }
            return writer.ToArray();
        }

        // Property-id kind tables (format facts, verified against
        // real profiles). Unknown ids are read by byte shape.
        internal static bool IsFlagId(ushort id)
        {
            return id == 0x089a || id == 0x089b || id == 0x089c ||
                   id == 0x089d || id == 0x089f || id == 0x08a0 ||
                   id == 0x08a1 || id == 0x08a3 || id == 0x08a5;
        }

        internal static bool IsStringId(ushort id)
        {
            return id == 0x0473 || id == 0x048f || id == 0x0495 || id == 0x04a4;
        }

        internal static bool IsArrayId(ushort id)
        {
            return id == 0x062c || id == 0x06a2;
        }

        internal struct Candidate
        {
            public ProfileRecord Record;
            public int NextOffset;
        }

        private static bool IsPlausibleTrailer(uint trailer)
        {
            return trailer == 2 || trailer == 0x01000002;
        }

        internal static List<Candidate> ParseCandidates(byte[] data, int offset, bool isLast)
        {
            if (offset + 2 > data.Length)
            {
                throw new SaveCorruptionException("profile record truncated (id)");
            }
            ushort id = (ushort)(data[offset] | (data[offset + 1] << 8));
            var candidates = new List<Candidate>();

            if (IsFlagId(id) == true)
            {
                Candidate candidate;
                if (TryParseFlag(data, offset, isLast, id, false, out candidate) == false)
                {
                    throw new SaveCorruptionException(
                        "profile flag record truncated or malformed");
                }
                candidates.Add(candidate);
                return candidates;
            }
            if (IsStringId(id) == true)
            {
                candidates.Add(ParseArrayOrStringStrict(
                    data, offset, isLast, id, ProfileRecordKind.String));
                return candidates;
            }
            if (IsArrayId(id) == true)
            {
                candidates.Add(ParseArrayOrStringStrict(
                    data, offset, isLast, id, ProfileRecordKind.Array));
                return candidates;
            }

            Candidate unknown;
            if (TryParseInt(data, offset, isLast, id, true, out unknown) == true)
            {
                candidates.Add(unknown);
            }
            if (TryParseArrayOrString(data, offset, isLast, id,
                                      ProfileRecordKind.Array, true, out unknown) == true)
            {
                candidates.Add(unknown);
            }
            if (TryParseFlag(data, offset, isLast, id, true, out unknown) == true)
            {
                candidates.Add(unknown);
            }
            return candidates;
        }

        private static Candidate ParseArrayOrStringStrict(
            byte[] data, int offset, bool isLast, ushort id, ProfileRecordKind kind)
        {
            Candidate candidate;
            if (TryParseArrayOrString(data, offset, isLast, id, kind, false, out candidate) == false)
            {
                throw new SaveCorruptionException(
                    "profile string/array record truncated or malformed");
            }
            return candidate;
        }

        private static uint ReadTrailer(byte[] data, int offset)
        {
            return (uint)(data[offset] |
                          (data[offset + 1] << 8) |
                          (data[offset + 2] << 16) |
                          (data[offset + 3] << 24));
        }

        private static byte[] Slice(byte[] data, int offset, int count)
        {
            var result = new byte[count];
            Array.Copy(data, offset, result, 0, count);
            return result;
        }

        private static bool TryParseFlag(
            byte[] data, int offset, bool isLast, ushort id,
            bool requirePlausibleTrailer, out Candidate candidate)
        {
            candidate = default(Candidate);
            int length = isLast == true ? 4 : 8;
            if (offset + length > data.Length)
            {
                return false;
            }
            if (data[offset + 2] != 0 || data[offset + 3] != 0)
            {
                return false;
            }
            uint trailer = 0;
            if (isLast == false)
            {
                trailer = ReadTrailer(data, offset + 4);
                if (requirePlausibleTrailer == true && IsPlausibleTrailer(trailer) == false)
                {
                    return false;
                }
            }
            candidate.Record = new ProfileRecord(
                id, ProfileRecordKind.Flag, isLast == false, trailer,
                Slice(data, offset, length), 0, null, null);
            candidate.NextOffset = offset + length;
            return true;
        }

        private static bool TryParseInt(
            byte[] data, int offset, bool isLast, ushort id,
            bool requirePlausibleTrailer, out Candidate candidate)
        {
            candidate = default(Candidate);
            int length = isLast == true ? 7 : 11;
            if (offset + length > data.Length)
            {
                return false;
            }
            if (data[offset + 6] != 0)
            {
                return false;
            }
            uint value = (uint)((data[offset + 2] << 24) |
                                (data[offset + 3] << 16) |
                                (data[offset + 4] << 8) |
                                data[offset + 5]);
            uint trailer = 0;
            if (isLast == false)
            {
                trailer = ReadTrailer(data, offset + 7);
                if (requirePlausibleTrailer == true && IsPlausibleTrailer(trailer) == false)
                {
                    return false;
                }
            }
            candidate.Record = new ProfileRecord(
                id, ProfileRecordKind.Int, isLast == false, trailer,
                Slice(data, offset, length), value, null, null);
            candidate.NextOffset = offset + length;
            return true;
        }

        private static bool TryParseArrayOrString(
            byte[] data, int offset, bool isLast, ushort id,
            ProfileRecordKind kind, bool requirePlausibleTrailer,
            out Candidate candidate)
        {
            candidate = default(Candidate);
            if (offset + 6 > data.Length)
            {
                return false;
            }
            uint payloadLength = (uint)((data[offset + 2] << 24) |
                                        (data[offset + 3] << 16) |
                                        (data[offset + 4] << 8) |
                                        data[offset + 5]);
            long length = 6L + payloadLength + 1 + (isLast == true ? 0 : 4);
            if (offset + length > data.Length)
            {
                return false;
            }
            if (data[offset + 6 + (int)payloadLength] != 0)
            {
                return false;
            }
            uint trailer = 0;
            if (isLast == false)
            {
                trailer = ReadTrailer(data, offset + 6 + (int)payloadLength + 1);
                if (requirePlausibleTrailer == true && IsPlausibleTrailer(trailer) == false)
                {
                    return false;
                }
            }
            var payload = Slice(data, offset + 6, (int)payloadLength);
            string stringValue = kind == ProfileRecordKind.String
                ? Encoding.UTF8.GetString(payload, 0, payload.Length)
                : null;
            candidate.Record = new ProfileRecord(
                id, kind, isLast == false, trailer,
                Slice(data, offset, (int)length), 0, stringValue,
                kind == ProfileRecordKind.Array ? payload : null);
            candidate.NextOffset = offset + (int)length;
            return true;
        }
    }

    /// <summary>
    /// The decompressed profile.bin payload:
    /// [u32 BE record count][u32 LE version = 2][records...].
    /// Parsing backtracks over candidate readings of unknown-id
    /// records until the payload is consumed exactly; a payload
    /// no combination consumes exactly is corrupt.
    /// </summary>
    public sealed class ProfileData
    {
        public const ushort BadassFirstPropertyId = 0x0188;
        public const ushort BadassSecondPropertyId = 0x0189;
        public const ushort BadassTokensPropertyId = 0x018a;
        public const ushort GoldenKeysPropertyId = 0x06a2;
        public const ushort CustomizationsPropertyId = 0x062c;
        public const ushort BadassBonusStatsPropertyId = 0x048f;
        public const ushort BadassBonusChoicesPropertyId = 0x04a4;

        private readonly List<ProfileRecord> _Records;

        public uint HeaderVersion { get; private set; }

        public List<ProfileRecord> Records
        {
            get { return this._Records; }
        }

        private ProfileData(uint headerVersion, List<ProfileRecord> records)
        {
            this.HeaderVersion = headerVersion;
            this._Records = records;
        }

        public static ProfileData Deserialize(byte[] payload)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }
            if (payload.Length < 8)
            {
                throw new SaveCorruptionException("profile payload too small for header");
            }
            uint count = (uint)((payload[0] << 24) | (payload[1] << 16) |
                                (payload[2] << 8) | payload[3]);
            uint version = (uint)(payload[4] | (payload[5] << 8) |
                                  (payload[6] << 16) | (payload[7] << 24));
            if (version != 2)
            {
                throw new SaveCorruptionException(
                    "invalid or unsupported profile version");
            }
            var records = new List<ProfileRecord>();
            var failed = new HashSet<long>();
            int deepestIndex = 0;
            int deepestOffset = 8;
            if (TryParseRecords(payload, 0, 8, count, records, failed,
                                ref deepestIndex, ref deepestOffset) == false)
            {
                throw new SaveCorruptionException(
                    "profile payload could not be parsed at record " +
                    deepestIndex + " (offset " + deepestOffset + ")");
            }
            return new ProfileData(version, records);
        }

        private static bool TryParseRecords(
            byte[] payload, int index, int offset, uint count,
            List<ProfileRecord> records, HashSet<long> failed,
            ref int deepestIndex, ref int deepestOffset)
        {
            if ((uint)index == count)
            {
                return offset == payload.Length;
            }
            if (index > deepestIndex)
            {
                deepestIndex = index;
                deepestOffset = offset;
            }
            long stateKey = ((long)index << 32) | (uint)offset;
            if (failed.Contains(stateKey) == true)
            {
                return false;
            }
            bool isLast = (uint)index == count - 1;
            foreach (var candidate in ProfileRecord.ParseCandidates(payload, offset, isLast))
            {
                records.Add(candidate.Record);
                if (TryParseRecords(payload, index + 1, candidate.NextOffset,
                                    count, records, failed,
                                    ref deepestIndex, ref deepestOffset) == true)
                {
                    return true;
                }
                records.RemoveAt(records.Count - 1);
            }
            failed.Add(stateKey);
            return false;
        }

        public byte[] Serialize()
        {
            var writer = new ByteWriter();
            writer.WriteU32((uint)this._Records.Count, Endian.Big);
            writer.WriteU32(this.HeaderVersion, Endian.Little);
            foreach (var record in this._Records)
            {
                writer.WriteBytes(record.Encode());
            }
            return writer.ToArray();
        }

        public bool IsDirty
        {
            get
            {
                foreach (var record in this._Records)
                {
                    if (record.IsDirty == true)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public ProfileRecord GetRecord(ushort id)
        {
            foreach (var record in this._Records)
            {
                if (record.Id == id)
                {
                    return record;
                }
            }
            return null;
        }

        public bool TryGetIntValue(ushort id, out uint value)
        {
            var record = this.GetRecord(id);
            if (record == null || record.Kind != ProfileRecordKind.Int)
            {
                value = 0;
                return false;
            }
            value = record.IntValue;
            return true;
        }

        public void SetIntValue(ushort id, uint value)
        {
            var record = this.GetRecord(id);
            if (record == null)
            {
                throw new InvalidOperationException(
                    "profile record 0x" + id.ToString("X4") + " not found");
            }
            record.IntValue = value;
        }

        /// <summary>
        /// Golden Keys count from the 0x06a2 array: the sum of
        /// (byte[1] − byte[2]) over every 3-byte entry.
        /// </summary>
        public bool TryGetGoldenKeys(out uint count)
        {
            var record = this.GetRecord(GoldenKeysPropertyId);
            if (record == null || record.Kind != ProfileRecordKind.Array)
            {
                count = 0;
                return false;
            }
            var payload = record.Payload;
            if (payload == null || payload.Length % 3 != 0)
            {
                count = 0;
                return false;
            }
            uint sum = 0;
            for (int i = 0; i + 2 < payload.Length; i += 3)
            {
                sum += (uint)(payload[i + 1] - payload[i + 2]);
            }
            count = sum;
            return true;
        }

        public void SetGoldenKeys(uint count)
        {
            var record = this.GetRecord(GoldenKeysPropertyId);
            if (record == null)
            {
                throw new InvalidOperationException("profile record 0x06A2 not found");
            }
            uint entries = 1;
            if (count > 255)
            {
                entries = count / 255;
                if (entries * 255 < count)
                {
                    entries++;
                }
            }
            var payload = new byte[entries * 3];
            for (uint i = 0; i < entries; i++)
            {
                payload[i * 3] = (byte)i;
                payload[i * 3 + 1] = i == entries - 1
                    ? (byte)(count - (entries - 1) * 255)
                    : (byte)0xFF;
            }
            record.SetPayload(payload);
        }
    }

    /// <summary>
    /// profile.bin: the WillowTwo outer wrapper around a
    /// ProfileData payload (no Huffman/protobuf inner layers).
    /// Untouched profiles serialize to the original file bytes.
    /// </summary>
    public sealed class WillowTwoProfileFile
    {
        private byte[] _OriginalFileBytes;
        private byte[] _OriginalPayload;

        public ProfileData Profile { get; private set; }

        private WillowTwoProfileFile()
        {
        }

        public static WillowTwoProfileFile Deserialize(byte[] fileBytes)
        {
            return Deserialize(fileBytes, false);
        }

        public static WillowTwoProfileFile Deserialize(byte[] fileBytes, bool ignoreSha1Mismatch)
        {
            if (fileBytes == null)
            {
                throw new ArgumentNullException(nameof(fileBytes));
            }
            if (fileBytes.Length < 24)
            {
                throw new SaveCorruptionException(
                    "not enough data for profile header");
            }
            var payload = WillowTwoContainer.Unwrap(
                fileBytes, WillowTwoCompression.Lzo, ignoreSha1Mismatch);
            return new WillowTwoProfileFile
            {
                Profile = ProfileData.Deserialize(payload),
                _OriginalFileBytes = (byte[])fileBytes.Clone(),
                _OriginalPayload = payload,
            };
        }

        public byte[] Serialize()
        {
            var payload = this.Profile.Serialize();
            if (this._OriginalFileBytes != null &&
                ByteArrayExtensions.BytesEqual(payload, this._OriginalPayload) == true)
            {
                return (byte[])this._OriginalFileBytes.Clone();
            }
            return WillowTwoContainer.Wrap(payload, WillowTwoCompression.Lzo);
        }

        public static void VerifySerialized(byte[] fileBytes)
        {
            if (fileBytes == null || fileBytes.Length == 0)
            {
                throw new SaveCorruptionException("written profile is empty");
            }
            Deserialize(fileBytes, false);
        }
    }
}
