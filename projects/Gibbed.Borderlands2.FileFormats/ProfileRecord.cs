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
using System.Collections.Generic;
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
        private string _StringValue;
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
        /// </summary>
        public string StringValue
        {
            get { return this._StringValue; }
        }

        /// <summary>
        /// Replaces the text of a string record. Only string records can
        /// be modified this way; calling it on any other kind throws
        /// InvalidOperationException. Setting the same text the record
        /// already holds leaves it unchanged. Used for the Badass
        /// bonus-stat string (0x048f): the caller re-encodes the token
        /// counts (see ProfileData.SetBadassBonusTokens) and only calls
        /// this when the encoded text actually changed, so an untouched
        /// profile keeps its original string byte-for-byte.
        /// </summary>
        public void SetStringValue(string value)
        {
            if (this._Kind != ProfileRecordKind.String)
            {
                throw new InvalidOperationException(
                    "only string profile records can have their text set");
            }
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            if (string.Equals(this._StringValue, value,
                              StringComparison.Ordinal) == true)
            {
                return;
            }
            this._StringValue = value;
            this._IsDirty = true;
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
        // preset name, 0x0495 the keybinding list, 0x048f the Badass
        // bonus-stat token counts and 0x04a4 the five bonus stats the
        // game offers next (both packed strings, see ProfileData).
        private static bool IsStringId(ushort id)
        {
            return id == 0x0473 || id == 0x048f ||
                   id == 0x0495 || id == 0x04a4;
        }

        // Property ids known to hold byte arrays. 0x062c is the ~1,001
        // byte 0xFF array; 0x06a2 is the 768-byte Golden Keys array
        // (256 entries x 3 bytes, count = sum of byte[1]-byte[2]).
        // These sets are the Borderlands 2 ids, verified against real
        // profiles. The Pre-Sequel profile uses the same format and
        // the same ids for these properties (the community profile
        // editor that confirmed them edits both games with one
        // binary), but it may carry extra properties BL2 does not —
        // unknown ids are therefore read by byte shape in
        // ParseCandidates instead of being forced to int.
        private static bool IsArrayId(ushort id)
        {
            return id == 0x062c || id == 0x06a2;
        }

        // One structurally valid way to read the record at an offset.
        // ProfileData tries candidates in order and backtracks until
        // the whole payload is consumed exactly, so an unknown record
        // kind (e.g. a Pre-Sequel-only property) is identified by the
        // shape of its bytes instead of being misparsed.
        internal struct ParsedCandidate
        {
            public ProfileRecord Record;
            public int NextOffset;
        }

        // Every structurally valid reading of the record at offset.
        // Known ids (the BL2 flag/string/array sets above) produce
        // exactly one candidate, parsed strictly — a known id whose
        // bytes do not fit its kind throws, exactly as before, so a
        // corrupt BL2 profile still fails loudly. Unknown ids produce
        // each reading whose bytes validate (int separator, array
        // length + separator, flag zero-word); ProfileData picks the
        // combination that consumes the payload exactly. Unknown
        // records are never edited, so an unknown array-shaped record
        // is carried as Array with its payload preserved raw.
        internal static List<ParsedCandidate> ParseCandidates(
            byte[] data, int offset, bool isLast)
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

            var candidates = new List<ParsedCandidate>();

            if (IsFlagId(id) == true)
            {
                candidates.Add(ParseFlagStrict(data, offset, isLast, id));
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

            // Unknown id: offer every reading the bytes support, most
            // common first. Int records dominate real profiles; the
            // exact-consumption check in ProfileData resolves the
            // rare shapes that fit more than one reading (a flag's
            // bytes can look like a short int, and vice versa — the
            // wrong choice desyncs every following record and fails).
            // Unknown candidates must also carry a plausible trailer:
            // every record in both reference profiles (136 trailers)
            // ends in 2 or 0x01000002, and a wrong reading almost
            // never lands on one — without this, a coincidental
            // alignment could consume the payload exactly with the
            // wrong kinds. A genuinely new trailer value fails the
            // parse loudly instead of being misread.
            ParsedCandidate candidate;
            if (TryParseInt(data, offset, isLast, id, true,
                            out candidate) == true)
            {
                candidates.Add(candidate);
            }
            if (TryParseArrayOrString(data, offset, isLast, id,
                                      ProfileRecordKind.Array, true,
                                      out candidate) == true)
            {
                candidates.Add(candidate);
            }
            if (TryParseFlag(data, offset, isLast, id, true,
                             out candidate) == true)
            {
                candidates.Add(candidate);
            }

            return candidates;
        }

        // Trailer values seen in real profiles: 2 on every record of
        // both reference profiles except 0x0196, which carries
        // 0x01000002. The last record has no trailer to check.
        private static bool IsPlausibleTrailer(uint trailer)
        {
            return trailer == 2 || trailer == 0x01000002;
        }

        private static ParsedCandidate ParseFlagStrict(
            byte[] data, int offset, bool isLast, ushort id)
        {
            ParsedCandidate candidate;
            if (TryParseFlag(data, offset, isLast, id, false,
                             out candidate) == false)
            {
                throw new SaveCorruptionException(
                    "profile flag record truncated or malformed");
            }
            return candidate;
        }

        private static bool TryParseFlag(
            byte[] data, int offset, bool isLast, ushort id,
            bool requirePlausibleTrailer, out ParsedCandidate candidate)
        {
            candidate = default(ParsedCandidate);
            int flagLength = isLast == true ? 4 : 8;
            if (offset + flagLength > data.Length)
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
                trailer = (uint)(data[offset + 4] |
                                 (data[offset + 5] << 8) |
                                 (data[offset + 6] << 16) |
                                 (data[offset + 7] << 24));
                if (requirePlausibleTrailer == true &&
                    IsPlausibleTrailer(trailer) == false)
                {
                    return false;
                }
            }

            var rawData = new byte[flagLength];
            Array.Copy(data, offset, rawData, 0, flagLength);
            candidate.Record = new ProfileRecord(
                id, ProfileRecordKind.Flag, isLast == false, trailer,
                rawData, 0, null, null);
            candidate.NextOffset = offset + flagLength;
            return true;
        }

        private static bool TryParseInt(
            byte[] data, int offset, bool isLast, ushort id,
            bool requirePlausibleTrailer, out ParsedCandidate candidate)
        {
            candidate = default(ParsedCandidate);
            int intLength = isLast == true ? 7 : 11;
            if (offset + intLength > data.Length)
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
                trailer = (uint)(data[offset + 7] |
                                 (data[offset + 8] << 8) |
                                 (data[offset + 9] << 16) |
                                 (data[offset + 10] << 24));
                if (requirePlausibleTrailer == true &&
                    IsPlausibleTrailer(trailer) == false)
                {
                    return false;
                }
            }

            var rawData = new byte[intLength];
            Array.Copy(data, offset, rawData, 0, intLength);
            candidate.Record = new ProfileRecord(
                id, ProfileRecordKind.Int, isLast == false, trailer,
                rawData, value, null, null);
            candidate.NextOffset = offset + intLength;
            return true;
        }

        private static ParsedCandidate ParseArrayOrStringStrict(
            byte[] data, int offset, bool isLast, ushort id,
            ProfileRecordKind kind)
        {
            ParsedCandidate candidate;
            if (TryParseArrayOrString(data, offset, isLast, id, kind,
                                      false, out candidate) == false)
            {
                throw new SaveCorruptionException(
                    "profile string/array record truncated or malformed");
            }
            return candidate;
        }

        // String and array records: [u16 id][u32 BE length][payload]
        // [0x00][u32 LE trailer, omitted on the last record].
        private static bool TryParseArrayOrString(
            byte[] data, int offset, bool isLast, ushort id,
            ProfileRecordKind kind, bool requirePlausibleTrailer,
            out ParsedCandidate candidate)
        {
            candidate = default(ParsedCandidate);
            if (offset + 6 > data.Length)
            {
                return false;
            }

            uint payloadLength = (uint)((data[offset + 2] << 24) |
                                        (data[offset + 3] << 16) |
                                        (data[offset + 4] << 8) |
                                        data[offset + 5]);
            // The length must leave room for the separator (and the
            // trailer); anything larger cannot be this record kind.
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
                int trailerOffset = offset + 6 + (int)payloadLength + 1;
                trailer = (uint)(data[trailerOffset] |
                                 (data[trailerOffset + 1] << 8) |
                                 (data[trailerOffset + 2] << 16) |
                                 (data[trailerOffset + 3] << 24));
                if (requirePlausibleTrailer == true &&
                    IsPlausibleTrailer(trailer) == false)
                {
                    return false;
                }
            }

            var rawData = new byte[(int)length];
            Array.Copy(data, offset, rawData, 0, (int)length);
            var payload = new byte[payloadLength];
            Array.Copy(data, offset + 6, payload, 0, (int)payloadLength);

            string stringValue = kind == ProfileRecordKind.String
                ? Encoding.UTF8.GetString(payload)
                : null;
            candidate.Record = new ProfileRecord(
                id, kind, isLast == false, trailer,
                rawData, 0, stringValue,
                kind == ProfileRecordKind.Array ? payload : null);
            candidate.NextOffset = offset + (int)length;
            return true;
        }

        /// <summary>
        /// Encodes this record. An unchanged record returns the exact bytes
        /// it was parsed from; a changed int, array, or string record is
        /// rebuilt from its fields, preserving its original trailer value
        /// and its has-trailer state.
        /// </summary>
        public byte[] Encode()
        {
            if (this._IsDirty == false)
            {
                return (byte[])this._RawData.Clone();
            }

            if (this._Kind != ProfileRecordKind.Int &&
                this._Kind != ProfileRecordKind.Array &&
                this._Kind != ProfileRecordKind.String)
            {
                throw new InvalidOperationException(
                    "only int, array, and string profile records can be modified");
            }

            using (var data = new MemoryStream())
            {
                data.WriteValueU16(this._Id, Endian.Little);
                if (this._Kind == ProfileRecordKind.Int)
                {
                    data.WriteValueU32(this._IntValue, Endian.Big);
                }
                else if (this._Kind == ProfileRecordKind.String)
                {
                    var bytes = Encoding.UTF8.GetBytes(this._StringValue);
                    data.WriteValueU32((uint)bytes.Length, Endian.Big);
                    data.WriteBytes(bytes);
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
