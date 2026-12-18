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
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Data;
using Caliburn.Micro;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;
using WeaponTypeKind = Gibbed.Borderlands2.GameInfo.WeaponType;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal class BaseWeaponViewModel : PropertyChangedBase, IBaseSlotViewModel, ICustomUnknownSlot
    {
        private static readonly EnumerableComparer<object> _AssetListComparer;

        static BaseWeaponViewModel()
        {
            _AssetListComparer = new EnumerableComparer<object>();
        }

        private readonly BaseWeapon _Weapon;
        private string _DisplayName;
        private readonly bool _IsCustomUnknown;

        // Safe Load (2026-12-02): this gun uses a balance, type,
        // manufacturer or part the editor's game data does not
        // know — custom/modded content (e.g. an Arcania weapon).
        // It is preserved exactly as stored: part editing is
        // disabled for it and bulk operations skip it, because
        // rewriting its parts with stock ones would destroy the
        // modded gun in game. Level edits stay available (they
        // only touch the grade bits).
        public bool IsCustomUnknown
        {
            get { return this._IsCustomUnknown; }
        }

        public bool IsPartEditingEnabled
        {
            get { return this._IsCustomUnknown == false; }
        }

        public string CustomUnknownNote
        {
            get
            {
                return "Custom/modded gun — it uses parts or a balance this editor doesn't know, so it's kept exactly as stored. Part editing is off for this gun; its level can still be changed.";
            }
        }

        public System.Windows.Visibility CustomUnknownVisibility
        {
            get
            {
                return this._IsCustomUnknown == true
                    ? System.Windows.Visibility.Visible
                    : System.Windows.Visibility.Collapsed;
            }
        }

        // Added 2026-12-01 (TJRitz fork): multi-select tick box (see
        // IBaseSlotViewModel). Backpack weapons inherit this; the old
        // duplicate on BackpackWeaponViewModel was removed so there is
        // one tick state, not two.
        private bool _IsTicked;

        public IPackableSlot BaseSlot
        {
            get { return this._Weapon; }
        }

        public BaseWeaponViewModel(BaseWeapon weapon)
        {
            this._Weapon = weapon ?? throw new ArgumentNullException(nameof(weapon));

            // Safe Load (2026-12-02): detect custom/modded content
            // before anything else reads the weapon, so the sanity
            // warnings and the part-editing guards below can treat
            // it as preserve-verbatim from the start.
            this._IsCustomUnknown = CustomItemCheck.IsUnknownWeapon(weapon);

            this.WeaponTypeAssets = GroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    CreateAssetList(InfoManager.WeaponBalance.Items
                        .Where(kv => kv.Value.WeaponType != null)
                        .Select(kv => kv.Value.WeaponType.ResourcePath)),
                    this.WeaponType),
                new WeaponFamilyGroupConverter(),
                WeaponFamilyGroupConverter.WeaponFamilyGroupOrder);
            this.BuildBalanceAssets();
            this.UpdateDisplayName();

            // Added 2026-11-30 (TJRitz fork): the balance warnings below
            // must follow the "disable sanity checker" switch live. The
            // switch lives on the tab view models and only flips the static
            // flag, so this view model listens for the flag change through
            // a weak self-unsubscribing handler - the static event must
            // never keep a discarded slot view model alive.
            var weakSelf = new WeakReference(this);
            EventHandler sanityHandler = null;
            sanityHandler = (sender, e) =>
            {
                var viewModel = weakSelf.Target as BaseWeaponViewModel;
                if (viewModel != null)
                {
                    viewModel.UpdateBalanceWarnings();
                }
                else
                {
                    SanityCheckerSettings.IsEnabledChanged -= sanityHandler;
                }
            };
            SanityCheckerSettings.IsEnabledChanged += sanityHandler;

            // Stat card (Terry, 2026-12-04): the Backpack/Bank
            // editor shows what the selected gun actually does,
            // computed live from its parts and level — the same
            // engine the Gear Browser card uses. Any part or
            // grade change recomputes it.
            this.PropertyChanged += (sender, e) =>
            {
                if (e.PropertyName != nameof(StatNote) &&
                    e.PropertyName != nameof(ShowGodRoll))
                {
                    this.RefreshStats();
                }
            };
            this.RefreshStats();
        }

        public System.Collections.ObjectModel.ObservableCollection<GearStatLine> StatLines { get; } =
            new System.Collections.ObjectModel.ObservableCollection<GearStatLine>();

        private string _StatNote = string.Empty;

        public string StatNote
        {
            get { return this._StatNote; }
            private set
            {
                if (this._StatNote == value)
                {
                    return;
                }

                this._StatNote = value;
                this.NotifyOfPropertyChange(nameof(StatNote));
            }
        }

        // God-Roll verdict + Apply Best Legal Build (1.4.3):
        // the verdict lives on the stat card and the button
        // under it applies the analyzer's best legal part per
        // slot — the Gear Browser's button, in the editor.
        private GodRollResult _GodRollResult;
        private bool _ShowGodRoll;

        public bool ShowGodRoll
        {
            get { return this._ShowGodRoll; }
            private set
            {
                if (this._ShowGodRoll == value)
                {
                    return;
                }

                this._ShowGodRoll = value;
                this.NotifyOfPropertyChange(nameof(ShowGodRoll));
            }
        }

        public void ApplyBestLegalBuild()
        {
            var result = this._GodRollResult;
            if (result == null || this._IsCustomUnknown == true)
            {
                return;
            }

            foreach (var slot in result.Slots)
            {
                switch (slot.Slot)
                {
                    case "Body":
                        if (this.BodyPart != slot.BestPart) { this.BodyPart = slot.BestPart; }
                        break;
                    case "Grip":
                        if (this.GripPart != slot.BestPart) { this.GripPart = slot.BestPart; }
                        break;
                    case "Barrel":
                        if (this.BarrelPart != slot.BestPart) { this.BarrelPart = slot.BestPart; }
                        break;
                    case "Sight":
                        if (this.SightPart != slot.BestPart) { this.SightPart = slot.BestPart; }
                        break;
                    case "Stock":
                        if (this.StockPart != slot.BestPart) { this.StockPart = slot.BestPart; }
                        break;
                    case "Elemental":
                        if (this.ElementalPart != slot.BestPart) { this.ElementalPart = slot.BestPart; }
                        break;
                    case "Accessory #1":
                        if (this.Accessory1Part != slot.BestPart) { this.Accessory1Part = slot.BestPart; }
                        break;
                    case "Accessory #2":
                        if (this.Accessory2Part != slot.BestPart) { this.Accessory2Part = slot.BestPart; }
                        break;
                    case "Material":
                        if (this.MaterialPart != slot.BestPart) { this.MaterialPart = slot.BestPart; }
                        break;
                }
            }
        }

        // Parts Guide apply (2026-12-06): sets one part slot
        // from the guide through the same setters as the
        // dropdowns, so stats, verdict and dirty marking all
        // refresh the usual way. Out-of-pool parts apply too —
        // the guide shows the hybrid warning, the editor does
        // not block (warn-only rule).
        public void ApplyGuidePart(string slot, string path)
        {
            switch (slot)
            {
                case "Body": this.BodyPart = path; break;
                case "Grip": this.GripPart = path; break;
                case "Barrel": this.BarrelPart = path; break;
                case "Sight": this.SightPart = path; break;
                case "Stock": this.StockPart = path; break;
                case "Elemental": this.ElementalPart = path; break;
                case "Accessory1": this.Accessory1Part = path; break;
                case "Accessory2": this.Accessory2Part = path; break;
                case "Material": this.MaterialPart = path; break;
            }
        }

        private void RefreshStats()
        {
            this.StatLines.Clear();
            this._GodRollResult = null;
            this.ShowGodRoll = false;
            if (this._IsCustomUnknown == true)
            {
                this.StatNote = "Custom/modded gun — no stat card for parts this editor doesn't know.";
                return;
            }

            if (GameModules.Current.HasGearStats == false)
            {
                this.StatNote = "Stat cards for " + GameModules.Current.DisplayName +
                    " are coming in a later update.";
                return;
            }

            try
            {
                var cap = GameModules.Current.LevelCap;
                var grade = this._Weapon.ManufacturerGradeIndex;
                var level = grade < 1 ? 1 : (grade > cap ? cap : grade);
                var overpower = grade > cap ? grade - cap : 0;
                if (overpower > 10)
                {
                    overpower = 10;
                }

                var stats = GearStatEngine.ComputeWeapon(this._Weapon, level, overpower);
                foreach (var line in stats.Lines)
                {
                    this.StatLines.Add(line);
                }

                this.StatNote = stats.Message ?? string.Empty;

                // God-Roll verdict on the card (1.4.3): same
                // analyzer the Gear Browser uses, recomputed on
                // every part change with the rest of the card.
                try
                {
                    var godRoll = GodRollAnalyzer.Analyze(this._Weapon, level, overpower);
                    this._GodRollResult = godRoll;
                    this.ShowGodRoll = godRoll.Slots.Count > 0;
                    foreach (var line in GodRollAnalyzer.ToStatLines(godRoll))
                    {
                        this.StatLines.Add(line);
                    }
                }
                catch (Exception)
                {
                    // A rating failure never takes the stat card
                    // down with it.
                }
            }
            catch (Exception)
            {
                this.StatLines.Clear();
                this.StatNote = "Stats couldn't be computed for this gun.";
            }
        }

        // Added 2026-12-01: a balance outside the game's explicit
        // balance -> category mapping is a modded (custom) weapon. It
        // groups under "Custom Items" and, when its name parts don't
        // resolve, the row shows the raw balance name instead of
        // "Unknown Weapon" so the user can see what they have. The
        // naming/category logic itself lives in SlotDisplay now, so
        // Search Saves shows exactly the names this list shows.
        private bool IsCustomBalance
        {
            get
            {
                return SlotDisplay.IsCustomWeaponBalance(
                    this.Balance, GameModules.Current.Kind);
            }
        }

        private void UpdateDisplayName()
        {
            var name = SlotDisplay.WeaponDisplayName(
                this._Weapon, GameModules.Current.Kind);

            // Safe Load (2026-12-02): mark custom/modded guns in
            // the list so they are recognizable at a glance.
            if (this._IsCustomUnknown == true &&
                string.IsNullOrEmpty(name) == false &&
                name.EndsWith(" (custom)", StringComparison.Ordinal) == false)
            {
                name += " (custom)";
            }

            this.DisplayName = name;
        }

        #region Properties
        public string WeaponType
        {
            get { return this._Weapon.WeaponType; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.WeaponType = value;
                this.NotifyOfPropertyChange(nameof(WeaponType));
                // The list category can come from the type asset (modded
                // balances), so refresh it when the type changes too.
                this.NotifyOfPropertyChange(nameof(DisplayCategory));
                this.NotifyOfPropertyChange(nameof(DisplayCategoryOrder));
                this.BuildBalanceAssets();
                this.UpdateDisplayName();
            }
        }

        public string Balance
        {
            get { return this._Weapon.Balance; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.Balance = value;
                this.NotifyOfPropertyChange(nameof(Balance));
                // The weapon's kind in the list comes from the balance, so
                // tell the list when it changes (e.g. after a sync).
                this.NotifyOfPropertyChange(nameof(DisplayCategory));
                this.NotifyOfPropertyChange(nameof(DisplayCategoryOrder));
                // A custom (unmapped) balance shows its raw name, so
                // the display name follows the balance too.
                this.UpdateDisplayName();
                this.BuildPartAssets();
            }
        }

        public string Manufacturer
        {
            get { return this._Weapon.Manufacturer; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.Manufacturer = value;
                this.NotifyOfPropertyChange(nameof(Manufacturer));
                this.UpdateBalanceWarnings();
            }
        }

        public int ManufacturerGradeIndex
        {
            get { return this._Weapon.ManufacturerGradeIndex; }
            set
            {
                this._Weapon.ManufacturerGradeIndex = value;
                this.NotifyOfPropertyChange(nameof(ManufacturerGradeIndex));
            }
        }

        public string BodyPart
        {
            get { return this._Weapon.BodyPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.BodyPart = value;
                this.NotifyOfPropertyChange(nameof(BodyPart));
                this.UpdateBalanceWarnings();
            }
        }

        public string GripPart
        {
            get { return this._Weapon.GripPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.GripPart = value;
                this.NotifyOfPropertyChange(nameof(GripPart));
                this.UpdateBalanceWarnings();
            }
        }

        public string BarrelPart
        {
            get { return this._Weapon.BarrelPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.BarrelPart = value;
                this.NotifyOfPropertyChange(nameof(BarrelPart));
                // Added 2026-12-01: the barrel feeds the black-rarity
                // verdict, so it recomputes like the other parts.
                this.UpdateBalanceWarnings();
            }
        }

        public string SightPart
        {
            get { return this._Weapon.SightPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.SightPart = value;
                this.NotifyOfPropertyChange(nameof(SightPart));
                this.UpdateBalanceWarnings();
            }
        }

        public string StockPart
        {
            get { return this._Weapon.StockPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.StockPart = value;
                this.NotifyOfPropertyChange(nameof(StockPart));
                this.UpdateBalanceWarnings();
            }
        }

        public string ElementalPart
        {
            get { return this._Weapon.ElementalPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.ElementalPart = value;
                this.NotifyOfPropertyChange(nameof(ElementalPart));
                this.UpdateBalanceWarnings();
            }
        }

        public string Accessory1Part
        {
            get { return this._Weapon.Accessory1Part; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.Accessory1Part = value;
                this.NotifyOfPropertyChange(nameof(Accessory1Part));
                this.UpdateBalanceWarnings();
            }
        }

        public string Accessory2Part
        {
            get { return this._Weapon.Accessory2Part; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.Accessory2Part = value;
                this.NotifyOfPropertyChange(nameof(Accessory2Part));
                this.UpdateBalanceWarnings();
            }
        }

        public string MaterialPart
        {
            get { return this._Weapon.MaterialPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.MaterialPart = value;
                this.NotifyOfPropertyChange(nameof(MaterialPart));
                // Added 2026-12-01: the material feeds the black-rarity
                // verdict, so it recomputes like the other parts.
                this.UpdateBalanceWarnings();
            }
        }

        public string PrefixPart
        {
            get { return this._Weapon.PrefixPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.PrefixPart = value;
                this.NotifyOfPropertyChange(nameof(PrefixPart));
                this.UpdateDisplayName();
            }
        }

        public string TitlePart
        {
            get { return this._Weapon.TitlePart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded gun's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Weapon.TitlePart = value;
                this.NotifyOfPropertyChange(nameof(TitlePart));
                this.UpdateDisplayName();
            }
        }

        public int GameStage
        {
            get { return this._Weapon.GameStage; }
            set
            {
                this._Weapon.GameStage = value;
                this.NotifyOfPropertyChange(nameof(GameStage));
            }
        }

        public int UniqueId
        {
            get { return this._Weapon.UniqueId; }
            set
            {
                this._Weapon.UniqueId = value;
                this.NotifyOfPropertyChange(nameof(UniqueId));
            }
        }

        public int AssetLibrarySetId
        {
            get { return this._Weapon.AssetLibrarySetId; }
            set
            {
                this._Weapon.AssetLibrarySetId = value;
                this.NotifyOfPropertyChange(nameof(AssetLibrarySetId));
            }
        }
        #endregion

        #region Display Properties
        public string AssetLibrarySetName
        {
            get
            {
                if (this.AssetLibrarySetId == 0)
                {
                    return "Base Game";
                }

                var package = InfoManager.DownloadablePackages.Items
                                         .Select(kv => kv.Value)
                                         .FirstOrDefault(dp => dp.Id == this.AssetLibrarySetId);
                if (package == null)
                {
                    return $"(unknown #{this.AssetLibrarySetId})";
                }

                return $"{package.DisplayName} (#{this.AssetLibrarySetId})";
            }
        }

        public virtual string DisplayName
        {
            get { return this._DisplayName; }
            private set
            {
                this._DisplayName = value;
                this.NotifyOfPropertyChange(nameof(DisplayName));
            }
        }

        public bool IsTicked
        {
            get { return this._IsTicked; }
            set
            {
                this._IsTicked = value;
                this.NotifyOfPropertyChange(nameof(IsTicked));
            }
        }

        public virtual string DisplayGroup
        {
            get { return "Weapons"; }
        }

        // Added 2026-11-30 (TJRitz fork): the list groups in two levels —
        // Weapons / Items / Equipped on top, then the kind inside it.
        // DisplayGroupOrder puts Equipped first (0), Weapons (1), Items (2).
        public virtual int DisplayGroupOrder
        {
            get { return 1; }
        }

        // The weapon's kind, from its balance — the balance is the data
        // truth (a gun is an assault rifle because its balance says so,
        // not because the game has seen it). Every game balance is
        // recognized explicitly through WeaponCategoryData, generated
        // from the game data (base chains resolved to each balance's
        // weapon type), so gemstones and every other game weapon land
        // in their real category. A balance outside that mapping is
        // a modded (custom) weapon and groups under "Custom Items"
        // (2026-12-01; it used to fall back through type guessing
        // into "Unknown").
        public virtual string DisplayCategory
        {
            get
            {
                return SlotDisplay.WeaponCategory(
                    this._Weapon, GameModules.Current.Kind);
            }
        }

        public virtual int DisplayCategoryOrder
        {
            get
            {
                return SlotDisplay.WeaponCategoryOrder(
                    this._Weapon, GameModules.Current.Kind);
            }
        }

        #endregion

        #region Assets
        internal static IEnumerable<string> CreateAssetList(IEnumerable<string> items)
        {
            var list = new List<string>()
            {
                "None",
            };

            if (items != null)
            {
                object convert(string str)
                {
                    if (int.TryParse(str, out var value) == true)
                    {
                        return value;
                    }
                    return str;
                }
                list.AddRange(items
                    .Distinct()
                    // Added 2026-11-30 (TJRitz fork): drop real "_None"
                    // parts (SG_Sight_None, ...) - the "None" entry
                    // above already is that choice, and keeping both
                    // shows two identical "None" rows in the drop-down.
                    .Where(s => SanityCheckerSettings.IsNonePart(s) == false)
                    .OrderBy(s => Regex.Split(s.Replace(" ", ""), "([0-9]+)").Select(convert), _AssetListComparer));
            }

            return list;
        }

        // Added 2026-11-30 (TJRitz fork): wrap a flat asset list in a
        // grouped view for the drop-downs, so the long lists show in
        // sections instead of one flat wall. The source is sorted by
        // (group order, group name, path), so the groups come out in
        // their intended order and the items inside each group are
        // alphabetical. Grouping is a PropertyGroupDescription on the
        // item itself (".") with the converter that names the group.
        private static string GroupName(IValueConverter converter, string path)
        {
            return converter.Convert(path, typeof(string), null, CultureInfo.InvariantCulture) as string ?? "Other";
        }

        private static ICollectionView GroupedAssets(IEnumerable<string> assets, IValueConverter converter, Func<string, int> groupOrder)
        {
            var list = assets
                .OrderBy(p => groupOrder(GroupName(converter, p)))
                .ThenBy(p => GroupName(converter, p), StringComparer.Ordinal)
                .ThenBy(p => p, StringComparer.Ordinal)
                .ToList();
            var view = new ListCollectionView(list);
            view.GroupDescriptions.Add(new PropertyGroupDescription(".", converter));
            return view;
        }

        // Nested variant for Balance: family first, rarity inside it.
        private static ICollectionView GroupedAssets(IEnumerable<string> assets, IValueConverter firstConverter, Func<string, int> firstGroupOrder, IValueConverter secondConverter, Func<string, int> secondGroupOrder)
        {
            var list = assets
                .OrderBy(p => firstGroupOrder(GroupName(firstConverter, p)))
                .ThenBy(p => secondGroupOrder(GroupName(secondConverter, p)))
                .ThenBy(p => p, StringComparer.Ordinal)
                .ToList();
            var view = new ListCollectionView(list);
            view.GroupDescriptions.Add(new PropertyGroupDescription(".", firstConverter));
            view.GroupDescriptions.Add(new PropertyGroupDescription(".", secondConverter));
            return view;
        }

        #region Fields
        private ICollectionView _BalanceAssets;
        private IEnumerable<string> _ManufacturerAssets;
        private ICollectionView _BodyPartAssets;
        private ICollectionView _GripPartAssets;
        private ICollectionView _BarrelPartAssets;
        private ICollectionView _SightPartAssets;
        private ICollectionView _StockPartAssets;
        private ICollectionView _ElementalPartAssets;
        private ICollectionView _Accessory1PartAssets;
        private ICollectionView _Accessory2PartAssets;
        private ICollectionView _MaterialPartAssets;

        // Added 2026-11-30 (TJRitz fork): the current balance's own lists,
        // for the "doesn't match the balance" warnings. The drop-down lists
        // above are pooled across the weapon type, so they cannot tell a
        // cross-balance pick from a legal one.
        private List<string> _BalanceManufacturers;
        private List<string> _BalanceBodyParts;
        private List<string> _PooledBodyParts;
        private List<string> _BalanceGripParts;
        private List<string> _PooledGripParts;
        private List<string> _BalanceSightParts;
        private List<string> _PooledSightParts;
        private List<string> _BalanceStockParts;
        private List<string> _PooledStockParts;
        private List<string> _BalanceElementalParts;
        private List<string> _PooledElementalParts;
        private List<string> _BalanceAccessory1Parts;
        private List<string> _PooledAccessory1Parts;
        private List<string> _BalanceAccessory2Parts;
        private List<string> _PooledAccessory2Parts;

        // Added 2026-12-01 (TJRitz fork): the balance's barrel and
        // material lists, plus the type/balance pair verdict, for the
        // whole-slot black-rarity check below. Barrel and material
        // have no pooled list and no per-part warning of their own
        // (their drop-downs are balance-only), but an illegal barrel
        // or material is exactly what makes a hybrid black-rarity, so
        // the verdict needs their lists too.
        private List<string> _BalanceBarrelParts;
        private List<string> _BalanceMaterialParts;
        private bool _TypeBalancePairIllegal;
        private bool _FailsSanityCheck;
        private bool _ManufacturerNotInBalance;
        private bool _BodyPartNotInBalance;
        private bool _GripPartNotInBalance;
        private bool _SightPartNotInBalance;
        private bool _StockPartNotInBalance;
        private bool _ElementalPartNotInBalance;
        private bool _Accessory1PartNotInBalance;
        private bool _Accessory2PartNotInBalance;
        #endregion

        #region Properties
        public ICollectionView WeaponTypeAssets { get; private set; }

        public ICollectionView BalanceAssets
        {
            get { return this._BalanceAssets; }
            private set
            {
                this._BalanceAssets = value;
                this.NotifyOfPropertyChange(nameof(BalanceAssets));
            }
        }

        public IEnumerable<string> ManufacturerAssets
        {
            get { return this._ManufacturerAssets; }
            private set
            {
                this._ManufacturerAssets = value;
                this.NotifyOfPropertyChange(nameof(ManufacturerAssets));
            }
        }

        public ICollectionView BodyPartAssets
        {
            get { return this._BodyPartAssets; }
            private set
            {
                this._BodyPartAssets = value;
                this.NotifyOfPropertyChange(nameof(BodyPartAssets));
            }
        }

        public ICollectionView GripPartAssets
        {
            get { return this._GripPartAssets; }
            private set
            {
                this._GripPartAssets = value;
                this.NotifyOfPropertyChange(nameof(GripPartAssets));
            }
        }

        public ICollectionView BarrelPartAssets
        {
            get { return this._BarrelPartAssets; }
            private set
            {
                this._BarrelPartAssets = value;
                this.NotifyOfPropertyChange(nameof(BarrelPartAssets));
            }
        }

        public ICollectionView SightPartAssets
        {
            get { return this._SightPartAssets; }
            private set
            {
                this._SightPartAssets = value;
                this.NotifyOfPropertyChange(nameof(SightPartAssets));
            }
        }

        public ICollectionView StockPartAssets
        {
            get { return this._StockPartAssets; }
            private set
            {
                this._StockPartAssets = value;
                this.NotifyOfPropertyChange(nameof(StockPartAssets));
            }
        }

        public ICollectionView ElementalPartAssets
        {
            get { return this._ElementalPartAssets; }
            private set
            {
                this._ElementalPartAssets = value;
                this.NotifyOfPropertyChange(nameof(ElementalPartAssets));
            }
        }

        public ICollectionView Accessory1PartAssets
        {
            get { return this._Accessory1PartAssets; }
            private set
            {
                this._Accessory1PartAssets = value;
                this.NotifyOfPropertyChange(nameof(Accessory1PartAssets));
            }
        }

        public ICollectionView Accessory2PartAssets
        {
            get { return this._Accessory2PartAssets; }
            private set
            {
                this._Accessory2PartAssets = value;
                this.NotifyOfPropertyChange(nameof(Accessory2PartAssets));
            }
        }

        public ICollectionView MaterialPartAssets
        {
            get { return this._MaterialPartAssets; }
            private set
            {
                this._MaterialPartAssets = value;
                this.NotifyOfPropertyChange(nameof(MaterialPartAssets));
            }
        }

        // Added 2026-11-30 (TJRitz fork): true when the picked value is
        // legal for the weapon type but not for this weapon's balance.
        // Bound to the warning icons next to the Manufacturer and part rows.
        // False when the sanity checker is disabled.
        public bool ManufacturerNotInBalance
        {
            get { return this._ManufacturerNotInBalance; }
            private set
            {
                if (this._ManufacturerNotInBalance == value)
                {
                    return;
                }

                this._ManufacturerNotInBalance = value;
                this.NotifyOfPropertyChange(nameof(ManufacturerNotInBalance));
            }
        }

        public bool BodyPartNotInBalance
        {
            get { return this._BodyPartNotInBalance; }
            private set
            {
                if (this._BodyPartNotInBalance == value)
                {
                    return;
                }

                this._BodyPartNotInBalance = value;
                this.NotifyOfPropertyChange(nameof(BodyPartNotInBalance));
            }
        }

        public bool GripPartNotInBalance
        {
            get { return this._GripPartNotInBalance; }
            private set
            {
                if (this._GripPartNotInBalance == value)
                {
                    return;
                }

                this._GripPartNotInBalance = value;
                this.NotifyOfPropertyChange(nameof(GripPartNotInBalance));
            }
        }
        public bool SightPartNotInBalance
        {
            get { return this._SightPartNotInBalance; }
            private set
            {
                if (this._SightPartNotInBalance == value)
                {
                    return;
                }

                this._SightPartNotInBalance = value;
                this.NotifyOfPropertyChange(nameof(SightPartNotInBalance));
            }
        }

        public bool StockPartNotInBalance
        {
            get { return this._StockPartNotInBalance; }
            private set
            {
                if (this._StockPartNotInBalance == value)
                {
                    return;
                }

                this._StockPartNotInBalance = value;
                this.NotifyOfPropertyChange(nameof(StockPartNotInBalance));
            }
        }

        public bool ElementalPartNotInBalance
        {
            get { return this._ElementalPartNotInBalance; }
            private set
            {
                if (this._ElementalPartNotInBalance == value)
                {
                    return;
                }

                this._ElementalPartNotInBalance = value;
                this.NotifyOfPropertyChange(nameof(ElementalPartNotInBalance));
            }
        }

        public bool Accessory1PartNotInBalance
        {
            get { return this._Accessory1PartNotInBalance; }
            private set
            {
                if (this._Accessory1PartNotInBalance == value)
                {
                    return;
                }

                this._Accessory1PartNotInBalance = value;
                this.NotifyOfPropertyChange(nameof(Accessory1PartNotInBalance));
            }
        }

        public bool Accessory2PartNotInBalance
        {
            get { return this._Accessory2PartNotInBalance; }
            private set
            {
                if (this._Accessory2PartNotInBalance == value)
                {
                    return;
                }

                this._Accessory2PartNotInBalance = value;
                this.NotifyOfPropertyChange(nameof(Accessory2PartNotInBalance));
            }
        }

        // Added 2026-12-01 (TJRitz fork): the sanity checker's verdict
        // for the whole weapon — true when the checker is on and the
        // weapon is black-rarity: an illegal manufacturer or part for
        // its balance (barrel and material included), or a weapon
        // type/balance pair the game data rejects. Computed in
        // UpdateBalanceWarnings from the same balance lists as the
        // per-part warnings above, so the list highlight is the same
        // verdict the detail view warns from. A custom
        // (modded) balance is not black-rarity — it groups under
        // Custom Items instead — and "None" parts never fail, exactly
        // like the warnings. False when the sanity checker is disabled.
        public bool FailsSanityCheck
        {
            get { return this._FailsSanityCheck; }
            private set
            {
                if (this._FailsSanityCheck == value)
                {
                    return;
                }

                this._FailsSanityCheck = value;
                this.NotifyOfPropertyChange(nameof(FailsSanityCheck));
            }
        }
        #endregion

        private readonly string[] _NoneAssets = new[]
        {
            "None"
        };

        // Added 2026-11-30 (TJRitz fork): recompute the balance warnings.
        // A pick warns when it is not in the current balance's own list;
        // "None" never warns, and there is no warning at all when there is
        // no valid balance to compare against. The Body warning is exclusive
        // with the existing icon: it only fires for a body that IS valid for
        // the weapon type, so the old icon, bound to the pooled list, stays
        // the one that flags bodies from another type or made-up values.
        //
        // Modified 2026-12-01: the per-slot test is the shared
        // SanityCheckerSettings.IsIllegalForBalance, which also treats
        // a stored "_None" part as "no part" (the drop-downs and the
        // old icon's converter already do; without it a no-sight gun
        // whose balance sight list has no Sight_None entry warned as
        // illegal). The whole-slot FailsSanityCheck verdict is computed
        // here too, from the same lists: it drops the pooled-list
        // condition (a part from another weapon type or a made-up
        // value is illegal for the balance whether or not the family
        // pool knows it), adds barrel and material, and adds the
        // type/balance pair verdict from BuildPartAssets.
        private void UpdateBalanceWarnings()
        {
            // Safe Load (2026-12-02): a custom/modded gun is not a
            // sanity failure. Its parts cannot be judged against
            // stock pools, so it carries the custom marker instead
            // of black-rarity warnings — warned about, never
            // "fixed" or deleted.
            if (this._IsCustomUnknown == true)
            {
                this.ManufacturerNotInBalance = false;
                this.BodyPartNotInBalance = false;
                this.GripPartNotInBalance = false;
                this.SightPartNotInBalance = false;
                this.StockPartNotInBalance = false;
                this.ElementalPartNotInBalance = false;
                this.Accessory1PartNotInBalance = false;
                this.Accessory2PartNotInBalance = false;
                this.FailsSanityCheck = false;
                return;
            }

            var enabled = SanityCheckerSettings.IsEnabled;
            this.ManufacturerNotInBalance = enabled &&
                SanityCheckerSettings.IsIllegalForBalance(this.Manufacturer, this._BalanceManufacturers);
            this.BodyPartNotInBalance = enabled &&
                SanityCheckerSettings.IsIllegalForBalance(this.BodyPart, this._BalanceBodyParts) &&
                this._PooledBodyParts != null &&
                this._PooledBodyParts.Contains(this.BodyPart) == true;
            this.GripPartNotInBalance = enabled &&
                SanityCheckerSettings.IsIllegalForBalance(this.GripPart, this._BalanceGripParts) &&
                this._PooledGripParts != null &&
                this._PooledGripParts.Contains(this.GripPart) == true;
            this.SightPartNotInBalance = enabled &&
                SanityCheckerSettings.IsIllegalForBalance(this.SightPart, this._BalanceSightParts) &&
                this._PooledSightParts != null &&
                this._PooledSightParts.Contains(this.SightPart) == true;
            this.StockPartNotInBalance = enabled &&
                SanityCheckerSettings.IsIllegalForBalance(this.StockPart, this._BalanceStockParts) &&
                this._PooledStockParts != null &&
                this._PooledStockParts.Contains(this.StockPart) == true;
            this.ElementalPartNotInBalance = enabled &&
                SanityCheckerSettings.IsIllegalForBalance(this.ElementalPart, this._BalanceElementalParts) &&
                this._PooledElementalParts != null &&
                this._PooledElementalParts.Contains(this.ElementalPart) == true;
            this.Accessory1PartNotInBalance = enabled &&
                SanityCheckerSettings.IsIllegalForBalance(this.Accessory1Part, this._BalanceAccessory1Parts) &&
                this._PooledAccessory1Parts != null &&
                this._PooledAccessory1Parts.Contains(this.Accessory1Part) == true;
            this.Accessory2PartNotInBalance = enabled &&
                SanityCheckerSettings.IsIllegalForBalance(this.Accessory2Part, this._BalanceAccessory2Parts) &&
                this._PooledAccessory2Parts != null &&
                this._PooledAccessory2Parts.Contains(this.Accessory2Part) == true;
            this.FailsSanityCheck = enabled && (
                this._TypeBalancePairIllegal == true ||
                SanityCheckerSettings.IsIllegalForBalance(this.Manufacturer, this._BalanceManufacturers) ||
                SanityCheckerSettings.IsIllegalForBalance(this.BodyPart, this._BalanceBodyParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.GripPart, this._BalanceGripParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.BarrelPart, this._BalanceBarrelParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.SightPart, this._BalanceSightParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.StockPart, this._BalanceStockParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.ElementalPart, this._BalanceElementalParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.Accessory1Part, this._BalanceAccessory1Parts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.Accessory2Part, this._BalanceAccessory2Parts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.MaterialPart, this._BalanceMaterialParts));
        }

        // Added 2026-12-01 (TJRitz fork): is the stored type/balance
        // pair one the game data rejects? A known balance paired with
        // a type it is not suitable for — or with a made-up type path —
        // is black-rarity even when every part happens to fit. A
        // balance the game data does not know is a custom (modded)
        // balance, not black-rarity: it groups under Custom Items and
        // its parts cannot be checked. A blank type or balance is a
        // weapon still being built, so it never fails here.
        private bool ComputeTypeBalancePairIllegal()
        {
            if (string.IsNullOrEmpty(this.Balance) == true ||
                this.Balance == "None" ||
                string.IsNullOrEmpty(this.WeaponType) == true ||
                this.WeaponType == "None")
            {
                return false;
            }

            if (InfoManager.WeaponBalance.TryGetValue(this.Balance, out var balanceDefinition) == false)
            {
                return false;
            }

            if (InfoManager.WeaponTypes.TryGetValue(this.WeaponType, out var weaponType) == false)
            {
                return true;
            }

            return balanceDefinition.IsSuitableFor(weaponType) == false;
        }

        private void BuildBalanceAssets()
        {
            if (InfoManager.WeaponTypes.TryGetValue(this.WeaponType, out var weaponType) == false)
            {
                this.BalanceAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(
                        CreateAssetList(null),
                        this.Balance),
                    new WeaponFamilyGroupConverter(),
                    WeaponFamilyGroupConverter.WeaponFamilyGroupOrder,
                    new BalanceRarityGroupConverter(),
                    BalanceRarityGroupConverter.BalanceRarityGroupOrder);
            }
            else
            {
                this.BalanceAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(
                        CreateAssetList(InfoManager.WeaponBalance.Items
                            .Where(bd => bd.Value.IsSuitableFor(weaponType) == true)
                            .Select(kv => kv.Key)),
                        this.Balance),
                    new WeaponFamilyGroupConverter(),
                    WeaponFamilyGroupConverter.WeaponFamilyGroupOrder,
                    new BalanceRarityGroupConverter(),
                    BalanceRarityGroupConverter.BalanceRarityGroupOrder);
            }

            this.BuildPartAssets();
        }

        private void BuildPartAssets()
        {
            // A type and a balance can each be valid on their own while the
            // pair is illegal (Sync Parts copying a Jakobs type onto a Flakker
            // balance, or a hand-picked type the balance rejects), and Create
            // throws on an illegal pair - so an unsuitable pair falls back to
            // the None+current lists instead of crashing.
            if (InfoManager.WeaponTypes.TryGetValue(this.WeaponType, out var weaponType) == false ||
                this.BalanceAssets.Cast<string>().Contains(this.Balance) == false ||
                InfoManager.WeaponBalance.TryGetValue(this.Balance, out var weaponTypeBalance) == false ||
                this.Balance == "None" ||
                weaponTypeBalance.IsSuitableFor(weaponType) == false)
            {
                this.ManufacturerAssets = SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.Manufacturer);
                this.BodyPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.BodyPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.BodyPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.BodyPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.GripPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.GripPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.BarrelPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.BarrelPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.SightPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.SightPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.StockPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.StockPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.ElementalPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.ElementalPart),
                    new PartElementGroupConverter(),
                    PartElementGroupConverter.PartElementGroupOrder);
                this.Accessory1PartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.Accessory1Part),
                    new AccessoryFamilyGroupConverter(),
                    AccessoryFamilyGroupConverter.AccessoryFamilyGroupOrder);
                this.Accessory2PartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.Accessory2Part),
                    new AccessoryFamilyGroupConverter(),
                    AccessoryFamilyGroupConverter.AccessoryFamilyGroupOrder);
                this.MaterialPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.MaterialPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this._BalanceManufacturers = null;
                this._BalanceBodyParts = null;
                this._PooledBodyParts = null;
                this._BalanceGripParts = null;
                this._PooledGripParts = null;
                this._BalanceSightParts = null;
                this._PooledSightParts = null;
                this._BalanceStockParts = null;
                this._PooledStockParts = null;
                this._BalanceElementalParts = null;
                this._PooledElementalParts = null;
                this._BalanceAccessory1Parts = null;
                this._PooledAccessory1Parts = null;
                this._BalanceAccessory2Parts = null;
                this._PooledAccessory2Parts = null;
                this._BalanceBarrelParts = null;
                this._BalanceMaterialParts = null;
                // Added 2026-12-01: this fallback is also where an
                // illegal type/balance pair lands — record it for the
                // black-rarity verdict (custom balances and blanks
                // compute to false inside the helper).
                this._TypeBalancePairIllegal = this.ComputeTypeBalancePairIllegal();
                this.UpdateBalanceWarnings();
            }
            else
            {
                var balance = weaponTypeBalance.Create(weaponType);

                // Added 2026-11-30 (TJRitz fork): Manufacturer, Body,
                // Grip, Sight, Stock, Elemental and both Accessories are
                // pooled across every balance of this weapon FAMILY, not
                // just the selected balance - Terry wants to pick any
                // part for a gun and let the sanity checker warn about a
                // mismatch instead of locking the list to one balance.
                // Only Barrel and Material stay balance-driven.
                //
                // Family, not type: a type IS its manufacturer in the data
                // (every Vladof assault-rifle balance carries manufacturer
                // Vladof, and so on for all 36 types), so pooling by type
                // could only ever offer the one manufacturer the gun
                // already has. Pooling by family is what offers the other
                // makers of the same weapon.
                var family = PickerBuilder.FamilyNameForPath(weaponType.ResourcePath);
                var familyTypes = new List<WeaponTypeDefinition>();
                if (family != null)
                {
                    foreach (var typeEntry in InfoManager.WeaponTypes.Items)
                    {
                        if (PickerBuilder.FamilyNameForPath(typeEntry.Key) == family)
                        {
                            familyTypes.Add(typeEntry.Value);
                        }
                    }
                }

                if (familyTypes.Count == 0)
                {
                    familyTypes.Add(weaponType);
                }

                var manufacturers = new List<string>();
                var bodyParts = new List<string>();
                var gripParts = new List<string>();
                var sightParts = new List<string>();
                var stockParts = new List<string>();
                var elementalParts = new List<string>();
                var accessory1Parts = new List<string>();
                var accessory2Parts = new List<string>();
                foreach (var familyType in familyTypes)
                {
                    foreach (var kv in InfoManager.WeaponBalance.Items)
                    {
                        if (kv.Value.IsSuitableFor(familyType) == false)
                        {
                            continue;
                        }

                        var pooledBalance = kv.Value.Create(familyType);
                        if (pooledBalance.Manufacturers != null)
                        {
                            manufacturers.AddRange(pooledBalance.Manufacturers);
                        }

                        // Create always hands back a full part collection
                        // (every slot list starts empty, never null), so
                        // no null check is needed here - unlike
                        // Manufacturers above, which really can be null.
                        bodyParts.AddRange(pooledBalance.Parts.BodyParts);
                        gripParts.AddRange(pooledBalance.Parts.GripParts);
                        sightParts.AddRange(pooledBalance.Parts.SightParts);
                        stockParts.AddRange(pooledBalance.Parts.StockParts);
                        elementalParts.AddRange(pooledBalance.Parts.ElementalParts);
                        accessory1Parts.AddRange(pooledBalance.Parts.Accessory1Parts);
                        accessory2Parts.AddRange(pooledBalance.Parts.Accessory2Parts);
                    }
                }
                // The balance's own lists, for the warnings above: the
                // pooled lists cannot tell a cross-balance pick from a
                // legal one. A null Manufacturers list means the balance
                // declares none, so it is treated as empty.
                this._BalanceManufacturers = balance.Manufacturers != null
                    ? new List<string>(balance.Manufacturers)
                    : new List<string>();
                this._BalanceBodyParts = balance.Parts.BodyParts != null
                    ? new List<string>(balance.Parts.BodyParts)
                    : new List<string>();
                this._PooledBodyParts = bodyParts;
                this._BalanceGripParts = balance.Parts.GripParts != null
                    ? new List<string>(balance.Parts.GripParts)
                    : new List<string>();
                this._PooledGripParts = gripParts;
                this._BalanceSightParts = balance.Parts.SightParts != null
                    ? new List<string>(balance.Parts.SightParts)
                    : new List<string>();
                this._PooledSightParts = sightParts;
                this._BalanceStockParts = balance.Parts.StockParts != null
                    ? new List<string>(balance.Parts.StockParts)
                    : new List<string>();
                this._PooledStockParts = stockParts;
                this._BalanceElementalParts = balance.Parts.ElementalParts != null
                    ? new List<string>(balance.Parts.ElementalParts)
                    : new List<string>();
                this._PooledElementalParts = elementalParts;
                this._BalanceAccessory1Parts = balance.Parts.Accessory1Parts != null
                    ? new List<string>(balance.Parts.Accessory1Parts)
                    : new List<string>();
                this._PooledAccessory1Parts = accessory1Parts;
                this._BalanceAccessory2Parts = balance.Parts.Accessory2Parts != null
                    ? new List<string>(balance.Parts.Accessory2Parts)
                    : new List<string>();
                this._PooledAccessory2Parts = accessory2Parts;
                // Added 2026-12-01: barrel/material lists and the pair
                // verdict for FailsSanityCheck. Reaching this branch
                // means the pair is suitable, so the pair verdict is
                // false by construction.
                this._BalanceBarrelParts = balance.Parts.BarrelParts != null
                    ? new List<string>(balance.Parts.BarrelParts)
                    : new List<string>();
                this._BalanceMaterialParts = balance.Parts.MaterialParts != null
                    ? new List<string>(balance.Parts.MaterialParts)
                    : new List<string>();
                this._TypeBalancePairIllegal = false;
                this.ManufacturerAssets = SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(manufacturers), this.Manufacturer);
                this.BodyPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(bodyParts), this.BodyPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.GripPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(gripParts), this.GripPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.BarrelPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.BarrelParts), this.BarrelPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.SightPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(sightParts), this.SightPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.StockPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(stockParts), this.StockPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.ElementalPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(elementalParts), this.ElementalPart),
                    new PartElementGroupConverter(),
                    PartElementGroupConverter.PartElementGroupOrder);
                this.Accessory1PartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(accessory1Parts), this.Accessory1Part),
                    new AccessoryFamilyGroupConverter(),
                    AccessoryFamilyGroupConverter.AccessoryFamilyGroupOrder);
                this.Accessory2PartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(accessory2Parts), this.Accessory2Part),
                    new AccessoryFamilyGroupConverter(),
                    AccessoryFamilyGroupConverter.AccessoryFamilyGroupOrder);
                this.MaterialPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.MaterialParts), this.MaterialPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.UpdateBalanceWarnings();
            }
        }
        #endregion
    }
}
