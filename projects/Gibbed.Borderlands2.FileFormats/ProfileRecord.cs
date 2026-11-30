/* Borderlands 2 Save Editor -- TJRitz fork addition (2026-11-29).
 *
 * Profile.bin support: one typed property record from the decompressed
 * profile.bin payload. See ProfileData for the format description.
 *
 * This is a new file written for the fork, not part of the original
 * software. Based on Gibbed's Borderlands 2 Save Editor
 * (Copyright (c) 2019 Rick), released under the zlib license:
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

using System;
using System.IO;
using System.Text;
using Gibbed.IO;

namespace Gibbed.Borderlands2.FileFormats
{
    public enum ProfileRecordKind
    {
        Int,
        String,
        Array,
        Flag,
    }

    /// <summary>
    /// One typed property record from a decompressed profile.bin payload.
    ///
    /// Record layout (verified against a real profile.bin, 69 records):
    ///   [u16 LE property id][u32 BE value-or-length][payload]
    ///   [0x00 separator][u32 LE trailer] -- the trailer is omitted on the
    ///   last record in the file, and the separator is omitted on flags.
    ///
    ///   Int record (11 bytes, 7 on the last record): the u32 BE *is* the
    ///     value; then 0x00, then the trailer.
    ///   String record: the u32 BE is the string length in bytes; then the
    ///     string bytes, then 0x00, then the trailer.
    ///   Array record: the u32 BE is the payload byte length; then the
    ///     payload, then 0x00, then the trailer.
    ///   Flag record (8 bytes): [u16 LE id][u16 0x0000][u32 LE trailer];
    ///     presence of the record means the flag is set.
    ///
    /// The trailer is almost always 2, but at least one record in the wild
    /// (id 0x0196) carries 0x01000002, so it is stored per record and
    /// reproduced exactly instead of being assumed.
    ///
    /// Round-trip guarantee: a record that has not been changed re-encodes
    /// from the exact bytes it was parsed from, so keybindings, SHiFT
    /// codes, customization tables and every other untouched record come
    /// back byte-identical. Only a record whose value was changed (an int
    /// record via IntValue, or an array record via SetPayload) is
    /// re-encoded from its fields.
    /// </summary>
    public class ProfileRecord
    {
        #region Fields
        private readonly ushort _Id;
        private readonly ProfileRecordKind _Kind;
        private readonly bool _HasTrailer;
        private readonly uint _Trailer;
        private readonly byte[] _RawData;
        private readonly string _StringValue;
        private byte[] _Payload;
        private uint _IntValue;
        private bool _IsDirty;
        #endregion

        #region Properties
        public ushort Id
        {
            get { return this._Id; }
        }

        public ProfileRecordKind Kind
        {
            get { return this._Kind; }
        }

        /// <summary>
        /// True unless this is the last record in the file (which has no
        /// trailer).
        /// </summary>
        public bool HasTrailer
        {
            get { return this._HasTrailer; }
        }

        /// <summary>
        /// The u32 LE trailer value, as parsed (usually 2). Only meaningful
        /// when HasTrailer is true.
        /// </summary>
        public uint Trailer
        {
            get { return this._Trailer; }
        }

        /// <summary>
        /// The value of an int record. Reading or writing this on a
        /// non-int record throws InvalidOperationException. Writing marks
        /// the record dirty so Encode() rebuilds it from its fields.
        /// </summary>
        public uint IntValue
        {
            get
            {
                if (this._Kind != ProfileRecordKind.Int)
                {
                    throw new InvalidOperationException(
                        "profile record is not an int record");
                }
                return this._IntValue;
            }
            set
            {
                if (this._Kind != ProfileRecordKind.Int)
                {
                    throw new InvalidOperationException(
                        "profile record is not an int record");
                }
                if (this._IntValue != value)
                {
                    this._IntValue = value;
                    this._IsDirty = true;
                }
            }
        }

        /// <summary>
        /// The decoded text of a string record, or null for other kinds.
        /// String records are read-only: the editor never rewrites them.
        /// </summary>
        public string StringValue
        {
            get { return this._StringValue; }
        }

        /// <summary>
        /// A copy of the payload bytes of an array record, or null for
        /// other kinds.
        /// </summary>
        public byte[] Payload
        {
            get
            {
                return this._Payload == null
                    ? null
                    : (byte[])this._Payload.Clone();
            }
        }

        /// <summary>
        /// Replaces the payload bytes of an array record. Only array
        /// records can be modified this way; calling it on any other kind
        /// throws InvalidOperationException. Setting a payload marks the
        /// record dirty so Encode() rebuilds it from its fields. Setting
        /// the same bytes the record already holds leaves it unchanged.
        /// Used for the Golden Keys array (0x06a2): the caller rebuilds
        /// the array from the key count (see ProfileData.SetGoldenKeys)
        /// and only calls this when the count actually changed, so an
        /// untouched key count preserves the original array byte-for-byte.
        /// </summary>
        public void SetPayload(byte[] payload)
        {
            if (this._Kind != ProfileRecordKind.Array)
            {
                throw new InvalidOperationException(
                    "only array profile records can have their payload set");
            }
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }
            if (this._Payload != null && this._Payload.Length == payload.Length)
            {
                bool same = true;
                for (int i = 0; i < payload.Length; i++)
                {
                    if (this._Payload[i] != payload[i])
                    {
                        same = false;
                        break;
                    }
                }
                if (same == true)
                {
                    return;
                }
            }
            this._Payload = (byte[])payload.Clone();
            this._IsDirty = true;
        }
        #endregion

        private ProfileRecord(
            ushort id,
            ProfileRecordKind kind,
            bool hasTrailer,
            uint trailer,
            byte[] rawData,
            uint intValue,
            string stringValue,
            byte[] payload)
        {
            this._Id = id;
            this._Kind = kind;
            this._HasTrailer = hasTrailer;
            this._Trailer = trailer;
            this._RawData = rawData;
            this._IntValue = intValue;
            this._StringValue = stringValue;
            this._Payload = payload;
            this._IsDirty = false;
        }

        // Property ids known to be flags (presence = set). 0x089e is a
        // value-0 int record, and 0x08a2 / 0x08a4 are absent, so the flag
        // set is sparse and must be listed explicitly.
        private static bool IsFlagId(ushort id)
        {
            return id == 0x089a || id == 0x089b || id == 0x089c ||
                   id == 0x089d || id == 0x089f || id == 0x08a0 ||
                   id == 0x08a1 || id == 0x08a3 || id == 0x08a5;
        }

        // Property ids known to hold strings. 0x0473 is the keybinding
        // preset name, 0x0495 the keybinding list, 0x048f and 0x04a4
        // redeemed SHiFT codes.
        private static bool IsStringId(ushort id)
        {
            return id == 0x0473 || id == 0x048f ||
                   id == 0x0495 || id == 0x04a4;
        }

        // Property ids known to hold byte arrays. 0x062c is the ~1,001
        // byte 0xFF array; 0x06a2 is the 768-byte Golden Keys array
        // (256 entries x 3 bytes, count = sum of byte[1]-byte[2]).
        private static bool IsArrayId(ushort id)
        {
            return id == 0x062c || id == 0x06a2;
        }

        internal static ProfileRecord Parse(byte[] data, ref int offset, bool isLast)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            if (offset + 2 > data.Length)
            {
                throw new SaveCorruptionException(
                    "profile record truncated (id)");
            }

            ushort id = (ushort)(data[offset] | (data[offset + 1] << 8));

            ProfileRecordKind kind;
            if (IsFlagId(id) == true)
            {
                kind = ProfileRecordKind.Flag;
            }
            else if (IsStringId(id) == true)
            {
                kind = ProfileRecordKind.String;
            }
            else if (IsArrayId(id) == true)
            {
                kind = ProfileRecordKind.Array;
            }
            else
            {
                // Any other id is treated as an int record and validated
                // strictly (0x00 separator + trailer), so a record whose
                // kind was misjudged fails loudly instead of being
                // silently misparsed.
                kind = ProfileRecordKind.Int;
            }

            if (kind == ProfileRecordKind.Flag)
            {
                int flagLength = isLast == true ? 4 : 8;
                if (offset + flagLength > data.Length)
                {
                    throw new SaveCorruptionException(
                        "profile flag record truncated");
                }
                if (data[offset + 2] != 0 || data[offset + 3] != 0)
                {
                    throw new SaveCorruptionException(
                        "profile flag record has unexpected bytes");
                }

                uint trailer = 0;
                if (isLast == false)
                {
                    trailer = (uint)(data[offset + 4] |
                                     (data[offset + 5] << 8) |
                                     (data[offset + 6] << 16) |
                                     (data[offset + 7] << 24));
                }

                var rawData = new byte[flagLength];
                Array.Copy(data, offset, rawData, 0, flagLength);
                offset += flagLength;
                return new ProfileRecord(id, kind, isLast == false, trailer,
                                         rawData, 0, null, null);
            }

            if (kind == ProfileRecordKind.Int)
            {
                int intLength = isLast == true ? 7 : 11;
                if (offset + intLength > data.Length)
                {
                    throw new SaveCorruptionException(
                        "profile int record truncated");
                }
                if (data[offset + 6] != 0)
                {
                    throw new SaveCorruptionException(
                        "profile int record has no separator byte");
                }

                uint value = (uint)((data[offset + 2] << 24) |
                                    (data[offset + 3] << 16) |
                                    (data[offset + 4] << 8) |
                                    data[offset + 5]);
                uint trailer = 0;
                if (isLast == false)
                {
                    trailer = (uint)(data[offset + 7] |
                                     (data[offset + 8] << 8) |
                                     (data[offset + 9] << 16) |
                                     (data[offset + 10] << 24));
                }

                var rawData = new byte[intLength];
                Array.Copy(data, offset, rawData, 0, intLength);
                offset += intLength;
                return new ProfileRecord(id, kind, isLast == false, trailer,
                                         rawData, value, null, null);
            }

            // String and array records: [u16 id][u32 BE length][payload]
            // [0x00][u32 LE trailer, omitted on the last record].
            if (offset + 6 > data.Length)
            {
                throw new SaveCorruptionException(
                    "profile string/array record truncated (header)");
            }

            uint payloadLength = (uint)((data[offset + 2] << 24) |
                                        (data[offset + 3] << 16) |
                                        (data[offset + 4] << 8) |
                                        data[offset + 5]);
            int length = 6 + (int)payloadLength + 1 + (isLast == true ? 0 : 4);
            if (offset + length > data.Length)
            {
                throw new SaveCorruptionException(
                    "profile string/array record truncated (payload)");
            }
            if (data[offset + 6 + (int)payloadLength] != 0)
            {
                throw new SaveCorruptionException(
                    "profile string/array record has no separator byte");
            }

            uint stringTrailer = 0;
            if (isLast == false)
            {
                int trailerOffset = offset + 6 + (int)payloadLength + 1;
                stringTrailer = (uint)(data[trailerOffset] |
                                       (data[trailerOffset + 1] << 8) |
                                       (data[trailerOffset + 2] << 16) |
                                       (data[trailerOffset + 3] << 24));
            }

            var stringRawData = new byte[length];
            Array.Copy(data, offset, stringRawData, 0, length);
            var payload = new byte[payloadLength];
            Array.Copy(data, offset + 6, payload, 0, (int)payloadLength);
            offset += length;

            if (kind == ProfileRecordKind.String)
            {
                string stringValue = Encoding.UTF8.GetString(payload);
                return new ProfileRecord(id, kind, isLast == false,
                                         stringTrailer, stringRawData, 0,
                                         stringValue, null);
            }

            return new ProfileRecord(id, kind, isLast == false,
                                     stringTrailer, stringRawData, 0, null,
                                     payload);
        }

        /// <summary>
        /// Encodes this record. An unchanged record returns the exact bytes
        /// it was parsed from; a changed int or array record is rebuilt
        /// from its fields, preserving its original trailer value and its
        /// has-trailer state.
        /// </summary>
        public byte[] Encode()
        {
            if (this._IsDirty == false)
            {
                return (byte[])this._RawData.Clone();
            }

            if (this._Kind != ProfileRecordKind.Int &&
                this._Kind != ProfileRecordKind.Array)
            {
                throw new InvalidOperationException(
                    "only int and array profile records can be modified");
            }

            using (var data = new MemoryStream())
            {
                data.WriteValueU16(this._Id, Endian.Little);
                if (this._Kind == ProfileRecordKind.Int)
                {
                    data.WriteValueU32(this._IntValue, Endian.Big);
                }
                else
                {
                    data.WriteValueU32((uint)this._Payload.Length, Endian.Big);
                    data.WriteBytes(this._Payload);
                }
                data.WriteByte(0);
                if (this._HasTrailer == true)
                {
                    data.WriteValueU32(this._Trailer, Endian.Little);
                }
                data.Position = 0;
                return data.ReadBytes((int)data.Length);
            }
        }
    }
}
