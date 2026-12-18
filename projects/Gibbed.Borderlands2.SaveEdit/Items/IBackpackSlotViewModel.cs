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

using TJ.Borderlands.SaveFormats.WillowTwo.Items;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal interface IBackpackSlotViewModel
    {
        IBackpackSlot BackpackSlot { get; }
        string DisplayName { get; }
        string DisplayGroup { get; }
        string DisplayCategory { get; }
        int DisplayGroupOrder { get; }
        int DisplayCategoryOrder { get; }

        // Modified 2026-11-29: multi-select tick box (backpack rework).
        // IsTicked is the tick box to the left of the item name; Index is
        // the item's number in the backpack (1-based, across all types).
        bool IsTicked { get; set; }
        int Index { get; set; }

        // Added 2026-12-01 (TJRitz fork): the sanity checker's verdict
        // for the whole slot (see IBaseSlotViewModel). Backpack slots
        // inherit it from BaseWeaponViewModel / BaseItemViewModel; the
        // backpack list highlights these rows as black-rarity.
        bool FailsSanityCheck { get; }
    }
}
