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

// Mission tab — added 2026-11-29 for the TJRitz fork (mission tab #127,
// mission checkboxes/delete #7).

using System.Windows;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class MissionView
    {
        public MissionView()
        {
            this.InitializeComponent();
        }

        // The four per-playthrough buttons are plain Click handlers,
        // not Caliburn.Micro actions (2026-12-03). Two CM routes failed
        // in the field: the Action.Target pin stuck on the first
        // playthrough (CM caches the resolved target), and the
        // $dataContext route never fired at all — Terry's test had all
        // four buttons dead on Normal, TVHM and UVHM alike. A Click
        // handler cannot misfire that way: the button's DataContext is
        // the on-screen playthrough view model (the same context the
        // mission checkboxes bind to), read at click time, and the
        // view's DataContext is the MissionViewModel that owns the
        // forwarding methods. The view model still falls back to its
        // SelectedPlaythrough if the button context ever comes up
        // empty, so a click always lands on the visible tab.
        private MissionPlaythroughViewModel PlaythroughFrom(object sender)
        {
            var element = sender as FrameworkElement;
            return element == null
                ? null
                : element.DataContext as MissionPlaythroughViewModel;
        }

        private MissionViewModel ViewModel
        {
            get { return this.DataContext as MissionViewModel; }
        }

        private void OnDeleteTickedClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.ViewModel;
            if (viewModel != null)
            {
                viewModel.DoDeleteTicked(this.PlaythroughFrom(sender));
            }
        }

        private void OnTickAllClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.ViewModel;
            if (viewModel != null)
            {
                viewModel.DoTickAll(this.PlaythroughFrom(sender));
            }
        }

        private void OnUntickAllClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.ViewModel;
            if (viewModel != null)
            {
                viewModel.DoUntickAll(this.PlaythroughFrom(sender));
            }
        }

        private void OnClearPendingRewardsClick(object sender, RoutedEventArgs e)
        {
            var viewModel = this.ViewModel;
            if (viewModel != null)
            {
                viewModel.DoClearPendingRewards(this.PlaythroughFrom(sender));
            }
        }
    }
}
