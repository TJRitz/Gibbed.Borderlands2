/* Borderlands 2 Save Editor -- TJRitz fork addition (2026-11-29).
 *
 * Profile.bin support: the decompressed profile.bin payload as an
 * editable list of typed property records.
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
using Gibbed.IO;

namespace Gibbed.Borderlands2.FileFormats
{
    /// <summary>
    /// The decompressed profile.bin payload.
    ///
    /// Format (verified against a real profile.bin: 3,193 bytes, 69
    /// records, offsets confirmed by an independent parser):
    ///   [u32 BE record count][u32 LE version (= 2)][records...]
    ///
    /// profile.bin is NOT protobuf -- it is Gearbox's own binary property
    /// format; see ProfileRecord for the per-record layout. It is the
    /// account-wide profile shared across ALL characters: Badass Rank and
    /// Tokens, golden keys, unlocked heads/skins, keybindings, redeemed
    /// SHiFT codes, and Claptrap's stash all live here, not in any .sav.
    ///
    /// Badass Rank / Tokens: properties 0x0188 and 0x0189 are the only two
    /// values in the profile large enough to be a Badass Rank, they are
    /// adjacent ids, and the Nexus "Borderlands Profile Editor" edits
    /// exactly these two fields -- so the pair is certain. WHICH id is
    /// Rank and which is Tokens is NOT established: both are 10,080 in the
    /// reference profile, so the file alone cannot tell them apart, and no
    /// public source or documentation of the Nexus editor's field order
    /// could be found. They are therefore exposed only as
    /// BadassFirstPropertyId / BadassSecondPropertyId, and the UI must
    /// label them as order-unconfirmed. Do NOT guess the assignment here.
    ///
    /// Golden keys: the property id is NOT established (candidates
    /// 0x0110=4, 0x011a=66, 0x011b=128, 0x0174=23, 0x0179=60, 0x018a=156,
    /// 0x018b=223, among others). No golden-keys accessor is offered on
    /// purpose -- do not add one until the id is confirmed against a
    /// reliable reference.
    ///
    /// Likewise, the 0x0165-0x018b cluster is probably the Badass
    /// bonus-stat percentages, but the stat-to-id mapping is not
    /// established, so no bonus-stat accessors are offered either.
    /// </summary>
    public class ProfileData
    {
        #region Fields
        private readonly uint _HeaderRecordCount;
        private readonly uint _HeaderVersion;
        private readonly List<ProfileRecord> _Records;
        #endregion

        #region Properties
        /// <summary>
        /// The record count from the payload header, as parsed.
        /// </summary>
        public uint HeaderRecordCount
        {
            get { return this._HeaderRecordCount; }
        }

        /// <summary>
        /// The version from the payload header (u32 LE, 2 in the wild).
        /// </summary>
        public uint HeaderVersion
        {
            get { return this._HeaderVersion; }
        }

        public List<ProfileRecord> Records
        {
            get { return this._Records; }
        }
        #endregion

        /// <summary>
        /// First of the Badass Rank / Tokens pair (property 0x0188).
        /// ORDER UNCONFIRMED: this is either Badass Rank or Badass Tokens.
        /// </summary>
        public const ushort BadassFirstPropertyId = 0x0188;

        /// <summary>
        /// Second of the Badass Rank / Tokens pair (property 0x0189).
        /// ORDER UNCONFIRMED: this is either Badass Rank or Badass Tokens.
        /// </summary>
        public const ushort BadassSecondPropertyId = 0x0189;

        private ProfileData(
            uint headerRecordCount,
            uint headerVersion,
            List<ProfileRecord> records)
        {
            this._HeaderRecordCount = headerRecordCount;
            this._HeaderVersion = headerVersion;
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
                throw new SaveCorruptionException(
                    "profile payload too small for header");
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
            int offset = 8;
            for (uint i = 0; i < count; i++)
            {
                bool isLast = i == count - 1;
                records.Add(ProfileRecord.Parse(payload, ref offset, isLast));
            }

            if (offset != payload.Length)
            {
                throw new SaveCorruptionException(
                    "profile payload has trailing data after last record");
            }

            return new ProfileData(count, version, records);
        }

        public byte[] Serialize()
        {
            using (var data = new MemoryStream())
            {
                data.WriteValueU32((uint)this._Records.Count, Endian.Big);
                data.WriteValueU32(this._HeaderVersion, Endian.Little);
                foreach (var record in this._Records)
                {
                    var encoded = record.Encode();
                    data.WriteBytes(encoded);
                }
                data.Position = 0;
                return data.ReadBytes((int)data.Length);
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

        public bool HasIntRecord(ushort id)
        {
            var record = this.GetRecord(id);
            return record != null && record.Kind == ProfileRecordKind.Int;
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
                    $"profile record 0x{id:X4} not found");
            }
            // IntValue's setter throws InvalidOperationException for
            // non-int records.
            record.IntValue = value;
        }
    }
}
