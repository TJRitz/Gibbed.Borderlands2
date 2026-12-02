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
    /// Badass Rank: properties 0x0188 and 0x0189 are the two halves of
    /// the Rank. The game shows Rank as (0x0188 + 0x0189) / 10 -- in the
    /// reference profile both are 10,080, so the displayed Rank is 2,016.
    /// On save the editor writes the displayed Rank x 5 into each of the
    /// two values. Confirmed by decompiling the Nexus "Borderlands
    /// Profile Editor" (PhilyMaster, 2016). Badass Tokens are a separate
    /// value, property 0x018a, written as-is.
    ///
    /// Golden keys: property 0x06a2, a 768-byte array of 256 three-byte
    /// entries; the count is the sum of (byte[1] - byte[2]) over all 256
    /// entries. In the reference profile that sum is 65,272; the game
    /// caps the displayed count at 999. Confirmed by decompiling the
    /// Nexus editor.
    ///
    /// The Pre-Sequel profile.bin uses the same format and the same
    /// property ids (the Nexus editor edits both games with one
    /// binary and states the format is unchanged), so every accessor
    /// here applies to both games. A Pre-Sequel profile may carry
    /// extra records Borderlands 2 does not; those parse by byte
    /// shape (see ProfileRecord.ParseCandidates) and are preserved
    /// untouched. The accessors still refuse shapes they do not
    /// recognize: the keys array must be whole 3-byte entries, and
    /// the customization bitfield must be plausibly sized (below).
    ///
    /// Bonus-stat percentages: property 0x048f, a 90-character string of
    /// 14 unsigned values. Confirmed by decompiling the Nexus editor.
    /// No bonus-stat accessors are offered yet -- the editor for them is
    /// built in the Profile fix-and-branch work.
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
        /// First half of the Badass Rank (property 0x0188). The displayed
        /// Rank is (0x0188 + 0x0189) / 10; on save each half is set to the
        /// displayed Rank x 5. Confirmed by decompiling the Nexus editor.
        /// </summary>
        public const ushort BadassFirstPropertyId = 0x0188;

        /// <summary>
        /// Second half of the Badass Rank (property 0x0189). The displayed
        /// Rank is (0x0188 + 0x0189) / 10; on save each half is set to the
        /// displayed Rank x 5. Confirmed by decompiling the Nexus editor.
        /// </summary>
        public const ushort BadassSecondPropertyId = 0x0189;

        /// <summary>
        /// Badass Tokens (property 0x018a), written as-is. Confirmed by
        /// decompiling the Nexus editor.
        /// </summary>
        public const ushort BadassTokensPropertyId = 0x018a;

        /// <summary>
        /// Golden Keys array (property 0x06a2). A 768-byte array of 256
        /// three-byte entries; the key count is the sum of
        /// (byte[1] - byte[2]) over all entries. Confirmed by decompiling
        /// the Nexus editor.
        /// </summary>
        public const ushort GoldenKeysPropertyId = 0x06a2;

        /// Customizations (heads & skins) unlock bitfield (property
        /// 0x062c). A ~1001-byte array, one bit per customization. Both
        /// reference profiles hold all-0xFF here, so which bit belongs
        /// to which head/skin cannot be derived — unlock-all (fill with
        /// 0xFF) is the only operation the data supports. Per-DLC
        /// unlocking would need a fresh, mostly-locked profile to map
        /// the bits. Added 2026-12-01 for the DLC Unlocks tab.
        public const ushort CustomizationsPropertyId = 0x062c;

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
            var failed = new HashSet<long>();
            int deepestIndex = 0;
            int deepestOffset = 8;
            if (TryParseRecords(payload, 0, 8, count, records, failed,
                                ref deepestIndex, ref deepestOffset) == false)
            {
                throw new SaveCorruptionException(
                    $"profile payload could not be parsed at record " +
                    $"{deepestIndex} (offset {deepestOffset})");
            }

            return new ProfileData(count, version, records);
        }

        // Reads records[index..] starting at offset, backtracking over
        // the candidate readings of unknown-id records until the
        // payload is consumed exactly. Known ids have a single strict
        // candidate, so a Borderlands 2 profile parses exactly as it
        // always did; a profile carrying records this build does not
        // know (Pre-Sequel-only properties) still parses, with those
        // records preserved byte-for-byte on save. A payload that no
        // combination of readings consumes exactly is corrupt and
        // fails here instead of being silently misparsed.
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
            var candidates = ProfileRecord.ParseCandidates(
                payload, offset, isLast);
            foreach (var candidate in candidates)
            {
                records.Add(candidate.Record);
                if (TryParseRecords(payload, index + 1,
                                    candidate.NextOffset, count,
                                    records, failed,
                                    ref deepestIndex,
                                    ref deepestOffset) == true)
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

        /// <summary>
        /// Reads the Golden Keys count from the 0x06a2 array: the sum of
        /// (byte[1] - byte[2]) over every 3-byte entry. Returns false
        /// when the 0x06a2 record is missing, is not an array record,
        /// or is not a whole number of 3-byte entries — a misshaped
        /// array is not the keys record this editor knows, so keys
        /// stay uneditable rather than being guessed at. (Both
        /// reference profiles satisfy the shape: 768 and 6 bytes.)
        /// </summary>
        public bool TryGetGoldenKeys(out uint count)
        {
            var record = this.GetRecord(GoldenKeysPropertyId);
            if (record == null || record.Kind != ProfileRecordKind.Array)
            {
                count = 0;
                return false;
            }
            byte[] payload = record.Payload;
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

        /// <summary>
        /// Sets the Golden Keys count by rebuilding the 0x06a2 array the
        /// way the Nexus editor's method_6 does: ceil(count / 255)
        /// entries, each [index, value, 0], full 255s except the last
        /// entry which holds the remainder. The caller must only call
        /// this when the count actually changed, so an untouched key
        /// count preserves the original 256-entry array byte-for-byte.
        /// A count of 0 writes a single [0, 0, 0] entry.
        /// </summary>
        public void SetGoldenKeys(uint count)
        {
            var record = this.GetRecord(GoldenKeysPropertyId);
            if (record == null)
            {
                throw new InvalidOperationException(
                    "profile record 0x06A2 not found");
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
            byte[] payload = new byte[entries * 3];
            for (uint i = 0; i < entries; i++)
            {
                payload[i * 3] = (byte)i;
                if (i == entries - 1)
                {
                    payload[i * 3 + 1] = (byte)(count - (entries - 1) * 255);
                }
                else
                {
                    payload[i * 3 + 1] = 0xFF;
                }
                // payload[i * 3 + 2] stays 0.
            }
            // SetPayload throws InvalidOperationException for a non-array
            // record, and leaves the record untouched when the bytes are
            // already identical.
            record.SetPayload(payload);
        }

        /// Smallest plausible size for the 0x062c customization
        /// bitfield. Borderlands 2 defines 1,120 customizations and
        /// the Pre-Sequel 905 (GameInfo data), so a real bitfield
        /// needs at least ~114 bytes even sized exactly to the
        /// count; the Borderlands 2 record in the wild is 1,001
        /// bytes. A much smaller array at 0x062c is not the bitfield
        /// this editor knows and is left alone.
        public const int MinCustomizationBitfieldBytes = 100;

        /// <summary>
        /// True when the profile carries the customizations (heads &
        /// skins) unlock record 0x062c as an array of plausible
        /// bitfield size. When it is absent (or implausibly small)
        /// the editor never invents it — same rule as every other
        /// profile record.
        /// </summary>
        public bool HasCustomizationRecord
        {
            get
            {
                var record = this.GetRecord(CustomizationsPropertyId);
                if (record == null || record.Kind != ProfileRecordKind.Array)
                {
                    return false;
                }
                byte[] payload = record.Payload;
                return payload != null &&
                       payload.Length >= MinCustomizationBitfieldBytes;
            }
        }

        /// <summary>
        /// True when every byte of the 0x062c unlock bitfield is 0xFF,
        /// i.e. every head and skin the bitfield covers is unlocked.
        /// False when the record is missing.
        /// </summary>
        public bool AreAllCustomizationsUnlocked
        {
            get
            {
                var record = this.GetRecord(CustomizationsPropertyId);
                if (record == null || record.Kind != ProfileRecordKind.Array)
                {
                    return false;
                }
                byte[] payload = record.Payload;
                if (payload == null || payload.Length == 0)
                {
                    return false;
                }
                for (int i = 0; i < payload.Length; i++)
                {
                    if (payload[i] != 0xFF)
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        /// <summary>
        /// Unlocks every head and skin by filling the 0x062c bitfield
        /// with 0xFF, keeping the record's exact length. Returns false
        /// (and changes nothing) when the record is missing, is not an
        /// array record, or is implausibly small for a customization
        /// bitfield (see MinCustomizationBitfieldBytes) — the record
        /// is never created.
        /// Which bit is which customization is unknown (both reference
        /// profiles are all-0xFF), so this is unlock-all only; there is
        /// deliberately no per-DLC variant.
        /// </summary>
        public bool TryUnlockAllCustomizations()
        {
            var record = this.GetRecord(CustomizationsPropertyId);
            if (record == null || record.Kind != ProfileRecordKind.Array)
            {
                return false;
            }
            byte[] payload = record.Payload;
            if (payload == null ||
                payload.Length < MinCustomizationBitfieldBytes)
            {
                return false;
            }
            for (int i = 0; i < payload.Length; i++)
            {
                payload[i] = 0xFF;
            }
            // SetPayload leaves the record untouched when the bytes are
            // already identical, so unlocking an already-unlocked
            // profile writes nothing.
            record.SetPayload(payload);
            return true;
        }
    }
}
