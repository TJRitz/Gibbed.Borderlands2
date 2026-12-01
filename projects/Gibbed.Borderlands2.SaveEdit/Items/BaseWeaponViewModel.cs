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
using Gibbed.Borderlands2.FileFormats.Items;
using Gibbed.Borderlands2.GameInfo;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal class BaseWeaponViewModel : PropertyChangedBase, IBaseSlotViewModel
    {
        private static readonly EnumerableComparer<object> _AssetListComparer;

        static BaseWeaponViewModel()
        {
            _AssetListComparer = new EnumerableComparer<object>();
        }

        private readonly BaseWeapon _Weapon;
        private string _DisplayName;

        public IPackableSlot BaseSlot
        {
            get { return this._Weapon; }
        }

        public BaseWeaponViewModel(BaseWeapon weapon)
        {
            this._Weapon = weapon ?? throw new ArgumentNullException(nameof(weapon));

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
        }

        private static string GenerateDisplayName(string weaponTypePath, string prefixPartPath, string titlePartPath)
        {
            if (titlePartPath != "None" &&
                InfoManager.WeaponNameParts.TryGetValue(titlePartPath, out var titlePart) == true &&
                string.IsNullOrEmpty(titlePart.Name) == false)
            {
                var text = titlePart.Name;

                if (prefixPartPath != "None" &&
                    InfoManager.WeaponNameParts.TryGetValue(prefixPartPath, out var prefixPart) == true &&
                    string.IsNullOrEmpty(prefixPart.Name) == false)
                {
                    text = prefixPart.Name + " " + text;
                }

                return text;
            }

            return "Unknown Weapon";
        }

        private void UpdateDisplayName()
        {
            this.DisplayName = GenerateDisplayName(this.WeaponType, this.PrefixPart, this.TitlePart);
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
                this._Weapon.WeaponType = value;
                this.NotifyOfPropertyChange(nameof(WeaponType));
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
                this._Weapon.Balance = value;
                this.NotifyOfPropertyChange(nameof(Balance));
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
                this._Weapon.GripPart = value;
                this.NotifyOfPropertyChange(nameof(GripPart));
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
                this._Weapon.BarrelPart = value;
                this.NotifyOfPropertyChange(nameof(BarrelPart));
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
                this._Weapon.SightPart = value;
                this.NotifyOfPropertyChange(nameof(SightPart));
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
                this._Weapon.StockPart = value;
                this.NotifyOfPropertyChange(nameof(StockPart));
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
                this._Weapon.ElementalPart = value;
                this.NotifyOfPropertyChange(nameof(ElementalPart));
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
                this._Weapon.Accessory1Part = value;
                this.NotifyOfPropertyChange(nameof(Accessory1Part));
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
                this._Weapon.Accessory2Part = value;
                this.NotifyOfPropertyChange(nameof(Accessory2Part));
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
                this._Weapon.MaterialPart = value;
                this.NotifyOfPropertyChange(nameof(MaterialPart));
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

        public virtual string DisplayGroup
        {
            get { return "Weapons"; }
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
        private bool _ManufacturerNotInBalance;
        private bool _BodyPartNotInBalance;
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
        // Bound to the warning icon next to the Manufacturer/Body rows.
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
        private void UpdateBalanceWarnings()
        {
            var enabled = SanityCheckerSettings.IsEnabled;
            this.ManufacturerNotInBalance = enabled &&
                this._BalanceManufacturers != null &&
                this.Manufacturer != null &&
                this.Manufacturer != "None" &&
                this._BalanceManufacturers.Contains(this.Manufacturer) == false;
            this.BodyPartNotInBalance = enabled &&
                this._BalanceBodyParts != null &&
                this._PooledBodyParts != null &&
                this.BodyPart != null &&
                this.BodyPart != "None" &&
                this._BalanceBodyParts.Contains(this.BodyPart) == false &&
                this._PooledBodyParts.Contains(this.BodyPart) == true;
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
                this.UpdateBalanceWarnings();
            }
            else
            {
                var balance = weaponTypeBalance.Create(weaponType);

                // Added 2026-11-30 (TJRitz fork): Manufacturer and Body are
                // pooled across every balance of this weapon FAMILY, not just
                // the selected balance - Terry wants to pick any manufacturer
                // or body for a gun and let the sanity checker warn about a
                // mismatch instead of locking the list to one manufacturer.
                // Every other slot stays balance-driven.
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

                        bodyParts.AddRange(pooledBalance.Parts.BodyParts);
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
                this.ManufacturerAssets = SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(manufacturers), this.Manufacturer);
                this.BodyPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(bodyParts), this.BodyPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.GripPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.GripParts), this.GripPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.BarrelPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.BarrelParts), this.BarrelPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.SightPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.SightParts), this.SightPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.StockPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.StockParts), this.StockPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.ElementalPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.ElementalParts), this.ElementalPart),
                    new PartElementGroupConverter(),
                    PartElementGroupConverter.PartElementGroupOrder);
                this.Accessory1PartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.Accessory1Parts), this.Accessory1Part),
                    new AccessoryFamilyGroupConverter(),
                    AccessoryFamilyGroupConverter.AccessoryFamilyGroupOrder);
                this.Accessory2PartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.Accessory2Parts), this.Accessory2Part),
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
