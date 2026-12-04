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
//
// Layout prototypes (2026-12-03, Terry's call): the first grouped
// Inventory layout squeezed the lists and letterboxed the tools,
// so three candidate layouts ship in one test build behind a
// switcher — A: view picker (one job full-stage), B: collapsible
// Backpack/Bank panels, C: workspace with slide-over item
// details. Terry picks the winner; the losers and the switcher
// come out before the real release.

using System.ComponentModel.Composition;
using System.Windows;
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

        // ---- Layout prototypes ----

        public const int PrototypePicker = 0;
        public const int PrototypePanels = 1;
        public const int PrototypeWorkspace = 2;

        private int _PrototypeIndex = PrototypePicker;

        public int PrototypeIndex
        {
            get { return this._PrototypeIndex; }
            set
            {
                if (this._PrototypeIndex != value)
                {
                    this._PrototypeIndex = value;
                    this.NotifyOfPropertyChange(nameof(PrototypeIndex));
                    this.NotifyOfPropertyChange(nameof(IsPrototypeA));
                    this.NotifyOfPropertyChange(nameof(IsPrototypeB));
                    this.NotifyOfPropertyChange(nameof(IsPrototypeC));
                    this.NotifyOfPropertyChange(nameof(ShowIntro));
                    this.ApplyOverlayDetails();
                }
            }
        }

        public bool IsPrototypeA
        {
            get { return this._PrototypeIndex == PrototypePicker; }
        }

        public bool IsPrototypeB
        {
            get { return this._PrototypeIndex == PrototypePanels; }
        }

        public bool IsPrototypeC
        {
            get { return this._PrototypeIndex == PrototypeWorkspace; }
        }

        public void DoSetPrototypeA()
        {
            this.PrototypeIndex = PrototypePicker;
        }

        public void DoSetPrototypeB()
        {
            this.PrototypeIndex = PrototypePanels;
        }

        public void DoSetPrototypeC()
        {
            this.PrototypeIndex = PrototypeWorkspace;
        }

        private void ApplyOverlayDetails()
        {
            bool overlay = this._PrototypeIndex == PrototypeWorkspace;
            if (this.Backpack != null)
            {
                this.Backpack.UseOverlayDetails = overlay;
            }
            if (this.Bank != null)
            {
                this.Bank.UseOverlayDetails = overlay;
            }
        }

        // ---- View picker (prototype A; prototype C reuses the
        // tool views) ----
        // 0 Backpack + Bank, 1 Backpack, 2 Bank, 3 Hybrid,
        // 4 TJ's Picks, 5 Pending rewards, 6 Search saves.

        public const int ViewBoth = 0;
        public const int ViewBackpack = 1;
        public const int ViewBank = 2;
        public const int ViewHybrid = 3;
        public const int ViewTJ = 4;
        public const int ViewExtras = 5;
        public const int ViewSearch = 6;

        private int _ViewIndex = ViewBoth;

        public int ViewIndex
        {
            get { return this._ViewIndex; }
            set
            {
                if (this._ViewIndex != value)
                {
                    this._ViewIndex = value;
                    this.NotifyOfPropertyChange(nameof(ViewIndex));
                    this.NotifyOfPropertyChange(nameof(IsBothView));
                    this.NotifyOfPropertyChange(nameof(IsListsView));
                    this.NotifyOfPropertyChange(nameof(IsHybridView));
                    this.NotifyOfPropertyChange(nameof(IsTJView));
                    this.NotifyOfPropertyChange(nameof(IsExtrasView));
                    this.NotifyOfPropertyChange(nameof(IsSearchView));
                    this.NotifyOfPropertyChange(nameof(BackpackColumnWidth));
                    this.NotifyOfPropertyChange(nameof(BankColumnWidth));
                    this.NotifyOfPropertyChange(nameof(ShowIntro));
                    this.NotifyOfPropertyChange(nameof(IsToolOpen));
                }
            }
        }

        public bool IsBothView
        {
            get { return this._ViewIndex == ViewBoth; }
        }

        public bool IsListsView
        {
            get { return this._ViewIndex <= ViewBank; }
        }

        public bool IsHybridView
        {
            get { return this._ViewIndex == ViewHybrid; }
        }

        public bool IsTJView
        {
            get { return this._ViewIndex == ViewTJ; }
        }

        public bool IsExtrasView
        {
            get { return this._ViewIndex == ViewExtras; }
        }

        public bool IsSearchView
        {
            get { return this._ViewIndex == ViewSearch; }
        }

        public bool IsToolOpen
        {
            get { return this._ViewIndex >= ViewHybrid; }
        }

        public GridLength BackpackColumnWidth
        {
            get
            {
                return this._ViewIndex == ViewBank
                    ? new GridLength(0)
                    : new GridLength(1, GridUnitType.Star);
            }
        }

        public GridLength BankColumnWidth
        {
            get
            {
                return this._ViewIndex == ViewBackpack
                    ? new GridLength(0)
                    : new GridLength(1, GridUnitType.Star);
            }
        }

        public bool ShowIntro
        {
            get
            {
                return this._PrototypeIndex != PrototypePicker ||
                       this.IsListsView == true;
            }
        }

        // Prototype C tool buttons + back.
        public void DoShowLists()
        {
            this.ViewIndex = ViewBoth;
        }

        public void DoShowHybrid()
        {
            this.ViewIndex = ViewHybrid;
        }

        public void DoShowTJ()
        {
            this.ViewIndex = ViewTJ;
        }

        public void DoShowExtras()
        {
            this.ViewIndex = ViewExtras;
        }

        public void DoShowSearch()
        {
            this.ViewIndex = ViewSearch;
        }

        // Prototype C slide-over details.
        public bool ShowBackpackOverlay
        {
            get
            {
                return this.Backpack != null &&
                       this.Backpack.SelectedSlot != null;
            }
        }

        public bool ShowBankOverlay
        {
            get
            {
                return this.Bank != null &&
                       this.Bank.SelectedSlot != null;
            }
        }

        public void DoCloseBackpackDetails()
        {
            if (this.Backpack != null)
            {
                this.Backpack.SelectedSlot = null;
            }
        }

        public void DoCloseBankDetails()
        {
            if (this.Bank != null)
            {
                this.Bank.SelectedSlot = null;
            }
        }

        // The overlay visibility follows the slot selection, which
        // lives on the child view models — forward their changes.
        private bool _SelectionHooked;

        public void HookSelectionNotifications()
        {
            if (this._SelectionHooked == true)
            {
                return;
            }
            this._SelectionHooked = true;

            if (this.Backpack != null)
            {
                this.Backpack.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(BackpackViewModel.SelectedSlot))
                    {
                        this.NotifyOfPropertyChange(nameof(ShowBackpackOverlay));
                    }
                };
            }
            if (this.Bank != null)
            {
                this.Bank.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(BankViewModel.SelectedSlot))
                    {
                        this.NotifyOfPropertyChange(nameof(ShowBankOverlay));
                    }
                };
            }

            this.ApplyOverlayDetails();
        }
    }
}
