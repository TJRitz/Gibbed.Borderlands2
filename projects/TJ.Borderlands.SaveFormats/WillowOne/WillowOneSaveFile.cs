/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.IO;

namespace TJ.Borderlands.SaveFormats.WillowOne
{
    /// <summary>
    /// A Borderlands 1 character save, wrapping TJ's BL1 codec
    /// (Bl1SaveFile/Bl1SaveGame, moved into this project
    /// unchanged). Untouched saves serialize to the original
    /// bytes; edited saves go through the codec's semantic
    /// re-emit, which is byte-identical on untouched models.
    ///
    /// Xbox 360 CON containers are unwrapped for reading (the
    /// embedded big-endian save parses through the same codec).
    /// A CON cannot be re-signed, so an edited CON save exports
    /// unwrapped only; an unedited CON round-trips verbatim.
    /// </summary>
    public sealed class WillowOneSaveFile
    {
        private byte[] _OriginalBytes;
        private bool _Edited;

        public Bl1SaveGame Game { get; private set; }
        public bool IsConContainer { get; private set; }
        public bool IsBigEndian { get; private set; }

        private WillowOneSaveFile()
        {
        }

        public int Revision
        {
            get { return this.Game.Revision; }
        }

        public bool IsEnhanced
        {
            get { return this.Game.IsEnhanced; }
        }

        public static bool IsConContainerBytes(byte[] data)
        {
            return data != null && data.Length >= 4 &&
                   data[0] == (byte)'C' && data[1] == (byte)'O' &&
                   data[2] == (byte)'N' && data[3] == (byte)' ';
        }

        public static WillowOneSaveFile Deserialize(byte[] fileBytes)
        {
            if (fileBytes == null)
            {
                throw new ArgumentNullException(nameof(fileBytes));
            }

            if (IsConContainerBytes(fileBytes) == true)
            {
                var embedded = ExtractEmbeddedSave(fileBytes);
                var conSave = DeserializeWsg(embedded);
                conSave.IsConContainer = true;
                conSave._OriginalBytes = (byte[])fileBytes.Clone();
                return conSave;
            }
            return DeserializeWsg(fileBytes);
        }

        private static WillowOneSaveFile DeserializeWsg(byte[] bytes)
        {
            if (Bl1SaveFile.IsBl1Save(bytes) == false)
            {
                throw new SaveFormatException("not a Borderlands 1 save");
            }
            Bl1SaveGame game;
            using (var stream = new MemoryStream(bytes))
            {
                game = Bl1SaveFile.Deserialize(stream);
            }
            bool bigEndian = bytes.Length >= 7 &&
                             bytes[3] == 0 && bytes[4] == 0 &&
                             bytes[5] == 0 && bytes[6] == 2;
            return new WillowOneSaveFile
            {
                Game = game,
                IsConContainer = false,
                IsBigEndian = bigEndian,
                _OriginalBytes = (byte[])bytes.Clone(),
                _Edited = false,
            };
        }

        /// <summary>
        /// Finds the embedded WSG save inside an Xbox 360 CON
        /// (STFS) container by scanning for the WSG magic with a
        /// big-endian version 2 and the PLYR tag, then validates
        /// it with a full codec parse. The embedded save's length
        /// is the codec's exact-consumption length.
        /// </summary>
        private static byte[] ExtractEmbeddedSave(byte[] container)
        {
            for (int i = 0; i + 15 < container.Length; i++)
            {
                if (container[i] != (byte)'W' || container[i + 1] != (byte)'S' ||
                    container[i + 2] != (byte)'G')
                {
                    continue;
                }
                bool versionOk =
                    (container[i + 3] == 2 && container[i + 4] == 0 &&
                     container[i + 5] == 0 && container[i + 6] == 0) ||
                    (container[i + 3] == 0 && container[i + 4] == 0 &&
                     container[i + 5] == 0 && container[i + 6] == 2);
                if (versionOk == false)
                {
                    continue;
                }
                if (container[i + 7] != (byte)'P' || container[i + 8] != (byte)'L' ||
                    container[i + 9] != (byte)'Y' || container[i + 10] != (byte)'R')
                {
                    continue;
                }
                // The embedded save runs to the container's data
                // end; the codec parse must consume it exactly, so
                // try the longest candidate first and shrink on
                // trailing-byte failure via the codec's own
                // strictness: parse a copy truncated at the first
                // length that lands exactly.
                for (int length = container.Length - i; length > 0; length--)
                {
                    var candidate = new byte[length];
                    Array.Copy(container, i, candidate, 0, length);
                    try
                    {
                        using (var stream = new MemoryStream(candidate))
                        {
                            Bl1SaveFile.Deserialize(stream);
                        }
                        return candidate;
                    }
                    catch (SaveFormatException)
                    {
                        // Keep shrinking: STFS block padding after
                        // the save is not part of it.
                    }
                }
                throw new SaveCorruptionException(
                    "the save inside the CON container could not be parsed");
            }
            throw new SaveFormatException(
                "no Borderlands 1 save found inside the CON container");
        }

        /// <summary>
        /// Marks the save edited. Call after mutating Game fields
        /// directly; the typed helpers below mark automatically.
        /// </summary>
        public void MarkEdited()
        {
            this._Edited = true;
        }

        public byte[] Serialize()
        {
            if (this.IsConContainer == true)
            {
                if (this._Edited == false)
                {
                    return (byte[])this._OriginalBytes.Clone();
                }
                throw new SaveFormatException(
                    "an edited Xbox 360 CON save cannot be re-signed; " +
                    "export it unwrapped instead");
            }
            var encoded = this.SerializeUnwrapped();
            if (this._Edited == false &&
                ByteArrayExtensions.BytesEqual(encoded, this._OriginalBytes) == false)
            {
                // Preservation: an untouched model always returns
                // the original bytes (covers big-endian saves,
                // whose codec re-emit normalizes endianness).
                return (byte[])this._OriginalBytes.Clone();
            }
            return encoded;
        }

        /// <summary>
        /// Serializes through the codec with no preservation
        /// fallback (for CON saves this is the unwrapped export).
        /// </summary>
        public byte[] SerializeUnwrapped()
        {
            using (var stream = new MemoryStream())
            {
                Bl1SaveFile.Serialize(stream, this.Game);
                return stream.ToArray();
            }
        }

        public static void VerifySerialized(byte[] fileBytes)
        {
            Deserialize(fileBytes);
        }

        // ---- Typed helpers (mark edited automatically) ----

        public string CharacterName
        {
            get { return this.Game.CharacterName; }
            set
            {
                if (this.Game.CharacterName != value)
                {
                    this.Game.CharacterName = value;
                    this._Edited = true;
                }
            }
        }

        public int Cash
        {
            get { return this.Game.Cash; }
            set
            {
                if (this.Game.Cash != value)
                {
                    this.Game.Cash = value;
                    this._Edited = true;
                }
            }
        }

        public int BackpackSize
        {
            get { return this.Game.BackpackSize; }
            set
            {
                if (this.Game.BackpackSize != value)
                {
                    this.Game.BackpackSize = value;
                    this._Edited = true;
                }
            }
        }
    }
}
