/* Borderlands 2 Save Editor -- TJRitz fork addition (2026-12-02).
 *
 * Save Library sidebar view model.
 *
 * This is a new file written for the fork, not part of the original
 * software. Based on Gibbed's Borderlands 2 Save Editor
 * (Copyright (c) 2019 Rick), released under the zlib license:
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

// Added 2026-12-02 (TJRitz fork): the Save Library sidebar
// (Terry's ask). The panel slides out on the left when the
// editor opens, lists every save it found grouped by game —
// each row describing its character (name, class, level,
// equipped gear by name) — and one click opens that save
// through the shell's normal open path, then the panel closes
// so the editor gets the full window. The little arrow at the
// top of the sidebar strip reopens it for the next pick.
//
// Open/closed memory (Terry's rule): the arrow toggle is the
// remembered choice — it persists and decides how the next
// launch starts. Picking a save closes the panel for that
// session only; it does not overwrite the remembered choice,
// so the next launch still slides the panel out ready to pick.
//
// Scanning mirrors Search Saves: small chunks on the
// dispatcher (a few files per step), rows appear as they are
// described, and the scanner's per-file cache makes rescans
// instant. The constructor does no game-data work (builds
// #251/#252) — it only reads settings and schedules the first
// scan; describing happens on the dispatcher after startup.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using System.Linq;
using System.Threading;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(SaveLibraryViewModel))]
    internal class SaveLibraryViewModel : TjPropertyChangedBase
    {
        #region Fields
        private readonly SaveLibraryScanner _Scanner = new SaveLibraryScanner();
        private readonly ObservableCollection<SaveLibraryGroup> _Groups =
            new ObservableCollection<SaveLibraryGroup>();
        private readonly ObservableCollection<string> _CustomFolders =
            new ObservableCollection<string>();
        private readonly List<SaveLibraryEntry> _Entries = new List<SaveLibraryEntry>();

        private bool _IsOpen;
        private bool _IsScanning;
        private bool _ScanFinished;
        private string _StatusText = "Looking for your saves...";
        private string _CurrentlyOpenPath;

        // Scan state machine (UI thread only), same shape as
        // Search Saves'.
        private List<string> _PendingFiles = new List<string>();
        private int _FileIndex;
        private bool _StepScheduled;
        private int _DiscoveryGeneration;
        #endregion

        // Raised when a row is clicked; the shell opens the save
        // through the same path as the Open button.
        public event System.Action<string> OpenSaveRequested;

        public SaveLibraryViewModel()
        {
            this.OpenEntryCommand = new TjDelegateCommand<SaveLibraryEntry>(this.OpenEntry);
            this.RemoveFolderCommand = new TjDelegateCommand<string>(this.RemoveFolder);
            this._IsOpen = SettingsViewModel.CurrentSaveLibraryOpen;
            foreach (var folder in SettingsViewModel.CurrentSaveLibraryFolders)
            {
                this._CustomFolders.Add(folder);
            }

            // First scan runs after startup, not in the
            // constructor (no game-data work here).
            if (Application.Current != null)
            {
                Application.Current.Dispatcher.BeginInvoke(
                    DispatcherPriority.Background,
                    new System.Action(this.Refresh));
            }
        }

        #region Properties
        // Row buttons bind these commands with the row as the
        // parameter (the Backpack tab's template-button pattern;
        // Caliburn actions inside nested templates would have
        // to hunt for the view model).
        public ICommand OpenEntryCommand { get; private set; }
        public ICommand RemoveFolderCommand { get; private set; }

        public ObservableCollection<SaveLibraryGroup> Groups
        {
            get { return this._Groups; }
        }

        public ObservableCollection<string> CustomFolders
        {
            get { return this._CustomFolders; }
        }

        public bool HasCustomFolders
        {
            get { return this._CustomFolders.Count > 0; }
        }

        public bool IsOpen
        {
            get { return this._IsOpen; }
            private set
            {
                if (this._IsOpen != value)
                {
                    this._IsOpen = value;
                    this.NotifyOfPropertyChange(nameof(IsOpen));
                }
            }
        }

        public bool IsScanning
        {
            get { return this._IsScanning; }
            private set
            {
                if (this._IsScanning != value)
                {
                    this._IsScanning = value;
                    this.NotifyOfPropertyChange(nameof(IsScanning));
                    this.NotifyOfPropertyChange(nameof(CanRefresh));
                    this.NotifyOfPropertyChange(nameof(ShowEmptyState));
                }
            }
        }

        public bool CanRefresh
        {
            get { return this._IsScanning == false; }
        }

        public string StatusText
        {
            get { return this._StatusText; }
            private set
            {
                if (this._StatusText != value)
                {
                    this._StatusText = value;
                    this.NotifyOfPropertyChange(nameof(StatusText));
                }
            }
        }

        public bool HasEntries
        {
            get { return this._Entries.Count > 0; }
        }

        // Nothing found anywhere: the panel explains and offers
        // the folder picker instead of showing a blank list.
        public bool ShowEmptyState
        {
            get
            {
                return this._ScanFinished == true &&
                       this._IsScanning == false &&
                       this._Entries.Count == 0;
            }
        }
        #endregion

        #region Actions
        // The arrow at the top of the sidebar strip. This is
        // the remembered choice: it persists across launches.
        public void ToggleLibrary()
        {
            this.IsOpen = this._IsOpen == false;
            SettingsViewModel.SetSaveLibraryOpen(this._IsOpen);
        }

        // One click on a row: open that save (the shell runs
        // the same loader as the Open button, guards and all),
        // then close the panel so the editor gets the full
        // window. Session-only close — the remembered
        // open/closed choice is untouched.
        public void OpenEntry(SaveLibraryEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.FilePath) == true)
            {
                return;
            }

            var handler = this.OpenSaveRequested;
            if (handler != null)
            {
                handler(entry.FilePath);
            }
            this.IsOpen = false;
        }

        public new async void Refresh()
        {
            if (this._IsScanning == true)
            {
                return;
            }

            // Discovery is pure file-system work, so it runs in
            // the background; describing stays on the UI thread
            // in chunks because it consults the active game's
            // data set. The generation guard drops a stale
            // discovery if a newer refresh superseded it.
            var generation = ++this._DiscoveryGeneration;
            var folders = this._CustomFolders.ToList();
            this.IsScanning = true;
            this.StatusText = "Looking for your saves...";
            List<string> files;
            try
            {
                files = await TjAsyncIO.RunBackgroundAsync(
                    () => this._Scanner.DiscoverFiles(folders),
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Save Library discovery failed", ex);
                files = new List<string>();
            }
            if (generation != this._DiscoveryGeneration)
            {
                return;
            }

            this._PendingFiles = files;
            this._FileIndex = 0;
            this._Entries.Clear();
            this.RebuildGroups();
            this.StatusText = this._PendingFiles.Count == 0
                ? "No saves found yet."
                : "Looking through your saves...";
            this.ScheduleStep();
        }

        // The editor just wrote this save: re-read its row (the
        // cache entry is stale) without disturbing the rest.
        public void RefreshEntry(string path)
        {
            this._Scanner.Invalidate(path);
            this.Refresh();
        }

        // Points the library at a folder the user picked (saves
        // that live somewhere else). Remembered across launches.
        public void ChooseFolder()
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Pick the folder your saves live in";
                dialog.ShowNewFolderButton = false;

                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                {
                    return;
                }

                var folder = dialog.SelectedPath;
                if (string.IsNullOrEmpty(folder) == true ||
                    this._CustomFolders.Contains(folder) == true)
                {
                    return;
                }

                this._CustomFolders.Add(folder);
                this.NotifyOfPropertyChange(nameof(HasCustomFolders));
                SettingsViewModel.SetSaveLibraryFolders(this._CustomFolders);
                this.Refresh();
            }
        }

        public void RemoveFolder(string folder)
        {
            if (folder == null || this._CustomFolders.Remove(folder) == false)
            {
                return;
            }

            this.NotifyOfPropertyChange(nameof(HasCustomFolders));
            SettingsViewModel.SetSaveLibraryFolders(this._CustomFolders);
            this.Refresh();
        }
        #endregion

        // The shell calls this whenever the open save changes,
        // so the row for the save being edited stays marked.
        public void SetCurrentlyOpen(string path)
        {
            this._CurrentlyOpenPath = path;
            this.ApplyCurrentlyOpen();
        }

        private void ApplyCurrentlyOpen()
        {
            foreach (var entry in this._Entries)
            {
                entry.IsCurrentlyOpen =
                    string.IsNullOrEmpty(this._CurrentlyOpenPath) == false &&
                    string.Equals(
                        entry.FilePath,
                        this._CurrentlyOpenPath,
                        StringComparison.OrdinalIgnoreCase);
            }
        }

        #region Scanning
        private void ScheduleStep()
        {
            if (this._StepScheduled == true)
            {
                return;
            }

            this._StepScheduled = true;
            Application.Current.Dispatcher.BeginInvoke(
                DispatcherPriority.Background,
                new System.Action(() =>
                {
                    this._StepScheduled = false;
                    this.Step();
                }));
        }

        private void Step()
        {
            if (this._IsScanning == false)
            {
                return;
            }

            // A few files per step: cache hits are instant, a
            // fresh describe is one save read — either way the
            // UI never stalls behind the scan.
            var stop = Math.Min(this._PendingFiles.Count, this._FileIndex + 4);
            while (this._FileIndex < stop)
            {
                var path = this._PendingFiles[this._FileIndex];
                this._FileIndex++;
                try
                {
                    this._Entries.Add(this._Scanner.Describe(path));
                }
                catch (Exception ex)
                {
                    // Describe already degrades bad files to
                    // marked rows; this guards the scan itself.
                    ErrorLog.Log("Save Library could not describe: " + path, ex);
                }
            }

            this.RebuildGroups();

            if (this._FileIndex >= this._PendingFiles.Count)
            {
                this.IsScanning = false;
                this._ScanFinished = true;
                this.NotifyOfPropertyChange(nameof(ShowEmptyState));
                this.StatusText = this._Entries.Count == 0
                    ? "No saves found in the usual places."
                    : string.Format(
                        "{0} save{1} found — click one to open it.",
                        this._Entries.Count,
                        this._Entries.Count == 1 ? string.Empty : "s");
                return;
            }

            this.StatusText = string.Format(
                "Looking through your saves... {0} of {1}",
                this._FileIndex, this._PendingFiles.Count);
            this.ScheduleStep();
        }

        private void RebuildGroups()
        {
            this.ApplyCurrentlyOpen();
            var groups = SaveLibraryScanner.BuildGroups(this._Entries);
            this._Groups.Clear();
            foreach (var group in groups)
            {
                this._Groups.Add(group);
            }
            this.NotifyOfPropertyChange(nameof(HasEntries));
            this.NotifyOfPropertyChange(nameof(ShowEmptyState));
        }
        #endregion
    }
}
