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
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Caliburn.Micro;
using Caliburn.Micro.Contrib.Results;
using Gibbed.Borderlands2.FileFormats.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;
using Gibbed.Gearbox.WPF;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(BackpackViewModel))]
    internal class BackpackViewModel : PropertyChangedBase
    {
        private static readonly DownloadablePackageDefinition[] _DefaultDownloadablePackages;

        // Modified 2026-11-29: the three Sync Parts dropdowns (kind, type,
        // part), all lowercase. Box 1 picks weapons or items; box 2 picks
        // the type within that kind; box 3 picks the part to copy.
        // "All Parts" is the first part entry and means every part below.
        private static readonly string[] _SyncPartsKinds = new[]
        {
            "Weapon",
            "Item",
        };

        private static readonly string[] _SyncWeaponTypes = new[]
        {
            "Shotgun",
            "Pistol",
            "SMG",
            "Sniper",
            "Assault Rifle",
            "Rocket Launcher",
            "Laser",
        };

        private static readonly string[] _SyncItemTypes = new[]
        {
            "Shield",
            "Class Mod",
            "Grenade Mod",
            "Relic",
            "Customization",
            "Mission Item",
            "Personal",
        };

        // Added 2026-11-30: the Add All rarity list. "Gemstone" is not
        // a grade in the data — it is a prefix family in two DLCs
        // (see PickerBuilder.IsGemstonePrefix): Dragon Keep's Butt
        // Stallion guns and the Fight for Sanctuary effervescent guns.
        // They grade as Legendary and Pearlescent, so without this
        // choice there would be no way to ask for them.
        private static readonly string[] _AddAllRarities = new[]
        {
            "All",
            "Common",
            "Uncommon",
            "Rare",
            "Epic",
            "Legendary",
            "Pearlescent",
            "Seraph",
            "Effervescent",
            "Gemstone",
            "Other",
        };

        private static readonly string[] _SyncWeaponAspects = new[]
        {
            "All Parts",
            "Grip",
            "Barrel",
            "Sight",
            "Stock",
            "Elemental",
            "Accessory #1",
            "Accessory #2",
            "Material",
            "Prefix",
            "Title",
            "Game Stage",
            "Level",
        };

        // "All Parts" asks what to copy: "Everything" copies the body too
        // (v5 behaviour) even though "Body" is not a standalone dropdown
        // choice, so a blank target still becomes a complete gun;
        // "Main Parts" copies just the parts below, no body and no
        // identity change (the target keeps its own gun).
        private static readonly string[] _SyncWeaponAllParts = new[]
        {
            "Body",
            "Grip",
            "Barrel",
            "Sight",
            "Stock",
            "Elemental",
            "Accessory #1",
            "Accessory #2",
            "Material",
            "Prefix",
            "Title",
            "Game Stage",
        };

        // The "Main Parts" half of the "All Parts" choice: every weapon
        // part except the body. Game stage is included (it is a part in
        // the dropdown); the identity (type, balance, manufacturer,
        // grade) is not copied with main parts, and neither are prefix
        // and title — the name is made of those two, so the target keeps
        // its own name instead of taking the source gun's.
        private static readonly string[] _SyncWeaponMainParts = new[]
        {
            "Grip",
            "Barrel",
            "Sight",
            "Stock",
            "Elemental",
            "Accessory #1",
            "Accessory #2",
            "Material",
            "Game Stage",
        };

        // Item parts. "All Parts" is the first entry; "Everything" also
        // copies the item itself, while "Main Parts" copies just these
        // parts (alpha through material) with no identity change — prefix
        // and title stay out, so the target keeps its own name.
        private static readonly string[] _SyncItemAspects = new[]
        {
            "All Parts",
            "alpha",
            "beta",
            "gamma",
            "delta",
            "epsilon",
            "zeta",
            "eta",
            "theta",
            "Material",
            "Prefix",
            "Title",
            "Level",
        };

        // The "Main Parts" half of the "All Parts" choice for items:
        // every item part except prefix and title.
        private static readonly string[] _SyncItemMainParts = new[]
        {
            "alpha",
            "beta",
            "gamma",
            "delta",
            "epsilon",
            "zeta",
            "eta",
            "theta",
            "Material",
        };

        static BackpackViewModel()
        {
            _DefaultDownloadablePackages = new[] { DownloadablePackageDefinition.Default };
        }

        #region Imports
        private CharacterViewModel _Character;
        private BankViewModel _Bank;
        private ShellViewModel _Shell;

        [Import(typeof(CharacterViewModel))]
        public CharacterViewModel Character
        {
            get { return this._Character; }
            set
            {
                this._Character = value;
                this.NotifyOfPropertyChange(nameof(Character));
            }
        }

        [Import(typeof(BankViewModel))]
        public BankViewModel Bank
        {
            get { return this._Bank; }
            set
            {
                this._Bank = value;
                this.NotifyOfPropertyChange(nameof(Bank));
            }
        }

        [Import(typeof(ShellViewModel))]
        public ShellViewModel Shell
        {
            get { return this._Shell; }
            set
            {
                this._Shell = value;
                this.NotifyOfPropertyChange(nameof(Shell));
            }
        }
        #endregion

        #region Fields
        private readonly ObservableCollection<IBackpackSlotViewModel> _Slots;

        private readonly List<PackedItemData> _ExpansionItems;

        private IBackpackSlotViewModel _SelectedSlot;

        private readonly ICommand _NewWeapon;
        private bool _NewWeaponDropDownIsOpen;
        private readonly ICommand _NewItem;
        private bool _NewItemDropDownIsOpen;
        // v1.1: one TJ's Presets menu (grouped by weapon type,
        // scoped to the selected/ticked guns) replaces the old
        // "TJ's Presets" + "Add preset to current weapon" buttons.
        private readonly ICommand _ApplyPresetMenu;
        private bool _TJPresetsDropDownIsOpen;

        // The pick-a-gun / pick-an-item popup: after the DLC set
        // is chosen, this lists every weapon/item in that set by
        // its real in-game name; picking one builds the whole
        // weapon/item, parts and all (see PickerBuilder).
        private readonly ICommand _PickNewWeapon;
        private bool _NewWeaponPickerIsOpen;
        private int _NewWeaponPickerSetId;
        private string _NewWeaponPickerSetName;
        private ICollectionView _NewWeaponPickerEntries;
        private readonly ICommand _PickNewItem;
        private bool _NewItemPickerIsOpen;
        private int _NewItemPickerSetId;
        private string _NewItemPickerSetName;
        private ICollectionView _NewItemPickerEntries;

        // Added 2026-11-30: "Add All Weapons" — the bulk-add panel next to New
        // Weapon. One DLC set, the weapon types, one rarity, and Normal
        // or TJ's Preset 1 / 2; the panel counts the matching guns live
        // and the Add button builds each one whole (PickerBuilder) and
        // drops it in the backpack. The matching entries are cached per
        // set and re-filtered as the boxes change, so ticking a box
        // never rebuilds the whole set's guns.
        private readonly ICommand _AddAll;
        private bool _AddAllDropDownIsOpen;
        private int _AddAllSetId;
        private List<PickerBuilder.PickerEntry> _AddAllEntries;
        private int _AddAllEntriesSetId = -1;
        private List<PickerBuilder.PickerEntry> _AddAllMatching =
            new List<PickerBuilder.PickerEntry>();
        private bool _AddAllPistols = true;
        private bool _AddAllLasers = true;
        private bool _AddAllAssaultRifles = true;
        private bool _AddAllShotguns = true;
        private bool _AddAllSmgs = true;
        private bool _AddAllSniperRifles = true;
        private bool _AddAllLaunchers = true;
        private string _AddAllRarity = "All";
        private int _AddAllPreset;
        private int _AddAllMatchingCount;
        // Added 2026-11-30: "Add All Items" — the bulk-add panel next
        // to New Item. One DLC set and the item categories; the panel
        // counts the matching items live and the Add button builds each
        // one whole (PickerBuilder) and drops it in the backpack. No
        // rarity filter: item balances carry no clean rarity signal
        // (only 24 of 1,421 carry a grade digit, and the rarity words
        // in balance names are folder names, not the item's rarity),
        // so it filters by category only. The matching entries are
        // cached per set and re-filtered as the boxes change, so
        // ticking a box never rebuilds the whole set's items.
        private readonly ICommand _AddAllItems;
        private bool _AddAllItemsDropDownIsOpen;
        private int _AddAllItemsSetId;
        private List<PickerBuilder.PickerEntry> _AddAllItemsEntries;
        private int _AddAllItemsEntriesSetId = -1;
        private List<PickerBuilder.PickerEntry> _AddAllItemsMatching =
            new List<PickerBuilder.PickerEntry>();
        private bool _AddAllItemsAxton = true;
        private bool _AddAllItemsMaya = true;
        private bool _AddAllItemsSalvador = true;
        private bool _AddAllItemsZer0 = true;
        private bool _AddAllItemsGaige = true;
        private bool _AddAllItemsKrieg = true;
        private bool _AddAllItemsRelics = true;
        private bool _AddAllItemsShields = true;
        private bool _AddAllItemsGrenadeMods = true;
        private bool _AddAllItemsUsableItems = true;
        private bool _AddAllItemsCustomizations = true;
        private bool _AddAllItemsMissionItems = true;
        private bool _AddAllItemsOther = true;
        private int _AddAllItemsMatchingCount;

        private string _SelectedSyncPartsKind = "Weapon";
        private string _SelectedSyncPartsType = "Shotgun";
        private string _SelectedSyncPartsAspect = "All Parts";

        // Modified 2026-11-29: one shared Random for unique IDs (#154).
        // Creating a new Random per item seeds from the clock, so items
        // pasted in a batch (within the same ~15 ms tick) all got the SAME
        // unique ID. A single shared Random gives each item a different one.
        private static readonly Random _UniqueIdRandom = new Random();

        // Modified 2026-11-29: tick order for targeted sync. The first
        // ticked slot of the chosen kind is the sync source, so the order
        // the boxes were ticked in is recorded here (slot -> tick number).
        private readonly Dictionary<IBackpackSlotViewModel, int> _TickOrders =
            new Dictionary<IBackpackSlotViewModel, int>();
        private int _TickCounter;

        // Multi-select (Ctrl/Shift+click): the rows currently selected in
        // the list, kept in sync from SelectionChanged. A real
        // multi-selection (more than one row) is the target set for the
        // bulk toolbar actions; a single selection leaves the tick-box
        // workflow untouched.
        private readonly List<IBackpackSlotViewModel> _SelectedSlots =
            new List<IBackpackSlotViewModel>();
        #endregion

        #region Properties
        public IEnumerable<DownloadablePackageDefinition> DownloadablePackages
        {
            get
            {
                return _DefaultDownloadablePackages.Concat(
                    InfoManager.DownloadableContents.Items
                               .Where(dc => dc.Value.Type == DownloadableContentType.ItemSet &&
                                            dc.Value.Package != null)
                               .Select(dc => dc.Value.Package)
                               .Where(dp => InfoManager.AssetLibraryManager.Sets.Any(s => s.Id == dp.Id) == true)
                               .Distinct()
                               .OrderBy(dp => dp.Id));
            }
        }

        public bool HasDownloadablePackages
        {
            get { return this.DownloadablePackages.Any(); }
        }

        // New Weapon only lists sets that actually have a weapon in
        // them. The Mechromancer pack and the customization-only packs
        // have none, so they stay out of this menu (they still show
        // in New Item, where they do have things).
        public IEnumerable<DownloadablePackageDefinition> WeaponPickerPackages
        {
            get
            {
                return this.DownloadablePackages.Where(dp => PickerBuilder.HasListableWeapons(dp.Id));
            }
        }

        public bool HasWeaponPickerPackages
        {
            get { return this.WeaponPickerPackages.Any(); }
        }

        public ObservableCollection<IBackpackSlotViewModel> Slots
        {
            get { return this._Slots; }
        }

        // Safe Load (2026-12-02): the preserved custom/modded
        // slots currently in the backpack (undecodable serials
        // kept verbatim), and the count of decodable slots using
        // custom content. The shell's Safe Load notice reads
        // these; removing the preserved slots is the user's
        // explicit choice there.
        public List<CustomPreservedSlotViewModel> CustomPreservedSlots
        {
            get
            {
                return this.Slots
                    .OfType<CustomPreservedSlotViewModel>()
                    .ToList();
            }
        }

        public int CustomUnknownCount
        {
            get
            {
                return this.Slots
                    .OfType<ICustomUnknownSlot>()
                    .Count(slot => slot.IsCustomUnknown == true &&
                                   (slot is CustomPreservedSlotViewModel) == false);
            }
        }

        public IBackpackSlotViewModel SelectedSlot
        {
            get { return this._SelectedSlot; }
            set
            {
                this._SelectedSlot = value;
                this.NotifyOfPropertyChange(nameof(SelectedSlot));
                this.NotifyOfPropertyChange(nameof(CanOpenSelectedSlotInHybrid));
                this.NotifyOfPropertyChange(nameof(CanApplyTJPresets));
            }
        }


        // Inventory workspace layout (2026-12-03): the workspace
        // shows the item details as a slide-over panel hosted by
        // the Inventory section, so this view collapses its own
        // details column and gives the list the full width.
        private bool _UseOverlayDetails;

        public bool UseOverlayDetails
        {
            get { return this._UseOverlayDetails; }
            set
            {
                if (this._UseOverlayDetails != value)
                {
                    this._UseOverlayDetails = value;
                    this.NotifyOfPropertyChange(nameof(UseOverlayDetails));
                    this.NotifyOfPropertyChange(nameof(ListColumnWidth));
                    this.NotifyOfPropertyChange(nameof(DetailsColumnWidth));
                }
            }
        }

        public GridLength ListColumnWidth
        {
            get
            {
                return this._UseOverlayDetails == true
                    ? new GridLength(1, GridUnitType.Star)
                    : new GridLength(0.55, GridUnitType.Star);
            }
        }

        public GridLength DetailsColumnWidth
        {
            get
            {
                return this._UseOverlayDetails == true
                    ? new GridLength(0)
                    : new GridLength(1, GridUnitType.Star);
            }
        }

        public ICommand NewWeapon
        {
            get { return this._NewWeapon; }
        }

        public bool NewWeaponDropDownIsOpen
        {
            get { return this._NewWeaponDropDownIsOpen; }
            set
            {
                this._NewWeaponDropDownIsOpen = value;
                this.NotifyOfPropertyChange(nameof(NewWeaponDropDownIsOpen));
            }
        }

        public ICommand NewItem
        {
            get { return this._NewItem; }
        }

        public bool NewItemDropDownIsOpen
        {
            get { return this._NewItemDropDownIsOpen; }
            set
            {
                this._NewItemDropDownIsOpen = value;
                this.NotifyOfPropertyChange(nameof(NewItemDropDownIsOpen));
            }
        }

        // v1.1: TJ's Presets is ONE menu grouped by weapon type.
        // Scope is the selected gun(s): a real multi-selection
        // (highlighted rows) wins, then ticked rows, then the
        // single selected row (BulkTargets). Menu entries apply
        // Preset 1 / Preset 2 per type, SMGs also get the four
        // Hyperion/Dahl grip+stock variants, and the top entries
        // apply a preset to every scoped gun by its own type.
        // The command parameter is "type|preset[|variant]" (see
        // SyncAllHelper.ApplyPresetSelection).
        public ICommand ApplyPresetMenu
        {
            get { return this._ApplyPresetMenu; }
        }

        public bool TJPresetsDropDownIsOpen
        {
            get { return this._TJPresetsDropDownIsOpen; }
            set
            {
                this._TJPresetsDropDownIsOpen = value;
                this.NotifyOfPropertyChange(nameof(TJPresetsDropDownIsOpen));
            }
        }

        public bool CanApplyTJPresets
        {
            get { return this.BulkTargets().Any(vm => vm is BackpackWeaponViewModel); }
        }

        // v1.1: Sync All. Left-click syncs this tab's gear to the
        // saved cap right away; right-click opens the cap menu
        // (playthrough + OP slider). The first-ever left click
        // opens the menu instead, because no cap is saved yet.
        // The cap itself lives in SettingsViewModel so both tabs
        // share it.
        public string SyncAllCapLabel
        {
            get
            {
                return SettingsViewModel.CurrentSyncAllCapChosen == true
                    ? SettingsViewModel.CurrentSyncAllCapLabel
                    : "not set yet — right-click to pick";
            }
        }

        public bool SyncAllPlaythroughNormal
        {
            get { return SettingsViewModel.CurrentSyncAllPlaythrough == "Normal"; }
            set
            {
                if (value == true)
                {
                    this.SetSyncAllPlaythrough("Normal");
                }
                else
                {
                    // Re-notify so clicking the already-checked
                    // item re-checks it instead of leaving the
                    // menu tick visually off.
                    this.NotifyOfPropertyChange(nameof(SyncAllPlaythroughNormal));
                }
            }
        }

        public bool SyncAllPlaythroughTvhm
        {
            get { return SettingsViewModel.CurrentSyncAllPlaythrough == "TVHM"; }
            set
            {
                if (value == true)
                {
                    this.SetSyncAllPlaythrough("TVHM");
                }
                else
                {
                    // Re-notify so clicking the already-checked
                    // item re-checks it instead of leaving the
                    // menu tick visually off.
                    this.NotifyOfPropertyChange(nameof(SyncAllPlaythroughTvhm));
                }
            }
        }

        public bool SyncAllPlaythroughUvhm
        {
            get { return SettingsViewModel.CurrentSyncAllPlaythrough == "UVHM"; }
            set
            {
                if (value == true)
                {
                    this.SetSyncAllPlaythrough("UVHM");
                }
                else
                {
                    // Re-notify so clicking the already-checked
                    // item re-checks it instead of leaving the
                    // menu tick visually off.
                    this.NotifyOfPropertyChange(nameof(SyncAllPlaythroughUvhm));
                }
            }
        }

        public bool SyncAllPlaythroughUvhm72
        {
            get { return SettingsViewModel.CurrentSyncAllPlaythrough == "UVHM72"; }
            set
            {
                if (value == true)
                {
                    this.SetSyncAllPlaythrough("UVHM72");
                }
                else
                {
                    this.NotifyOfPropertyChange(nameof(SyncAllPlaythroughUvhm72));
                }
            }
        }

        public bool SyncAllPlaythroughCustom
        {
            get { return SettingsViewModel.CurrentSyncAllPlaythrough == "Custom"; }
            set
            {
                if (value == true)
                {
                    this.SetSyncAllPlaythrough("Custom");
                }
                else
                {
                    this.NotifyOfPropertyChange(nameof(SyncAllPlaythroughUvhm72));
            this.NotifyOfPropertyChange(nameof(SyncAllPlaythroughCustom));
                }
            }
        }

        public bool IsSyncAllCustom
        {
            get { return SettingsViewModel.CurrentSyncAllPlaythrough == "Custom"; }
        }

        // Terry, Dec 5 2026: Sync All should reach every level,
        // not just the playthrough caps — the Custom choice
        // carries its own level slider.
        public double SyncAllCustomLevelValue
        {
            get { return SettingsViewModel.CurrentSyncAllCustomLevel; }
            set
            {
                int level = Math.Max(1, Math.Min(90, (int)Math.Round(value)));
                if (level != SettingsViewModel.CurrentSyncAllCustomLevel ||
                    SettingsViewModel.CurrentSyncAllCapChosen == false)
                {
                    SettingsViewModel.SetSyncAllCap(
                        SettingsViewModel.CurrentSyncAllPlaythrough,
                        SettingsViewModel.CurrentSyncAllOpLevel,
                        level);
                    this.NotifySyncAllCapChanged();
                }
            }
        }

        public double SyncAllCustomLevelMax
        {
            get
            {
                return GameModules.Current.SupportsOverpower == true
                    ? GameModules.Current.LevelCap + 10
                    : GameModules.Current.LevelCap;
            }
        }

        public bool IsSyncAllUvhm
        {
            get { return SettingsViewModel.CurrentSyncAllPlaythrough == "UVHM"; }
        }

        // Phase 1 (unified editor): OP levels are Borderlands 2
        // only; The Pre-Sequel caps at 70.
        public bool SyncAllSupportsOverpower
        {
            get { return GameModules.Current.SupportsOverpower; }
        }

        // Phase 1: lasers exist only in The Pre-Sequel.
        public bool IsPreSequel
        {
            get { return GameModules.Current.Kind == GameKind.PreSequel; }
        }

        public string SyncAllUvhmHeader
        {
            get
            {
                return GameModules.Current.SupportsOverpower == true
                    ? "UVHM (level 80 + OP)"
                    : string.Format("UVHM (level {0})", GameModules.Current.LevelCap);
            }
        }

        public double SyncAllOpLevelValue
        {
            get { return SettingsViewModel.CurrentSyncAllOpLevel; }
            set
            {
                int opLevel = Math.Max(0, Math.Min(10, (int)Math.Round(value)));
                if (opLevel != SettingsViewModel.CurrentSyncAllOpLevel ||
                    SettingsViewModel.CurrentSyncAllCapChosen == false)
                {
                    SettingsViewModel.SetSyncAllCap(
                        SettingsViewModel.CurrentSyncAllPlaythrough,
                        opLevel,
                        SettingsViewModel.CurrentSyncAllCustomLevel);
                    this.NotifySyncAllCapChanged();
                }
            }
        }

        private void SetSyncAllPlaythrough(string playthrough)
        {
            SettingsViewModel.SetSyncAllCap(
                playthrough,
                SettingsViewModel.CurrentSyncAllOpLevel,
                SettingsViewModel.CurrentSyncAllCustomLevel);
            this.NotifySyncAllCapChanged();
        }

        // Terry, Dec 5 2026: the level choice applies
        // everywhere gear is built — Sync All, Add All, the
        // New Weapon/Item pickers and the Gear Browser all
        // build at the chosen level (grade + game stage).
        private void ApplyChosenLevel(BaseWeaponViewModel weapon)
        {
            int level = SettingsViewModel.CurrentSyncAllCapLevel;
            weapon.ManufacturerGradeIndex = level;
            weapon.GameStage = level;
        }

        private void ApplyChosenLevel(BaseItemViewModel item)
        {
            int level = SettingsViewModel.CurrentSyncAllCapLevel;
            item.ManufacturerGradeIndex = level;
            item.GameStage = level;
        }

        private void NotifySyncAllCapChanged()
        {
            this.NotifyOfPropertyChange(nameof(SyncAllCapLabel));
            this.NotifyOfPropertyChange(nameof(SyncAllPlaythroughNormal));
            this.NotifyOfPropertyChange(nameof(SyncAllPlaythroughTvhm));
            this.NotifyOfPropertyChange(nameof(SyncAllPlaythroughUvhm));
            this.NotifyOfPropertyChange(nameof(SyncAllPlaythroughCustom));
            this.NotifyOfPropertyChange(nameof(IsSyncAllCustom));
            this.NotifyOfPropertyChange(nameof(SyncAllCustomLevelValue));
            this.NotifyOfPropertyChange(nameof(SyncAllCustomLevelMax));
            this.NotifyOfPropertyChange(nameof(IsSyncAllUvhm));
            this.NotifyOfPropertyChange(nameof(SyncAllOpLevelValue));
            this.NotifyOfPropertyChange(nameof(SyncAllSupportsOverpower));
            this.NotifyOfPropertyChange(nameof(SyncAllUvhmHeader));
        }

        // Added 2026-12-01: Custom Items in the New Weapon / New
        // Item dropdowns. The dropdown button binds this sentinel
        // set id; DoNewWeapon/DoNewItem treat it as the custom
        // catalog instead of a DLC set. The picker footer (note +
        // submit link) shows while a custom list is open.
        public int CustomItemsSetId
        {
            get { return CustomItems.CustomSetId; }
        }

        public bool IsCustomWeaponPicker
        {
            get { return this._NewWeaponPickerSetId == CustomItems.CustomSetId; }
        }

        public bool IsCustomItemPicker
        {
            get { return this._NewItemPickerSetId == CustomItems.CustomSetId; }
        }

        public void SubmitCustomItem()
        {
            try
            {
                System.Diagnostics.Process.Start(CustomItems.CommunitySubmitUrl);
            }
            catch (Exception)
            {
                // No browser available: the Updates tab carries the
                // repo address in text as well.
            }
        }

        public ICommand PickNewWeapon
        {
            get { return this._PickNewWeapon; }
        }

        public bool NewWeaponPickerIsOpen
        {
            get { return this._NewWeaponPickerIsOpen; }
            set
            {
                this._NewWeaponPickerIsOpen = value;
                this.NotifyOfPropertyChange(nameof(NewWeaponPickerIsOpen));
            }
        }

        public string NewWeaponPickerSetName
        {
            get { return this._NewWeaponPickerSetName; }
            set
            {
                this._NewWeaponPickerSetName = value;
                this.NotifyOfPropertyChange(nameof(NewWeaponPickerSetName));
            }
        }

        public ICollectionView NewWeaponPickerEntries
        {
            get { return this._NewWeaponPickerEntries; }
            set
            {
                this._NewWeaponPickerEntries = value;
                this.NotifyOfPropertyChange(nameof(NewWeaponPickerEntries));
            }
        }

        public ICommand PickNewItem
        {
            get { return this._PickNewItem; }
        }

        public bool NewItemPickerIsOpen
        {
            get { return this._NewItemPickerIsOpen; }
            set
            {
                this._NewItemPickerIsOpen = value;
                this.NotifyOfPropertyChange(nameof(NewItemPickerIsOpen));
            }
        }

        public string NewItemPickerSetName
        {
            get { return this._NewItemPickerSetName; }
            set
            {
                this._NewItemPickerSetName = value;
                this.NotifyOfPropertyChange(nameof(NewItemPickerSetName));
            }
        }

        public ICollectionView NewItemPickerEntries
        {
            get { return this._NewItemPickerEntries; }
            set
            {
                this._NewItemPickerEntries = value;
                this.NotifyOfPropertyChange(nameof(NewItemPickerEntries));
            }
        }

        // Added 2026-11-30: "Add All Weapons" — the bulk-add panel next to New
        // Weapon. The count refreshes when the panel opens and whenever
        // a box changes; the entries are only rebuilt when the set
        // changes, so ticking a box re-filters instead of rebuilding.
        public ICommand AddAll
        {
            get { return this._AddAll; }
        }

        public bool AddAllDropDownIsOpen
        {
            get { return this._AddAllDropDownIsOpen; }
            set
            {
                this._AddAllDropDownIsOpen = value;
                this.NotifyOfPropertyChange(nameof(AddAllDropDownIsOpen));
                if (value == true)
                {
                    // The count is only ever read while the panel is
                    // open, and the data is only guaranteed loaded once
                    // the user is working — refresh on open so the
                    // count is never a stale zero.
                    this.RefreshAddAllMatches();
                }
            }
        }

        public IEnumerable<string> AddAllRarities
        {
            get { return _AddAllRarities; }
        }

        public string AddAllRarity
        {
            get { return this._AddAllRarity; }
            set
            {
                if (value == null || _AddAllRarities.Contains(value) == false)
                {
                    value = "All";
                }
                this._AddAllRarity = value;
                this.NotifyOfPropertyChange(nameof(AddAllRarity));
                this.RefreshAddAllMatches();
            }
        }

        public int AddAllSetId
        {
            get { return this._AddAllSetId; }
            set
            {
                this._AddAllSetId = value;
                this.NotifyOfPropertyChange(nameof(AddAllSetId));
                this.RefreshAddAllMatches();
            }
        }

        public bool AddAllAllTypes
        {
            get
            {
                return this._AddAllPistols == true &&
                       this._AddAllAssaultRifles == true &&
                       this._AddAllShotguns == true &&
                       this._AddAllSmgs == true &&
                       this._AddAllSniperRifles == true &&
                       this._AddAllLaunchers == true &&
                       (GameModules.Current.Kind != GameKind.PreSequel ||
                        this._AddAllLasers == true);
            }
            set
            {
                this._AddAllPistols = value;
                this._AddAllAssaultRifles = value;
                this._AddAllShotguns = value;
                this._AddAllSmgs = value;
                this._AddAllSniperRifles = value;
                this._AddAllLaunchers = value;
                this._AddAllLasers = value;
                this.NotifyAddAllTypes();
                this.RefreshAddAllMatches();
            }
        }

        public bool AddAllPistols
        {
            get { return this._AddAllPistols; }
            set
            {
                this._AddAllPistols = value;
                this.NotifyOfPropertyChange(nameof(AddAllPistols));
                this.NotifyOfPropertyChange(nameof(AddAllAllTypes));
                this.RefreshAddAllMatches();
            }
        }

        // Lasers exist only in the Pre-Sequel (2026-12-04
        // per-game buttons): the box shows there and hides in
        // BL2, where the family does not exist.
        public bool AddAllLasers
        {
            get { return this._AddAllLasers; }
            set
            {
                this._AddAllLasers = value;
                this.NotifyOfPropertyChange(nameof(AddAllLasers));
                this.NotifyOfPropertyChange(nameof(AddAllAllTypes));
                this.RefreshAddAllMatches();
            }
        }

        // Per-game Add All Items labels (2026-12-04): the six
        // class-mod boxes name the current game's hunters, and
        // the artifact box reads Relics in BL2, Oz Kits in TPS.
        public string AddAllItemsClass1Label
        {
            get { return this.IsPreSequel == true ? "Athena Class Mods" : "Axton Class Mods"; }
        }

        public string AddAllItemsClass2Label
        {
            get { return this.IsPreSequel == true ? "Wilhelm Class Mods" : "Maya Class Mods"; }
        }

        public string AddAllItemsClass3Label
        {
            get { return this.IsPreSequel == true ? "Nisha Class Mods" : "Salvador Class Mods"; }
        }

        public string AddAllItemsClass4Label
        {
            get { return this.IsPreSequel == true ? "Claptrap Class Mods" : "Zer0 Class Mods"; }
        }

        public string AddAllItemsClass5Label
        {
            get { return this.IsPreSequel == true ? "Jack Class Mods" : "Gaige Class Mods"; }
        }

        public string AddAllItemsClass6Label
        {
            get { return this.IsPreSequel == true ? "Aurelia Class Mods" : "Krieg Class Mods"; }
        }

        public string AddAllItemsRelicsLabel
        {
            get { return this.IsPreSequel == true ? "Oz Kits" : "Relics"; }
        }

        public bool AddAllAssaultRifles
        {
            get { return this._AddAllAssaultRifles; }
            set
            {
                this._AddAllAssaultRifles = value;
                this.NotifyOfPropertyChange(nameof(AddAllAssaultRifles));
                this.NotifyOfPropertyChange(nameof(AddAllAllTypes));
                this.RefreshAddAllMatches();
            }
        }

        public bool AddAllShotguns
        {
            get { return this._AddAllShotguns; }
            set
            {
                this._AddAllShotguns = value;
                this.NotifyOfPropertyChange(nameof(AddAllShotguns));
                this.NotifyOfPropertyChange(nameof(AddAllAllTypes));
                this.RefreshAddAllMatches();
            }
        }

        public bool AddAllSmgs
        {
            get { return this._AddAllSmgs; }
            set
            {
                this._AddAllSmgs = value;
                this.NotifyOfPropertyChange(nameof(AddAllSmgs));
                this.NotifyOfPropertyChange(nameof(AddAllAllTypes));
                this.RefreshAddAllMatches();
            }
        }

        public bool AddAllSniperRifles
        {
            get { return this._AddAllSniperRifles; }
            set
            {
                this._AddAllSniperRifles = value;
                this.NotifyOfPropertyChange(nameof(AddAllSniperRifles));
                this.NotifyOfPropertyChange(nameof(AddAllAllTypes));
                this.RefreshAddAllMatches();
            }
        }

        public bool AddAllLaunchers
        {
            get { return this._AddAllLaunchers; }
            set
            {
                this._AddAllLaunchers = value;
                this.NotifyOfPropertyChange(nameof(AddAllLaunchers));
                this.NotifyOfPropertyChange(nameof(AddAllAllTypes));
                this.RefreshAddAllMatches();
            }
        }

        public bool AddAllPresetNormal
        {
            get { return this._AddAllPreset == 0; }
            set
            {
                if (value == false)
                {
                    return;
                }
                this._AddAllPreset = 0;
                this.NotifyAddAllPreset();
            }
        }

        public bool AddAllPreset1
        {
            get { return this._AddAllPreset == 1; }
            set
            {
                if (value == false)
                {
                    return;
                }
                this._AddAllPreset = 1;
                this.NotifyAddAllPreset();
            }
        }

        public bool AddAllPreset2
        {
            get { return this._AddAllPreset == 2; }
            set
            {
                if (value == false)
                {
                    return;
                }
                this._AddAllPreset = 2;
                this.NotifyAddAllPreset();
            }
        }

        public int AddAllMatchingCount
        {
            get { return this._AddAllMatchingCount; }
        }

        public string AddAllMatchingText
        {
            get
            {
                if (this._AddAllMatchingCount == 0)
                {
                    return "No guns match — nothing to add.";
                }

                if (this._AddAllMatchingCount == 1)
                {
                    return "1 gun matches.";
                }

                return string.Format("{0} guns match.", this._AddAllMatchingCount);
            }
        }

        public string AddAllButtonText
        {
            get
            {
                if (this._AddAllMatchingCount == 0)
                {
                    return "Add";
                }

                if (this._AddAllMatchingCount == 1)
                {
                    return "Add 1 gun to backpack";
                }

                return string.Format("Add {0} guns to backpack", this._AddAllMatchingCount);
            }
        }

        public bool CanAddAll
        {
            get { return this._AddAllMatchingCount > 0; }
        }

        // Added 2026-11-30: "Add All Items" — the bulk-add panel next
        // to New Item. The count refreshes when the panel opens and
        // whenever a box changes; the entries are only rebuilt when
        // the set changes, so ticking a box re-filters instead of
        // rebuilding.
        public ICommand AddAllItems
        {
            get { return this._AddAllItems; }
        }

        public bool AddAllItemsDropDownIsOpen
        {
            get { return this._AddAllItemsDropDownIsOpen; }
            set
            {
                this._AddAllItemsDropDownIsOpen = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsDropDownIsOpen));
                if (value == true)
                {
                    this.RefreshAddAllItemsMatches();
                }
            }
        }

        public int AddAllItemsSetId
        {
            get { return this._AddAllItemsSetId; }
            set
            {
                this._AddAllItemsSetId = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsSetId));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsAllCategories
        {
            get
            {
                return this._AddAllItemsAxton == true &&
                this._AddAllItemsMaya == true &&
                this._AddAllItemsSalvador == true &&
                this._AddAllItemsZer0 == true &&
                this._AddAllItemsGaige == true &&
                this._AddAllItemsKrieg == true &&
                this._AddAllItemsRelics == true &&
                this._AddAllItemsShields == true &&
                this._AddAllItemsGrenadeMods == true &&
                this._AddAllItemsUsableItems == true &&
                this._AddAllItemsCustomizations == true &&
                this._AddAllItemsMissionItems == true &&
                this._AddAllItemsOther == true;
            }
            set
            {
                this._AddAllItemsAxton = value;
                this._AddAllItemsMaya = value;
                this._AddAllItemsSalvador = value;
                this._AddAllItemsZer0 = value;
                this._AddAllItemsGaige = value;
                this._AddAllItemsKrieg = value;
                this._AddAllItemsRelics = value;
                this._AddAllItemsShields = value;
                this._AddAllItemsGrenadeMods = value;
                this._AddAllItemsUsableItems = value;
                this._AddAllItemsCustomizations = value;
                this._AddAllItemsMissionItems = value;
                this._AddAllItemsOther = value;
                this.NotifyAddAllItemsCategories();
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsAxton
        {
            get { return this._AddAllItemsAxton; }
            set
            {
                this._AddAllItemsAxton = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsAxton));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsMaya
        {
            get { return this._AddAllItemsMaya; }
            set
            {
                this._AddAllItemsMaya = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsMaya));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsSalvador
        {
            get { return this._AddAllItemsSalvador; }
            set
            {
                this._AddAllItemsSalvador = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsSalvador));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsZer0
        {
            get { return this._AddAllItemsZer0; }
            set
            {
                this._AddAllItemsZer0 = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsZer0));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsGaige
        {
            get { return this._AddAllItemsGaige; }
            set
            {
                this._AddAllItemsGaige = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsGaige));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsKrieg
        {
            get { return this._AddAllItemsKrieg; }
            set
            {
                this._AddAllItemsKrieg = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsKrieg));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsRelics
        {
            get { return this._AddAllItemsRelics; }
            set
            {
                this._AddAllItemsRelics = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsRelics));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsShields
        {
            get { return this._AddAllItemsShields; }
            set
            {
                this._AddAllItemsShields = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsShields));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsGrenadeMods
        {
            get { return this._AddAllItemsGrenadeMods; }
            set
            {
                this._AddAllItemsGrenadeMods = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsGrenadeMods));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsUsableItems
        {
            get { return this._AddAllItemsUsableItems; }
            set
            {
                this._AddAllItemsUsableItems = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsUsableItems));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsCustomizations
        {
            get { return this._AddAllItemsCustomizations; }
            set
            {
                this._AddAllItemsCustomizations = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsCustomizations));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsMissionItems
        {
            get { return this._AddAllItemsMissionItems; }
            set
            {
                this._AddAllItemsMissionItems = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsMissionItems));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public bool AddAllItemsOther
        {
            get { return this._AddAllItemsOther; }
            set
            {
                this._AddAllItemsOther = value;
                this.NotifyOfPropertyChange(nameof(AddAllItemsOther));
                this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
                this.RefreshAddAllItemsMatches();
            }
        }

        public int AddAllItemsMatchingCount
        {
            get { return this._AddAllItemsMatchingCount; }
        }

        public string AddAllItemsMatchingText
        {
            get
            {
                if (this._AddAllItemsMatchingCount == 0)
                {
                    return "No items match — nothing to add.";
                }

                if (this._AddAllItemsMatchingCount == 1)
                {
                    return "1 item matches.";
                }

                return string.Format("{0} items match.", this._AddAllItemsMatchingCount);
            }
        }

        public string AddAllItemsButtonText
        {
            get
            {
                if (this._AddAllItemsMatchingCount == 0)
                {
                    return "Add";
                }

                if (this._AddAllItemsMatchingCount == 1)
                {
                    return "Add 1 item to backpack";
                }

                return string.Format("Add {0} items to backpack", this._AddAllItemsMatchingCount);
            }
        }

        public bool CanAddAllItems
        {
            get { return this._AddAllItemsMatchingCount > 0; }
        }

        // The Hybrid editor builds weapons and items, so the button
        // is enabled for a selected weapon or a selected item.
        public bool CanOpenSelectedSlotInHybrid
        {
            get { return this.SelectedSlot is BackpackWeaponViewModel || this.SelectedSlot is BackpackItemViewModel; }
        }

        // Modified 2026-11-29: the three Sync Parts dropdowns (kind, type,
        // part). Changing the kind changes the type and part lists, so both
        // reset; changing the type does not change the part list.
        public IEnumerable<string> SyncPartsKinds
        {
            get { return _SyncPartsKinds; }
        }

        public string SelectedSyncPartsKind
        {
            get { return this._SelectedSyncPartsKind; }
            set
            {
                // Guard: never let a null (pushed back by a ComboBox while its
                // list is being replaced) or a value that is not in the list
                // blank the box. A ComboBox only displays a SelectedItem that
                // is a member of its ItemsSource, so only ever store one.
                if (value == null || _SyncPartsKinds.Contains(value) == false)
                {
                    value = "Weapon";
                }
                this._SelectedSyncPartsKind = value;
                this._SelectedSyncPartsType = this.SyncPartsTypes.First();
                this._SelectedSyncPartsAspect = "All Parts";
                this.NotifyOfPropertyChange(nameof(SelectedSyncPartsKind));
                this.NotifyOfPropertyChange(nameof(SyncPartsTypes));
                this.NotifyOfPropertyChange(nameof(SelectedSyncPartsType));
                this.NotifyOfPropertyChange(nameof(SyncPartsAspects));
                this.NotifyOfPropertyChange(nameof(SelectedSyncPartsAspect));
                this.NotifyOfPropertyChange(nameof(CanApplyTJPresets));

                // The type box still came back blank on a kind switch
                // (Terry, Nov 30): the reset above loses a race with the
                // type ComboBox's ItemsSource swap — the Selector clears
                // the stale SelectedItem ("Shotgun" is not in the item
                // list) and the null pushback from that clear lands
                // after this setter has already re-asserted the first
                // type, so the box ends up blank. Re-asserting once more
                // after the binding updates have settled makes this
                // setter the last writer: DispatcherPriority.Loaded runs
                // after the binding transfers (DataBind) and the layout
                // pass (Render), but before any user input (Input) can
                // be processed, so nothing can beat it. It goes through
                // the property setter, so it repairs both shapes of the
                // blank: a nulled field, and a ComboBox desynced from a
                // correct field (the notify forces the binding to
                // re-apply the value). The First() is read inside the
                // callback, so a second fast kind switch still asserts
                // the right type for the final kind.
                Dispatcher.CurrentDispatcher.BeginInvoke(new System.Action(() =>
                {
                    this.SelectedSyncPartsType = this.SyncPartsTypes.First();
                }), DispatcherPriority.Loaded);
            }
        }

        // Modified 2026-11-29: sanity checker on/off switch (#116).
        // Checked means the checker is off: modded parts are left exactly
        // as they are for saves and codes opened or pasted afterwards.
        public bool DisableSanityChecker
        {
            get { return SanityCheckerSettings.IsEnabled == false; }
            set
            {
                SanityCheckerSettings.IsEnabled = value == false;
                this.NotifyOfPropertyChange(nameof(DisableSanityChecker));
            }
        }

        public IEnumerable<string> SyncPartsTypes
        {
            get
            {
                return this._SelectedSyncPartsKind == "Item"
                    ? _SyncItemTypes
                    : _SyncWeaponTypes;
            }
        }

        public string SelectedSyncPartsType
        {
            get { return this._SelectedSyncPartsType; }
            set
            {
                // Guard: when the kind changes, the type list is replaced and the
                // ComboBox briefly clears its selection, pushing null back through
                // the TwoWay binding — and it can also push back the previous type,
                // which is no longer in the new list. Either way the box would
                // display blank (its SelectedItem would not be in its ItemsSource),
                // so fall back to the first type for the current kind instead.
                if (value == null || this.SyncPartsTypes.Contains(value) == false)
                {
                    value = this.SyncPartsTypes.First();
                }
                this._SelectedSyncPartsType = value;
                this.NotifyOfPropertyChange(nameof(SelectedSyncPartsType));
                this.NotifyOfPropertyChange(nameof(CanApplyTJPresets));
            }
        }

        public IEnumerable<string> SyncPartsAspects
        {
            get
            {
                return this._SelectedSyncPartsKind == "Item"
                    ? _SyncItemAspects
                    : _SyncWeaponAspects;
            }
        }

        public string SelectedSyncPartsAspect
        {
            get { return this._SelectedSyncPartsAspect; }
            set
            {
                // Guard: same as the type box — never let a null, or a value that
                // is not in the current list, blank the box.
                if (value == null || this.SyncPartsAspects.Contains(value) == false)
                {
                    value = "All Parts";
                }
                this._SelectedSyncPartsAspect = value;
                this.NotifyOfPropertyChange(nameof(SelectedSyncPartsAspect));
                this.NotifyOfPropertyChange(nameof(SyncPartsScopeLabel));
                this.NotifyOfPropertyChange(nameof(CanApplyTJPresets));
            }
        }

        // Unified bar (2026-12-05, Terry): left-click Sync Parts
        // executes with the configured scope; right-click opens
        // the configure popup (kind/type/aspect + scope). The
        // scope only matters when the aspect is "All Parts":
        // "Ask" keeps the old Everything-or-Main-Parts prompt,
        // the other two answer it up front so one click syncs.
        private string _SyncPartsScopeMode = "Ask";

        public void SyncPartsScope(string scope)
        {
            if (scope != "Ask" && scope != "Everything" && scope != "Main Parts")
            {
                return;
            }

            this._SyncPartsScopeMode = scope;
            this.NotifyOfPropertyChange(nameof(SyncScopeAsk));
            this.NotifyOfPropertyChange(nameof(SyncScopeEverything));
            this.NotifyOfPropertyChange(nameof(SyncScopeMainParts));
            this.NotifyOfPropertyChange(nameof(SyncPartsScopeLabel));
        }

        public bool SyncScopeAsk
        {
            get { return this._SyncPartsScopeMode == "Ask"; }
            set { if (value == true) { this.SyncPartsScope("Ask"); } }
        }

        public bool SyncScopeEverything
        {
            get { return this._SyncPartsScopeMode == "Everything"; }
            set { if (value == true) { this.SyncPartsScope("Everything"); } }
        }

        public bool SyncScopeMainParts
        {
            get { return this._SyncPartsScopeMode == "Main Parts"; }
            set { if (value == true) { this.SyncPartsScope("Main Parts"); } }
        }

        public string SyncPartsScopeLabel
        {
            get
            {
                return this.SelectedSyncPartsAspect == "All Parts"
                    ? "All Parts · " + this._SyncPartsScopeMode
                    : this.SelectedSyncPartsAspect;
            }
        }

        // Resolves the All Parts scope for one sync run: the
        // configured mode answers directly; "Ask" prompts.
        // Returns null when the user cancels the prompt.
        private bool? ResolveAllPartsScope(string kind, string type, string sourceName)
        {
            if (this._SyncPartsScopeMode == "Everything")
            {
                return true;
            }

            if (this._SyncPartsScopeMode == "Main Parts")
            {
                return false;
            }

            return AskAllPartsScope(kind, type, sourceName);
        }

        // Unified bar: one transfer action name for both panels
        // (the bar binds to whichever panel is active).
        public void TransferTickedSlots()
        {
            this.BankTickedSlots();
        }

        public string TransferLabel
        {
            get { return "Add to Bank"; }
        }

        // Modified 2026-11-29: the ticked slots, in the order they were ticked.
        // The first ticked slot of a kind is the sync source for that kind.
        public IEnumerable<IBackpackSlotViewModel> TickedSlots
        {
            get
            {
                return this._Slots.Where(vm => vm.IsTicked == true)
                                  .OrderBy(vm => this.GetTickOrder(vm));
            }
        }

        private int GetTickOrder(IBackpackSlotViewModel slot)
        {
            int order;
            if (this._TickOrders.TryGetValue(slot, out order) == true)
            {
                return order;
            }

            // Not tracked (should not happen) — sort it last.
            return int.MaxValue;
        }
        #endregion

        [ImportingConstructor]
        public BackpackViewModel()
        {
            this._Slots = new ObservableCollection<IBackpackSlotViewModel>();
            this._ExpansionItems = new List<PackedItemData>();
            this._NewWeapon = new DelegateCommand<int>(this.DoNewWeapon);
            this._NewItem = new DelegateCommand<int>(this.DoNewItem);
            this._PickNewWeapon = new DelegateCommand<PickerBuilder.PickerEntry>(this.DoPickNewWeapon);
            this._PickNewItem = new DelegateCommand<PickerBuilder.PickerEntry>(this.DoPickNewItem);
            this._ApplyPresetMenu = new DelegateCommand<object>(o => this.ApplyPresetMenuEntry(o));
            this._AddAll = new DelegateCommand<object>(o => this.DoAddAll());
            this._AddAllItems = new DelegateCommand<object>(o => this.DoAddAllItems());

            // Modified 2026-11-29: keep slot numbers and tick order up to date.
            this._Slots.CollectionChanged += this.OnSlotsChanged;
        }

        // Modified 2026-11-29: keep each slot's Index (its number in the
        // backpack) up to date, and record the order tick boxes were ticked
        // in (for targeted sync: first ticked of a kind is the source).
        private void OnSlotsChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                this._TickOrders.Clear();
                this._SelectedSlots.Clear();
            }

            if (e.NewItems != null)
            {
                foreach (var item in e.NewItems.OfType<IBackpackSlotViewModel>())
                {
                    ((PropertyChangedBase)item).PropertyChanged += this.OnSlotPropertyChanged;
                }
            }

            if (e.OldItems != null)
            {
                foreach (var item in e.OldItems.OfType<IBackpackSlotViewModel>())
                {
                    ((PropertyChangedBase)item).PropertyChanged -= this.OnSlotPropertyChanged;
                    this._TickOrders.Remove(item);
                }
            }

            this.UpdateSlotIndexes();
        }

        private void OnSlotPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(IBackpackSlotViewModel.IsTicked))
            {
                return;
            }

            var slot = (IBackpackSlotViewModel)sender;
            if (slot.IsTicked == true)
            {
                this._TickOrders[slot] = ++this._TickCounter;
            }
            else
            {
                this._TickOrders.Remove(slot);
            }

            this.NotifyOfPropertyChange(nameof(CanApplyTJPresets));
        }

        private void UpdateSlotIndexes()
        {
            var index = 1;
            foreach (var slot in this._Slots)
            {
                slot.Index = index++;
            }
        }

        // Multi-select (Ctrl/Shift+click): keep the mirror of the list's
        // selection up to date. The mirror is only ever read, never
        // written, by the action methods below.
        public void OnSlotsSelectionChanged(SelectionChangedEventArgs e)
        {
            if (e == null)
            {
                return;
            }

            foreach (var added in e.AddedItems.OfType<IBackpackSlotViewModel>())
            {
                if (this._SelectedSlots.Contains(added) == false)
                {
                    this._SelectedSlots.Add(added);
                }
            }

            foreach (var removed in e.RemovedItems.OfType<IBackpackSlotViewModel>())
            {
                this._SelectedSlots.Remove(removed);
            }

            this.NotifyOfPropertyChange(nameof(CanApplyTJPresets));
        }

        // The slots a bulk toolbar action (Copy/Duplicate/Add to Bank/
        // Delete) should act on. A real multi-selection (more than one
        // row) is the newest pick and wins over the tick boxes;
        // otherwise the ticked slots; otherwise just the selected slot.
        private List<IBackpackSlotViewModel> BulkTargets()
        {
            if (this._SelectedSlots.Count > 1)
            {
                return this._SelectedSlots.ToList();
            }

            var ticked = this.TickedSlots.ToList();
            if (ticked.Count > 0)
            {
                return ticked;
            }

            if (this.SelectedSlot != null)
            {
                return new List<IBackpackSlotViewModel> { this.SelectedSlot };
            }

            return new List<IBackpackSlotViewModel>();
        }

        // The slots a single-slot action (context menu, Ctrl+C/D/B
        // and Ctrl+Delete) should act on. A real multi-selection
        // wins; otherwise just the selected slot. Ticked slots are
        // deliberately NOT included here: right-clicking a row must
        // act on the row you clicked, not on whatever is ticked
        // elsewhere. (The plain C/D/B/Delete keys and the toolbar
        // buttons use BulkTargets instead, which does count ticks.)
        private List<IBackpackSlotViewModel> SelectionTargets()
        {
            if (this._SelectedSlots.Count > 1)
            {
                return this._SelectedSlots.ToList();
            }

            if (this.SelectedSlot != null)
            {
                return new List<IBackpackSlotViewModel> { this.SelectedSlot };
            }

            return new List<IBackpackSlotViewModel>();
        }

        // Modified 2026-11-29: a fresh unique ID that does not collide with
        // any ID already in the backpack. Uses the shared Random (#154).
        private int GetFreshUniqueId()
        {
            int uniqueId;
            do
            {
                uniqueId = _UniqueIdRandom.Next(int.MinValue, int.MaxValue);
            }
            while (this.Slots.Any(vm => vm.BackpackSlot.UniqueId == uniqueId));
            return uniqueId;
        }

        // Modified 2026-11-29: the keyboard shortcuts must not fire
        // while the user is typing in a text field (the Prefix/Title
        // boxes, number boxes). The list shortcuts live on the
        // backpack list, so they normally only fire when the list has
        // focus, but this is a safety net in case focus is ever on a
        // text box when a key is pressed — and it is what keeps the
        // window-scoped Ctrl+V (PasteCode) from stealing a text paste.
        private static bool IsTypingInTextField()
        {
            return Keyboard.FocusedElement is TextBoxBase;
        }

        // Modified 2026-11-29: plain C / D / B run the bulk actions
        // on BulkTargets — a real multi-selection first, then the
        // ticked slots, then the selected slot. (Plain Delete is the
        // fourth bulk key; it goes through [Shortcut Delete] in the
        // view instead of this handler.) WPF KeyGesture does not
        // allow a bare letter key (None+C throws
        // NotSupportedException at startup), so C / D / B are handled
        // from the backpack list's KeyDown event instead of via
        // [Shortcut]. If any modifier (Ctrl/Alt/Shift) is held this
        // handler bails out untouched, so the Ctrl versions
        // (Ctrl+C/D/B, Ctrl+Delete — selected-slot actions) and
        // Shift+letter type-ahead keep working.
        public IEnumerable<IResult> OnBackpackKeyDown(KeyEventArgs e)
        {
            if (e == null)
            {
                yield break;
            }

            if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift)) != ModifierKeys.None)
            {
                yield break;
            }

            if (IsTypingInTextField() == true)
            {
                yield break;
            }

            switch (e.Key)
            {
                case Key.C:
                    e.Handled = true;
                    foreach (var result in CopyTickedSlotCodes())
                    {
                        yield return result;
                    }
                    break;
                case Key.D:
                    e.Handled = true;
                    DuplicateTickedSlots();
                    break;
                case Key.B:
                    e.Handled = true;
                    BankTickedSlots();
                    break;
            }
        }

        public void DoNewWeapon(int assetLibrarySetId)
        {
            // The second step of the pick-a-gun flow: list every
            // weapon in this set by its real in-game name. Picking
            // one builds the whole gun (DoPickNewWeapon). The
            // Custom Items sentinel lists the modded catalog
            // instead of a DLC set.
            this._NewWeaponPickerSetId = assetLibrarySetId;
            this.NotifyOfPropertyChange(nameof(IsCustomWeaponPicker));
            if (assetLibrarySetId == CustomItems.CustomSetId)
            {
                this.NewWeaponPickerSetName = "Custom Items";
                RefreshCustomWeaponEntries();
                CustomItems.RefreshCommunityAsync(() =>
                {
                    Application.Current.Dispatcher.BeginInvoke(new System.Action(() =>
                    {
                        if (this._NewWeaponPickerSetId == CustomItems.CustomSetId &&
                            this.NewWeaponPickerIsOpen == true)
                        {
                            RefreshCustomWeaponEntries();
                        }
                    }));
                });
            }
            else
            {
                this.NewWeaponPickerSetName = PickerBuilder.DlcDisplayName(assetLibrarySetId) ?? "Base Game";
                var weaponEntries = new ListCollectionView(PickerBuilder.GetWeaponPickerEntries(assetLibrarySetId));
                weaponEntries.GroupDescriptions.Add(new PropertyGroupDescription("Group"));
                weaponEntries.GroupDescriptions.Add(new PropertyGroupDescription("SubGroup"));
                this.NewWeaponPickerEntries = weaponEntries;
            }

            this.NewWeaponPickerIsOpen = true;
            this.NewWeaponDropDownIsOpen = false;
        }

        private void RefreshCustomWeaponEntries()
        {
            var weaponEntries = new ListCollectionView(PickerBuilder.GetCustomWeaponPickerEntries());
            weaponEntries.GroupDescriptions.Add(new PropertyGroupDescription("Group"));
            weaponEntries.GroupDescriptions.Add(new PropertyGroupDescription("SubGroup"));
            this.NewWeaponPickerEntries = weaponEntries;
        }

        public void DoPickNewWeapon(PickerBuilder.PickerEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            var weapon = entry.Custom != null
                ? CustomItems.BuildWeapon(entry.Custom)
                : PickerBuilder.BuildWeapon(entry.BalancePath, this._NewWeaponPickerSetId);
            if (weapon == null)
            {
                return;
            }

            weapon.UniqueId = this.GetFreshUniqueId();
            var viewModel = new BackpackWeaponViewModel(new BackpackWeapon(weapon));
            this.ApplyChosenLevel(viewModel);
            this.Slots.Add(viewModel);
            this.SelectedSlot = viewModel;
            this.NewWeaponPickerIsOpen = false;
        }

        public void DoNewItem(int assetLibrarySetId)
        {
            // The second step of the pick-an-item flow: list every
            // item in this set by its real in-game name. Picking
            // one builds the whole item (DoPickNewItem). The Custom
            // Items sentinel lists the modded catalog instead.
            this._NewItemPickerSetId = assetLibrarySetId;
            this.NotifyOfPropertyChange(nameof(IsCustomItemPicker));
            if (assetLibrarySetId == CustomItems.CustomSetId)
            {
                this.NewItemPickerSetName = "Custom Items";
                RefreshCustomItemEntries();
                CustomItems.RefreshCommunityAsync(() =>
                {
                    Application.Current.Dispatcher.BeginInvoke(new System.Action(() =>
                    {
                        if (this._NewItemPickerSetId == CustomItems.CustomSetId &&
                            this.NewItemPickerIsOpen == true)
                        {
                            RefreshCustomItemEntries();
                        }
                    }));
                });
            }
            else
            {
                this.NewItemPickerSetName = PickerBuilder.DlcDisplayName(assetLibrarySetId) ?? "Base Game";
                var itemEntries = new ListCollectionView(PickerBuilder.GetItemPickerEntries(assetLibrarySetId));
                itemEntries.GroupDescriptions.Add(new PropertyGroupDescription("Group"));
                this.NewItemPickerEntries = itemEntries;
            }

            this.NewItemPickerIsOpen = true;
            this.NewItemDropDownIsOpen = false;
        }

        private void RefreshCustomItemEntries()
        {
            var itemEntries = new ListCollectionView(PickerBuilder.GetCustomItemPickerEntries());
            itemEntries.GroupDescriptions.Add(new PropertyGroupDescription("Group"));
            this.NewItemPickerEntries = itemEntries;
        }

        public void DoPickNewItem(PickerBuilder.PickerEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            var item = entry.Custom != null
                ? CustomItems.BuildItem(entry.Custom)
                : PickerBuilder.BuildItem(entry.BalancePath, entry.ItemPath, this._NewItemPickerSetId);
            if (item == null)
            {
                return;
            }

            item.UniqueId = this.GetFreshUniqueId();
            var viewModel = new BackpackItemViewModel(new BackpackItem(item));
            this.ApplyChosenLevel(viewModel);
            this.Slots.Add(viewModel);
            this.SelectedSlot = viewModel;
            this.NewItemPickerIsOpen = false;
        }

        // Added 2026-12-06 (1.4.3): Apply Best Legal Build in
        // the editor — the Gear Browser's button, on the stat
        // card. Sets every part slot of the selected gear to
        // the God-Roll analyzer's best legal part; the card
        // and verdict refresh through the part setters, and
        // the edits mark the save dirty like any part change.
        // TJ's Presets stay separate: those are Terry's
        // personal perfect definitions, this is the stat
        // engine's best legal build.
        public void ApplyBestLegalBuild()
        {
            var weapon = this.SelectedSlot as BaseWeaponViewModel;
            if (weapon != null)
            {
                weapon.ApplyBestLegalBuild();
                return;
            }

            var item = this.SelectedSlot as BaseItemViewModel;
            if (item != null)
            {
                item.ApplyBestLegalBuild();
            }
        }

        // Added 2026-12-06: the Parts Guide — every part with
        // its picture, what it does, and whether it is legal
        // on the selected gear. Apply lands through the same
        // part setters as the dropdowns.
        public void OpenPartsGuide()
        {
            var game = GameModules.Current.Kind == GameKind.PreSequel ? "TPS" : "BL2";
            PartsGuideViewModel viewModel;
            var weapon = this.SelectedSlot as BaseWeaponViewModel;
            var item = this.SelectedSlot as BaseItemViewModel;
            if (weapon != null)
            {
                viewModel = new PartsGuideViewModel(
                    game, "weapon",
                    weapon.BaseSlot as Gibbed.Borderlands2.FileFormats.Items.BaseWeapon,
                    null, "Barrel",
                    (slot, path) => weapon.ApplyGuidePart(slot, path));
            }
            else if (item != null)
            {
                viewModel = new PartsGuideViewModel(
                    game, "item", null,
                    item.BaseSlot as Gibbed.Borderlands2.FileFormats.Items.BaseItem,
                    "Alpha",
                    (slot, path) => item.ApplyGuidePart(slot, path));
            }
            else
            {
                viewModel = new PartsGuideViewModel(
                    game, "weapon", null, null, "Barrel", null);
            }
            var window = new PartsGuideWindow(viewModel)
            {
                Owner = Application.Current.MainWindow,
            };
            window.Show();
        }

        // Added 2026-12-01: the weapon/item browser window. Add
        // actions land through the same slot paths as the pickers.
        public void OpenGearBrowser()
        {
            var viewModel = new GearBrowserViewModel(
                this.AddBrowserWeapon,
                weapon => this.Bank.AddBrowserWeapon(weapon),
                this.AddBrowserItem,
                item => this.Bank.AddBrowserItem(item));
            var window = new GearBrowserWindow(viewModel)
            {
                Owner = Application.Current.MainWindow,
            };
            window.Show();
        }

        public void AddBrowserWeapon(BaseWeapon weapon)
        {
            weapon.UniqueId = this.GetFreshUniqueId();
            var viewModel = new BackpackWeaponViewModel(new BackpackWeapon(weapon));
            this.ApplyChosenLevel(viewModel);
            this.Slots.Add(viewModel);
            this.SelectedSlot = viewModel;
        }

        public void AddBrowserItem(BaseItem item)
        {
            item.UniqueId = this.GetFreshUniqueId();
            var viewModel = new BackpackItemViewModel(new BackpackItem(item));
            this.ApplyChosenLevel(viewModel);
            this.Slots.Add(viewModel);
            this.SelectedSlot = viewModel;
        }

        private void NotifyAddAllTypes()
        {
            this.NotifyOfPropertyChange(nameof(AddAllAllTypes));
            this.NotifyOfPropertyChange(nameof(AddAllPistols));
            this.NotifyOfPropertyChange(nameof(AddAllAssaultRifles));
            this.NotifyOfPropertyChange(nameof(AddAllShotguns));
            this.NotifyOfPropertyChange(nameof(AddAllSmgs));
            this.NotifyOfPropertyChange(nameof(AddAllSniperRifles));
            this.NotifyOfPropertyChange(nameof(AddAllLaunchers));
            this.NotifyOfPropertyChange(nameof(AddAllLasers));
            this.NotifyOfPropertyChange(nameof(IsPreSequel));
        }

        private void NotifyAddAllItemsLabels()
        {
            this.NotifyOfPropertyChange(nameof(IsPreSequel));
            this.NotifyOfPropertyChange(nameof(AddAllItemsClass1Label));
            this.NotifyOfPropertyChange(nameof(AddAllItemsClass2Label));
            this.NotifyOfPropertyChange(nameof(AddAllItemsClass3Label));
            this.NotifyOfPropertyChange(nameof(AddAllItemsClass4Label));
            this.NotifyOfPropertyChange(nameof(AddAllItemsClass5Label));
            this.NotifyOfPropertyChange(nameof(AddAllItemsClass6Label));
            this.NotifyOfPropertyChange(nameof(AddAllItemsRelicsLabel));
        }

        private void NotifyAddAllPreset()
        {
            this.NotifyOfPropertyChange(nameof(AddAllPresetNormal));
            this.NotifyOfPropertyChange(nameof(AddAllPreset1));
            this.NotifyOfPropertyChange(nameof(AddAllPreset2));
        }

        // Rebuilds the set's entries only when the set changed, then
        // re-filters by the ticked types and the rarity. "Gemstone"
        // matches the built prefix, not the grade digit (see
        // PickerBuilder.IsGemstonePrefix): a gemstone gun grades
        // Legendary or Pearlescent in the data.
        private void RefreshAddAllMatches()
        {
            if (this._AddAllEntries == null || this._AddAllEntriesSetId != this._AddAllSetId)
            {
                this._AddAllEntries = PickerBuilder.GetWeaponPickerEntries(this._AddAllSetId);
                this._AddAllEntriesSetId = this._AddAllSetId;
            }

            var matching = new List<PickerBuilder.PickerEntry>();
            foreach (var entry in this._AddAllEntries)
            {
                if (this.AddAllAllTypes == false && this.AddAllTypeMatches(entry.Group) == false)
                {
                    continue;
                }

                if (this._AddAllRarity == "Gemstone")
                {
                    if (entry.IsGemstone == false)
                    {
                        continue;
                    }
                }
                else if (this._AddAllRarity != "All" && entry.SubGroup != this._AddAllRarity)
                {
                    continue;
                }

                matching.Add(entry);
            }

            this._AddAllMatching = matching;
            this._AddAllMatchingCount = matching.Count;
            this.NotifyOfPropertyChange(nameof(AddAllMatchingCount));
            this.NotifyOfPropertyChange(nameof(AddAllMatchingText));
            this.NotifyOfPropertyChange(nameof(AddAllButtonText));
            this.NotifyOfPropertyChange(nameof(CanAddAll));
        }

        private bool AddAllTypeMatches(string group)
        {
            switch (group)
            {
                case "Pistols":
                    return this._AddAllPistols;
                case "Assault Rifles":
                    return this._AddAllAssaultRifles;
                case "Shotguns":
                    return this._AddAllShotguns;
                case "SMGs":
                    return this._AddAllSmgs;
                case "Sniper Rifles":
                    return this._AddAllSniperRifles;
                case "Launchers":
                    return this._AddAllLaunchers;
                case "Lasers":
                    return this._AddAllLasers;
                default:
                    return false;
            }
        }

        // Added 2026-11-30: "Add All Weapons" — builds every matching gun whole
        // (PickerBuilder, the same default parts as New Weapon) and
        // drops it in the backpack. Preset 1 / 2 runs TJ's Perfect on
        // each gun as it is built; parts a gun's balance can't take are
        // skipped and counted, exactly like the bulk preset. Duplicates
        // are allowed — the same build can be added more than once,
        // like the Hybrid editor. There is no cap — the save holds
        // more than the in-game hold limit, so every match goes in.
        // Never crashes, and always reports what went in.
        public void DoAddAll()
        {
            this.RefreshAddAllMatches();
            var matching = this._AddAllMatching;
            if (matching == null || matching.Count == 0)
            {
                ThemedMessageBox.Show(
                    "No guns match — nothing to add.",
                    "Add All Weapons",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                this.AddAllDropDownIsOpen = false;
                return;
            }

            var added = 0;
            var changedParts = 0;
            var skippedParts = 0;
            IBackpackSlotViewModel firstAdded = null;
            for (var i = 0; i < matching.Count; i++)
            {
                // A picker entry always builds: GetWeaponPickerEntries
                // already dropped the balances that return null, so
                // this guard is a safety net, not an expected path.
                var weapon = PickerBuilder.BuildWeapon(matching[i].BalancePath, this._AddAllSetId);
                if (weapon == null)
                {
                    continue;
                }

                weapon.UniqueId = this.GetFreshUniqueId();
                var viewModel = new BackpackWeaponViewModel(new BackpackWeapon(weapon));
                this.ApplyChosenLevel(viewModel);
                if (this._AddAllPreset != 0)
                {
                    var type = GetWeaponSyncType(viewModel);
                    if (type != null)
                    {
                        int skipped;
                        changedParts += TJPerfect.ApplyPerfectCounted(viewModel, type, this._AddAllPreset, out skipped);
                        skippedParts += skipped;
                    }
                }

                this.Slots.Add(viewModel);
                if (firstAdded == null)
                {
                    firstAdded = viewModel;
                }
                added++;
            }

            if (firstAdded != null)
            {
                this.SelectedSlot = firstAdded;
            }
            this.AddAllDropDownIsOpen = false;

            string message;
            if (added == 1)
            {
                message = "Added 1 gun to the backpack.";
            }
            else
            {
                message = string.Format("Added {0} guns to the backpack.", added);
            }

            if (this._AddAllPreset != 0)
            {
                if (changedParts > 0 && skippedParts == 0)
                {
                    message += string.Format(" TJ's Preset {0}: {1} part(s) changed.", this._AddAllPreset, changedParts);
                }
                else if (changedParts == 0 && skippedParts == 0)
                {
                    message += string.Format(" TJ's Preset {0}: already perfect — nothing to change.", this._AddAllPreset);
                }
                else if (changedParts == 0)
                {
                    message += string.Format(" TJ's Preset {0}: nothing changed — those guns' balances can't take any of the preset parts ({1} skipped).", this._AddAllPreset, skippedParts);
                }
                else
                {
                    message += string.Format(" TJ's Preset {0}: {1} part(s) changed, {2} skipped — those guns' balances can't take them.", this._AddAllPreset, changedParts, skippedParts);
                }
            }

            ThemedMessageBox.Show(
                message,
                "Add All Weapons",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void NotifyAddAllItemsCategories()
        {
            this.NotifyOfPropertyChange(nameof(AddAllItemsAllCategories));
            this.NotifyOfPropertyChange(nameof(AddAllItemsAxton));
            this.NotifyOfPropertyChange(nameof(AddAllItemsMaya));
            this.NotifyOfPropertyChange(nameof(AddAllItemsSalvador));
            this.NotifyOfPropertyChange(nameof(AddAllItemsZer0));
            this.NotifyOfPropertyChange(nameof(AddAllItemsGaige));
            this.NotifyOfPropertyChange(nameof(AddAllItemsKrieg));
            this.NotifyOfPropertyChange(nameof(AddAllItemsRelics));
            this.NotifyOfPropertyChange(nameof(AddAllItemsShields));
            this.NotifyOfPropertyChange(nameof(AddAllItemsGrenadeMods));
            this.NotifyOfPropertyChange(nameof(AddAllItemsUsableItems));
            this.NotifyOfPropertyChange(nameof(AddAllItemsCustomizations));
            this.NotifyOfPropertyChange(nameof(AddAllItemsMissionItems));
            this.NotifyOfPropertyChange(nameof(AddAllItemsOther));
        }

        // Rebuilds the set's entries only when the set changed, then
        // re-filters by the ticked categories. No rarity filter: item
        // balances carry no clean rarity signal.
        private void RefreshAddAllItemsMatches()
        {
            if (this._AddAllItemsEntries == null || this._AddAllItemsEntriesSetId != this._AddAllItemsSetId)
            {
                this._AddAllItemsEntries = PickerBuilder.GetItemPickerEntries(this._AddAllItemsSetId);
                this._AddAllItemsEntriesSetId = this._AddAllItemsSetId;
            }

            var matching = new List<PickerBuilder.PickerEntry>();
            foreach (var entry in this._AddAllItemsEntries)
            {
                if (this.AddAllItemsAllCategories == false && this.AddAllItemsCategoryMatches(entry.Group) == false)
                {
                    continue;
                }

                matching.Add(entry);
            }

            this._AddAllItemsMatching = matching;
            this._AddAllItemsMatchingCount = matching.Count;
            this.NotifyAddAllItemsLabels();
            this.NotifyOfPropertyChange(nameof(AddAllItemsMatchingCount));
            this.NotifyOfPropertyChange(nameof(AddAllItemsMatchingText));
            this.NotifyOfPropertyChange(nameof(AddAllItemsButtonText));
            this.NotifyOfPropertyChange(nameof(CanAddAllItems));
        }

        private bool AddAllItemsCategoryMatches(string group)
        {
            switch (group)
            {
                case "Axton Class Mods":
                    return this._AddAllItemsAxton;
                case "Maya Class Mods":
                    return this._AddAllItemsMaya;
                case "Salvador Class Mods":
                    return this._AddAllItemsSalvador;
                case "Zer0 Class Mods":
                    return this._AddAllItemsZer0;
                case "Gaige Class Mods":
                    return this._AddAllItemsGaige;
                case "Krieg Class Mods":
                    return this._AddAllItemsKrieg;
                case "Athena Class Mods":
                    return this._AddAllItemsAxton;
                case "Wilhelm Class Mods":
                    return this._AddAllItemsMaya;
                case "Nisha Class Mods":
                    return this._AddAllItemsSalvador;
                case "Claptrap Class Mods":
                    return this._AddAllItemsZer0;
                case "Jack Class Mods":
                    return this._AddAllItemsGaige;
                case "Aurelia Class Mods":
                    return this._AddAllItemsKrieg;
                case "Relics":
                case "Oz Kits":
                    return this._AddAllItemsRelics;
                case "Shields":
                    return this._AddAllItemsShields;
                case "Grenade Mods":
                    return this._AddAllItemsGrenadeMods;
                case "Usable Items":
                    return this._AddAllItemsUsableItems;
                case "Customizations":
                    return this._AddAllItemsCustomizations;
                case "Mission Items":
                    return this._AddAllItemsMissionItems;
                case "Other":
                    return this._AddAllItemsOther;
                case "Class Mods":
                    // Dragon Keep class mods in the shared A_Item_Lilac
                    // folder carry no hunter name: they match when any
                    // class-mod box is ticked.
                    return this._AddAllItemsAxton == true ||
                           this._AddAllItemsMaya == true ||
                           this._AddAllItemsSalvador == true ||
                           this._AddAllItemsZer0 == true ||
                           this._AddAllItemsGaige == true ||
                           this._AddAllItemsKrieg == true;
                default:
                    return this._AddAllItemsOther;
            }
        }

        // Added 2026-11-30: "Add All Items" — builds every matching
        // item whole (PickerBuilder, the same default parts as New
        // Item) and drops it in the backpack. Duplicates are allowed
        // — the same build can be added more than once, like the
        // Hybrid editor. There is no cap — the save holds more than
        // the in-game hold limit, so every match goes in. Never
        // crashes, and always reports what went in.
        public void DoAddAllItems()
        {
            this.RefreshAddAllItemsMatches();
            var matching = this._AddAllItemsMatching;
            if (matching == null || matching.Count == 0)
            {
                ThemedMessageBox.Show(
                    "No items match — nothing to add.",
                    "Add All Items",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                this.AddAllItemsDropDownIsOpen = false;
                return;
            }

            var added = 0;
            IBackpackSlotViewModel firstAdded = null;
            for (var i = 0; i < matching.Count; i++)
            {
                // A picker entry always builds: GetItemPickerEntries
                // already dropped the balances that return null, so
                // this guard is a safety net, not an expected path.
                var item = PickerBuilder.BuildItem(matching[i].BalancePath, matching[i].ItemPath, this._AddAllItemsSetId);
                if (item == null)
                {
                    continue;
                }

                item.UniqueId = this.GetFreshUniqueId();
                var viewModel = new BackpackItemViewModel(new BackpackItem(item));
                this.ApplyChosenLevel(viewModel);
                this.Slots.Add(viewModel);
                if (firstAdded == null)
                {
                    firstAdded = viewModel;
                }
                added++;
            }

            if (firstAdded != null)
            {
                this.SelectedSlot = firstAdded;
            }
            this.AddAllItemsDropDownIsOpen = false;

            string message;
            if (added == 1)
            {
                message = "Added 1 item to the backpack.";
            }
            else
            {
                message = string.Format("Added {0} items to the backpack.", added);
            }

            ThemedMessageBox.Show(
                message,
                "Add All Items",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        // Added 2026-11-30: open the selected weapon or item in the
        // Hybrid editor, all its parts loaded, so its parts can be
        // mixed freely. Loading an item switches the Hybrid tab to
        // item mode; loading a weapon switches it to weapon mode.
        public void OpenSelectedSlotInHybrid()
        {
            if (this.Shell == null || this.Shell.Hybrid == null)
            {
                return;
            }

            var weapon = this.SelectedSlot?.BackpackSlot as BackpackWeapon;
            if (weapon != null)
            {
                this.Shell.Hybrid.LoadWeapon(weapon);
                this.Shell.IsHybridSelected = true;
                return;
            }

            var item = this.SelectedSlot?.BackpackSlot as BackpackItem;
            if (item != null)
            {
                this.Shell.Hybrid.LoadItem(item);
                this.Shell.IsHybridSelected = true;
            }
        }

        // Phase 1: the active game's code signature (BL2( / BLOZ().
        private static Regex _CodeSignature
        {
            get { return GameCodes.SignatureForCurrent(); }
        }

        // Added 2026-12-02 (TJRitz fork): toolbar shortcuts to the
        // General tab's inventory export/import (one implementation,
        // reachable from where the items are).
        public IEnumerable<IResult> ExportInventory()
        {
            return this.Shell.General.DoExportInventory();
        }

        public IEnumerable<IResult> ImportInventory()
        {
            return this.Shell.General.DoImportInventory();
        }

        public IEnumerable<IResult> PasteCode()
        {
            // Ctrl+V is window-scoped (see BackpackView.xaml), so it
            // also fires while typing in a Prefix/Title box. When a
            // text field has focus, hand the key back to it as a
            // normal text paste instead of pasting BL2 codes. (The
            // Paste Code button is unaffected: clicking it puts focus
            // on the button, not on a text field.)
            if (IsTypingInTextField() == true)
            {
                ApplicationCommands.Paste.Execute(null, Keyboard.FocusedElement);
                yield break;
            }

            bool containsUnicodeText = false;
            if (MyClipboard.ContainsText(TextDataFormat.Text, out var containsText) != MyClipboard.Result.Success ||
                MyClipboard.ContainsText(TextDataFormat.UnicodeText, out containsUnicodeText) !=
                MyClipboard.Result.Success)
            {
                yield return new ThemedMessageBoxResult("Clipboard failure.", "Error")
                    .WithIcon(MessageBoxImage.Error);
            }

            if (containsText == false &&
                containsUnicodeText == false)
            {
                yield break;
            }

            var errors = 0;
            string pastedCodes = null;
            var viewModels = new List<IBackpackSlotViewModel>();
            yield return new DelegateResult(
                () =>
                {
                    if (MyClipboard.GetText(out var codes) != MyClipboard.Result.Success)
                    {
                        ThemedMessageBox.Show("Clipboard failure.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    // strip whitespace
                    codes = Regex.Replace(codes, @"\s+", "");
                    pastedCodes = codes;

                    // #154: one Random for the whole batch, and track the IDs
                    // used so far. A fresh Random per item seeds from the
                    // clock, so items pasted in the same tick all got the
                    // same unique ID. The HashSet also keeps pasted IDs
                    // distinct from each other and from the backpack.
                    var usedUniqueIds = new HashSet<int>(
                        this.Slots.Select(vm => vm.BackpackSlot.UniqueId));

                    foreach (var match in _CodeSignature.Matches(codes).Cast<Match>()
                                                        .Where(m => m.Success == true))
                    {
                        var code = match.Groups["data"].Value;

                        IPackableSlot packable;

                        try
                        {
                            var data = Convert.FromBase64String(code);
                            packable = BackpackDataHelper.Decode(data, Platform.PC);
                        }
                        catch (Exception decodeException)
                        {
                            // Safe Load (2026-12-02): a code this
                            // editor cannot decode but whose serial
                            // header is valid is custom/modded gear
                            // (e.g. an Arcania weapon). Keep it as a
                            // preserved slot instead of failing it,
                            // unless its unique id collides with a
                            // slot already here (a preserved serial
                            // cannot be re-stamped with a fresh id).
                            byte[] serial = null;
                            try
                            {
                                serial = Convert.FromBase64String(code);
                            }
                            catch
                            {
                            }

                            if (serial != null &&
                                BackpackDataHelper.TryReadHeader(
                                    serial,
                                    Platform.PC,
                                    out var headerIsWeapon,
                                    out var headerUniqueId,
                                    out var headerSetId,
                                    out var headerGradeIndex,
                                    out var headerGameStage) == true &&
                                usedUniqueIds.Contains(headerUniqueId) == false)
                            {
                                usedUniqueIds.Add(headerUniqueId);
                                viewModels.Add(headerIsWeapon == true
                                    ? (IBackpackSlotViewModel)CustomPreservedSlotViewModel.FromBackpackWeapon(
                                        new PackedWeaponData()
                                        {
                                            InventorySerialNumber = serial,
                                            QuickSlot = QuickWeaponSlot.None,
                                            Mark = PlayerMark.Standard,
                                        },
                                        Platform.PC,
                                        decodeException)
                                    : CustomPreservedSlotViewModel.FromBackpackItem(
                                        new PackedItemData()
                                        {
                                            InventorySerialNumber = serial,
                                            Quantity = 1,
                                            Equipped = false,
                                            Mark = (int)PlayerMark.Standard,
                                        },
                                        Platform.PC,
                                        decodeException));
                                continue;
                            }

                            errors++;
                            continue;
                        }

                        int uniqueId;
                        do
                        {
                            uniqueId = _UniqueIdRandom.Next(int.MinValue, int.MaxValue);
                        }
                        while (usedUniqueIds.Contains(uniqueId));
                        usedUniqueIds.Add(uniqueId);
                        packable.UniqueId = uniqueId;

                        if (packable is BackpackWeapon weapon)
                        {
                            weapon.QuickSlot = QuickWeaponSlot.None;
                            weapon.Mark = PlayerMark.Standard;
                            var viewModel = new BackpackWeaponViewModel(weapon);
                            viewModels.Add(viewModel);
                        }
                        else if (packable is BackpackItem item)
                        {
                            item.Quantity = 1;
                            item.Equipped = false;
                            item.Mark = PlayerMark.Standard;
                            var viewModel = new BackpackItemViewModel(item);
                            viewModels.Add(viewModel);
                        }
                    }
                });

            if (viewModels.Count > 0)
            {
                viewModels.ForEach(vm => this.Slots.Add(vm));
                this.SelectedSlot = viewModels.First();
            }

            if (errors > 0)
            {
                yield return new ThemedMessageBoxResult($"Failed to load {errors} codes.", "Warning")
                        .WithIcon(MessageBoxImage.Warning);
            }
            else if (viewModels.Count == 0)
            {
                var foreignGame = GameCodes.ForeignGameNameIn(pastedCodes);
                yield return new ThemedMessageBoxResult(
                        foreignGame != null
                            ? $"Those are {foreignGame} codes. Open a {foreignGame} save (or switch the game in the top bar) to use them."
                            : "Did not find any codes in clipboard.",
                        "Warning")
                        .WithIcon(MessageBoxImage.Warning);
            }
        }

        // Modified 2026-11-29: encode one slot to a BL2(...) code string.
        // The unique ID is zeroed first, so the code does not carry it.
        // Safe Load (2026-12-02): a preserved custom/modded slot
        // has no decodable model to encode, but its original
        // serial IS a valid code payload, so its code copies
        // like any other slot's.
        internal static string EncodePreservedToCode(CustomPreservedSlotViewModel preserved)
        {
            if (preserved == null || preserved.SerialBytes == null)
            {
                return null;
            }

            var sb = new StringBuilder();
            sb.Append(GameCodes.PrefixForCurrent());
            sb.Append(Convert.ToBase64String(preserved.SerialBytes, Base64FormattingOptions.None));
            sb.Append(")");
            return sb.ToString();
        }

        private static string SlotToCode(IBackpackSlotViewModel viewModel)
        {
            if (viewModel is CustomPreservedSlotViewModel preserved)
            {
                return EncodePreservedToCode(preserved);
            }

            return viewModel.BackpackSlot != null
                ? EncodeSlotToCode(viewModel.BackpackSlot)
                : null;
        }

        internal static string EncodeSlotToCode(IBackpackSlot slot)
        {
            // just a hack until I add a way to override the unique ID in Encode()
            var copy = (IPackableSlot)slot.Clone();
            copy.UniqueId = 0;

            var data = BackpackDataHelper.Encode(copy, Platform.PC);
            var sb = new StringBuilder();
            sb.Append(GameCodes.PrefixForCurrent());
            sb.Append(Convert.ToBase64String(data, Base64FormattingOptions.None));
            sb.Append(")");
            return sb.ToString();
        }

        internal static void CopyTextToClipboard(string text)
        {
            var dobj = new DataObject();
            dobj.SetText(text);
            if (MyClipboard.SetDataObject(dobj, false) != MyClipboard.Result.Success)
            {
                ThemedMessageBox.Show(
                    "Clipboard failure.",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // Modified 2026-11-30: copy the codes of the selected slots
        // (one code per line). A multi-selection copies all of them;
        // a single selection copies just that slot's code.
        public IEnumerable<IResult> CopySelectedSlotCode()
        {
            yield return new DelegateResult(
                () =>
                {
                    // Typing guard (defense in depth): Ctrl+C is
                    // list-scoped, so this should never run while a
                    // text field has focus — but if it ever does,
                    // copy the text selection natively instead of
                    // overwriting the clipboard with slot codes.
                    if (IsTypingInTextField() == true)
                    {
                        ApplicationCommands.Copy.Execute(null, Keyboard.FocusedElement);
                        return;
                    }

                    var codes = this.SelectionTargets()
                        .Select(vm => SlotToCode(vm))
                        .Where(code => code != null);
                    if (codes.Any() == false)
                    {
                        if (MyClipboard.SetText("") != MyClipboard.Result.Success)
                        {
                            ThemedMessageBox.Show(
                                "Clipboard failure.",
                                "Error",
                                MessageBoxButton.OK,
                                MessageBoxImage.Error);
                        }
                        return;
                    }

                    CopyTextToClipboard(string.Join(Environment.NewLine, codes));
                });
        }

        // Modified 2026-11-29: copy the codes of all ticked slots at once
        // (one code per line, so they paste back as a batch). If nothing is
        // ticked, it copies just the selected slot's code.
        // Modified 2026-11-30: a real multi-selection (Ctrl/Shift+click)
        // wins over the tick boxes (see BulkTargets).
        public IEnumerable<IResult> CopyTickedSlotCodes()
        {
            yield return new DelegateResult(
                () =>
                {
                    if (IsTypingInTextField() == true)
                    {
                        return;
                    }

                    var targets = this.BulkTargets();

                    var codes = targets
                        .Select(vm => SlotToCode(vm))
                        .Where(code => code != null);
                    CopyTextToClipboard(string.Join(Environment.NewLine, codes));
                });
        }

        // Modified 2026-11-29: duplicate one slot and return its new view model.
        private IBackpackSlotViewModel DuplicateSlot(IBackpackSlotViewModel slot)
        {
            // Safe Load (2026-12-02): a preserved custom/modded
            // slot cannot be duplicated — the copy would need a
            // fresh unique id written into a serial the editor
            // cannot re-encode. Callers count the skip.
            if (slot is CustomPreservedSlotViewModel)
            {
                return null;
            }

            var copy = (IBackpackSlot)slot.BackpackSlot.Clone();
            copy.UniqueId = this.GetFreshUniqueId();

            if (copy is BackpackWeapon weapon)
            {
                weapon.QuickSlot = QuickWeaponSlot.None;
                weapon.Mark = PlayerMark.Standard;

                var viewModel = new BackpackWeaponViewModel(weapon);
                this.Slots.Add(viewModel);
                return viewModel;
            }
            else if (copy is BackpackItem item)
            {
                item.Equipped = false;
                item.Mark = PlayerMark.Standard;

                var viewModel = new BackpackItemViewModel(item);
                this.Slots.Add(viewModel);
                return viewModel;
            }
            else
            {
                throw new NotSupportedException();
            }
        }

        // Modified 2026-11-30: duplicate the selected slots. A
        // multi-selection duplicates all of them; a single selection
        // duplicates just that slot, as before.
        public void DuplicateSelectedSlot()
        {
            // Typing guard (defense in depth, see CopySelectedSlotCode).
            if (IsTypingInTextField() == true)
            {
                return;
            }

            var targets = this.SelectionTargets();
            if (targets.Count == 0)
            {
                return;
            }

            IBackpackSlotViewModel lastCopy = null;
            var skippedPreserved = 0;
            foreach (var target in targets)
            {
                var copy = this.DuplicateSlot(target);
                if (copy == null)
                {
                    skippedPreserved++;
                }
                else
                {
                    lastCopy = copy;
                }
            }

            if (lastCopy != null)
            {
                this.SelectedSlot = lastCopy;
            }

            if (skippedPreserved > 0)
            {
                ThemedMessageBox.Show(
                    string.Format(
                        "{0} custom/modded slot{1} not duplicated — Safe Load keeps modded gear exactly as stored, and a copy would need its serial rewritten.",
                        skippedPreserved,
                        skippedPreserved == 1 ? " was" : "s were"),
                    "Duplicate",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        // Modified 2026-11-29: duplicate all ticked slots at once. If nothing
        // is ticked, it duplicates just the selected slot.
        // Modified 2026-11-30: a real multi-selection (Ctrl/Shift+click)
        // wins over the tick boxes (see BulkTargets).
        public void DuplicateTickedSlots()
        {
            if (IsTypingInTextField() == true)
            {
                return;
            }

            var targets = this.BulkTargets();
            if (targets.Count == 0)
            {
                return;
            }

            IBackpackSlotViewModel lastCopy = null;
            var skippedPreserved = 0;
            foreach (var target in targets)
            {
                var copy = this.DuplicateSlot(target);
                if (copy == null)
                {
                    skippedPreserved++;
                }
                else
                {
                    lastCopy = copy;
                }
            }

            if (lastCopy != null)
            {
                this.SelectedSlot = lastCopy;
            }

            if (skippedPreserved > 0)
            {
                ThemedMessageBox.Show(
                    string.Format(
                        "{0} custom/modded slot{1} not duplicated — Safe Load keeps modded gear exactly as stored, and a copy would need its serial rewritten.",
                        skippedPreserved,
                        skippedPreserved == 1 ? " was" : "s were"),
                    "Duplicate",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        // Modified 2026-11-29: move one slot to the bank.
        private bool BankSlot(IBackpackSlotViewModel slot)
        {
            // Safe Load (2026-12-02): a preserved custom/modded
            // slot cannot move to the bank — moving converts the
            // slot through a model the editor cannot build for
            // it. Callers count the skip.
            if (slot is CustomPreservedSlotViewModel)
            {
                return false;
            }

            var backpackSlot = slot.BackpackSlot;
            this.Slots.Remove(slot);

            if (backpackSlot is BaseWeapon weapon)
            {
                this.Bank.Slots.Add(new BaseWeaponViewModel(new BaseWeapon(weapon)));
            }
            else if (backpackSlot is BaseItem item)
            {
                this.Bank.Slots.Add(new BaseItemViewModel(new BaseItem(item)));
            }

            return true;
        }

        // Added 2026-12-03 (TJRitz fork): single-slot transfer for
        // the Inventory section's drag-and-drop.
        public void TransferSlotToBank(IBackpackSlotViewModel slot)
        {
            if (slot == null)
            {
                return;
            }

            if (this.BankSlot(slot) == false)
            {
                this.ReportBankSkips(1);
                return;
            }

            if (this.SelectedSlot != null &&
                this.Slots.Contains(this.SelectedSlot) == false)
            {
                this.SelectedSlot = this.Slots.FirstOrDefault();
            }
        }

        private void ReportBankSkips(int skippedPreserved)
        {
            if (skippedPreserved > 0)
            {
                ThemedMessageBox.Show(
                    string.Format(
                        "{0} custom/modded slot{1} not moved to the bank — Safe Load keeps modded gear exactly as stored, and moving it would need its serial rewritten. It stays in the backpack.",
                        skippedPreserved,
                        skippedPreserved == 1 ? " was" : "s were"),
                    "Move to Bank",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        // Modified 2026-11-30: move the selected slots to the bank. A
        // multi-selection moves all of them; a single selection moves
        // just that slot, as before.
        public void BankSelectedSlot()
        {
            // Typing guard (defense in depth, see CopySelectedSlotCode).
            if (IsTypingInTextField() == true)
            {
                return;
            }

            var targets = this.SelectionTargets();
            if (targets.Count == 0)
            {
                return;
            }

            var skippedPreserved = 0;
            foreach (var target in targets)
            {
                if (this.BankSlot(target) == false)
                {
                    skippedPreserved++;
                }
            }

            if (this.SelectedSlot != null &&
                this.Slots.Contains(this.SelectedSlot) == false)
            {
                this.SelectedSlot = this.Slots.FirstOrDefault();
            }

            this.ReportBankSkips(skippedPreserved);
        }

        // Modified 2026-11-29: move all ticked slots to the bank at once.
        // If nothing is ticked, it banks just the selected slot.
        // Modified 2026-11-30: a real multi-selection (Ctrl/Shift+click)
        // wins over the tick boxes (see BulkTargets).
        public void BankTickedSlots()
        {
            if (IsTypingInTextField() == true)
            {
                return;
            }

            var targets = this.BulkTargets();
            if (targets.Count == 0)
            {
                return;
            }

            var skippedPreserved = 0;
            foreach (var target in targets)
            {
                if (this.BankSlot(target) == false)
                {
                    skippedPreserved++;
                }
            }

            if (this.SelectedSlot != null &&
                this.Slots.Contains(this.SelectedSlot) == false)
            {
                this.SelectedSlot = this.Slots.FirstOrDefault();
            }

            this.ReportBankSkips(skippedPreserved);
        }

        // Modified 2026-11-30: delete the selected slots. A
        // multi-selection deletes all of them; a single selection
        // deletes just that slot, as before.
        public void DeleteSelectedSlot()
        {
            // Typing guard (defense in depth, see CopySelectedSlotCode).
            if (IsTypingInTextField() == true)
            {
                return;
            }

            var targets = this.SelectionTargets();
            if (targets.Count == 0)
            {
                return;
            }

            foreach (var target in targets)
            {
                this.Slots.Remove(target);
            }

            this.SelectedSlot = this.Slots.FirstOrDefault();
        }

        // Modified 2026-11-29: delete all ticked slots at once. If nothing
        // is ticked, it deletes just the selected slot.
        // Modified 2026-11-30: a real multi-selection (Ctrl/Shift+click)
        // wins over the tick boxes (see BulkTargets).
        public void DeleteTickedSlots()
        {
            if (IsTypingInTextField() == true)
            {
                return;
            }

            var targets = this.BulkTargets();
            if (targets.Count == 0)
            {
                return;
            }

            foreach (var target in targets)
            {
                this.Slots.Remove(target);
            }

            if (this.SelectedSlot != null &&
                this.Slots.Contains(this.SelectedSlot) == false)
            {
                this.SelectedSlot = this.Slots.FirstOrDefault();
            }
        }

        // Modified 2026-11-29: the lowercase sync type of a weapon slot
        // ("Shotgun", "Pistol", "SMG", "Sniper", "Assault Rifle",
        // "Rocket Launcher"), from its WeaponType. Null when the weapon
        // has no known type (a blank/new weapon).
        private static string GetWeaponSyncType(BackpackWeaponViewModel weapon)
        {
            if (weapon == null)
            {
                return null;
            }

            if (InfoManager.WeaponTypes.TryGetValue(weapon.WeaponType, out var definition) == false)
            {
                return null;
            }

            switch (definition.Type)
            {
                case WeaponType.Shotgun:
                    return "Shotgun";
                case WeaponType.Pistol:
                    return "Pistol";
                case WeaponType.SMG:
                    return "SMG";
                case WeaponType.SniperRifle:
                    return "Sniper";
                case WeaponType.AssaultRifle:
                    return "Assault Rifle";
                case WeaponType.RocketLauncher:
                    return "Rocket Launcher";
                case WeaponType.Laser:
                    return "Laser";
                default:
                    return null;
            }
        }

        // Modified 2026-11-29: the lowercase sync type of an item slot
        // ("Shield", "Class Mod", "Grenade Mod", "Relic", "Customization",
        // "Mission Item", "Personal"), from its item class. Null when the
        // item has no known type (a blank/unknown item).
        private static string GetItemSyncType(BackpackItemViewModel item)
        {
            if (item == null)
            {
                return null;
            }

            if (InfoManager.Items.TryGetValue(item.Item, out var definition) == false)
            {
                return null;
            }

            switch (definition.Type)
            {
                case ItemType.Shield:
                    return "Shield";
                case ItemType.ClassMod:
                case ItemType.CrossDLCClassMod:
                    return "Class Mod";
                case ItemType.GrenadeMod:
                    return "Grenade Mod";
                case ItemType.Artifact:
                    return "Relic";
                case ItemType.UsableCustomizationItem:
                    return "Customization";
                case ItemType.MissionItem:
                    return "Mission Item";
                case ItemType.UsableItem:
                    return "Personal";
                default:
                    return null;
            }
        }

        // Modified 2026-11-29: Sync Parts now works for items too, and uses
        // ticked slots for targeted sync. The first ticked slot of the
        // chosen kind and type (from the three dropdowns) is the source;
        // every other ticked slot of that kind and type is a target. If
        // nothing of that kind and type is ticked, the selected slot (or
        // the first slot of that kind and type) is the source and every
        // other slot of that kind and type is a target — the v5 behaviour,
        // narrowed by type. When the part is "All Parts", a prompt asks
        // whether to copy everything or just the main parts before
        // anything is synced.
        // v1.1: one entry of the TJ's Presets menu. The parameter
        // is "type|preset[|variant]" (see SyncAllHelper). Scope is
        // BulkTargets: highlighted rows, else ticked rows, else
        // the selected row. Items in scope are ignored — presets
        // are weapons-only, exactly as before.
        private void ApplyPresetMenuEntry(object parameter)
        {
            this.TJPresetsDropDownIsOpen = false;

            var scoped = this.BulkTargets()
                             .OfType<BackpackWeaponViewModel>()
                             .ToList();
            if (scoped.Count == 0)
            {
                ThemedMessageBox.Show(
                    "Select or tick a weapon first — presets only work on weapons.",
                    "TJ's Presets",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            int matchedGuns;
            int changedGuns;
            int changedParts;
            int skippedParts;
            int skippedCustom;
            SyncAllHelper.ApplyPresetSelection(
                scoped,
                w => GetWeaponSyncType(w as BackpackWeaponViewModel),
                parameter as string,
                out matchedGuns,
                out changedGuns,
                out changedParts,
                out skippedParts,
                out skippedCustom);

            var fields = (parameter as string ?? string.Empty).Split('|');
            var wantedType = fields.Length > 0 ? fields[0] : "all";
            var presetLabel = fields.Length > 1 && fields[1] == "2" ? "Preset 2" : "Preset 1";
            if (fields.Length > 2 && string.IsNullOrEmpty(fields[2]) == false)
            {
                presetLabel += " " + fields[2];
            }

            string message;
            if (matchedGuns == 0)
            {
                message = string.Format(
                    "None of the selected guns are {0}.",
                    SyncAllHelper.TypeLabel(wantedType));
            }
            else if (changedGuns == 0 && skippedParts == 0)
            {
                message = string.Format(
                    "Already perfect — the {0} selected {1} already match TJ's {2}.",
                    matchedGuns,
                    matchedGuns == 1 ? "gun" : "guns",
                    presetLabel);
            }
            else
            {
                message = string.Format(
                    "TJ's {0}: {1} part(s) changed on {2} of {3} selected gun(s).",
                    presetLabel,
                    changedParts,
                    changedGuns,
                    matchedGuns);
                if (skippedParts > 0)
                {
                    message += string.Format(
                        "\n{0} part{1} skipped - those guns' balances can't take them.",
                        skippedParts,
                        skippedParts == 1 ? " was" : "s were");
                }
            }

            if (skippedCustom > 0)
            {
                message += string.Format(
                    "\n{0} custom/modded gun{1} skipped — Safe Load keeps modded gear exactly as stored.",
                    skippedCustom,
                    skippedCustom == 1 ? " was" : "s were");
            }

            ThemedMessageBox.Show(message, "TJ's Presets", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // v1.1: Sync All (left-click). Raises every weapon and
        // item in the backpack to the saved cap, never down. The
        // first-ever click opens the cap menu instead (no cap
        // saved yet); right-click always opens the menu. Returns
        // true when the view should open the cap menu.
        public bool SyncAll()
        {
            // Ask every time (Terry, 2026-12-03): clicking
            // Sync All always opens the cap picker instead of
            // silently reusing the last cap. "Sync now" in
            // the picker runs the sync.
            return true;
        }

        // The cap menu's "Sync now" button: sync to the cap just
        // picked (the menu closes itself on item click). Marks
        // the cap chosen even when the user kept the default, so
        // the next left-click syncs instead of reopening the menu.
        public void SyncAllNow()
        {
            SettingsViewModel.SetSyncAllCap(
                SettingsViewModel.CurrentSyncAllPlaythrough,
                SettingsViewModel.CurrentSyncAllOpLevel,
                SettingsViewModel.CurrentSyncAllCustomLevel);
            this.NotifySyncAllCapChanged();
            this.DoSyncAll();
        }

        private void DoSyncAll()
        {
            int capLevel = SettingsViewModel.CurrentSyncAllCapLevel;
            int raised;
            int alreadyThere;
            int skippedCustom;
            SyncAllHelper.SyncAllGear(
                this.Slots.OfType<BackpackWeaponViewModel>(),
                this.Slots.OfType<BackpackItemViewModel>(),
                capLevel,
                out raised,
                out alreadyThere,
                out skippedCustom);

            string message = raised == 0
                ? string.Format(
                    "Sync All: everything in the backpack is already at or above {0}. Nothing was synced down.",
                    SettingsViewModel.CurrentSyncAllCapLabel)
                : string.Format(
                    "Sync All: {0} weapon(s)/item(s) raised to {1}. {2} already at or above the cap, left untouched.",
                    raised,
                    SettingsViewModel.CurrentSyncAllCapLabel,
                    alreadyThere);

            if (skippedCustom > 0)
            {
                message += string.Format(
                    " {0} custom/modded slot{1} skipped — Safe Load keeps modded gear exactly as stored (edit its level by hand if you want it raised).",
                    skippedCustom,
                    skippedCustom == 1 ? " was" : "s were");
            }

            ThemedMessageBox.Show(message, "Sync All", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public void SyncPartsFromSelectedSlot()
        {
            if (this.SelectedSyncPartsKind == "Item")
            {
                this.SyncItemParts();
            }
            else
            {
                this.SyncWeaponParts();
            }
        }

        // Modified 2026-11-29: "All Parts" asks what to copy before it
        // syncs anything. "Everything" is the v5 behaviour (identity +
        // every part, body included); "Main Parts" copies just the parts,
        // no body and no identity change. Returns true for everything,
        // false for main parts, null when the user cancels or closes the
        // box (then nothing is synced). All text is lowercase.
        private static bool? AskAllPartsScope(string kind, string type, string sourceName)
        {
            string everythingNote;
            string mainPartsNote;
            if (kind == "Item")
            {
                everythingNote = "the whole " + type + ", every slot";
                mainPartsNote = "alpha, beta, gamma, delta, epsilon, zeta, eta, theta, material, prefix, title";
            }
            else
            {
                everythingNote = "the whole " + type + ", body and all";
                mainPartsNote = "grip, barrel, sight, stock, elemental, accessories, material, prefix, title, game stage";
            }

            var result = ThemedMessageBox.Show(
                string.Format(
                    "Copy everything from '{0}', or just the main parts?\n\n" +
                    "Yes = everything ({1})\n" +
                    "No = main parts only ({2})",
                    sourceName,
                    everythingNote,
                    mainPartsNote),
                "Sync Parts",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                return true;
            }

            if (result == MessageBoxResult.No)
            {
                return false;
            }

            return null;
        }

        private void SyncWeaponParts()
        {
            var selectedType = this.SelectedSyncPartsType;
            var matching = this.Slots.OfType<BackpackWeaponViewModel>()
                                     .Where(vm => GetWeaponSyncType(vm) == selectedType)
                                     .ToList();
            var tickedMatching = this.TickedSlots.OfType<BackpackWeaponViewModel>()
                                                 .Where(vm => GetWeaponSyncType(vm) == selectedType)
                                                 .ToList();

            BackpackWeaponViewModel source;
            List<BackpackWeaponViewModel> targets;
            if (tickedMatching.Count > 0)
            {
                source = tickedMatching.First();
                targets = tickedMatching.Skip(1).ToList();
            }
            else
            {
                var selected = this.SelectedSlot as BackpackWeaponViewModel;
                source = selected != null && GetWeaponSyncType(selected) == selectedType
                    ? selected
                    : matching.FirstOrDefault();
                if (source == null)
                {
                    ThemedMessageBox.Show(
                        string.Format(
                            "There are no {0}s in the backpack to sync parts from.",
                            selectedType),
                        "Sync Parts",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                targets = matching.Where(vm => ReferenceEquals(vm, source) == false)
                                  .ToList();
            }

            // Safe Load (2026-12-02): custom/modded guns are
            // preserve-verbatim. Copying their parts onto stock
            // guns would write part paths the editor cannot
            // encode back, and copying onto them would destroy
            // the modded gun — so a custom source refuses, and
            // custom targets are skipped and counted.
            if (source.IsCustomUnknown == true)
            {
                ThemedMessageBox.Show(
                    string.Format(
                        "'{0}' is a custom/modded gun — its parts can't be synced onto other guns, because this editor doesn't know them. Pick a stock gun as the source. Nothing was changed.",
                        source.DisplayName),
                    "Sync Parts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var skippedCustom = targets.Count(vm => vm.IsCustomUnknown == true);
            targets = targets.Where(vm => vm.IsCustomUnknown == false).ToList();

            // "All Parts" asks what to copy first (only when there is
            // actually something to sync to). Cancel syncs nothing.
            var copyEverything = true;
            var syncedAspect = this.SelectedSyncPartsAspect;
            if (this.SelectedSyncPartsAspect == "All Parts" && targets.Count > 0)
            {
                var scope = this.ResolveAllPartsScope("Weapon", selectedType, source.DisplayName);
                if (scope == null)
                {
                    return;
                }

                copyEverything = scope.Value;
                syncedAspect = copyEverything ? "Everything" : "Main Parts";
            }

            var aspects = this.SelectedSyncPartsAspect == "All Parts"
                ? (copyEverything ? _SyncWeaponAllParts : _SyncWeaponMainParts)
                : new[] { this.SelectedSyncPartsAspect };

            var synced = 0;
            foreach (var target in targets)
            {
                // "Everything" also copies the gun itself (type, balance,
                // manufacturer, grade, level) so the parts land on a real
                // gun instead of a blank one that cannot have them.
                // "Main Parts" leaves the target's own gun alone.
                if (this.SelectedSyncPartsAspect == "All Parts" && copyEverything)
                {
                    // Balance first: the type must land on a balance that accepts it.
                    target.Balance = source.Balance;
                    target.WeaponType = source.WeaponType;
                    target.Manufacturer = source.Manufacturer;
                    target.ManufacturerGradeIndex = source.ManufacturerGradeIndex;
                    target.GameStage = source.GameStage;
                }

                foreach (var aspect in aspects)
                {
                    SyncPart(source, target, aspect);
                }

                synced++;
            }

            var skipNote = skippedCustom > 0
                ? string.Format(
                    "\n{0} custom/modded gun{1} skipped — Safe Load keeps modded gear exactly as stored.",
                    skippedCustom,
                    skippedCustom == 1 ? " was" : "s were")
                : string.Empty;

            if (synced == 0)
            {
                ThemedMessageBox.Show(
                    string.Format(
                        "There are no other {0}s in the backpack to sync parts to.{1}",
                        selectedType,
                        skipNote),
                    "Sync Parts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                ThemedMessageBox.Show(
                    string.Format(
                        "Synced {0} from '{1}' to {2} other {3}{4}.{5}",
                        syncedAspect,
                        source.DisplayName,
                        synced,
                        selectedType,
                        synced == 1 ? string.Empty : "s",
                        skipNote),
                    "Sync Parts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        private void SyncItemParts()
        {
            var selectedType = this.SelectedSyncPartsType;
            var matching = this.Slots.OfType<BackpackItemViewModel>()
                                     .Where(vm => GetItemSyncType(vm) == selectedType)
                                     .ToList();
            var tickedMatching = this.TickedSlots.OfType<BackpackItemViewModel>()
                                                 .Where(vm => GetItemSyncType(vm) == selectedType)
                                                 .ToList();

            BackpackItemViewModel source;
            List<BackpackItemViewModel> targets;
            if (tickedMatching.Count > 0)
            {
                source = tickedMatching.First();
                targets = tickedMatching.Skip(1).ToList();
            }
            else
            {
                var selected = this.SelectedSlot as BackpackItemViewModel;
                source = selected != null && GetItemSyncType(selected) == selectedType
                    ? selected
                    : matching.FirstOrDefault();
                if (source == null)
                {
                    ThemedMessageBox.Show(
                        string.Format(
                            "There are no {0}s in the backpack to sync parts from.",
                            selectedType),
                        "Sync Parts",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                targets = matching.Where(vm => ReferenceEquals(vm, source) == false)
                                  .ToList();
            }

            // Safe Load (2026-12-02): custom/modded items are
            // preserve-verbatim (see SyncWeaponParts).
            if (source.IsCustomUnknown == true)
            {
                ThemedMessageBox.Show(
                    string.Format(
                        "'{0}' is a custom/modded item — its parts can't be synced onto other items, because this editor doesn't know them. Pick a stock item as the source. Nothing was changed.",
                        source.DisplayName),
                    "Sync Parts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var skippedCustom = targets.Count(vm => vm.IsCustomUnknown == true);
            targets = targets.Where(vm => vm.IsCustomUnknown == false).ToList();

            // "All Parts" asks what to copy first (only when there is
            // actually something to sync to). Cancel syncs nothing.
            // "Main Parts" for items copies alpha through material;
            // "Everything" also copies prefix, title and the item itself.
            var copyEverything = true;
            var syncedAspect = this.SelectedSyncPartsAspect;
            if (this.SelectedSyncPartsAspect == "All Parts" && targets.Count > 0)
            {
                var scope = this.ResolveAllPartsScope("Item", selectedType, source.DisplayName);
                if (scope == null)
                {
                    return;
                }

                copyEverything = scope.Value;
                syncedAspect = copyEverything ? "Everything" : "Main Parts";
            }

            var aspects = this.SelectedSyncPartsAspect == "All Parts"
                ? (copyEverything ? _SyncItemAspects.Skip(1).ToArray() : _SyncItemMainParts)
                : new[] { this.SelectedSyncPartsAspect };

            var synced = 0;
            foreach (var target in targets)
            {
                // "Everything" also copies the item itself (item, balance,
                // manufacturer, grade, level) so the parts land on a real
                // item instead of a blank one that cannot have them.
                // "Main Parts" leaves the target's own item alone.
                if (this.SelectedSyncPartsAspect == "All Parts" && copyEverything)
                {
                    target.Item = source.Item;
                    target.Balance = source.Balance;
                    target.Manufacturer = source.Manufacturer;
                    target.ManufacturerGradeIndex = source.ManufacturerGradeIndex;
                    target.GameStage = source.GameStage;
                }

                foreach (var aspect in aspects)
                {
                    SyncItemPart(source, target, aspect);
                }

                synced++;
            }

            var skipNote = skippedCustom > 0
                ? string.Format(
                    "\n{0} custom/modded item{1} skipped — Safe Load keeps modded gear exactly as stored.",
                    skippedCustom,
                    skippedCustom == 1 ? " was" : "s were")
                : string.Empty;

            if (synced == 0)
            {
                ThemedMessageBox.Show(
                    string.Format(
                        "There are no other {0}s in the backpack to sync parts to.{1}",
                        selectedType,
                        skipNote),
                    "Sync Parts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                ThemedMessageBox.Show(
                    string.Format(
                        "Synced {0} from '{1}' to {2} other {3}{4}.{5}",
                        syncedAspect,
                        source.DisplayName,
                        synced,
                        selectedType,
                        synced == 1 ? string.Empty : "s",
                        skipNote),
                    "Sync Parts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        private static void SyncPart(BackpackWeaponViewModel source, BackpackWeaponViewModel target, string aspect)
        {
            // Parts copy unconditionally, even if a part does not normally
            // fit the target weapon. That is the point of the button (and
            // of hybrid guns): the editor's own part dropdowns are the
            // place for validity checking, not the sync.
            switch (aspect)
            {
                case "Body":
                    target.BodyPart = source.BodyPart;
                    break;
                case "Grip":
                    target.GripPart = source.GripPart;
                    break;
                case "Barrel":
                    target.BarrelPart = source.BarrelPart;
                    break;
                case "Sight":
                    target.SightPart = source.SightPart;
                    break;
                case "Stock":
                    target.StockPart = source.StockPart;
                    break;
                case "Elemental":
                    target.ElementalPart = source.ElementalPart;
                    break;
                case "Accessory #1":
                    target.Accessory1Part = source.Accessory1Part;
                    break;
                case "Accessory #2":
                    target.Accessory2Part = source.Accessory2Part;
                    break;
                case "Material":
                    target.MaterialPart = source.MaterialPart;
                    break;
                case "Prefix":
                    // Prefix and title have no per-balance part list in the
                    // editor (they are free-form, validated only as known
                    // weapon-part assets), so they are always copied.
                    target.PrefixPart = source.PrefixPart;
                    break;
                case "Title":
                    target.TitlePart = source.TitlePart;
                    break;
                case "Game Stage":
                    target.GameStage = source.GameStage;
                    break;
                case "Level":
                    // The level is the grade plus the game stage, so
                    // both copy together. "All Parts" already copies
                    // these with the gun itself; this is the
                    // standalone level sync.
                    target.ManufacturerGradeIndex = source.ManufacturerGradeIndex;
                    target.GameStage = source.GameStage;
                    break;
            }
        }

        private static void SyncItemPart(BackpackItemViewModel source, BackpackItemViewModel target, string aspect)
        {
            // Item parts copy unconditionally, like weapon parts: the
            // editor's own part dropdowns are the place for validity
            // checking, not the sync. Note the part meanings differ per
            // item type (a class mod's alpha is not a shield's alpha), so
            // sync like-with-like for sensible results.
            switch (aspect)
            {
                case "alpha":
                    target.AlphaPart = source.AlphaPart;
                    break;
                case "beta":
                    target.BetaPart = source.BetaPart;
                    break;
                case "gamma":
                    target.GammaPart = source.GammaPart;
                    break;
                case "delta":
                    target.DeltaPart = source.DeltaPart;
                    break;
                case "epsilon":
                    target.EpsilonPart = source.EpsilonPart;
                    break;
                case "zeta":
                    target.ZetaPart = source.ZetaPart;
                    break;
                case "eta":
                    target.EtaPart = source.EtaPart;
                    break;
                case "theta":
                    target.ThetaPart = source.ThetaPart;
                    break;
                case "Material":
                    target.MaterialPart = source.MaterialPart;
                    break;
                case "Prefix":
                    target.PrefixPart = source.PrefixPart;
                    break;
                case "Title":
                    target.TitlePart = source.TitlePart;
                    break;
                case "Level":
                    // Same as weapons: the level is the grade plus
                    // the game stage, so both copy together.
                    target.ManufacturerGradeIndex = source.ManufacturerGradeIndex;
                    target.GameStage = source.GameStage;
                    break;
            }
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame, Platform platform)
        {
            this.NotifyOfPropertyChange(nameof(IsPreSequel));
            this.NotifySyncAllCapChanged();
            this.Slots.Clear();

            // Safe Load (2026-12-02): a slot this editor cannot
            // decode — or cannot re-encode byte-identical — is
            // custom/modded content, not a failed load. It becomes
            // a preserved Custom / Unknown row holding its
            // original packed data, written back verbatim on save.
            // Before this, undecodable slots hid in a "broken"
            // list and a re-encode mismatch failed the whole open.
            foreach (var packedWeapon in saveGame.PackedWeaponData)
            {
                BackpackWeapon weapon;
                try
                {
                    weapon = (BackpackWeapon)BackpackDataHelper.Decode(packedWeapon.InventorySerialNumber, platform);

                    var test = BackpackDataHelper.Encode(weapon, platform);
                    if (packedWeapon.InventorySerialNumber.SequenceEqual(test) == false)
                    {
                        throw new FormatException("backpack weapon reencode mismatch");
                    }
                }
                catch (Exception e)
                {
                    this.Slots.Add(CustomPreservedSlotViewModel.FromBackpackWeapon(packedWeapon, platform, e));
                    continue;
                }

                weapon.QuickSlot = packedWeapon.QuickSlot;
                weapon.Mark = packedWeapon.Mark;

                var viewModel = new BackpackWeaponViewModel(weapon);
                this.Slots.Add(viewModel);
            }

            this._ExpansionItems.Clear();
            foreach (var packedItem in saveGame.PackedItemData)
            {
                if (packedItem.Quantity < 0)
                {
                    this._ExpansionItems.Add(packedItem);
                    continue;
                }

                BackpackItem item;
                try
                {
                    item = (BackpackItem)BackpackDataHelper.Decode(packedItem.InventorySerialNumber, platform);

                    var test = BackpackDataHelper.Encode(item, platform);
                    if (packedItem.InventorySerialNumber.SequenceEqual(test) == false)
                    {
                        throw new FormatException("backpack item reencode mismatch");
                    }

                    item.Quantity = packedItem.Quantity;
                    item.Equipped = packedItem.Equipped;
                    item.Mark = (PlayerMark)packedItem.Mark;

                    // required since protobuf is no longer doing the validation for us
                    if (item.Mark != PlayerMark.Trash &&
                        item.Mark != PlayerMark.Standard &&
                        item.Mark != PlayerMark.Favorite)
                    {
                        throw new FormatException("invalid PlayerMark value");
                    }
                }
                catch (Exception e)
                {
                    this.Slots.Add(CustomPreservedSlotViewModel.FromBackpackItem(packedItem, platform, e));
                    continue;
                }

                var viewModel = new BackpackItemViewModel(item);
                this.Slots.Add(viewModel);
            }
        }

        public void ClearData()
        {
            this.Slots.Clear();
            this._ExpansionItems.Clear();
            this.NotifySyncAllCapChanged();
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame, Platform platform)
        {
            saveGame.PackedWeaponData.Clear();
            saveGame.PackedItemData.Clear();

            foreach (var viewModel in this.Slots)
            {
                // Safe Load (2026-12-02): preserved custom/modded
                // slots write their original packed data back
                // verbatim, in place.
                if (viewModel is CustomPreservedSlotViewModel preserved)
                {
                    if (preserved.PackedWeaponData != null)
                    {
                        saveGame.PackedWeaponData.Add(preserved.PackedWeaponData);
                    }
                    else if (preserved.PackedItemData != null)
                    {
                        saveGame.PackedItemData.Add(preserved.PackedItemData);
                    }

                    continue;
                }

                var slot = viewModel.BackpackSlot;

                if (slot is BackpackWeapon weapon)
                {
                    var data = BackpackDataHelper.Encode(weapon, platform);
                    saveGame.PackedWeaponData.Add(new PackedWeaponData()
                    {
                        InventorySerialNumber = data,
                        QuickSlot = weapon.QuickSlot,
                        Mark = weapon.Mark,
                    });
                }
                else if (slot is BackpackItem item)
                {
                    var data = BackpackDataHelper.Encode(item, platform);
                    saveGame.PackedItemData.Add(new PackedItemData()
                    {
                        InventorySerialNumber = data,
                        Quantity = item.Quantity,
                        Equipped = item.Equipped,
                        Mark = (int)item.Mark,
                    });
                }
                else
                {
                    throw new NotSupportedException();
                }
            }

            foreach (var packedItem in this._ExpansionItems)
            {
                saveGame.PackedItemData.Add(packedItem);
            }
        }
    }
}
