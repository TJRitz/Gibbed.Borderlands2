/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Borderlands 4 (Oak2) save container, written from the format
 * facts proven against real Borderlands 4 saves: AES-256-ECB
 * over zlib (level 6) YAML plus a 4-byte little-endian
 * uncompressed-length trailer, PKCS7 padded. The AES key is a
 * fixed 32-byte base key with the account id XORed into it —
 * a SteamID64 little-endian in the first 8 bytes, or an Epic
 * 32-character hex account id as UTF-16LE text across the
 * first 32 bytes. Re-encrypting decrypted YAML with that
 * writer reproduces real saves byte-identically; decrypting
 * additionally tolerates the 8-byte adler+length trailer and
 * the no-trailer shape other tools write, so a save another
 * editor touched still opens here.
 *
 * The YAML text is preserved verbatim: this class never
 * parses, reorders or reformats it. An untouched save
 * serializes to its original file bytes exactly; only an
 * edited YAML is re-encrypted. No editor UI is wired to this
 * yet — this is the engine foundation the Borderlands 4
 * screens will sit on.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>
    /// Which Borderlands 4 file a YAML payload is, from its
    /// top-level keys. Characters carry a state block;
    /// profiles carry preference/domain blocks instead. Both
    /// carry save_game_header, so that key alone decides
    /// nothing.
    /// </summary>
    public enum Oak2SaveKind
    {
        Unknown,
        Character,
        Profile,
    }

    /// <summary>
    /// A Borderlands 4 character or profile save: the YAML
    /// payload plus the account key that decrypts it. See the
    /// file header for the container layout.
    /// </summary>
    public sealed class Oak2SaveFile
    {
        // The fixed base key every Borderlands 4 save starts
        // from before the account id is XORed in. A format
        // constant, the same on every copy of the game.
        private static readonly byte[] _BaseKey = Hex(
            "35ec3377f35db0eabe6b83115403ebfb" +
            "2725642ed54906290578bd60ba4aa787");

        // A decrypted payload larger than this is not a save;
        // the cap stops a corrupt or wrong-key file from
        // inflating without bound.
        private const int MaxYamlBytes = 256 * 1024 * 1024;

        private readonly byte[] _Key;
        private byte[] _OriginalFileBytes;
        private byte[] _OriginalYamlBytes;
        private byte[] _YamlBytes;

        private Oak2SaveFile(byte[] key, byte[] yamlBytes, byte[] originalFileBytes)
        {
            this._Key = key;
            this._YamlBytes = yamlBytes;
            this._OriginalYamlBytes = yamlBytes;
            this._OriginalFileBytes = originalFileBytes;
        }

        /// <summary>
        /// True when the YAML differs from what was opened (or
        /// created), so Serialize re-encrypts instead of
        /// returning the original file bytes.
        /// </summary>
        public bool IsEdited
        {
            get { return BytesEqual(this._YamlBytes, this._OriginalYamlBytes) == false; }
        }

        /// <summary>Character, Profile or Unknown, from the YAML's top-level keys.</summary>
        public Oak2SaveKind Kind
        {
            get { return DetectKind(this.YamlText); }
        }

        public bool IsProfile
        {
            get { return this.Kind == Oak2SaveKind.Profile; }
        }

        public bool IsCharacter
        {
            get { return this.Kind == Oak2SaveKind.Character; }
        }

        /// <summary>
        /// The YAML exactly as stored, decoded as UTF-8.
        /// Setting it replaces the payload verbatim — no
        /// newline, spacing or key-order cleanup — and marks
        /// the save edited unless the text matches the
        /// original again.
        /// </summary>
        public string YamlText
        {
            get { return Encoding.UTF8.GetString(this._YamlBytes); }
            set
            {
                if (value == null)
                {
                    throw new ArgumentNullException(nameof(value));
                }
                this._YamlBytes = new UTF8Encoding(false).GetBytes(value);
            }
        }

        /// <summary>The YAML payload bytes, verbatim (a copy).</summary>
        public byte[] YamlBytes
        {
            get { return (byte[])this._YamlBytes.Clone(); }
        }

        /// <summary>Replaces the YAML payload bytes verbatim.</summary>
        public void SetYamlBytes(byte[] yamlBytes)
        {
            if (yamlBytes == null)
            {
                throw new ArgumentNullException(nameof(yamlBytes));
            }
            this._YamlBytes = (byte[])yamlBytes.Clone();
        }

        // ---- Key derivation ----

        /// <summary>
        /// The save key for a Steam account: the base key with
        /// the SteamID64 XORed little-endian into its first
        /// 8 bytes.
        /// </summary>
        public static byte[] DeriveSteamKey(ulong steamId64)
        {
            var key = (byte[])_BaseKey.Clone();
            for (int i = 0; i < 8; i++)
            {
                key[i] ^= (byte)((steamId64 >> (i * 8)) & 0xFF);
            }
            return key;
        }

        /// <summary>
        /// The save key for an Epic account: the base key with
        /// the 32-character hex account id, as UTF-16LE text,
        /// XORed across its first 32 bytes. Dashes, spaces, a
        /// 0x prefix and upper case are normalized away first,
        /// the same normalization the other Borderlands 4
        /// editors use, so the id as copied from Epic works.
        /// </summary>
        public static byte[] DeriveEpicKey(string epicIdHex32)
        {
            var normalized = NormalizeEpicId(epicIdHex32);
            var key = (byte[])_BaseKey.Clone();
            var text = Encoding.Unicode.GetBytes(normalized);
            for (int i = 0; i < key.Length && i < text.Length; i++)
            {
                key[i] ^= text[i];
            }
            return key;
        }

        private static string NormalizeEpicId(string epicId)
        {
            if (string.IsNullOrEmpty(epicId) == true)
            {
                throw new ArgumentException(
                    "An Epic account id is needed to open a Borderlands 4 save.",
                    nameof(epicId));
            }
            var compact = epicId.Trim()
                .Replace("-", string.Empty)
                .Replace(" ", string.Empty)
                .ToLowerInvariant();
            if (compact.StartsWith("0x", StringComparison.Ordinal) == true)
            {
                compact = compact.Substring(2);
            }
            if (compact.Length != 32)
            {
                throw new ArgumentException(
                    "That Epic account id is not 32 hex characters, so it cannot open a Borderlands 4 save.",
                    nameof(epicId));
            }
            foreach (var c in compact)
            {
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
                if (hex == false)
                {
                    throw new ArgumentException(
                        "That Epic account id has characters that are not hex, so it cannot open a Borderlands 4 save.",
                        nameof(epicId));
                }
            }
            return compact;
        }

        // ---- Open / create ----

        /// <summary>
        /// Opens a Borderlands 4 save with its Steam account
        /// id. A wrong id or a corrupt file fails plainly —
        /// nothing is guessed at and no partial YAML comes
        /// back.
        /// </summary>
        public static Oak2SaveFile Deserialize(byte[] fileBytes, ulong steamId64)
        {
            return DeserializeWithKey(fileBytes, DeriveSteamKey(steamId64));
        }

        /// <summary>Opens a Borderlands 4 save with its Epic account id.</summary>
        public static Oak2SaveFile DeserializeEpic(byte[] fileBytes, string epicIdHex32)
        {
            return DeserializeWithKey(fileBytes, DeriveEpicKey(epicIdHex32));
        }

        /// <summary>
        /// A new Borderlands 4 save around YAML text, keyed to
        /// a Steam account. Serialize encrypts it with the
        /// game's own writer shape.
        /// </summary>
        public static Oak2SaveFile CreateFromYaml(string yamlText, ulong steamId64)
        {
            if (yamlText == null)
            {
                throw new ArgumentNullException(nameof(yamlText));
            }
            return new Oak2SaveFile(
                DeriveSteamKey(steamId64),
                new UTF8Encoding(false).GetBytes(yamlText),
                null);
        }

        /// <summary>A new Borderlands 4 save around YAML text, keyed to an Epic account.</summary>
        public static Oak2SaveFile CreateFromYamlEpic(string yamlText, string epicIdHex32)
        {
            if (yamlText == null)
            {
                throw new ArgumentNullException(nameof(yamlText));
            }
            return new Oak2SaveFile(
                DeriveEpicKey(epicIdHex32),
                new UTF8Encoding(false).GetBytes(yamlText),
                null);
        }

        private static Oak2SaveFile DeserializeWithKey(byte[] fileBytes, byte[] key)
        {
            if (fileBytes == null)
            {
                throw new ArgumentNullException(nameof(fileBytes));
            }
            if (fileBytes.Length == 0 || fileBytes.Length % 16 != 0)
            {
                throw new SaveCorruptionException(
                    "This file is not a Borderlands 4 save I recognize — " +
                    "its size does not fit the game's save container.");
            }

            byte[] plain;
            try
            {
                plain = AesEcb(fileBytes, key, decrypt: true);
            }
            catch (CryptographicException ex)
            {
                throw new SaveCorruptionException(
                    "This Borderlands 4 save could not be decrypted. " +
                    "Check the account id belongs to the account that made the save.",
                    ex);
            }
            plain = Pkcs7UnpadLenient(plain);

            var yamlBytes = InflatePayload(plain);
            if (yamlBytes == null || LooksLikeYaml(yamlBytes) == false)
            {
                throw new SaveCorruptionException(
                    "This Borderlands 4 save could not be decrypted with that account id. " +
                    "A Steam save needs its SteamID64 and an Epic save needs its Epic account id — " +
                    "try the other store's id, or check the file is not corrupt.");
            }

            return new Oak2SaveFile(
                key, yamlBytes, (byte[])fileBytes.Clone());
        }

        // ---- Serialize ----

        /// <summary>
        /// The file bytes to write. Untouched, that is the
        /// original file byte-for-byte. Edited, the YAML is
        /// re-encrypted with the game's writer: zlib level 6,
        /// the 4-byte little-endian uncompressed-length
        /// trailer, PKCS7, AES-256-ECB under the account key.
        /// </summary>
        public byte[] Serialize()
        {
            if (this.IsEdited == false && this._OriginalFileBytes != null)
            {
                return (byte[])this._OriginalFileBytes.Clone();
            }

            // ZlibCodec.Compress frames the framework deflate
            // stream as zlib (0x789C); that deflate body is the
            // zlib level 6 body, which is the level the game
            // writes — verified byte-for-byte against zlib
            // level 6 output on real profile YAML.
            var compressed = ZlibCodec.Compress(
                this._YamlBytes, 0, this._YamlBytes.Length);
            var payload = new byte[compressed.Length + 4];
            Array.Copy(compressed, payload, compressed.Length);
            var length = (uint)this._YamlBytes.Length;
            payload[compressed.Length] = (byte)(length & 0xFF);
            payload[compressed.Length + 1] = (byte)((length >> 8) & 0xFF);
            payload[compressed.Length + 2] = (byte)((length >> 16) & 0xFF);
            payload[compressed.Length + 3] = (byte)((length >> 24) & 0xFF);
            return AesEcb(Pkcs7Pad(payload), this._Key, decrypt: false);
        }

        /// <summary>
        /// After a successful write, the written bytes become
        /// the new untouched state: Serialize returns them
        /// byte-for-byte until the YAML changes again.
        /// </summary>
        public void MarkSaved(byte[] writtenFileBytes)
        {
            if (writtenFileBytes == null)
            {
                throw new ArgumentNullException(nameof(writtenFileBytes));
            }
            this._OriginalFileBytes = (byte[])writtenFileBytes.Clone();
            this._OriginalYamlBytes = this._YamlBytes;
        }

        // ---- YAML kind detection ----

        /// <summary>
        /// Character, Profile or Unknown from the YAML's
        /// top-level keys. A character carries state; a
        /// profile carries domains and the preference blocks
        /// instead. save_game_header and pips appear in both
        /// and decide nothing on their own.
        /// </summary>
        public static Oak2SaveKind DetectKind(string yamlText)
        {
            if (string.IsNullOrEmpty(yamlText) == true)
            {
                return Oak2SaveKind.Unknown;
            }
            var keys = TopLevelKeys(yamlText);
            if (keys.Contains("state") == true)
            {
                return Oak2SaveKind.Character;
            }
            if (keys.Contains("domains") == true ||
                keys.Contains("inputprefs") == true ||
                keys.Contains("onlineprefs") == true ||
                keys.Contains("audioprefs") == true ||
                keys.Contains("ui") == true)
            {
                return Oak2SaveKind.Profile;
            }
            return Oak2SaveKind.Unknown;
        }

        public static bool IsProfileYaml(string yamlText)
        {
            return DetectKind(yamlText) == Oak2SaveKind.Profile;
        }

        public static bool IsCharacterYaml(string yamlText)
        {
            return DetectKind(yamlText) == Oak2SaveKind.Character;
        }

        private static HashSet<string> TopLevelKeys(string yamlText)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rawLine in yamlText.Split('\n'))
            {
                var line = rawLine.TrimEnd('\r');
                if (line.Length == 0 ||
                    line[0] == ' ' || line[0] == '\t' || line[0] == '-' ||
                    line[0] == '#')
                {
                    continue;
                }
                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }
                var key = line.Substring(0, colon).Trim();
                bool plausible = key.Length > 0;
                foreach (var c in key)
                {
                    if (char.IsLetterOrDigit(c) == false && c != '_' && c != '-')
                    {
                        plausible = false;
                        break;
                    }
                }
                if (plausible == true)
                {
                    keys.Add(key);
                }
            }
            return keys;
        }

        private static bool LooksLikeYaml(byte[] yamlBytes)
        {
            if (yamlBytes.Length == 0)
            {
                return false;
            }
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(yamlBytes);
            }
            catch (DecoderFallbackException)
            {
                return false;
            }
            return TopLevelKeys(text).Count > 0;
        }

        // ---- Container internals ----

        // Decrypt-side payload tolerance, strictest first:
        // the game's own 4-byte length trailer (length must
        // match), then the 8-byte adler+length trailer other
        // tools write (both must match), then a bare zlib
        // stream with no trailer. A candidate that inflates
        // but fails its trailer check is not accepted, so a
        // wrong key cannot squeak through on a lucky inflate.
        private static byte[] InflatePayload(byte[] plain)
        {
            if (plain.Length > 4)
            {
                uint expected = ReadU32LittleEndian(plain, plain.Length - 4);
                var yaml = TryInflateZlib(plain, plain.Length - 4);
                if (yaml != null && (uint)yaml.Length == expected)
                {
                    return yaml;
                }
            }
            if (plain.Length > 8)
            {
                uint expectedAdler = ReadU32LittleEndian(plain, plain.Length - 8);
                uint expectedLength = ReadU32LittleEndian(plain, plain.Length - 4);
                var yaml = TryInflateZlib(plain, plain.Length - 8);
                if (yaml != null &&
                    (uint)yaml.Length == expectedLength &&
                    Adler32(yaml) == expectedAdler)
                {
                    return yaml;
                }
            }
            return TryInflateZlib(plain, plain.Length);
        }

        private static byte[] TryInflateZlib(byte[] data, int count)
        {
            // zlib framing: 2-byte header, raw deflate body,
            // 4-byte big-endian Adler-32 of the payload.
            if (count < 6 || (data[0] & 0x0F) != 8)
            {
                return null;
            }
            try
            {
                using (var input = new MemoryStream(data, 2, count - 6))
                using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        output.Write(buffer, 0, read);
                        if (output.Length > MaxYamlBytes)
                        {
                            return null;
                        }
                    }
                    var yaml = output.ToArray();
                    uint storedAdler = (uint)(
                        (data[count - 4] << 24) |
                        (data[count - 3] << 16) |
                        (data[count - 2] << 8) |
                        data[count - 1]);
                    return Adler32(yaml) == storedAdler ? yaml : null;
                }
            }
            catch (InvalidDataException)
            {
                return null;
            }
        }

        private static byte[] AesEcb(byte[] data, byte[] key, bool decrypt)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = key;
                aes.Mode = CipherMode.ECB;
                // Padding is handled by hand: encrypt pads
                // PKCS7 before this call, decrypt unpads
                // leniently after it, so a save whose padding
                // another tool wrote differently still opens.
                aes.Padding = PaddingMode.None;
                using (var transform = decrypt == true
                           ? aes.CreateDecryptor()
                           : aes.CreateEncryptor())
                {
                    return transform.TransformFinalBlock(data, 0, data.Length);
                }
            }
        }

        private static byte[] Pkcs7Pad(byte[] data)
        {
            int pad = 16 - (data.Length % 16);
            var padded = new byte[data.Length + pad];
            Array.Copy(data, padded, data.Length);
            for (int i = data.Length; i < padded.Length; i++)
            {
                padded[i] = (byte)pad;
            }
            return padded;
        }

        private static byte[] Pkcs7UnpadLenient(byte[] data)
        {
            if (data.Length == 0)
            {
                return data;
            }
            int pad = data[data.Length - 1];
            if (pad < 1 || pad > 16 || pad > data.Length)
            {
                return data;
            }
            for (int i = data.Length - pad; i < data.Length; i++)
            {
                if (data[i] != pad)
                {
                    return data;
                }
            }
            var unpadded = new byte[data.Length - pad];
            Array.Copy(data, unpadded, unpadded.Length);
            return unpadded;
        }

        private static uint ReadU32LittleEndian(byte[] data, int offset)
        {
            return (uint)(data[offset] |
                          (data[offset + 1] << 8) |
                          (data[offset + 2] << 16) |
                          (data[offset + 3] << 24));
        }

        private static uint Adler32(byte[] data)
        {
            const uint mod = 65521;
            uint a = 1;
            uint b = 0;
            foreach (var value in data)
            {
                a = (a + value) % mod;
                b = (b + a) % mod;
            }
            return (b << 16) | a;
        }

        private static bool BytesEqual(byte[] left, byte[] right)
        {
            if (ReferenceEquals(left, right) == true)
            {
                return true;
            }
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }
            for (int i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }
            return true;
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
    }
}
