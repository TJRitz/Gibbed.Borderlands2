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

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class InventorySectionView : UserControl
    {
        private Point _DragStart;
        private bool _DragWired;

        public InventorySectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) => this.HostSections();
        }

        private void HostSections()
        {
            var model = this.DataContext as InventorySectionViewModel;
            if (model == null)
            {
                return;
            }

            SectionHost.Host(this.BackpackHost, model.Backpack);
            SectionHost.Host(this.BankHost, model.Bank);
            SectionHost.Host(this.HybridHost, model.Hybrid);
            SectionHost.Host(this.TJRecommendationsHost, model.TJRecommendations);
            SectionHost.Host(this.ExtrasHost, model.Extras);
            SectionHost.Host(this.SearchSavesHost, model.SearchSaves);

            if (this._DragWired == false)
            {
                this._DragWired = true;
                this.WireDragDrop(this.BackpackHost, isBackpack: true);
                this.WireDragDrop(this.BankHost, isBackpack: false);
            }
        }

        private void WireDragDrop(ContentControl host, bool isBackpack)
        {
            var view = host.Content as FrameworkElement;
            var list = view?.FindName("SlotList") as ListView;
            if (list == null)
            {
                return;
            }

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

                var item = FindAncestor<ListViewItem>(e.OriginalSource as DependencyObject);
                var slot = item?.DataContext;
                if (slot == null)
                {
                    return;
                }

                var data = new DataObject(isBackpack ? "BackpackSlot" : "BankSlot", slot);
                DragDrop.DoDragDrop(list, data, DragDropEffects.Move);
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

                current = VisualTreeHelper.GetParent(current);
            }

            return null;
        }
    }
}
