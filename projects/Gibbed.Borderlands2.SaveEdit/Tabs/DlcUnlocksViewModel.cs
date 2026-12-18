/* Borderlands 2 Save Editor -- TJRitz fork addition (2026-12-01).
 *
 * DLC Unlocks tab: per-DLC fast-travel station unlocks, bulk mission
 * complete/reset, Digistruct Peak OP10 unlock, and profile heads &
 * skins unlock-all.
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

// Added 2026-12-01 (TJRitz fork): the DLC Unlocks section. It owns no
// save state of its own — every edit goes through the shared Fast
// Travel, Missions, Character and Profile viewmodels, so there is
// exactly one copy of the save in memory and ExportData can never
// disagree with what this tab changed. Cards are built in Refresh()
// (section show / view Loaded), never in the constructor: building
// them reads InfoManager and the sibling viewmodels, which is exactly
// the creation-time work that must stay out of view construction
// (builds #251/#252). Honest limits, stated in the UI copy too:
// heads & skins unlock-all only (which profile bit is which
// customization is unknown); Pre-Sequel missions are present-in-save
// only (no mission table exists for it); mission completion is
// status-only, objective counters untouched, matching the Missions
// tab's existing behaviour. Profile unlocks cover both games: the
// Pre-Sequel profile.bin uses the same format and record ids as
// Borderlands 2 (verified 2026-12-02 — the community profile editor
// that confirmed the ids edits both games with one binary), so the
// profile actions here gate on the open profile belonging to the
// active game instead of on the game itself. Completing a DLC's chain is what makes
// its raid available in-game, so Complete missions leaves raid
// missions not started — ready to accept — instead of completing
// them (the raid boss spawns from accepting the raid mission).

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Linq;
using Caliburn.Micro;
// GameInfo types are fully qualified (TJ.Borderlands.GameInfo.*) because GameInfo
// and WillowTwoSave both define a MissionStatus; importing both
// namespaces would make MissionStatus ambiguous.
using TJ.Borderlands.SaveFormats.WillowTwo.Models;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(DlcUnlocksViewModel))]
    internal class DlcUnlocksViewModel : PropertyChangedBase
    {
        #region Fields
        private FastTravelViewModel _FastTravel;
        private MissionViewModel _Mission;
        private CharacterViewModel _Character;
        private ProfileViewModel _Profile;
        private bool _HasSave;
        private string _StatusText =
            "Pick a DLC below. Nothing is written until you save.";
        private readonly ObservableCollection<DlcCardViewModel> _Cards =
            new ObservableCollection<DlcCardViewModel>();
        #endregion

        #region Imports
        [Import(typeof(FastTravelViewModel))]
        public FastTravelViewModel FastTravel
        {
            get { return this._FastTravel; }
            set { this._FastTravel = value; }
        }

        [Import(typeof(MissionViewModel))]
        public MissionViewModel Mission
        {
            get { return this._Mission; }
            set
            {
                if (this._Mission != value)
                {
                    if (this._Mission != null)
                    {
                        ((PropertyChangedBase)this._Mission).PropertyChanged -=
                            this.OnMissionPropertyChanged;
                    }
                    this._Mission = value;
                    if (this._Mission != null)
                    {
                        ((PropertyChangedBase)this._Mission).PropertyChanged +=
                            this.OnMissionPropertyChanged;
                    }
                }
            }
        }

        [Import(typeof(CharacterViewModel))]
        public CharacterViewModel Character
        {
            get { return this._Character; }
            set { this._Character = value; }
        }

        [Import(typeof(ProfileViewModel))]
        public ProfileViewModel Profile
        {
            get { return this._Profile; }
            set
            {
                if (this._Profile != value)
                {
                    if (this._Profile != null)
                    {
                        ((PropertyChangedBase)this._Profile).PropertyChanged -=
                            this.OnProfilePropertyChanged;
                    }
                    this._Profile = value;
                    if (this._Profile != null)
                    {
                        ((PropertyChangedBase)this._Profile).PropertyChanged +=
                            this.OnProfilePropertyChanged;
                    }
                }
            }
        }
        #endregion

        #region Properties
        public ObservableCollection<DlcCardViewModel> Cards
        {
            get { return this._Cards; }
        }

        public bool HasCards
        {
            get { return this._Cards.Count > 0; }
        }

        public bool HasSave
        {
            get { return this._HasSave; }
        }

        public bool IsPreSequel
        {
            get { return TJ.Borderlands.GameInfo.InfoManager.CurrentGame == TJ.Borderlands.GameInfo.GameKind.PreSequel; }
        }

        // Shown when only profile.bin is open: the save-side buttons
        // stay disabled, the profile unlock below still works.
        public bool ShowNoSaveNote
        {
            get { return this._HasSave == false; }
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

        public ObservableCollection<MissionPlaythroughViewModel> Playthroughs
        {
            get
            {
                return this._Mission == null
                    ? null
                    : this._Mission.Playthroughs;
            }
        }

        public MissionPlaythroughViewModel SelectedPlaythrough
        {
            get
            {
                return this._Mission == null
                    ? null
                    : this._Mission.SelectedPlaythrough;
            }
            set
            {
                if (this._Mission != null &&
                    this._Mission.SelectedPlaythrough != value)
                {
                    this._Mission.SelectedPlaythrough = value;
                }
            }
        }

        public bool ShowPlaythroughPicker
        {
            get
            {
                return this._HasSave == true &&
                       this._Mission != null &&
                       this._Mission.Playthroughs.Count > 0;
            }
        }

        // The profile actions belong to the active game's cards, so
        // they only run when the open profile is that game's
        // profile — a Borderlands 2 profile left open while the
        // editor shows Pre-Sequel cards must not receive a
        // Pre-Sequel unlock (and vice versa).
        private bool ProfileMatchesCurrentGame
        {
            get
            {
                return this._Profile != null &&
                       this._Profile.IsLoaded == true &&
                       this._Profile.GameKind ==
                           TJ.Borderlands.GameInfo.InfoManager.CurrentGame;
            }
        }

        public bool CanUnlockProfile
        {
            get
            {
                return this.ProfileMatchesCurrentGame == true &&
                       this._Profile.HasCustomizationRecord == true &&
                       this._Profile.CustomizationsAllUnlocked == false;
            }
        }

        public string ProfileStatusText
        {
            get
            {
                if (this._Profile != null &&
                    this._Profile.IsLoaded == true &&
                    this.ProfileMatchesCurrentGame == false)
                {
                    return "The open profile belongs to " +
                           this._Profile.ProfileGameName + ", but the " +
                           "editor is showing " +
                           (this.IsPreSequel == true
                               ? "The Pre-Sequel"
                               : "Borderlands 2") +
                           " — open the matching profile.bin (Profile " +
                           "section) to unlock its heads & skins.";
                }

                if (this._Profile == null || this._Profile.IsLoaded == false)
                {
                    return "Open profile.bin (Profile section) to unlock " +
                           "heads & skins. The unlock fills the profile's " +
                           "heads & skins record — per-DLC unlocking isn't " +
                           "possible yet because which bit belongs to which " +
                           "head/skin isn't known, so it's all or nothing.";
                }

                if (this._Profile.HasCustomizationRecord == false)
                {
                    return "This profile has no customization record " +
                           "(0x062c), so there's nothing to unlock. The " +
                           "editor never invents profile records.";
                }

                if (this._Profile.UnlockCustomizationsRequested == true)
                {
                    return "Unlock-all is queued: every head and skin " +
                           "unlocks when you save the profile.";
                }

                if (this._Profile.CustomizationsAllUnlocked == true)
                {
                    return "All heads & skins are already unlocked in " +
                           "this profile.";
                }

                return "Heads & skins record found. Unlock-all fills it — " +
                       "every head and skin, base game and DLC alike " +
                       "(per-DLC unlocking isn't possible yet: which bit " +
                       "is which head/skin isn't known). DLC heads/skins " +
                       "still need the DLC owned to show in-game.";
            }
        }
        #endregion

        [ImportingConstructor]
        public DlcUnlocksViewModel()
        {
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame)
        {
            this._HasSave = saveGame != null;
            this.Refresh();
        }

        public void ClearSave()
        {
            this._HasSave = false;
            this.Refresh();
        }

        // Rebuilds the cards and every count. Called by the shell when
        // the section is shown, by the view when it loads, and after
        // every action here. Guarded: a failure becomes a status line
        // (and an error-log entry), never a crashed section.
        public new void Refresh()
        {
            try
            {
                this.BuildCards();
                this.RefreshCounts();
            }
            catch (Exception ex)
            {
                ErrorLog.Log("DLC Unlocks refresh failed", ex);
                this.StatusText =
                    "The DLC list couldn't be built: " + ex.Message;
            }

            this.NotifyOfPropertyChange(nameof(HasSave));
            this.NotifyOfPropertyChange(nameof(IsPreSequel));
            this.NotifyOfPropertyChange(nameof(ShowNoSaveNote));
            this.NotifyOfPropertyChange(nameof(Playthroughs));
            this.NotifyOfPropertyChange(nameof(SelectedPlaythrough));
            this.NotifyOfPropertyChange(nameof(ShowPlaythroughPicker));
            this.NotifyOfPropertyChange(nameof(CanUnlockProfile));
            this.NotifyOfPropertyChange(nameof(ProfileStatusText));
        }

        private void BuildCards()
        {
            this._Cards.Clear();

            var packages = TJ.Borderlands.GameInfo.InfoManager.DownloadablePackages.Items
                .Select(kv => kv.Value)
                .Where(p => p != null && p.Id != 0)
                .GroupBy(p => p.Id)
                .Select(g => g.First())
                .OrderBy(p => p.Id)
                .ToList();

            foreach (var package in packages)
            {
                var card = new DlcCardViewModel(this, package);
                if (card.HasStations == true ||
                    card.HasMissions == true ||
                    card.HasCustomizations == true ||
                    card.HasClasses == true ||
                    card.IsDigistruct == true)
                {
                    this._Cards.Add(card);
                }
            }

            this.NotifyOfPropertyChange(nameof(HasCards));
        }

        private void RefreshCounts()
        {
            foreach (var card in this._Cards)
            {
                card.Refresh();
            }

            this.NotifyOfPropertyChange(nameof(SelectedPlaythrough));
            this.NotifyOfPropertyChange(nameof(ShowPlaythroughPicker));
            this.NotifyOfPropertyChange(nameof(CanUnlockProfile));
            this.NotifyOfPropertyChange(nameof(ProfileStatusText));
        }

        private void OnMissionPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MissionViewModel.SelectedPlaythrough) ||
                e.PropertyName == nameof(MissionViewModel.HasPlaythroughs))
            {
                this.RefreshCounts();
            }
        }

        private void OnProfilePropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ProfileViewModel.IsLoaded) ||
                e.PropertyName == nameof(ProfileViewModel.GameKind) ||
                e.PropertyName == nameof(ProfileViewModel.HasCustomizationRecord) ||
                e.PropertyName == nameof(ProfileViewModel.CustomizationsAllUnlocked) ||
                e.PropertyName == nameof(ProfileViewModel.UnlockCustomizationsRequested))
            {
                this.RefreshCounts();
            }
        }

        #region Actions (called by the cards)
        internal void UnlockStations(DlcCardViewModel card)
        {
            if (this._FastTravel == null)
            {
                return;
            }

            var rows = this._FastTravel.VisitedTeleporters
                .Where(t => string.Equals(t.Group, card.DisplayName,
                                          StringComparison.OrdinalIgnoreCase) == true)
                .ToList();
            var changed = 0;
            foreach (var row in rows)
            {
                if (row.Visited == false)
                {
                    row.Visited = true;
                    changed++;
                }
            }

            this.StatusText = changed == 0
                ? string.Format(
                    "All {0} fast travel stations for {1} were already unlocked.",
                    rows.Count, card.DisplayName)
                : string.Format(
                    "Unlocked {0} fast travel station{1} for {2} ({3} of {4} now visited). Save to keep it.",
                    changed, changed == 1 ? string.Empty : "s",
                    card.DisplayName, rows.Count(t => t.Visited == true), rows.Count);
            this.RefreshCounts();
        }

        // Raid missions are derived from the mission data itself,
        // never from invented IDs: a mission is a raid mission when
        // its display name or asset code says so. In the Borderlands
        // 2 table that matches Hyperius / Master Gee / Pete /
        // Voracidous the Invincible, Raiders of the Last Boss (the
        // Ancient Dragons raid — the data carries no mission named
        // "The Ancient Dragons of Destruction"), A Most Cacophonous
        // Lure, and Grandma Flexington's Story: Raid Difficulty.
        // The Pre-Sequel has no mission table, so its rows match on
        // the same name/code patterns when present in the save
        // (e.g. a code carrying "Raid" or "Eclipse").
        internal static bool IsRaidMission(string code, string name)
        {
            if (string.IsNullOrEmpty(name) == false &&
                (name.IndexOf("Invincible", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 name.IndexOf("Raid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 name.IndexOf("Eclipse", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }

            return string.IsNullOrEmpty(code) == false &&
                   (code.IndexOf("Raid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    code.IndexOf("Eclipse", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        internal void CompleteMissions(DlcCardViewModel card)
        {
            var playthrough = this.SelectedPlaythrough;
            if (playthrough == null)
            {
                this.StatusText =
                    "Open a save first — mission edits need a playthrough.";
                return;
            }

            var completed = 0;
            var added = 0;
            var alreadyComplete = 0;
            // Raid missions are never completed by this action:
            // completing the chain is what makes the raid available,
            // and the raid boss spawns from accepting the raid
            // mission, so each one is left (or put back to) not
            // started, ready to accept in-game.
            var raidReady = new List<string>();

            if (MissionViewModel.UsesMissionTable == true)
            {
                foreach (var entry in MissionViewModel.GetDlcMissions(card.PackageId))
                {
                    var row = FindRow(playthrough, entry.Key);
                    if (IsRaidMission(entry.Key, entry.Value.Name) == true)
                    {
                        if (row == null)
                        {
                            if (playthrough.AddMission(
                                    entry.Key, entry.Value,
                                    MissionStatus.NotStarted) == true)
                            {
                                raidReady.Add(entry.Value.Name);
                            }
                        }
                        else
                        {
                            if (row.Data.Status != MissionStatus.NotStarted)
                            {
                                row.StatusName = "not started";
                            }
                            raidReady.Add(entry.Value.Name);
                        }
                    }
                    else if (row == null)
                    {
                        if (playthrough.AddMission(
                                entry.Key, entry.Value, MissionStatus.Complete) == true)
                        {
                            added++;
                        }
                    }
                    else if (row.Data.Status == MissionStatus.Complete)
                    {
                        alreadyComplete++;
                    }
                    else
                    {
                        row.StatusName = "complete";
                        completed++;
                    }
                }

                if (added > 0 || raidReady.Count > 0)
                {
                    this._Mission.NotifyDlcMissionsChanged();
                }
            }
            else
            {
                foreach (var row in DlcRows(playthrough, card.PackageId))
                {
                    if (IsRaidMission(row.Code, row.DisplayName) == true)
                    {
                        if (row.Data.Status != MissionStatus.NotStarted)
                        {
                            row.StatusName = "not started";
                        }
                        raidReady.Add(row.DisplayName);
                    }
                    else if (row.Data.Status == MissionStatus.Complete)
                    {
                        alreadyComplete++;
                    }
                    else
                    {
                        row.StatusName = "complete";
                        completed++;
                    }
                }
            }

            var parts = new List<string>();
            if (completed > 0)
            {
                parts.Add(string.Format(
                    "{0} mission{1} completed", completed,
                    completed == 1 ? string.Empty : "s"));
            }
            if (added > 0)
            {
                parts.Add(string.Format(
                    "{0} added to the save as complete", added));
            }
            if (alreadyComplete > 0)
            {
                parts.Add(string.Format(
                    "{0} already complete", alreadyComplete));
            }
            if (raidReady.Count > 0)
            {
                parts.Add(string.Format(
                    "raid mission{0} left ready to accept ({1})",
                    raidReady.Count == 1 ? string.Empty : "s",
                    string.Join(", ", raidReady.ToArray())));
            }

            this.StatusText = parts.Count == 0
                ? string.Format(
                    "No missions for {0} in {1} yet — nothing to complete.",
                    card.DisplayName, playthrough.Name)
                : string.Format(
                    "{0}: {1} in {2}. Mission status only — objective counters are untouched. Save to keep it.",
                    card.DisplayName, string.Join(", ", parts.ToArray()),
                    playthrough.Name);
            this.RefreshCounts();
        }

        internal void ResetMissions(DlcCardViewModel card)
        {
            var playthrough = this.SelectedPlaythrough;
            if (playthrough == null)
            {
                this.StatusText =
                    "Open a save first — mission edits need a playthrough.";
                return;
            }

            var changed = 0;
            foreach (var row in DlcRows(playthrough, card.PackageId))
            {
                if (row.Data.Status != MissionStatus.NotStarted)
                {
                    row.StatusName = "not started";
                    changed++;
                }
            }

            this.StatusText = changed == 0
                ? string.Format(
                    "Nothing to reset for {0} in {1} — its missions are already not started.",
                    card.DisplayName, playthrough.Name)
                : string.Format(
                    "Reset {0} mission{1} for {2} back to not started in {3}. Save to keep it.",
                    changed, changed == 1 ? string.Empty : "s",
                    card.DisplayName, playthrough.Name);
            this.RefreshCounts();
        }

        internal void UnlockOp10(DlcCardViewModel card)
        {
            if (this._Character == null)
            {
                return;
            }

            var before = this._Character.OverpowerLevel;
            if (before >= 10)
            {
                this.StatusText = "OP10 is already unlocked on this character.";
            }
            else
            {
                this._Character.OverpowerLevel = 10;
                this.StatusText = string.Format(
                    "OP10 unlocked (was OP{0}). Pick your OP level at " +
                    "character select. Save to keep it.",
                    before);
            }
            this.RefreshCounts();
        }

        public void DoUnlockProfileCustomizations()
        {
            if (this._Profile == null || this._Profile.IsLoaded == false)
            {
                this.StatusText =
                    "Open profile.bin first (Profile section), then unlock heads & skins.";
                return;
            }

            if (this.ProfileMatchesCurrentGame == false)
            {
                this.StatusText =
                    "The open profile belongs to " +
                    this._Profile.ProfileGameName + " — open the " +
                    (this.IsPreSequel == true
                        ? "Pre-Sequel"
                        : "Borderlands 2") +
                    " profile.bin first, then unlock heads & skins.";
                return;
            }

            if (this._Profile.HasCustomizationRecord == false)
            {
                this.StatusText =
                    "This profile has no customization record (0x062c), so " +
                    "there's nothing to unlock — the editor never invents records.";
                return;
            }

            if (this._Profile.CustomizationsAllUnlocked == true &&
                this._Profile.UnlockCustomizationsRequested == false)
            {
                this.StatusText =
                    "All heads & skins are already unlocked in this profile.";
                return;
            }

            this._Profile.RequestUnlockAllCustomizations();
            this.StatusText =
                "All heads & skins will be unlocked when you save the " +
                "profile. Per-DLC unlocking isn't possible yet — which bit " +
                "is which head/skin isn't known, so it's all or nothing.";
            this.RefreshCounts();
        }
        #endregion

        #region Helpers shared with the cards
        internal static MissionRowViewModel FindRow(
            MissionPlaythroughViewModel playthrough, string code)
        {
            return playthrough.Missions.FirstOrDefault(m =>
                string.Equals(m.Code, code, StringComparison.OrdinalIgnoreCase) == true);
        }

        internal static List<MissionRowViewModel> DlcRows(
            MissionPlaythroughViewModel playthrough, int packageId)
        {
            return playthrough.Missions
                .Where(m => MissionViewModel.IsDlcMission(
                                m.Code, m.Data.IsFromDLC,
                                m.Data.DLCPackageId, packageId) == true)
                .ToList();
        }
        #endregion

        // One DLC package card. Holds no save state — counts are read
        // live from the shared viewmodels in Refresh(), and every
        // button delegates to the parent, which mutates the shared
        // viewmodels and reports exactly what changed.
        internal class DlcCardViewModel : PropertyChangedBase
        {
            private readonly DlcUnlocksViewModel _Parent;
            private readonly TJ.Borderlands.GameInfo.DownloadablePackageDefinition _Package;
            private readonly int _StationTotal;
            private readonly int _CustomizationCount;
            private readonly List<string> _ClassNames;

            public DlcCardViewModel(
                DlcUnlocksViewModel parent, TJ.Borderlands.GameInfo.DownloadablePackageDefinition package)
            {
                this._Parent = parent;
                this._Package = package;

                this._StationTotal = parent._FastTravel == null
                    ? 0
                    : parent._FastTravel.VisitedTeleporters.Count(t =>
                        string.Equals(t.Group, package.DisplayName,
                                      StringComparison.OrdinalIgnoreCase) == true);

                this._CustomizationCount = TJ.Borderlands.GameInfo.InfoManager.Customizations.Items
                    .Select(kv => kv.Value)
                    .Count(c => c != null && c.DLC != null &&
                                c.DLC.Package != null &&
                                c.DLC.Package.Id == package.Id);

                this._ClassNames = TJ.Borderlands.GameInfo.InfoManager.PlayerClasses.Items
                    .Select(kv => kv.Value)
                    .Where(pc => pc != null && pc.DLC != null &&
                                 pc.DLC.Package != null &&
                                 pc.DLC.Package.Id == package.Id)
                    .Select(pc => string.IsNullOrEmpty(pc.Class) == false
                                      ? pc.Class
                                      : pc.Name)
                    .Where(n => string.IsNullOrEmpty(n) == false)
                    .Distinct()
                    .ToList();
            }

            public int PackageId
            {
                get { return this._Package.Id; }
            }

            public string DisplayName
            {
                get
                {
                    return string.IsNullOrEmpty(this._Package.DisplayName) == false
                        ? this._Package.DisplayName
                        : string.Format("DLC pack {0}", this._Package.Id);
                }
            }

            public bool HasStations
            {
                get { return this._StationTotal > 0; }
            }

            public bool HasCustomizations
            {
                get { return this._CustomizationCount > 0; }
            }

            public bool HasClasses
            {
                get { return this._ClassNames.Count > 0; }
            }

            public bool IsDigistruct
            {
                get
                {
                    return this._Package.Id == 10 ||
                           this.DisplayName.IndexOf(
                               "Digistruct", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }

            public bool ShowOp
            {
                get
                {
                    return this.IsDigistruct == true &&
                           this._Parent.IsPreSequel == false;
                }
            }

            public bool ShowProfileAction
            {
                get
                {
                    return this.HasClasses == true ||
                           this.HasCustomizations == true;
                }
            }

            // Mission totals: Borderlands 2 knows the full chain from
            // the mission table; the Pre-Sequel only knows missions
            // already in the save.
            private int MissionTotal
            {
                get
                {
                    if (MissionViewModel.UsesMissionTable == true)
                    {
                        return MissionViewModel.GetDlcMissions(this.PackageId).Count;
                    }

                    var playthrough = this._Parent.SelectedPlaythrough;
                    return playthrough == null
                        ? 0
                        : DlcRows(playthrough, this.PackageId).Count;
                }
            }

            public bool HasMissions
            {
                get { return this.MissionTotal > 0; }
            }

            public bool CanEditSave
            {
                get { return this._Parent.HasSave; }
            }

            public bool CanEditMissions
            {
                get
                {
                    return this._Parent.HasSave == true &&
                           this._Parent.SelectedPlaythrough != null &&
                           this.HasMissions == true;
                }
            }

            public bool CanUnlockProfile
            {
                get { return this._Parent.CanUnlockProfile; }
            }

            public string StationText
            {
                get
                {
                    if (this._Parent._FastTravel == null || this.HasStations == false)
                    {
                        return string.Empty;
                    }

                    var visited = this._Parent._FastTravel.VisitedTeleporters
                        .Count(t => string.Equals(t.Group, this.DisplayName,
                                                  StringComparison.OrdinalIgnoreCase) == true &&
                                    t.Visited == true);
                    return string.Format(
                        "Fast travel: {0} of {1} stations visited",
                        visited, this._StationTotal);
                }
            }

            public string MissionText
            {
                get
                {
                    var playthrough = this._Parent.SelectedPlaythrough;
                    if (MissionViewModel.UsesMissionTable == true)
                    {
                        var table = MissionViewModel.GetDlcMissions(this.PackageId);
                        if (playthrough == null)
                        {
                            return string.Format(
                                "Missions: {0} in this DLC (open a save to edit them)",
                                table.Count);
                        }

                        var complete = table.Count(e =>
                        {
                            var row = FindRow(playthrough, e.Key);
                            return row != null &&
                                   row.Data.Status == MissionStatus.Complete;
                        });
                        var present = table.Count(e => FindRow(playthrough, e.Key) != null);
                        // A raid mission sitting at not started is
                        // ready to accept in-game (Complete missions
                        // leaves it that way on purpose) — say so,
                        // or "27 of 28 complete" reads like a miss.
                        var raidReady = table.Any(e =>
                        {
                            if (IsRaidMission(e.Key, e.Value.Name) == false)
                            {
                                return false;
                            }
                            var row = FindRow(playthrough, e.Key);
                            return row != null &&
                                   row.Data.Status == MissionStatus.NotStarted;
                        });
                        return string.Format(
                            "Missions: {0} of {1} complete in {2} ({3} in the save){4}",
                            complete, table.Count, playthrough.Name, present,
                            raidReady == true
                                ? " — raid ready to accept"
                                : string.Empty);
                    }

                    if (playthrough == null)
                    {
                        return "Missions: open a save to see this DLC's missions " +
                               "(Pre-Sequel missions edit only when already in the save)";
                    }

                    var rows = DlcRows(playthrough, this.PackageId);
                    if (rows.Count == 0)
                    {
                        return "Missions: none from this DLC in this save yet " +
                               "(Pre-Sequel missions edit only when already in the save)";
                    }

                    return string.Format(
                        "Missions: {0} of {1} complete in {2}{3}",
                        rows.Count(r => r.Data.Status == MissionStatus.Complete),
                        rows.Count, playthrough.Name,
                        rows.Any(r =>
                            IsRaidMission(r.Code, r.DisplayName) == true &&
                            r.Data.Status == MissionStatus.NotStarted) == true
                            ? " — raid ready to accept"
                            : string.Empty);
                }
            }

            public string ClassText
            {
                get
                {
                    if (this.HasClasses == false)
                    {
                        return string.Empty;
                    }

                    return string.Format(
                        "Adds the {0} class. The class itself comes from owning " +
                        "the DLC — the profile unlock below covers its heads & skins.",
                        string.Join(", ", this._ClassNames.ToArray()));
                }
            }

            public string CustomizationText
            {
                get
                {
                    if (this.HasCustomizations == false)
                    {
                        return string.Empty;
                    }

                    return string.Format(
                        "{0} head{1} & skin{2} in this pack — they unlock with " +
                        "the profile unlock below (all-or-nothing; per-DLC " +
                        "unlocking isn't possible yet).",
                        this._CustomizationCount,
                        this._CustomizationCount == 1 ? string.Empty : "s",
                        this._CustomizationCount == 1 ? string.Empty : "s");
                }
            }

            public string OpText
            {
                get
                {
                    if (this.ShowOp == false || this._Parent._Character == null)
                    {
                        return string.Empty;
                    }

                    return string.Format(
                        "Overpower levels unlocked: OP{0} of OP10",
                        this._Parent._Character.OverpowerLevel);
                }
            }

            // Entry-point warning (warn-only, never blocks): the DLC
            // chain's first mission isn't started and the main story
            // is barely underway, so the game may not offer the DLC
            // entry point yet.
            public bool ShowWarning
            {
                get
                {
                    var playthrough = this._Parent.SelectedPlaythrough;
                    if (playthrough == null || this.HasMissions == false)
                    {
                        return false;
                    }

                    bool firstNotStarted;
                    if (MissionViewModel.UsesMissionTable == true)
                    {
                        var first = MissionViewModel.GetDlcMissions(this.PackageId)
                            .FirstOrDefault();
                        if (first.Key == null)
                        {
                            return false;
                        }
                        var row = FindRow(playthrough, first.Key);
                        firstNotStarted = row == null ||
                                          row.Data.Status == MissionStatus.NotStarted;
                    }
                    else
                    {
                        var rows = DlcRows(playthrough, this.PackageId);
                        firstNotStarted = rows.Count > 0 &&
                                          rows[0].Data.Status == MissionStatus.NotStarted;
                    }

                    return firstNotStarted == true &&
                           MissionViewModel.CountStoryProgress(playthrough) < 5;
                }
            }

            public string WarningText
            {
                get
                {
                    return "Heads up: this DLC's first mission isn't started " +
                           "yet and the main story is barely underway, so the " +
                           "game may not offer the DLC entry point yet. " +
                           "Completing missions here is still fine — they " +
                           "just may not show in-game until you reach the " +
                           "DLC normally. This never blocks anything.";
                }
            }

            public new void Refresh()
            {
                this.NotifyOfPropertyChange(nameof(HasMissions));
                this.NotifyOfPropertyChange(nameof(CanEditSave));
                this.NotifyOfPropertyChange(nameof(CanEditMissions));
                this.NotifyOfPropertyChange(nameof(CanUnlockProfile));
                this.NotifyOfPropertyChange(nameof(StationText));
                this.NotifyOfPropertyChange(nameof(MissionText));
                this.NotifyOfPropertyChange(nameof(OpText));
                this.NotifyOfPropertyChange(nameof(ShowWarning));
            }

            public void DoUnlockStations()
            {
                this._Parent.UnlockStations(this);
            }

            public void DoCompleteMissions()
            {
                this._Parent.CompleteMissions(this);
            }

            public void DoResetMissions()
            {
                this._Parent.ResetMissions(this);
            }

            public void DoUnlockOp10()
            {
                this._Parent.UnlockOp10(this);
            }

            public void DoUnlockProfileCustomizations()
            {
                this._Parent.DoUnlockProfileCustomizations();
            }
        }
    }
}
