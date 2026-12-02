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

namespace Gibbed.Borderlands2.GameInfo
{
    public enum Platform
    {
        // ReSharper disable InconsistentNaming
        Invalid = 0,
        PC,
        X360,
        PS3,
        PSVita,
        Shield,
        Switch,
        // ReSharper restore InconsistentNaming
    }

    // Added 2026-12-02 (TJRitz fork, console P0 pack): the one
    // place platform display names live, so the General tab
    // dropdown, auto-detection messages and the DLC conversion
    // guard all call every platform by the same name.
    public static class PlatformNames
    {
        public static string DisplayName(Platform platform)
        {
            switch (platform)
            {
                case Platform.PC:
                {
                    return "PC";
                }

                case Platform.X360:
                {
                    return "Xbox 360";
                }

                case Platform.PS3:
                {
                    return "PlayStation 3";
                }

                case Platform.PSVita:
                {
                    return "PlayStation Vita";
                }

                case Platform.Shield:
                {
                    return "NVIDIA SHIELD";
                }

                case Platform.Switch:
                {
                    return "Nintendo Switch";
                }
            }

            return "unknown platform";
        }
    }
}
