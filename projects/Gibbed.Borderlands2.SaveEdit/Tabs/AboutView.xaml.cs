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

using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class AboutView
    {
        public AboutView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as AboutViewModel;
                if (model != null)
                {
                    SectionHost.Host(this.ErrorLogHost, model.ErrorLog);
                }
            };
        }

        // Links used to open with Process.Start on the URL directly, which
        // can die when the editor runs elevated: the browser can't take the
        // handoff from an elevated process, so it spins and exits without
        // opening the page. Going through Explorer hands the URL to the
        // shell in the normal user context, which always works.
        private void OnExternalLinkClick(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + e.Uri.AbsoluteUri + "\""));
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Couldn't open the link: " + ex.Message,
                    "Open link",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            e.Handled = true;
        }
    }
}
