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
// Inventory layouts (2026-12-03): the first grouped Inventory
// layout squeezed the lists and letterboxed the tools, so three
// candidate layouts were built for Terry to judge — A: view
// picker (one job full-stage), B: collapsible Backpack/Bank
// panels, C: workspace with slide-over item details. Terry
// liked all three, so all three ship as a Settings choice
// (Settings -> navigation -> inventory layout).

using System.ComponentModel.Composition;
using System.Windows;
using Caliburn.Micro;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(InventorySectionViewModel))]
    internal class InventorySectionViewModel : PropertyChangedBase
    {
        // The live section instance, for views that need its
        // layout state (the Backpack/Bank stat-card footers hide
        // in the combined view, where the center card carries
        // the stats instead).
        public static InventorySectionViewModel Current { get; private set; }

        public InventorySectionViewModel()
        {
            Current = this;
        }

        private BackpackViewModel _Backpack;
        private BankViewModel _Bank;

        [Import(typeof(BackpackViewModel))]
        public BackpackViewModel Backpack
        {
            get { return this._Backpack; }
            set
            {
                this._Backpack = value;
                if (value != null)
                {
                    value.PropertyChanged += (sender, e) =>
                    {
                        if (e.PropertyName == nameof(BackpackViewModel.SelectedSlot))
                        {
                            this.OnSelectionChanged(true);
                        }
                    };
                }

                this.NotifyOfPropertyChange(nameof(Backpack));
                this.NotifyOfPropertyChange(nameof(ActivePanelVm));
            }
        }

        [Import(typeof(BankViewModel))]
        public BankViewModel Bank
        {
            get { return this._Bank; }
            set
            {
                this._Bank = value;
                if (value != null)
                {
                    value.PropertyChanged += (sender, e) =>
                    {
                        if (e.PropertyName == nameof(BankViewModel.SelectedSlot))
                        {
                            this.OnSelectionChanged(false);
                        }
                    };
                }

                this.NotifyOfPropertyChange(nameof(Bank));
                this.NotifyOfPropertyChange(nameof(ActivePanelVm));
            }
        }

        // Center stat card (Terry, 2026-12-04): in the combined
        // Backpack + Bank view, one card in the middle gap shows
        // the stats of whichever gear was selected last, on
        // either side.
        private IBaseSlotViewModel _CurrentStatSlot;
        private bool _CurrentStatFromBackpack;

        public IBaseSlotViewModel CurrentStatSlot
        {
            get { return this._CurrentStatSlot; }
            private set
            {
                if (this._CurrentStatSlot == value)
                {
                    return;
                }

                var oldSlot = this._CurrentStatSlot as System.ComponentModel.INotifyPropertyChanged;
                if (oldSlot != null)
                {
                    oldSlot.PropertyChanged -= this.OnCurrentStatSlotChanged;
                }

                this._CurrentStatSlot = value;

                var newSlot = value as System.ComponentModel.INotifyPropertyChanged;
                if (newSlot != null)
                {
                    newSlot.PropertyChanged += this.OnCurrentStatSlotChanged;
                }

                this.NotifyOfPropertyChange(nameof(CurrentStatSlot));
                this.NotifyOfPropertyChange(nameof(CurrentStatTitle));
                this.NotifyOfPropertyChange(nameof(HasCurrentStat));
            }
        }

        public bool HasCurrentStat
        {
            get { return this._CurrentStatSlot != null; }
        }

        public string CurrentStatTitle
        {
            get
            {
                if (this._CurrentStatSlot == null)
                {
                    return "Stat Card";
                }

                return this._CurrentStatSlot.DisplayName + " · " +
                    (this._CurrentStatFromBackpack == true ? "Backpack" : "Bank");
            }
        }

        private void OnCurrentStatSlotChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            // Part edits can rename the gear; keep the card
            // header honest.
            this.NotifyOfPropertyChange(nameof(CurrentStatTitle));
        }

        private void OnSelectionChanged(bool fromBackpack)
        {
            // Selecting gear on a side makes that side the active
            // panel for the unified bar (2026-12-05).
            this.SetActivePanel(fromBackpack == false);

            var slot = fromBackpack == true
                ? this._Backpack?.SelectedSlot as IBaseSlotViewModel
                : this._Bank?.SelectedSlot;
            if (slot != null)
            {
                this._CurrentStatFromBackpack = fromBackpack;
                this.CurrentStatSlot = slot;
                this.NotifyOfPropertyChange(nameof(CurrentStatTitle));
                return;
            }

            // Selection cleared on that side: fall back to the
            // other side's selection, if it has one.
            if (this._CurrentStatFromBackpack == fromBackpack)
            {
                var other = fromBackpack == true
                    ? this._Bank?.SelectedSlot
                    : this._Backpack?.SelectedSlot as IBaseSlotViewModel;
                this._CurrentStatFromBackpack = fromBackpack == false;
                this.CurrentStatSlot = other;
                this.NotifyOfPropertyChange(nameof(CurrentStatTitle));
            }
        }

        [Import(typeof(HybridViewModel))]
        public HybridViewModel Hybrid { get; set; }

        [Import(typeof(TJRecommendationsViewModel))]
        public TJRecommendationsViewModel TJRecommendations { get; set; }

        [Import(typeof(SearchSavesViewModel))]
        public SearchSavesViewModel SearchSaves { get; set; }

        [Import(typeof(InventoryExtrasViewModel))]
        public InventoryExtrasViewModel Extras { get; set; }

        // ---- Unified bar (2026-12-05, Terry) ----
        // One eight-button bar over both panels: New Weapon, New
        // Item, Gear, Slots, Sync Parts, Sync All, TJ's Presets,
        // Disable Sanity Checker. The bar acts on the active
        // panel — the side last clicked or selected in — and the
        // active panel wears the highlight. The bar binds to
        // ActivePanelVm; the Backpack and Bank view models share
        // property names, so one bar serves both. Left-click is
        // the primary action, right-click configures (Add All
        // for New, kind/type/aspect/scope for Sync Parts).

        private bool _ActivePanelIsBank;

        public bool ActivePanelIsBank
        {
            get { return this._ActivePanelIsBank; }
            private set
            {
                if (this._ActivePanelIsBank != value)
                {
                    this._ActivePanelIsBank = value;
                    this.NotifyOfPropertyChange(nameof(ActivePanelIsBank));
                    this.NotifyOfPropertyChange(nameof(ActivePanelVm));
                    this.NotifyOfPropertyChange(nameof(ActivePanelName));
                }
            }
        }

        public object ActivePanelVm
        {
            get
            {
                return this._ActivePanelIsBank == true
                    ? (object)this._Bank
                    : this._Backpack;
            }
        }

        public string ActivePanelName
        {
            get { return this._ActivePanelIsBank == true ? "Bank" : "Backpack"; }
        }

        public void SetActivePanel(bool isBank)
        {
            this.ActivePanelIsBank = isBank;
        }

        // The Sync Parts configure popup (right-click). The Add
        // All popups ride on the panel view models' own open
        // flags, like before.
        private bool _SyncConfigIsOpen;

        public bool SyncConfigIsOpen
        {
            get { return this._SyncConfigIsOpen; }
            set
            {
                if (this._SyncConfigIsOpen != value)
                {
                    this._SyncConfigIsOpen = value;
                    this.NotifyOfPropertyChange(nameof(SyncConfigIsOpen));
                }
            }
        }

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

        // ---- Inventory layouts (Settings choice) ----

        public const int LayoutPicker = 0;
        public const int LayoutPanels = 1;
        public const int LayoutWorkspace = 2;

        private int _LayoutIndex = LayoutPicker;

        public int LayoutIndex
        {
            get { return this._LayoutIndex; }
            set
            {
                if (this._LayoutIndex != value)
                {
                    this._LayoutIndex = value;
                    this.NotifyOfPropertyChange(nameof(LayoutIndex));
                    this.NotifyOfPropertyChange(nameof(IsLayoutA));
                    this.NotifyOfPropertyChange(nameof(IsLayoutB));
                    this.NotifyOfPropertyChange(nameof(IsLayoutC));
                    this.NotifyOfPropertyChange(nameof(ShowIntro));
                    this.ApplyOverlayDetails();
                }
            }
        }

        public bool IsLayoutA
        {
            get { return this._LayoutIndex == LayoutPicker; }
        }

        public bool IsLayoutB
        {
            get { return this._LayoutIndex == LayoutPanels; }
        }

        public bool IsLayoutC
        {
            get { return this._LayoutIndex == LayoutWorkspace; }
        }

        private void ApplyOverlayDetails()
        {
            bool overlay = this._LayoutIndex == LayoutWorkspace;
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
                    // Single-panel views pin the active panel to
                    // the side on screen.
                    if (this._ViewIndex == ViewBank)
                    {
                        this.SetActivePanel(true);
                    }
                    else if (this._ViewIndex == ViewBackpack)
                    {
                        this.SetActivePanel(false);
                    }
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
                return this._LayoutIndex != LayoutPicker ||
                       this.IsListsView == true;
            }
        }

        // ---- Collapsible panels (layout B) ----

        private bool _BackpackPanelExpanded = true;

        public bool BackpackPanelExpanded
        {
            get { return this._BackpackPanelExpanded; }

            set
            {
                if (this._BackpackPanelExpanded == value)
                {
                    return;
                }

                this._BackpackPanelExpanded = value;
                this.NotifyOfPropertyChange(nameof(BackpackPanelExpanded));
                this.NotifyOfPropertyChange(nameof(ShowTransferRow));
            }
        }

        private bool _BankPanelExpanded = true;

        public bool BankPanelExpanded
        {
            get { return this._BankPanelExpanded; }

            set
            {
                if (this._BankPanelExpanded == value)
                {
                    return;
                }

                this._BankPanelExpanded = value;
                this.NotifyOfPropertyChange(nameof(BankPanelExpanded));
                this.NotifyOfPropertyChange(nameof(ShowTransferRow));
            }
        }

        // The transfer buttons move items between the two lists,
        // so they belong to the panels: with both folded away
        // they fold too instead of floating between two closed
        // headers (Terry's screenshot, 2026-12-03).
        public bool ShowTransferRow
        {
            get { return this._BackpackPanelExpanded || this._BankPanelExpanded; }
        }

        // Workspace tool buttons + back.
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

        // Workspace slide-over details.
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

            // Follow the Settings choice live (2026-12-03): the
            // layout picker in Settings applies right away.
            this.LayoutIndex = SettingsViewModel.CurrentInventoryLayout;
            if (SettingsViewModel.Current != null)
            {
                SettingsViewModel.Current.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(SettingsViewModel.InventoryLayout))
                    {
                        this.LayoutIndex = SettingsViewModel.CurrentInventoryLayout;
                    }
                };
            }
        }
    }
}
