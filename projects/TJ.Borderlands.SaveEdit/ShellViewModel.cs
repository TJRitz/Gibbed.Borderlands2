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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TJ.Borderlands.SaveEdit.Games;
using TJ.Borderlands.GameInfo;
using DeserializeSettings = TJ.Borderlands.SaveFormats.WillowTwo.SaveFile.DeserializeSettings;
using GameGuid = TJ.Borderlands.SaveFormats.WillowTwo.Models.Guid;
using SaveFile = TJ.Borderlands.SaveFormats.WillowTwo.SaveFile;
using ProfileFile = TJ.Borderlands.SaveFormats.WillowTwo.ProfileFile;
using SystemGuid = System.Guid;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(ShellViewModel))]
    internal class ShellViewModel : TjPropertyChangedBase
    {
        #region Imports
        private GeneralViewModel _General;
        private CharacterViewModel _Character;
        private VehicleViewModel _Vehicle;
        private CurrencyOnHandViewModel _CurrencyOnHand;
        private BackpackViewModel _Backpack;
        private BankViewModel _Bank;
        private HybridViewModel _Hybrid;
        private TJRecommendationsViewModel _TJRecommendations;
        private FastTravelViewModel _FastTravel;
        private AboutViewModel _About;
        private ErrorLogViewModel _ErrorLog;
        private MissionViewModel _Mission;
        private SkillsViewModel _Skills;
        private ProfileViewModel _Profile;
        private BlackMarketViewModel _BlackMarket;
        private DlcUnlocksViewModel _DlcUnlocks;
        private SearchSavesViewModel _SearchSaves;
        private SaveLibraryViewModel _SaveLibrary;
        private ModsViewModel _Mods;
        private SettingsViewModel _Settings;

        [TjImport(typeof(GeneralViewModel))]
        public GeneralViewModel General
        {
            get { return this._General; }

            set
            {
                this._General = value;
                this.NotifyOfPropertyChange(nameof(General));
            }
        }

        [TjImport(typeof(CharacterViewModel))]
        public CharacterViewModel Character
        {
            get { return this._Character; }

            set
            {
                this._Character = value;
                this.NotifyOfPropertyChange(nameof(Character));
            }
        }

        [TjImport(typeof(VehicleViewModel))]
        public VehicleViewModel Vehicle
        {
            get { return this._Vehicle; }

            set
            {
                this._Vehicle = value;
                this.NotifyOfPropertyChange(nameof(Vehicle));
            }
        }

        [TjImport(typeof(CurrencyOnHandViewModel))]
        public CurrencyOnHandViewModel CurrencyOnHand
        {
            get { return this._CurrencyOnHand; }

            set
            {
                this._CurrencyOnHand = value;
                this.NotifyOfPropertyChange(nameof(CurrencyOnHand));
            }
        }

        [TjImport(typeof(BackpackViewModel))]
        public BackpackViewModel Backpack
        {
            get { return this._Backpack; }

            set
            {
                this._Backpack = value;
                this.NotifyOfPropertyChange(nameof(Backpack));
            }
        }

        // Added 2026-11-30: Hybrid tab — build any weapon from any parts.
        [TjImport(typeof(HybridViewModel))]
        public HybridViewModel Hybrid
        {
            get { return this._Hybrid; }

            set
            {
                this._Hybrid = value;
                this.NotifyOfPropertyChange(nameof(Hybrid));
            }
        }

        // Added 2026-11-30: TJ's Picks tab - Terry's recommendation page.
        [TjImport(typeof(TJRecommendationsViewModel))]
        public TJRecommendationsViewModel TJRecommendations
        {
            get { return this._TJRecommendations; }

            set
            {
                this._TJRecommendations = value;
                this.NotifyOfPropertyChange(nameof(TJRecommendations));
            }
        }

        [TjImport(typeof(BankViewModel))]
        public BankViewModel Bank
        {
            get { return this._Bank; }

            set
            {
                this._Bank = value;
                this.NotifyOfPropertyChange(nameof(Bank));
            }
        }

        [TjImport(typeof(FastTravelViewModel))]
        public FastTravelViewModel FastTravel
        {
            get { return this._FastTravel; }

            set
            {
                this._FastTravel = value;
                this.NotifyOfPropertyChange(nameof(FastTravel));
            }
        }

        [TjImport(typeof(AboutViewModel))]
        public AboutViewModel About
        {
            get { return this._About; }

            set
            {
                this._About = value;
                this.NotifyOfPropertyChange(nameof(About));
            }
        }

        // Added 2026-11-29: Mission tab (#127), Skills tab, Profile tab.
        [TjImport(typeof(ErrorLogViewModel))]
        public ErrorLogViewModel ErrorLog
        {
            get { return this._ErrorLog; }
            set
            {
                this._ErrorLog = value;
                this.NotifyOfPropertyChange(nameof(ErrorLog));
            }
        }

        [TjImport(typeof(MissionViewModel))]
        public MissionViewModel Mission
        {
            get { return this._Mission; }

            set
            {
                this._Mission = value;
                this.NotifyOfPropertyChange(nameof(Mission));
            }
        }

        [TjImport(typeof(SkillsViewModel))]
        public SkillsViewModel Skills
        {
            get { return this._Skills; }

            set
            {
                this._Skills = value;
                this.NotifyOfPropertyChange(nameof(Skills));
            }
        }

        [TjImport(typeof(ProfileViewModel))]
        public ProfileViewModel Profile
        {
            get { return this._Profile; }

            set
            {
                this._Profile = value;
                this.NotifyOfPropertyChange(nameof(Profile));
            }
        }

        [TjImport(typeof(BlackMarketViewModel))]
        public BlackMarketViewModel BlackMarket
        {
            get { return this._BlackMarket; }

            set
            {
                this._BlackMarket = value;
                this.NotifyOfPropertyChange(nameof(BlackMarket));
            }
        }

        // Added 2026-12-03: Resources tab (every resource the save
        // carries in one list; forwards to Black Market + Currency).

        // Added 2026-12-01: DLC Unlocks tab (per-DLC stations,
        // missions, OP10, profile heads & skins).
        [TjImport(typeof(DlcUnlocksViewModel))]
        public DlcUnlocksViewModel DlcUnlocks
        {
            get { return this._DlcUnlocks; }

            set
            {
                this._DlcUnlocks = value;
                this.NotifyOfPropertyChange(nameof(DlcUnlocks));
            }
        }

        // Added 2026-12-01: Search Saves tab (read-only multi-save
        // gear search; owns no save state).
        [TjImport(typeof(SearchSavesViewModel))]
        public SearchSavesViewModel SearchSaves
        {
            get { return this._SearchSaves; }

            set
            {
                this._SearchSaves = value;
                this.NotifyOfPropertyChange(nameof(SearchSaves));
            }
        }

        // Added 2026-12-02: Save Library sidebar. Clicking a
        // save there opens it through OpenSaveFromPath — the
        // exact loader the Open button uses — so platform
        // detection, backups and every import guard apply
        // identically.
        [TjImport(typeof(SaveLibraryViewModel))]
        public SaveLibraryViewModel SaveLibrary
        {
            get { return this._SaveLibrary; }

            set
            {
                if (this._SaveLibrary != null)
                {
                    this._SaveLibrary.OpenSaveRequested -= this.OnLibraryOpenRequested;
                }
                this._SaveLibrary = value;
                if (this._SaveLibrary != null)
                {
                    this._SaveLibrary.OpenSaveRequested += this.OnLibraryOpenRequested;
                    this._SaveLibrary.SetCurrentlyOpen(this._SavePath);
                }
                this.NotifyOfPropertyChange(nameof(SaveLibrary));
                this.NotifyOfPropertyChange(nameof(SaveLibraryView));
            }
        }

        private object _SaveLibraryView;
        private bool _SaveLibraryViewComputed;

        // The sidebar's view, located and bound the same way
        // section views are (RefreshActiveSectionView), cached
        // once built. A failure shows the section error card in
        // the sidebar slot instead of taking the shell down.
        public object SaveLibraryView
        {
            get
            {
                if (this._SaveLibraryViewComputed == false)
                {
                    if (this._SaveLibrary == null)
                    {
                        return null;
                    }

                    this._SaveLibraryViewComputed = true;
                    try
                    {
                        var view = TjViewLocator.LocateForModel(
                            this._SaveLibrary) as DependencyObject;
                        if (view == null)
                        {
                            throw new InvalidOperationException(
                                "No view could be located for SaveLibraryViewModel.");
                        }

                        TjViewBinder.Bind(this._SaveLibrary, view);
                        this._SaveLibraryView = view;
                    }
                    catch (Exception ex)
                    {
                        global::TJ.Borderlands.SaveEdit.ErrorLog.Log(
                            "Section 'Save Library' failed to load; showing the error card instead.",
                            ex);
                        this._SaveLibraryView = BuildSectionErrorView("Save Library", ex);
                    }
                }

                return this._SaveLibraryView;
            }
        }

        private void OnLibraryOpenRequested(string path)
        {
            var context = new TjActionExecutionContext { Target = this };
            TjCoroutine.BeginExecute(
                this.OpenSaveFromPath(path, Platform.Invalid).GetEnumerator(),
                context,
                null);
        }

        // The sidebar strip's arrow (ShellView binds here; the
        // remembered open/closed choice lives in the library
        // view model).
        public void ToggleSaveLibrary()
        {
            if (this._SaveLibrary != null)
            {
                this._SaveLibrary.ToggleLibrary();
            }
        }

        // Added 2026-11-29: Settings tab (theme picker, hide sections,
        // auto-maximize).
        private CharacterSectionViewModel _CharacterSection;
        private InventorySectionViewModel _InventorySection;
        private ProgressSectionViewModel _ProgressSection;
        private ProfileSectionViewModel _ProfileSection;
        private CharacterDetailsViewModel _CharacterDetails;
        private ProgressExtrasViewModel _ProgressExtras;
        private InventoryExtrasViewModel _InventoryExtras;

        [TjImport(typeof(CharacterSectionViewModel))]
        public CharacterSectionViewModel CharacterSection
        {
            get { return this._CharacterSection; }
            set { this._CharacterSection = value; }
        }

        [TjImport(typeof(InventorySectionViewModel))]
        public InventorySectionViewModel InventorySection
        {
            get { return this._InventorySection; }
            set { this._InventorySection = value; }
        }

        [TjImport(typeof(ProgressSectionViewModel))]
        public ProgressSectionViewModel ProgressSection
        {
            get { return this._ProgressSection; }
            set { this._ProgressSection = value; }
        }

        [TjImport(typeof(ProfileSectionViewModel))]
        public ProfileSectionViewModel ProfileSection
        {
            get { return this._ProfileSection; }
            set { this._ProfileSection = value; }
        }

        // Borderlands 1 sections (BL1 phase 1): same section
        // slots, BL1-shaped contents. SectionViewModelForIndex
        // returns these while BL1 is the active game.
        private Bl1CharacterSectionViewModel _Bl1CharacterSection;
        private Bl1InventorySectionViewModel _Bl1InventorySection;
        private Bl1ProgressSectionViewModel _Bl1ProgressSection;
        private Bl1ProfileSectionViewModel _Bl1ProfileSection;

        [TjImport(typeof(Bl1CharacterSectionViewModel))]
        public Bl1CharacterSectionViewModel Bl1CharacterSection
        {
            get { return this._Bl1CharacterSection; }
            set { this._Bl1CharacterSection = value; }
        }

        [TjImport(typeof(Bl1InventorySectionViewModel))]
        public Bl1InventorySectionViewModel Bl1InventorySection
        {
            get { return this._Bl1InventorySection; }
            set { this._Bl1InventorySection = value; }
        }

        [TjImport(typeof(Bl1ProgressSectionViewModel))]
        public Bl1ProgressSectionViewModel Bl1ProgressSection
        {
            get { return this._Bl1ProgressSection; }
            set { this._Bl1ProgressSection = value; }
        }

        [TjImport(typeof(Bl1ProfileSectionViewModel))]
        public Bl1ProfileSectionViewModel Bl1ProfileSection
        {
            get { return this._Bl1ProfileSection; }
            set { this._Bl1ProfileSection = value; }
        }

        // Borderlands 3 sections (2026-12-18): same section
        // slots, Oak-shaped contents. SectionViewModelForIndex
        // returns these while Borderlands 3 is the active game.
        private OakCharacterSectionViewModel _OakCharacterSection;
        private OakInventorySectionViewModel _OakInventorySection;
        private OakProgressSectionViewModel _OakProgressSection;
        private OakProfileSectionViewModel _OakProfileSection;

        [TjImport(typeof(OakCharacterSectionViewModel))]
        public OakCharacterSectionViewModel OakCharacterSection
        {
            get { return this._OakCharacterSection; }
            set { this._OakCharacterSection = value; }
        }

        [TjImport(typeof(OakInventorySectionViewModel))]
        public OakInventorySectionViewModel OakInventorySection
        {
            get { return this._OakInventorySection; }
            set { this._OakInventorySection = value; }
        }

        [TjImport(typeof(OakProgressSectionViewModel))]
        public OakProgressSectionViewModel OakProgressSection
        {
            get { return this._OakProgressSection; }
            set { this._OakProgressSection = value; }
        }

        [TjImport(typeof(OakProfileSectionViewModel))]
        public OakProfileSectionViewModel OakProfileSection
        {
            get { return this._OakProfileSection; }
            set { this._OakProfileSection = value; }
        }

        // Borderlands 4 sections (2026-12-19): same section
        // slots, Oak2/YAML-shaped contents.
        // SectionViewModelForIndex returns these while
        // Borderlands 4 is the active game.
        private Bl4CharacterSectionViewModel _Bl4CharacterSection;
        private Bl4InventorySectionViewModel _Bl4InventorySection;
        private Bl4ProgressSectionViewModel _Bl4ProgressSection;
        private Bl4ProfileSectionViewModel _Bl4ProfileSection;

        [TjImport(typeof(Bl4CharacterSectionViewModel))]
        public Bl4CharacterSectionViewModel Bl4CharacterSection
        {
            get { return this._Bl4CharacterSection; }
            set { this._Bl4CharacterSection = value; }
        }

        [TjImport(typeof(Bl4InventorySectionViewModel))]
        public Bl4InventorySectionViewModel Bl4InventorySection
        {
            get { return this._Bl4InventorySection; }
            set { this._Bl4InventorySection = value; }
        }

        [TjImport(typeof(Bl4ProgressSectionViewModel))]
        public Bl4ProgressSectionViewModel Bl4ProgressSection
        {
            get { return this._Bl4ProgressSection; }
            set { this._Bl4ProgressSection = value; }
        }

        [TjImport(typeof(Bl4ProfileSectionViewModel))]
        public Bl4ProfileSectionViewModel Bl4ProfileSection
        {
            get { return this._Bl4ProfileSection; }
            set { this._Bl4ProfileSection = value; }
        }

        [TjImport(typeof(CharacterDetailsViewModel))]
        public CharacterDetailsViewModel CharacterDetails
        {
            get { return this._CharacterDetails; }
            set { this._CharacterDetails = value; }
        }

        [TjImport(typeof(ProgressExtrasViewModel))]
        public ProgressExtrasViewModel ProgressExtras
        {
            get { return this._ProgressExtras; }
            set { this._ProgressExtras = value; }
        }

        [TjImport(typeof(InventoryExtrasViewModel))]
        public InventoryExtrasViewModel InventoryExtras
        {
            get { return this._InventoryExtras; }
            set { this._InventoryExtras = value; }
        }

        [TjImport(typeof(ModsViewModel))]
        public ModsViewModel Mods
        {
            get { return this._Mods; }

            set
            {
                this._Mods = value;
                this.NotifyOfPropertyChange(nameof(Mods));
            }
        }

        [TjImport(typeof(SettingsViewModel))]
        public SettingsViewModel Settings
        {
            get { return this._Settings; }

            set
            {
                this._Settings = value;
                this.NotifyOfPropertyChange(nameof(Settings));
            }
        }
        #endregion

        #region Fields
        private SaveLoad _SaveLoad;
        private string _SavePath;
        private SaveFile _SaveFile;
        private string _Bl1SavePath;
        private TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame _Bl1SaveGame;
        private string _OakSavePath;
        private TJ.Borderlands.SaveFormats.OakSaveFile _OakSaveFile;
        private string _Bl4SavePath;
        private TJ.Borderlands.SaveFormats.Oak2SaveFile _Bl4SaveFile;
        private TJ.Borderlands.SaveFormats.Oak2Account _Bl4Account;
        private string _ProfilePath;
        private ProfileFile _ProfileFile;
        // Unsaved profile changes guard state for the
        // Borderlands 2 / Pre-Sequel profile.bin: baseline hash
        // of the bytes a profile save would write (captured on
        // open and after every successful write) and the opened
        // payload, so a discard restores exactly what was
        // opened. The Borderlands 3 / Wonderlands and
        // Borderlands 1 profile panels carry their own.
        private string _ProfileBaselineHash;
        private byte[] _ProfileSnapshotPayload;
        private readonly ICommand _NewSaveFromPlayerClass;

        private bool _IsGeneralSelected;
        private bool _IsFirstAboutSelection;
        private bool _ProfilePromptShown;
        private bool _IsAboutSelected;
        // Added 2026-12-01 (TJRitz fork): the one source of truth for
        // which section is showing. The section dropdown and the tab
        // strip bind their SelectedIndex to this (they used to bind
        // TwoWay to each other in a chain, so any one of them
        // coercing its index to -1 — a collapsed selector, a hidden
        // item — emptied the whole content area: every tab rendered
        // black). 16 is Updates, matching the _IsAboutSelected start
        // below.
        //
        // Reworked 2026-12-01 (build #243): the TabControl that used
        // to host the sections is gone. Even with the guarded index,
        // save-dependent sections still presented as a black pane
        // with no save open (Terry, builds #222 and #241) while
        // app-level sections (Settings, Updates) rendered — the
        // failure lived in the TabControl content-presentation path
        // (selection, IsSelected sync and content hosting all had to
        // agree before a byte of section chrome reached the screen).
        // The content area is now a single ContentControl bound to
        // ActiveSection below: changing the index swaps the section
        // viewmodel, Caliburn locates and binds its view, and the
        // section renders immediately — save or no save. Save-gated
        // sections stay disabled until a save opens and show an
        // empty-state card instead of a black pane.
        private int _SelectedSectionIndex = 5; // Updates (grouped sections, 2026-12-03; Mods inserted 2026-12-05)

        // Section indices, in picker order. Grouped 2026-12-03
        // (Terry's restructure): six sections, each hosting the
        // panels that share its job. The old Raw property grid is
        // gone — its fields live in readable panels now (Character
        // Details, Progress Extras, Inventory Extras).
        private const int SectionCharacter = 0;
        private const int SectionInventory = 1;
        private const int SectionProgress = 2;
        private const int SectionProfile = 3;
        private const int SectionMods = 4; // Game Patches + Text Mods + SDK Mods (2026-12-05)
        private const int SectionUpdates = 5;
        private const int SectionSettings = 6;
        private const int SectionErrorLog = 7; // own section (Terry, 2026-12-03): buried at the bottom of Updates, nobody would find it
        private bool _steamCloudWarningShown;
        private bool _IsHybridSelected;
        private bool _IsTJRecommendationsSelected;
        #endregion

        #region Properties
        public IEnumerable<PlayerClassDefinition> PlayerClasses
        {
            get
            {
                // BL1's classes live in the BL1 tables, not the
                // (deliberately empty) BL1 GameInfoSet.
                if (GameModules.Current.Kind == GameKind.Borderlands1)
                {
                    return TJ.Borderlands.GameInfo.Bl1.Bl1Data.NewCharacterClasses;
                }

                return InfoManager.PlayerClasses.Items
                                  .Select(kv => kv.Value)
                                  .Distinct()
                                  .OrderBy(dp => dp.SortOrder);
            }
        }

        public string SavePath
        {
            get { return this._SavePath; }
            private set
            {
                if (this._SavePath != value)
                {
                    this._SavePath = value;
                    this.NotifyOfPropertyChange(nameof(SavePath));
                    this.NotifyOfPropertyChange(nameof(CanWriteSave));
                    // Keep the Save Library's "open now" marker
                    // on the save being edited (opens, Save As
                    // and New all land here).
                    if (this._SaveLibrary != null)
                    {
                        this._SaveLibrary.SetCurrentlyOpen(value);
                    }
                }
            }
        }

        public SaveFile SaveFile
        {
            get { return this._SaveFile; }
            private set
            {
                if (this._SaveFile != value)
                {
                    this._SaveFile = value;
                    this.NotifyOfPropertyChange(nameof(SaveFile));
                    this.NotifyOfPropertyChange(nameof(IsSectionPickerVisible));
                    this.NotifyOfPropertyChange(nameof(IsGameSwitcherEnabled));
                    this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
                    this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
                    this.NotifyOfPropertyChange(nameof(CanWriteSaveAs));
                }
            }
        }

        // A real close (Terry, 2026-12-03): nulling SaveFile
        // alone left every section still showing the closed
        // save's data, because opening a save copies its data
        // into fourteen view models. Closing now empties all
        // of them, so no tab can display — or act on — a save
        // that is no longer open. Used by the game switcher
        // and by the failed-open cleanup.
        // Borderlands 1 open state (BL1 phase 1): parallel to
        // SaveFile/SavePath — exactly one game's save is open at
        // a time, and CloseSave clears both.
        public TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame Bl1SaveGame
        {
            get { return this._Bl1SaveGame; }
            private set
            {
                if (this._Bl1SaveGame != value)
                {
                    this._Bl1SaveGame = value;
                    this.NotifyOfPropertyChange(nameof(Bl1SaveGame));
                    this.NotifyOfPropertyChange(nameof(IsBl1SaveOpen));
                    this.NotifyOfPropertyChange(nameof(IsSectionPickerVisible));
                    this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
                    this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
                    this.NotifyOfPropertyChange(nameof(CanWriteSaveAs));
                }
            }
        }

        public string Bl1SavePath
        {
            get { return this._Bl1SavePath; }
            private set
            {
                if (this._Bl1SavePath != value)
                {
                    this._Bl1SavePath = value;
                    this.NotifyOfPropertyChange(nameof(Bl1SavePath));
                    this.NotifyOfPropertyChange(nameof(CanWriteSave));
                }
            }
        }

        public bool IsBl1SaveOpen
        {
            get { return this._Bl1SaveGame != null; }
        }

        // Borderlands 3 open state (2026-12-18): parallel to
        // SaveFile/SavePath and Bl1SaveGame/Bl1SavePath —
        // exactly one game's character save is open at a time,
        // and CloseSave clears all three.
        public TJ.Borderlands.SaveFormats.OakSaveFile OakSaveFile
        {
            get { return this._OakSaveFile; }
            private set
            {
                if (this._OakSaveFile != value)
                {
                    this._OakSaveFile = value;
                    this.NotifyOfPropertyChange(nameof(OakSaveFile));
                    this.NotifyOfPropertyChange(nameof(IsOakSaveOpen));
                    this.NotifyOfPropertyChange(nameof(IsSectionPickerVisible));
                    this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
                    this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
                    this.NotifyOfPropertyChange(nameof(CanWriteSaveAs));
                }
            }
        }

        public string OakSavePath
        {
            get { return this._OakSavePath; }
            private set
            {
                if (this._OakSavePath != value)
                {
                    this._OakSavePath = value;
                    this.NotifyOfPropertyChange(nameof(OakSavePath));
                    this.NotifyOfPropertyChange(nameof(CanWriteSave));
                    if (this._SaveLibrary != null)
                    {
                        this._SaveLibrary.SetCurrentlyOpen(value);
                    }
                }
            }
        }

        public bool IsOakSaveOpen
        {
            get { return this._OakSaveFile != null; }
        }

        // Borderlands 4 open state (2026-12-19): parallel to
        // the Oak state above — exactly one game's character
        // save is open at a time, and CloseSave clears all.
        // The account is the key source only; it is never
        // logged or shown.
        public TJ.Borderlands.SaveFormats.Oak2SaveFile Bl4SaveFile
        {
            get { return this._Bl4SaveFile; }
            private set
            {
                if (this._Bl4SaveFile != value)
                {
                    this._Bl4SaveFile = value;
                    this.NotifyOfPropertyChange(nameof(Bl4SaveFile));
                    this.NotifyOfPropertyChange(nameof(IsBl4SaveOpen));
                    this.NotifyOfPropertyChange(nameof(IsSectionPickerVisible));
                    this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
                    this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
                    this.NotifyOfPropertyChange(nameof(CanWriteSaveAs));
                }
            }
        }

        public string Bl4SavePath
        {
            get { return this._Bl4SavePath; }
            private set
            {
                if (this._Bl4SavePath != value)
                {
                    this._Bl4SavePath = value;
                    this.NotifyOfPropertyChange(nameof(Bl4SavePath));
                    this.NotifyOfPropertyChange(nameof(CanWriteSave));
                    if (this._SaveLibrary != null)
                    {
                        this._SaveLibrary.SetCurrentlyOpen(value);
                    }
                }
            }
        }

        public bool IsBl4SaveOpen
        {
            get { return this._Bl4SaveFile != null; }
        }

        private static bool IsOakKind(GameKind kind)
        {
            return kind == GameKind.Borderlands3 ||
                   kind == GameKind.Wonderlands;
        }

        private static bool IsBl4Kind(GameKind kind)
        {
            return kind == GameKind.Borderlands4;
        }

        private static GameKind OakKindFor(
            TJ.Borderlands.SaveFormats.OakGame game)
        {
            return game == TJ.Borderlands.SaveFormats.OakGame.Wonderlands
                ? GameKind.Wonderlands
                : GameKind.Borderlands3;
        }

        public bool IsAnySaveOpen
        {
            get
            {
                return this._SaveFile != null ||
                       this._Bl1SaveGame != null ||
                       this._OakSaveFile != null ||
                       this._Bl4SaveFile != null;
            }
        }

        // Toolbar Save enablement across both save pipelines.
        public bool CanWriteSave
        {
            get
            {
                return string.IsNullOrEmpty(this._SavePath) == false ||
                       string.IsNullOrEmpty(this._Bl1SavePath) == false ||
                       string.IsNullOrEmpty(this._OakSavePath) == false ||
                       string.IsNullOrEmpty(this._Bl4SavePath) == false;
            }
        }

        public bool CanWriteSaveAs
        {
            get { return this.IsAnySaveOpen; }
        }

        public void CloseSave()
        {
            this.SaveFile = null;
            this.SavePath = null;
            this.Bl1SaveGame = null;
            this.Bl1SavePath = null;
            this.OakSaveFile = null;
            this.OakSavePath = null;
            this.Bl4SaveFile = null;
            this.Bl4SavePath = null;
            this._Bl4Account = null;
            if (this._Bl4CharacterSection != null)
            {
                this._Bl4CharacterSection.ClearData();
            }

            if (this._Bl4InventorySection != null)
            {
                this._Bl4InventorySection.ClearData();
            }

            if (this._Bl4ProgressSection != null)
            {
                this._Bl4ProgressSection.ClearData();
            }

            if (this._Bl4ProfileSection != null)
            {
                this._Bl4ProfileSection.ClearData();
            }

            if (this._OakCharacterSection != null)
            {
                this._OakCharacterSection.ClearData();
            }

            if (this._OakInventorySection != null)
            {
                this._OakInventorySection.ClearData();
            }

            if (this._OakProgressSection != null)
            {
                this._OakProgressSection.ClearData();
            }

            if (this._OakProfileSection != null)
            {
                this._OakProfileSection.ClearData();
            }

            if (this._Bl1CharacterSection != null)
            {
                this._Bl1CharacterSection.ClearData();
            }

            if (this._Bl1InventorySection != null)
            {
                this._Bl1InventorySection.ClearData();
            }

            if (this._Bl1ProgressSection != null)
            {
                this._Bl1ProgressSection.ClearData();
            }

            if (this._Bl1ProfileSection != null)
            {
                this._Bl1ProfileSection.ClearData();
            }

            this.General.ClearData();
            this.Character.ClearData();
            this.Vehicle.ClearData();
            this.CurrencyOnHand.ClearData();
            this.Backpack.ClearData();
            this.Bank.ClearData();
            this.FastTravel.ClearData();
            this.Mission.ClearData();
            this.Skills.ClearData();
            this.BlackMarket.ClearData();
            this.CharacterDetails.ClearData();
            this.ProgressExtras.ClearData();
            this.InventoryExtras.ClearData();
            if (this._DlcUnlocks != null)
            {
                this._DlcUnlocks.ClearSave();
            }

            this.RefreshActiveSectionView();
            this._SavedBaselineHash = null;
        }

        // ---- Unsaved-changes guard (Terry, 2026-12-04) ----
        // Closing the window, opening another save, starting
        // a new one or switching games used to throw edits
        // away silently. The guard hashes the exact bytes a
        // save would write: the baseline is captured when a
        // save opens and after every successful write, so
        // "dirty" means precisely "saving would change the
        // file" — no edit-tracking across hundreds of
        // setters, and a save that was opened and untouched
        // never prompts.
        private string _SavedBaselineHash;

        private static string HashBytes(byte[] bytes)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                return Convert.ToBase64String(sha.ComputeHash(bytes));
            }
        }

        private byte[] SerializeCurrentSaveBytes()
        {
            if (this._Bl4SaveFile != null)
            {
                return this.SerializeBl4Bytes();
            }

            if (this._OakSaveFile != null)
            {
                return this.SerializeOakBytes();
            }

            if (this._Bl1SaveGame != null)
            {
                return this.SerializeBl1Bytes();
            }

            if (this.SaveFile != null)
            {
                return this.SerializeSaveBytes(this.SaveFile);
            }

            return null;
        }

        private void CaptureSaveBaseline()
        {
            try
            {
                var bytes = this.SerializeCurrentSaveBytes();
                this._SavedBaselineHash = bytes == null ? null : HashBytes(bytes);
            }
            catch
            {
                // No baseline, no prompt: a save whose state
                // cannot serialize at open time must not nag
                // on every close. Saving itself still surfaces
                // the real error.
                this._SavedBaselineHash = null;
            }
        }

        // Grid cells commit on focus loss (Terry, build
        // #591): a value typed into a BL1 grid cell but not
        // yet committed (caption X clicked, Ctrl+S) must
        // count before the guard hashes the save or a write
        // happens, or the edit would vanish without the
        // prompt ever seeing it. Clearing keyboard focus
        // ends the pending cell edit synchronously, pushing
        // the typed text into the view model through the
        // normal commit path. The BL1 grid bindings parse
        // without throwing, so the commit cannot fail.
        private static void CommitPendingGridEdits()
        {
            try
            {
                Keyboard.ClearFocus();
            }
            catch
            {
                // No focus to clear: nothing pending either.
            }
        }

        public bool IsSaveDirty
        {
            get
            {
                CommitPendingGridEdits();

                if (this._SavedBaselineHash == null)
                {
                    return false;
                }

                try
                {
                    var bytes = this.SerializeCurrentSaveBytes();
                    return bytes != null && HashBytes(bytes) != this._SavedBaselineHash;
                }
                catch
                {
                    // State that no longer serializes is a
                    // change worth asking about; the Yes path
                    // surfaces the actual error.
                    return true;
                }
            }
        }

        // True when the caller may proceed (nothing to lose,
        // changes discarded, or changes saved). False means
        // the user cancelled or a save failed — the caller
        // must stop what it was doing. Covers the character
        // save first, then every open profile: closing,
        // switching games or opening another save/profile must
        // never throw profile edits away silently either.
        public bool ConfirmDiscardChanges(string action)
        {
            if (this.IsSaveDirty == true)
            {
                var path = this._Bl4SaveFile != null
                    ? this._Bl4SavePath
                    : this._OakSaveFile != null
                        ? this._OakSavePath
                        : this._Bl1SaveGame != null ? this._Bl1SavePath : this.SavePath;
                var name = string.IsNullOrEmpty(path) == true
                    ? "this save"
                    : Path.GetFileName(path);
                var result = ThemedMessageBox.Show(
                    "You have unsaved changes to " + name + ".\n\nSave them before " + action + "?",
                    "Unsaved Changes",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);
                if (result == MessageBoxResult.Cancel)
                {
                    return false;
                }

                if (result == MessageBoxResult.Yes &&
                    this.SaveCurrentSaveSync() == false)
                {
                    return false;
                }
            }

            return this.ConfirmDiscardProfileChanges(action);
        }

        // Every open profile gets its own save / discard /
        // cancel when it is dirty. A profile that is clean (or
        // not open) never prompts.
        private bool ConfirmDiscardProfileChanges(string action)
        {
            if (this.ConfirmDiscardWillowTwoProfile(action) == false)
            {
                return false;
            }

            if (this._OakProfileSection != null &&
                this._OakProfileSection.Profile != null &&
                this._OakProfileSection.Profile.ConfirmDiscardProfileChanges(action) == false)
            {
                return false;
            }

            if (this._Bl1ProfileSection != null &&
                this._Bl1ProfileSection.Profile != null &&
                this._Bl1ProfileSection.Profile.ConfirmDiscardProfileChanges(action) == false)
            {
                return false;
            }

            if (this._Bl4ProfileSection != null &&
                this._Bl4ProfileSection.Profile != null &&
                this._Bl4ProfileSection.Profile.ConfirmDiscardProfileChanges(action) == false)
            {
                return false;
            }

            return true;
        }

        // Plain-words failure for a message box, with the full
        // exception in the Error Log. See FriendlyError.
        private static string FriendlyLogged(string what, Exception ex)
        {
            return FriendlyError.LoggedMessage(
                what, ex,
                (message, error) =>
                    global::TJ.Borderlands.SaveEdit.ErrorLog.Log(message, error));
        }

        // ---- Borderlands 2 / Pre-Sequel profile guard ----
        // The Profile panel exports into ProfileFile only on
        // save, and that export mutates the profile records.
        // Hashing therefore snapshots the payload first and
        // restores it after serializing, so checking for
        // unsaved changes never changes the open profile.

        private byte[] SerializeProfileBytesForHash()
        {
            var snapshot = this._ProfileFile.Profile.Serialize();
            try
            {
                this.Profile.ExportData(this._ProfileFile.Profile);
                using (var buffer = new MemoryStream())
                {
                    this._ProfileFile.Serialize(buffer);
                    return buffer.ToArray();
                }
            }
            finally
            {
                this._ProfileFile.Profile =
                    TJ.Borderlands.SaveFormats.WillowTwo.ProfileData.Deserialize(snapshot);
            }
        }

        private void CaptureProfileBaseline()
        {
            try
            {
                this._ProfileBaselineHash = this._ProfileFile == null
                    ? null
                    : HashBytes(this.SerializeProfileBytesForHash());
            }
            catch
            {
                this._ProfileBaselineHash = null;
            }
        }

        private bool IsWillowTwoProfileDirty
        {
            get
            {
                if (this._ProfileFile == null || this._ProfileBaselineHash == null)
                {
                    return false;
                }
                try
                {
                    return HashBytes(this.SerializeProfileBytesForHash()) !=
                           this._ProfileBaselineHash;
                }
                catch
                {
                    return true;
                }
            }
        }

        private void DiscardWillowTwoProfileEdits()
        {
            if (this._ProfileFile == null || this._ProfileSnapshotPayload == null)
            {
                return;
            }
            this._ProfileFile.Profile =
                TJ.Borderlands.SaveFormats.WillowTwo.ProfileData.Deserialize(
                    this._ProfileSnapshotPayload);
            this.Profile.ImportData(this._ProfileFile.Profile, this.Profile.GameKind);
            this.CaptureProfileBaseline();
        }

        private bool ConfirmDiscardWillowTwoProfile(string action)
        {
            return ProfileDirtyPrompt.Confirm(
                string.IsNullOrEmpty(this._ProfilePath) == true
                    ? null
                    : Path.GetFileName(this._ProfilePath),
                action,
                () => this.IsWillowTwoProfileDirty,
                () => this.SaveWillowTwoProfileSync(),
                () => this.DiscardWillowTwoProfileEdits());
        }

        // The profile write itself, shared by the Save Profile
        // button and the guard's Yes path: export, serialize
        // into memory, then the verified temp-file replace
        // with the pre-save backup. On success the baseline
        // and discard snapshot move to the written state.
        private void WriteWillowTwoProfileCore(string profilePath, ProfileFile profileFile)
        {
            this.Profile.ExportData(profileFile.Profile);

            byte[] writtenBytes;
            using (var buffer = new MemoryStream())
            {
                profileFile.Serialize(buffer);
                writtenBytes = buffer.ToArray();
            }

            WriteBytesVerified(
                profilePath,
                writtenBytes,
                bytes => ProfileFile.VerifySerialized(bytes),
                "Profile");

            this._ProfileSnapshotPayload = profileFile.Profile.Serialize();
            // Recapture through the same serialize-for-hash the
            // dirty check uses, so the baseline can never drift
            // from what the check computes.
            this.CaptureProfileBaseline();
            this.ShowSteamCloudWarningIfNeeded();
        }

        // Guard Yes path: the running-game trap applies here
        // exactly as on the Save Profile button. Returns false
        // when the user declines that warning; throws on a
        // failed write (the prompt shows the plain reason).
        private bool SaveWillowTwoProfileSync()
        {
            if (this.ProfileFile == null ||
                string.IsNullOrEmpty(this.ProfilePath) == true)
            {
                return false;
            }

            var profileModule = GameModules.For(this.Profile.GameKind);
            if (GameRunningCheck.IsGameExeRunning(
                    Path.GetFileNameWithoutExtension(
                        profileModule.ExeFileName)) == true &&
                ThemedMessageBox.Show(
                    GameRunningCheck.ProfileWarning(
                        profileModule.DisplayName, this.ProfilePath),
                    profileModule.DisplayName + " Is Running",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    MessageBoxResult.No) != MessageBoxResult.Yes)
            {
                return false;
            }

            this.WriteWillowTwoProfileCore(this.ProfilePath, this.ProfileFile);
            return true;
        }

        // The Save button's write, synchronously, for the
        // guard's Yes path. The user already said yes to
        // saving, so no second overwrite confirm — the
        // running-game trap and the platform-conversion
        // guard still apply, exactly as on a normal save.
        private bool SaveCurrentSaveSync()
        {
            try
            {
                if (this._Bl4SaveFile != null)
                {
                    var path = this._Bl4SavePath;
                    if (string.IsNullOrEmpty(path) == true)
                    {
                        path = this.PickSavePathSync();
                        if (path == null)
                        {
                            return false;
                        }
                    }

                    if (GameRunningCheck.IsGameExeRunning(
                            Path.GetFileNameWithoutExtension(
                                GameModules.Current.ExeFileName)) == true &&
                        ThemedMessageBox.Show(
                            GameRunningCheck.SaveWarning(
                                GameModules.Current.DisplayName, path),
                            GameModules.Current.DisplayName + " Is Running",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning,
                            MessageBoxResult.No) != MessageBoxResult.Yes)
                    {
                        return false;
                    }

                    this.WriteBl4Save(path);
                    this.Bl4SavePath = path;
                    return true;
                }

                if (this._OakSaveFile != null)
                {
                    var path = this._OakSavePath;
                    if (string.IsNullOrEmpty(path) == true)
                    {
                        path = this.PickSavePathSync();
                        if (path == null)
                        {
                            return false;
                        }
                    }

                    if (GameRunningCheck.IsGameExeRunning(
                            Path.GetFileNameWithoutExtension(
                                GameModules.Current.ExeFileName)) == true &&
                        ThemedMessageBox.Show(
                            GameRunningCheck.SaveWarning(
                                GameModules.Current.DisplayName, path),
                            GameModules.Current.DisplayName + " Is Running",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning,
                            MessageBoxResult.No) != MessageBoxResult.Yes)
                    {
                        return false;
                    }

                    this.WriteOakSave(path);
                    this.OakSavePath = path;
                    return true;
                }

                if (this._Bl1SaveGame != null)
                {
                    var path = this._Bl1SavePath;
                    if (string.IsNullOrEmpty(path) == true)
                    {
                        path = this.PickSavePathSync();
                        if (path == null)
                        {
                            return false;
                        }
                    }

                    if (GameRunningCheck.IsGameExeRunning(
                            Path.GetFileNameWithoutExtension(
                                GameModules.Current.ExeFileName)) == true &&
                        ThemedMessageBox.Show(
                            GameRunningCheck.SaveWarning(
                                GameModules.Current.DisplayName, path),
                            GameModules.Current.DisplayName + " Is Running",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning,
                            MessageBoxResult.No) != MessageBoxResult.Yes)
                    {
                        return false;
                    }

                    this.WriteBl1Save(path);
                    this.Bl1SavePath = path;
                    return true;
                }

                if (this.SaveFile != null)
                {
                    var path = this.SavePath;
                    if (string.IsNullOrEmpty(path) == true)
                    {
                        path = this.PickSavePathSync();
                        if (path == null)
                        {
                            return false;
                        }
                    }

                    if (GameRunningCheck.IsGameExeRunning(
                            Path.GetFileNameWithoutExtension(
                                GameModules.Current.ExeFileName)) == true &&
                        ThemedMessageBox.Show(
                            GameRunningCheck.SaveWarning(
                                GameModules.Current.DisplayName, path),
                            GameModules.Current.DisplayName + " Is Running",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning,
                            MessageBoxResult.No) != MessageBoxResult.Yes)
                    {
                        return false;
                    }

                    if (this.ConfirmPlatformConversion(this.SaveFile) == false)
                    {
                        return false;
                    }

                    this.WriteSave(path, this.SaveFile);
                    this.SavePath = path;
                    return true;
                }

                return true;
            }
            catch (Exception e)
            {
                ThemedMessageBox.Show(
                    FriendlyLogged("save your changes", e),
                    "Could Not Save",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return false;
            }
        }

        private string PickSavePathSync()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Borderlands saves (*.sav)|*.sav|All files (*.*)|*.*",
                DefaultExt = ".sav",
                AddExtension = true,
            };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }

        // Phase 1 (unified editor): the active game. Opening a save
        // sets it from detection; the toolbar switcher sets it by
        // hand (it drives New Save's classes and the gear browser).
        // Switching by hand while a save is open closes that save
        // first — with a prompt, since unsaved changes would be
        // lost (2026-12-03: the switcher used to be disabled while
        // a save was open, which read as broken; Terry's field
        // report. The data set still never swaps under an open
        // save — the save closes, then the game switches).
        public int GameIndex
        {
            // Picker order is release-date order (GameModules.All),
            // not enum order: index maps through the module list.
            get
            {
                var index = 0;
                foreach (var module in GameModules.All)
                {
                    if (module.Kind == GameModules.Current.Kind)
                    {
                        return index;
                    }

                    index++;
                }

                return 0;
            }
            set
            {
                var kind = GameModules.Current.Kind;
                var index = 0;
                foreach (var module in GameModules.All)
                {
                    if (index == value)
                    {
                        kind = module.Kind;
                        break;
                    }

                    index++;
                }

                if (kind == GameModules.Current.Kind)
                {
                    return;
                }

                // Switching closes the open save, and a dirty
                // profile prompts even when no character is
                // open. With unsaved changes the guard offers
                // save/discard/cancel; clean state just closes
                // (the old always-ask prompt fired even when
                // nothing was edited).
                if (this.ConfirmDiscardChanges("switching games") == false)
                {
                    // Snap the picker back to the game still open.
                    this.NotifyOfPropertyChange(nameof(GameIndex));
                    return;
                }

                if (this._SaveFile != null || this._Bl1SaveGame != null ||
                    this._OakSaveFile != null || this._Bl4SaveFile != null)
                {
                    this.CloseSave();
                }

                GameModules.SetCurrent(kind);
                // 1.4.1: Mods cards follow the shell's game
                // (they used to keep showing the previous
                // game's mods after a switch).
                if (this._Mods != null)
                {
                    this._Mods.FollowCurrentGame();
                }

                this.NotifyOfPropertyChange(nameof(GameIndex));
                this.NotifyOfPropertyChange(nameof(CurrentGameName));
                this.NotifyOfPropertyChange(nameof(PlayerClasses));
                // The save sections host per-game contents (BL1
                // swaps in its own section view models), so the
                // hosted view must re-resolve on a game switch.
                this.RefreshActiveSectionView();
                this.NotifyOfPropertyChange(nameof(ActiveSectionView));
                this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
                this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
                this.NotifyOfPropertyChange(nameof(ShowProfileEmptyState));
                this.NotifyOfPropertyChange(nameof(ProfileEmptyStateText));
                this.NotifyOfPropertyChange(nameof(CanWriteProfile));
                this.NotifyOfPropertyChange(nameof(ProfileHeaderText));
                this.NotifyOfPropertyChange(nameof(ShowInventoryViewPicker));
                // DLC Unlocks cards are per-game; rebuild them for
                // the newly picked game.
                if (this._DlcUnlocks != null)
                {
                    this._DlcUnlocks.Refresh();
                }
            }
        }

        public string CurrentGameName
        {
            get { return GameModules.Current.DisplayName; }
        }

        // Borderlands 1 edition picker (Terry, Dec 6,
        // 2026): the dropdown beside the game picker,
        // shown only while Borderlands 1 is the active
        // game. Index 0 = Original GOTY, 1 = GOTY
        // Enhanced. The choice is the single source for
        // every BL1 edition-dependent surface (Game
        // Patches switches, Text Mods deploy, SDK Mods
        // install) and is remembered across sessions;
        // first run defaults to the installed edition.
        public int Bl1EditionIndex
        {
            get
            {
                return SettingsViewModel.CurrentBl1Edition ==
                        GamePatcher.Bl1Edition.Original
                    ? 0
                    : 1;
            }
            set
            {
                if (value < 0 || value > 1)
                {
                    return;
                }

                var edition = value == 0
                    ? GamePatcher.Bl1Edition.Original
                    : GamePatcher.Bl1Edition.Enhanced;
                if (SettingsViewModel.CurrentBl1Edition == edition)
                {
                    return;
                }

                SettingsViewModel.SetBl1Edition(edition);
                this.NotifyOfPropertyChange(nameof(Bl1EditionIndex));
                if (this._Mods != null)
                {
                    this._Mods.OnBl1EditionChanged();
                }
            }
        }

        // Always switchable now: with a save open, switching asks
        // first and closes the save (see GameIndex above).
        public bool IsGameSwitcherEnabled
        {
            get { return true; }
        }

        private void ApplyDetectedGame(SaveFile saveFile)
        {
            GameModules.SetCurrent(saveFile.Game);
            if (this._Mods != null)
            {
                this._Mods.FollowCurrentGame();
            }

            this.NotifyOfPropertyChange(nameof(GameIndex));
            this.NotifyOfPropertyChange(nameof(CurrentGameName));
            this.NotifyOfPropertyChange(nameof(PlayerClasses));
            // Inventory-refresh fix (2026-12-05): the BL2/TPS open
            // and reload paths land here, and without re-resolving
            // the hosted section view the Inventory section kept
            // showing the previous game's (or the empty) panels —
            // the BL1 open path already refreshed, which is why
            // only BL2/TPS looked stale. Mirror the game-switch
            // refresh above so the section rebinds to the newly
            // detected game every time a save opens.
            this.RefreshActiveSectionView();
            this.NotifyOfPropertyChange(nameof(ActiveSectionView));
            this.NotifyOfPropertyChange(nameof(ActiveSection));
            this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
            this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
        }

        // Added 2026-11-29: profile.bin open state (Badass Rank / Tokens tab).
        public string ProfilePath
        {
            get { return this._ProfilePath; }
            private set
            {
                if (this._ProfilePath != value)
                {
                    this._ProfilePath = value;
                    this.NotifyOfPropertyChange(nameof(ProfilePath));
                    this.NotifyOfPropertyChange(nameof(IsSectionPickerVisible));
                    this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
                    this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
                    this.NotifyOfPropertyChange(nameof(ShowProfileEmptyState));
                }
            }
        }

        // Modified 2026-11-29: the section picker is always visible now,
        // even with nothing open. The Settings tab is app-level (not
        // gated on a save or profile), so the picker has to be reachable
        // on launch. Modified 2026-11-30: the picker is hidden in Tabs
        // navigation mode (Settings > navigation), where the tab strip
        // replaces it - the navigation style drives the visibility now,
        // and this property stays as the always-true gate underneath.
        public bool IsSectionPickerVisible
        {
            get { return true; }
        }

        public ProfileFile ProfileFile
        {
            get { return this._ProfileFile; }
            private set
            {
                if (this._ProfileFile != value)
                {
                    this._ProfileFile = value;
                    this.NotifyOfPropertyChange(nameof(ProfileFile));
                }
            }
        }

        [TjImport(typeof(SaveLoad))]
        public SaveLoad SaveLoad
        {
            get { return this._SaveLoad; }

            set
            {
                this._SaveLoad = value;
                this.NotifyOfPropertyChange(nameof(SaveLoad));
            }
        }

        // The four Is*Selected bools below used to drive TabItem
        // selection. Since build #243 they are views onto
        // SelectedSectionIndex: setting one true jumps to that
        // section, and OnSectionChanged keeps them in sync when the
        // index moves any other way (dropdown, tab strip).
        public bool IsGeneralSelected
        {
            get { return this._IsGeneralSelected; }
            set
            {
                if (value == true)
                {
                    this.SelectedSectionIndex = SectionCharacter;
                }
            }
        }

        // Added 2026-12-01 (TJRitz fork): see _SelectedSectionIndex.
        // A selector pushing -1 (nothing selected) is refused: the
        // current section stays and the change notification sends
        // the real index back to every selector, so the content
        // area can never be left showing nothing.
        // Startup section guard (2026-12-04): the launch-freeze
        // logs (builds #387/#392) show the shell opening with a
        // save-gated section active — chrome grayed, the
        // empty-state overlay eating every content click —
        // even though the startup section is Updates. The two
        // TwoWay-bound selectors (dropdown + tab strip) can
        // coerce the index while bindings first apply, before
        // the shell has loaded and before any user input is
        // possible. Until NotifyShellLoaded runs, a push to a
        // save-gated section with nothing open is coercion,
        // not a pick: refuse it the same way -1 is refused.
        private bool _ShellLoaded;

        public int SelectedSectionIndex
        {
            get { return this._SelectedSectionIndex; }
            set
            {
                if (value < 0)
                {
                    this.NotifyOfPropertyChange(nameof(SelectedSectionIndex));
                    return;
                }

                if (this._ShellLoaded == false &&
                    value != SectionUpdates &&
                    value != SectionMods &&
                    this.IsAnySaveOpen == false &&
                    string.IsNullOrEmpty(this._ProfilePath) == true)
                {
                    this.NotifyOfPropertyChange(nameof(SelectedSectionIndex));
                    return;
                }

                if (this._SelectedSectionIndex != value)
                {
                    this._SelectedSectionIndex = value;
                    this.NotifyOfPropertyChange(nameof(SelectedSectionIndex));
                    this.NotifyOfPropertyChange(nameof(ShowInventoryViewPicker));
                    this.OnSectionChanged();
                }
            }
        }

        // Added 2026-12-01 (build #243): the section viewmodel the
        // content host is showing.
        public object ActiveSection
        {
            get { return this.SectionViewModelForIndex(this._SelectedSectionIndex); }
        }

        // Inventory view picker (2026-12-03): sits in the
        // toolbar beside the game picker, shown only while the
        // Inventory section is active and the view-picker
        // layout is selected in Settings. It forwards to the
        // section view model's ViewIndex.
        public int InventoryViewIndex
        {
            get
            {
                return this._InventorySection != null
                    ? this._InventorySection.ViewIndex
                    : 0;
            }
            set
            {
                if (this._InventorySection != null)
                {
                    this._InventorySection.ViewIndex = value;
                }
                this.NotifyOfPropertyChange(nameof(InventoryViewIndex));
            }
        }

        public bool ShowInventoryViewPicker
        {
            get
            {
                return this._SelectedSectionIndex == SectionInventory &&
                       IsOakKind(GameModules.Current.Kind) == false &&
                       IsBl4Kind(GameModules.Current.Kind) == false &&
                       this._InventorySection != null &&
                       this._InventorySection.IsLayoutA == true;
            }
        }

        private bool _InventoryPickerHooked;

        public void HookInventoryPickerNotifications()
        {
            if (this._InventoryPickerHooked == true ||
                this._InventorySection == null)
            {
                return;
            }
            this._InventoryPickerHooked = true;
            this._InventorySection.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(InventorySectionViewModel.ViewIndex))
                {
                    this.NotifyOfPropertyChange(nameof(InventoryViewIndex));
                }
                if (e.PropertyName == nameof(InventorySectionViewModel.LayoutIndex))
                {
                    this.NotifyOfPropertyChange(nameof(ShowInventoryViewPicker));
                }
            };
        }

        // Fixed 2026-12-01 (build #243 follow-up): the section VIEW
        // the content host is showing, located and bound here under
        // a guard instead of through Caliburn's View.Model attached
        // property. View.Model locates the view inside a binding
        // update, so when locating or binding a section's view
        // threw (Backpack and Bank on build #243), the binding
        // engine swallowed it and the content area silently kept
        // showing the previous section — the dropdown moved, the
        // page did not. Hosting explicitly means a section always
        // swaps: either its real view, or a visible error card
        // naming the failure (also written to the error log).
        // Successfully built views are cached per section viewmodel
        // so switching back is instant and keeps scroll state;
        // failures are not cached, so re-picking the section
        // retries.
        private object _ActiveSectionView;
        private bool _ActiveSectionViewComputed;
        private readonly Dictionary<object, object> _SectionViewCache =
            new Dictionary<object, object>();

        public object ActiveSectionView
        {
            get
            {
                if (this._ActiveSectionViewComputed == false)
                {
                    this.RefreshActiveSectionView();
                }

                return this._ActiveSectionView;
            }
        }

        // Startup input fix (2026-12-04): the 1.1.0 launch
        // freeze logs show content clicks falling through to a
        // bare Grid while every enablement flag reads correct.
        // Once the shell has loaded: pin the startup section
        // (Updates, when nothing is open — the documented
        // launch state), recompute the hosted view so a
        // pre-import null view can never stick, and re-notify
        // every section binding so none sits on a stale
        // pre-load evaluation (overlay visibility / section
        // enablement).
        public void NotifyShellLoaded()
        {
            this._ShellLoaded = true;
            if (this.IsAnySaveOpen == false &&
                string.IsNullOrEmpty(this._ProfilePath) == true &&
                this._SelectedSectionIndex != SectionUpdates)
            {
                this._SelectedSectionIndex = SectionUpdates;
                this.NotifyOfPropertyChange(nameof(SelectedSectionIndex));
                this.OnSectionChanged();
            }

            this.RefreshSectionBindings();
        }

        public void RefreshSectionBindings()
        {
            this._ActiveSectionViewComputed = false;
            this.RefreshActiveSectionView();
            this.NotifyOfPropertyChange(nameof(SelectedSectionIndex));
            this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
            this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
            this.NotifyOfPropertyChange(nameof(ShowProfileEmptyState));
            this.NotifyOfPropertyChange(nameof(ActiveSectionView));
        }

        private void RefreshActiveSectionView()
        {
            var model = this.SectionViewModelForIndex(this._SelectedSectionIndex);
            if (model == null)
            {
                // A null model means the imports have not landed
                // yet — leave the computed flag unset so the next
                // read retries instead of pinning a blank section.
                this._ActiveSectionViewComputed = false;
                this._ActiveSectionView = null;
                return;
            }

            this._ActiveSectionViewComputed = true;

            object cached;
            if (this._SectionViewCache.TryGetValue(model, out cached) == true)
            {
                this._ActiveSectionView = cached;
                return;
            }

            try
            {
                var view = TjViewLocator.LocateForModel(model) as DependencyObject;
                if (view == null)
                {
                    throw new InvalidOperationException(
                        "No view could be located for " + model.GetType().Name + ".");
                }

                TjViewBinder.Bind(model, view);
                this._SectionViewCache[model] = view;
                this._ActiveSectionView = view;
            }
            catch (Exception ex)
            {
                var sectionName = model.GetType().Name.Replace("ViewModel", string.Empty);
                // Qualified: the ErrorLog tab property hides the
                // static ErrorLog class inside this class.
                global::TJ.Borderlands.SaveEdit.ErrorLog.Log(
                    "Section '" + sectionName + "' failed to load; showing the error card instead.",
                    ex);
                this._ActiveSectionView = BuildSectionErrorView(sectionName, ex);
            }
        }

        private static object BuildSectionErrorView(string sectionName, Exception ex)
        {
            var title = new TextBlock
            {
                Text = "The " + sectionName + " section failed to load.",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "TjText");

            // Show the innermost exception: view creation goes
            // through reflection, so the outer exception is usually
            // a TargetInvocationException whose message says
            // nothing. The inner one names the real failure (e.g.
            // the missing resource key behind the Backpack/Bank
            // load failure), so a screenshot of this card is
            // enough to identify it.
            var root = ex;
            while (root.InnerException != null)
            {
                root = root.InnerException;
            }

            var details = new TextBlock
            {
                Text = root.GetType().Name + ": " + root.Message +
                       "\n\nDetails were written to the error log (see the Error Log section). " +
                       "Picking the section again retries.",
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 560,
            };
            details.SetResourceReference(TextBlock.ForegroundProperty, "TjText");

            var stack = new StackPanel();
            stack.Children.Add(title);
            stack.Children.Add(details);

            var card = new Border
            {
                Child = stack,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(24),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            card.SetResourceReference(Border.BackgroundProperty, "TjSurface");
            card.SetResourceReference(Border.BorderBrushProperty, "TjBorder");
            return card;
        }

        // Save-dependent sections stay disabled until a save opens
        // (their chrome still renders — the empty-state card sits
        // over it). Profile waits for profile.bin. DLC Unlocks works
        // with either open: its save-side buttons need a save, its
        // profile unlock needs profile.bin, and each side disables
        // itself honestly when its file is missing. App-level
        // sections (Search Saves, TJ's Picks, Updates, Error Log,
        // Settings) are always enabled.
        public bool IsActiveSectionEnabled
        {
            get
            {
                switch (this._SelectedSectionIndex)
                {
                    case SectionProfile:
                        // Borderlands 3's profile panel opens
                        // profile.sav itself, so it is usable
                        // with nothing else open.
                        if (IsOakKind(GameModules.Current.Kind) ||
                            IsBl4Kind(GameModules.Current.Kind))
                        {
                            return true;
                        }

                        // Profile tools need profile.bin; the Black
                        // Market needs a save. Either one makes the
                        // section usable.
                        return this.IsAnySaveOpen ||
                               string.IsNullOrEmpty(this._ProfilePath) == false;
                    case SectionMods:
                    case SectionUpdates:
                    case SectionSettings:
                    case SectionErrorLog:
                        return true;
                    default:
                        return this.IsAnySaveOpen;
                }
            }
        }

        public bool ShowSaveEmptyState
        {
            get
            {
                if (this.IsAnySaveOpen == true)
                {
                    return false;
                }

                // The Profile section with only profile.bin open
                // is usable, so the save empty-state card must not
                // cover it.
                if (this._SelectedSectionIndex == SectionProfile &&
                    string.IsNullOrEmpty(this._ProfilePath) == false)
                {
                    return false;
                }

                return this._SelectedSectionIndex != SectionProfile &&
                       this._SelectedSectionIndex != SectionMods &&
                       this._SelectedSectionIndex != SectionUpdates &&
                       this._SelectedSectionIndex != SectionSettings &&
                       this._SelectedSectionIndex != SectionErrorLog;
            }
        }

        public bool ShowProfileEmptyState
        {
            get
            {
                // Borderlands 1 and Borderlands 3 profile panels
                // carry their own Open button, so the profile.bin
                // empty-state card must never cover them.
                if (GameModules.Current.Kind == GameKind.Borderlands1 ||
                    IsOakKind(GameModules.Current.Kind) ||
                    IsBl4Kind(GameModules.Current.Kind))
                {
                    return false;
                }

                return this._SelectedSectionIndex == SectionProfile &&
                       string.IsNullOrEmpty(this._ProfilePath) == true;
            }
        }

        // Toolbar Save Profile enablement across profile
        // formats: profile.bin for Borderlands 2 / The
        // Pre-Sequel, profile.sav for Borderlands 3.
        public bool CanWriteProfile
        {
            get
            {
                if (IsBl4Kind(GameModules.Current.Kind))
                {
                    return this._Bl4ProfileSection != null &&
                           this._Bl4ProfileSection.Profile != null &&
                           this._Bl4ProfileSection.Profile.CanEditProfile;
                }

                if (IsOakKind(GameModules.Current.Kind))
                {
                    return this._OakProfileSection != null &&
                           this._OakProfileSection.Profile != null &&
                           this._OakProfileSection.Profile.CanEditProfile &&
                           this._OakProfileSection.Profile.ProfileMatchesGame(
                               GameModules.Current.Kind);
                }

                return string.IsNullOrEmpty(this._ProfilePath) == false;
            }
        }

        public string ProfileHeaderText
        {
            get
            {
                if (IsBl4Kind(GameModules.Current.Kind))
                {
                    // Masked: the account folder in the path
                    // is the encryption key and is never shown.
                    var bl4Path = this._Bl4ProfileSection == null ||
                                  this._Bl4ProfileSection.Profile == null
                        ? null
                        : this._Bl4ProfileSection.Profile.ProfilePathText;
                    return string.IsNullOrEmpty(bl4Path) == true
                        ? "Choose Borderlands 4 profile.sav Here"
                        : bl4Path;
                }

                if (IsOakKind(GameModules.Current.Kind))
                {
                    var oakPath = this._OakProfileSection == null ||
                                  this._OakProfileSection.Profile == null
                        ? null
                        : this._OakProfileSection.Profile.ProfilePath;
                    return string.IsNullOrEmpty(oakPath) == true
                        ? "Choose " + GameModules.Current.DisplayName + " profile.sav Here"
                        : oakPath;
                }

                return string.IsNullOrEmpty(this._ProfilePath) == true
                    ? "Choose profile.bin Here"
                    : this._ProfilePath;
            }
        }

        // Empty Profile section wording, per game: Borderlands
        // 3 / Wonderlands profiles are profile.sav, never
        // profile.bin. (Their panels carry their own Open
        // button and the card stays hidden there; the wording
        // is still right if it ever shows.)
        public string ProfileEmptyStateText
        {
            get
            {
                if (IsOakKind(GameModules.Current.Kind) ||
                    IsBl4Kind(GameModules.Current.Kind))
                {
                    return "This section edits your " +
                           GameModules.Current.DisplayName +
                           " profile.sav. Open it to get started.";
                }
                if (GameModules.Current.Kind == GameKind.Borderlands1)
                {
                    return "This section edits your Borderlands 1 profile.bin. Open it to get started.";
                }
                return "This section edits profile.bin (Badass Rank and tokens). Open it to get started.";
            }
        }

        public bool IsProfileSectionActive
        {
            get { return this._SelectedSectionIndex == SectionProfile; }
        }

        private object SectionViewModelForIndex(int index)
        {
            // BL1 phase 1: while Borderlands 1 is the active
            // game, the four save sections host their BL1
            // counterparts — same slots, same names, BL1-shaped
            // contents (Terry's continuity rule).
            if (GameModules.Current.Kind == GameKind.Borderlands1)
            {
                switch (index)
                {
                    case SectionCharacter: return this._Bl1CharacterSection;
                    case SectionInventory: return this._Bl1InventorySection;
                    case SectionProgress: return this._Bl1ProgressSection;
                    case SectionProfile: return this._Bl1ProfileSection;
                }
            }

            // Borderlands 3 (2026-12-18): same slots, Oak
            // contents. Mods/Updates/Settings/Error Log stay
            // shared below.
            if (IsOakKind(GameModules.Current.Kind))
            {
                switch (index)
                {
                    case SectionCharacter: return this._OakCharacterSection;
                    case SectionInventory: return this._OakInventorySection;
                    case SectionProgress: return this._OakProgressSection;
                    case SectionProfile: return this._OakProfileSection;
                }
            }

            // Borderlands 4 (2026-12-19): same slots, Bl4
            // contents. Mods/Updates/Settings/Error Log stay
            // shared below.
            if (IsBl4Kind(GameModules.Current.Kind))
            {
                switch (index)
                {
                    case SectionCharacter: return this._Bl4CharacterSection;
                    case SectionInventory: return this._Bl4InventorySection;
                    case SectionProgress: return this._Bl4ProgressSection;
                    case SectionProfile: return this._Bl4ProfileSection;
                }
            }

            switch (index)
            {
                case SectionCharacter: return this._CharacterSection;
                case SectionInventory: return this._InventorySection;
                case SectionProgress: return this._ProgressSection;
                case SectionProfile: return this._ProfileSection;
                case SectionMods: return this._Mods;
                case SectionUpdates: return this._About;
                case SectionSettings: return this._Settings;
                case SectionErrorLog: return this._ErrorLog;
                default: return null;
            }
        }

        private void OnSectionChanged()
        {
            this.HookInventoryPickerNotifications();

            if (this._SelectedSectionIndex != SectionUpdates)
            {
                this._IsFirstAboutSelection = false;
            }

            this.SyncSelectedBools();
            this.RefreshActiveSectionView();
            this.NotifyOfPropertyChange(nameof(ActiveSection));
            this.NotifyOfPropertyChange(nameof(ActiveSectionView));
            this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
            this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
            this.NotifyOfPropertyChange(nameof(ShowProfileEmptyState));
            this.NotifyOfPropertyChange(nameof(IsProfileSectionActive));

            // Picking Profile asks for profile.bin the first time
            // (the old TabItem Selected event did this). Once
            // per session only: cancelling used to re-prompt on
            // every visit to the section (759 matrix), and the
            // empty Profile page already has its own Open
            // Profile button for when you are ready.
            if (this._SelectedSectionIndex == SectionProfile &&
                this._ProfilePromptShown == false)
            {
                this._ProfilePromptShown = true;
                var context = new TjActionExecutionContext { Target = this };
                TjCoroutine.BeginExecute(this.OpenProfileIfNeeded().GetEnumerator(), context, null);
            }

            // DLC Unlocks counts are read live from the sibling tabs,
            // so rebuild them every time the section is shown (edits
            // made in Fast Travel / Missions / Profile since the last
            // visit must show up).
            if (this._SelectedSectionIndex == SectionProgress &&
                this._DlcUnlocks != null)
            {
                this._DlcUnlocks.Refresh();
            }

            // Search Saves' quick-scan buttons follow the save
            // folders that exist right now.
            if (this._SelectedSectionIndex == SectionInventory &&
                this._SearchSaves != null)
            {
                this._SearchSaves.Refresh();
            }
        }

        private void SyncSelectedBools()
        {
            this._IsGeneralSelected = this._SelectedSectionIndex == SectionCharacter;
            this._IsAboutSelected = this._SelectedSectionIndex == SectionUpdates;
            this._IsHybridSelected = this._SelectedSectionIndex == SectionInventory;
            this._IsTJRecommendationsSelected = this._SelectedSectionIndex == SectionInventory;
            this.NotifyOfPropertyChange(nameof(IsGeneralSelected));
            this.NotifyOfPropertyChange(nameof(IsAboutSelected));
            this.NotifyOfPropertyChange(nameof(IsHybridSelected));
            this.NotifyOfPropertyChange(nameof(IsTJRecommendationsSelected));
        }

        public bool IsAboutSelected
        {
            get { return this._IsAboutSelected; }
            set
            {
                if (value == true)
                {
                    this.SelectedSectionIndex = SectionUpdates;
                }
            }
        }

        // Added 2026-11-30: Open in Hybrid Editor jumps to the
        // Hybrid tab with a weapon loaded (mirrors IsGeneralSelected).
        public bool IsHybridSelected
        {
            get { return this._IsHybridSelected; }
            set
            {
                if (value == true)
                {
                    this.SelectedSectionIndex = SectionInventory;
                }
            }
        }

        // Added 2026-11-30: TJ's Picks tab (mirrors IsHybridSelected).
        public bool IsTJRecommendationsSelected
        {
            get { return this._IsTJRecommendationsSelected; }
            set
            {
                if (value == true)
                {
                    this.SelectedSectionIndex = SectionInventory;
                }
            }
        }

        public ICommand NewSaveFromPlayerClass
        {
            get { return this._NewSaveFromPlayerClass; }
        }
        #endregion
        public ShellViewModel()
        {
            this._IsAboutSelected = true;
            this._IsFirstAboutSelection = true;
            this._NewSaveFromPlayerClass = new TjDelegateCommand<PlayerClassDefinition>(this.DoNewSaveFromPlayerClass);
        }

        private void MaybeSwitchToGeneral()
        {
            if (this.IsAboutSelected == true && this._IsFirstAboutSelection == true)
            {
                this.IsGeneralSelected = true;
            }
        }

        private void DoNewSaveFromPlayerClass(PlayerClassDefinition playerClass)
        {
            // New-menu cleanup (2026-12-05, Terry): the random-class
            // "New save" entry is gone — New opens straight to the
            // class list, and picking a class starts that save. The
            // unsaved-changes guard the random path carried moves
            // here so a class pick can never silently discard edits.
            if (this.ConfirmDiscardChanges("starting a new save") == false)
            {
                return;
            }

            if (IsOakKind(GameModules.Current.Kind) ||
                IsBl4Kind(GameModules.Current.Kind))
            {
                // Creating a Borderlands 3 / Wonderlands /
                // Borderlands 4 character from scratch is not
                // in this stream; start the character in game,
                // then open the save here.
                ThemedMessageBox.Show(
                    "New " + GameModules.Current.DisplayName + " characters start in game. Create your character there, then open the save here to edit it.",
                    GameModules.Current.DisplayName,
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            if (GameModules.Current.Kind == GameKind.Borderlands1)
            {
                var bl1Save = TJ.Borderlands.SaveFormats.WillowOne.Bl1NewSave.Create(playerClass.ResourcePath);
                this._Bl1CharacterSection.ImportData(bl1Save);
                this._Bl1InventorySection.ImportData(bl1Save);
                this._Bl1ProgressSection.ImportData(bl1Save);
                this._Bl1ProfileSection.ImportData(bl1Save);
                this.Bl1SavePath = null;
                this.Bl1SaveGame = bl1Save;
                this.CaptureSaveBaseline();
                this.RefreshActiveSectionView();
                this.NotifyOfPropertyChange(nameof(ActiveSectionView));
                this.MaybeSwitchToGeneral();
                return;
            }

            var saveFile = new SaveFile()
            {
                Platform = Platform.PC,
                Game = GameModules.Current.Kind,
                SaveGame = new TJ.Borderlands.SaveFormats.WillowTwo.Models.WillowTwoPlayerSaveGame()
                {
                    SaveGameId = 1,
                    SaveGuid = (GameGuid)SystemGuid.NewGuid(),
                    PlayerClass = playerClass.ResourcePath,
                    UIPreferences = new TJ.Borderlands.SaveFormats.WillowTwo.Models.UIPreferencesData()
                    {
                        CharacterName = Encoding.UTF8.GetBytes(playerClass.Name),
                    },
                    AppliedCustomizations = new List<string>()
                    {
                        "None",
                        "",
                        "",
                        "",
                        "None",
                    },
                },
            };

            TJ.Borderlands.SaveFormats.WillowTwo.SaveExpansion.ExtractExpansionSavedataFromUnloadableItemData(
                saveFile.SaveGame, saveFile.Game == TJ.Borderlands.GameInfo.GameKind.PreSequel);

            this.General.ImportData(saveFile.SaveGame, saveFile.Platform);
            this.Character.ImportData(saveFile.SaveGame);
            this.Vehicle.ImportData(saveFile.SaveGame);
            this.CurrencyOnHand.ImportData(saveFile.SaveGame);
            this.Backpack.ImportData(saveFile.SaveGame, saveFile.Platform);
            this.Bank.ImportData(saveFile.SaveGame, saveFile.Platform);
            this.FastTravel.ImportData(saveFile.SaveGame);
            this.Mission.ImportData(saveFile.SaveGame);
            this.Skills.ImportData(saveFile.SaveGame);
            this.BlackMarket.ImportData(saveFile.SaveGame);
            this.DlcUnlocks.ImportData(saveFile.SaveGame);
            this.CharacterDetails.ImportData(saveFile.SaveGame, saveFile.Platform);
            this.ProgressExtras.ImportData(saveFile.SaveGame);
            this.InventoryExtras.ImportData(saveFile.SaveGame, saveFile.Platform);
            this.SavePath = null;
            this.SaveFile = saveFile;
            this.MaybeSwitchToGeneral();
            this.CaptureSaveBaseline();
        }

        // Added 2026-11-30 (TJRitz fork): opening a save drops a backup
        // copy into a "backups" folder next to the exe, so a bad edit never
        // loses the original. A failed backup never blocks opening the
        // save — it is logged and ignored.
        private static void BackupSaveFile(string fileName)
        {
            CopyToBackupsFolder(fileName, "");
        }

        // Copies a file into the backups folder under a timestamped
        // name (tag is "" for open-time backups, "_presave" for the
        // copy taken right before a save replaces the file).
        // Returns the backup path, or null when the copy failed --
        // a failed backup is logged and never blocks the caller.
        private static string CopyToBackupsFolder(string fileName, string tag)
        {
            try
            {
                // v1.1: backups live in %APPDATA% so they survive
                // updates (AppPaths migrates the old folder).
                var backupDir = AppPaths.BackupsFolder;
                Directory.CreateDirectory(backupDir);
                var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                var baseName = Path.GetFileNameWithoutExtension(fileName);
                var extension = Path.GetExtension(fileName);
                var backupName = string.Format("{0}{1}_{2}{3}", baseName, tag, stamp, extension);
                var backupPath = Path.Combine(backupDir, backupName);
                for (int i = 1; File.Exists(backupPath) == true && i < 100; i++)
                {
                    backupName = string.Format("{0}{1}_{2}_{3}{4}", baseName, tag, stamp, i, extension);
                    backupPath = Path.Combine(backupDir, backupName);
                }

                File.Copy(fileName, backupPath);
                return backupPath;
            }
            catch (Exception ex)
            {
                // Qualified: the ErrorLog tab property hides the static
                // ErrorLog class inside this class.
                global::TJ.Borderlands.SaveEdit.ErrorLog.Log("Failed to back up file: " + fileName, ex);
                return null;
            }
        }

        // Writes bytes to path only after they have been proven
        // good, so a failed write can never brick the file that is
        // already there:
        //   1. verifyBytes runs on the in-memory bytes (SHA1 +
        //      block table + full load check);
        //   2. the bytes go to a temp file in the same folder, are
        //      re-read from disk, byte-compared and verified again;
        //   3. the current file (if any) is copied to the backups
        //      folder, then the temp file replaces it atomically
        //      (File.Replace keeps the replaced bytes as the .bak
        //      next to the save, like the game itself does);
        //   4. the replaced file is re-read and byte-compared; on
        //      any mismatch the pre-save backup is put back.
        // Every failure before step 3 leaves the original file
        // untouched, and every failure throws with a message that
        // says so. The old code wrote straight over the destination
        // with File.WriteAllBytes and verified afterwards, so a
        // verification failure (or a crash mid-write) left the bad
        // bytes as the only copy.
        private static void WriteBytesVerified(
            string path,
            byte[] writtenBytes,
            Action<byte[]> verifyBytes,
            string kindLabel)
        {
            try
            {
                verifyBytes(writtenBytes);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    kindLabel + " failed verification before writing: the new data did not pass " +
                    "the game's own checks (SHA1/CRC32). Your original file was not changed.",
                    ex);
            }

            var fullPath = Path.GetFullPath(path);
            var directory = Path.GetDirectoryName(fullPath);
            var tempPath = Path.Combine(
                directory,
                "." + Path.GetFileName(fullPath) + ".tmp-" +
                SystemGuid.NewGuid().ToString("N"));
            string backupPath = null;
            string bakPath = null;

            try
            {
                using (var stream = new FileStream(
                           tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(writtenBytes, 0, writtenBytes.Length);
                    stream.Flush();
                }

                var tempBytes = File.ReadAllBytes(tempPath);
                if (tempBytes.SequenceEqual(writtenBytes) == false)
                {
                    throw new InvalidOperationException(
                        kindLabel + " failed verification: the temporary file on disk does not " +
                        "match what was written. Your original file was not changed.");
                }

                try
                {
                    verifyBytes(tempBytes);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        kindLabel + " failed verification: the written data did not pass the " +
                        "game's own checks (SHA1/CRC32). Your original file was not changed.",
                        ex);
                }

                if (File.Exists(fullPath) == true)
                {
                    backupPath = CopyToBackupsFolder(fullPath, "_presave");

                    bakPath = fullPath + ".bak";
                    try
                    {
                        if (File.Exists(bakPath) == true)
                        {
                            File.Delete(bakPath);
                        }
                    }
                    catch
                    {
                    }

                    if (File.Exists(bakPath) == true)
                    {
                        bakPath = fullPath + ".bak-" + SystemGuid.NewGuid().ToString("N");
                    }

                    File.Replace(tempPath, fullPath, bakPath);
                }
                else
                {
                    File.Move(tempPath, fullPath);
                }

                tempPath = null;

                var onDiskBytes = File.ReadAllBytes(fullPath);
                if (onDiskBytes.SequenceEqual(writtenBytes) == false)
                {
                    var restoreSource = backupPath;
                    if ((restoreSource == null || File.Exists(restoreSource) == false) &&
                        bakPath != null && File.Exists(bakPath) == true)
                    {
                        restoreSource = bakPath;
                    }

                    string restoreNote;
                    if (restoreSource != null && File.Exists(restoreSource) == true)
                    {
                        try
                        {
                            var restoreTempPath = Path.Combine(
                                directory,
                                "." + Path.GetFileName(fullPath) + ".restore-" +
                                SystemGuid.NewGuid().ToString("N"));
                            File.Copy(restoreSource, restoreTempPath);
                            File.Replace(
                                restoreTempPath,
                                fullPath,
                                fullPath + ".failed-" + SystemGuid.NewGuid().ToString("N"));
                            restoreNote =
                                "Your original file was restored from the pre-save backup.";
                        }
                        catch
                        {
                            restoreNote =
                                "Restoring automatically failed; your pre-save backup is at: " +
                                restoreSource;
                        }
                    }
                    else
                    {
                        restoreNote =
                            "No pre-save backup could be made, so the file could not be restored automatically.";
                    }

                    throw new InvalidOperationException(
                        kindLabel + " failed verification after writing: the file on disk does " +
                        "not match what was written. " + restoreNote);
                }
            }
            finally
            {
                if (tempPath != null)
                {
                    try
                    {
                        File.Delete(tempPath);
                    }
                    catch
                    {
                    }
                }
            }
        }

        private bool IsCurrentlyOpenSave(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) == true)
            {
                return false;
            }

            string openPath = null;
            if (this._Bl4SaveFile != null)
            {
                openPath = this._Bl4SavePath;
            }
            else if (this._OakSaveFile != null)
            {
                openPath = this._OakSavePath;
            }
            else if (this._Bl1SaveGame != null)
            {
                openPath = this._Bl1SavePath;
            }
            else if (this.SaveFile != null)
            {
                openPath = this.SavePath;
            }

            if (string.IsNullOrEmpty(openPath) == true)
            {
                return false;
            }

            try
            {
                return string.Equals(
                    Path.GetFullPath(openPath),
                    Path.GetFullPath(fileName),
                    StringComparison.OrdinalIgnoreCase) == true;
            }
            catch
            {
                return string.Equals(openPath, fileName, StringComparison.OrdinalIgnoreCase) == true;
            }
        }

        // "Bring to front" for the already-open save: if a
        // non-save section (Mods, Updates, Settings, Error
        // Log) is showing, jump back to the save's Character
        // section. Save sections stay exactly where they are —
        // the editing session is untouched.
        private void BringOpenSaveToFront()
        {
            if (this._SelectedSectionIndex > SectionProfile)
            {
                this.IsGeneralSelected = true;
            }
        }

        public IEnumerable<TjResult> ReadSave()
        {
            string fileName = null;
            var platform = Platform.Invalid;

            foreach (var result in this.SaveLoad.OpenFile(s => fileName = s, p => platform = p))
            {
                yield return result;
            }

            if (fileName == null)
            {
                yield break;
            }

            foreach (var result in this.OpenSaveFromPath(fileName, platform, explicitReopen: true))
            {
                yield return result;
            }
        }

        // The one way a save gets opened (extracted 2026-12-02
        // for the Save Library): platform detection, the
        // on-open backup, game detection and every tab's import
        // — plus the Badass Mode notice and the broken-gear
        // dialogs below. The Open button reaches it through
        // ReadSave's dialog; a Save Library click reaches it
        // directly with Platform.Invalid (auto-detect, the
        // dialog's own default), so both routes behave
        // identically.
        public IEnumerable<TjResult> OpenSaveFromPath(string fileName, Platform platform)
        {
            foreach (var result in this.OpenSaveFromPath(fileName, platform, explicitReopen: false))
            {
                yield return result;
            }
        }

        private IEnumerable<TjResult> OpenSaveFromPath(string fileName, Platform platform, bool explicitReopen)
        {
            // 1.4.1: opening the save that is already open used
            // to reload it from disk, discarding the editing
            // session — and any unsaved changes with it, without
            // the user meaning to. Now it just brings the open
            // save to front. Picking the same file in the Open
            // dialog is an explicit reopen: with unsaved changes
            // it goes through the guard first, and only a
            // Save/Discard answer reloads.
            var guardDone = false;
            if (this.IsCurrentlyOpenSave(fileName) == true)
            {
                if (explicitReopen == true && this.IsSaveDirty == true)
                {
                    if (this.ConfirmDiscardChanges("reopening this save") == false)
                    {
                        yield break;
                    }

                    guardDone = true;
                }
                else
                {
                    if (this.IsSaveDirty == true)
                    {
                        yield return new ThemedMessageBoxResult(
                            Path.GetFileName(fileName) + " is already open with unsaved changes — showing it now instead of reloading it and losing them.",
                            "Already open")
                            .WithIcon(MessageBoxImage.Information);
                    }

                    this.BringOpenSaveToFront();
                    yield break;
                }
            }

            // Opening replaces whatever is open; unsaved
            // changes get their save/discard/cancel first.
            if (guardDone == false &&
                this.ConfirmDiscardChanges("opening another save") == false)
            {
                yield break;
            }

            SaveFile saveFile = null;

            yield return new TjDelegateResult(
                () =>
                {
                    // BL1 phase 1: a WSG file is a Borderlands 1
                    // save — it takes its own open path (own
                    // codec, own sections) instead of the
                    // WillowTwo pipeline below.
                    var probe = File.ReadAllBytes(fileName);
                    if (TJ.Borderlands.SaveFormats.OakSaveFile.IsOakSave(probe) == true)
                    {
                        this.OpenOakSave(fileName, probe);
                        return;
                    }

                    if (TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.IsBl1Save(probe) == true)
                    {
                        this.OpenBl1Save(fileName, probe);
                        return;
                    }

                    // Borderlands 4: the account folder in the
                    // path names the key, so a save in its
                    // SaveGames tree decrypts directly. A
                    // copied save opens the same way while
                    // Borderlands 4 is the active game (the
                    // account prompt asks for the id); other
                    // games' bad saves never reach that prompt.
                    if (this.TryOpenBl4Save(fileName, probe) == true)
                    {
                        return;
                    }

                    // Console P0 pack (2026-12-02): platform
                    // auto-detection — the file identifies itself;
                    // the dialog filter is now only an override.
                    saveFile = SaveOpenHelper.OpenSaveFile(fileName, platform);

                    // Added 2026-11-30 (TJRitz fork): opening a save drops a
                    // backup copy into a "backups" folder next to the exe -
                    // unless the user turned backups off in Settings.
                    if (SettingsViewModel.CurrentAutoBackupOnOpen == true)
                    {
                        BackupSaveFile(fileName);
                    }

                    try
                    {
                        this.ApplyDetectedGame(saveFile);

                        TJ.Borderlands.SaveFormats.WillowTwo.SaveExpansion.ExtractExpansionSavedataFromUnloadableItemData(
                            saveFile.SaveGame, saveFile.Game == TJ.Borderlands.GameInfo.GameKind.PreSequel);

                        this.General.ImportData(saveFile.SaveGame, saveFile.Platform);
                        this.Character.ImportData(saveFile.SaveGame);
                        this.Vehicle.ImportData(saveFile.SaveGame);
                        this.CurrencyOnHand.ImportData(saveFile.SaveGame);
                        this.Backpack.ImportData(saveFile.SaveGame, saveFile.Platform);
                        this.Bank.ImportData(saveFile.SaveGame, saveFile.Platform);
                        this.FastTravel.ImportData(saveFile.SaveGame);
                        this.Mission.ImportData(saveFile.SaveGame);
                        this.Skills.ImportData(saveFile.SaveGame);
                        this.BlackMarket.ImportData(saveFile.SaveGame);
                        this.DlcUnlocks.ImportData(saveFile.SaveGame);
            this.CharacterDetails.ImportData(saveFile.SaveGame, saveFile.Platform);
            this.ProgressExtras.ImportData(saveFile.SaveGame);
            this.InventoryExtras.ImportData(saveFile.SaveGame, saveFile.Platform);
                        this.SavePath = fileName;
                        this.SaveFile = saveFile;
                        this.MaybeSwitchToGeneral();
                        this.CaptureSaveBaseline();
                    }
                    catch (Exception)
                    {
                        this.CloseSave();
                        throw;
                    }
                })
                .Rescue<DllNotFoundException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyLogged("open that save", x), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveFormatException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyLogged("open that save", x), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveCorruptionException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyLogged("open that save", x), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyLogged("open that save", x),
                        "Could Not Open Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());


            if (saveFile != null &&
                saveFile.SaveGame.IsBadassModeSaveGame == true)
            {
                saveFile.SaveGame.IsBadassModeSaveGame = false;
                // The editor cleared Badass Mode itself; that
                // is not a user edit, so the baseline moves
                // with it instead of prompting on close.
                this.CaptureSaveBaseline();
                yield return
                    new ThemedMessageBoxResult(
                        "Your save file was set as 'Badass Mode', and this has now been cleared.\n\n" +
                        "See http://bit.ly/graveyardsav for more details.",
                        "Information")
                        .WithIcon(MessageBoxImage.Information);
            }

            // Safe Load (2026-12-02, requested by PapaSquirtz on
            // Reddit): a save carrying modded/custom content — a
            // custom class, custom skills, or custom gear — opens
            // with ONE plain-words heads-up covering everything
            // detected. Warn-only: loading is never blocked, the
            // editor preserves the data it does not understand,
            // and removing preserved gear is the user's explicit
            // choice (Keep is the default). This replaces the old
            // "weapons failed to load, remove them?" dialogs,
            // which framed modded gear as broken.
            if (this.SaveFile != null)
            {
                var modded = ModdedClassCheck.Check(this.SaveFile.SaveGame);
                var preservedBackpack = this.Backpack.CustomPreservedSlots;
                var preservedBank = this.Bank.CustomPreservedSlots;
                var preservedCount = preservedBackpack.Count + preservedBank.Count;
                var customItemCount =
                    this.Backpack.CustomUnknownCount + this.Bank.CustomUnknownCount;

                if (modded.IsModded == true ||
                    preservedCount > 0 ||
                    customItemCount > 0)
                {
                    var message = ModdedClassCheck.Describe(
                        modded, customItemCount, preservedCount);

                    if (preservedCount == 0)
                    {
                        yield return
                            new ThemedMessageBoxResult(message, "Safe Load — modded content")
                                .WithIcon(MessageBoxImage.Information);
                    }
                    else
                    {
                        var result = MessageBoxResult.No;
                        do
                        {
                            yield return
                                new ThemedMessageBoxResult(
                                    message +
                                    "\n\nRemove the custom gear from your save? No (the default) keeps it exactly as stored; Yes removes it." +
                                    (result != MessageBoxResult.Cancel
                                         ? "\n\nChoose Cancel to copy details to the clipboard."
                                         : ""),
                                    "Safe Load — modded content")
                                    .WithButton(result != MessageBoxResult.Cancel
                                                    ? MessageBoxButton.YesNoCancel
                                                    : MessageBoxButton.YesNo)
                                    .WithDefaultResult(MessageBoxResult.No)
                                    .WithResultDo(r => result = r)
                                    .WithIcon(MessageBoxImage.Information);
                            if (result == MessageBoxResult.Yes)
                            {
                                foreach (var preserved in preservedBackpack)
                                {
                                    this.Backpack.Slots.Remove(preserved);
                                }

                                foreach (var preserved in preservedBank)
                                {
                                    this.Bank.Slots.Remove(preserved);
                                }
                            }
                            else if (result == MessageBoxResult.Cancel)
                            {
                                var sb = new StringBuilder();
                                foreach (var preserved in preservedBackpack)
                                {
                                    sb.AppendLine("Backpack: " + preserved.DisplayName);
                                    sb.AppendLine(preserved.ErrorMessage);
                                    sb.AppendLine();
                                }

                                foreach (var preserved in preservedBank)
                                {
                                    sb.AppendLine("Bank: " + preserved.DisplayName);
                                    sb.AppendLine(preserved.ErrorMessage);
                                    sb.AppendLine();
                                }

                                if (TjClipboard.SetText(sb.ToString()) != TjClipboard.Result.Success)
                                {
                                    ThemedMessageBox.Show("Clipboard failure.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                                }
                            }
                        }
                        while (result == MessageBoxResult.Cancel);
                    }
                }
            }
        }

        // Modified 2026-11-29: Reload button (#122). Re-loads the currently
        // open save from disk, discarding any unsaved changes in the editor.
        // If the file on disk cannot be read, the editor keeps the save it
        // already has open instead of wiping it.
        public IEnumerable<TjResult> ReloadSave()
        {
            if (this._Bl4SaveFile != null)
            {
                foreach (var bl4Result in this.ReloadBl4Save())
                {
                    yield return bl4Result;
                }

                yield break;
            }

            if (this._OakSaveFile != null)
            {
                foreach (var oakResult in this.ReloadOakSave())
                {
                    yield return oakResult;
                }

                yield break;
            }

            if (this.SaveFile == null || string.IsNullOrEmpty(this.SavePath) == true)
            {
                yield return new ThemedMessageBoxResult("No save file is open to reload.", "Reload")
                    .WithIcon(MessageBoxImage.Information);
                yield break;
            }

            var result = MessageBoxResult.No;
            yield return new ThemedMessageBoxResult(
                    "Reload the save from disk? Any unsaved changes will be lost.",
                    "Reload")
                .WithButton(MessageBoxButton.YesNo)
                .WithDefaultResult(MessageBoxResult.No)
                .WithResultDo(r => result = r)
                .WithIcon(MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
            {
                yield break;
            }

            var savePath = this.SavePath;
            var platform = this.SaveFile.Platform;
            SaveFile saveFile = null;
            var reloaded = false;

            yield return new TjDelegateResult(
                () =>
                {
                    saveFile = SaveOpenHelper.OpenSaveFile(savePath, platform);

                    this.ApplyDetectedGame(saveFile);

                    TJ.Borderlands.SaveFormats.WillowTwo.SaveExpansion.ExtractExpansionSavedataFromUnloadableItemData(
                        saveFile.SaveGame, saveFile.Game == TJ.Borderlands.GameInfo.GameKind.PreSequel);

                    this.General.ImportData(saveFile.SaveGame, saveFile.Platform);
                    this.Character.ImportData(saveFile.SaveGame);
                    this.Vehicle.ImportData(saveFile.SaveGame);
                    this.CurrencyOnHand.ImportData(saveFile.SaveGame);
                    this.Backpack.ImportData(saveFile.SaveGame, saveFile.Platform);
                    this.Bank.ImportData(saveFile.SaveGame, saveFile.Platform);
                    this.FastTravel.ImportData(saveFile.SaveGame);
                    this.Mission.ImportData(saveFile.SaveGame);
                    this.Skills.ImportData(saveFile.SaveGame);
                    this.BlackMarket.ImportData(saveFile.SaveGame);
                    this.DlcUnlocks.ImportData(saveFile.SaveGame);
            this.CharacterDetails.ImportData(saveFile.SaveGame, saveFile.Platform);
            this.ProgressExtras.ImportData(saveFile.SaveGame);
            this.InventoryExtras.ImportData(saveFile.SaveGame, saveFile.Platform);
                    this.SavePath = savePath;
                    this.SaveFile = saveFile;
                    this.MaybeSwitchToGeneral();
                    // Reloaded state is the disk state again:
                    // the unsaved-changes baseline resets.
                    this.CaptureSaveBaseline();
                    reloaded = true;
                })
                .Rescue<DllNotFoundException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyLogged("reload that save", x), "Could Not Reload Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveFormatException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyLogged("reload that save", x), "Could Not Reload Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveCorruptionException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyLogged("reload that save", x), "Could Not Reload Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyLogged("reload that save", x),
                        "Could Not Reload Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (reloaded == true)
            {
                yield return new ThemedMessageBoxResult("Save reloaded from disk.", "Reload")
                    .WithIcon(MessageBoxImage.Information);
            }
        }

        // Added 2026-11-30: Hybrid tab's Save button writes the file right
        // now (the same write the toolbar Save does, without the coroutine
        // wrapper around it).
        public void SaveNow()
        {
            if (this.SaveFile == null || string.IsNullOrEmpty(this.SavePath) == true)
            {
                return;
            }

            // Added 2026-11-30 (TJRitz fork): "ask before overwriting a
            // save" - the Hybrid tab's Save button asks too.
            if (SettingsViewModel.CurrentConfirmBeforeOverwrite == true)
            {
                if (ThemedMessageBox.Show(
                        "Save over this file?\n\n" + this.SavePath,
                        "Save",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question) != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            // Added 2026-11-30 (TJRitz fork): the running-game trap
            // (see GameRunningCheck) — if the game is running it
            // will write its in-memory character back over this file
            // when it saves or quits, wiping the edit. Warn first.
            // The check follows the active game (Borderlands 2 or
            // The Pre-Sequel — both rewrite their saves the same way).
            if (GameRunningCheck.IsGameExeRunning(
                    Path.GetFileNameWithoutExtension(
                        GameModules.Current.ExeFileName)) == true)
            {
                if (ThemedMessageBox.Show(
                        GameRunningCheck.SaveWarning(
                            GameModules.Current.DisplayName, this.SavePath),
                        GameModules.Current.DisplayName + " Is Running",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning,
                        MessageBoxResult.No) != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            if (this.ConfirmPlatformConversion(this.SaveFile) == false)
            {
                return;
            }

            try
            {
                this.WriteSave(this.SavePath, this.SaveFile);
            }
            catch (Exception e)
            {
                ThemedMessageBox.Show(
                    FriendlyLogged("save your save", e),
                    "Could Not Save",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }


        // ---- Borderlands 4 open/write (2026-12-19) ----
        // The account folder in the save's path names its
        // encryption key (SaveGames\<account id>\Profiles\);
        // the id is derived locally and never logged or
        // shown. A save copied out of that tree asks for the
        // id once, and only while Borderlands 4 is the
        // active game, so another game's bad save never
        // reaches the prompt.

        private bool TryOpenBl4Save(string fileName, byte[] probe)
        {
            TJ.Borderlands.SaveFormats.Oak2Account account;
            bool fromPath = TJ.Borderlands.SaveFormats.Oak2Account.TryFromPath(
                fileName, out account);
            bool bl4Path = fileName.IndexOf(
                "Borderlands 4", StringComparison.OrdinalIgnoreCase) >= 0;
            if (fromPath == false && bl4Path == false &&
                IsBl4Kind(GameModules.Current.Kind) == false)
            {
                return false;
            }
            if (probe == null || probe.Length == 0 || probe.Length % 16 != 0)
            {
                if (bl4Path == true || IsBl4Kind(GameModules.Current.Kind) == true)
                {
                    throw new TJ.Borderlands.SaveFormats.SaveCorruptionException(
                        "This file is not a Borderlands 4 save I recognize — " +
                        "its size does not fit the game's save container.");
                }
                return false;
            }
            if (fromPath == false)
            {
                account = Bl4AccountIdPrompt.Ask(Path.GetFileName(fileName));
                if (account == null)
                {
                    return true;
                }
            }

            TJ.Borderlands.SaveFormats.Oak2SaveFile bl4Save;
            try
            {
                bl4Save = account.Open(probe);
            }
            catch (TJ.Borderlands.SaveFormats.SaveCorruptionException)
            {
                // A SaveGames-shaped path for another game, or
                // a wrong id: only claim the file when the
                // path or the active game says Borderlands 4,
                // so the plain reason reaches the player
                // instead of a WillowTwo misread.
                if (bl4Path == true || IsBl4Kind(GameModules.Current.Kind) == true)
                {
                    throw;
                }
                return false;
            }

            if (bl4Save.Kind == TJ.Borderlands.SaveFormats.Oak2SaveKind.Unknown)
            {
                ThemedMessageBox.Show(
                    "This Borderlands 4 file decrypted, but its contents are not a " +
                    "character or profile I recognize, so I will not guess at it.",
                    "Save Not Recognized", MessageBoxButton.OK, MessageBoxImage.Information);
                return true;
            }

            if (SettingsViewModel.CurrentAutoBackupOnOpen == true)
            {
                BackupSaveFile(fileName);
            }

            if (bl4Save.IsProfile == true)
            {
                // A profile is not a character: a clean
                // character from another game closes so the
                // game switch cannot strand it, while an open
                // Borderlands 4 character stays open beside
                // its profile. The guard already ran.
                if (this._Bl4SaveFile == null &&
                    (this._SaveFile != null || this._Bl1SaveGame != null ||
                     this._OakSaveFile != null))
                {
                    this.CloseSave();
                }

                GameModules.SetCurrent(GameKind.Borderlands4);
                if (this._Mods != null)
                {
                    this._Mods.FollowCurrentGame();
                }

                this._Bl4ProfileSection.Profile.ImportProfile(bl4Save, account, fileName);
                this.NotifyBl4GameChanged();
                this.SelectedSectionIndex = SectionProfile;
                this.RefreshActiveSectionView();
                this.NotifyOfPropertyChange(nameof(ActiveSectionView));
                this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
                this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
                this.NotifyOfPropertyChange(nameof(ShowProfileEmptyState));
                return true;
            }

            try
            {
                this.CloseSave();
                GameModules.SetCurrent(GameKind.Borderlands4);
                if (this._Mods != null)
                {
                    this._Mods.FollowCurrentGame();
                }
                this.NotifyBl4GameChanged();

                this._Bl4CharacterSection.ImportData(bl4Save);
                this._Bl4InventorySection.ImportData(bl4Save);
                this._Bl4ProgressSection.ImportData(bl4Save);
                this._Bl4ProfileSection.ImportData(bl4Save);

                this._Bl4Account = account;
                this.Bl4SavePath = fileName;
                this.Bl4SaveFile = bl4Save;
                this.CaptureSaveBaseline();
                this.RefreshActiveSectionView();
                this.NotifyOfPropertyChange(nameof(ActiveSectionView));
                this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
                this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
                this.MaybeSwitchToGeneral();
            }
            catch (Exception)
            {
                this.CloseSave();
                throw;
            }
            return true;
        }

        private void NotifyBl4GameChanged()
        {
            this.NotifyOfPropertyChange(nameof(GameIndex));
            this.NotifyOfPropertyChange(nameof(CurrentGameName));
            this.NotifyOfPropertyChange(nameof(PlayerClasses));
            this.NotifyOfPropertyChange(nameof(CanWriteProfile));
            this.NotifyOfPropertyChange(nameof(ProfileHeaderText));
            this.NotifyOfPropertyChange(nameof(ShowInventoryViewPicker));
        }

        private IEnumerable<TjResult> ReloadBl4Save()
        {
            if (string.IsNullOrEmpty(this._Bl4SavePath) == true)
            {
                yield return new ThemedMessageBoxResult(
                    "No Borderlands 4 save file is open to reload.", "Reload")
                    .WithIcon(MessageBoxImage.Information);
                yield break;
            }

            var result = MessageBoxResult.No;
            yield return new ThemedMessageBoxResult(
                    "Reload the save from disk? Any unsaved changes will be lost.",
                    "Reload")
                .WithButton(MessageBoxButton.YesNo)
                .WithDefaultResult(MessageBoxResult.No)
                .WithResultDo(r => result = r)
                .WithIcon(MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
            {
                yield break;
            }

            var savePath = this._Bl4SavePath;
            var account = this._Bl4Account;
            var reloaded = false;
            yield return new TjDelegateResult(
                () =>
                {
                    var probe = File.ReadAllBytes(savePath);
                    var bl4Save = account.Open(probe);
                    if (bl4Save.IsCharacter == false)
                    {
                        throw new InvalidOperationException(
                            "The file on disk is no longer a Borderlands 4 character save; keeping the save already open.");
                    }

                    this._Bl4CharacterSection.ImportData(bl4Save);
                    this._Bl4InventorySection.ImportData(bl4Save);
                    this._Bl4ProgressSection.ImportData(bl4Save);
                    this._Bl4ProfileSection.ImportData(bl4Save);
                    this.Bl4SavePath = savePath;
                    this.Bl4SaveFile = bl4Save;
                    this.CaptureSaveBaseline();
                    this.RefreshActiveSectionView();
                    this.NotifyOfPropertyChange(nameof(ActiveSectionView));
                    reloaded = true;
                })
                .Rescue()
                .Execute(
                    x => new ThemedMessageBoxResult(
                        FriendlyLogged("reload that save", x), "Could Not Reload Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (reloaded == true)
            {
                yield return new ThemedMessageBoxResult("Save reloaded from disk.", "Reload")
                    .WithIcon(MessageBoxImage.Information);
            }
        }

        private void ExportBl4Save()
        {
            this._Bl4CharacterSection.ExportData(this._Bl4SaveFile);
            this._Bl4InventorySection.ExportData(this._Bl4SaveFile);
            this._Bl4ProgressSection.ExportData(this._Bl4SaveFile);
            this._Bl4ProfileSection.ExportData(this._Bl4SaveFile);
        }

        private byte[] SerializeBl4Bytes()
        {
            this.ExportBl4Save();
            return this._Bl4SaveFile.Serialize();
        }

        private void WriteBl4Save(string savePath)
        {
            CommitPendingGridEdits();
            var bytes = this.SerializeBl4Bytes();
            var account = this._Bl4Account;

            // Same verified temp-file path as every game: the
            // bytes must decrypt back as a Borderlands 4
            // character under the same account, in memory and
            // from the temp file, the original is backed up
            // automatically first, and only then replaced.
            WriteBytesVerified(
                savePath,
                bytes,
                candidate =>
                {
                    if (account == null ||
                        account.VerifyWritten(
                            candidate,
                            TJ.Borderlands.SaveFormats.Oak2SaveKind.Character) == false)
                    {
                        throw new InvalidOperationException(
                            "Written bytes do not parse back as a Borderlands 4 character save.");
                    }
                },
                "Borderlands 4 Save");

            this._Bl4SaveFile.MarkSaved(bytes);
            this._SavedBaselineHash = HashBytes(bytes);
            if (this._SaveLibrary != null)
            {
                this._SaveLibrary.RefreshEntry(savePath);
            }
        }

        private IEnumerable<TjResult> WriteBl4SaveFlow(string savePath, bool isSaveAs)
        {
            if (SettingsViewModel.CurrentConfirmBeforeOverwrite == true &&
                (isSaveAs == false || File.Exists(savePath) == true))
            {
                var result = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        "Save over this file?\n\n" +
                        TJ.Borderlands.SaveFormats.Oak2Account.MaskPath(savePath),
                        "Save")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => result = r)
                        .WithIcon(MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            if (GameRunningCheck.IsGameExeRunning(
                    Path.GetFileNameWithoutExtension(
                        GameModules.Current.ExeFileName)) == true &&
                (isSaveAs == false || File.Exists(savePath) == true))
            {
                var saveAnyway = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        GameRunningCheck.SaveWarning(
                            GameModules.Current.DisplayName,
                            TJ.Borderlands.SaveFormats.Oak2Account.MaskPath(savePath)),
                        GameModules.Current.DisplayName + " Is Running")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => saveAnyway = r)
                        .WithIcon(MessageBoxImage.Warning);
                if (saveAnyway != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            yield return new TjDelegateResult(
                () =>
                {
                    this.WriteBl4Save(savePath);
                    this.Bl4SavePath = savePath;
                })
                .Rescue()
                .Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyLogged("save your save", x),
                        "Could Not Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        // ---- Borderlands 3 / Wonderlands open/write (2026-12-18) ----

        private void OpenOakSave(string fileName, byte[] probe)
        {
            global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN deserialize");
            var oakSave = TJ.Borderlands.SaveFormats.OakSaveFile.Deserialize(probe);
            global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN deserialized profile=" + oakSave.IsProfile);
            if (oakSave.Game != TJ.Borderlands.SaveFormats.OakGame.Borderlands3 &&
                oakSave.Game != TJ.Borderlands.SaveFormats.OakGame.Wonderlands)
            {
                ThemedMessageBox.Show(
                    "This GVAS save class (" + oakSave.SaveClassName +
                    ") is not a Borderlands 3 or Wonderlands character or profile I recognize, so I will not guess at it.",
                    "Save Not Recognized", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (oakSave.IsHeaderOnly == true)
            {
                ThemedMessageBox.Show(
                    "This " + GameModules.For(OakKindFor(oakSave.Game)).DisplayName +
                    " file is only a header stub with no character data in it. Start that character in game first, then open the save it writes.",
                    "Character Not Started Yet", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (SettingsViewModel.CurrentAutoBackupOnOpen == true)
            {
                BackupSaveFile(fileName);
            }

            if (oakSave.IsProfile == true)
            {
                // A profile is not a character: importing it
                // must not silently replace an open character
                // from another game. The unsaved-changes guard
                // already ran before this loader; a clean
                // non-Oak character closes so the game switch
                // cannot strand it, while an open character
                // from the same Oak game stays open beside its
                // profile. A character from the other Oak game
                // closes (guard already ran) so BL3 and
                // Wonderlands state never mix.
                if ((this._OakSaveFile != null &&
                     this._OakSaveFile.Game != oakSave.Game) ||
                    (this._OakSaveFile == null &&
                     (this._SaveFile != null || this._Bl1SaveGame != null)))
                {
                    this.CloseSave();
                }

                GameModules.SetCurrent(OakKindFor(oakSave.Game));
                if (this._Mods != null)
                {
                    this._Mods.FollowCurrentGame();
                }

                this._OakProfileSection.Profile.ImportProfile(oakSave, fileName);
                this.NotifyOfPropertyChange(nameof(GameIndex));
                this.NotifyOfPropertyChange(nameof(CurrentGameName));
                this.NotifyOfPropertyChange(nameof(PlayerClasses));
                this.NotifyOfPropertyChange(nameof(CanWriteProfile));
                this.NotifyOfPropertyChange(nameof(ProfileHeaderText));
                this.NotifyOfPropertyChange(nameof(ShowInventoryViewPicker));
                this.SelectedSectionIndex = SectionProfile;
                this.RefreshActiveSectionView();
                this.NotifyOfPropertyChange(nameof(ActiveSectionView));
                this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
                this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
                this.NotifyOfPropertyChange(nameof(ShowProfileEmptyState));
                return;
            }

            try
            {
                // Exactly one game's character save open at a
                // time. The guard already offered save/discard
                // for whatever was open before this loader ran.
                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN close");
                this.CloseSave();
                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN setcurrent");
                GameModules.SetCurrent(OakKindFor(oakSave.Game));
                if (this._Mods != null)
                {
                    global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN mods follow");
                    this._Mods.FollowCurrentGame();
                }

                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN notify");
                this.NotifyOfPropertyChange(nameof(GameIndex));
                this.NotifyOfPropertyChange(nameof(CurrentGameName));
                this.NotifyOfPropertyChange(nameof(PlayerClasses));
                this.NotifyOfPropertyChange(nameof(CanWriteProfile));
                this.NotifyOfPropertyChange(nameof(ProfileHeaderText));
                this.NotifyOfPropertyChange(nameof(ShowInventoryViewPicker));

                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN import character");
                this._OakCharacterSection.ImportData(oakSave);
                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN import inventory");
                this._OakInventorySection.ImportData(oakSave);
                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN import progress");
                this._OakProgressSection.ImportData(oakSave);
                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN import profile");
                this._OakProfileSection.ImportData(oakSave);
                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN imported");

                this.OakSavePath = fileName;
                this.OakSaveFile = oakSave;
                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN baseline");
                this.CaptureSaveBaseline();
                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN refresh view");
                this.RefreshActiveSectionView();
                this.NotifyOfPropertyChange(nameof(ActiveSectionView));
                this.NotifyOfPropertyChange(nameof(IsActiveSectionEnabled));
                this.NotifyOfPropertyChange(nameof(ShowSaveEmptyState));
                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN maybe general");
                this.MaybeSwitchToGeneral();
                global::TJ.Borderlands.SaveEdit.ErrorLog.LogAction("OAKOPEN done");
            }
            catch (Exception)
            {
                this.CloseSave();
                throw;
            }
        }

        private IEnumerable<TjResult> ReloadOakSave()
        {
            if (string.IsNullOrEmpty(this._OakSavePath) == true)
            {
                yield return new ThemedMessageBoxResult(
                    "No Borderlands 3 or Wonderlands save file is open to reload.", "Reload")
                    .WithIcon(MessageBoxImage.Information);
                yield break;
            }

            var result = MessageBoxResult.No;
            yield return new ThemedMessageBoxResult(
                    "Reload the save from disk? Any unsaved changes will be lost.",
                    "Reload")
                .WithButton(MessageBoxButton.YesNo)
                .WithDefaultResult(MessageBoxResult.No)
                .WithResultDo(r => result = r)
                .WithIcon(MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
            {
                yield break;
            }

            var savePath = this._OakSavePath;
            var reloaded = false;
            yield return new TjDelegateResult(
                () =>
                {
                    var probe = File.ReadAllBytes(savePath);
                    var oakSave = TJ.Borderlands.SaveFormats.OakSaveFile.Deserialize(probe);
                    if (oakSave.Game != this._OakSaveFile.Game ||
                        oakSave.IsProfile == true ||
                        oakSave.IsHeaderOnly == true)
                    {
                        throw new InvalidOperationException(
                            "The file on disk is no longer the same game's character save; keeping the save already open.");
                    }

                    this._OakCharacterSection.ImportData(oakSave);
                    this._OakInventorySection.ImportData(oakSave);
                    this._OakProgressSection.ImportData(oakSave);
                    this._OakProfileSection.ImportData(oakSave);
                    this.OakSavePath = savePath;
                    this.OakSaveFile = oakSave;
                    this.CaptureSaveBaseline();
                    this.RefreshActiveSectionView();
                    this.NotifyOfPropertyChange(nameof(ActiveSectionView));
                    reloaded = true;
                })
                .Rescue()
                .Execute(
                    x => new ThemedMessageBoxResult(
                        FriendlyLogged("reload that save", x), "Could Not Reload Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (reloaded == true)
            {
                yield return new ThemedMessageBoxResult("Save reloaded from disk.", "Reload")
                    .WithIcon(MessageBoxImage.Information);
            }
        }

        private void ExportOakSave()
        {
            this._OakCharacterSection.ExportData(this._OakSaveFile);
            this._OakInventorySection.ExportData(this._OakSaveFile);
            this._OakProgressSection.ExportData(this._OakSaveFile);
            this._OakProfileSection.ExportData(this._OakSaveFile);
        }

        private byte[] SerializeOakBytes()
        {
            this.ExportOakSave();
            return this._OakSaveFile.Serialize();
        }

        private void WriteOakSave(string savePath)
        {
            CommitPendingGridEdits();
            var bytes = this.SerializeOakBytes();

            // Same verified temp-file path as Borderlands 2:
            // the bytes must parse back as the same Oak
            // character in memory and from the temp file on
            // disk, the original is backed up automatically
            // first, and only then is the file replaced.
            WriteBytesVerified(
                savePath,
                bytes,
                candidate =>
                {
                    var check = TJ.Borderlands.SaveFormats.OakSaveFile.Deserialize(candidate);
                    if (check.Game != this._OakSaveFile.Game ||
                        check.IsProfile == true ||
                        check.IsHeaderOnly == true)
                    {
                        throw new InvalidOperationException(
                            "Written bytes do not parse back as the same game's character save.");
                    }
                },
                GameModules.Current.DisplayName + " Save");

            this._SavedBaselineHash = HashBytes(bytes);
            if (this._SaveLibrary != null)
            {
                this._SaveLibrary.RefreshEntry(savePath);
            }
        }

        private IEnumerable<TjResult> WriteOakSaveFlow(string savePath, bool isSaveAs)
        {
            if (SettingsViewModel.CurrentConfirmBeforeOverwrite == true &&
                (isSaveAs == false || File.Exists(savePath) == true))
            {
                var result = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        "Save over this file?\n\n" + savePath,
                        "Save")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => result = r)
                        .WithIcon(MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            if (GameRunningCheck.IsGameExeRunning(
                    Path.GetFileNameWithoutExtension(
                        GameModules.Current.ExeFileName)) == true &&
                (isSaveAs == false || File.Exists(savePath) == true))
            {
                var saveAnyway = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        GameRunningCheck.SaveWarning(
                            GameModules.Current.DisplayName, savePath),
                        GameModules.Current.DisplayName + " Is Running")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => saveAnyway = r)
                        .WithIcon(MessageBoxImage.Warning);
                if (saveAnyway != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            yield return new TjDelegateResult(
                () =>
                {
                    this.WriteOakSave(savePath);
                    this.OakSavePath = savePath;
                })
                .Rescue()
                .Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyLogged("save your save", x),
                        "Could Not Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        // Borderlands 3 slots are numbered files (1.sav,
        // 2.sav, ...) in the account folder, not Save0001.sav.
        private static string GetNextFreeOakSaveSlotPath(string savePath, out int slot)
        {
            slot = 0;
            var folder = Path.GetDirectoryName(savePath);
            if (string.IsNullOrEmpty(folder) == true ||
                Directory.Exists(folder) == false)
            {
                return null;
            }

            int current;
            if (int.TryParse(
                    Path.GetFileNameWithoutExtension(savePath), out current) == false ||
                current <= 0)
            {
                return null;
            }

            var maxNumber = current;
            foreach (var existingPath in Directory.GetFiles(folder, "*.sav"))
            {
                int existing;
                if (int.TryParse(
                        Path.GetFileNameWithoutExtension(existingPath), out existing) == true &&
                    existing > maxNumber)
                {
                    maxNumber = existing;
                }
            }

            string newPath;
            var newNumber = maxNumber + 1;
            do
            {
                newPath = Path.Combine(folder, newNumber + ".sav");
                newNumber++;
            }
            while (File.Exists(newPath) == true);

            slot = newNumber - 1;
            return newPath;
        }

        // ---- Borderlands 1 open/write (BL1 phase 1) ----

        private void OpenBl1Save(string fileName, byte[] probe)
        {
            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame bl1Save;
            using (var stream = new MemoryStream(probe))
            {
                bl1Save = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(stream);
            }

            if (SettingsViewModel.CurrentAutoBackupOnOpen == true)
            {
                BackupSaveFile(fileName);
            }

            try
            {
                GameModules.SetCurrent(GameKind.Borderlands1);
                if (this._Mods != null)
                {
                    this._Mods.FollowCurrentGame();
                }

                this.NotifyOfPropertyChange(nameof(GameIndex));
                this.NotifyOfPropertyChange(nameof(CurrentGameName));
                this.NotifyOfPropertyChange(nameof(PlayerClasses));

                this._Bl1CharacterSection.ImportData(bl1Save);
                this._Bl1InventorySection.ImportData(bl1Save);
                this._Bl1ProgressSection.ImportData(bl1Save);
                this._Bl1ProfileSection.ImportData(bl1Save);

                this.Bl1SavePath = fileName;
                this.Bl1SaveGame = bl1Save;
                this.CaptureSaveBaseline();
                this.RefreshActiveSectionView();
                this.NotifyOfPropertyChange(nameof(ActiveSectionView));
                this.MaybeSwitchToGeneral();
            }
            catch (Exception)
            {
                this.CloseSave();
                throw;
            }
        }

        private void ExportBl1Save()
        {
            this._Bl1CharacterSection.ExportData(this._Bl1SaveGame);
            this._Bl1InventorySection.ExportData(this._Bl1SaveGame);
            this._Bl1ProgressSection.ExportData(this._Bl1SaveGame);
            this._Bl1ProfileSection.ExportData(this._Bl1SaveGame);
        }

        private byte[] SerializeBl1Bytes()
        {
            this.ExportBl1Save();
            using (var stream = new MemoryStream())
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(stream, this._Bl1SaveGame);
                return stream.ToArray();
            }
        }

        private void WriteBl1Save(string savePath)
        {
            CommitPendingGridEdits();
            var bytes = this.SerializeBl1Bytes();

            // Verify before touching the file: the written bytes
            // must strict-parse back, or nothing is written.
            using (var stream = new MemoryStream(bytes))
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(stream);
            }

            File.WriteAllBytes(savePath, bytes);
            this._SavedBaselineHash = HashBytes(bytes);
        }

        private IEnumerable<TjResult> WriteBl1SaveFlow(string savePath, bool isSaveAs)
        {
            if (SettingsViewModel.CurrentConfirmBeforeOverwrite == true &&
                (isSaveAs == false || File.Exists(savePath) == true))
            {
                var result = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        "Save over this file?\n\n" + savePath,
                        "Save")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => result = r)
                        .WithIcon(MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            if (GameRunningCheck.IsGameExeRunning(
                    Path.GetFileNameWithoutExtension(
                        GameModules.Current.ExeFileName)) == true &&
                (isSaveAs == false || File.Exists(savePath) == true))
            {
                var saveAnyway = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        GameRunningCheck.SaveWarning(
                            GameModules.Current.DisplayName, savePath),
                        GameModules.Current.DisplayName + " Is Running")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => saveAnyway = r)
                        .WithIcon(MessageBoxImage.Warning);
                if (saveAnyway != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            yield return new TjDelegateResult(
                () =>
                {
                    this.WriteBl1Save(savePath);
                    this.Bl1SavePath = savePath;
                })
                .Rescue()
                .Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyLogged("save your save", x),
                        "Could Not Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        public IEnumerable<TjResult> WriteSave()
        {
            if (this._Bl4SaveFile != null)
            {
                if (string.IsNullOrEmpty(this._Bl4SavePath) == true)
                {
                    yield break;
                }

                foreach (var result in this.WriteBl4SaveFlow(this._Bl4SavePath, false))
                {
                    yield return result;
                }

                yield break;
            }

            if (this._OakSaveFile != null)
            {
                if (string.IsNullOrEmpty(this._OakSavePath) == true)
                {
                    yield break;
                }

                foreach (var result in this.WriteOakSaveFlow(this._OakSavePath, false))
                {
                    yield return result;
                }

                yield break;
            }

            if (this._Bl1SaveGame != null)
            {
                if (string.IsNullOrEmpty(this._Bl1SavePath) == true)
                {
                    yield break;
                }

                foreach (var result in this.WriteBl1SaveFlow(this._Bl1SavePath, false))
                {
                    yield return result;
                }

                yield break;
            }

            if (this.SaveFile == null || string.IsNullOrEmpty(this.SavePath) == true)
            {
                yield break;
            }

            var savePath = this.SavePath;
            var saveFile = this.SaveFile;

            // Added 2026-11-30 (TJRitz fork): "ask before overwriting a
            // save" - when on, Save asks first. Off by default, so nobody
            // gets a new popup they did not ask for.
            if (SettingsViewModel.CurrentConfirmBeforeOverwrite == true)
            {
                var result = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        "Save over this file?\n\n" + savePath,
                        "Save")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => result = r)
                        .WithIcon(MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            // Added 2026-11-30 (TJRitz fork): the running-game trap
            // (see GameRunningCheck) — same warning as SaveNow, for
            // whichever game is active.
            if (GameRunningCheck.IsGameExeRunning(
                    Path.GetFileNameWithoutExtension(
                        GameModules.Current.ExeFileName)) == true)
            {
                var saveAnyway = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        GameRunningCheck.SaveWarning(
                            GameModules.Current.DisplayName, savePath),
                        GameModules.Current.DisplayName + " Is Running")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => saveAnyway = r)
                        .WithIcon(MessageBoxImage.Warning);
                if (saveAnyway != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            if (this.ConfirmPlatformConversion(saveFile) == false)
            {
                yield break;
            }

            yield return new TjDelegateResult(
                () => WriteSave(savePath, saveFile))
                .Rescue()
                .Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyLogged("save your save", x),
                        "Could Not Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        public IEnumerable<TjResult> WriteSaveAs()
        {
            if (this._Bl4SaveFile != null)
            {
                string bl4Path = null;
                foreach (var result in this.SaveLoad.SaveFile(s => bl4Path = s))
                {
                    yield return result;
                }

                if (bl4Path == null)
                {
                    yield break;
                }

                foreach (var result in this.WriteBl4SaveFlow(bl4Path, true))
                {
                    yield return result;
                }

                yield break;
            }

            if (this._OakSaveFile != null)
            {
                string oakPath = null;
                foreach (var result in this.SaveLoad.SaveFile(s => oakPath = s))
                {
                    yield return result;
                }

                if (oakPath == null)
                {
                    yield break;
                }

                foreach (var result in this.WriteOakSaveFlow(oakPath, true))
                {
                    yield return result;
                }

                yield break;
            }

            if (this._Bl1SaveGame != null)
            {
                string bl1Path = null;
                foreach (var result in this.SaveLoad.SaveFile(s => bl1Path = s))
                {
                    yield return result;
                }

                if (bl1Path == null)
                {
                    yield break;
                }

                foreach (var result in this.WriteBl1SaveFlow(bl1Path, true))
                {
                    yield return result;
                }

                yield break;
            }

            if (this.SaveFile == null)
            {
                yield break;
            }

            string savePath = null;

            foreach (var result in this.SaveLoad.SaveFile(s => savePath = s))
            {
                yield return result;
            }

            if (savePath == null)
            {
                yield break;
            }

            var saveFile = this.SaveFile;

            // Added 2026-11-30 (TJRitz fork): "ask before overwriting a
            // save" - when on, Save As asks first, but only when the file
            // already exists. Saving to a new name never prompts, and the
            // file dialog's own overwrite prompt still covers the rest.
            if (SettingsViewModel.CurrentConfirmBeforeOverwrite == true &&
                File.Exists(savePath) == true)
            {
                var result = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        "Save over this file?\n\n" + savePath,
                        "Save")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => result = r)
                        .WithIcon(MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            // Added 2026-11-30 (TJRitz fork): the running-game trap,
            // but only when the target file already exists — saving to
            // a new file name is safe (the game never writes to a slot
            // it is not playing), so a new name gets no warning.
            if (GameRunningCheck.IsGameExeRunning(
                    Path.GetFileNameWithoutExtension(
                        GameModules.Current.ExeFileName)) == true &&
                File.Exists(savePath) == true)
            {
                var saveAnyway = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        GameRunningCheck.SaveWarning(
                            GameModules.Current.DisplayName, savePath),
                        GameModules.Current.DisplayName + " Is Running")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => saveAnyway = r)
                        .WithIcon(MessageBoxImage.Warning);
                if (saveAnyway != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            if (this.ConfirmPlatformConversion(saveFile) == false)
            {
                yield break;
            }

            yield return new TjDelegateResult(
                () =>
                {
                    this.WriteSave(savePath, saveFile);
                    this.SavePath = savePath;
                })
                .Rescue()
                .Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyLogged("save your save to that file", x),
                        "Could Not Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        // Added 2026-11-30 (TJRitz fork): "Save to New Slot" —
        // Terry's own fix for the Steam Cloud trap. The game only
        // ever writes the slot it is playing, and a brand-new file
        // has no cloud copy, so saving to a fresh slot dodges both
        // traps at once: a running game cannot wipe a file it is
        // not playing, and Steam Cloud has nothing older to restore
        // over it. That is why this path deliberately has NO
        // running-game warning and NO Steam Cloud warning — normal
        // Save keeps both warnings exactly as they are.
        // The old slot is deleted only after the new file has been
        // written and verified, and the open-time auto-backup
        // already preserves the pre-edit original in <exe>\backups\,
        // so nothing is truly lost.
        public IEnumerable<TjResult> WriteSaveToNewSlot()
        {
            if (this._Bl4SaveFile != null)
            {
                if (string.IsNullOrEmpty(this._Bl4SavePath) == true)
                {
                    yield break;
                }

                var bl4OldPath = this._Bl4SavePath;
                int bl4NewSlot;
                string bl4NewPath = null;
                try
                {
                    bl4NewPath = GetNextFreeOakSaveSlotPath(bl4OldPath, out bl4NewSlot);
                }
                catch
                {
                    bl4NewPath = null;
                    bl4NewSlot = 0;
                }

                if (bl4NewPath == null || bl4NewSlot <= 0)
                {
                    foreach (var result in this.WriteSaveAs())
                    {
                        yield return result;
                    }

                    yield break;
                }

                yield return new TjDelegateResult(
                    () =>
                    {
                        // A new slot gets a fresh header GUID
                        // so the game never sees two characters
                        // claiming one identity. The old file is
                        // removed only after the new file
                        // verifies; a failed write restores the
                        // original YAML exactly.
                        var originalYaml = this._Bl4SaveFile.YamlText;
                        this.ExportBl4Save();
                        var spliced = TJ.Borderlands.SaveFormats.Oak2Yaml.SetScalar(
                            this._Bl4SaveFile.YamlText,
                            SystemGuid.NewGuid().ToString("N").ToUpperInvariant(),
                            "save_game_header", "guid");
                        this._Bl4SaveFile.YamlText = spliced;
                        try
                        {
                            this.WriteBl4Save(bl4NewPath);
                        }
                        catch
                        {
                            this._Bl4SaveFile.YamlText = originalYaml;
                            throw;
                        }

                        this.Bl4SavePath = bl4NewPath;
                        try
                        {
                            File.Delete(bl4OldPath);
                        }
                        catch
                        {
                        }

                        var oldBackupPath = bl4OldPath + ".bak";
                        if (File.Exists(oldBackupPath) == true)
                        {
                            try
                            {
                                File.Delete(oldBackupPath);
                            }
                            catch
                            {
                            }
                        }
                    })
                    .Rescue()
                    .Execute(
                        x =>
                        new ThemedMessageBoxResult(
                            FriendlyLogged("save to a new slot", x),
                            "Could Not Save")
                            .WithIcon(MessageBoxImage.Error).AsCoroutine());
                yield break;
            }

            if (this._OakSaveFile != null)
            {
                if (string.IsNullOrEmpty(this._OakSavePath) == true)
                {
                    yield break;
                }

                var oakOldPath = this._OakSavePath;
                int oakNewSlot;
                string oakNewPath = null;
                try
                {
                    oakNewPath = GetNextFreeOakSaveSlotPath(oakOldPath, out oakNewSlot);
                }
                catch
                {
                    oakNewPath = null;
                    oakNewSlot = 0;
                }

                if (oakNewPath == null || oakNewSlot <= 0)
                {
                    foreach (var result in this.WriteSaveAs())
                    {
                        yield return result;
                    }

                    yield break;
                }

                yield return new TjDelegateResult(
                    () =>
                    {
                        // The save carries its slot number; a
                        // new slot carries its own number. The
                        // old file is removed only after the new
                        // file verifies, and a failed write
                        // restores the original slot number.
                        var previousSlot = this._OakSaveFile.SaveGameId;
                        this._OakSaveFile.SaveGameId = oakNewSlot;
                        if (this._OakSaveFile.Game ==
                            TJ.Borderlands.SaveFormats.OakGame.Wonderlands)
                        {
                            // Wonderlands rejects duplicate
                            // GUIDs; a new slot gets a fresh one.
                            this._OakSaveFile.RandomizeWonderlandsGuid();
                        }
                        try
                        {
                            this.WriteOakSave(oakNewPath);
                        }
                        catch
                        {
                            this._OakSaveFile.SaveGameId = previousSlot;
                            throw;
                        }

                        this.OakSavePath = oakNewPath;
                        try
                        {
                            File.Delete(oakOldPath);
                        }
                        catch
                        {
                        }

                        var oldBackupPath = oakOldPath + ".bak";
                        if (File.Exists(oldBackupPath) == true)
                        {
                            try
                            {
                                File.Delete(oldBackupPath);
                            }
                            catch
                            {
                            }
                        }
                    })
                    .Rescue()
                    .Execute(
                        x =>
                        new ThemedMessageBoxResult(
                            FriendlyLogged("save to a new slot", x),
                            "Could Not Save")
                            .WithIcon(MessageBoxImage.Error).AsCoroutine());
                yield break;
            }

            if (this._Bl1SaveGame != null)
            {
                if (string.IsNullOrEmpty(this._Bl1SavePath) == true)
                {
                    yield break;
                }

                var bl1OldPath = this._Bl1SavePath;
                string bl1NewPath = null;
                int bl1NewSlot = 0;
                try
                {
                    bl1NewPath = GetNextFreeSaveSlotPath(bl1OldPath);
                    var name = Path.GetFileNameWithoutExtension(bl1NewPath);
                    int.TryParse(name.Substring(4), out bl1NewSlot);
                }
                catch
                {
                    bl1NewPath = null;
                }

                if (bl1NewPath == null || bl1NewSlot <= 0)
                {
                    foreach (var result in this.WriteSaveAs())
                    {
                        yield return result;
                    }

                    yield break;
                }

                yield return new TjDelegateResult(
                    () =>
                    {
                        // BL1 stores its slot number in the save;
                        // a new slot carries its own number.
                        var previousSlot = this._Bl1SaveGame.SaveNumber;
                        this._Bl1SaveGame.SaveNumber = bl1NewSlot;
                        try
                        {
                            this.WriteBl1Save(bl1NewPath);
                        }
                        catch
                        {
                            this._Bl1SaveGame.SaveNumber = previousSlot;
                            throw;
                        }

                        this.Bl1SavePath = bl1NewPath;
                        try
                        {
                            File.Delete(bl1OldPath);
                        }
                        catch
                        {
                        }
                    })
                    .Rescue()
                    .Execute(
                        x =>
                        new ThemedMessageBoxResult(
                            FriendlyLogged("save to a new slot", x),
                            "Could Not Save")
                            .WithIcon(MessageBoxImage.Error).AsCoroutine());
                yield break;
            }

            if (this.SaveFile == null || string.IsNullOrEmpty(this.SavePath) == true)
            {
                yield break;
            }

            var oldPath = this.SavePath;
            string newPath = null;
            try
            {
                newPath = GetNextFreeSaveSlotPath(oldPath);
            }
            catch
            {
                newPath = null;
            }

            // If the current file is not a Save*.sav in a folder
            // that can be scanned, fall back to the plain Save As
            // dialog instead of guessing a name.
            if (newPath == null)
            {
                foreach (var result in this.WriteSaveAs())
                {
                    yield return result;
                }

                yield break;
            }

            var saveFile = this.SaveFile;

            // No confirm-before-overwrite prompt either: the target
            // file is brand new, so there is nothing to overwrite.
            // The DLC conversion guard still applies — a converted
            // save to a new slot is still a conversion.
            if (this.ConfirmPlatformConversion(saveFile) == false)
            {
                yield break;
            }

            yield return new TjDelegateResult(
                () =>
                {
                    // Reuse the exact buffered write + verify path,
                    // with the Steam Cloud warning suppressed — a
                    // new file has no cloud copy to clobber it.
                    this.WriteSave(newPath, saveFile, false);

                    // The new file verified — only now retarget the
                    // editor to it, so later Saves go to the new
                    // slot, and remove the old slot.
                    this.SavePath = newPath;

                    // Best effort: if a delete fails (a locked
                    // file, a permissions problem), the old slot
                    // simply stays on disk as an extra character —
                    // the save itself already succeeded, so a
                    // delete failure must not report as a failed
                    // save.
                    try
                    {
                        File.Delete(oldPath);
                    }
                    catch
                    {
                    }

                    // The game keeps a one-step-back copy next to
                    // the save; it goes with the old slot.
                    var oldBackupPath = oldPath + ".bak";
                    if (File.Exists(oldBackupPath) == true)
                    {
                        try
                        {
                            File.Delete(oldBackupPath);
                        }
                        catch
                        {
                        }
                    }
                })
                .Rescue()
                .Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyLogged("save to a new slot", x),
                        "Could Not Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        // Returns the path of the next free SaveXXXX.sav in the same
        // folder as the given save, or null when the given file is
        // not a Save*.sav or its folder cannot be scanned.
        private static string GetNextFreeSaveSlotPath(string savePath)
        {
            var folder = Path.GetDirectoryName(savePath);
            if (string.IsNullOrEmpty(folder) == true ||
                Directory.Exists(folder) == false)
            {
                return null;
            }

            var fileName = Path.GetFileName(savePath);
            if (IsSaveFileName(fileName) == false)
            {
                return null;
            }

            var maxNumber = SaveFileNumber(fileName);
            foreach (var existingPath in Directory.GetFiles(folder, "Save*.sav"))
            {
                var existingNumber = SaveFileNumber(Path.GetFileName(existingPath));
                if (existingNumber > maxNumber)
                {
                    maxNumber = existingNumber;
                }
            }

            // Loop in case the picked name already exists (a file
            // landing between the scan and the write).
            string newPath;
            var newNumber = maxNumber + 1;
            do
            {
                newPath = Path.Combine(folder, string.Format("Save{0:D4}.sav", newNumber));
                newNumber++;
            }
            while (File.Exists(newPath) == true);

            return newPath;
        }

        // True when the file name looks like Save<number>.sav.
        private static bool IsSaveFileName(string fileName)
        {
            return fileName.Length >= 9 &&
                fileName.StartsWith("Save", StringComparison.OrdinalIgnoreCase) == true &&
                fileName.EndsWith(".sav", StringComparison.OrdinalIgnoreCase) == true &&
                SaveFileNumber(fileName) >= 0;
        }

        // The slot number in a Save<number>.sav name, or -1 when the
        // name does not parse.
        private static int SaveFileNumber(string fileName)
        {
            if (fileName.Length < 9 ||
                fileName.StartsWith("Save", StringComparison.OrdinalIgnoreCase) == false ||
                fileName.EndsWith(".sav", StringComparison.OrdinalIgnoreCase) == false)
            {
                return -1;
            }

            var numberPart = fileName.Substring(4, fileName.Length - 8);
            if (int.TryParse(numberPart, out var number) == false)
            {
                return -1;
            }

            return number;
        }
        // Added 2026-11-29: profile.bin open (Badass Rank / Tokens tab).
        // The profile is a separate file from the save, so it has its own
        // open/save actions. profile.bin lives next to the saves, so the
        // dialog starts in the same SaveData folder.
        // Added 2026-11-29: clicking the Profile tab asks for profile.bin
        // the first time (only when no profile is loaded yet).
        public IEnumerable<TjResult> OpenProfileIfNeeded()
        {
            // BL1's profile.bin is a different format with its
            // own open button in the BL1 Profile panel; the
            // BL2 profile prompt must not fire for BL1.
            if (GameModules.Current.Kind == GameKind.Borderlands1 ||
                IsOakKind(GameModules.Current.Kind) ||
                IsBl4Kind(GameModules.Current.Kind))
            {
                yield break;
            }

            if (string.IsNullOrEmpty(this.ProfilePath) == false)
            {
                yield break;
            }

            foreach (var result in this.ReadProfile())
            {
                yield return result;
            }
        }

        public IEnumerable<TjResult> ReadProfile()
        {
            if (IsBl4Kind(GameModules.Current.Kind))
            {
                foreach (var result in this._Bl4ProfileSection.Profile.OpenBl4Profile())
                {
                    yield return result;
                }

                this.NotifyOfPropertyChange(nameof(CanWriteProfile));
                this.NotifyOfPropertyChange(nameof(ProfileHeaderText));
                yield break;
            }

            if (IsOakKind(GameModules.Current.Kind))
            {
                foreach (var result in this._OakProfileSection.Profile.OpenOakProfile())
                {
                    yield return result;
                }

                this.NotifyOfPropertyChange(nameof(CanWriteProfile));
                this.NotifyOfPropertyChange(nameof(ProfileHeaderText));
                yield break;
            }

            // Opening another profile replaces this one, so
            // unsaved profile edits get their save / discard /
            // cancel first.
            if (this.ConfirmDiscardWillowTwoProfile("opening another profile") == false)
            {
                yield break;
            }

            string fileName = null;

            var ofr = new ProfileOpenFileResult("Open Profile", "profile.bin")
                .FilterFiles(
                    ffc => ffc.AddFilter("bin", true)
                              .WithDescription("Profile Files"))
                .WithFileDo(s => fileName = s);

            // Phase 1: profile.bin lives in the active game's
            // save folder.
            var profileFolder = SaveLoad.GameSavePath(GameModules.Current.Kind) ??
                                this.SaveLoad.SavePath;
            if (string.IsNullOrEmpty(profileFolder) == false &&
                Directory.Exists(profileFolder) == true)
            {
                ofr = ofr.In(profileFolder);
            }

            yield return ofr;

            if (fileName == null)
            {
                yield break;
            }

            ProfileFile profileFile = null;

            yield return new TjDelegateResult(
                () =>
                {
                    using (var input = File.OpenRead(fileName))
                    {
                        profileFile = ProfileFile.Deserialize(input, DeserializeSettings.None);
                    }

                    // Added 2026-12-02 (TPS profile support): the
                    // profile format and record ids are the same for
                    // both games, so the tab only needs to know which
                    // game this profile belongs to — from its folder
                    // when the path names one, else the active game.
                    var profileKind = GameModules.Current.Kind;
                    if (fileName.IndexOf("Borderlands The Pre-Sequel",
                                         StringComparison.OrdinalIgnoreCase) >= 0 ||
                        fileName.IndexOf("BorderlandsPreSequel",
                                         StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        profileKind = TJ.Borderlands.GameInfo.GameKind.PreSequel;
                    }
                    else if (fileName.IndexOf("Borderlands 2",
                                              StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        profileKind = TJ.Borderlands.GameInfo.GameKind.Borderlands2;
                    }

                    this.Profile.ImportData(profileFile.Profile, profileKind);
                    this.ProfilePath = fileName;
                    this.ProfileFile = profileFile;
                    this._ProfileSnapshotPayload = profileFile.Profile.Serialize();
                    this.CaptureProfileBaseline();
                })
                .Rescue<DllNotFoundException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyLogged("open that profile", x), "Could Not Open Profile")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveFormatException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyLogged("open that profile", x), "Could Not Open Profile")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveCorruptionException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyLogged("open that profile", x), "Could Not Open Profile")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyLogged("open that profile", x),
                        "Could Not Open Profile")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        // Added 2026-11-29: profile.bin save (Badass Rank / Tokens tab).
        public IEnumerable<TjResult> WriteProfile()
        {
            if (IsBl4Kind(GameModules.Current.Kind))
            {
                if (this._Bl4ProfileSection == null ||
                    this._Bl4ProfileSection.Profile == null ||
                    this._Bl4ProfileSection.Profile.CanEditProfile == false)
                {
                    yield break;
                }

                foreach (var result in this._Bl4ProfileSection.Profile.SaveBl4Profile())
                {
                    yield return result;
                }

                this.NotifyOfPropertyChange(nameof(CanWriteProfile));
                this.NotifyOfPropertyChange(nameof(ProfileHeaderText));
                yield break;
            }

            if (IsOakKind(GameModules.Current.Kind))
            {
                if (this._OakProfileSection == null ||
                    this._OakProfileSection.Profile == null ||
                    this._OakProfileSection.Profile.ProfileMatchesGame(
                        GameModules.Current.Kind) == false)
                {
                    yield break;
                }

                foreach (var result in this._OakProfileSection.Profile.SaveOakProfile())
                {
                    yield return result;
                }

                this.NotifyOfPropertyChange(nameof(CanWriteProfile));
                this.NotifyOfPropertyChange(nameof(ProfileHeaderText));
                yield break;
            }

            if (this.ProfileFile == null || string.IsNullOrEmpty(this.ProfilePath) == true)
            {
                yield break;
            }

            var profilePath = this.ProfilePath;
            var profileFile = this.ProfileFile;

            // Added 2026-11-30 (TJRitz fork): the running-game trap
            // applies to profile.bin too — the game rewrites it on quit
            // (Badass Rank, Golden Keys), so warn before overwriting it.
            // The check follows the open profile's game: a Pre-Sequel
            // profile is only at risk from the Pre-Sequel exe.
            var profileModule = GameModules.For(this.Profile.GameKind);
            if (GameRunningCheck.IsGameExeRunning(
                    Path.GetFileNameWithoutExtension(
                        profileModule.ExeFileName)) == true)
            {
                var saveAnyway = MessageBoxResult.No;
                yield return
                    new ThemedMessageBoxResult(
                        GameRunningCheck.ProfileWarning(
                            profileModule.DisplayName, profilePath),
                        profileModule.DisplayName + " Is Running")
                        .WithButton(MessageBoxButton.YesNo)
                        .WithDefaultResult(MessageBoxResult.No)
                        .WithResultDo(r => saveAnyway = r)
                        .WithIcon(MessageBoxImage.Warning);
                if (saveAnyway != MessageBoxResult.Yes)
                {
                    yield break;
                }
            }

            yield return new TjDelegateResult(
                () => this.WriteWillowTwoProfileCore(profilePath, profileFile))
                .Rescue()
                .Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyLogged("save your profile", x),
                        "Could Not Save Profile")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        // Added 2026-11-30 (TJRitz fork): Steam Cloud can undo a
        // save after the editor wrote it (see SteamCloudCheck) —
        // when the game launches, Steam may download its older
        // cloud copy over the edited file. Warn once per session,
        // right after the first successful save, with the remedy.
        // Informational only: it never blocks saving.
        private void ShowSteamCloudWarningIfNeeded()
        {
            if (this._steamCloudWarningShown == true)
            {
                return;
            }

            this._steamCloudWarningShown = true;
            if (SteamCloudCheck.IsSteamCloudEnabledForBorderlands2() == false)
            {
                return;
            }

            ThemedMessageBox.Show(
                SteamCloudCheck.CloudWarning(),
                "Steam Cloud can undo this save",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        // Every tab's viewmodel state written into the save
        // object. Shared by WriteSave and the conversion guard so
        // the guard judges exactly what would be written.
        private void ExportAll(SaveFile saveFile, out Platform platform)
        {
            this.General.ExportData(saveFile.SaveGame, out platform);
            this.Character.ExportData(saveFile.SaveGame);
            this.Vehicle.ExportData(saveFile.SaveGame);
            this.CurrencyOnHand.ExportData(saveFile.SaveGame);
            this.Backpack.ExportData(saveFile.SaveGame, platform);
            this.Bank.ExportData(saveFile.SaveGame, platform);
            this.FastTravel.ExportData(saveFile.SaveGame);
            this.Mission.ExportData(saveFile.SaveGame);
            this.Skills.ExportData(saveFile.SaveGame);
            this.BlackMarket.ExportData(saveFile.SaveGame);
            this.CharacterDetails.ExportData(saveFile.SaveGame);
            this.ProgressExtras.ExportData(saveFile.SaveGame);
            this.InventoryExtras.ExportData(saveFile.SaveGame);
        }

        // DLC package ids of every item in the backpack and bank
        // viewmodels. Bank items live in the save as packed
        // serials, so the guard needs these from the decoded
        // viewmodels to see bank content.
        private List<int> CollectItemPackageIds()
        {
            var packageIds = new List<int>();
            foreach (var slot in this.Backpack.Slots)
            {
                if (slot is BaseWeaponViewModel weapon)
                {
                    packageIds.Add(weapon.AssetLibrarySetId);
                }
                else if (slot is BaseItemViewModel item)
                {
                    packageIds.Add(item.AssetLibrarySetId);
                }
            }

            foreach (var slot in this.Bank.Slots)
            {
                if (slot is BaseWeaponViewModel weapon)
                {
                    packageIds.Add(weapon.AssetLibrarySetId);
                }
                else if (slot is BaseItemViewModel item)
                {
                    packageIds.Add(item.AssetLibrarySetId);
                }
            }

            return packageIds;
        }

        // Console P0 pack (2026-12-02): the DLC conversion guard.
        // When a save is being written for a different platform
        // than it was opened as, warn — never block — if it
        // carries DLC the target console never got (Commander
        // Lilith to PS3/X360/Vita/SHIELD; a Pre-Sequel save to
        // Vita). Returns false only when the user declines.
        private bool ConfirmPlatformConversion(SaveFile saveFile)
        {
            this.ExportAll(saveFile, out var targetPlatform);
            if (targetPlatform == saveFile.Platform)
            {
                return true;
            }

            var findings = TJ.Borderlands.SaveFormats.WillowTwo.PlatformDlcGuard.FindConversionProblems(
                saveFile.SaveGame,
                saveFile.Game,
                targetPlatform,
                this.CollectItemPackageIds());
            if (findings.Count == 0)
            {
                return true;
            }

            var sb = new StringBuilder();
            sb.AppendLine(
                "Converting this save to " +
                PlatformNames.DisplayName(targetPlatform) +
                " — heads up first.");
            sb.AppendLine();
            foreach (var finding in findings)
            {
                sb.AppendLine(
                    "This save has " + finding.PackageDisplayName +
                    " content (" + finding.Evidence + "). " +
                    finding.Reason);
                sb.AppendLine();
            }

            sb.AppendLine("Convert anyway? Nothing is blocked — your call.");
            sb.AppendLine();
            sb.AppendLine(
                "Tip: give the converted save a fresh GUID and an " +
                "unused slot on the General tab so it does not " +
                "clash with a character already on that console.");

            return ThemedMessageBox.Show(
                       sb.ToString(),
                       "DLC this console never got",
                       MessageBoxButton.YesNo,
                       MessageBoxImage.Warning,
                       MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        // The exact bytes a save would write right now: every
        // tab exported, blacklisted gear dropped, expansion
        // data folded in and back out around the serialize.
        // WriteSave writes these; the unsaved-changes check
        // hashes them, so "dirty" means precisely "saving
        // would change the file".
        private byte[] SerializeSaveBytes(SaveFile saveFile)
        {
            this.ExportAll(saveFile, out var platform);

            if (saveFile.SaveGame != null &&
                saveFile.SaveGame.WeaponData != null)
            {
                saveFile.SaveGame.WeaponData.RemoveAll(
                    wd =>
                    Blacklisting.IsBlacklistedType(wd.Type) == true ||
                    Blacklisting.IsBlacklistedBalance(wd.Balance) == true);
            }

            if (saveFile.SaveGame != null &&
                saveFile.SaveGame.ItemData != null)
            {
                saveFile.SaveGame.ItemData.RemoveAll(
                    wd =>
                    Blacklisting.IsBlacklistedType(wd.Type) == true ||
                    Blacklisting.IsBlacklistedBalance(wd.Balance) == true);
            }

            using (var buffer = new MemoryStream())
            {
                TJ.Borderlands.SaveFormats.WillowTwo.SaveExpansion.AddExpansionSavedataToUnloadableItemData(
                    saveFile.SaveGame, saveFile.Game == TJ.Borderlands.GameInfo.GameKind.PreSequel);
                saveFile.Platform = platform;
                saveFile.Serialize(buffer);
                TJ.Borderlands.SaveFormats.WillowTwo.SaveExpansion
                           .ExtractExpansionSavedataFromUnloadableItemData(
                               saveFile.SaveGame, saveFile.Game == TJ.Borderlands.GameInfo.GameKind.PreSequel);
                return buffer.ToArray();
            }
        }

        private void WriteSave(string savePath, SaveFile saveFile, bool warnSteamCloud = true)
        {
            // Added 2026-11-30 (TJRitz fork): serialize into memory
            // FIRST, then write the bytes to disk in one go. The old
            // code did File.Create(savePath) and serialized straight
            // into it, so if Serialize threw halfway the save was left
            // truncated on disk. Buffering means a failed serialize
            // leaves the old file untouched.
            var writtenBytes = this.SerializeSaveBytes(saveFile);
            var platform = saveFile.Platform;

            // Write through the verified temp-file path: the bytes
            // must pass SaveFile.VerifySerialized (SHA1 + block
            // table + CRC32 + full load) in memory and again from
            // the temp file on disk before they may replace the
            // save, and the pre-save original is backed up first.
            // A failure anywhere leaves the original save untouched
            // and throws, so the caller shows the error instead of
            // reporting a save that never safely happened.
            WriteBytesVerified(
                savePath,
                writtenBytes,
                bytes => SaveFile.VerifySerialized(bytes, platform),
                "Save");

            // The file on disk now matches the editor state:
            // the unsaved-changes baseline moves with it.
            this._SavedBaselineHash = HashBytes(writtenBytes);

            // The save on disk just changed: its Save Library
            // row re-reads (level/gear may have moved).
            if (this._SaveLibrary != null)
            {
                this._SaveLibrary.RefreshEntry(savePath);
            }

            if (warnSteamCloud == true)
            {
                this.ShowSteamCloudWarningIfNeeded();
            }
        }
    }
}
