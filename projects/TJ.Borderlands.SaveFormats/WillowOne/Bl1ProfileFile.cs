// Borderlands 1 profile.bin handling (TJRitz fork, BL1 phase 1).
//
// Structure (fingerprinted Dec 2): 20-byte SHA1 prefix over the
// payload; payload = 23-byte header + tagged setting records
// [id u8][type tag][varint values]. Golden Keys (Enhanced only)
// live in int record 0x87 — pinned by Terry's Dec 2 delta
// experiment (fresh profile reads 56 after SHIFT redemptions
// and chest spends; the 2024 candidates 0x81/0x88/0x92 were
// refuted). The editor edits that one varint surgically and
// recomputes the SHA1; every other byte is preserved. If the
// record is absent (keys never redeemed), the profile is
// read-only for keys — the editor never synthesizes records.

using System;
using System.Security.Cryptography;

namespace TJ.Borderlands.SaveFormats.WillowOne
{
    public sealed class Bl1ProfileFile
    {
        public const byte GoldenKeysRecordId = 0x87;

        private byte[] _Payload;
        private byte[] _OriginalBytes;
        private int _KeysValueOffset = -1;
        private int _KeysValueLength;
        private int? _GoldenKeys;

        public bool IsEnhanced { get; private set; }
        public bool Sha1Valid { get; private set; }

        public int? GoldenKeys
        {
            get { return this._GoldenKeys; }
        }

        public static bool IsBl1Profile(byte[] data)
        {
            if (data == null || data.Length < 43)
            {
                return false;
            }

            // Header shape shared by both editions:
            // 00 00 <u16be> 06 00 00 00 <count> 01 00 00 00 02 70 00 04...
            var payload = new byte[data.Length - 20];
            Array.Copy(data, 20, payload, 0, payload.Length);
            return payload[0] == 0x00 && payload[1] == 0x00 &&
                   payload[4] == 0x06 && payload[9] == 0x01 &&
                   payload[13] == 0x02 && payload[14] == 0x70;
        }

        public static Bl1ProfileFile Parse(byte[] data)
        {
            if (IsBl1Profile(data) == false)
            {
                throw new SaveFormatException("not a Borderlands 1 profile.bin");
            }

            var profile = new Bl1ProfileFile();
            profile._OriginalBytes = (byte[])data.Clone();
            profile._Payload = new byte[data.Length - 20];
            Array.Copy(data, 20, profile._Payload, 0, profile._Payload.Length);

            using (var sha1 = SHA1.Create())
            {
                var hash = sha1.ComputeHash(profile._Payload);
                profile.Sha1Valid = true;
                for (var i = 0; i < 20; i++)
                {
                    if (hash[i] != data[i])
                    {
                        profile.Sha1Valid = false;
                        break;
                    }
                }
            }

            // Record-count byte: 29 original, 63 Enhanced.
            profile.IsEnhanced = profile._Payload[8] > 0x1D;

            profile.LocateGoldenKeysRecord();
            return profile;
        }

        private void LocateGoldenKeysRecord()
        {
            var payload = this._Payload;
            var found = -1;
            var foundLength = 0;
            var foundValue = 0;
            var matches = 0;

            for (var i = 23; i + 3 < payload.Length; i++)
            {
                if (payload[i] != GoldenKeysRecordId ||
                    payload[i + 1] != 0x69 ||
                    payload[i + 2] != 0x01)
                {
                    continue;
                }

                int value, valueLength;
                if (TryReadVarint(payload, i + 3, out value, out valueLength) == false)
                {
                    continue;
                }

                int second, secondLength;
                if (TryReadVarint(payload, i + 3 + valueLength, out second, out secondLength) == false)
                {
                    continue;
                }

                // Plausibility: the byte after the record starts
                // the next record (ids run 0x65-0xA1) or ends the
                // payload.
                var next = i + 3 + valueLength + secondLength;
                if (next < payload.Length && (payload[next] < 0x60 || payload[next] > 0xB0))
                {
                    continue;
                }

                matches++;
                found = i + 3;
                foundLength = valueLength;
                foundValue = value;
            }

            if (matches == 1)
            {
                this._KeysValueOffset = found;
                this._KeysValueLength = foundLength;
                this._GoldenKeys = foundValue;
            }
        }

        /// <summary>
        /// Serializes the untouched profile back to its original
        /// file bytes (edits go through WithGoldenKeys, which
        /// returns new bytes directly).
        /// </summary>
        public byte[] Serialize()
        {
            return (byte[])this._OriginalBytes.Clone();
        }

        // Returns the full file bytes with the keys value
        // replaced and the SHA1 recomputed. Throws when the
        // record is absent — the caller must not invent one.
        public byte[] WithGoldenKeys(int value)
        {
            if (this._KeysValueOffset < 0)
            {
                throw new SaveFormatException(
                    "this profile has no Golden Keys record yet (redeem a SHIFT code in-game first)");
            }

            if (value < 0)
            {
                throw new SaveFormatException("Golden Keys cannot be negative");
            }

            var encoded = EncodeVarint(value);
            var payload = new byte[this._Payload.Length - this._KeysValueLength + encoded.Length];
            Array.Copy(this._Payload, 0, payload, 0, this._KeysValueOffset);
            Array.Copy(encoded, 0, payload, this._KeysValueOffset, encoded.Length);
            Array.Copy(
                this._Payload,
                this._KeysValueOffset + this._KeysValueLength,
                payload,
                this._KeysValueOffset + encoded.Length,
                this._Payload.Length - this._KeysValueOffset - this._KeysValueLength);

            byte[] hash;
            using (var sha1 = SHA1.Create())
            {
                hash = sha1.ComputeHash(payload);
            }

            var result = new byte[20 + payload.Length];
            Array.Copy(hash, 0, result, 0, 20);
            Array.Copy(payload, 0, result, 20, payload.Length);
            return result;
        }

        private static bool TryReadVarint(byte[] data, int offset, out int value, out int length)
        {
            value = 0;
            length = 0;
            var shift = 0;
            for (var i = offset; i < data.Length && length < 5; i++)
            {
                var b = data[i];
                value |= (b & 0x7F) << shift;
                shift += 7;
                length++;
                if ((b & 0x80) == 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static byte[] EncodeVarint(int value)
        {
            var bytes = new System.Collections.Generic.List<byte>();
            var remaining = value;
            do
            {
                var b = (byte)(remaining & 0x7F);
                remaining >>= 7;
                if (remaining > 0)
                {
                    b |= 0x80;
                }

                bytes.Add(b);
            }
            while (remaining > 0);

            return bytes.ToArray();
        }
    }
}
