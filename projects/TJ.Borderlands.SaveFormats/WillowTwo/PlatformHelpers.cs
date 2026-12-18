/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * WillowTwo save-file shell: save/profile orchestration and item
 * packing over TJ's container, models and serializer.
 */

using System;
using Gibbed.Borderlands2.GameInfo;

namespace TJ.Borderlands.SaveFormats.WillowTwo
{
    internal static class PlatformHelpers
    {
        public static Endian GetEndian(this Platform platform)
        {
            switch (platform)
            {
                case Platform.PC:
                case Platform.PSVita:
                case Platform.Shield:
                case Platform.Switch:
                {
                    return Endian.Little;
                }

                case Platform.X360:
                case Platform.PS3:
                {
                    return Endian.Big;
                }
            }

            throw new ArgumentException("unsupported platform", nameof(platform));
        }

        public static CompressionScheme GetCompressionScheme(this Platform platform)
        {
            switch (platform)
            {
                case Platform.Switch:
                {
                    return CompressionScheme.None;
                }

                case Platform.PC:
                case Platform.X360:
                {
                    return CompressionScheme.LZO;
                }

                case Platform.PS3:
                case Platform.PSVita:
                case Platform.Shield:
                {
                    return CompressionScheme.Zlib;
                }
            }

            throw new ArgumentException("unsupported platform", nameof(platform));
        }
    }
}
