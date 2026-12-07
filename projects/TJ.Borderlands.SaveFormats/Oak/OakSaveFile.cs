/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.Collections.Generic;

namespace TJ.Borderlands.SaveFormats
{
    public enum OakGame
    {
        Borderlands3,
        Wonderlands,
        Unknown,
    }

    /// <summary>
    /// A Borderlands 3 / Wonderlands save (GVAS container).
    ///
    /// Layout: GVAS header (magic, versions, engine branch,
    /// custom-version table, save class name — preserved
    /// verbatim), then a u32 payload length and the payload: a
    /// protobuf body under chained 32-byte XOR (separate constant
    /// pairs for character and profile saves). There is no
    /// checksum or compression in the container. The payload is
    /// held as a raw-preserving field tree; untouched saves
    /// serialize to the original file bytes.
    /// </summary>
    public sealed class OakSaveFile
    {
        private static readonly byte[] _PrefixChar = Hex(
            "713436b35663255feae28373f498b8182ee5422e50a20f498724e6659af07cd7");
        private static readonly byte[] _XorChar = Hex(
            "7c076983317e0c825f2e367f76b4a271382b6e87390502c6cdd8b1cca133f9b6");
        private static readonly byte[] _PrefixProf = Hex(
            "d804b9085c4e2bc0619f7c8d5d340056e77b4ec0a4d6a7011415a9931f272c8f");
        private static readonly byte[] _XorProf = Hex(
            "e8dc3a66f7ef85e0bd4aa9735799308c946359a8c9aed9587d51b01ebed07743");

        private byte[] _OriginalFileBytes;
        private byte[] _OriginalPlaintext;
        private byte[] _TrailingBytes;

        public int SaveGameVersion { get; private set; }
        public int PackageFileVersion { get; private set; }
        public string EngineBranch { get; private set; }
        public string SaveClassName { get; private set; }
        public OakGame Game { get; private set; }
        public bool IsProfile { get; private set; }
        public bool IsHeaderOnly { get; private set; }
        public ProtoMessage Payload { get; private set; }

        private byte[] _HeaderBytes;

        private OakSaveFile()
        {
        }

        private static byte[] Hex(string hex)
        {
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            }
            return bytes;
        }

        private static byte[] Decrypt(byte[] data, byte[] prefix, byte[] xorm)
        {
            var result = (byte[])data.Clone();
            for (int i = result.Length - 1; i >= 0; i--)
            {
                result[i] ^= (byte)((i < 32 ? prefix[i] : result[i - 32]) ^ xorm[i % 32]);
            }
            return result;
        }

        private static byte[] Encrypt(byte[] data, byte[] prefix, byte[] xorm)
        {
            var result = (byte[])data.Clone();
            for (int i = 0; i < result.Length; i++)
            {
                result[i] ^= (byte)((i < 32 ? prefix[i] : result[i - 32]) ^ xorm[i % 32]);
            }
            return result;
        }

        public static bool IsOakSave(byte[] data)
        {
            return data != null && data.Length >= 4 &&
                   data[0] == (byte)'G' && data[1] == (byte)'V' &&
                   data[2] == (byte)'A' && data[3] == (byte)'S';
        }

        public static OakSaveFile Deserialize(byte[] fileBytes)
        {
            if (fileBytes == null)
            {
                throw new ArgumentNullException(nameof(fileBytes));
            }
            if (IsOakSave(fileBytes) == false)
            {
                throw new SaveFormatException("not a GVAS save (bad magic)");
            }
            var reader = new ByteReader(fileBytes);
            reader.Position = 4;
            int saveGameVersion = reader.ReadS32(Endian.Little);
            int packageFileVersion = reader.ReadS32(Endian.Little);
            reader.ReadU16(Endian.Little);
            reader.ReadU16(Endian.Little);
            reader.ReadU16(Endian.Little);
            reader.ReadU32(Endian.Little); // changelist, preserved via header bytes
            string branch = reader.ReadFString();
            reader.ReadS32(Endian.Little); // custom version format
            int customVersionCount = reader.ReadS32(Endian.Little);
            if (customVersionCount < 0 || customVersionCount > 4096)
            {
                throw new SaveCorruptionException(
                    "custom version count " + customVersionCount + " is implausible");
            }
            reader.ReadBytes(customVersionCount * 20);
            string className = reader.ReadFString();
            int headerEnd = reader.Position;

            var save = new OakSaveFile
            {
                SaveGameVersion = saveGameVersion,
                PackageFileVersion = packageFileVersion,
                EngineBranch = branch,
                SaveClassName = className,
                _OriginalFileBytes = (byte[])fileBytes.Clone(),
            };
            save._HeaderBytes = new byte[headerEnd];
            Array.Copy(fileBytes, 0, save._HeaderBytes, 0, headerEnd);
            save.IsProfile = className != null &&
                             className.IndexOf("Profile", StringComparison.Ordinal) >= 0;
            save.Game = DetectGame(branch, className);
            save.IsHeaderOnly = headerEnd >= fileBytes.Length;
            if (save.IsHeaderOnly == true)
            {
                save.Payload = new ProtoMessage();
                save._OriginalPlaintext = new byte[0];
                save._TrailingBytes = new byte[0];
                return save;
            }

            uint payloadLength = reader.ReadU32(Endian.Little);
            if (payloadLength > (uint)reader.Remaining)
            {
                throw new SaveCorruptionException(
                    "payload length " + payloadLength + " exceeds the file");
            }
            var cipher = reader.ReadBytes((int)payloadLength);
            save._TrailingBytes = reader.ReadRemaining();
            var prefix = save.IsProfile == true ? _PrefixProf : _PrefixChar;
            var xorm = save.IsProfile == true ? _XorProf : _XorChar;
            var plaintext = Decrypt(cipher, prefix, xorm);
            save.Payload = ProtoMessage.Parse(plaintext);
            save._OriginalPlaintext = plaintext;
            return save;
        }

        private static OakGame DetectGame(string branch, string className)
        {
            if (className == "OakSaveGame" || className == "BP_DefaultOakProfile_C")
            {
                return OakGame.Borderlands3;
            }
            if (className == "BPSaveGame_Default_C" || className == "OakProfile")
            {
                return OakGame.Wonderlands;
            }
            if (branch != null && branch.StartsWith("DAFFODIL", StringComparison.Ordinal) == true)
            {
                return OakGame.Wonderlands;
            }
            if (branch != null && branch.StartsWith("OAK", StringComparison.Ordinal) == true)
            {
                return OakGame.Borderlands3;
            }
            return OakGame.Unknown;
        }

        public byte[] Serialize()
        {
            if (this.IsHeaderOnly == true)
            {
                return (byte[])this._OriginalFileBytes.Clone();
            }
            var plaintext = this.Payload.Serialize();
            if (this._OriginalFileBytes != null &&
                ByteArrayExtensions.BytesEqual(plaintext, this._OriginalPlaintext) == true)
            {
                return (byte[])this._OriginalFileBytes.Clone();
            }
            var prefix = this.IsProfile == true ? _PrefixProf : _PrefixChar;
            var xorm = this.IsProfile == true ? _XorProf : _XorChar;
            var cipher = Encrypt(plaintext, prefix, xorm);
            var writer = new ByteWriter();
            writer.WriteBytes(this._HeaderBytes);
            writer.WriteU32((uint)cipher.Length, Endian.Little);
            writer.WriteBytes(cipher);
            if (this._TrailingBytes != null)
            {
                writer.WriteBytes(this._TrailingBytes);
            }
            return writer.ToArray();
        }

        public static void VerifySerialized(byte[] fileBytes)
        {
            Deserialize(fileBytes);
        }

        // ---- Typed accessors (field numbers are format facts) ----

        public int SaveGameId
        {
            get { return this.Payload.GetInt32(1, 0); }
            set { this.Payload.SetInt32(1, value); }
        }

        public int ExperiencePoints
        {
            get { return this.Payload.GetInt32(7, 0); }
            set { this.Payload.SetInt32(7, value); }
        }

        public int ItemCount
        {
            get { return this.Payload.GetFields(10).Count; }
        }

        /// <summary>
        /// Category quantities (currencies/keys) live in repeated
        /// field 9 entries {1: category hash, 2: quantity} on
        /// character saves and field 136 on profiles. An absent
        /// entry means quantity 0.
        /// </summary>
        public int GetCategoryQuantity(uint categoryHash)
        {
            int fieldNumber = this.IsProfile == true ? 136 : 9;
            foreach (var field in this.Payload.GetFields(fieldNumber))
            {
                var entry = field.GetMessage();
                if (entry != null && (uint)entry.GetVarint(1, -1) == categoryHash)
                {
                    return entry.GetInt32(2, 0);
                }
            }
            return 0;
        }

        public void SetCategoryQuantity(uint categoryHash, int quantity)
        {
            int fieldNumber = this.IsProfile == true ? 136 : 9;
            foreach (var field in this.Payload.GetFields(fieldNumber))
            {
                var entry = field.GetMessage();
                if (entry != null && (uint)entry.GetVarint(1, -1) == categoryHash)
                {
                    entry.SetInt32(2, quantity);
                    field.SetMessage(entry);
                    return;
                }
            }
            var newEntry = new ProtoMessage();
            newEntry.SetVarint(1, categoryHash);
            newEntry.SetInt32(2, quantity);
            this.Payload.Fields.Add(ProtoField.CreateMessage(fieldNumber, newEntry));
        }
    }
}
