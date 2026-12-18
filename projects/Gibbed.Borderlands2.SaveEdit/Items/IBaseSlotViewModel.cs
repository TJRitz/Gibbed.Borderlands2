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
    internal interface IBaseSlotViewModel
    {
        IPackableSlot BaseSlot { get; }
        string DisplayName { get; }
        string DisplayGroup { get; }
        string DisplayCategory { get; }
        int DisplayGroupOrder { get; }
        int DisplayCategoryOrder { get; }

        // Added 2026-12-01 (TJRitz fork): multi-select tick box, the
        // same tick Backpack slots already had. Bank slots are plain
        // base view models, so the tick lives here now (on
        // BaseWeaponViewModel / BaseItemViewModel) instead of in a
        // row attached property — that is what lets the bank list
        // virtualize and recycle rows safely.
        bool IsTicked { get; set; }

        // Added 2026-12-01 (TJRitz fork): the sanity checker's verdict
        // for the whole slot — true when the checker is on and finds an
        // illegal manufacturer/part for the balance or an illegal
        // type/balance pair (the black-rarity / hybrid condition). The
        // Backpack and Bank lists highlight these rows; the verdict
        // itself is computed by the same balance-warning logic that
        // drives the warning icons in the detail views.
        bool FailsSanityCheck { get; }

        // Live stat card for this slot (Terry, 2026-12-04): the
        // computed stats the Backpack/Bank/Hybrid stat cards bind
        // to. Base slots compute them from parts + level; custom
        // preserved slots report an empty card with a note.
        System.Collections.ObjectModel.ObservableCollection<GearStatLine> StatLines { get; }
        string StatNote { get; }
    }
}
