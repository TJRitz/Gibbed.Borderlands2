/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>
    /// CRC-32 as used by the WillowTwo inner header: reflected
    /// polynomial 0xEDB88320, initial value 0xFFFFFFFF, final XOR
    /// 0xFFFFFFFF (the standard IEEE CRC-32). Verified against
    /// corpus saves in the Gate-1 harness.
    /// </summary>
    public static class Crc32
    {
        private static readonly uint[] _Table = BuildTable();

        private static uint[] BuildTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                }
                table[i] = c;
            }
            return table;
        }

        public static uint Hash(byte[] data, int offset, int count)
        {
            uint crc = 0xFFFFFFFFu;
            for (int i = offset; i < offset + count; i++)
            {
                crc = _Table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            }
            return crc ^ 0xFFFFFFFFu;
        }

        public static uint Hash(byte[] data)
        {
            return Hash(data, 0, data.Length);
        }
    }
}
