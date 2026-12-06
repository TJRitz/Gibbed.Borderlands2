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

// Modified 2026-11-29 (TJRitz fork): the Updates tab now checks for new
// versions and installs them. The network work runs on a background
// thread so the UI never freezes; the results come back through the
// dispatcher. A failed check or download only ever shows a status line —
// it never throws and never touches saves or settings.

using System;
using System.ComponentModel.Composition;
using System.Threading;
using System.Windows;
using Caliburn.Micro;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(AboutViewModel))]
    internal class AboutViewModel : PropertyChangedBase
    {
        private string _UpdateStatus = string.Empty;
        private bool _IsUpdateAvailable;
        private bool _Checking;
        private bool _Updating;
        private string _DownloadUrl;
        private string _LatestTag;

        // Added 2026-12-03 (TJRitz fork): the Error Log lives on
        // the Updates page now (grouped sections).
        [Import(typeof(ErrorLogViewModel))]
        public ErrorLogViewModel ErrorLog { get; set; }

        [ImportingConstructor]
        public AboutViewModel()
        {
        }

        public string CurrentVersionText
        {
            get { return "You are on version " + AppInfo.EffectiveVersion; }
        }

        public string UpdateStatus
        {
            get { return this._UpdateStatus; }
            set
            {
                if (this._UpdateStatus != value)
                {
                    this._UpdateStatus = value;
                    this.NotifyOfPropertyChange(nameof(UpdateStatus));
                }
            }
        }

        public bool IsUpdateAvailable
        {
            get { return this._IsUpdateAvailable; }
            set
            {
                if (this._IsUpdateAvailable != value)
                {
                    this._IsUpdateAvailable = value;
                    this.NotifyOfPropertyChange(nameof(IsUpdateAvailable));
                    this.NotifyOfPropertyChange(nameof(CanUpdateNow));
                }
            }
        }

        public bool CanCheckForUpdates
        {
            get { return this._Checking == false && this._Updating == false; }
        }

        public bool CanUpdateNow
        {
            get { return this._IsUpdateAvailable == true && this._Updating == false; }
        }

        public void CheckForUpdates()
        {
            if (this._Checking == true)
            {
                return;
            }

            this._Checking = true;
            this.NotifyOfPropertyChange(nameof(CanCheckForUpdates));
            this.UpdateStatus = "Checking for updates...";

            var thread = new Thread(() =>
            {
                var info = AutoUpdater.CheckForUpdate();
                Application.Current.Dispatcher.BeginInvoke(new System.Action(() =>
                {
                    this._Checking = false;
                    this.NotifyOfPropertyChange(nameof(CanCheckForUpdates));

                    if (info == null)
                    {
                        this.IsUpdateAvailable = false;
                        this.UpdateStatus = "Could not check for updates.";
                        return;
                    }

                    if (AutoUpdater.IsNewer(info.Tag) == false)
                    {
                        this.IsUpdateAvailable = false;
                        this.UpdateStatus = "You are up to date.";
                        return;
                    }

                    this._DownloadUrl = info.DownloadUrl;
                    this._LatestTag = info.Tag;
                    this.IsUpdateAvailable = true;
                    this.UpdateStatus = "Version " + AutoUpdater.DisplayVersion(info.Tag) + " is available.";
                }));
            });
            thread.IsBackground = true;
            thread.Start();
        }

        // Added 2026-11-30 (TJRitz fork): the silent startup check.
        // Same network call as the manual check, but it only touches the
        // status line when a new version is actually available - "up to
        // date" and "could not check" stay silent, so launch stays quiet.
        // The Updates tab manual check still works exactly as before.
        public void CheckForUpdatesOnStartup()
        {
            if (this._Checking == true)
            {
                return;
            }

            this._Checking = true;
            this.NotifyOfPropertyChange(nameof(CanCheckForUpdates));

            var thread = new Thread(() =>
            {
                var info = AutoUpdater.CheckForUpdate();
                Application.Current.Dispatcher.BeginInvoke(new System.Action(() =>
                {
                    this._Checking = false;
                    this.NotifyOfPropertyChange(nameof(CanCheckForUpdates));

                    if (info == null)
                    {
                        return;
                    }

                    if (AutoUpdater.IsNewer(info.Tag) == false)
                    {
                        return;
                    }

                    this._DownloadUrl = info.DownloadUrl;
                    this._LatestTag = info.Tag;
                    this.IsUpdateAvailable = true;
                    this.UpdateStatus = "Version " + AutoUpdater.DisplayVersion(info.Tag) + " is available.";

                    // Auto-install (2026-12-03): the setting makes the
                    // startup check finish the job on its own.
                    if (SettingsViewModel.CurrentAutoInstallUpdates == true)
                    {
                        this.UpdateNow();
                    }
                }));
            });
            thread.IsBackground = true;
            thread.Start();
        }

        public void UpdateNow()
        {
            if (this._Updating == true || string.IsNullOrEmpty(this._DownloadUrl) == true)
            {
                return;
            }

            this._Updating = true;
            this.NotifyOfPropertyChange(nameof(CanCheckForUpdates));
            this.NotifyOfPropertyChange(nameof(CanUpdateNow));
            this.UpdateStatus = "Downloading update...";

            string downloadUrl = this._DownloadUrl;
            string newVersion = AutoUpdater.DisplayVersion(this._LatestTag);
            var thread = new Thread(() =>
            {
                bool ready = AutoUpdater.DownloadAndInstall(downloadUrl, newVersion);
                Application.Current.Dispatcher.BeginInvoke(new System.Action(() =>
                {
                    if (ready == false)
                    {
                        this._Updating = false;
                        this.NotifyOfPropertyChange(nameof(CanCheckForUpdates));
                        this.NotifyOfPropertyChange(nameof(CanUpdateNow));
                        this.UpdateStatus = "Update failed. Please try again, or download the new version from GitHub.";
                        return;
                    }

                    // The batch file swaps the exe in after the app exits.
                    Application.Current.Shutdown();
                }));
            });
            thread.IsBackground = true;
            thread.Start();
        }
    }
}
