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
    public enum CustomizationUsage
    {
        Unknown = 0,
        Soldier,
        Assassin,
        Siren,
        Mercenary,
        Mechromancer,
        Psycho,
        Runner,
        BanditTech,
        Hovercraft,
        FanBoat,

        // The Pre-Sequel usages (added 2026-12-02): the TPS
        // customizations dump names these, and without them the
        // whole TPS data set failed to load (StringEnumConverter
        // throws on an unknown name), so switching the editor to
        // The Pre-Sequel -- or opening a TPS save -- crashed.
        // Appended so existing numeric values never shift.
        Gladiator,
        Enforcer,
        Lawbringer,
        Doppel,
        Baroness,
        Prototype,
        MoonBuggy,
        StingRay,
    }
}
