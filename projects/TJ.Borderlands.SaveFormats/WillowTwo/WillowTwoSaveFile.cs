/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.Collections.Generic;
using System.IO;

namespace TJ.Borderlands.SaveFormats
{
    public enum WillowTwoGame
    {
        Borderlands2,
        PreSequel,
        DragonKeepStandalone,
    }

    /// <summary>
    /// A Borderlands 2 / Pre-Sequel character save.
    ///
    /// Layers, outside in: outer wrapper (SHA-1 + compressed body,
    /// see WillowTwoContainer) → inner stream ([BE u32 size]
    /// [magic WSG/PSG][u32 version=2][u32 CRC-32 of plaintext]
    /// [s32 plaintext length][Huffman blob]) → protobuf payload
    /// held as a raw-preserving field tree.
    ///
    /// Untouched saves serialize back to the exact original file
    /// bytes: the payload tree preserves every field's wire
    /// encoding, and when the serialized payload still equals the
    /// parsed plaintext the original compressed layers are
    /// re-emitted verbatim. Edited saves re-encode through the
    /// same layers (Huffman + compression + SHA-1 recomputed).
    /// </summary>
    public sealed class WillowTwoSaveFile
    {
        private byte[] _OriginalFileBytes;
        private byte[] _OriginalPlaintext;

        public WillowTwoPlatform Platform { get; private set; }
        public WillowTwoGame Game { get; private set; }
        public string Magic { get; private set; }
        public uint Version { get; private set; }
        public ProtoMessage Payload { get; private set; }

        private WillowTwoSaveFile()
        {
        }

        public Endian Endian
        {
            get { return WillowTwoContainer.GetEndian(this.Platform); }
        }

        public WillowTwoCompression Compression
        {
            get { return WillowTwoContainer.GetCompression(this.Platform); }
        }

        public static WillowTwoSaveFile Deserialize(byte[] fileBytes)
        {
            return Deserialize(fileBytes, null, false, false);
        }

        public static WillowTwoSaveFile Deserialize(
            byte[] fileBytes, WillowTwoPlatform? platform,
            bool ignoreSha1Mismatch, bool ignoreCrc32Mismatch)
        {
            if (fileBytes == null)
            {
                throw new ArgumentNullException(nameof(fileBytes));
            }
            if (fileBytes.Length >= 4 &&
                fileBytes[0] == (byte)'C' && fileBytes[1] == (byte)'O' &&
                fileBytes[2] == (byte)'N' && fileBytes[3] == (byte)' ')
            {
                throw new SaveFormatException(
                    "This is an Xbox 360 container file (a CON file), not the " +
                    "save itself. Extract the save from the container first.");
            }

            if (platform.HasValue == true)
            {
                return DeserializeAs(fileBytes, platform.Value, ignoreSha1Mismatch, ignoreCrc32Mismatch);
            }

            // Auto-detect: a platform only counts when the full
            // strict parse succeeds under it.
            var candidates = new[]
            {
                WillowTwoPlatform.PC,
                WillowTwoPlatform.Xbox360,
                WillowTwoPlatform.Switch,
                WillowTwoPlatform.PlayStation3,
                WillowTwoPlatform.PlayStationVita,
                WillowTwoPlatform.Shield,
            };
            Exception firstFailure = null;
            foreach (var candidate in candidates)
            {
                try
                {
                    return DeserializeAs(fileBytes, candidate, ignoreSha1Mismatch, ignoreCrc32Mismatch);
                }
                catch (Exception ex)
                {
                    if (firstFailure == null)
                    {
                        firstFailure = ex;
                    }
                }
            }
            throw firstFailure;
        }

        private static WillowTwoSaveFile DeserializeAs(
            byte[] fileBytes, WillowTwoPlatform platform,
            bool ignoreSha1Mismatch, bool ignoreCrc32Mismatch)
        {
            var compression = WillowTwoContainer.GetCompression(platform);
            var endian = WillowTwoContainer.GetEndian(platform);
            var inner = WillowTwoContainer.Unwrap(fileBytes, compression, ignoreSha1Mismatch);

            var reader = new ByteReader(inner);
            uint innerSize = compression == WillowTwoCompression.None
                ? (uint)inner.Length
                : reader.ReadU32(Endian.Big);
            if (innerSize > inner.Length)
            {
                throw new SaveCorruptionException(
                    "inner stream size " + innerSize + " exceeds the decompressed data");
            }
            string magic = reader.ReadAscii(3);
            if (magic != "WSG" && magic != "PSG")
            {
                throw new SaveCorruptionException("invalid magic");
            }
            uint version = reader.ReadU32(endian);
            if (version != 2)
            {
                throw new SaveCorruptionException(
                    "invalid or unsupported version " + version);
            }
            uint storedCrc = reader.ReadU32(endian);
            int plaintextLength = reader.ReadS32(endian);
            if (plaintextLength < 0)
            {
                throw new SaveCorruptionException("negative plaintext length");
            }
            int blobLength = (int)innerSize - 3 - 4 - 4 - 4;
            if (blobLength < 0 || reader.Position + blobLength > inner.Length)
            {
                throw new SaveCorruptionException("huffman blob runs past the inner stream");
            }
            var blob = reader.ReadBytes(blobLength);
            var plaintext = HuffmanCodec.Decode(blob, plaintextLength);
            if (ignoreCrc32Mismatch == false && Crc32.Hash(plaintext) != storedCrc)
            {
                throw new SaveCorruptionException("invalid CRC32 hash");
            }
            var payload = ProtoMessage.Parse(plaintext);

            var save = new WillowTwoSaveFile
            {
                Platform = platform,
                Magic = magic,
                Version = version,
                Payload = payload,
                _OriginalFileBytes = (byte[])fileBytes.Clone(),
                _OriginalPlaintext = plaintext,
            };
            save.Game = DetectGame(magic, payload);
            return save;
        }

        private static WillowTwoGame DetectGame(string magic, ProtoMessage payload)
        {
            if (magic == "PSG")
            {
                return WillowTwoGame.DragonKeepStandalone;
            }
            string playerClass = payload.GetString(1, string.Empty);
            if (IsPreSequelClass(playerClass) == true)
            {
                return WillowTwoGame.PreSequel;
            }
            return WillowTwoGame.Borderlands2;
        }

        private static bool IsPreSequelClass(string playerClass)
        {
            if (string.IsNullOrEmpty(playerClass) == true)
            {
                return false;
            }
            string[] tokens =
            {
                "CharClass_Enforcer",
                "CharClass_Gladiator",
                "CharClass_Lawbringer",
                "CharClass_Doppelganger",
                "CharClass_Baroness",
                "CharClass_FragTrap",
            };
            foreach (var token in tokens)
            {
                if (playerClass.IndexOf(token, StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Serializes the save. When the payload still serializes
        /// to the exact plaintext that was parsed, the original
        /// file bytes are returned verbatim (byte-identical
        /// round-trip). Otherwise every layer is re-encoded.
        /// </summary>
        public byte[] Serialize()
        {
            var plaintext = this.Payload.Serialize();
            if (this._OriginalFileBytes != null &&
                ByteArrayExtensions.BytesEqual(plaintext, this._OriginalPlaintext) == true)
            {
                return (byte[])this._OriginalFileBytes.Clone();
            }
            return this.SerializeReencoded(plaintext);
        }

        /// <summary>
        /// Always re-encodes every layer (Huffman, compression,
        /// SHA-1), even when nothing changed. Used by the Gate-1
        /// harness to measure re-encode identity separately from
        /// preservation identity.
        /// </summary>
        public byte[] SerializeReencoded()
        {
            return this.SerializeReencoded(this.Payload.Serialize());
        }

        private byte[] SerializeReencoded(byte[] plaintext)
        {
            var blob = HuffmanCodec.Encode(plaintext);
            var innerWriter = new ByteWriter();
            if (this.Compression != WillowTwoCompression.None)
            {
                innerWriter.WriteU32(0, Endian.Big); // size placeholder
            }
            innerWriter.WriteAscii(this.Magic);
            innerWriter.WriteU32(this.Version, this.Endian);
            innerWriter.WriteU32(Crc32.Hash(plaintext), this.Endian);
            innerWriter.WriteS32(plaintext.Length, this.Endian);
            innerWriter.WriteBytes(blob);
            var inner = innerWriter.ToArray();
            if (this.Compression != WillowTwoCompression.None)
            {
                uint innerSize = (uint)(inner.Length - 4);
                inner[0] = (byte)((innerSize >> 24) & 0xFF);
                inner[1] = (byte)((innerSize >> 16) & 0xFF);
                inner[2] = (byte)((innerSize >> 8) & 0xFF);
                inner[3] = (byte)(innerSize & 0xFF);
            }
            return WillowTwoContainer.Wrap(inner, this.Compression);
        }

        /// <summary>
        /// Creates a fresh save object for the given platform/game
        /// with an empty payload (new-save construction builds the
        /// payload through the typed accessors).
        /// </summary>
        public static WillowTwoSaveFile CreateNew(WillowTwoPlatform platform, WillowTwoGame game)
        {
            return new WillowTwoSaveFile
            {
                Platform = platform,
                Game = game,
                Magic = game == WillowTwoGame.DragonKeepStandalone ? "PSG" : "WSG",
                Version = 2,
                Payload = new ProtoMessage(),
                _OriginalFileBytes = null,
                _OriginalPlaintext = null,
            };
        }

        /// <summary>
        /// Strict self-check of serialized bytes: full unwrap,
        /// inner parse, CRC-32, Huffman decode and protobuf parse.
        /// Throws SaveCorruptionException on any failure.
        /// </summary>
        public static void VerifySerialized(byte[] fileBytes, WillowTwoPlatform platform)
        {
            DeserializeAs(fileBytes, platform, false, false);
        }

        public static void VerifySerialized(byte[] fileBytes)
        {
            Deserialize(fileBytes, null, false, false);
        }

        // ---- Typed accessors over the payload field tree ----
        // Field numbers are format facts (spec §BL2/TPS schema).

        public string PlayerClass
        {
            get { return this.Payload.GetString(1, null); }
            set { this.Payload.SetString(1, value); }
        }

        public int ExpLevel
        {
            get { return this.Payload.GetInt32(2, 0); }
            set { this.Payload.SetInt32(2, value); }
        }

        public int ExpPoints
        {
            get { return this.Payload.GetInt32(3, 0); }
            set { this.Payload.SetInt32(3, value); }
        }

        public int GeneralSkillPoints
        {
            get { return this.Payload.GetInt32(4, 0); }
            set { this.Payload.SetInt32(4, value); }
        }

        public int SpecialistSkillPoints
        {
            get { return this.Payload.GetInt32(5, 0); }
            set { this.Payload.SetInt32(5, value); }
        }

        public List<ulong> CurrencyOnHand
        {
            get { return this.Payload.GetPackedVarints(6); }
            set { this.Payload.SetPackedVarints(6, value); }
        }

        public int PlaythroughsCompleted
        {
            get { return this.Payload.GetInt32(7, 0); }
            set { this.Payload.SetInt32(7, value); }
        }

        public int SaveGameId
        {
            get { return this.Payload.GetInt32(20, 0); }
            set { this.Payload.SetInt32(20, value); }
        }

        public int TotalPlayTime
        {
            get { return this.Payload.GetInt32(25, 0); }
            set { this.Payload.SetInt32(25, value); }
        }

        public string LastSavedDate
        {
            get { return this.Payload.GetString(26, null); }
            set { this.Payload.SetString(26, value); }
        }

        public List<ulong> BlackMarketUpgrades
        {
            get { return this.Payload.GetPackedVarints(36); }
            set { this.Payload.SetPackedVarints(36, value); }
        }

        public int MaxBankSlots
        {
            get { return this.Payload.GetInt32(56, 0); }
            set { this.Payload.SetInt32(56, value); }
        }
    }
}
