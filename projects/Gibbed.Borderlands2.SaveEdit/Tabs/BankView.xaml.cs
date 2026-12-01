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

using System.Windows;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class BankView
    {
        public BankView()
        {
            this.InitializeComponent();
            GroupedListVirtualization.Attach(this.SlotList);

            // The Sync All cap menu lives outside the visual tree, so
            // hand it the view model explicitly; its bindings (cap
            // label, playthrough checks, OP slider) need it.
            this.DataContextChanged += (sender, e) =>
            {
                this.SyncAllMenu.DataContext = this.DataContext;
            };
        }

        // Sync All left-click, wired explicitly (the name-based
        // convention plus a bound ContextMenu.IsOpen left the
        // button dead in build #203). The view model syncs right
        // away when a cap is saved; on the first-ever click it
        // asks for the cap menu instead, opened here directly.
        // Right-click opens the same menu natively.
        private void SyncAll_Click(object sender, RoutedEventArgs e)
        {
            var viewModel = this.DataContext as BankViewModel;
            if (viewModel == null)
            {
                return;
            }

            if (viewModel.SyncAll() == true)
            {
                this.SyncAllMenu.PlacementTarget = this.SyncAllButton;
                this.SyncAllMenu.IsOpen = true;
            }
        }
    }
}
