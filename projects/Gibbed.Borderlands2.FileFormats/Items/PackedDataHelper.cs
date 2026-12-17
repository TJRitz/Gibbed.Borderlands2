/* Copyright (c) 2019 Rick (rick 'at' gibbed 'dot' us)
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
using Gibbed.Borderlands2.GameInfo;
using TjBitReader = TJ.Borderlands.SaveFormats.TjBitReader;
using TjBitWriter = TJ.Borderlands.SaveFormats.TjBitWriter;
using Crc32 = TJ.Borderlands.SaveFormats.Crc32;
using Gibbed.IO;

namespace Gibbed.Borderlands2.FileFormats.Items
{
    public abstract class PackedDataHelper<TWeapon, TItem>
        where TWeapon : IPackableWeapon, new()
        where TItem : IPackableItem, new()
    {
        private static byte[] Encode(
            IPackedSlot packed,
            int uniqueId,
            bool isWeapon,
            int assetLibrarySetId,
            Platform platform)
        {
            var writer = new TjBitWriter();
            writer.WriteInt32(InfoManager.AssetLibraryManager.Version, 7);
            writer.WriteBoolean(isWeapon);
            writer.WriteInt32(uniqueId, 32);
            writer.WriteUInt16(0xFFFF, 16);
            writer.WriteInt32(assetLibrarySetId, 8);
            packed.Write(writer, platform);

            var unobfuscatedBytes = writer.GetBuffer();
            if (unobfuscatedBytes.Length > 40)
            {
                throw new InvalidOperationException();
            }

            if (unobfuscatedBytes.Length < 40)
            {
                var start = unobfuscatedBytes.Length;
                Array.Resize(ref unobfuscatedBytes, 40);
                for (int i = start; i < unobfuscatedBytes.Length; i++)
                {
                    unobfuscatedBytes[i] = 0xFF;
                }
            }

            var hash = Crc32.Hash(unobfuscatedBytes, 0, unobfuscatedBytes.Length);
            var computedCheck = (ushort)(((hash & 0xFFFF0000) >> 16) ^ ((hash & 0x0000FFFF) >> 0));

            unobfuscatedBytes[5] = (byte)((computedCheck & 0xFF00) >> 8);
            unobfuscatedBytes[6] = (byte)((computedCheck & 0x00FF) >> 0);

            for (int i = unobfuscatedBytes.Length - 1; i > 5; i--)
            {
                if (unobfuscatedBytes[i] != 0xFF)
                {
                    Array.Resize(ref unobfuscatedBytes, i + 1);
                    break;
                }
            }

            var data = (byte[])unobfuscatedBytes.Clone();
            var seed = BitConverter.ToUInt32(data, 1).Swap();
            BogoEncrypt(seed, data, 5, data.Length - 5);
            return data;
        }

        public static byte[] Encode(IPackableSlot packable, Platform platform)
        {
            if (packable == null)
            {
                throw new ArgumentNullException(nameof(packable));
            }

            /*
            var assetLibrarySet =
                InfoManager.AssetLibraryManager.Sets.SingleOrDefault(s => s.Id == packable.AssetLibrarySetId);
            if (assetLibrarySet == null)
            {
                throw new ArgumentException("unsupported asset library set");
            }
            */

            if (packable is IPackableWeapon weapon)
            {
                var packed = weapon.Pack(platform);
                return Encode(packed, weapon.UniqueId, true, weapon.AssetLibrarySetId, platform);
            }
            else if (packable is IPackableItem item)
            {
                var packed = item.Pack(platform);
                return Encode(packed, item.UniqueId, false, item.AssetLibrarySetId, platform);
            }

            throw new NotSupportedException();
        }

        private static void BogoEncrypt(uint seed, byte[] buffer, int offset, int length)
        {
            if (seed == 0)
            {
                return;
            }

            var temp = new byte[length];

            var rightHalf = (int)((seed % 32) % length);
            var leftHalf = length - rightHalf;

            Array.Copy(buffer, offset, temp, leftHalf, rightHalf);
            Array.Copy(buffer, offset + rightHalf, temp, 0, leftHalf);

            var xor = (uint)((int)seed >> 5);
            for (int i = 0; i < length; i++)
            {
                // ReSharper disable RedundantCast
                xor = (uint)(((ulong)xor * 0x10A860C1UL) % 0xFFFFFFFBUL);
                // ReSharper restore RedundantCast
                temp[i] ^= (byte)(xor & 0xFF);
            }

            Array.Copy(temp, 0, buffer, offset, length);
        }

        public static IPackableSlot Decode(byte[] data, Platform platform)
        {
            if (data.Length < 5 || data.Length > 40)
            {
                throw new ArgumentOutOfRangeException(nameof(data));
            }

            var seed = BitConverter.ToUInt32(data, 1).Swap();
            var unobfuscatedBytes = (byte[])data.Clone();
            BogoDecrypt(seed, unobfuscatedBytes, 5, unobfuscatedBytes.Length - 5);

            var fileCheck = BitConverter.ToUInt16(unobfuscatedBytes, 5).Swap();

            unobfuscatedBytes[5] = 0xFF;
            unobfuscatedBytes[6] = 0xFF;

            if (unobfuscatedBytes.Length < 40)
            {
                var start = unobfuscatedBytes.Length;
                Array.Resize(ref unobfuscatedBytes, 40);
                for (int i = start; i < unobfuscatedBytes.Length; i++)
                {
                    unobfuscatedBytes[i] = 0xFF;
                }
            }

            var hash = Crc32.Hash(unobfuscatedBytes, 0, unobfuscatedBytes.Length);
            var computedCheck = (ushort)(((hash & 0xFFFF0000) >> 16) ^ ((hash & 0x0000FFFF) >> 0));

            if (fileCheck != computedCheck)
            {
                throw new FormatException("checksum failure in packed data");
            }

            var reader = new TjBitReader(unobfuscatedBytes);

            var version = reader.ReadInt32(7);
            if (version != InfoManager.AssetLibraryManager.Version)
            {
                throw new FormatException("invalid version in packed data");
            }

            var isWeapon = reader.ReadBoolean();

            int uniqueId = 0;
            if (version >= 3)
            {
                uniqueId = reader.ReadInt32(32);
            }

            ushort check = reader.ReadUInt16(16);
            if (check != 0xFFFF)
            {
                throw new FormatException("invalid check in packed data");
            }

            int setId = 0;
            if (version >= 2)
            {
                setId = reader.ReadInt32(8);
            }

            /*
            var set = InfoManager.AssetLibraryManager.GetSet(setId);
            if (set == null)
            {
                throw new FormatException($"unknown asset library set {setId} in packed data (this generally means new DLC that is not supported yet)");
            }
            */

            if (isWeapon == true)
            {
                var packed = new PackedWeapon();
                packed.Read(reader, platform);

                var weapon = new TWeapon()
                {
                    UniqueId = uniqueId,
                    AssetLibrarySetId = setId,
                };
                weapon.Unpack(packed, platform);
                return weapon;
            }
            else
            {
                var packed = new PackedItem();
                packed.Read(reader, platform);

                var item = new TItem()
                {
                    UniqueId = uniqueId,
                    AssetLibrarySetId = setId,
                };
                item.Unpack(packed, platform);
                return item;
            }
        }

        // Added 2026-12-02 (TJRitz fork): best-effort header read
        // for Safe Load. A serial whose assets this editor's data
        // does not know (custom/modded gear) fails Decode, but its
        // header — weapon-or-item, unique id, library set — is
        // still readable, and so are its grade indexes (the index
        // fields need no asset lookup). The editor uses these to
        // label and preserve the slot verbatim instead of dropping
        // it. Returns false on any structural failure; never
        // throws.
        public static bool TryReadHeader(
            byte[] data,
            Platform platform,
            out bool isWeapon,
            out int uniqueId,
            out int setId,
            out int gradeIndex,
            out int gameStage)
        {
            isWeapon = false;
            uniqueId = 0;
            setId = 0;
            gradeIndex = -1;
            gameStage = -1;

            try
            {
                if (data == null || data.Length < 5 || data.Length > 40)
                {
                    return false;
                }

                var seed = BitConverter.ToUInt32(data, 1).Swap();
                var unobfuscatedBytes = (byte[])data.Clone();
                BogoDecrypt(seed, unobfuscatedBytes, 5, unobfuscatedBytes.Length - 5);

                var fileCheck = BitConverter.ToUInt16(unobfuscatedBytes, 5).Swap();

                unobfuscatedBytes[5] = 0xFF;
                unobfuscatedBytes[6] = 0xFF;

                if (unobfuscatedBytes.Length < 40)
                {
                    var start = unobfuscatedBytes.Length;
                    Array.Resize(ref unobfuscatedBytes, 40);
                    for (int i = start; i < unobfuscatedBytes.Length; i++)
                    {
                        unobfuscatedBytes[i] = 0xFF;
                    }
                }

                var hash = Crc32.Hash(unobfuscatedBytes, 0, unobfuscatedBytes.Length);
                var computedCheck = (ushort)(((hash & 0xFFFF0000) >> 16) ^ ((hash & 0x0000FFFF) >> 0));

                if (fileCheck != computedCheck)
                {
                    return false;
                }

                var reader = new TjBitReader(unobfuscatedBytes);

                var version = reader.ReadInt32(7);
                isWeapon = reader.ReadBoolean();

                if (version >= 3)
                {
                    uniqueId = reader.ReadInt32(32);
                }

                ushort check = reader.ReadUInt16(16);
                if (check != 0xFFFF)
                {
                    return false;
                }

                if (version >= 2)
                {
                    setId = reader.ReadInt32(8);
                }

                // The index fields read without any asset lookup,
                // so the grades survive even when the assets do
                // not resolve. This part is allowed to fail — the
                // header above is already good.
                try
                {
                    if (isWeapon == true)
                    {
                        var packed = new PackedWeapon();
                        packed.Read(reader, platform);
                        gradeIndex = packed.ManufacturerGradeIndex;
                        gameStage = packed.GameStage;
                    }
                    else
                    {
                        var packed = new PackedItem();
                        packed.Read(reader, platform);
                        gradeIndex = packed.ManufacturerGradeIndex;
                        gameStage = packed.GameStage;
                    }
                }
                catch
                {
                    gradeIndex = -1;
                    gameStage = -1;
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void BogoDecrypt(uint seed, byte[] buffer, int offset, int length)
        {
            if (seed == 0)
            {
                return;
            }

            var temp = new byte[length];
            Array.Copy(buffer, offset, temp, 0, length);

            var xor = (uint)((int)seed >> 5);
            for (int i = 0; i < length; i++)
            {
                // ReSharper disable RedundantCast
                xor = (uint)(((ulong)xor * 0x10A860C1UL) % 0xFFFFFFFBUL);
                // ReSharper restore RedundantCast
                temp[i] ^= (byte)(xor & 0xFF);
            }

            var rightHalf = (int)((seed % 32) % length);
            var leftHalf = length - rightHalf;

            Array.Copy(temp, leftHalf, buffer, offset, rightHalf);
            Array.Copy(temp, 0, buffer, offset + rightHalf, leftHalf);
        }
    }
}
