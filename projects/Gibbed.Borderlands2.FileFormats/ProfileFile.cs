/* Borderlands 2 Save Editor -- TJRitz fork addition (2026-11-29).
 *
 * Profile.bin support: the outer profile.bin wrapper (20-byte SHA1
 * header + u32 BE uncompressed size + a single LZO stream), mirroring
 * SaveFile's Wrap/Unwrap for .sav files but without the Huffman and
 * protobuf inner layers -- profile.bin's payload is the custom binary
 * property format parsed by ProfileData.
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
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Gibbed.IO;

namespace Gibbed.Borderlands2.FileFormats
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

            // Single LZO stream: the profile payload is small (3,193 bytes
            // in the reference file), far below SaveFile.BlockSize, so it
            // is always one stream, never a block table.
            byte[] compressedBytes = new byte[payload.Length +
                                              (payload.Length / 16) + 64 + 3];
            int actualCompressedSize = compressedBytes.Length;
            var result = MiniLZO.LZO.Compress(
                payload,
                0,
                payload.Length,
                compressedBytes,
                0,
                ref actualCompressedSize,
                new MiniLZO.CompressWorkBuffer());
            if (result != MiniLZO.ErrorCode.Success)
            {
                throw new SaveCorruptionException(
                    $"LZO compression failure ({result})");
            }
            Array.Resize(ref compressedBytes, actualCompressedSize);

            // NOTE: MiniLZO's encoder does not reproduce the game's
            // compressed bytes exactly (verified: the game's 1,565-byte
            // stream re-compresses to 1,590 bytes), so a re-saved
            // profile.bin is not byte-identical to the input file even
            // when nothing changed. That is the same situation as
            // Gibbed's own .sav re-encoding, which the game accepts: the
            // decompressed payload round-trips byte-identically (every
            // record preserved except the ones intentionally changed) and
            // the SHA1 below is recomputed over the new bytes.
            byte[] wrappedBytes;
            using (var wrappedData = new MemoryStream())
            {
                wrappedData.WriteValueU32((uint)payload.Length, Endian.Big);
                wrappedData.WriteBytes(compressedBytes);
                wrappedData.Position = 0;
                wrappedBytes = wrappedData.ReadBytes((int)wrappedData.Length);
            }

            byte[] computedHash;
            using (var sha1 = new SHA1Managed())
            {
                computedHash = sha1.ComputeHash(wrappedBytes);
            }

            output.WriteBytes(computedHash);
            output.WriteBytes(wrappedBytes);
        }

        public static ProfileFile Deserialize(Stream input, SaveFile.DeserializeSettings settings)
        {
            if (input.Position + 24 > input.Length)
            {
                throw new SaveCorruptionException(
                    "not enough data for profile header");
            }

            var readSha1Hash = input.ReadBytes(20);
            using (var data = input.ReadToMemoryStream((int)(input.Length - 20)))
            {
                byte[] computedSha1Hash;
                using (var sha1 = new SHA1Managed())
                {
                    computedSha1Hash = sha1.ComputeHash(data);
                }

                if ((settings & SaveFile.DeserializeSettings.IgnoreSha1Mismatch) == 0 &&
                    readSha1Hash.SequenceEqual(computedSha1Hash) == false)
                {
                    throw new SaveCorruptionException("invalid SHA1 hash");
                }

                data.Position = 0;
                var uncompressedSize = data.ReadValueU32(Endian.Big);

                var uncompressedBytes = new byte[uncompressedSize];
                var actualUncompressedSize = (int)uncompressedSize;
                var compressedSize = (int)(data.Length - 4);
                var compressedBytes = data.ReadBytes(compressedSize);
                var result = MiniLZO.LZO.DecompressSafe(
                    compressedBytes,
                    0,
                    compressedSize,
                    uncompressedBytes,
                    0,
                    ref actualUncompressedSize);
                if (result != MiniLZO.ErrorCode.Success)
                {
                    throw new SaveCorruptionException(
                        $"LZO decompression failure ({result})");
                }

                if (actualUncompressedSize != (int)uncompressedSize)
                {
                    throw new SaveCorruptionException(
                        "LZO decompression failure (uncompressed size mismatch)");
                }

                return new ProfileFile()
                {
                    Profile = ProfileData.Deserialize(uncompressedBytes),
                };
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
