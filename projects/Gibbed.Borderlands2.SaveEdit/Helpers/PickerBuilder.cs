// Added 2026-11-30: pick-a-gun / pick-an-item builder (TJ Ritz's
// fork of Gibbed's Borderlands 2 Save Editor, zlib license, see
// LICENSE.txt). Shared by the Backpack and Bank tabs: the New Weapon /
// New Item picker lists every balance in a DLC set by its real name,
// and picking one builds a complete, correctly-parted weapon or item
// from the balance's own part lists. Also the display-name + DLC
// suffix used by the Backpack/Bank dropdowns (type shows the in-game
// name and, when it belongs to exactly one DLC, the DLC name).
//
// How a gun's parts are worked out — all three legs, per Terry:
// 1. Internal names first: the fork's dumps carry every part pool
//    (Weapon/Item Balance Part Lists) and every part's own titles and
//    prefixes (Weapon/Item Parts). A balance resolves through its base
//    chain to a type/item, manufacturers, and one pool per slot.
// 2. Decoded codes as proof: a published BL2(...) code decodes (the
//    editor's own PackedWeapon/PackedItem field order) to the exact
//    parts the game puts in the editor. The picker rules below were
//    checked slot-by-slot against decoded codes: Double Penetrating
//    Unkempt Harold, Rapid Infinity, Peak Opener, Toothpick, the Bee,
//    Retainer, Hard Carry, Mouthwash, Nirvana, Hot Mama.
// 3. Community homework, used not re-derived: the BLCM/BLCMods wiki
//    "Understanding Item and Weapon Parts Definitions" documents
//    where each item type's parts live (shields Alpha=Body,
//    Beta=Battery, Gamma=Capacitor, Delta=Accessory,
//    Material=Material; class mods Alpha=Specialization,
//    Beta=StatPrimary, Gamma=StatPrimary02, Material=StatPenalty;
//    grenades/relics in the balance's PartListCollection), and
//    Helsabot's Gibbed-items guide documents the legitimacy rules
//    (purple+ guns have an accessory — the Rapid Infinity is the
//    documented exception, and it is the only legendary whose pool
//    offers a None accessory). The Borderlands Wiki's Shields page
//    documents the same four shield components + material.

using System;
using System.Collections.Generic;
using System.Linq;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class PickerBuilder
    {
        // One row in the New Weapon / New Item picker. BalancePath is
        // what the pick builds from; ItemPath is only set for items
        // (a Dragon Keep class-mod balance covers nine alignment
        // variants of one class mod, so one balance is several rows).
        internal sealed class PickerEntry
        {
            public string BalancePath { get; set; }
            public string ItemPath { get; set; }
            public string DisplayName { get; set; }
            public string Detail { get; set; }
            public string Group { get; set; }

            // Second grouping level: the rarity for weapons ("Common"
            // .. "Effervescent", "Other"), null for items, which group
            // on Group alone. The orders are sort keys — groups show
            // in first-occurrence order, so the list sort below is
            // what puts Common before Legendary and Axton before Maya.
            public string SubGroup { get; set; }
            public int GroupOrder { get; set; }
            public int SubGroupOrder { get; set; }

            // True when the gun this entry builds carries the Gemstone
            // prefix (Fight for Sanctuary's nameless unique prefix):
            // those guns are the "gemstones", and the data grades them
            // Legendary and Pearlescent, not Effervescent, so Add All
            // needs this flag to find them at all.
            public bool IsGemstone { get; set; }

            // Added 2026-12-01: Custom Items rows. Custom is the
            // catalog entry this row builds (null for ordinary
            // picker rows); Note is its warning/requirement line;
            // ScreenshotPath is the cached community screenshot,
            // shown as a thumbnail when present.
            public CustomItems.CustomItemEntry Custom { get; set; }
            public string Note { get; set; }
            public string ScreenshotPath { get; set; }
        }

        // Balance path -> DLC set id, from the Asset Library Manager.
        // Every balance belongs to exactly one set (verified against
        // the dumps: 2,638 balances, 0 in more than one set).
        private static Dictionary<string, int> _BalanceSetIds;
        private static Dictionary<string, HashSet<int>> _WeaponTypeSets;
        private static Dictionary<string, HashSet<int>> _ItemSets;

        // Phase 1: indexes are per-game; rebuild on game switch.
        private static GameKind? _IndexedGame;

        private static void EnsureIndexes()
        {
            if (_BalanceSetIds != null && _IndexedGame == GameModules.Current.Kind)
            {
                return;
            }

            _IndexedGame = GameModules.Current.Kind;

            var balanceSetIds = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var set in InfoManager.AssetLibraryManager.Sets)
            {
                if (set.Libraries == null)
                {
                    continue;
                }

                if (set.Libraries.TryGetValue(AssetGroup.BalanceDefs, out var library) == false ||
                    library == null)
                {
                    continue;
                }

                foreach (var asset in library.GetAssets())
                {
                    if (asset == "None")
                    {
                        continue;
                    }

                    if (balanceSetIds.ContainsKey(asset) == false)
                    {
                        balanceSetIds.Add(asset, set.Id);
                    }
                }
            }

            _BalanceSetIds = balanceSetIds;

            var weaponTypeSets = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
            foreach (var kv in InfoManager.WeaponBalance.Items)
            {
                if (balanceSetIds.TryGetValue(kv.Key, out var setId) == false)
                {
                    continue;
                }

                var weaponType = ResolveWeaponType(kv.Value);
                if (weaponType == null)
                {
                    continue;
                }

                if (weaponTypeSets.TryGetValue(weaponType.ResourcePath, out var sets) == false)
                {
                    sets = new HashSet<int>();
                    weaponTypeSets.Add(weaponType.ResourcePath, sets);
                }

                sets.Add(setId);
            }

            _WeaponTypeSets = weaponTypeSets;

            var itemSets = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
            foreach (var kv in InfoManager.ItemBalance.Items)
            {
                if (balanceSetIds.TryGetValue(kv.Key, out var setId) == false)
                {
                    continue;
                }

                foreach (var itemPath in ResolveItemPaths(kv.Value))
                {
                    if (itemSets.TryGetValue(itemPath, out var sets) == false)
                    {
                        sets = new HashSet<int>();
                        itemSets.Add(itemPath, sets);
                    }

                    sets.Add(setId);
                }
            }

            _ItemSets = itemSets;
        }

        public static bool TryGetBalanceSetId(string balancePath, out int setId)
        {
            EnsureIndexes();
            return _BalanceSetIds.TryGetValue(balancePath, out setId);
        }

        // DLC display name for a set id. Base Game (0) has no suffix:
        // it is the default, so a bare name already means base game.
        public static string DlcDisplayName(int setId)
        {
            if (setId == 0)
            {
                return null;
            }

            var package = InfoManager.DownloadablePackages.Items
                                     .Select(kv => kv.Value)
                                     .FirstOrDefault(dp => dp.Id == setId);
            if (package == null)
            {
                return "(unknown #" + setId + ")";
            }

            return package.DisplayName;
        }

        // Friendly name + DLC, for the Type and Balance dropdowns and
        // the picker rows. The DLC suffix appears only when it is
        // exact: a balance belongs to exactly one set, so it always
        // gets its DLC; a weapon type or an item gets one only when
        // every balance using it lives in a single non-base set (the
        // Peak Opener type is Lilith-only; a Dahl assault rifle is in
        // half the DLCs, so it gets no suffix rather than a wrong one).
        internal static string FriendlyPartNameWithDlc(string path)
        {
            var name = HybridViewModel.FriendlyPartName(path);
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return name;
            }

            EnsureIndexes();

            int? setId = null;
            if (InfoManager.WeaponBalance.TryGetValue(path, out var weaponBalance) == true ||
                InfoManager.ItemBalance.TryGetValue(path, out var itemBalance) == true)
            {
                if (_BalanceSetIds.TryGetValue(path, out var id) == true)
                {
                    setId = id;
                }
            }
            else if (InfoManager.WeaponTypes.TryGetValue(path, out var weaponType) == true)
            {
                if (_WeaponTypeSets.TryGetValue(path, out var sets) == true &&
                    sets.Count == 1)
                {
                    setId = sets.First();
                }
            }
            else if (InfoManager.Items.TryGetValue(path, out var item) == true)
            {
                if (_ItemSets.TryGetValue(path, out var sets) == true &&
                    sets.Count == 1)
                {
                    setId = sets.First();
                }
            }

            var display = name;
            if (setId != null && setId.Value != 0)
            {
                var dlc = DlcDisplayName(setId.Value);
                if (string.IsNullOrEmpty(dlc) == false)
                {
                    display = name + " — " + dlc;
                }
            }

            // Part rows say what the part does (2026-12-04, the
            // BL1 treatment extended to BL2/TPS): real percentages
            // from the gear-stats data, appended after the name.
            var effects = GearStatEngine.DescribePartEffects(path);
            if (string.IsNullOrEmpty(effects) == false)
            {
                display += " — " + effects;
            }

            return display;
        }

        // Weapon family for a path, for grouping dropdowns. Resolves
        // through the data first (a type's own Type, a balance's
        // resolved type), so DLC weapons land in their real family
        // instead of "Other": the Peak Opener is an assault rifle even
        // though its package is GD_Anemone_Weapons, not GD_Weap_*.
        // Parts fall back to the class code at the start of the last
        // segment, then to a class word anywhere in the path (DLC
        // packages carry it, e.g. GD_Anemone_Weapons.AssaultRifle).
        // Returns null when nothing fits; the caller then tries the
        // package prefix, then "Other".
        internal static string FamilyNameForPath(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return null;
            }

            if (path == "None")
            {
                return "None";
            }

            if (InfoManager.WeaponTypes.TryGetValue(path, out var weaponType) == true)
            {
                return WeaponFamilyName(weaponType.Type);
            }

            if (InfoManager.WeaponBalance.TryGetValue(path, out var balance) == true)
            {
                var resolvedType = ResolveWeaponType(balance);
                if (resolvedType != null)
                {
                    return WeaponFamilyName(resolvedType.Type);
                }
            }

            var last = LastSegment(path);
            var tokens = last.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 0)
            {
                switch (tokens[0].ToUpperInvariant())
                {
                    case "AR":
                        return "Assault Rifles";
                    case "SR":
                        return "Sniper Rifles";
                    case "SG":
                        return "Shotguns";
                    case "SMG":
                        return "SMGs";
                    case "RL":
                    case "L":
                        return "Launchers";
                    case "PISTOL":
                        return "Pistols";
                    case "SNIPER":
                    case "SNIPERL":
                        return "Sniper Rifles";
                    case "SHOTGUN":
                        return "Shotguns";
                }
            }

            // The Buzzaxe's parts carry no class code, and its type is
            // a pistol in the data (WeaponType_Buzzaxe, type Pistol).
            if (last.IndexOf("Buzzaxe", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Pistols";
            }

            foreach (var segment in path.Split('.'))
            {
                if (segment.IndexOf("AssaultRifle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "Assault Rifles";
                }

                if (segment.IndexOf("SniperRifle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "Sniper Rifles";
                }

                if (segment.IndexOf("Shotgun", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "Shotguns";
                }

                if (segment.IndexOf("Pistol", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "Pistols";
                }

                if (segment.IndexOf("SMG", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "SMGs";
                }

                if (segment.IndexOf("Launcher", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    segment.IndexOf("RocketLauncher", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "Launchers";
                }
            }

            return null;
        }

        internal static string WeaponFamilyName(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Pistol:
                    return "Pistols";
                case WeaponType.SMG:
                    return "SMGs";
                case WeaponType.Shotgun:
                    return "Shotguns";
                case WeaponType.SniperRifle:
                    return "Sniper Rifles";
                case WeaponType.AssaultRifle:
                    return "Assault Rifles";
                case WeaponType.RocketLauncher:
                    return "Launchers";
                case WeaponType.Laser:
                    return "Lasers";
                default:
                    return "Other";
            }
        }

        internal static string ItemTypeGroupName(ItemType type)
        {
            switch (type)
            {
                case ItemType.Shield:
                    return "Shields";
                case ItemType.GrenadeMod:
                    return "Grenade Mods";
                case ItemType.ClassMod:
                case ItemType.CrossDLCClassMod:
                    return "Class Mods";
                case ItemType.Artifact:
                    // The artifact slot is Relics in BL2 and Oz
                    // Kits in the Pre-Sequel (2026-12-04 per-game
                    // buttons: each game names its own gear).
                    return GameModules.Current.Kind == GameKind.PreSequel
                        ? "Oz Kits"
                        : "Relics";
                case ItemType.UsableItem:
                    return "Usable Items";
                case ItemType.MissionItem:
                    return "Mission Items";
                case ItemType.UsableCustomizationItem:
                    return "Customizations";
                default:
                    return "Other";
            }
        }

        // Gemstone prefixes live in TWO DLCs. Anemone (Fight for
        // Sanctuary) has one, Prefix_Gemstone_Rock — the effervescent
        // guns: the Hornet, the Infinity, the HellFire, the Toothpick,
        // the Peak Opener, the World Burn, the Infection Cleaner, the
        // Swordsplosion, the Brothers, the Morde, the Chaude Mama, and
        // a test "Fire" pistol. Aster (Dragon Keep) has eight —
        // Aquamarine, Citrine, CubicZerconia, Diamond, Emerald, Garnet,
        // Quartz, Rock — the Butt Stallion guns, fed Eridium after the
        // DLC is beaten. Every one of them is a name part with an EMPTY
        // display name, so guns that carry it show bare titles. The data
        // grades them Legendary and Pearlescent (the one true
        // Effervescent balance is the grade-7 Torgue shotgun), so
        // "add all gemstones" cannot be a rarity filter on the grade
        // digit: it is this prefix family, matched by name.
        internal const string GemstonePrefixPath =
            "GD_Anemone_Weapons.Name.Prefix.Prefix_Gemstone_Rock";

        // True for any gemstone prefix path, Anemone or Aster.
        internal static bool IsGemstonePrefix(string path)
        {
            return string.IsNullOrEmpty(path) == false
                && path.IndexOf("Gemstone", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Rarity for a weapon balance, from the grade digit in the
        // balance name itself ("AR_Bandit_3_Rare_Alien" -> 3 -> Rare).
        // There is NO rarity field anywhere in the data — the balance
        // definition carries only weapon type, manufacturers and part
        // lists — so the grade digit is the only real signal, and it
        // checks out: every balance that also carries a rarity word
        // agrees with its digit (Uncommon = 2, Rare = 3, VeryRare =
        // 4; 69 of 69, zero mismatches, verified against the dumps).
        // The digit is the token right after the class code and the
        // manufacturer (token[2] of the last segment). Seraph balances
        // carry no digit — "Seraph" in the name is their signal.
        // Balances with neither (the 33 ungraded base guns like
        // "AR_Bandit", plus Norfleet, the Buzzaxe, Ahab and a few
        // more — 44 of 356 listable) fall in "Other": their rarity is
        // not in the data, and guessing it per gun would be invented.
        internal static string RarityForBalance(string balancePath)
        {
            if (string.IsNullOrEmpty(balancePath) == true)
            {
                return "Other";
            }

            var last = LastSegment(balancePath);
            var tokens = last.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length >= 3)
            {
                int grade;
                if (int.TryParse(tokens[2], out grade) == true)
                {
                    switch (grade)
                    {
                        case 1:
                            return "Common";
                        case 2:
                            return "Uncommon";
                        case 3:
                            return "Rare";
                        case 4:
                            return "Epic";
                        case 5:
                            return "Legendary";
                        case 6:
                            return "Pearlescent";
                        case 7:
                            return "Effervescent";
                    }
                }
            }

            if (last.IndexOf("Seraph", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Seraph";
            }

            return "Other";
        }

        private static readonly Dictionary<string, string> _BalanceTexts =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // What a balance does (Terry, 2026-12-05): it sets the
        // rarity grade, the weapon/item it builds, its makers,
        // and which parts can roll. The row says exactly that —
        // rarity, type, and the size of the part pools it
        // rolls from. Pool counts come from the resolved
        // balance (the same Create the picker builds with), so
        // they are the real pools, not the raw lists.
        internal static string DescribeBalanceEffects(string path)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return null;
            }

            string cached;
            if (_BalanceTexts.TryGetValue(path, out cached) == true)
            {
                return cached;
            }

            string result = null;
            WeaponBalanceDefinition weaponBalance;
            ItemBalanceDefinition itemBalance;
            if (InfoManager.WeaponBalance.TryGetValue(path, out weaponBalance) == true)
            {
                result = DescribeWeaponBalance(path, weaponBalance);
            }
            else if (InfoManager.ItemBalance.TryGetValue(path, out itemBalance) == true)
            {
                result = DescribeItemBalance(path, itemBalance);
            }

            _BalanceTexts[path] = result;
            return result;
        }

        private static string DescribeWeaponBalance(string path, WeaponBalanceDefinition balance)
        {
            var bits = new List<string>();
            var rarity = RarityForBalance(path);
            if (rarity != "Other")
            {
                bits.Add(rarity + " grade");
            }

            var weaponType = ResolveWeaponType(balance);
            if (weaponType != null)
            {
                bits.Add(HybridViewModel.FriendlyPartName(weaponType.ResourcePath));

                try
                {
                    var resolved = balance.Create(weaponType);
                    var parts = resolved.Parts;
                    if (parts != null)
                    {
                        var pools = new[]
                        {
                            parts.BodyParts, parts.GripParts, parts.BarrelParts,
                            parts.SightParts, parts.StockParts, parts.ElementalParts,
                            parts.Accessory1Parts, parts.Accessory2Parts, parts.MaterialParts,
                        };
                        var total = pools
                            .Where(p => p != null)
                            .SelectMany(p => p)
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .Count();
                        var slots = pools.Count(p => p != null && p.Count > 0);
                        if (total > 0)
                        {
                            bits.Add("rolls " + total + " parts across " + slots + " slots");
                        }
                    }
                }
                catch (ResourceNotFoundException)
                {
                    // Pool resolution needs resources this balance
                    // cannot reach; rarity + type still stand.
                }
            }

            return bits.Count == 0 ? null : string.Join(" · ", bits.ToArray());
        }

        private static string DescribeItemBalance(string path, ItemBalanceDefinition balance)
        {
            var bits = new List<string>();
            var rarity = RarityForBalance(path);
            if (rarity != "Other")
            {
                bits.Add(rarity + " grade");
            }

            var itemPaths = ResolveItemPaths(balance);
            if (itemPaths.Count > 0)
            {
                bits.Add(HybridViewModel.FriendlyPartName(itemPaths[0]));

                ItemDefinition item;
                if (InfoManager.Items.TryGetValue(itemPaths[0], out item) == true)
                {
                    try
                    {
                        var resolved = balance.Create(item);
                        var parts = resolved.Parts;
                        if (parts != null)
                        {
                            var pools = new[]
                            {
                                parts.AlphaParts, parts.BetaParts, parts.GammaParts,
                                parts.DeltaParts, parts.EpsilonParts, parts.ZetaParts,
                                parts.EtaParts, parts.ThetaParts, parts.MaterialParts,
                            };
                            var total = pools
                                .Where(p => p != null)
                                .SelectMany(p => p)
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .Count();
                            var slots = pools.Count(p => p != null && p.Count > 0);
                            if (total > 0)
                            {
                                bits.Add("rolls " + total + " parts across " + slots + " slots");
                            }
                        }
                    }
                    catch (ResourceNotFoundException)
                    {
                    }
                }
            }

            return bits.Count == 0 ? null : string.Join(" · ", bits.ToArray());
        }

        // In-game rarity order: Common first, Effervescent last,
        // "Other" (no grade digit in the data) at the very end.
        internal static int RarityOrder(string rarity)
        {
            switch (rarity)
            {
                case "Common":
                    return 0;
                case "Uncommon":
                    return 1;
                case "Rare":
                    return 2;
                case "Epic":
                    return 3;
                case "Legendary":
                    return 4;
                case "Pearlescent":
                    return 5;
                case "Seraph":
                    return 6;
                case "Effervescent":
                    return 7;
                default:
                    return 8;
            }
        }

        // Weapon family order in the picker: alphabetical, as the
        // picker has always listed them (Assault Rifles first).
        internal static int WeaponFamilyOrder(string family)
        {
            switch (family)
            {
                case "Assault Rifles":
                    return 0;
                case "Launchers":
                    return 1;
                case "Pistols":
                    return 2;
                case "Shotguns":
                    return 3;
                case "SMGs":
                    return 4;
                case "Sniper Rifles":
                    return 5;
                default:
                    return 6;
            }
        }

        // Which Vault Hunter a class mod is for, from the item path.
        // The class sits in the item's folder ("A_Item_Soldier" ->
        // Axton, "A_Item_Siren" -> Maya, "A_Item_Merc" -> Salvador,
        // "A_Item_Assassin" -> Zer0, "A_Item_Mechromancer" -> Gaige,
        // "A_Item_Psycho" -> Krieg); the Dragon Keep ones live in a
        // shared "A_Item_Lilac" folder, so those fall back to the
        // class word in the item name itself ("ClassMod_Psycho_..."
        // -> Krieg). Returns null when neither gives a class.
        internal static string ClassNameForItemPath(string itemPath)
        {
            if (string.IsNullOrEmpty(itemPath) == true)
            {
                return null;
            }

            foreach (var segment in itemPath.Split('.'))
            {
                if (segment.StartsWith("A_Item_", StringComparison.OrdinalIgnoreCase) == true)
                {
                    // Only a real class folder counts: the Dragon Keep
                    // class mods sit in a shared "A_Item_Lilac" folder,
                    // so an unmapped token must fall through to the
                    // item-name check below instead of returning null.
                    var className = ClassDisplayName(segment.Substring("A_Item_".Length));
                    if (string.IsNullOrEmpty(className) == false)
                    {
                        return className;
                    }
                }
            }

            var tokens = LastSegment(itemPath).Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length >= 2 &&
                string.Equals(tokens[0], "ClassMod", StringComparison.OrdinalIgnoreCase) == true)
            {
                return ClassDisplayName(tokens[1]);
            }

            return null;
        }

        private static string ClassDisplayName(string classToken)
        {
            switch (classToken)
            {
                case "Soldier":
                    return "Axton";
                case "Siren":
                    return "Maya";
                case "Merc":
                    return "Salvador";
                case "Assassin":
                    return "Zer0";
                case "Mechromancer":
                    return "Gaige";
                case "Psycho":
                    return "Krieg";
                // Pre-Sequel hunters (2026-12-04): class tokens
                // from the TPS dumps (Player Classes.json).
                case "Gladiator":
                    return "Athena";
                case "Enforcer":
                    return "Wilhelm";
                case "Lawbringer":
                    return "Nisha";
                case "Prototype":
                    return "Claptrap";
                case "Doppel":
                case "Doppelganger":
                    return "Jack";
                case "Baroness":
                    return "Aurelia";
                default:
                    return null;
            }
        }

        // Item picker group for one item: class mods split per
        // character ("Axton Class Mods", ...), everything else by its
        // item type ("Relics", "Shields", ...).
        internal static string ItemGroupName(ItemDefinition itemDef, string itemPath)
        {
            if (itemDef != null &&
                (itemDef.Type == ItemType.ClassMod || itemDef.Type == ItemType.CrossDLCClassMod))
            {
                var className = ClassNameForItemPath(itemPath);
                if (string.IsNullOrEmpty(className) == false)
                {
                    return className + " Class Mods";
                }

                return "Class Mods";
            }

            if (itemDef != null)
            {
                return ItemTypeGroupName(itemDef.Type);
            }

            return "Other";
        }

        // Item group order in the picker: the six hunters' class mods
        // first (in game order, the same order as the Vault Hunter
        // themes), then Relics, Shields, Grenade Mods, Usable Items,
        // Customizations, Mission Items, and "Other" last.
        internal static int ItemGroupOrder(string group)
        {
            switch (group)
            {
                case "Axton Class Mods":
                    return 0;
                case "Maya Class Mods":
                    return 1;
                case "Salvador Class Mods":
                    return 2;
                case "Zer0 Class Mods":
                    return 3;
                case "Gaige Class Mods":
                    return 4;
                case "Krieg Class Mods":
                    return 5;
                // Pre-Sequel hunters share the same slots (only
                // one game's groups exist in a set at a time).
                case "Athena Class Mods":
                    return 0;
                case "Wilhelm Class Mods":
                    return 1;
                case "Nisha Class Mods":
                    return 2;
                case "Claptrap Class Mods":
                    return 3;
                case "Jack Class Mods":
                    return 4;
                case "Aurelia Class Mods":
                    return 5;
                case "Relics":
                case "Oz Kits":
                    return 6;
                case "Shields":
                    return 7;
                case "Grenade Mods":
                    return 8;
                case "Usable Items":
                    return 9;
                case "Customizations":
                    return 10;
                case "Mission Items":
                    return 11;
                default:
                    return 12;
            }
        }

        // Default part for one slot of a resolved balance. The game
        // rolls these randomly; the picker needs one deterministic
        // pick, and the rule is, in order:
        // 1. Empty pool -> "None" (the slot does not apply, e.g. a
        //    pistol has no stock).
        // 2. One option -> it (body is single-option in 354 of 356
        //    concrete balances, material in 355 of 356).
        // 3. Attachment slots (sight, stock, accessory) prefer the
        //    "None" part when the pool offers one: a clean base gun.
        //    This only ever leaves a legendary without an accessory
        //    for the Infinity — the one legendary whose pool offers
        //    None, and the decoded Rapid Infinity code proves its
        //    canonical form has accessory None (Helsabot's documented
        //    exception to "purple+ must have an accessory").
        // 4. A part matching the gun's manufacturer (the decoded
        //    Infinity has a Vladof grip and sight, the Harold a
        //    Torgue grip, the Toothpick a Vladof grip and sight).
        // 5. First in pool order.
        private static string PickDefaultPart(List<string> pool, string manufacturerName, bool preferNone)
        {
            if (pool == null || pool.Count == 0)
            {
                return "None";
            }

            if (pool.Count == 1)
            {
                return pool[0];
            }

            if (preferNone == true)
            {
                foreach (var part in pool)
                {
                    if (LastSegment(part).IndexOf("None", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return part;
                    }
                }
            }

            if (string.IsNullOrEmpty(manufacturerName) == false)
            {
                foreach (var part in pool)
                {
                    var tokens = LastSegment(part).Split(
                        new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var token in tokens)
                    {
                        if (string.Equals(token, manufacturerName, StringComparison.OrdinalIgnoreCase) == true)
                        {
                            return part;
                        }
                    }
                }
            }

            return pool[0];
        }

        private static string FirstPart(List<string> pool)
        {
            if (pool == null || pool.Count == 0)
            {
                return "None";
            }

            return pool[0];
        }

        // One name-part variant out of a per-manufacturer list (a
        // barrel's titles, an accessory's prefixes): the entry whose
        // path names this gun's manufacturer ("Prefix_Torgue.",
        // "Title_Dahl."), else the first (the generic variant, e.g.
        // "Double" for Laser_Double where the Torgue one is "Double
        // Penetrating"). Returns null when the list is empty.
        private static string PickNamePartVariant(List<string> candidates, string manufacturerName)
        {
            if (candidates == null || candidates.Count == 0)
            {
                return null;
            }

            if (string.IsNullOrEmpty(manufacturerName) == false)
            {
                foreach (var candidate in candidates)
                {
                    foreach (var segment in candidate.Split('.'))
                    {
                        if (string.Equals(segment, manufacturerName, StringComparison.OrdinalIgnoreCase) == true ||
                            string.Equals(segment, "Title_" + manufacturerName, StringComparison.OrdinalIgnoreCase) == true ||
                            string.Equals(segment, "Prefix_" + manufacturerName, StringComparison.OrdinalIgnoreCase) == true)
                        {
                            return candidate;
                        }
                    }
                }
            }

            return candidates[0];
        }

        // Title for a built weapon: the barrel's own titles (one per
        // manufacturer — pick this gun's), else the weapon type's
        // titles (generic guns are named by their type, e.g. a Dahl
        // sniper is a "Callipeen"), else "None". 19 barrels have no
        // titles at all (generic/Bandit/Tediore barrels, Buzzaxe
        // blades, the Harpoon barrel); those guns fall through to the
        // type title, and the picker row shows the type name.
        private static string PickWeaponTitle(string barrelPath, WeaponTypeDefinition weaponType, string manufacturerName)
        {
            if (string.IsNullOrEmpty(barrelPath) == false && barrelPath != "None" &&
                InfoManager.WeaponParts.TryGetValue(barrelPath, out var barrel) == true)
            {
                var title = PickNamePartVariant(barrel.Titles, manufacturerName);
                if (title != null)
                {
                    return title;
                }
            }

            if (weaponType != null && weaponType.Titles != null && weaponType.Titles.Count > 0)
            {
                return weaponType.Titles[0];
            }

            return "None";
        }

        // Prefix for a built weapon, in the order the decoded codes
        // prove: barrel first, then accessory, then elemental. The
        // Toothpick's accessory carries "Deadly" and its element
        // "Incendiary", but the published code's prefix is the
        // barrel's nameless "Gemstone" prefix — so the barrel wins.
        // The Harold's barrel has no prefix, so its accessory's
        // "Double Penetrating" wins; the Infinity's barrel carries
        // "Rapid". A nameless unique prefix (Gemstone) displays as no
        // prefix word at all, which is why those guns show bare titles.
        private static string PickWeaponPrefix(string barrelPath, string accessory1Path, string elementalPath, string manufacturerName)
        {
            if (string.IsNullOrEmpty(barrelPath) == false && barrelPath != "None" &&
                InfoManager.WeaponParts.TryGetValue(barrelPath, out var barrel) == true)
            {
                var prefix = PickNamePartVariant(barrel.Prefixes, manufacturerName);
                if (prefix != null)
                {
                    return prefix;
                }
            }

            if (string.IsNullOrEmpty(accessory1Path) == false && accessory1Path != "None" &&
                InfoManager.WeaponParts.TryGetValue(accessory1Path, out var accessory) == true)
            {
                var prefix = PickNamePartVariant(accessory.Prefixes, manufacturerName);
                if (prefix != null)
                {
                    return prefix;
                }
            }

            if (string.IsNullOrEmpty(elementalPath) == false && elementalPath != "None" &&
                InfoManager.WeaponParts.TryGetValue(elementalPath, out var elemental) == true)
            {
                var prefix = PickNamePartVariant(elemental.Prefixes, manufacturerName);
                if (prefix != null)
                {
                    return prefix;
                }
            }

            return "None";
        }

        // Build a complete weapon from one balance: type, balance,
        // manufacturer, every part, prefix and title. Returns null
        // when the balance is abstract (no weapon type to resolve —
        // the Peak Opener parent and the Gremlins pistol) or the
        // resolved type does not fit. Grade and game stage stay 0,
        // exactly like the old empty New Weapon; the user syncs the
        // level afterwards. UniqueId stays 0; the caller assigns a
        // fresh one when the slot is added.
        public static BaseWeapon BuildWeapon(string balancePath, int setId)
        {
            if (string.IsNullOrEmpty(balancePath) == true)
            {
                return null;
            }

            if (InfoManager.WeaponBalance.TryGetValue(balancePath, out var balance) == false)
            {
                return null;
            }

            var weaponType = ResolveWeaponType(balance);
            if (weaponType == null)
            {
                return null;
            }

            WeaponBalanceDefinition resolved;
            try
            {
                resolved = balance.Create(weaponType);
            }
            catch (ResourceNotFoundException)
            {
                return null;
            }

            var manufacturer = resolved.Manufacturers != null && resolved.Manufacturers.Count > 0
                ? resolved.Manufacturers[0]
                : "None";
            var manufacturerName = ManufacturerShortName(manufacturer);
            var parts = resolved.Parts;

            var body = PickDefaultPart(parts.BodyParts, manufacturerName, false);
            var grip = PickDefaultPart(parts.GripParts, manufacturerName, false);
            var barrel = PickDefaultPart(parts.BarrelParts, manufacturerName, false);
            var sight = PickDefaultPart(parts.SightParts, manufacturerName, true);
            var stock = PickDefaultPart(parts.StockParts, manufacturerName, true);
            var elemental = PickDefaultPart(parts.ElementalParts, manufacturerName, false);
            var accessory1 = PickDefaultPart(parts.Accessory1Parts, manufacturerName, true);
            var accessory2 = PickDefaultPart(parts.Accessory2Parts, manufacturerName, true);
            var material = PickDefaultPart(parts.MaterialParts, manufacturerName, false);

            // A balance whose resolved pools have no body, barrel or
            // material is a parent, not a gun: the Peak Opener parent
            // (AR_PeakOpener) carries only grip/sight/stock. It must
            // not list in the picker (it would show up as a bare
            // "Rifle" with every field empty). Every concrete balance
            // has all three — verified over all 358 weapon balances.
            if (body == "None" || barrel == "None" || material == "None")
            {
                return null;
            }

            return new BaseWeapon()
            {
                WeaponType = weaponType.ResourcePath,
                Balance = balancePath,
                Manufacturer = manufacturer,
                ManufacturerGradeIndex = 0,
                BodyPart = body,
                GripPart = grip,
                BarrelPart = barrel,
                SightPart = sight,
                StockPart = stock,
                ElementalPart = elemental,
                Accessory1Part = accessory1,
                Accessory2Part = accessory2,
                MaterialPart = material,
                PrefixPart = PickWeaponPrefix(barrel, accessory1, elemental, manufacturerName),
                TitlePart = PickWeaponTitle(barrel, weaponType, manufacturerName),
                GameStage = 0,
                UniqueId = 0,
                AssetLibrarySetId = setId,
            };
        }

        // Build a complete item from one balance + one item. Returns
        // null when the balance does not fit the item. Item parts
        // take the first in the pool, per slot: the game rolls mixed
        // manufacturers for item parts (the decoded Bee is a Torgue
        // body with Tediore battery and capacitor), so there is no
        // manufacturer matching here. Slot meanings come from the
        // community homework (BLCM wiki): shields Alpha=Body,
        // Beta=Battery, Gamma=Capacitor, Delta=Accessory,
        // Material=Material; class mods Alpha=Specialization,
        // Beta=StatPrimary, Gamma=StatPrimary02, Material=StatPenalty.
        public static BaseItem BuildItem(string balancePath, string itemPath, int setId)
        {
            if (string.IsNullOrEmpty(balancePath) == true ||
                string.IsNullOrEmpty(itemPath) == true)
            {
                return null;
            }

            if (InfoManager.ItemBalance.TryGetValue(balancePath, out var balance) == false)
            {
                return null;
            }

            if (InfoManager.Items.TryGetValue(itemPath, out var item) == false)
            {
                return null;
            }

            ItemBalanceDefinition resolved;
            try
            {
                resolved = balance.Create(item);
            }
            catch (ResourceNotFoundException)
            {
                return null;
            }

            var manufacturer = resolved.Manufacturers != null && resolved.Manufacturers.Count > 0
                ? resolved.Manufacturers[0]
                : "None";
            var parts = resolved.Parts;

            var alpha = FirstPart(parts.AlphaParts);
            var beta = FirstPart(parts.BetaParts);
            var gamma = FirstPart(parts.GammaParts);
            var delta = FirstPart(parts.DeltaParts);
            var epsilon = FirstPart(parts.EpsilonParts);
            var zeta = FirstPart(parts.ZetaParts);
            var eta = FirstPart(parts.EtaParts);
            var theta = FirstPart(parts.ThetaParts);
            var material = FirstPart(parts.MaterialParts);

            string title;
            string prefix;
            if (item.HasFullName == true)
            {
                // The item's own name is the whole name (the Bee, the
                // Retainer, every relic and customization): the
                // decoded codes carry PrefixPart/TitlePart "None".
                title = "None";
                prefix = "None";
            }
            else
            {
                title = item.Titles != null && item.Titles.Count > 0
                    ? item.Titles[0]
                    : PickItemNamePart(
                        new[] { alpha, beta, gamma, delta, epsilon, zeta, eta, theta, material },
                        part => part.Titles);
                prefix = item.Prefixes != null && item.Prefixes.Count > 0
                    ? item.Prefixes[0]
                    : PickItemNamePart(
                        new[] { alpha, beta, gamma, delta, epsilon, zeta, eta, theta, material },
                        part => part.Prefixes);
            }

            return new BaseItem()
            {
                Item = itemPath,
                Balance = balancePath,
                Manufacturer = manufacturer,
                ManufacturerGradeIndex = 0,
                AlphaPart = alpha,
                BetaPart = beta,
                GammaPart = gamma,
                DeltaPart = delta,
                EpsilonPart = epsilon,
                ZetaPart = zeta,
                EtaPart = eta,
                ThetaPart = theta,
                MaterialPart = material,
                PrefixPart = prefix ?? "None",
                TitlePart = title ?? "None",
                GameStage = 0,
                UniqueId = 0,
                AssetLibrarySetId = setId,
            };
        }

        // First title/prefix carried by one of the picked parts, in
        // slot order. Used for items whose own definition has no
        // titles: the Bee's title lives on its Delta (accessory) part.
        private static string PickItemNamePart(
            IEnumerable<string> partPaths,
            Func<ItemPartDefinition, List<string>> select)
        {
            foreach (var partPath in partPaths)
            {
                if (string.IsNullOrEmpty(partPath) == true || partPath == "None")
                {
                    continue;
                }

                if (InfoManager.ItemParts.TryGetValue(partPath, out var part) == false)
                {
                    continue;
                }

                var names = select(part);
                if (names != null && names.Count > 0)
                {
                    return names[0];
                }
            }

            return null;
        }

        // Every concrete weapon balance in one set, by real name.
        // True when a set has at least one weapon the picker can list.
        // Sets with no weapons (Mechromancer, the customization-only
        // packs) stay out of the New Weapon menu; they still list in
        // the New Item menu, where they do have items.
        public static bool HasListableWeapons(int setId)
        {
            return GetWeaponPickerEntries(setId).Count > 0;
        }

        public static List<PickerEntry> GetWeaponPickerEntries(int setId)
        {
            EnsureIndexes();

            var entries = new List<PickerEntry>();
            if (InfoManager.AssetLibraryManager.TryGetSet(setId, out var set) == false ||
                set == null ||
                set.Libraries == null ||
                set.Libraries.TryGetValue(AssetGroup.BalanceDefs, out var library) == false ||
                library == null)
            {
                return entries;
            }

            foreach (var balancePath in library.GetAssets())
            {
                if (balancePath == "None")
                {
                    continue;
                }

                if (InfoManager.WeaponBalance.TryGetValue(balancePath, out var balance) == false)
                {
                    continue;
                }

                // Krieg's Buzzaxe (Psycho Pack) is a skill weapon, not a
                // gun you can use: putting it in the backpack crashes the
                // game when you try to use it, so it never lists here.
                if (balancePath == "GD_Lilac_SkillsBase.Buzzaxe.Buzzaxe")
                {
                    continue;
                }

                var weapon = BuildWeapon(balancePath, setId);
                if (weapon == null)
                {
                    continue;
                }

                var group = "Other";
                if (InfoManager.WeaponTypes.TryGetValue(weapon.WeaponType, out var weaponType) == true)
                {
                    group = WeaponFamilyName(weaponType.Type);
                }

                var rarity = RarityForBalance(balancePath);
                entries.Add(new PickerEntry()
                {
                    BalancePath = balancePath,
                    DisplayName = WeaponDisplayName(weapon),
                    Detail = HybridViewModel.FriendlyPartName(balancePath),
                    Group = group,
                    SubGroup = rarity,
                    GroupOrder = WeaponFamilyOrder(group),
                    SubGroupOrder = RarityOrder(rarity),
                    IsGemstone = IsGemstonePrefix(weapon.PrefixPart),
                });
            }

            entries.Sort((a, b) =>
            {
                var group = a.GroupOrder.CompareTo(b.GroupOrder);
                if (group != 0)
                {
                    return group;
                }

                var subGroup = a.SubGroupOrder.CompareTo(b.SubGroupOrder);
                return subGroup != 0
                    ? subGroup
                    : string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
            });
            return entries;
        }

        // Every concrete item balance in one set, by real name. One
        // row per (balance, item): a Dragon Keep class-mod balance
        // covers nine alignment variants of one class mod.
        public static List<PickerEntry> GetItemPickerEntries(int setId)
        {
            EnsureIndexes();

            var entries = new List<PickerEntry>();
            if (InfoManager.AssetLibraryManager.TryGetSet(setId, out var set) == false ||
                set == null ||
                set.Libraries == null ||
                set.Libraries.TryGetValue(AssetGroup.BalanceDefs, out var library) == false ||
                library == null)
            {
                return entries;
            }

            foreach (var balancePath in library.GetAssets())
            {
                if (balancePath == "None")
                {
                    continue;
                }

                if (InfoManager.ItemBalance.TryGetValue(balancePath, out var balance) == false)
                {
                    continue;
                }

                foreach (var itemPath in ResolveItemPaths(balance))
                {
                    var item = BuildItem(balancePath, itemPath, setId);
                    if (item == null)
                    {
                        continue;
                    }

                    var group = "Other";
                    if (InfoManager.Items.TryGetValue(itemPath, out var itemDef) == true)
                    {
                        group = ItemGroupName(itemDef, itemPath);
                    }

                    entries.Add(new PickerEntry()
                    {
                        BalancePath = balancePath,
                        ItemPath = itemPath,
                        DisplayName = ItemDisplayName(item),
                        Detail = HybridViewModel.FriendlyPartName(balancePath),
                        Group = group,
                        GroupOrder = ItemGroupOrder(group),
                    });
                }
            }

            entries.Sort((a, b) =>
            {
                var group = a.GroupOrder.CompareTo(b.GroupOrder);
                return group != 0
                    ? group
                    : string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
            });
            return entries;
        }

        // Added 2026-12-01: the Custom Items picker lists — the
        // built-in catalog plus the community catalog (cache), one
        // row per entry, grouped by catalog group with the weapon
        // family (weapons) as the second level. Picking a row
        // builds through CustomItems, not the balance pools, so
        // impossible part combos survive intact.
        public static List<PickerEntry> GetCustomWeaponPickerEntries()
        {
            var entries = new List<PickerEntry>();
            foreach (var custom in CustomItems.GetAllEntries())
            {
                if (custom.IsWeapon == false)
                {
                    continue;
                }

                entries.Add(CustomPickerEntry(custom, custom.Type));
            }

            SortCustomEntries(entries, true);
            return entries;
        }

        public static List<PickerEntry> GetCustomItemPickerEntries()
        {
            var entries = new List<PickerEntry>();
            foreach (var custom in CustomItems.GetAllEntries())
            {
                if (custom.IsWeapon == true)
                {
                    continue;
                }

                entries.Add(CustomPickerEntry(custom, null));
            }

            SortCustomEntries(entries, false);
            return entries;
        }

        private static PickerEntry CustomPickerEntry(
            CustomItems.CustomItemEntry custom, string subGroup)
        {
            var detail = custom.Description ?? string.Empty;
            if (string.IsNullOrEmpty(custom.Author) == false)
            {
                detail = detail.Length > 0
                    ? detail + " — by " + custom.Author
                    : "by " + custom.Author;
            }

            return new PickerEntry()
            {
                BalancePath = custom.Balance,
                ItemPath = custom.Item,
                DisplayName = custom.Name + " (modded)",
                Detail = detail,
                Group = custom.Group,
                SubGroup = subGroup,
                GroupOrder = CustomItems.GroupOrder(custom.Group),
                SubGroupOrder = 0,
                Custom = custom,
                Note = CustomItems.DisplayNote(custom),
                ScreenshotPath = custom.ScreenshotPath,
            };
        }

        private static void SortCustomEntries(List<PickerEntry> entries, bool weapons)
        {
            entries.Sort((a, b) =>
            {
                var group = a.GroupOrder.CompareTo(b.GroupOrder);
                if (group != 0)
                {
                    return group;
                }

                if (weapons == true)
                {
                    var subGroup = string.Compare(
                        a.SubGroup, b.SubGroup, StringComparison.Ordinal);
                    if (subGroup != 0)
                    {
                        return subGroup;
                    }
                }

                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
            });
        }

        // Display name for a built weapon: prefix + title from the
        // name parts, exactly like the slot list shows it; a weapon
        // with no title word falls back to its type name ("Dahl
        // Assault Rifle") instead of "Unknown Weapon".
        internal static string WeaponDisplayName(BaseWeapon weapon)
        {
            if (weapon.TitlePart != "None" &&
                InfoManager.WeaponNameParts.TryGetValue(weapon.TitlePart, out var titlePart) == true &&
                string.IsNullOrEmpty(titlePart.Name) == false)
            {
                var text = titlePart.Name;

                if (weapon.PrefixPart != "None" &&
                    InfoManager.WeaponNameParts.TryGetValue(weapon.PrefixPart, out var prefixPart) == true &&
                    string.IsNullOrEmpty(prefixPart.Name) == false)
                {
                    text = prefixPart.Name + " " + text;
                }

                return text;
            }

            return HybridViewModel.FriendlyPartName(weapon.WeaponType);
        }

        // Display name for a built item, same shape as the slot list:
        // the item's own name, else title, plus prefix.
        internal static string ItemDisplayName(BaseItem item)
        {
            string name = null;
            var hasFullName = false;

            if (item.Item != "None" &&
                InfoManager.Items.TryGetValue(item.Item, out var itemDef) == true)
            {
                name = itemDef.Name;
                hasFullName = itemDef.HasFullName;
            }

            if (hasFullName == false &&
                item.TitlePart != "None" &&
                InfoManager.ItemNameParts.TryGetValue(item.TitlePart, out var titlePart) == true)
            {
                name = titlePart.Name;
            }

            if (name != null &&
                item.PrefixPart != "None" &&
                InfoManager.ItemNameParts.TryGetValue(item.PrefixPart, out var prefixPart) == true &&
                string.IsNullOrEmpty(prefixPart.Name) == false)
            {
                name = prefixPart.Name + " " + name;
            }

            if (string.IsNullOrEmpty(name) == false)
            {
                return name;
            }

            return HybridViewModel.FriendlyPartName(item.Item);
        }

        // First non-null WeaponType walking a balance's base chain —
        // the same walk IsSuitableFor does, without a Create call.
        private static WeaponTypeDefinition ResolveWeaponType(WeaponBalanceDefinition balance)
        {
            var current = balance;
            while (current != null)
            {
                if (current.WeaponType != null)
                {
                    return current.WeaponType;
                }

                current = current.Base;
            }

            return null;
        }

        // Item paths a balance covers: the single Item at the first
        // level that defines one, or the Items list there (Dragon
        // Keep class-mod balances list nine alignment variants).
        // Used by the picker and by the display-name registry.
        internal static List<string> ResolveItemPaths(ItemBalanceDefinition balance)
        {
            var current = balance;
            while (current != null)
            {
                if (current.Item != null)
                {
                    return new List<string>() { current.Item.ResourcePath };
                }

                if (current.Items != null && current.Items.Count > 0)
                {
                    return current.Items
                        .Where(item => item != null)
                        .Select(item => item.ResourcePath)
                        .ToList();
                }

                current = current.Base;
            }

            return new List<string>();
        }

        private static string LastSegment(string path)
        {
            var index = path.LastIndexOf('.');
            return index < 0 ? path : path.Substring(index + 1);
        }

        private static string ManufacturerShortName(string manufacturerPath)
        {
            if (string.IsNullOrEmpty(manufacturerPath) == true || manufacturerPath == "None")
            {
                return null;
            }

            return LastSegment(manufacturerPath);
        }
    }
}
