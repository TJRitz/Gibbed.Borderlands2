/* Borderlands 2 Save Editor -- TJRitz fork addition (2026-12-01).
 *
 * Search Saves tab: find gear across many save files, read-only.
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

// Added 2026-12-01 (TJRitz fork): the Search Saves section
// (NAureliosV's ask — search bank/backpack across multiple saves).
// It owns no save state: SaveSearchIndexer reads the picked files
// read-only into a detached index, and this view model only holds
// that index plus the filter state. The open save is never read
// from memory and never written — search sees the files on disk,
// so unsaved edits in the open save are not included (the tab says
// so). Scanning runs in small chunks scheduled on the dispatcher
// (one file load or ~80 slot decodes per chunk), so the UI stays
// responsive and Cancel works between chunks; results appear live
// as each chunk lands. Corrupt files land in the skipped list with
// their reason instead of failing the scan. The constructor does
// no game-data work (builds #251/#252) — folder checks run in
// Refresh(), called when the section is shown.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using System.Threading;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveEdit.Games;
using Microsoft.Win32;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(SearchSavesViewModel))]
    internal class SearchSavesViewModel : TjPropertyChangedBase
    {
        private static readonly string[] _GameFilters = new[]
        {
            "All games",
            "Borderlands 2",
            "The Pre-Sequel",
        };

        private static readonly string[] _SourceFilters = new[]
        {
            "All locations",
            "Backpack",
            "Bank",
            "Equipped",
        };

        // Weapon rarities from PickerBuilder.RarityForBalance, in
        // in-game order. Items have no rarity in the game data, so
        // picking a rarity filters to weapons (the tab says so).
        private static readonly string[] _RarityFilters = new[]
        {
            "All rarities",
            "Common",
            "Uncommon",
            "Rare",
            "Epic",
            "Legendary",
            "Pearlescent",
            "Seraph",
            "Effervescent",
            "Other",
        };

        #region Fields
        private readonly List<IndexedGear> _AllItems = new List<IndexedGear>();
        private readonly ObservableCollection<IndexedGear> _Results =
            new ObservableCollection<IndexedGear>();
        private readonly ObservableCollection<SkippedSave> _Skipped =
            new ObservableCollection<SkippedSave>();

        private string _StatusText =
            "Pick a folder or save files to build the index. Search reads the files on disk — your open save is never changed, and unsaved edits aren't included.";
        private string _SourceDescription = string.Empty;
        private string _ProgressText = string.Empty;
        private bool _IsScanning;
        private int _ProgressValue;
        private int _ProgressMaximum = 1;

        private string _SearchText = string.Empty;
        private string _GameFilter = "All games";
        private string _SourceFilter = "All locations";
        private string _RarityFilter = "All rarities";
        private string _LevelMinText = string.Empty;
        private string _LevelMaxText = string.Empty;

        private IndexedGear _SelectedResult;
        private GearDetails _Details;

        // Scan state machine (UI thread only).
        private List<string> _PendingFiles = new List<string>();
        private List<string> _LastFiles;
        private int _FileIndex;
        private SaveSearchIndexer.FileIndexer _CurrentIndexer;
        private string _CurrentFileName = string.Empty;
        private bool _CancelRequested;
        private bool _StepScheduled;
        private int _FilesDone;
        private int _SavesIndexed;
        private int _UnreadableSlots;
        #endregion

        #region Properties
        public ObservableCollection<IndexedGear> Results
        {
            get { return this._Results; }
        }

        public ObservableCollection<SkippedSave> Skipped
        {
            get { return this._Skipped; }
        }

        public bool HasSkipped
        {
            get { return this._Skipped.Count > 0; }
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

        public string SourceDescription
        {
            get { return this._SourceDescription; }
            private set
            {
                if (this._SourceDescription != value)
                {
                    this._SourceDescription = value;
                    this.NotifyOfPropertyChange(nameof(SourceDescription));
                    this.NotifyOfPropertyChange(nameof(HasSource));
                }
            }
        }

        public bool HasSource
        {
            get { return string.IsNullOrEmpty(this._SourceDescription) == false; }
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
                    this.NotifyOfPropertyChange(nameof(CanScan));
                    this.NotifyOfPropertyChange(nameof(ShowNoIndexHint));
                }
            }
        }

        public bool CanScan
        {
            get { return this._IsScanning == false; }
        }

        public bool CanRescan
        {
            get
            {
                return this._IsScanning == false &&
                       this._LastFiles != null &&
                       this._LastFiles.Count > 0;
            }
        }

        public string ProgressText
        {
            get { return this._ProgressText; }
            private set
            {
                if (this._ProgressText != value)
                {
                    this._ProgressText = value;
                    this.NotifyOfPropertyChange(nameof(ProgressText));
                }
            }
        }

        public int ProgressValue
        {
            get { return this._ProgressValue; }
            private set
            {
                if (this._ProgressValue != value)
                {
                    this._ProgressValue = value;
                    this.NotifyOfPropertyChange(nameof(ProgressValue));
                }
            }
        }

        public int ProgressMaximum
        {
            get { return this._ProgressMaximum; }
            private set
            {
                if (this._ProgressMaximum != value)
                {
                    this._ProgressMaximum = value;
                    this.NotifyOfPropertyChange(nameof(ProgressMaximum));
                }
            }
        }

        public string Bl2SaveFolder
        {
            get
            {
                // The folder that actually holds saves (the
                // SteamID subfolder under SaveData), falling back
                // to the SaveData root so the button still names
                // the location when no saves exist yet.
                return SaveLibraryScanner.GameSaveFolder(GameKind.Borderlands2) ??
                    SaveLoad.GameSavePath(GameKind.Borderlands2);
            }
        }

        public bool HasBl2SaveFolder
        {
            get
            {
                return string.IsNullOrEmpty(this.Bl2SaveFolder) == false &&
                    Directory.Exists(this.Bl2SaveFolder) == true;
            }
        }

        public string TpsSaveFolder
        {
            get
            {
                return SaveLibraryScanner.GameSaveFolder(GameKind.PreSequel) ??
                    SaveLoad.GameSavePath(GameKind.PreSequel);
            }
        }

        public bool HasTpsSaveFolder
        {
            get
            {
                return string.IsNullOrEmpty(this.TpsSaveFolder) == false &&
                    Directory.Exists(this.TpsSaveFolder) == true;
            }
        }

        public string SearchText
        {
            get { return this._SearchText; }
            set
            {
                if (this._SearchText != value)
                {
                    this._SearchText = value ?? string.Empty;
                    this.NotifyOfPropertyChange(nameof(SearchText));
                    this.RefreshResults();
                }
            }
        }

        public IEnumerable<string> GameFilters
        {
            get { return _GameFilters; }
        }

        public string GameFilter
        {
            get { return this._GameFilter; }
            set
            {
                if (value == null || _GameFilters.Contains(value) == false)
                {
                    value = "All games";
                }
                if (this._GameFilter != value)
                {
                    this._GameFilter = value;
                    this.NotifyOfPropertyChange(nameof(GameFilter));
                    this.RefreshResults();
                }
            }
        }

        public IEnumerable<string> SourceFilters
        {
            get { return _SourceFilters; }
        }

        public string SourceFilter
        {
            get { return this._SourceFilter; }
            set
            {
                if (value == null || _SourceFilters.Contains(value) == false)
                {
                    value = "All locations";
                }
                if (this._SourceFilter != value)
                {
                    this._SourceFilter = value;
                    this.NotifyOfPropertyChange(nameof(SourceFilter));
                    this.RefreshResults();
                }
            }
        }

        public IEnumerable<string> RarityFilters
        {
            get { return _RarityFilters; }
        }

        public string RarityFilter
        {
            get { return this._RarityFilter; }
            set
            {
                if (value == null || _RarityFilters.Contains(value) == false)
                {
                    value = "All rarities";
                }
                if (this._RarityFilter != value)
                {
                    this._RarityFilter = value;
                    this.NotifyOfPropertyChange(nameof(RarityFilter));
                    this.RefreshResults();
                }
            }
        }

        public string LevelMinText
        {
            get { return this._LevelMinText; }
            set
            {
                if (this._LevelMinText != value)
                {
                    this._LevelMinText = value ?? string.Empty;
                    this.NotifyOfPropertyChange(nameof(LevelMinText));
                    this.RefreshResults();
                }
            }
        }

        public string LevelMaxText
        {
            get { return this._LevelMaxText; }
            set
            {
                if (this._LevelMaxText != value)
                {
                    this._LevelMaxText = value ?? string.Empty;
                    this.NotifyOfPropertyChange(nameof(LevelMaxText));
                    this.RefreshResults();
                }
            }
        }

        public string ResultCountText
        {
            get
            {
                if (this._AllItems.Count == 0)
                {
                    return string.Empty;
                }
                return string.Format(
                    "Showing {0} of {1} items", this._Results.Count, this._AllItems.Count);
            }
        }

        public bool ShowNoIndexHint
        {
            get { return this._AllItems.Count == 0 && this._IsScanning == false; }
        }

        public bool ShowNoMatches
        {
            get { return this._AllItems.Count > 0 && this._Results.Count == 0; }
        }

        public IndexedGear SelectedResult
        {
            get { return this._SelectedResult; }
            set
            {
                if (object.ReferenceEquals(this._SelectedResult, value) == true)
                {
                    return;
                }
                this._SelectedResult = value;
                this.NotifyOfPropertyChange(nameof(SelectedResult));
                this.NotifyOfPropertyChange(nameof(HasSelection));
                this.NotifyOfPropertyChange(nameof(CanCopyCode));
                this.RebuildDetails();
            }
        }

        public bool HasSelection
        {
            get { return this._SelectedResult != null; }
        }

        public GearDetails Details
        {
            get { return this._Details; }
            private set
            {
                this._Details = value;
                this.NotifyOfPropertyChange(nameof(Details));
            }
        }

        public bool CanCopyCode
        {
            get
            {
                return this._SelectedResult != null &&
                       string.IsNullOrEmpty(this._SelectedResult.Code) == false;
            }
        }
        #endregion
        public SearchSavesViewModel()
        {
        }

        // Called when the section is shown (shell + view Loaded):
        // the quick-scan folder buttons follow the folders that
        // exist right now. (Hides TjPropertyChangedBase.Refresh —
        // the shell calls this on the concrete type, like
        // DlcUnlocksViewModel.Refresh.)
        public new void Refresh()
        {
            this.NotifyOfPropertyChange(nameof(Bl2SaveFolder));
            this.NotifyOfPropertyChange(nameof(HasBl2SaveFolder));
            this.NotifyOfPropertyChange(nameof(TpsSaveFolder));
            this.NotifyOfPropertyChange(nameof(HasTpsSaveFolder));
        }

        #region Actions
        public void ChooseFolder()
        {
            if (this._IsScanning == true)
            {
                return;
            }

            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Pick the folder holding your .sav files";
                dialog.ShowNewFolderButton = false;
                var initial = SaveLoad.GameSavePath(GameModules.Current.Kind);
                if (string.IsNullOrEmpty(initial) == false &&
                    Directory.Exists(initial) == true)
                {
                    dialog.SelectedPath = initial;
                }

                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                {
                    return;
                }

                this.ScanFolder(dialog.SelectedPath);
            }
        }

        public void ChooseFiles()
        {
            if (this._IsScanning == true)
            {
                return;
            }

            var dialog = new OpenFileDialog()
            {
                Title = "Pick save files to search",
                Filter = "PC Save Files (*.sav)|*.sav|All Files (*.*)|*.*",
                Multiselect = true,
            };
            var initial = SaveLoad.GameSavePath(GameModules.Current.Kind);
            if (string.IsNullOrEmpty(initial) == false &&
                Directory.Exists(initial) == true)
            {
                dialog.InitialDirectory = initial;
            }

            if (dialog.ShowDialog() != true || dialog.FileNames.Length == 0)
            {
                return;
            }

            this.BeginScan(
                dialog.FileNames.ToList(),
                string.Format(
                    "{0} save file{1} picked",
                    dialog.FileNames.Length,
                    dialog.FileNames.Length == 1 ? string.Empty : "s"));
        }

        public void ScanBl2Folder()
        {
            this.ScanFolder(this.Bl2SaveFolder);
        }

        public void ScanTpsFolder()
        {
            this.ScanFolder(this.TpsSaveFolder);
        }

        public void Rescan()
        {
            if (this._IsScanning == true ||
                this._LastFiles == null ||
                this._LastFiles.Count == 0)
            {
                return;
            }

            this.BeginScan(
                new List<string>(this._LastFiles),
                this._SourceDescription);
        }

        public void CancelScan()
        {
            if (this._IsScanning == false)
            {
                return;
            }

            this._CancelRequested = true;
            this.StatusText = "Cancelling the scan...";
        }

        public void ClearFilters()
        {
            this._SearchText = string.Empty;
            this._GameFilter = "All games";
            this._SourceFilter = "All locations";
            this._RarityFilter = "All rarities";
            this._LevelMinText = string.Empty;
            this._LevelMaxText = string.Empty;
            this.NotifyOfPropertyChange(nameof(SearchText));
            this.NotifyOfPropertyChange(nameof(GameFilter));
            this.NotifyOfPropertyChange(nameof(SourceFilter));
            this.NotifyOfPropertyChange(nameof(RarityFilter));
            this.NotifyOfPropertyChange(nameof(LevelMinText));
            this.NotifyOfPropertyChange(nameof(LevelMaxText));
            this.RefreshResults();
        }

        public void CopyCode()
        {
            if (this.CanCopyCode == false)
            {
                return;
            }

            BackpackViewModel.CopyTextToClipboard(this._SelectedResult.Code);
            this.StatusText = string.Format(
                "Copied the code for {0}. Paste it in Backpack or Bank (Ctrl+V) to add a copy there — search itself never edits.",
                this._SelectedResult.DisplayName);
        }
        #endregion

        #region Scanning
        private async void ScanFolder(string folder)
        {
            if (this._IsScanning == true)
            {
                return;
            }

            if (string.IsNullOrEmpty(folder) == true ||
                Directory.Exists(folder) == false)
            {
                this.StatusText = "That save folder doesn't exist on this PC.";
                return;
            }

            // Recursive (2026-12-05): BL2/TPS saves sit in
            // SaveData\<SteamID>, one level below the folder the
            // quick-scan buttons name — a flat listing found
            // none and reported the folder empty.
            this.StatusText = "Looking through that folder...";
            var files = await TjAsyncIO.RunBackgroundAsync(
                () => SaveLibraryScanner.CollectSaveFiles(folder),
                CancellationToken.None);
            if (files.Count == 0)
            {
                this.SourceDescription = "Folder: " + folder;
                this.StatusText =
                    "No .sav files in that folder or its subfolders. Pick the folder your saves live in (SaveData), or pick save files directly.";
                return;
            }

            this.BeginScan(files, "Folder: " + folder);
        }

        private void BeginScan(List<string> files, string sourceDescription)
        {
            // De-dupe by full path, keeping pick order.
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            this._PendingFiles = new List<string>();
            foreach (var file in files)
            {
                if (string.IsNullOrEmpty(file) == false && seen.Add(file) == true)
                {
                    this._PendingFiles.Add(file);
                }
            }

            if (this._PendingFiles.Count == 0)
            {
                this.StatusText = "No save files to scan.";
                return;
            }

            this._LastFiles = new List<string>(this._PendingFiles);
            this.SourceDescription = sourceDescription;
            this._AllItems.Clear();
            this._Skipped.Clear();
            this.NotifyOfPropertyChange(nameof(HasSkipped));
            this._FileIndex = 0;
            this._CurrentIndexer = null;
            this._CurrentFileName = string.Empty;
            this._CancelRequested = false;
            this._FilesDone = 0;
            this._SavesIndexed = 0;
            this._UnreadableSlots = 0;
            this.ProgressMaximum = Math.Max(1, this._PendingFiles.Count);
            this.ProgressValue = 0;
            this.IsScanning = true;
            this.NotifyOfPropertyChange(nameof(CanRescan));
            this.StatusText = string.Format(
                "Scanning {0} save file{1} (read-only)...",
                this._PendingFiles.Count,
                this._PendingFiles.Count == 1 ? string.Empty : "s");
            this.UpdateProgressText();
            this.RefreshResults();
            this.ScheduleStep();
        }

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

            try
            {
                if (this._CancelRequested == true)
                {
                    this.FinishScan(cancelled: true);
                    return;
                }

                if (this._CurrentIndexer == null)
                {
                    if (this._FileIndex >= this._PendingFiles.Count)
                    {
                        this.FinishScan(cancelled: false);
                        return;
                    }

                    var path = this._PendingFiles[this._FileIndex];
                    this._CurrentFileName = Path.GetFileName(path);
                    this.UpdateProgressText();

                    string error;
                    var saveFile = SaveSearchIndexer.TryLoadSave(path, out error);
                    if (saveFile == null)
                    {
                        this._Skipped.Add(new SkippedSave()
                        {
                            FileName = this._CurrentFileName,
                            Reason = error ?? "could not be read as a PC save",
                        });
                        this.NotifyOfPropertyChange(nameof(HasSkipped));
                        this._FilesDone++;
                        this._FileIndex++;
                        this.ProgressValue = this._FilesDone;
                        this.UpdateProgressText();
                        this.ScheduleStep();
                        return;
                    }

                    this._CurrentIndexer = new SaveSearchIndexer.FileIndexer(saveFile, path);
                }

                var found = this._CurrentIndexer.Step(80);
                if (found.Count > 0)
                {
                    this._AllItems.AddRange(found);
                    this.RefreshResults();
                }

                if (this._CurrentIndexer.Done == true)
                {
                    this._UnreadableSlots += this._CurrentIndexer.UnreadableSlots;
                    this._SavesIndexed++;
                    this._FilesDone++;
                    this._FileIndex++;
                    this._CurrentIndexer = null;
                    this.ProgressValue = this._FilesDone;
                }

                this.UpdateProgressText();
                this.ScheduleStep();
            }
            catch (Exception ex)
            {
                // A scan failure must never crash the section: keep
                // whatever was indexed, report, and stop.
                ErrorLog.Log("Search Saves scan failed", ex);
                this.FinishScan(cancelled: false);
                this.StatusText =
                    "The scan hit a problem and stopped: " + ex.Message +
                    " Items found so far are still searchable.";
            }
        }

        private void FinishScan(bool cancelled)
        {
            this.IsScanning = false;
            this._CurrentIndexer = null;
            this.ProgressValue = this._FilesDone;
            this.ProgressText = string.Empty;
            this.NotifyOfPropertyChange(nameof(CanRescan));
            this.RefreshResults();

            var parts = new List<string>();
            parts.Add(string.Format(
                "{0} item{1} indexed from {2} save{3}",
                this._AllItems.Count,
                this._AllItems.Count == 1 ? string.Empty : "s",
                this._SavesIndexed,
                this._SavesIndexed == 1 ? string.Empty : "s"));
            if (this._Skipped.Count > 0)
            {
                parts.Add(string.Format(
                    "{0} file{1} skipped (see below)",
                    this._Skipped.Count,
                    this._Skipped.Count == 1 ? string.Empty : "s"));
            }
            if (this._UnreadableSlots > 0)
            {
                parts.Add(string.Format(
                    "{0} unreadable slot{1} skipped",
                    this._UnreadableSlots,
                    this._UnreadableSlots == 1 ? string.Empty : "s"));
            }

            this.StatusText = (cancelled == true ? "Scan cancelled — " : "Scan complete — ") +
                string.Join(", ", parts.ToArray()) +
                ". Type to search; click a result for its read-only details.";
        }

        private void UpdateProgressText()
        {
            if (this._IsScanning == false)
            {
                this.ProgressText = string.Empty;
                return;
            }

            this.ProgressText = string.Format(
                "Scanning {0} — {1} of {2} saves, {3} items found",
                this._CurrentFileName,
                Math.Min(this._FilesDone + 1, this._PendingFiles.Count),
                this._PendingFiles.Count,
                this._AllItems.Count);
        }
        #endregion

        #region Filtering and details
        private void RefreshResults()
        {
            GameKind? game = null;
            if (this._GameFilter == "Borderlands 2")
            {
                game = GameKind.Borderlands2;
            }
            else if (this._GameFilter == "The Pre-Sequel")
            {
                game = GameKind.PreSequel;
            }

            var source = this._SourceFilter == "All locations" ? null : this._SourceFilter;
            var rarity = this._RarityFilter == "All rarities" ? null : this._RarityFilter;

            int parsed;
            int? minGrade = int.TryParse(this._LevelMinText, out parsed) == true
                ? parsed
                : (int?)null;
            int? maxGrade = int.TryParse(this._LevelMaxText, out parsed) == true
                ? parsed
                : (int?)null;

            var filtered = SaveSearchIndexer.ApplyFilter(
                this._AllItems,
                this._SearchText,
                game,
                source,
                rarity,
                minGrade,
                maxGrade);

            // Clearing the collection makes the ListBox push a null
            // selection back through the binding; remember the
            // user's pick so a mid-scan rebuild doesn't steal it.
            var keepSelection = this._SelectedResult;
            this._Results.Clear();
            foreach (var item in filtered)
            {
                this._Results.Add(item);
            }

            this.NotifyOfPropertyChange(nameof(ResultCountText));
            this.NotifyOfPropertyChange(nameof(ShowNoIndexHint));
            this.NotifyOfPropertyChange(nameof(ShowNoMatches));

            if (keepSelection != null && filtered.Contains(keepSelection) == true)
            {
                if (this._SelectedResult != keepSelection)
                {
                    this.SelectedResult = keepSelection;
                }
            }
            else if (this._SelectedResult == null ||
                filtered.Contains(this._SelectedResult) == false)
            {
                this.SelectedResult = filtered.FirstOrDefault();
            }
        }

        private void RebuildDetails()
        {
            if (this._SelectedResult == null)
            {
                this.Details = null;
                return;
            }

            try
            {
                this.Details = SaveSearchIndexer.BuildDetails(this._SelectedResult);
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Search Saves details failed", ex);
                this.Details = new GearDetails()
                {
                    Title = this._SelectedResult.DisplayName,
                    HeaderText = this._SelectedResult.SubLine,
                    PartLines = this._SelectedResult.PartLines,
                    StatLines = new List<GearStatLine>(),
                    Message = "Details unavailable: " + ex.Message,
                    Code = this._SelectedResult.Code,
                };
            }
        }
        #endregion
    }
}
