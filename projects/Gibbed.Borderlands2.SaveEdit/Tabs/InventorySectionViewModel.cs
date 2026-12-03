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

// Added 2026-12-03 (TJRitz fork): the grouped Inventory section —
// Backpack and Bank side by side with transfer buttons and
// drag-and-drop between them, plus Hybrid, TJ's Picks, Search
// Saves, and the pending-reward tools.

using System.ComponentModel.Composition;
using Caliburn.Micro;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(InventorySectionViewModel))]
    internal class InventorySectionViewModel : PropertyChangedBase
    {
        [Import(typeof(BackpackViewModel))]
        public BackpackViewModel Backpack { get; set; }

        [Import(typeof(BankViewModel))]
        public BankViewModel Bank { get; set; }

        [Import(typeof(HybridViewModel))]
        public HybridViewModel Hybrid { get; set; }

        [Import(typeof(TJRecommendationsViewModel))]
        public TJRecommendationsViewModel TJRecommendations { get; set; }

        [Import(typeof(SearchSavesViewModel))]
        public SearchSavesViewModel SearchSaves { get; set; }

        [Import(typeof(InventoryExtrasViewModel))]
        public InventoryExtrasViewModel Extras { get; set; }

        // Transfer buttons act on the ticked (or selected) items,
        // through the same bulk paths the old tabs used.
        public void DoTransferToBank()
        {
            this.Backpack?.BankTickedSlots();
        }

        public void DoTransferToBackpack()
        {
            this.Bank?.UnbankTickedSlots();
        }
    }
}
