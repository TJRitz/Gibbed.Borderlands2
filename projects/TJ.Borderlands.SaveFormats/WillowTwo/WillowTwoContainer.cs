/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace TJ.Borderlands.SaveFormats
{
    public enum WillowTwoPlatform
    {
        PC,
        Xbox360,
        PlayStation3,
        PlayStationVita,
        Shield,
        Switch,
    }

    public enum WillowTwoCompression
    {
        None,
        Lzo,
        Zlib,
    }

    /// <summary>
    /// The outer wrapper shared by WillowTwo character saves and
    /// profile.bin: [20-byte SHA-1 of everything after it]
    /// [BE u32 uncompressed size][compressed body]. Bodies up to
    /// 0x40000 uncompressed bytes are a single stream; larger
    /// bodies carry a block table ([BE u32 block count], then per
    /// block [BE u32 compressed size][BE u32 uncompressed size],
    /// then the block streams in order). Switch saves skip the
    /// wrapper entirely (the inner stream is the file).
    /// </summary>
    public static class WillowTwoContainer
    {
        public const int BlockSize = 0x40000;

        public static Endian GetEndian(WillowTwoPlatform platform)
        {
            switch (platform)
            {
                case WillowTwoPlatform.PC:
                case WillowTwoPlatform.PlayStationVita:
                case WillowTwoPlatform.Shield:
                case WillowTwoPlatform.Switch:
                    return Endian.Little;
                case WillowTwoPlatform.Xbox360:
                case WillowTwoPlatform.PlayStation3:
                    return Endian.Big;
                default:
                    throw new ArgumentException("unsupported platform", nameof(platform));
            }
        }

        public static WillowTwoCompression GetCompression(WillowTwoPlatform platform)
        {
            switch (platform)
            {
                case WillowTwoPlatform.Switch:
                    return WillowTwoCompression.None;
                case WillowTwoPlatform.PC:
                case WillowTwoPlatform.Xbox360:
                    return WillowTwoCompression.Lzo;
                case WillowTwoPlatform.PlayStation3:
                case WillowTwoPlatform.PlayStationVita:
                case WillowTwoPlatform.Shield:
                    return WillowTwoCompression.Zlib;
                default:
                    throw new ArgumentException("unsupported platform", nameof(platform));
            }
        }

        private static byte[] CompressBlock(
            WillowTwoCompression compression, byte[] data, int offset, int count)
        {
            switch (compression)
            {
                case WillowTwoCompression.Lzo:
                    return Lzo1x.Compress(data, offset, count);
                case WillowTwoCompression.Zlib:
                    return ZlibCodec.Compress(data, offset, count);
                default:
                    throw new InvalidOperationException("unsupported compression scheme");
            }
        }

        private static byte[] DecompressBlock(
            WillowTwoCompression compression,
            byte[] data, int offset, int count, int expectedLength)
        {
            switch (compression)
            {
                case WillowTwoCompression.Lzo:
                    return Lzo1x.Decompress(data, offset, count, expectedLength);
                case WillowTwoCompression.Zlib:
                    return ZlibCodec.Decompress(data, offset, count, expectedLength);
                default:
                    throw new InvalidOperationException("unsupported compression scheme");
            }
        }

        public static byte[] Wrap(byte[] innerBytes, WillowTwoCompression compression)
        {
            if (compression == WillowTwoCompression.None)
            {
                return (byte[])innerBytes.Clone();
            }

            byte[] compressedBody;
            if (innerBytes.Length <= BlockSize)
            {
                compressedBody = CompressBlock(compression, innerBytes, 0, innerBytes.Length);
            }
            else
            {
                int blockCount = (innerBytes.Length + BlockSize - 1) / BlockSize;
                var blocks = new List<byte[]>();
                var infos = new List<int[]>();
                for (int offset = 0; offset < innerBytes.Length; offset += BlockSize)
                {
                    int count = Math.Min(BlockSize, innerBytes.Length - offset);
                    var block = CompressBlock(compression, innerBytes, offset, count);
                    blocks.Add(block);
                    // Store each block's real uncompressed size.
                    // Game-written saves store the nominal block
                    // size even for a short final block (proven on
                    // squiggs-SaveGame.sav, whose final block field
                    // is 262144 for a 101665-byte block) and readers
                    // accept either shape, but the editor's strict
                    // written-file check requires the real size, so
                    // TJ's writer stores the real size like the
                    // editor always has.
                    infos.Add(new[] { block.Length, count });
                }
                var writer = new ByteWriter();
                writer.WriteS32(blockCount, Endian.Big);
                foreach (var info in infos)
                {
                    writer.WriteU32((uint)info[0], Endian.Big);
                    writer.WriteU32((uint)info[1], Endian.Big);
                }
                foreach (var block in blocks)
                {
                    writer.WriteBytes(block);
                }
                compressedBody = writer.ToArray();
            }

            var bodyWriter = new ByteWriter();
            bodyWriter.WriteS32(innerBytes.Length, Endian.Big);
            bodyWriter.WriteBytes(compressedBody);
            var body = bodyWriter.ToArray();

            byte[] hash;
            using (var sha1 = SHA1.Create())
            {
                hash = sha1.ComputeHash(body);
            }
            var output = new ByteWriter();
            output.WriteBytes(hash);
            output.WriteBytes(body);
            return output.ToArray();
        }

        public static byte[] Unwrap(
            byte[] fileBytes, WillowTwoCompression compression, bool ignoreSha1Mismatch)
        {
            if (compression == WillowTwoCompression.None)
            {
                return (byte[])fileBytes.Clone();
            }
            if (fileBytes.Length < 24)
            {
                throw new SaveCorruptionException(
                    "save is too short for the outer wrapper (SHA-1 + size)");
            }

            var storedHash = new byte[20];
            Array.Copy(fileBytes, 0, storedHash, 0, 20);
            byte[] computedHash;
            using (var sha1 = SHA1.Create())
            {
                computedHash = sha1.ComputeHash(fileBytes, 20, fileBytes.Length - 20);
            }
            if (ignoreSha1Mismatch == false &&
                ByteArrayExtensions.BytesEqual(storedHash, computedHash) == false)
            {
                throw new SaveCorruptionException("invalid SHA1 hash");
            }

            var reader = new ByteReader(fileBytes);
            reader.Position = 20;
            uint uncompressedSize = reader.ReadU32(Endian.Big);
            if (uncompressedSize > 64 * 1024 * 1024)
            {
                throw new SaveCorruptionException(
                    "uncompressed size " + uncompressedSize + " is implausible");
            }
            var output = new byte[(int)uncompressedSize];

            if (uncompressedSize <= BlockSize)
            {
                int compressedSize = fileBytes.Length - 24;
                var block = DecompressBlock(
                    compression, fileBytes, 24, compressedSize, (int)uncompressedSize);
                Array.Copy(block, 0, output, 0, block.Length);
                return output;
            }

            uint blockCount = reader.ReadU32(Endian.Big);
            if (blockCount == 0 || blockCount > 4096)
            {
                throw new SaveCorruptionException(
                    "block count " + blockCount + " is implausible");
            }
            var infos = new List<int[]>();
            for (uint i = 0; i < blockCount; i++)
            {
                int compressedSize = (int)reader.ReadU32(Endian.Big);
                int blockUncompressedSize = (int)reader.ReadU32(Endian.Big);
                infos.Add(new[] { compressedSize, blockUncompressedSize });
            }
            int outputOffset = 0;
            for (int i = 0; i < infos.Count; i++)
            {
                var info = infos[i];
                if (reader.Position + info[0] > fileBytes.Length)
                {
                    throw new SaveCorruptionException(
                        "block table runs past the end of the save");
                }
                // Game-written saves store the nominal block
                // size even for a short final block, while the
                // editor stores the real size; either shape reads
                // correctly by clamping the stored size to the
                // bytes still owed by the declared total.
                int blockLength = Math.Min(info[1], output.Length - outputOffset);
                if (blockLength <= 0 || outputOffset + blockLength > output.Length)
                {
                    throw new SaveCorruptionException(
                        "block table uncompressed sizes exceed the declared total");
                }
                var block = DecompressBlock(
                    compression, fileBytes, reader.Position, info[0], blockLength);
                Array.Copy(block, 0, output, outputOffset, block.Length);
                reader.Position += info[0];
                outputOffset += blockLength;
            }
            if (outputOffset != output.Length)
            {
                throw new SaveCorruptionException(
                    "block table produced " + outputOffset + " bytes, expected " + output.Length);
            }
            return output;
        }

        /// <summary>
        /// Strict outer-wrapper check: SHA-1 plus a full unwrap.
        /// Throws SaveCorruptionException on any failure.
        /// </summary>
        public static void VerifyOuterWrapper(byte[] fileBytes, WillowTwoCompression compression)
        {
            Unwrap(fileBytes, compression, false);
        }
    }
}
