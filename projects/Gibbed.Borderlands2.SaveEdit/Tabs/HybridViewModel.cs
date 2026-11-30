// Added 2026-11-30: Hybrid item builder (TJ Ritz's fork of Gibbed's
// Borderlands 2 Save Editor, zlib license, see LICENSE.txt).
// A hybrid is a weapon built from ANY parts — any type, any balance,
// any manufacturer — with no incorrect-part checker. The checker lives
// only on the Backpack/Bank tabs. Hybrid guns are broken by design.

using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.Linq;
using System.Windows.Data;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats.Items;
using Gibbed.Borderlands2.GameInfo;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(HybridViewModel))]
    internal class HybridViewModel : PropertyChangedBase
    {
        private static readonly Random _UniqueIdRandom = new Random();

        // The weapon being built. Wrapped in a BackpackWeaponViewModel so
        // the display name follows the picked parts live.
        private readonly BackpackWeapon _Weapon;
        private readonly BackpackWeaponViewModel _WeaponViewModel;

        private BackpackViewModel _Backpack;
        private BankViewModel _Bank;
        private ShellViewModel _Shell;

        // Unfiltered part lists: every part in the game, whatever type or
        // balance it belongs to. Built once, lazily, on first use.
        private bool _AssetsBuilt;
        private IEnumerable<string> _WeaponTypeAssets;
        private IEnumerable<string> _BalanceAssets;
        private IEnumerable<string> _ManufacturerAssets;
        private IEnumerable<string> _BodyPartAssets;
        private IEnumerable<string> _GripPartAssets;
        private IEnumerable<string> _BarrelPartAssets;
        private IEnumerable<string> _SightPartAssets;
        private IEnumerable<string> _StockPartAssets;
        private IEnumerable<string> _ElementalPartAssets;
        private IEnumerable<string> _Accessory1PartAssets;
        private IEnumerable<string> _Accessory2PartAssets;
        private IEnumerable<string> _MaterialPartAssets;
        private IEnumerable<string> _PrefixPartAssets;
        private IEnumerable<string> _TitlePartAssets;

        // Grouped views of the long lists: the same assets, shown in the
        // dropdowns in sections by weapon family instead of one flat wall.
        private ICollectionView _WeaponTypeGroupedAssets;
        private ICollectionView _BalanceGroupedAssets;
        private ICollectionView _BodyGroupedAssets;
        private ICollectionView _GripGroupedAssets;
        private ICollectionView _BarrelGroupedAssets;
        private ICollectionView _SightGroupedAssets;
        private ICollectionView _StockGroupedAssets;
        private ICollectionView _ElementalGroupedAssets;
        private ICollectionView _Accessory1GroupedAssets;
        private ICollectionView _Accessory2GroupedAssets;
        private ICollectionView _MaterialGroupedAssets;
        private ICollectionView _PrefixGroupedAssets;
        private ICollectionView _TitleGroupedAssets;

        public HybridViewModel()
        {
            this._Weapon = new BackpackWeapon();
            this._WeaponViewModel = new BackpackWeaponViewModel(this._Weapon);

            // The preview follows the picked parts live.
            this._WeaponViewModel.PropertyChanged += (sender, e) =>
            {
                this.NotifyOfPropertyChange(string.Empty);
            };
        }

        [Import(typeof(BackpackViewModel))]
        public BackpackViewModel Backpack
        {
            get { return this._Backpack; }
            set
            {
                this._Backpack = value;
                this.NotifyOfPropertyChange(nameof(Backpack));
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

        // The weapon being built.
        public BackpackWeaponViewModel Weapon
        {
            get { return this._WeaponViewModel; }
        }

        #region Preview (short names for the picked parts)
        public string TypeName
        {
            get { return ShortPartName(this.Weapon.WeaponType); }
        }

        public string BalanceName
        {
            get { return ShortPartName(this.Weapon.Balance); }
        }

        public string ManufacturerName
        {
            get { return ShortPartName(this.Weapon.Manufacturer); }
        }

        public string BodyPartName
        {
            get { return ShortPartName(this.Weapon.BodyPart); }
        }

        public string GripPartName
        {
            get { return ShortPartName(this.Weapon.GripPart); }
        }

        public string BarrelPartName
        {
            get { return ShortPartName(this.Weapon.BarrelPart); }
        }

        public string SightPartName
        {
            get { return ShortPartName(this.Weapon.SightPart); }
        }

        public string StockPartName
        {
            get { return ShortPartName(this.Weapon.StockPart); }
        }

        public string ElementalPartName
        {
            get { return ShortPartName(this.Weapon.ElementalPart); }
        }

        public string Accessory1PartName
        {
            get { return ShortPartName(this.Weapon.Accessory1Part); }
        }

        public string Accessory2PartName
        {
            get { return ShortPartName(this.Weapon.Accessory2Part); }
        }

        public string MaterialPartName
        {
            get { return ShortPartName(this.Weapon.MaterialPart); }
        }

        public string PrefixPartName
        {
            get { return ShortPartName(this.Weapon.PrefixPart); }
        }

        public string TitlePartName
        {
            get { return ShortPartName(this.Weapon.TitlePart); }
        }

        private static string ShortPartName(string path)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return "—";
            }

            var index = path.LastIndexOf('.');
            if (index >= 0 && index + 1 < path.Length)
            {
                return path.Substring(index + 1);
            }

            return path;
        }
        #endregion

        #region Unfiltered asset lists
        public ICollectionView WeaponTypeAssets
        {
            get
            {
                this.EnsureAssets();
                return this._WeaponTypeGroupedAssets;
            }
        }

        public ICollectionView BalanceAssets
        {
            get
            {
                this.EnsureAssets();
                return this._BalanceGroupedAssets;
            }
        }

        public IEnumerable<string> ManufacturerAssets
        {
            get
            {
                this.EnsureAssets();
                return this._ManufacturerAssets;
            }
        }

        public ICollectionView BodyPartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._BodyGroupedAssets;
            }
        }

        public ICollectionView GripPartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._GripGroupedAssets;
            }
        }

        public ICollectionView BarrelPartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._BarrelGroupedAssets;
            }
        }

        public ICollectionView SightPartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._SightGroupedAssets;
            }
        }

        public ICollectionView StockPartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._StockGroupedAssets;
            }
        }

        public ICollectionView ElementalPartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._ElementalGroupedAssets;
            }
        }

        public ICollectionView Accessory1PartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._Accessory1GroupedAssets;
            }
        }

        public ICollectionView Accessory2PartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._Accessory2GroupedAssets;
            }
        }

        public ICollectionView MaterialPartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._MaterialGroupedAssets;
            }
        }

        public ICollectionView PrefixPartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._PrefixGroupedAssets;
            }
        }

        public ICollectionView TitlePartAssets
        {
            get
            {
                this.EnsureAssets();
                return this._TitleGroupedAssets;
            }
        }

        private void EnsureAssets()
        {
            if (this._AssetsBuilt == true)
            {
                return;
            }
            this._AssetsBuilt = true;

            // Weapon types: every type any balance belongs to.
            this._WeaponTypeAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(InfoManager.WeaponBalance.Items
                    .Where(kv => kv.Value.WeaponType != null)
                    .Select(kv => kv.Value.WeaponType.ResourcePath)),
                this.Weapon.WeaponType);

            // Balances: every balance in the game.
            this._BalanceAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(InfoManager.WeaponBalance.Items
                    .Select(kv => kv.Key)),
                this.Weapon.Balance);

            // Parts and manufacturers: the union over every balance,
            // resolved for the weapon type that balance belongs to.
            var manufacturers = new HashSet<string>();
            var bodies = new HashSet<string>();
            var grips = new HashSet<string>();
            var barrels = new HashSet<string>();
            var sights = new HashSet<string>();
            var stocks = new HashSet<string>();
            var elementals = new HashSet<string>();
            var accessories1 = new HashSet<string>();
            var accessories2 = new HashSet<string>();
            var materials = new HashSet<string>();

            foreach (var balance in InfoManager.WeaponBalance.Items.Select(kv => kv.Value))
            {
                foreach (var weaponType in InfoManager.WeaponTypes.Items.Select(kv => kv.Value))
                {
                    if (balance.IsSuitableFor(weaponType) == false)
                    {
                        continue;
                    }

                    var resolved = balance.Create(weaponType);
                    if (resolved.Manufacturers != null)
                    {
                        manufacturers.UnionWith(resolved.Manufacturers);
                    }

                    if (resolved.Parts == null)
                    {
                        continue;
                    }

                    AddParts(bodies, resolved.Parts.BodyParts);
                    AddParts(grips, resolved.Parts.GripParts);
                    AddParts(barrels, resolved.Parts.BarrelParts);
                    AddParts(sights, resolved.Parts.SightParts);
                    AddParts(stocks, resolved.Parts.StockParts);
                    AddParts(elementals, resolved.Parts.ElementalParts);
                    AddParts(accessories1, resolved.Parts.Accessory1Parts);
                    AddParts(accessories2, resolved.Parts.Accessory2Parts);
                    AddParts(materials, resolved.Parts.MaterialParts);
                }
            }

            this._ManufacturerAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(manufacturers),
                this.Weapon.Manufacturer);
            this._BodyPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(bodies),
                this.Weapon.BodyPart);
            this._GripPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(grips),
                this.Weapon.GripPart);
            this._BarrelPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(barrels),
                this.Weapon.BarrelPart);
            this._SightPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(sights),
                this.Weapon.SightPart);
            this._StockPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(stocks),
                this.Weapon.StockPart);
            this._ElementalPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(elementals),
                this.Weapon.ElementalPart);
            this._Accessory1PartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(accessories1),
                this.Weapon.Accessory1Part);
            this._Accessory2PartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(accessories2),
                this.Weapon.Accessory2Part);
            this._MaterialPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(materials),
                this.Weapon.MaterialPart);

            // Prefix and title: every name part in the game. The normal
            // weapon editor leaves these as free text; the hybrid builder
            // gives them real dropdowns.
            var nameParts = InfoManager.WeaponNameParts.Items.Select(kv => kv.Key);
            this._PrefixPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(nameParts),
                this.Weapon.PrefixPart);
            this._TitlePartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(nameParts),
                this.Weapon.TitlePart);

            // Grouped views for the dropdowns: each long list is shown in
            // sections by weapon family instead of one flat wall.
            this._WeaponTypeGroupedAssets = GroupedAssets(this._WeaponTypeAssets);
            this._BalanceGroupedAssets = GroupedAssets(this._BalanceAssets);
            this._BodyGroupedAssets = GroupedAssets(this._BodyPartAssets);
            this._GripGroupedAssets = GroupedAssets(this._GripPartAssets);
            this._BarrelGroupedAssets = GroupedAssets(this._BarrelPartAssets);
            this._SightGroupedAssets = GroupedAssets(this._SightPartAssets);
            this._StockGroupedAssets = GroupedAssets(this._StockPartAssets);
            this._ElementalGroupedAssets = GroupedAssets(this._ElementalPartAssets);
            this._Accessory1GroupedAssets = GroupedAssets(this._Accessory1PartAssets);
            this._Accessory2GroupedAssets = GroupedAssets(this._Accessory2PartAssets);
            this._MaterialGroupedAssets = GroupedAssets(this._MaterialPartAssets);
            this._PrefixGroupedAssets = GroupedAssets(this._PrefixPartAssets);
            this._TitleGroupedAssets = GroupedAssets(this._TitlePartAssets);
        }

        private static ICollectionView GroupedAssets(IEnumerable<string> assets)
        {
            var view = new ListCollectionView(assets.ToList());
            view.GroupDescriptions.Add(new PropertyGroupDescription(
                ".", new WeaponFamilyGroupConverter()));
            return view;
        }

        /// <summary>
        /// Maps a full asset path to its weapon family, for grouping the
        /// Hybrid dropdowns: GD_Weap_Pistol -> Pistols, GD_Weap_SMG ->
        /// SMGs, GD_Weap_Shotgun -> Shotguns, GD_Weap_SniperRifle(s) ->
        /// Sniper Rifles, GD_Weap_AssaultRifle -> Assault Rifles,
        /// GD_Weap_Launcher(s) -> Launchers. Anything else -> Other.
        /// </summary>
        private sealed class WeaponFamilyGroupConverter : IValueConverter
        {
            public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            {
                var path = value as string;
                if (string.IsNullOrEmpty(path) == true)
                {
                    return "Other";
                }
                if (path == "None")
                {
                    return "None";
                }
                if (path.StartsWith("GD_Weap_Pistol", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return "Pistols";
                }
                if (path.StartsWith("GD_Weap_SMG", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return "SMGs";
                }
                if (path.StartsWith("GD_Weap_Shotgun", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return "Shotguns";
                }
                if (path.StartsWith("GD_Weap_SniperRifle", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return "Sniper Rifles";
                }
                if (path.StartsWith("GD_Weap_AssaultRifle", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return "Assault Rifles";
                }
                if (path.StartsWith("GD_Weap_Launcher", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return "Launchers";
                }
                return "Other";
            }

            public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            {
                throw new NotSupportedException();
            }
        }

        private static void AddParts(HashSet<string> destination, IEnumerable<string> source)
        {
            if (source == null)
            {
                return;
            }

            foreach (var part in source)
            {
                if (part != null)
                {
                    destination.Add(part);
                }
            }
        }
        #endregion

        #region Actions
        public void AddToBackpack()
        {
            if (this.Backpack == null || this.Shell == null || this.Shell.SaveFile == null)
            {
                return;
            }

            var copy = new BackpackWeapon(this._Weapon)
            {
                UniqueId = this.GetFreshUniqueId(),
            };
            var viewModel = new BackpackWeaponViewModel(copy);
            this.Backpack.Slots.Add(viewModel);
            this.Backpack.SelectedSlot = viewModel;
        }

        public void AddToBank()
        {
            if (this.Bank == null || this.Shell == null || this.Shell.SaveFile == null)
            {
                return;
            }

            var viewModel = new BaseWeaponViewModel(new BaseWeapon(this._Weapon));
            this.Bank.Slots.Add(viewModel);
            this.Bank.SelectedSlot = viewModel;
        }

        public void Save()
        {
            if (this.Shell == null)
            {
                return;
            }

            this.Shell.SaveNow();
        }

        public void CopyCode()
        {
            BackpackViewModel.CopyTextToClipboard(
                BackpackViewModel.EncodeSlotToCode(this._Weapon));
        }
        #endregion

        private int GetFreshUniqueId()
        {
            int uniqueId;
            do
            {
                uniqueId = _UniqueIdRandom.Next(int.MinValue, int.MaxValue);
            }
            while (this.Backpack != null &&
                   this.Backpack.Slots.Any(vm => vm.BackpackSlot.UniqueId == uniqueId));
            return uniqueId;
        }
    }
}
