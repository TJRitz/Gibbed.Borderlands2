/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * WillowTwo save-file shell: save/profile orchestration and item
 * packing over TJ's container, models and serializer.
 */

using System;
using System.ComponentModel;
using System.IO;

namespace TJ.Borderlands.SaveFormats.WillowTwo
{
    public class ProfileFile : INotifyPropertyChanged
    {
        #region Fields
        private ProfileData _Profile;
        #endregion

        #region Properties
        public ProfileData Profile
        {
            get { return this._Profile; }
            set
            {
                if (value != this._Profile)
                {
                    this._Profile = value;
                    this.NotifyOfPropertyChange(nameof(Profile));
                }
            }
        }
        #endregion

        public void Serialize(Stream output)
        {
            if (this.Profile == null)
            {
                throw new InvalidOperationException("no profile loaded");
            }

            byte[] payload = this.Profile.Serialize();

            // NOTE: TJ's LZO encoder does not reproduce the game's
            // compressed bytes exactly (the game's 1,565-byte stream
            // re-compressed to 1,590 bytes under the old MiniLZO
            // encoder too), so a re-saved
            // profile.bin is not byte-identical to the input file even
            // when nothing changed. That is the same situation as
            // Gibbed's own .sav re-encoding, which the game accepts: the
            // decompressed payload round-trips byte-identically (every
            // record preserved except the ones intentionally changed).
            //
            // The outer layer (SHA1 over u32-BE-size + compressed
            // bytes, block table when the payload exceeds
            // SaveFile.BlockSize) is SaveFile.Wrap -- the same code
            // .sav files use -- so the hash is computed in exactly
            // one place. The profile payload is small (3,193 bytes
            // in the reference file), so in practice this is always
            // the single-stream case and the bytes are unchanged
            // from the previous hand-rolled wrapper.
            SaveFile.Wrap(output, payload, CompressionScheme.LZO);
        }

        public static ProfileFile Deserialize(Stream input, SaveFile.DeserializeSettings settings)
        {
            if (input.Position + 24 > input.Length)
            {
                throw new SaveCorruptionException(
                    "not enough data for profile header");
            }

            // SaveFile.Unwrap verifies the SHA1 (unless
            // IgnoreSha1Mismatch is set) and decompresses, exactly
            // as for .sav files.
            byte[] uncompressedBytes = SaveFile.Unwrap(
                input, CompressionScheme.LZO, settings);

            return new ProfileFile()
            {
                Profile = ProfileData.Deserialize(uncompressedBytes),
            };
        }

        // Self-check of serialized profile bytes, mirroring
        // SaveFile.VerifySerialized: strict outer-wrapper check
        // (SHA1 + block table), then a full Deserialize to prove
        // the payload loads. Throws SaveCorruptionException on
        // any failure.
        public static void VerifySerialized(byte[] data)
        {
            if (data == null || data.Length == 0)
            {
                throw new SaveCorruptionException("written profile is empty");
            }

            SaveFile.VerifyOuterWrapper(data);

            using (var input = new MemoryStream(data))
            {
                Deserialize(input, SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
            }
        }

        #region INotifyPropertyChanged Members
        public event PropertyChangedEventHandler PropertyChanged;

        private void NotifyOfPropertyChange(string propertyName)
        {
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion
    }
}
