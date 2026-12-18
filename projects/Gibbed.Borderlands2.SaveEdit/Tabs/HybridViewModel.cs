// Added 2026-11-30: Hybrid item builder (TJ Ritz's fork of Gibbed's
// Borderlands 2 Save Editor, zlib license, see LICENSE.txt).
// A hybrid is a weapon built from ANY parts — any type, any balance,
// any manufacturer — with no incorrect-part checker. The checker lives
// only on the Backpack/Bank tabs. Hybrid guns are broken by design.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using Caliburn.Micro;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using TJ.Borderlands.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;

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

        // The item being built. Wrapped in a BackpackItemViewModel so
        // the display name follows the picked parts live. Weapon and
        // item are separate builds: switching the mode keeps both.
        private readonly BackpackItem _Item;
        private readonly BackpackItemViewModel _ItemViewModel;

        // Weapon mode (false) or item mode (true). The Hybrid tab
        // starts on weapons, the way it always has.
        private bool _IsItemMode;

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
        // dropdowns in sections instead of one flat wall. Each list groups
        // by its own key: type/prefix/title by weapon family, balance by
        // family then rarity, body/grip/barrel/sight/stock/material by
        // manufacturer, elemental by element, accessories by stem.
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
        private ICollectionView _ManufacturerGroupedAssets;

        // Unfiltered item part lists: every part in the game, whatever
        // item or balance it belongs to. Built once, lazily, on first
        // use — the same shape as the weapon lists above.
        private bool _ItemAssetsBuilt;
        private IEnumerable<string> _ItemTypeAssets;
        private IEnumerable<string> _ItemBalanceAssets;
        private IEnumerable<string> _ItemManufacturerAssets;
        private IEnumerable<string> _ItemAlphaPartAssets;
        private IEnumerable<string> _ItemBetaPartAssets;
        private IEnumerable<string> _ItemGammaPartAssets;
        private IEnumerable<string> _ItemDeltaPartAssets;
        private IEnumerable<string> _ItemEpsilonPartAssets;
        private IEnumerable<string> _ItemZetaPartAssets;
        private IEnumerable<string> _ItemEtaPartAssets;
        private IEnumerable<string> _ItemThetaPartAssets;
        private IEnumerable<string> _ItemMaterialPartAssets;
        private IEnumerable<string> _ItemPrefixPartAssets;
        private IEnumerable<string> _ItemTitlePartAssets;

        // Grouped views of the item lists: the item dropdown groups by
        // category; the balance dropdown by the category of the item
        // it covers; Alpha-Theta by functional family; Material by
        // manufacturer; Prefix/Title by Prefix/Title.
        private ICollectionView _ItemTypeGroupedAssets;
        private ICollectionView _ItemBalanceGroupedAssets;
        private ICollectionView _ItemAlphaGroupedAssets;
        private ICollectionView _ItemBetaGroupedAssets;
        private ICollectionView _ItemGammaGroupedAssets;
        private ICollectionView _ItemDeltaGroupedAssets;
        private ICollectionView _ItemEpsilonGroupedAssets;
        private ICollectionView _ItemZetaGroupedAssets;
        private ICollectionView _ItemEtaGroupedAssets;
        private ICollectionView _ItemThetaGroupedAssets;
        private ICollectionView _ItemMaterialGroupedAssets;
        private ICollectionView _ItemPrefixGroupedAssets;
        private ICollectionView _ItemTitleGroupedAssets;
        private ICollectionView _ItemManufacturerGroupedAssets;

        // Universal pools (Terry, 2026-12-04): EVERY dropdown in
        // the hybrid builder offers EVERY asset in the game -
        // weapon types, balances, manufacturers, every part of
        // every kind, prefixes and titles - because real hybrids
        // stack parts across kinds (barrels in grip slots,
        // accessories stacked on accessories). The lists stay
        // navigable by grouping on asset KIND with the field's
        // own kind pinned first, plus a type-to-search filter in
        // the view. These maps record each asset's native kind.
        private static readonly Dictionary<string, string> _WeaponAssetKinds =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _ItemAssetKinds =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private IEnumerable<string> _UniversalWeaponAssets;
        private IEnumerable<string> _UniversalWeaponAssetsNoNames;
        private IEnumerable<string> _UniversalItemAssets;
        private IEnumerable<string> _UniversalItemAssetsNoNames;

        internal static string AssetKindOf(string path)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return null;
            }

            string kind;
            if (_WeaponAssetKinds.TryGetValue(path, out kind) == true)
            {
                return kind;
            }

            if (_ItemAssetKinds.TryGetValue(path, out kind) == true)
            {
                return kind;
            }

            return null;
        }

        internal static bool IsHybridPick(string path, string nativeKind)
        {
            var kind = AssetKindOf(path);
            return kind != null &&
                   string.Equals(kind, nativeKind, StringComparison.Ordinal) == false;
        }

        private static void RecordKind(
            Dictionary<string, string> kinds,
            IEnumerable<string> paths,
            string kind)
        {
            if (paths == null)
            {
                return;
            }

            foreach (var path in paths)
            {
                if (string.IsNullOrEmpty(path) == true || path == "None")
                {
                    continue;
                }

                if (kinds.ContainsKey(path) == false)
                {
                    kinds[path] = kind;
                }
            }
        }

        public HybridViewModel()
        {
            this._Weapon = new BackpackWeapon();
            this._WeaponViewModel = new BackpackWeaponViewModel(this._Weapon);

            // The preview follows the picked parts live.
            this._WeaponViewModel.PropertyChanged += (sender, e) =>
            {
                this.NotifyOfPropertyChange(string.Empty);
            };

            this._Item = new BackpackItem();
            this._ItemViewModel = new BackpackItemViewModel(this._Item);

            // The preview follows the picked parts live.
            this._ItemViewModel.PropertyChanged += (sender, e) =>
            {
                this.NotifyOfPropertyChange(string.Empty);
            };

            this.EnsureBuildsLoaded();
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

        [Import(typeof(InventoryExtrasViewModel))]
        public InventoryExtrasViewModel Extras { get; set; }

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

        // The item being built.
        public BackpackItemViewModel Item
        {
            get { return this._ItemViewModel; }
        }

        // True while the Hybrid tab is building an item instead of a
        // weapon. Opening an item in Hybrid (Open in Hybrid Editor)
        // turns this on; opening a weapon turns it off. The mode
        // radio buttons in the tab bind here two-way.
        public bool IsItemMode
        {
            get { return this._IsItemMode; }
            set
            {
                if (this._IsItemMode == value)
                {
                    return;
                }

                this._IsItemMode = value;
                this.NotifyOfPropertyChange(nameof(IsItemMode));
                this.NotifyOfPropertyChange(nameof(IsWeaponMode));
            }
        }

        public bool IsWeaponMode
        {
            get { return this._IsItemMode == false; }
            set { this.IsItemMode = value == false; }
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

        // What each picked part does, for the preview panel
        // (Terry, 2026-12-04): the part rows say their effects
        // in plain percentages, same describer as the dropdowns.
        public string BodyPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Weapon.BodyPart); }
        }

        public string GripPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Weapon.GripPart); }
        }

        public string BarrelPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Weapon.BarrelPart); }
        }

        public string SightPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Weapon.SightPart); }
        }

        public string StockPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Weapon.StockPart); }
        }

        public string ElementalPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Weapon.ElementalPart); }
        }

        public string Accessory1PartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Weapon.Accessory1Part); }
        }

        public string Accessory2PartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Weapon.Accessory2Part); }
        }

        public string MaterialPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Weapon.MaterialPart); }
        }

        // Friendly name for a picked part (the preview uses this, so
        // it shows "Dahl Assault Rifle" instead of the asset path).
        // Null or "None" stays the "—" the preview has always shown.
        private static string ShortPartName(string path)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return "—";
            }

            return FriendlyPartName(path);
        }
        #endregion

        #region Preview (item — short names for the picked parts)
        public string ItemTypeName
        {
            get { return ShortPartName(this.Item.Item); }
        }

        public string ItemBalanceName
        {
            get { return ShortPartName(this.Item.Balance); }
        }

        public string ItemManufacturerName
        {
            get { return ShortPartName(this.Item.Manufacturer); }
        }

        public string AlphaPartName
        {
            get { return ShortPartName(this.Item.AlphaPart); }
        }

        public string BetaPartName
        {
            get { return ShortPartName(this.Item.BetaPart); }
        }

        public string GammaPartName
        {
            get { return ShortPartName(this.Item.GammaPart); }
        }

        public string DeltaPartName
        {
            get { return ShortPartName(this.Item.DeltaPart); }
        }

        public string EpsilonPartName
        {
            get { return ShortPartName(this.Item.EpsilonPart); }
        }

        public string ZetaPartName
        {
            get { return ShortPartName(this.Item.ZetaPart); }
        }

        public string EtaPartName
        {
            get { return ShortPartName(this.Item.EtaPart); }
        }

        public string ThetaPartName
        {
            get { return ShortPartName(this.Item.ThetaPart); }
        }

        public string ItemMaterialPartName
        {
            get { return ShortPartName(this.Item.MaterialPart); }
        }

        public string ItemPrefixPartName
        {
            get { return ShortPartName(this.Item.PrefixPart); }
        }

        public string ItemTitlePartName
        {
            get { return ShortPartName(this.Item.TitlePart); }
        }

        public string AlphaPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Item.AlphaPart); }
        }

        public string BetaPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Item.BetaPart); }
        }

        public string GammaPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Item.GammaPart); }
        }

        public string DeltaPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Item.DeltaPart); }
        }

        public string EpsilonPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Item.EpsilonPart); }
        }

        public string ZetaPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Item.ZetaPart); }
        }

        public string EtaPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Item.EtaPart); }
        }

        public string ThetaPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Item.ThetaPart); }
        }

        public string ItemMaterialPartEffects
        {
            get { return GearStatEngine.DescribePartEffects(this.Item.MaterialPart); }
        }
        #endregion

        #region Friendly part names (display names for the dropdowns)
        // Real display names in the fork's data, and what covers what:
        // - WeaponNameParts has the real in-game word for every prefix
        //   and title ("Mama", "Callipeen", "World Burn", ...).
        // - WeaponTypes has the real class name for every weapon type
        //   ("Assault Rifle", "Sub-Machine Gun", ...); the manufacturer
        //   (or unique name) comes from the path, so "Dahl Assault
        //   Rifle" and "Peak Opener Assault Rifle" stay distinct.
        // - Balances and parts have NO display name in the data, so
        //   those are prettified from the path itself (see below).
        // FriendlyPartName never throws and never returns null: unknown
        // shapes fall back to the raw last segment of the path.

        // Leading tokens stripped from part names: the part-kind code
        // and slot ("SR_Barrel_Dahl" -> "Dahl", "AR_Accessory_Bayonet_1"
        // -> "Bayonet 1", "Mat_Jakobs_5_Brothers" -> "Jakobs 5 Brothers",
        // "L_Barrel_Torgue_WorldBurn" -> "Torgue World Burn").
        private static readonly HashSet<string> _PartKindTokens =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "AR", "SR", "SG", "SMG", "RL", "L",
                "WT", "WeaponType",
                "Body", "Grip", "Barrel", "Sight", "Stock",
                "Accessory", "Material", "Mat", "Elemental",
                "Pistol", "Sniper", "Sniperl", "Shotgun", "Launcher",
                "BottomSpike", "Blades", "Claw", "Dynamite", "Exhaust",
            };

        // Parent segments that mark a path as a part even when its last
        // segment does not start with a part-kind token (e.g. the
        // Buzzaxe and Seraph barrels, "Sage_HarpoonGun_Barrel").
        // No balance in the data has one of these as its parent.
        private static readonly HashSet<string> _PartSlotParents =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Body", "Grip", "Barrel", "Sight", "Stock",
                "Accessory", "elemental", "ManufacturerMaterials",
                "Exhaust",
            };

        // Slot words a part's last segment can end in, or follow its
        // class code ("AR_Barrel_Dahl", "RL_Sight_Bandit").
        private static readonly HashSet<string> _PartSlotTokens =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Body", "Grip", "Barrel", "Sight", "Stock",
                "Accessory", "Elemental",
            };

        // Class codes that start a part's last segment.
        private static readonly HashSet<string> _PartClassTokens =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "AR", "SR", "SG", "SMG", "RL", "L",
                "Sniper", "Sniperl", "Pistol", "Shotgun",
            };

        // First tokens of the Buzzaxe's odd parts ("Blades_Buzzaxe",
        // "Grip_Buzzaxe", "BottomSpike_Buzzaxe", ...).
        private static readonly HashSet<string> _BuzzaxePartTokens =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Grip", "BottomSpike", "Blades", "Claw", "Dynamite",
            };

        // Leading tokens dropped from non-part names ("WT_Dahl_..." ->
        // "Dahl ...", "Title__SniperRifle" -> "Sniper Rifle").
        private static readonly HashSet<string> _LeadingDropTokens =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "WT", "WeaponType", "Title", "Prefix", "Weapon",
            };

        // Trailing tokens dropped from non-part names (raid balances
        // end in "_Balance", one in "_Balance_NODROP").
        private static readonly HashSet<string> _TrailingDropTokens =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Balance", "NODROP",
            };

        // Class codes expanded at the start of a balance name
        // ("SG_Torgue_7_..." -> "Shotgun Torgue 7 ...").
        private static readonly Dictionary<string, string[]> _ClassExpansions =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "AR", new[] { "Assault", "Rifle" } },
                { "SG", new[] { "Shotgun" } },
                { "SR", new[] { "Sniper", "Rifle" } },
                { "RL", new[] { "Rocket", "Launcher" } },
                { "SMG", new[] { "Sub-Machine", "Gun" } },
                { "Sniper", new[] { "Sniper", "Rifle" } },
            };

        // Friendly name -> asset path, for text typed into a box. Only
        // names that belong to exactly one path resolve; a name shared
        // by several parts (e.g. "Dahl" — a body, a grip, a barrel...)
        // never guesses a path. Populated from the dropdown lists in
        // EnsureAssets.
        private static readonly Dictionary<string, string> _DisplayNameToPath =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _AmbiguousDisplayNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _KnownPaths =
            new HashSet<string>(StringComparer.Ordinal);

        internal static string FriendlyPartName(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return string.Empty;
            }

            if (path == "None")
            {
                return "None";
            }

            // Real in-game names first: prefix/title words.
            if (InfoManager.WeaponNameParts.TryGetValue(path, out var namePart) == true &&
                string.IsNullOrEmpty(namePart.Name) == false)
            {
                return namePart.Name;
            }

            // Real in-game names for weapon types: the type's own name
            // plus the manufacturer (or unique name) from the path.
            if (InfoManager.WeaponTypes.TryGetValue(path, out var weaponType) == true &&
                string.IsNullOrEmpty(weaponType.Name) == false)
            {
                return FriendlyWeaponTypeName(path, weaponType.Name);
            }

            // Real in-game names for items: the item's own name ("The
            // Bee", "Orb Shield") and the prefix/title words
            // ("Corrosive Cloud", "Tesla"). The Backpack/Bank item
            // editor shows these through the same converter, so it
            // gets real names here too instead of prettified paths.
            if (InfoManager.ItemNameParts.TryGetValue(path, out var itemNamePart) == true &&
                string.IsNullOrEmpty(itemNamePart.Name) == false)
            {
                return itemNamePart.Name;
            }

            if (InfoManager.Items.TryGetValue(path, out var itemDef) == true &&
                string.IsNullOrEmpty(itemDef.Name) == false)
            {
                return itemDef.Name;
            }

            return FriendlyNameFromPath(path);
        }

        // A display name is only shown for a path the dropdowns actually
        // contain. That keeps half-typed or pasted text exact while the
        // user is still typing it: a partial path must not be rewritten
        // into friendly words mid-keystroke. The registry is built
        // once for the whole app (see EnsureDisplayNameRegistry):
        // the Backpack/Bank dropdowns use this converter too, so
        // their paths must be registered even if the Hybrid tab was
        // never opened.
        internal static bool IsKnownPath(string path)
        {
            EnsureDisplayNameRegistry();
            return _KnownPaths.Contains(path);
        }

        internal static void RegisterDisplayName(string path)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return;
            }

            _KnownPaths.Add(path);

            RegisterName(FriendlyPartName(path), path);

            // A typed name with the " — DLC" suffix resolves too.
            var withDlc = PickerBuilder.FriendlyPartNameWithDlc(path);
            if (string.IsNullOrEmpty(withDlc) == false &&
                string.Equals(withDlc, FriendlyPartName(path), StringComparison.Ordinal) == false)
            {
                RegisterName(withDlc, path);
            }
        }

        private static void RegisterName(string displayName, string path)
        {
            if (string.IsNullOrEmpty(displayName) == true)
            {
                return;
            }

            if (_AmbiguousDisplayNames.Contains(displayName) == true)
            {
                return;
            }

            if (_DisplayNameToPath.TryGetValue(displayName, out var existing) == true)
            {
                if (existing != path)
                {
                    _DisplayNameToPath.Remove(displayName);
                    _AmbiguousDisplayNames.Add(displayName);
                }

                return;
            }

            _DisplayNameToPath.Add(displayName, path);
        }

        internal static bool TryResolveDisplayName(string displayName, out string path)
        {
            if (string.IsNullOrEmpty(displayName) == true)
            {
                path = null;
                return false;
            }

            EnsureDisplayNameRegistry();
            return _DisplayNameToPath.TryGetValue(displayName, out path);
        }

        // The display-name registry for the whole app, built once on
        // first use: every path any dropdown can show — all weapon
        // and item types, all balances, the union of every part list
        // (weapons and items), and every name part. The Hybrid tab's
        // own registration covers only its lists; the Backpack/Bank
        // dropdowns are per-weapon/per-item subsets of these same
        // unions, so one build covers them all. The flag is set
        // before the build so a nested lookup cannot re-enter it.
        private static bool _DisplayNameRegistryBuilt;

        // Phase 1: friendly names are per-game; rebuild the
        // registry when the active game changes.
        private static GameKind? _RegistryGame;

        internal static void EnsureDisplayNameRegistry()
        {
            if (_DisplayNameRegistryBuilt == true &&
                _RegistryGame == GameModules.Current.Kind)
            {
                return;
            }

            _DisplayNameRegistryBuilt = true;
            _RegistryGame = GameModules.Current.Kind;
            _DisplayNameToPath.Clear();
            _AmbiguousDisplayNames.Clear();
            _KnownPaths.Clear();

            foreach (var type in InfoManager.WeaponTypes.Items.Select(kv => kv.Key))
            {
                RegisterDisplayName(type);
            }

            foreach (var balance in InfoManager.WeaponBalance.Items.Select(kv => kv.Key))
            {
                RegisterDisplayName(balance);
            }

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

            foreach (var asset in manufacturers
                .Concat(bodies).Concat(grips).Concat(barrels)
                .Concat(sights).Concat(stocks).Concat(elementals)
                .Concat(accessories1).Concat(accessories2).Concat(materials))
            {
                RegisterDisplayName(asset);
            }

            foreach (var namePart in InfoManager.WeaponNameParts.Items.Select(kv => kv.Key))
            {
                RegisterDisplayName(namePart);
            }

            foreach (var item in InfoManager.Items.Items.Select(kv => kv.Key))
            {
                RegisterDisplayName(item);
            }

            foreach (var balance in InfoManager.ItemBalance.Items.Select(kv => kv.Key))
            {
                RegisterDisplayName(balance);
            }

            var alpha = new HashSet<string>();
            var beta = new HashSet<string>();
            var gamma = new HashSet<string>();
            var delta = new HashSet<string>();
            var epsilon = new HashSet<string>();
            var zeta = new HashSet<string>();
            var eta = new HashSet<string>();
            var theta = new HashSet<string>();
            var itemMaterials = new HashSet<string>();

            foreach (var balance in InfoManager.ItemBalance.Items.Select(kv => kv.Value))
            {
                foreach (var item in PickerBuilder.ResolveItemPaths(balance))
                {
                    if (InfoManager.Items.TryGetValue(item, out var itemDef) == false)
                    {
                        continue;
                    }

                    ItemBalanceDefinition resolved;
                    try
                    {
                        resolved = balance.Create(itemDef);
                    }
                    catch (ResourceNotFoundException)
                    {
                        continue;
                    }

                    if (resolved.Manufacturers != null)
                    {
                        manufacturers.UnionWith(resolved.Manufacturers);
                    }

                    if (resolved.Parts == null)
                    {
                        continue;
                    }

                    AddParts(alpha, resolved.Parts.AlphaParts);
                    AddParts(beta, resolved.Parts.BetaParts);
                    AddParts(gamma, resolved.Parts.GammaParts);
                    AddParts(delta, resolved.Parts.DeltaParts);
                    AddParts(epsilon, resolved.Parts.EpsilonParts);
                    AddParts(zeta, resolved.Parts.ZetaParts);
                    AddParts(eta, resolved.Parts.EtaParts);
                    AddParts(theta, resolved.Parts.ThetaParts);
                    AddParts(itemMaterials, resolved.Parts.MaterialParts);
                }
            }

            foreach (var asset in manufacturers
                .Concat(alpha).Concat(beta).Concat(gamma)
                .Concat(delta).Concat(epsilon).Concat(zeta)
                .Concat(eta).Concat(theta).Concat(itemMaterials))
            {
                RegisterDisplayName(asset);
            }

            foreach (var namePart in InfoManager.ItemNameParts.Items.Select(kv => kv.Key))
            {
                RegisterDisplayName(namePart);
            }
        }

        // "GD_Weap_AssaultRifle.A_Weapons.WT_Dahl_AssaultRifle" +
        // "Assault Rifle" -> "Dahl Assault Rifle";
        // "GD_Weap_SMG.A_Weapons.WT_SMG_Dahl" + "Sub-Machine Gun" ->
        // "Dahl Sub-Machine Gun" (the class word is last there);
        // "GD_Anemone_Weapons.AssaultRifle.PeakOpener.WT_PeakOpener" +
        // "Assault Rifle" -> "Peak Opener Assault Rifle".
        private static string FriendlyWeaponTypeName(string path, string typeName)
        {
            var tokens = SplitTokens(LastSegment(path));
            if (tokens.Count > 0 &&
                (string.Equals(tokens[0], "WT", StringComparison.OrdinalIgnoreCase) == true ||
                 string.Equals(tokens[0], "WeaponType", StringComparison.OrdinalIgnoreCase) == true))
            {
                tokens.RemoveAt(0);
            }

            var typeWords = typeName.Split(
                new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
            var initials = new StringBuilder();
            foreach (var word in typeWords)
            {
                initials.Append(word[0]);
            }

            var prefixWords = new List<string>();
            foreach (var token in tokens)
            {
                if (IsTypeWord(token, typeWords, initials.ToString()) == true)
                {
                    continue;
                }

                prefixWords.Add(SplitCamelCase(token));
            }

            if (prefixWords.Count == 0)
            {
                return typeName;
            }

            return string.Join(" ", prefixWords) + " " + typeName;
        }

        // A token belongs to the type name when it is the type's
        // initials ("SMG" for "Sub-Machine Gun") or its words are a
        // leading run of the type's words ("Sniper" of "Sniper Rifle",
        // "AssaultRifle" of "Assault Rifle").
        private static bool IsTypeWord(string token, string[] typeWords, string initials)
        {
            if (string.Equals(token, initials, StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }

            var words = SplitCamelCase(token).Split(
                new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0 || words.Length > typeWords.Length)
            {
                return false;
            }

            for (var i = 0; i < words.Length; i++)
            {
                if (string.Equals(words[i], typeWords[i], StringComparison.OrdinalIgnoreCase) == false)
                {
                    return false;
                }
            }

            return true;
        }

        // Friendly name from the path alone, for balances and parts
        // (no display names exist for those in the data). Parts lose
        // their kind/slot prefixes ("SR_Body_Hyperion_2" ->
        // "Hyperion 2"); balances keep their class word, expanded
        // ("SG_Torgue_7_..." -> "Shotgun Torgue 7 ...",
        // "Sniper_Jakobs_4_VeryRare" -> "Sniper Rifle Jakobs 4 Very
        // Rare"). Never throws; unknown shapes fall back to the raw
        // last segment.
        private static string FriendlyNameFromPath(string path)
        {
            var last = LastSegment(path);
            var parent = ParentSegment(path);
            var tokens = SplitTokens(last);
            if (tokens.Count == 0)
            {
                return last;
            }

            var words = new List<string>();
            if (IsPartPath(last, parent) == true)
            {
                var index = 0;
                while (index < tokens.Count &&
                       _PartKindTokens.Contains(tokens[index]) == true)
                {
                    index++;
                }

                if (index > 0 && index < tokens.Count)
                {
                    tokens.RemoveRange(0, index);
                }

                foreach (var token in tokens)
                {
                    words.Add(SplitCamelCase(token));
                }
            }
            else
            {
                var index = 0;
                while (index < tokens.Count &&
                       _LeadingDropTokens.Contains(tokens[index]) == true)
                {
                    index++;
                }

                if (index > 0 && index < tokens.Count)
                {
                    tokens.RemoveRange(0, index);
                }

                while (tokens.Count > 1 &&
                       _TrailingDropTokens.Contains(tokens[tokens.Count - 1]) == true)
                {
                    tokens.RemoveAt(tokens.Count - 1);
                }

                for (var i = 0; i < tokens.Count; i++)
                {
                    if (i == 0 &&
                        _ClassExpansions.TryGetValue(tokens[i], out var expansion) == true)
                    {
                        words.AddRange(expansion);
                    }
                    else
                    {
                        words.Add(SplitCamelCase(tokens[i]));
                    }
                }
            }

            var result = string.Join(" ", words).Trim();
            return string.IsNullOrEmpty(result) == true ? last : result;
        }

        private static bool IsPartPath(string lastSegment, string parentSegment)
        {
            var tokens = SplitTokens(lastSegment);
            if (tokens.Count == 0)
            {
                return false;
            }

            // The part lives under a slot folder ("...Barrel....",
            // "...ManufacturerMaterials....", "...Exhaust....").
            if (_PartSlotParents.Contains(parentSegment) == true)
            {
                return true;
            }

            // ... or its last segment ends in a slot word
            // ("Sage_HarpoonGun_Barrel", "Orchid_Boss_Ahab_Barrel").
            if (_PartSlotTokens.Contains(tokens[tokens.Count - 1]) == true)
            {
                return true;
            }

            // ... or it starts with "Mat_"/"Material_".
            var firstToken = tokens[0];
            if (string.Equals(firstToken, "Mat", StringComparison.OrdinalIgnoreCase) == true ||
                string.Equals(firstToken, "Material", StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }

            // ... or it is a class code plus a slot word
            // ("AR_Barrel_Dahl", "RL_Sight_Bandit",
            // "Pistol_Elemental_Fire"). Balances share the class codes
            // but never follow them with a slot word, which is what
            // tells the two apart.
            if (tokens.Count >= 2 &&
                _PartClassTokens.Contains(firstToken) == true &&
                _PartSlotTokens.Contains(tokens[1]) == true)
            {
                return true;
            }

            // ... or it is one of the Buzzaxe's odd parts.
            if (_BuzzaxePartTokens.Contains(firstToken) == true)
            {
                return true;
            }

            if (string.Equals(parentSegment, "Buzzaxe", StringComparison.OrdinalIgnoreCase) == true &&
                string.Equals(lastSegment, "Buzzaxe", StringComparison.OrdinalIgnoreCase) == false)
            {
                return true;
            }

            return false;
        }

        private static string LastSegment(string path)
        {
            var index = path.LastIndexOf('.');
            if (index >= 0 && index + 1 < path.Length)
            {
                return path.Substring(index + 1);
            }

            return path;
        }

        private static string ParentSegment(string path)
        {
            var last = path.LastIndexOf('.');
            if (last <= 0)
            {
                return string.Empty;
            }

            var previous = path.LastIndexOf('.', last - 1);
            if (previous < 0)
            {
                return path.Substring(0, last);
            }

            return path.Substring(previous + 1, last - previous - 1);
        }

        private static List<string> SplitTokens(string segment)
        {
            var tokens = new List<string>();
            foreach (var token in segment.Split(
                new[] { '_' }, StringSplitOptions.RemoveEmptyEntries))
            {
                tokens.Add(token);
            }

            return tokens;
        }

        // "AssaultRifle" -> "Assault Rifle", "VeryRare" -> "Very Rare",
        // "Bayonet1" -> "Bayonet 1". All-caps tokens ("SMG", "DD")
        // and single words pass through unchanged.
        private static string SplitCamelCase(string token)
        {
            if (string.IsNullOrEmpty(token) == true)
            {
                return token;
            }

            var result = new StringBuilder(token.Length + 4);
            for (var i = 0; i < token.Length; i++)
            {
                var c = token[i];
                if (i > 0)
                {
                    var previous = token[i - 1];
                    if (((char.IsLower(previous) == true || char.IsDigit(previous) == true) &&
                         char.IsUpper(c) == true) ||
                        (char.IsLetter(previous) == true && char.IsDigit(c) == true) ||
                        (char.IsDigit(previous) == true && char.IsLetter(c) == true))
                    {
                        result.Append(' ');
                    }
                }

                result.Append(c);
            }

            return result.ToString();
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

        public ICollectionView ManufacturerAssets
        {
            get
            {
                this.EnsureAssets();
                return this._ManufacturerGroupedAssets;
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

            // The saved-builds list follows the active game.
            this.EnsureBuildsLoaded();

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
            // Every part slot gets the ENTIRE weapon part pool, not
            // just its own slot's parts: Hybrid is the no-checker
            // builder, so any part can go in any slot. The grouped
            // views below keep it navigable.
            var parts = new HashSet<string>();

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

                    AddParts(parts, resolved.Parts.BodyParts);
                    RecordKind(_WeaponAssetKinds, resolved.Parts.BodyParts, "Body");
                    AddParts(parts, resolved.Parts.GripParts);
                    RecordKind(_WeaponAssetKinds, resolved.Parts.GripParts, "Grip");
                    AddParts(parts, resolved.Parts.BarrelParts);
                    RecordKind(_WeaponAssetKinds, resolved.Parts.BarrelParts, "Barrel");
                    AddParts(parts, resolved.Parts.SightParts);
                    RecordKind(_WeaponAssetKinds, resolved.Parts.SightParts, "Sight");
                    AddParts(parts, resolved.Parts.StockParts);
                    RecordKind(_WeaponAssetKinds, resolved.Parts.StockParts, "Stock");
                    AddParts(parts, resolved.Parts.ElementalParts);
                    RecordKind(_WeaponAssetKinds, resolved.Parts.ElementalParts, "Elemental");
                    AddParts(parts, resolved.Parts.Accessory1Parts);
                    RecordKind(_WeaponAssetKinds, resolved.Parts.Accessory1Parts, "Accessory");
                    AddParts(parts, resolved.Parts.Accessory2Parts);
                    RecordKind(_WeaponAssetKinds, resolved.Parts.Accessory2Parts, "Accessory");
                    AddParts(parts, resolved.Parts.MaterialParts);
                    RecordKind(_WeaponAssetKinds, resolved.Parts.MaterialParts, "Material");
                }
            }

            this._ManufacturerAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(manufacturers),
                this.Weapon.Manufacturer);
            this._BodyPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(parts),
                this.Weapon.BodyPart);
            this._GripPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(parts),
                this.Weapon.GripPart);
            this._BarrelPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(parts),
                this.Weapon.BarrelPart);
            this._SightPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(parts),
                this.Weapon.SightPart);
            this._StockPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(parts),
                this.Weapon.StockPart);
            this._ElementalPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(parts),
                this.Weapon.ElementalPart);
            this._Accessory1PartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(parts),
                this.Weapon.Accessory1Part);
            this._Accessory2PartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(parts),
                this.Weapon.Accessory2Part);
            this._MaterialPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseWeaponViewModel.CreateAssetList(parts),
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

            // Universal pool: every asset of every kind in one
            // list (see _WeaponAssetKinds). Each dropdown below
            // shows this list grouped by kind, its own kind
            // first, so any aspect of the weapon can be stacked
            // into any field.
            RecordKind(_WeaponAssetKinds, this._WeaponTypeAssets, "Weapon Type");
            RecordKind(_WeaponAssetKinds, this._BalanceAssets, "Balance");
            RecordKind(_WeaponAssetKinds, manufacturers, "Manufacturer");
            RecordKind(_WeaponAssetKinds, nameParts, "Name");
            var universal = new HashSet<string>();
            universal.UnionWith(this._WeaponTypeAssets);
            universal.UnionWith(this._BalanceAssets);
            universal.UnionWith(manufacturers);
            universal.UnionWith(parts);
            universal.UnionWith(nameParts);
            universal.Remove("None");
            this._UniversalWeaponAssets =
                BaseWeaponViewModel.CreateAssetList(universal);

            // Name parts (prefixes/titles) carry the weapon's name
            // and no stats, so they only do something in the Prefix
            // and Title fields. Every other dropdown's pool leaves
            // them out instead of carrying hundreds of dead entries;
            // the Prefix and Title dropdowns keep the full pool.
            var universalNoNames = new HashSet<string>(universal);
            universalNoNames.ExceptWith(nameParts);
            this._UniversalWeaponAssetsNoNames =
                BaseWeaponViewModel.CreateAssetList(universalNoNames);

            // Grouped views for the dropdowns: each long list is shown in
            // sections by its own key (see the assignments below) instead
            // of one flat wall. The source is sorted by (group order,
            // group name, path) before wrapping, so groups appear in a
            // fixed order (None first, real groups in order, Other last)
            // and items stay path-sorted inside each group — the groups
            // themselves show in first-occurrence order.
            this._WeaponTypeGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.WeaponType),
                "Weapon Type", _WeaponAssetKinds);
            this._BalanceGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.Balance),
                "Balance", _WeaponAssetKinds);
            this._ManufacturerGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.Manufacturer),
                "Manufacturer", _WeaponAssetKinds);
            this._BodyGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.BodyPart),
                "Body", _WeaponAssetKinds);
            this._GripGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.GripPart),
                "Grip", _WeaponAssetKinds);
            this._BarrelGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.BarrelPart),
                "Barrel", _WeaponAssetKinds);
            this._SightGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.SightPart),
                "Sight", _WeaponAssetKinds);
            this._StockGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.StockPart),
                "Stock", _WeaponAssetKinds);
            this._ElementalGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.ElementalPart),
                "Elemental", _WeaponAssetKinds);
            this._Accessory1GroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.Accessory1Part),
                "Accessory", _WeaponAssetKinds);
            this._Accessory2GroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.Accessory2Part),
                "Accessory", _WeaponAssetKinds);
            this._MaterialGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssetsNoNames, this.Weapon.MaterialPart),
                "Material", _WeaponAssetKinds);
            this._PrefixGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssets, this.Weapon.PrefixPart),
                "Name", _WeaponAssetKinds);
            this._TitleGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalWeaponAssets, this.Weapon.TitlePart),
                "Name", _WeaponAssetKinds);

            // Friendly-name lookup for typed text (see
            // PartDisplayNameConverter): every path in every dropdown
            // registers its display name, so a typed friendly name that
            // belongs to exactly one path resolves back to that path.
            foreach (var assets in new[]
            {
                this._WeaponTypeAssets,
                this._BalanceAssets,
                this._ManufacturerAssets,
                this._BodyPartAssets,
                this._GripPartAssets,
                this._BarrelPartAssets,
                this._SightPartAssets,
                this._StockPartAssets,
                this._ElementalPartAssets,
                this._Accessory1PartAssets,
                this._Accessory2PartAssets,
                this._MaterialPartAssets,
                this._PrefixPartAssets,
                this._TitlePartAssets,
            })
            {
                foreach (var asset in assets)
                {
                    RegisterDisplayName(asset);
                }
            }
        }

        // One grouping level: the source is sorted by (group order,
        // group name, path) before wrapping, so the groups show in a
        // fixed order and the items stay path-sorted inside each group.
        // The default is the old family grouping, for callers that do
        // not name a key.
        private static ICollectionView GroupedAssets(IEnumerable<string> assets)
        {
            return GroupedAssets(
                assets,
                new WeaponFamilyGroupConverter(),
                WeaponFamilyGroupConverter.WeaponFamilyGroupOrder);
        }

        private static ICollectionView GroupedAssets(
            IEnumerable<string> assets,
            IValueConverter converter,
            Func<string, int> groupOrder)
        {
            var grouped = assets
                .Select(path => new
                {
                    Path = path,
                    Group = (string)converter.Convert(
                        path, typeof(string), null, CultureInfo.InvariantCulture),
                })
                .OrderBy(item => groupOrder(item.Group))
                .ThenBy(item => item.Group, StringComparer.Ordinal)
                .ThenBy(item => item.Path, StringComparer.Ordinal)
                .Select(item => item.Path)
                .ToList();
            var view = new ListCollectionView(grouped);
            view.GroupDescriptions.Add(new PropertyGroupDescription(
                ".", converter));
            return view;
        }

        // Two grouping levels (Balance: family, then rarity inside it):
        // sorted by (first-group order, first-group name, second-group
        // order, second-group name, path), so both levels appear in a
        // fixed order.
        private static ICollectionView GroupedAssets(
            IEnumerable<string> assets,
            IValueConverter firstConverter,
            Func<string, int> firstGroupOrder,
            IValueConverter secondConverter,
            Func<string, int> secondGroupOrder)
        {
            var grouped = assets
                .Select(path => new
                {
                    Path = path,
                    FirstGroup = (string)firstConverter.Convert(
                        path, typeof(string), null, CultureInfo.InvariantCulture),
                    SecondGroup = (string)secondConverter.Convert(
                        path, typeof(string), null, CultureInfo.InvariantCulture),
                })
                .OrderBy(item => firstGroupOrder(item.FirstGroup))
                .ThenBy(item => item.FirstGroup, StringComparer.Ordinal)
                .ThenBy(item => secondGroupOrder(item.SecondGroup))
                .ThenBy(item => item.SecondGroup, StringComparer.Ordinal)
                .ThenBy(item => item.Path, StringComparer.Ordinal)
                .Select(item => item.Path)
                .ToList();
            var view = new ListCollectionView(grouped);
            view.GroupDescriptions.Add(new PropertyGroupDescription(
                ".", firstConverter));
            view.GroupDescriptions.Add(new PropertyGroupDescription(
                ".", secondConverter));
            return view;
        }

        // Universal-pool view: one kind group per asset kind,
        // the field's own kind first ("belongs here"), the
        // rest labeled "(hybrid)"; inside a group, parts sort
        // by manufacturer then path so a stack hunt stays
        // short. "None" leads, as in every other list.
        private static ICollectionView UniversalGroupedAssets(
            IEnumerable<string> assets,
            string nativeKind,
            Dictionary<string, string> kinds)
        {
            var converter = new AssetKindGroupConverter(nativeKind, kinds);
            var manufacturerConverter = new PartManufacturerGroupConverter();
            var grouped = assets
                .Select(path => new
                {
                    Path = path,
                    Group = (string)converter.Convert(
                        path, typeof(string), null, CultureInfo.InvariantCulture),
                    Maker = (string)manufacturerConverter.Convert(
                        path, typeof(string), null, CultureInfo.InvariantCulture),
                })
                .OrderBy(item => AssetKindGroupConverter.GroupOrder(item.Group, nativeKind))
                .ThenBy(item => item.Group, StringComparer.Ordinal)
                .ThenBy(item => item.Maker, StringComparer.Ordinal)
                .ThenBy(item => item.Path, StringComparer.Ordinal)
                .Select(item => item.Path)
                .ToList();
            var view = new ListCollectionView(grouped);
            view.GroupDescriptions.Add(new PropertyGroupDescription(
                ".", converter));
            return view;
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

        #region Unfiltered asset lists (item)
        public ICollectionView ItemTypeAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemTypeGroupedAssets;
            }
        }

        public ICollectionView ItemBalanceAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemBalanceGroupedAssets;
            }
        }

        public ICollectionView ItemManufacturerAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemManufacturerGroupedAssets;
            }
        }

        public ICollectionView AlphaPartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemAlphaGroupedAssets;
            }
        }

        public ICollectionView BetaPartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemBetaGroupedAssets;
            }
        }

        public ICollectionView GammaPartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemGammaGroupedAssets;
            }
        }

        public ICollectionView DeltaPartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemDeltaGroupedAssets;
            }
        }

        public ICollectionView EpsilonPartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemEpsilonGroupedAssets;
            }
        }

        public ICollectionView ZetaPartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemZetaGroupedAssets;
            }
        }

        public ICollectionView EtaPartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemEtaGroupedAssets;
            }
        }

        public ICollectionView ThetaPartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemThetaGroupedAssets;
            }
        }

        public ICollectionView ItemMaterialPartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemMaterialGroupedAssets;
            }
        }

        public ICollectionView ItemPrefixPartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemPrefixGroupedAssets;
            }
        }

        public ICollectionView ItemTitlePartAssets
        {
            get
            {
                this.EnsureItemAssets();
                return this._ItemTitleGroupedAssets;
            }
        }

        private void EnsureItemAssets()
        {
            if (this._ItemAssetsBuilt == true)
            {
                return;
            }
            this._ItemAssetsBuilt = true;

            // Item types: every item any balance covers. The same
            // query the item editor builds its Item list from.
            IEnumerable<ItemDefinition> resources;
            resources = InfoManager.ItemBalance.Items
                .Where(kv => kv.Value.Item != null)
                .Select(kv => kv.Value.Item);
            resources = resources.Concat(
                InfoManager.ItemBalance.Items
                    .Where(kv => kv.Value.Items != null)
                    .SelectMany(bd => bd.Value.Items));
            this._ItemTypeAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(resources.Distinct().Select(t => t.ResourcePath)),
                this.Item.Item);

            // Balances: every item balance in the game.
            this._ItemBalanceAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(InfoManager.ItemBalance.Items
                    .Select(kv => kv.Key)),
                this.Item.Balance);

            // Parts and manufacturers: the union over every item
            // balance, resolved for every item that balance covers.
            // An unsuitable item+balance pair throws on Create, so
            // those are skipped — the same guard the display-name
            // registry uses.
            var manufacturers = new HashSet<string>();
            // Every item part slot gets the ENTIRE item part pool —
            // Alpha-Theta plus Material, all in one set. Hybrid is
            // the no-checker builder, so any part can go in any slot.
            // The grouped views below keep it navigable.
            var parts = new HashSet<string>();

            foreach (var balance in InfoManager.ItemBalance.Items.Select(kv => kv.Value))
            {
                foreach (var item in PickerBuilder.ResolveItemPaths(balance))
                {
                    if (InfoManager.Items.TryGetValue(item, out var itemDef) == false)
                    {
                        continue;
                    }

                    ItemBalanceDefinition resolved;
                    try
                    {
                        resolved = balance.Create(itemDef);
                    }
                    catch (ResourceNotFoundException)
                    {
                        continue;
                    }

                    if (resolved.Manufacturers != null)
                    {
                        manufacturers.UnionWith(resolved.Manufacturers);
                    }

                    if (resolved.Parts == null)
                    {
                        continue;
                    }

                    AddParts(parts, resolved.Parts.AlphaParts);
                    RecordKind(_ItemAssetKinds, resolved.Parts.AlphaParts, "Alpha");
                    AddParts(parts, resolved.Parts.BetaParts);
                    RecordKind(_ItemAssetKinds, resolved.Parts.BetaParts, "Beta");
                    AddParts(parts, resolved.Parts.GammaParts);
                    RecordKind(_ItemAssetKinds, resolved.Parts.GammaParts, "Gamma");
                    AddParts(parts, resolved.Parts.DeltaParts);
                    RecordKind(_ItemAssetKinds, resolved.Parts.DeltaParts, "Delta");
                    AddParts(parts, resolved.Parts.EpsilonParts);
                    RecordKind(_ItemAssetKinds, resolved.Parts.EpsilonParts, "Epsilon");
                    AddParts(parts, resolved.Parts.ZetaParts);
                    RecordKind(_ItemAssetKinds, resolved.Parts.ZetaParts, "Zeta");
                    AddParts(parts, resolved.Parts.EtaParts);
                    RecordKind(_ItemAssetKinds, resolved.Parts.EtaParts, "Eta");
                    AddParts(parts, resolved.Parts.ThetaParts);
                    RecordKind(_ItemAssetKinds, resolved.Parts.ThetaParts, "Theta");
                    AddParts(parts, resolved.Parts.MaterialParts);
                    RecordKind(_ItemAssetKinds, resolved.Parts.MaterialParts, "Material");
                }
            }

            this._ItemManufacturerAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(manufacturers),
                this.Item.Manufacturer);
            this._ItemAlphaPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(parts),
                this.Item.AlphaPart);
            this._ItemBetaPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(parts),
                this.Item.BetaPart);
            this._ItemGammaPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(parts),
                this.Item.GammaPart);
            this._ItemDeltaPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(parts),
                this.Item.DeltaPart);
            this._ItemEpsilonPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(parts),
                this.Item.EpsilonPart);
            this._ItemZetaPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(parts),
                this.Item.ZetaPart);
            this._ItemEtaPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(parts),
                this.Item.EtaPart);
            this._ItemThetaPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(parts),
                this.Item.ThetaPart);
            this._ItemMaterialPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(parts),
                this.Item.MaterialPart);

            // Prefix and title: every item name part in the game.
            // The normal item editor leaves these as free text; the
            // hybrid builder gives them real dropdowns, like the
            // weapon side does for weapon name parts.
            var nameParts = InfoManager.ItemNameParts.Items.Select(kv => kv.Key);
            this._ItemPrefixPartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(nameParts),
                this.Item.PrefixPart);
            this._ItemTitlePartAssets = SanityCheckerSettings.IncludeCurrentValue(
                BaseItemViewModel.CreateAssetList(nameParts),
                this.Item.TitlePart);

            // Universal pool, item side: every item asset of
            // every kind in one list, grouped by kind below.
            RecordKind(_ItemAssetKinds, this._ItemTypeAssets, "Item Type");
            RecordKind(_ItemAssetKinds, this._ItemBalanceAssets, "Item Balance");
            RecordKind(_ItemAssetKinds, manufacturers, "Manufacturer");
            RecordKind(_ItemAssetKinds, nameParts, "Name");
            var universal = new HashSet<string>();
            universal.UnionWith(this._ItemTypeAssets);
            universal.UnionWith(this._ItemBalanceAssets);
            universal.UnionWith(manufacturers);
            universal.UnionWith(parts);
            universal.UnionWith(nameParts);
            universal.Remove("None");
            this._UniversalItemAssets =
                BaseItemViewModel.CreateAssetList(universal);

            // Same name-part rule as the weapon side: prefixes and
            // titles name the item and carry no stats, so only the
            // Prefix and Title dropdowns carry them.
            var universalItemNoNames = new HashSet<string>(universal);
            universalItemNoNames.ExceptWith(nameParts);
            this._UniversalItemAssetsNoNames =
                BaseItemViewModel.CreateAssetList(universalItemNoNames);

            // Grouped views for the dropdowns: the item list groups by
            // category (class mods split per Vault Hunter); the
            // balance list by the category of the item it covers;
            // Alpha-Theta by functional family; Material by
            // manufacturer; Prefix/Title by Prefix/Title.
            this._ItemTypeGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.Item),
                "Item Type", _ItemAssetKinds);
            this._ItemBalanceGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.Balance),
                "Item Balance", _ItemAssetKinds);
            this._ItemManufacturerGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.Manufacturer),
                "Manufacturer", _ItemAssetKinds);
            this._ItemAlphaGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.AlphaPart),
                "Alpha", _ItemAssetKinds);
            this._ItemBetaGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.BetaPart),
                "Beta", _ItemAssetKinds);
            this._ItemGammaGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.GammaPart),
                "Gamma", _ItemAssetKinds);
            this._ItemDeltaGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.DeltaPart),
                "Delta", _ItemAssetKinds);
            this._ItemEpsilonGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.EpsilonPart),
                "Epsilon", _ItemAssetKinds);
            this._ItemZetaGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.ZetaPart),
                "Zeta", _ItemAssetKinds);
            this._ItemEtaGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.EtaPart),
                "Eta", _ItemAssetKinds);
            this._ItemThetaGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.ThetaPart),
                "Theta", _ItemAssetKinds);
            this._ItemMaterialGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssetsNoNames, this.Item.MaterialPart),
                "Material", _ItemAssetKinds);
            this._ItemPrefixGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssets, this.Item.PrefixPart),
                "Name", _ItemAssetKinds);
            this._ItemTitleGroupedAssets = UniversalGroupedAssets(
                SanityCheckerSettings.IncludeCurrentValue(
                    this._UniversalItemAssets, this.Item.TitlePart),
                "Name", _ItemAssetKinds);

            // Friendly-name lookup for typed text (see
            // PartDisplayNameConverter): every path in every dropdown
            // registers its display name, so a typed friendly name that
            // belongs to exactly one path resolves back to that path.
            // The display-name registry already covers the item paths,
            // but registering here keeps the item lists self-contained
            // the way the weapon lists are.
            foreach (var assets in new[]
            {
                this._ItemTypeAssets,
                this._ItemBalanceAssets,
                this._ItemManufacturerAssets,
                this._ItemAlphaPartAssets,
                this._ItemBetaPartAssets,
                this._ItemGammaPartAssets,
                this._ItemDeltaPartAssets,
                this._ItemEpsilonPartAssets,
                this._ItemZetaPartAssets,
                this._ItemEtaPartAssets,
                this._ItemThetaPartAssets,
                this._ItemMaterialPartAssets,
                this._ItemPrefixPartAssets,
                this._ItemTitlePartAssets,
            })
            {
                foreach (var asset in assets)
                {
                    RegisterDisplayName(asset);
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

            if (this.IsItemMode == true)
            {
                var itemCopy = new BackpackItem(this._Item)
                {
                    UniqueId = this.GetFreshUniqueId(),
                };
                var itemViewModel = new BackpackItemViewModel(itemCopy);
                this.Backpack.Slots.Add(itemViewModel);
                this.Backpack.SelectedSlot = itemViewModel;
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

            if (this.IsItemMode == true)
            {
                var itemViewModel = new BaseItemViewModel(new BaseItem(this._Item));
                this.Bank.Slots.Add(itemViewModel);
                this.Bank.SelectedSlot = itemViewModel;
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

        // Straight from the builder to a mission's pending
        // rewards (Terry, 2026-12-04): stage this build on the
        // pending-rewards screen and jump there — no backpack
        // round trip. The build stays in the builder too.
        public void DoOpenInPendingRewards()
        {
            if (this.Extras == null || this.Shell == null || this.Shell.SaveFile == null)
            {
                return;
            }

            if (this.IsItemMode == true)
            {
                this.Extras.StageHybridReward(
                    (IBackpackSlot)this._Item.Clone(),
                    this._ItemViewModel.DisplayName);
            }
            else
            {
                this.Extras.StageHybridReward(
                    (IBackpackSlot)this._Weapon.Clone(),
                    this._WeaponViewModel.DisplayName);
            }

            InventorySectionViewModel.Current?.DoShowExtras();
        }

        // Saved builds (Terry, 2026-12-04): name a build, keep
        // it, load it back any time. A build is stored as its
        // item code (the same BL2(/BLOZ( code Copy Code makes),
        // one line per build in hybrid-builds.txt under the
        // editor's data folder, tagged with its game so BL2
        // builds never show up in the Pre-Sequel and the other
        // way around.
        public class HybridBuild
        {
            public string Name { get; set; }
            public string Code { get; set; }
            public string Game { get; set; }
            public bool IsWeapon { get; set; }
        }

        private readonly System.Collections.Generic.List<HybridBuild> _AllBuilds =
            new System.Collections.Generic.List<HybridBuild>();
        private bool _BuildsLoaded;
        private string _BuildsGame;
        private HybridBuild _SelectedBuild;
        private string _NewBuildName = string.Empty;

        public ObservableCollection<HybridBuild> SavedBuilds { get; } =
            new ObservableCollection<HybridBuild>();

        public HybridBuild SelectedBuild
        {
            get { return this._SelectedBuild; }
            set
            {
                if (this._SelectedBuild != value)
                {
                    this._SelectedBuild = value;
                    this.NotifyOfPropertyChange(nameof(SelectedBuild));
                }
            }
        }

        public string NewBuildName
        {
            get { return this._NewBuildName; }
            set
            {
                if (this._NewBuildName != value)
                {
                    this._NewBuildName = value;
                    this.NotifyOfPropertyChange(nameof(NewBuildName));
                }
            }
        }

        private static string CurrentGameTag
        {
            get
            {
                return TJ.Borderlands.GameInfo.InfoManager.CurrentGame ==
                       TJ.Borderlands.GameInfo.GameKind.PreSequel
                    ? "TPS"
                    : "BL2";
            }
        }

        private static string BuildsFilePath
        {
            get
            {
                var folder = AppPaths.AppDataFolder;
                return folder == null
                    ? null
                    : System.IO.Path.Combine(folder, "hybrid-builds.txt");
            }
        }

        private void EnsureBuildsLoaded()
        {
            if (this._BuildsLoaded == true && this._BuildsGame == CurrentGameTag)
            {
                return;
            }

            this._BuildsLoaded = true;
            this._BuildsGame = CurrentGameTag;
            this._AllBuilds.Clear();
            try
            {
                var path = BuildsFilePath;
                if (path != null && System.IO.File.Exists(path) == true)
                {
                    foreach (var line in System.IO.File.ReadAllLines(path))
                    {
                        var fields = line.Split('\t');
                        if (fields.Length != 4)
                        {
                            continue;
                        }

                        this._AllBuilds.Add(new HybridBuild
                        {
                            Name = fields[0],
                            Game = fields[1],
                            IsWeapon = fields[2] == "W",
                            Code = fields[3],
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Saved hybrid builds could not be read.", ex);
            }

            this.SavedBuilds.Clear();
            foreach (var build in this._AllBuilds.Where(b => b.Game == CurrentGameTag))
            {
                this.SavedBuilds.Add(build);
            }

            this.SelectedBuild = this.SavedBuilds.FirstOrDefault();
        }

        private void PersistBuilds()
        {
            try
            {
                var path = BuildsFilePath;
                if (path == null)
                {
                    return;
                }

                var lines = this._AllBuilds.Select(b => string.Join("\t",
                    b.Name, b.Game, b.IsWeapon == true ? "W" : "I", b.Code));
                System.IO.File.WriteAllLines(path, lines);
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Saved hybrid builds could not be written.", ex);
            }
        }

        public void SaveBuild()
        {
            this.EnsureBuildsLoaded();

            var name = (this._NewBuildName ?? string.Empty)
                .Replace("\t", " ").Replace("\r", " ").Replace("\n", " ").Trim();
            if (name.Length == 0)
            {
                name = this.IsItemMode == true
                    ? this._ItemViewModel.DisplayName
                    : this._WeaponViewModel.DisplayName;
            }

            var code = this.IsItemMode == true
                ? BackpackViewModel.EncodeSlotToCode(this._Item)
                : BackpackViewModel.EncodeSlotToCode(this._Weapon);

            var existing = this._AllBuilds.FirstOrDefault(b =>
                b.Game == CurrentGameTag &&
                string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase) == true);
            if (existing != null)
            {
                existing.Code = code;
                existing.IsWeapon = this.IsItemMode == false;
                this.SelectedBuild = existing;
            }
            else
            {
                var build = new HybridBuild
                {
                    Name = name,
                    Code = code,
                    Game = CurrentGameTag,
                    IsWeapon = this.IsItemMode == false,
                };
                this._AllBuilds.Add(build);
                this.SavedBuilds.Add(build);
                this.SelectedBuild = build;
            }

            this.PersistBuilds();
            this.NewBuildName = string.Empty;
        }

        public void LoadBuild()
        {
            this.EnsureBuildsLoaded();
            var build = this._SelectedBuild;
            if (build == null)
            {
                return;
            }

            try
            {
                var code = build.Code.Trim();
                var open = code.IndexOf('(');
                var close = code.LastIndexOf(')');
                if (open >= 0 && close > open)
                {
                    code = code.Substring(open + 1, close - open - 1);
                }

                var data = Convert.FromBase64String(code);
                var packable = BackpackDataHelper.Decode(data, Platform.PC);
                if (packable is BackpackWeapon weapon)
                {
                    this.LoadWeapon(weapon);
                }
                else if (packable is BackpackItem item)
                {
                    this.LoadItem(item);
                }
                else
                {
                    ThemedMessageBox.Show(
                        "That saved build could not be read back.",
                        "Load Build",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Loading a saved hybrid build failed.", ex);
                ThemedMessageBox.Show(
                    "That saved build could not be read back.",
                    "Load Build",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        public void DeleteBuild()
        {
            this.EnsureBuildsLoaded();
            var build = this._SelectedBuild;
            if (build == null)
            {
                return;
            }

            this._AllBuilds.Remove(build);
            this.SavedBuilds.Remove(build);
            this.SelectedBuild = this.SavedBuilds.FirstOrDefault();
            this.PersistBuilds();
        }

        // True while the user is typing in a text field. The only
        // text entry on this tab is the number boxes
        // (IntegerUpDown), whose inner editor is a TextBox, so this
        // catches them; every dropdown here is select-only
        // (IsEditable="false"), so there is no other text to steal.
        // Same check as the Backpack/Bank helpers.
        private static bool IsTypingInTextField()
        {
            return Keyboard.FocusedElement is TextBoxBase;
        }

        public void CopyCode()
        {
            // Ctrl+C (see HybridView.xaml) is window-scoped while
            // this tab is showing, so it also fires inside a number
            // box. When a text field has focus, hand the key back to
            // it as a normal text copy instead of overwriting the
            // clipboard with the BL2 code. (The Copy Code button is
            // unaffected: clicking it puts focus on the button, not
            // on a text field.)
            if (IsTypingInTextField() == true)
            {
                ApplicationCommands.Copy.Execute(null, Keyboard.FocusedElement);
                return;
            }

            if (this.IsItemMode == true)
            {
                BackpackViewModel.CopyTextToClipboard(
                    BackpackViewModel.EncodeSlotToCode(this._Item));
                return;
            }

            BackpackViewModel.CopyTextToClipboard(
                BackpackViewModel.EncodeSlotToCode(this._Weapon));
        }

        // Load a weapon from the Backpack or Bank into the Hybrid
        // editor, so it can be mixed freely and made broken. Copies
        // field by field into the same BackpackWeapon the Hybrid tab
        // is already bound to: replacing the object would orphan the
        // UI bindings. The UniqueId is NOT copied — the Hybrid copy
        // gets a fresh one when it is added back, so the original
        // slot and the Hybrid copy never share an id. Grade and game
        // stage come along (they are part of the gun as built).
        public void LoadWeapon(BaseWeapon weapon)
        {
            if (weapon == null)
            {
                return;
            }

            this.IsItemMode = false;

            var viewModel = this._WeaponViewModel;
            viewModel.AssetLibrarySetId = weapon.AssetLibrarySetId;
            viewModel.WeaponType = weapon.WeaponType;
            viewModel.Balance = weapon.Balance;
            viewModel.Manufacturer = weapon.Manufacturer;
            viewModel.ManufacturerGradeIndex = weapon.ManufacturerGradeIndex;
            viewModel.BodyPart = weapon.BodyPart;
            viewModel.GripPart = weapon.GripPart;
            viewModel.BarrelPart = weapon.BarrelPart;
            viewModel.SightPart = weapon.SightPart;
            viewModel.StockPart = weapon.StockPart;
            viewModel.ElementalPart = weapon.ElementalPart;
            viewModel.Accessory1Part = weapon.Accessory1Part;
            viewModel.Accessory2Part = weapon.Accessory2Part;
            viewModel.MaterialPart = weapon.MaterialPart;
            viewModel.PrefixPart = weapon.PrefixPart;
            viewModel.TitlePart = weapon.TitlePart;
            viewModel.GameStage = weapon.GameStage;
            this.NotifyOfPropertyChange(string.Empty);
        }

        // Load an item from the Backpack or Bank into the Hybrid
        // editor, so it can be mixed freely and made broken. Copies
        // field by field into the same BackpackItem the Hybrid tab
        // is already bound to: replacing the object would orphan the
        // UI bindings. The UniqueId is NOT copied — the Hybrid copy
        // gets a fresh one when it is added back, so the original
        // slot and the Hybrid copy never share an id. Grade and game
        // stage come along (they are part of the item as built).
        // Switches the tab to item mode.
        public void LoadItem(BaseItem item)
        {
            if (item == null)
            {
                return;
            }

            this.IsItemMode = true;

            var viewModel = this._ItemViewModel;
            viewModel.AssetLibrarySetId = item.AssetLibrarySetId;
            viewModel.Item = item.Item;
            viewModel.Balance = item.Balance;
            viewModel.Manufacturer = item.Manufacturer;
            viewModel.ManufacturerGradeIndex = item.ManufacturerGradeIndex;
            viewModel.AlphaPart = item.AlphaPart;
            viewModel.BetaPart = item.BetaPart;
            viewModel.GammaPart = item.GammaPart;
            viewModel.DeltaPart = item.DeltaPart;
            viewModel.EpsilonPart = item.EpsilonPart;
            viewModel.ZetaPart = item.ZetaPart;
            viewModel.EtaPart = item.EtaPart;
            viewModel.ThetaPart = item.ThetaPart;
            viewModel.MaterialPart = item.MaterialPart;
            viewModel.PrefixPart = item.PrefixPart;
            viewModel.TitlePart = item.TitlePart;
            viewModel.GameStage = item.GameStage;
            this.NotifyOfPropertyChange(string.Empty);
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

    /// <summary>
    /// Maps a full asset path to its weapon family, for grouping the
    /// Hybrid dropdowns: GD_Weap_Pistol -> Pistols, GD_Weap_SMG ->
    /// SMGs, GD_Weap_Shotgun -> Shotguns, GD_Weap_SniperRifle(s) ->
    /// Sniper Rifles, GD_Weap_AssaultRifle -> Assault Rifles,
    /// GD_Weap_Launcher(s) -> Launchers. Resolves through the data
    /// first, so DLC weapons land in their real family instead of
    /// "Other" (the Peak Opener is an assault rifle even though its
    /// package is GD_Anemone_Weapons). Anything else -> Other.
    /// Public so the Backpack/Bank tabs can group by the same key.
    /// </summary>
    public sealed class WeaponFamilyGroupConverter : IValueConverter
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
            // Resolved through the data first: a type's own Type,
            // a balance's resolved type, a part's class code or a
            // class word in the path.
            var family = PickerBuilder.FamilyNameForPath(path);
            if (family != null)
            {
                return family;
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

        // Group order for the dropdowns: "None" first, then the
        // families in picker order, "Other" last.
        public static int WeaponFamilyGroupOrder(string group)
        {
            if (group == "None")
            {
                return -1;
            }

            return PickerBuilder.WeaponFamilyOrder(group);
        }
    }

    /// <summary>
    /// Maps a weapon part path to its manufacturer, for grouping the
    /// Hybrid body/grip/barrel/sight/stock/material dropdowns. The
    /// maker is a token of the last segment ("SR_Barrel_Dahl" ->
    /// Dahl, "Mat_Jakobs_5_Brothers" -> Jakobs). Parts with no maker
    /// in the data (Alien/unique barrels, Gearbox/Buzzaxe/Teapot
    /// parts, and the game's own "Malwan" misspelling) honestly go
    /// in "Other". Public so the Backpack/Bank tabs can group by the
    /// same key.
    /// </summary>
    public sealed class PartManufacturerGroupConverter : IValueConverter
    {
        private static readonly string[] _Makers =
        {
            "Bandit", "Dahl", "Hyperion", "Jakobs",
            "Maliwan", "Tediore", "Torgue", "Vladof",
        };

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return PartManufacturerGroup(value as string);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        public static string PartManufacturerGroup(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return "Other";
            }

            if (path == "None")
            {
                return "None";
            }

            var last = LastSegment(path);
            var tokens = last.Split(
                new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var token in tokens)
            {
                // A "None" token is the no-part sentinel (Sight_None,
                // Elemental_None, ...): it belongs in the None group,
                // not Other.
                if (string.Equals(token, "None", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return "None";
                }

                // Short tokens ("AR", "SR", "Mat") cannot name a
                // maker; a 4-letter token is the shortest that can
                // ("Dahl", or a 4-letter prefix of a maker).
                if (token.Length < 4)
                {
                    continue;
                }

                foreach (var maker in _Makers)
                {
                    if (string.Equals(token, maker, StringComparison.OrdinalIgnoreCase) == true ||
                        token.StartsWith(maker, StringComparison.OrdinalIgnoreCase) == true ||
                        maker.StartsWith(token, StringComparison.OrdinalIgnoreCase) == true)
                    {
                        return maker;
                    }
                }
            }

            return "Other";
        }

        // Group order for the dropdowns: "None" first, then the
        // makers alphabetically, "Other" last.
        public static int PartManufacturerGroupOrder(string group)
        {
            switch (group)
            {
                case "None":
                    return -1;
                case "Bandit":
                    return 0;
                case "Dahl":
                    return 1;
                case "Hyperion":
                    return 2;
                case "Jakobs":
                    return 3;
                case "Maliwan":
                    return 4;
                case "Tediore":
                    return 5;
                case "Torgue":
                    return 6;
                case "Vladof":
                    return 7;
                default:
                    return 100;
            }
        }

        private static string LastSegment(string path)
        {
            var index = path.LastIndexOf('.');
            if (index >= 0 && index + 1 < path.Length)
            {
                return path.Substring(index + 1);
            }

            return path;
        }
    }

    /// <summary>
    /// Maps an elemental part path to its element, for grouping the
    /// Hybrid elemental dropdown ("Pistol_Elemental_Fire" -> Fire).
    /// Explosive has no elemental parts in the data; it is covered
    /// anyway. Anything with no element token goes in "Other".
    /// Public so the Backpack/Bank tabs can group by the same key.
    /// </summary>
    public sealed class PartElementGroupConverter : IValueConverter
    {
        private static readonly string[] _Elements =
        {
            "Fire", "Shock", "Corrosive", "Slag", "Explosive",
        };

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return PartElementGroup(value as string);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        public static string PartElementGroup(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return "Other";
            }

            if (path == "None")
            {
                return "None";
            }

            var last = LastSegment(path);
            var tokens = last.Split(
                new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var token in tokens)
            {
                // A "None" token is the no-part sentinel
                // (Elemental_None): it belongs in the None group,
                // not Other.
                if (string.Equals(token, "None", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return "None";
                }

                foreach (var element in _Elements)
                {
                    if (string.Equals(token, element, StringComparison.OrdinalIgnoreCase) == true)
                    {
                        return element;
                    }
                }
            }

            return "Other";
        }

        // Group order for the dropdowns: "None" first, then the
        // elements in game order, "Other" last.
        public static int PartElementGroupOrder(string group)
        {
            switch (group)
            {
                case "None":
                    return -1;
                case "Fire":
                    return 0;
                case "Shock":
                    return 1;
                case "Corrosive":
                    return 2;
                case "Slag":
                    return 3;
                case "Explosive":
                    return 4;
                default:
                    return 100;
            }
        }

        private static string LastSegment(string path)
        {
            var index = path.LastIndexOf('.');
            if (index >= 0 && index + 1 < path.Length)
            {
                return path.Substring(index + 1);
            }

            return path;
        }
    }

    /// <summary>
    /// Maps an accessory part path to its stem, for grouping the
    /// Hybrid accessory dropdowns: the token after "Accessory", with
    /// trailing digits stripped ("Sniper_Accessory_Bayonet1" ->
    /// Bayonet, "Sniper_Accessory_Bipod1_Accuracy" -> Bipod,
    /// "AR_Accessory_BanditClamp_Damage" -> BanditClamp). Parts with
    /// no "Accessory" token (the Buzzaxe Claw, the WorldBurn barrel)
    /// go in "Other". Public so the Backpack/Bank tabs can group by
    /// the same key.
    /// </summary>
    public sealed class AccessoryFamilyGroupConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return AccessoryFamilyGroup(value as string);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        public static string AccessoryFamilyGroup(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return "Other";
            }

            if (path == "None")
            {
                return "None";
            }

            var last = LastSegment(path);
            var tokens = last.Split(
                new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i + 1 < tokens.Length; i++)
            {
                if (string.Equals(tokens[i], "Accessory", StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                var stem = tokens[i + 1];
                while (stem.Length > 0 &&
                       char.IsDigit(stem[stem.Length - 1]) == true)
                {
                    stem = stem.Substring(0, stem.Length - 1);
                }

                if (string.IsNullOrEmpty(stem) == true)
                {
                    return "Other";
                }

                return stem;
            }

            return "Other";
        }

        // Group order for the dropdowns: "None" first, "Other" last,
        // and every stem at 0 so the sort falls through to the group
        // name — the stems show alphabetically.
        public static int AccessoryFamilyGroupOrder(string group)
        {
            if (group == "None")
            {
                return -1;
            }

            if (group == "Other")
            {
                return 100;
            }

            return 0;
        }

        private static string LastSegment(string path)
        {
            var index = path.LastIndexOf('.');
            if (index >= 0 && index + 1 < path.Length)
            {
                return path.Substring(index + 1);
            }

            return path;
        }
    }

    /// <summary>
    /// Maps a weapon balance path to its rarity, for the second
    /// grouping level of the Hybrid balance dropdown (family, then
    /// rarity). The rarity comes from the grade digit in the balance
    /// name, via PickerBuilder.RarityForBalance; balances with no
    /// grade digit go in "Other". Public so the Backpack/Bank tabs
    /// can group by the same key.
    /// </summary>
    public sealed class BalanceRarityGroupConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return BalanceRarityGroup(value as string);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        public static string BalanceRarityGroup(string path)
        {
            if (path == "None")
            {
                return "None";
            }

            return PickerBuilder.RarityForBalance(path);
        }

        // Group order for the dropdowns: "None" first, then the
        // rarities in game order (PickerBuilder.RarityOrder already
        // puts "Other" last, at 8).
        public static int BalanceRarityGroupOrder(string group)
        {
            if (group == "None")
            {
                return -1;
            }

            return PickerBuilder.RarityOrder(group);
        }
    }

    /// <summary>
    /// Shows a friendly name for a full asset path in the Hybrid tab
    /// dropdowns — the open list and the closed box — and converts text
    /// typed into a box back to a path. Picking an item still writes
    /// the full asset path: the combo's Text binding carries the path,
    /// and a picked or pasted path passes through ConvertBack
    /// untouched. Only a typed friendly name that belongs to exactly
    /// one path resolves; anything else is left exactly as typed.
    /// </summary>
    // Universal-pool group header: the field's own kind reads
    // "Barrels — belongs here", every other kind reads
    // "Grips (hybrid)" so a stacker sees at a glance which
    // sections are native and which are cross-kind.
    public sealed class AssetKindGroupConverter : IValueConverter
    {
        private readonly string _NativeKind;
        private readonly Dictionary<string, string> _Kinds;

        private static readonly string[] _KindOrder =
        {
            "Weapon Type", "Item Type", "Balance", "Item Balance",
            "Manufacturer", "Body", "Grip", "Barrel", "Sight",
            "Stock", "Elemental", "Accessory", "Alpha", "Beta",
            "Gamma", "Delta", "Epsilon", "Zeta", "Eta", "Theta",
            "Material", "Name",
        };

        private static readonly Dictionary<string, string> _Plurals =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "Weapon Type", "Weapon Types" },
                { "Item Type", "Item Types" },
                { "Balance", "Balances" },
                { "Item Balance", "Item Balances" },
                { "Manufacturer", "Manufacturers" },
                { "Body", "Bodies" },
                { "Grip", "Grips" },
                { "Barrel", "Barrels" },
                { "Sight", "Sights" },
                { "Stock", "Stocks" },
                { "Elemental", "Elementals" },
                { "Accessory", "Accessories" },
                { "Alpha", "Alpha Parts" },
                { "Beta", "Beta Parts" },
                { "Gamma", "Gamma Parts" },
                { "Delta", "Delta Parts" },
                { "Epsilon", "Epsilon Parts" },
                { "Zeta", "Zeta Parts" },
                { "Eta", "Eta Parts" },
                { "Theta", "Theta Parts" },
                { "Material", "Materials" },
                { "Name", "Prefixes & Titles" },
            };

        public AssetKindGroupConverter(
            string nativeKind,
            Dictionary<string, string> kinds)
        {
            this._NativeKind = nativeKind;
            this._Kinds = kinds;
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var path = value as string;
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return "None";
            }

            string kind;
            if (this._Kinds.TryGetValue(path, out kind) == false)
            {
                return "Other (hybrid)";
            }

            string plural;
            if (_Plurals.TryGetValue(kind, out plural) == false)
            {
                plural = kind;
            }

            return string.Equals(kind, this._NativeKind, StringComparison.Ordinal) == true
                ? plural + " — belongs here"
                : plural + " (hybrid)";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        internal static int GroupOrder(string group, string nativeKind)
        {
            if (group == "None")
            {
                return 0;
            }

            if (group != null && group.EndsWith("belongs here", StringComparison.Ordinal) == true)
            {
                return 1;
            }

            if (group == "Other (hybrid)")
            {
                return 1000;
            }

            for (var i = 0; i < _KindOrder.Length; i++)
            {
                string plural;
                if (_Plurals.TryGetValue(_KindOrder[i], out plural) == true &&
                    group != null &&
                    group.StartsWith(plural, StringComparison.Ordinal) == true)
                {
                    return 10 + i;
                }
            }

            return 999;
        }
    }

    // Dropdown groups start closed (Terry, 2026-12-04): every
    // dropdown opens as a short list of group headers and the
    // user opens the group they want.
    public sealed class GroupAutoExpandConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    // "hybrid" badge beside a slot whose pick is a different
    // kind than the field's native kind.
    public sealed class HybridBadgeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var path = value as string;
            var nativeKind = parameter as string;
            return HybridViewModel.IsHybridPick(path, nativeKind) == true
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }

    public sealed class PartDisplayNameConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var path = value as string;
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return HybridViewModel.FriendlyPartName(path);
            }

            // Only rewrite text the dropdowns actually contain. A
            // half-typed or pasted path that is not a listed item must
            // stay exactly as typed while the user is still typing it.
            if (HybridViewModel.IsKnownPath(path) == false)
            {
                return path;
            }

            // Part rows say what the part does (Terry,
            // 2026-12-04: the Backpack part dropdowns showed
            // bare names — the effects append lived only in
            // the WithDlc converter, which the Type/Balance
            // combos use; the part combos use this one).
            var display = HybridViewModel.FriendlyPartName(path);
            var effects = GearStatEngine.DescribePartEffects(path);
            if (string.IsNullOrEmpty(effects) == false)
            {
                display += " — " + effects;
            }

            return display;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var text = value as string;
            if (string.IsNullOrEmpty(text) == true || text == "None")
            {
                return text;
            }

            // A full asset path (picked from the list, or pasted)
            // passes through untouched — paths always contain a '.'.
            if (text.IndexOf('.') >= 0)
            {
                return text;
            }

            // A typed friendly name resolves only when it names one path.
            if (HybridViewModel.TryResolveDisplayName(text, out var path) == true)
            {
                return path;
            }

            return text;
        }
    }

    /// <summary>
    /// Like PartDisplayNameConverter, but the name also carries the
    /// DLC when it is exact: "Torgue 5 Peak Opener — Commander Lilith
    /// and the Fight for Sanctuary", "Peak Opener Assault Rifle —
    /// Commander Lilith and the Fight for Sanctuary". Used by the
    /// Type and Balance dropdowns (Hybrid, Backpack, Bank), where
    /// Terry wants the name, the type, and the DLC in plain words.
    /// A typed name with or without the " — DLC" suffix resolves
    /// through the same shared registry.
    /// </summary>
    public sealed class PartDisplayNameWithDlcConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var path = value as string;
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return PickerBuilder.FriendlyPartNameWithDlc(path);
            }

            if (HybridViewModel.IsKnownPath(path) == false)
            {
                return path;
            }

            return PickerBuilder.FriendlyPartNameWithDlc(path);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var text = value as string;
            if (string.IsNullOrEmpty(text) == true || text == "None")
            {
                return text;
            }

            // A full asset path (picked from the list, or pasted)
            // passes through untouched — paths always contain a '.'.
            if (text.IndexOf('.') >= 0)
            {
                return text;
            }

            // A typed friendly name resolves only when it names one
            // path — with or without the " — DLC" suffix.
            if (HybridViewModel.TryResolveDisplayName(text, out var path) == true)
            {
                return path;
            }

            return text;
        }
    }
}
