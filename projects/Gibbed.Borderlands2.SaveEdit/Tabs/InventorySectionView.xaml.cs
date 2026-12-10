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

// Added 2026-12-03 (TJRitz fork): Inventory section hosting +
// drag-and-drop between the Backpack and Bank lists. A drag starts
// after the pointer moves past the system threshold with the left
// button held on a row; dropping on the other list moves that one
// item through the same per-slot transfer the buttons use.
//
// Inventory layouts (2026-12-03): the three layouts share
// the same hosted views (SectionHost caches one view per view
// model), so switching layouts detaches every host and
// re-hosts the panels into the active layout. Drag wiring rides
// on the list elements themselves and survives re-hosting.

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class InventorySectionView : UserControl
    {
        private Point _DragStart;
        private readonly HashSet<ListView> _WiredLists = new HashSet<ListView>();
        private bool _LayoutHooked;

        public InventorySectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) => this.HostSections();
        }

        private ContentControl[] AllHosts
        {
            get
            {
                return new[]
                {
                    this.ABackpackHost, this.ABankHost, this.AHybridHost,
                    this.ATJHost, this.AExtrasHost, this.ASearchHost,
                    this.BBackpackHost, this.BBankHost, this.BHybridHost,
                    this.BTJHost, this.BExtrasHost, this.BSearchHost,
                    this.CBackpackHost, this.CBankHost, this.CHybridHost,
                    this.CTJHost, this.CExtrasHost, this.CSearchHost,
                };
            }
        }

        private void HostSections()
        {
            var model = this.DataContext as InventorySectionViewModel;
            if (model == null)
            {
                return;
            }

            model.HookSelectionNotifications();

            if (this._LayoutHooked == false)
            {
                this._LayoutHooked = true;
                model.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(InventorySectionViewModel.LayoutIndex))
                    {
                        this.HostSections();
                    }
                };
            }

            foreach (var host in this.AllHosts)
            {
                host.Content = null;
            }

            ContentControl backpackHost;
            ContentControl bankHost;
            ContentControl hybridHost;
            ContentControl tjHost;
            ContentControl extrasHost;
            ContentControl searchHost;

            switch (model.LayoutIndex)
            {
                case InventorySectionViewModel.LayoutPanels:
                    backpackHost = this.BBackpackHost;
                    bankHost = this.BBankHost;
                    hybridHost = this.BHybridHost;
                    tjHost = this.BTJHost;
                    extrasHost = this.BExtrasHost;
                    searchHost = this.BSearchHost;
                    break;
                case InventorySectionViewModel.LayoutWorkspace:
                    backpackHost = this.CBackpackHost;
                    bankHost = this.CBankHost;
                    hybridHost = this.CHybridHost;
                    tjHost = this.CTJHost;
                    extrasHost = this.CExtrasHost;
                    searchHost = this.CSearchHost;
                    break;
                default:
                    backpackHost = this.ABackpackHost;
                    bankHost = this.ABankHost;
                    hybridHost = this.AHybridHost;
                    tjHost = this.ATJHost;
                    extrasHost = this.AExtrasHost;
                    searchHost = this.ASearchHost;
                    break;
            }

            SectionHost.Host(backpackHost, model.Backpack);
            SectionHost.Host(bankHost, model.Bank);
            SectionHost.Host(hybridHost, model.Hybrid);
            SectionHost.Host(tjHost, model.TJRecommendations);
            SectionHost.Host(extrasHost, model.Extras);
            SectionHost.Host(searchHost, model.SearchSaves);

            // 1.4.1: the workspace layout's item-detail overlays
            // host through SectionHost too (guarded, error card on
            // failure) instead of Caliburn's View.Model binding,
            // whose failures escaped as unhandled dialogs.
            this.HostDetailOverlays(model);

            this.WireDragDrop(backpackHost, isBackpack: true);
            this.WireDragDrop(bankHost, isBackpack: false);
            this.WirePanelActivation(backpackHost, isBank: false);
            this.WirePanelActivation(bankHost, isBank: true);
        }

        private BackpackViewModel _DetailBackpackModel;
        private BankViewModel _DetailBankModel;

        private void HostDetailOverlays(InventorySectionViewModel model)
        {
            if (this._DetailBackpackModel != model.Backpack)
            {
                if (this._DetailBackpackModel != null)
                {
                    this._DetailBackpackModel.PropertyChanged -= this.OnDetailSelectionChanged;
                }

                this._DetailBackpackModel = model.Backpack;
                if (this._DetailBackpackModel != null)
                {
                    this._DetailBackpackModel.PropertyChanged += this.OnDetailSelectionChanged;
                }
            }

            if (this._DetailBankModel != model.Bank)
            {
                if (this._DetailBankModel != null)
                {
                    this._DetailBankModel.PropertyChanged -= this.OnDetailSelectionChanged;
                }

                this._DetailBankModel = model.Bank;
                if (this._DetailBankModel != null)
                {
                    this._DetailBankModel.PropertyChanged += this.OnDetailSelectionChanged;
                }
            }

            SectionHost.HostDetail(
                this.BackpackDetailHost,
                model.Backpack == null ? null : model.Backpack.SelectedSlot);
            SectionHost.HostDetail(
                this.BankDetailHost,
                model.Bank == null ? null : model.Bank.SelectedSlot);
        }

        private void OnDetailSelectionChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(BackpackViewModel.SelectedSlot) &&
                string.IsNullOrEmpty(e.PropertyName) == false)
            {
                return;
            }

            var model = this.DataContext as InventorySectionViewModel;
            if (model != null)
            {
                this.HostDetailOverlays(model);
            }
        }

        // Unified bar (2026-12-05): clicking anywhere in a panel
        // makes it the active panel the bar acts on. Selection
        // changes do the same through the view model.
        private readonly HashSet<ContentControl> _WiredHosts = new HashSet<ContentControl>();

        private void WirePanelActivation(ContentControl host, bool isBank)
        {
            if (this._WiredHosts.Contains(host) == true)
            {
                return;
            }
            this._WiredHosts.Add(host);

            host.PreviewMouseDown += (s, e) =>
            {
                var model = this.DataContext as InventorySectionViewModel;
                model?.SetActivePanel(isBank);
            };
        }

        // Right-click New Weapon: Add All Weapons panel for the
        // active panel (left-click keeps the set picker).
        private void OnBarNewWeaponRightClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            this.BarNewWeapon.IsOpen = false;
            var model = this.DataContext as InventorySectionViewModel;
            if (model?.Backpack != null && model.ActivePanelIsBank == false)
            {
                model.Backpack.AddAllDropDownIsOpen = true;
            }
            else if (model?.Bank != null)
            {
                model.Bank.AddAllDropDownIsOpen = true;
            }
        }

        // Right-click New Item: Add All Items panel.
        private void OnBarNewItemRightClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            this.BarNewItem.IsOpen = false;
            var model = this.DataContext as InventorySectionViewModel;
            if (model?.Backpack != null && model.ActivePanelIsBank == false)
            {
                model.Backpack.AddAllItemsDropDownIsOpen = true;
            }
            else if (model?.Bank != null)
            {
                model.Bank.AddAllItemsDropDownIsOpen = true;
            }
        }

        // Right-click Sync Parts: the configure popup (kind,
        // type, part, scope). Left-click executes via the
        // Caliburn action on the button.
        private void OnBarSyncPartsRightClick(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            var model = this.DataContext as InventorySectionViewModel;
            if (model != null)
            {
                model.SyncConfigIsOpen = true;
            }
        }

        // Sync All: the click opens the cap menu (same as the old
        // panel buttons — the cap is picked every time).
        private void OnBarSyncAllClick(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.ContextMenu != null)
            {
                // The cap menu lives outside the visual tree, so
                // hand it the active panel's view model explicitly
                // (its bindings need it).
                button.ContextMenu.DataContext = button.DataContext;
                button.ContextMenu.PlacementTarget = button;
                // Keep the cap menu fully inside the window: the
                // Sync All button sits near the right edge, and the
                // default bottom placement let the menu run past it
                // (Terry's Dec 10 2026 sweep catch). Same clamp the
                // dropdown fix applies to combo popups.
                button.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Custom;
                button.ContextMenu.CustomPopupPlacementCallback = (popupSize, targetSize, offset) =>
                {
                    double shift = 0;
                    var window = System.Windows.Window.GetWindow(button);
                    if (window != null)
                    {
                        var buttonScreen = button.PointToScreen(new System.Windows.Point(0, 0));
                        var windowScreen = window.PointToScreen(new System.Windows.Point(0, 0));
                        double buttonX = buttonScreen.X - windowScreen.X;
                        double overflow = buttonX + popupSize.Width - (window.ActualWidth - 8);
                        if (overflow > 0) shift = -overflow;
                    }
                    return new[] { new System.Windows.Controls.Primitives.CustomPopupPlacement(new System.Windows.Point(shift, targetSize.Height), System.Windows.Controls.Primitives.PopupPrimaryAxis.Vertical) };
                };
                button.ContextMenu.IsOpen = true;
            }
        }

        // Outside-click close for the StaysOpen bar popups (Add
        // All x2, Sync config): a click that lands outside the
        // open panels and outside the bar closes them. Clicks
        // inside a panel (including its combo popups, which live
        // in their own popup roots) keep it open — combo popup
        // clicks tunnel through the window, not this control,
        // so they never reach here as inside clicks; the combo
        // check below covers the combo itself.
        protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
        {
            base.OnPreviewMouseDown(e);

            var model = this.DataContext as InventorySectionViewModel;
            if (model == null)
            {
                return;
            }

            var source = e.OriginalSource as DependencyObject;
            if (source == null ||
                this.IsInside(source, this.AddAllWeaponsPanel) ||
                this.IsInside(source, this.AddAllItemsPanel) ||
                this.IsInside(source, this.SyncConfigPanel) ||
                this.IsInside(source, this.UnifiedBar))
            {
                return;
            }

            if (model.Backpack != null)
            {
                model.Backpack.AddAllDropDownIsOpen = false;
                model.Backpack.AddAllItemsDropDownIsOpen = false;
            }
            if (model.Bank != null)
            {
                model.Bank.AddAllDropDownIsOpen = false;
                model.Bank.AddAllItemsDropDownIsOpen = false;
            }
            model.SyncConfigIsOpen = false;
        }

        private bool IsInside(DependencyObject source, DependencyObject root)
        {
            var current = source;
            while (current != null)
            {
                if (current == root)
                {
                    return true;
                }

                current = current is Visual || current is Visual3D
                    ? VisualTreeHelper.GetParent(current)
                    : LogicalTreeHelper.GetParent(current);
            }

            return false;
        }

        private void WireDragDrop(ContentControl host, bool isBackpack)
        {
            var view = host.Content as FrameworkElement;
            var list = view?.FindName("SlotList") as ListView;
            if (list == null || this._WiredLists.Contains(list) == true)
            {
                return;
            }
            this._WiredLists.Add(list);

            list.AllowDrop = true;
            list.PreviewMouseLeftButtonDown += (s, e) =>
            {
                this._DragStart = e.GetPosition(null);
            };
            list.PreviewMouseMove += (s, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    return;
                }

                var position = e.GetPosition(null);
                if (Math.Abs(position.X - this._DragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(position.Y - this._DragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
                {
                    return;
                }

                try
                {
                    var item = FindAncestor<ListViewItem>(e.OriginalSource as DependencyObject);
                    var slot = item?.DataContext;
                    if (slot == null)
                    {
                        return;
                    }

                    var data = new DataObject(isBackpack ? "BackpackSlot" : "BankSlot", slot);
                    DragDrop.DoDragDrop(list, data, DragDropEffects.Move);
                }
                catch (Exception ex)
                {
                    // Dragging is a convenience — the transfer
                    // buttons do the same job — so a surprise in
                    // drag wiring must never take the editor
                    // down (the Run crash, 2026-12-03).
                    ErrorLog.Log("Drag start failed", ex);
                }
            };
            list.DragOver += (s, e) =>
            {
                var wanted = isBackpack ? "BankSlot" : "BackpackSlot";
                e.Effects = e.Data.GetDataPresent(wanted) ? DragDropEffects.Move : DragDropEffects.None;
                e.Handled = true;
            };
            list.Drop += (s, e) =>
            {
                var model = this.DataContext as InventorySectionViewModel;
                if (model == null)
                {
                    return;
                }

                if (isBackpack == true)
                {
                    var slot = e.Data.GetData("BankSlot") as IBaseSlotViewModel;
                    if (slot != null)
                    {
                        model.Bank.TransferSlotToBackpack(slot);
                    }
                }
                else
                {
                    var slot = e.Data.GetData("BackpackSlot") as IBackpackSlotViewModel;
                    if (slot != null)
                    {
                        model.Backpack.TransferSlotToBank(slot);
                    }
                }

                e.Handled = true;
            };
        }

        private static T FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T match)
                {
                    return match;
                }

                // Mouse OriginalSource is often a Run inside a
                // TextBlock — not a Visual, and
                // VisualTreeHelper.GetParent throws on it
                // (Terry's crash, 2026-12-03). Non-visuals climb
                // the logical tree until a Visual takes over.
                current = current is Visual || current is Visual3D
                    ? VisualTreeHelper.GetParent(current)
                    : LogicalTreeHelper.GetParent(current);
            }

            return null;
        }
    }
}
