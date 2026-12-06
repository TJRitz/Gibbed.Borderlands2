// Added 2026-12-05: BL1 pick-a-weapon / pick-an-item builder
// (TJ Ritz's fork, zlib). The BL1 counterpart of PickerBuilder:
// BL1 has no balances, so a legitimate gun is a Type + its
// family Grade + a Manufacturer + parts from the manifest
// pools. Parts default by family first (a revolver gets
// revolver parts), then manufacturer match, then
// sample-verified parts — the same deterministic spirit as
// the BL2 picker's defaults, checked against Terry's real
// guns (family-matched bodies/barrels, pearlescent grades
// riding CustomWeap stock definitions). Unique and
// pearlescent weapons list under their real names with their
// stock grades and unique titles. The picker only builds the
// starting point; every part stays changeable afterwards
// (warn-only, never blocked).

using System;
using System.Collections.Generic;
using System.Linq;
using Gibbed.Borderlands2.FileFormats.WillowOneSave;
using Gibbed.Borderlands2.GameInfo.Bl1;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class Bl1PickerBuilder
    {
        internal sealed class PickerEntry
        {
            public string TypePath { get; set; }
            // Stock/custom grade override (unique weapons and
            // custom items carry their definition in the grade
            // slot); null = the family grade.
            public string GradeOverride { get; set; }
            // Unique title override when the stock definition
            // has a matching unique title part.
            public string TitleOverride { get; set; }
            public string DisplayName { get; set; }
            public string Detail { get; set; }
            public string Group { get; set; }
            public int GroupOrder { get; set; }
            // DLC grouping (1.4.3, Terry: group like BL2's New
            // Weapon picker — pick a DLC, see that DLC's gear).
            // Derived from the dlcN_ package prefix on the
            // entry's grade/type path; names and order match the
            // BL1 missions DLC grouping.
            public string Dlc { get; set; }
            public int DlcOrder { get; set; }
            public bool IsWeapon { get; set; }
        }

        // Weapon family (package token) -> picker group.
        private static readonly Dictionary<string, string> _WeaponGroups =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "repeater_pistol", "Pistols" },
                { "machine_pistol", "Pistols" },
                { "revolver_pistol", "Pistols" },
                { "patrol_smg", "SMGs" },
                { "assault_shotgun", "Shotguns" },
                { "combat_shotgun", "Shotguns" },
                { "sniper_rifle", "Sniper Rifles" },
                { "sniper_rifle_semiauto", "Sniper Rifles" },
                { "combat_rifle", "Assault Rifles" },
                { "support_machinegun", "Assault Rifles" },
                { "rocket_launcher", "Launchers" },
                { "grenade_launcher", "Launchers" },
                { "alien_rifle", "Eridian Weapons" },
            };

        // Weapon family -> its ItemGrade path (the grades table
        // keys grades by family; Eridian subtypes map to their
        // closest Eridian grade).
        private static readonly Dictionary<string, string> _WeaponGrades =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "repeater_pistol", "gd_itemgrades.Weapons.ItemGrade_Weapon_RepeaterPistol" },
                { "machine_pistol", "gd_itemgrades.Weapons.ItemGrade_Weapon_MachinePistol" },
                { "revolver_pistol", "gd_itemgrades.Weapons.ItemGrade_Weapon_RevolverPistol" },
                { "patrol_smg", "gd_itemgrades.Weapons.ItemGrade_Weapon_PatrolSMG" },
                { "assault_shotgun", "gd_itemgrades.Weapons.ItemGrade_Weapon_AssaultShotgun" },
                { "combat_shotgun", "gd_itemgrades.Weapons.ItemGrade_Weapon_CombatShotgun" },
                { "sniper_rifle", "gd_itemgrades.Weapons.ItemGrade_Weapon_SniperRifle" },
                { "sniper_rifle_semiauto", "gd_itemgrades.Weapons.ItemGrade_Weapon_SemiAutoSniperRifle" },
                { "combat_rifle", "gd_itemgrades.Weapons.ItemGrade_Weapon_CombatRifle" },
                { "support_machinegun", "gd_itemgrades.Weapons.ItemGrade_Weapon_SupportMachineGun" },
                { "rocket_launcher", "gd_itemgrades.Weapons.ItemGrade_Weapon_Launcher_Rocket" },
                { "grenade_launcher", "gd_itemgrades.Weapons.ItemGrade_Weapon_Launcher_Grenade" },
                { "eridan_cannon", "gd_itemgrades.Weapons_Eridan.ItemGrade_Eridan_Cannon" },
                { "eridan_blaster", "gd_itemgrades.Weapons_Eridan.ItemGrade_Eridan_SMG_Blaster" },
                { "eridan_acid_storm", "gd_itemgrades.Weapons_Eridan.ItemGrade_Eridan_SMG_Blaster" },
                { "eridan_fire_storm", "gd_itemgrades.Weapons_Eridan.ItemGrade_Eridan_SMG_Blaster" },
                { "eridan_shockgun", "gd_itemgrades.Weapons_Eridan.ItemGrade_Eridan_Shotgun_ThunderStorm" },
                { "eridan_thunder_storm", "gd_itemgrades.Weapons_Eridan.ItemGrade_Eridan_Shotgun_ThunderStorm" },
                { "eridan_lightning", "gd_itemgrades.Weapons_Eridan.ItemGrade_Eridan_Sniper_Railgun" },
                { "eridan_elementalgun", "dlc3_gd_itemgrades.dlc3_Weapons_Eridan.ItemGrade_Eridan_Rifle_SplatGun" },
            };

        // Families whose parts cross into a sibling family in
        // real guns (the Serpens is a support machine gun built
        // from combat-rifle body/barrel parts).
        private static readonly Dictionary<string, string[]> _FamilyAliases =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "support_machinegun", new[] { "combat_rifle" } },
                { "combat_rifle", new[] { "support_machinegun" } },
                { "sniper_rifle_semiauto", new[] { "sniper_rifle" } },
                { "assault_shotgun", new[] { "combat_shotgun" } },
                { "combat_shotgun", new[] { "assault_shotgun" } },
            };

        // DLC names/order match the BL1 missions grouping
        // (Bl1QuestRow.GroupOrderFor): release order, Base Game
        // first. Gear paths carry the DLC as a dlcN_ package
        // prefix (dlc3_gd_customweapons = Knoxx); anything else
        // is base game. DLCs with no gear in the manifest simply
        // produce no group.
        internal static string DlcForPath(string path, out int order)
        {
            var first = (path ?? string.Empty).Split('.')[0];
            if (first.StartsWith("dlc1", StringComparison.OrdinalIgnoreCase) == true)
            {
                order = 1;
                return "The Zombie Island of Dr. Ned";
            }

            if (first.StartsWith("dlc2", StringComparison.OrdinalIgnoreCase) == true)
            {
                order = 2;
                return "Mad Moxxi's Underdome Riot";
            }

            if (first.StartsWith("dlc3", StringComparison.OrdinalIgnoreCase) == true)
            {
                order = 3;
                return "The Secret Armory of General Knoxx";
            }

            if (first.StartsWith("dlc4", StringComparison.OrdinalIgnoreCase) == true)
            {
                order = 4;
                return "Claptrap's New Robot Revolution";
            }

            order = 0;
            return "Base Game";
        }

        private static int GroupOrder(string group)
        {
            switch (group)
            {
                case "Pistols": return 0;
                case "SMGs": return 1;
                case "Shotguns": return 2;
                case "Sniper Rifles": return 3;
                case "Assault Rifles": return 4;
                case "Launchers": return 5;
                case "Eridian Weapons": return 6;
                case "Unique Weapons": return 7;
                case "Shields": return 0;
                case "Class Mods": return 1;
                case "Grenade Mods": return 2;
                case "Elemental Artifacts": return 3;
                default: return 8;
            }
        }

        private static string LastSegment(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return string.Empty;
            }

            var dot = path.LastIndexOf('.');
            return dot >= 0 ? path.Substring(dot + 1) : path;
        }

        private static string FamilyOfType(string typePath)
        {
            var first = (typePath ?? string.Empty).Split('.')[0];
            const string prefix = "gd_weap_";
            return first.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true
                ? first.Substring(prefix.Length)
                : first;
        }

        private static string FriendlyTypeName(string typePath)
        {
            var last = LastSegment(typePath);
            foreach (var token in new[] { "WeaponType_", "BSG_WeaponType_", "Item_", "ElementalArtifact_" })
            {
                if (last.StartsWith(token, StringComparison.OrdinalIgnoreCase) == true)
                {
                    last = last.Substring(token.Length);
                    break;
                }
            }

            return last.Replace('_', ' ');
        }

        public static List<PickerEntry> GetWeaponEntries()
        {
            var entries = new List<PickerEntry>();
            foreach (var type in Bl1Data.PartsForSlot("Type", true))
            {
                if (type.Path.IndexOf("A_Item", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    type.Path.IndexOf("LoyaltyDeck", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                var family = FamilyOfType(type.Path);
                string group;
                if (_WeaponGroups.TryGetValue(family, out group) == false)
                {
                    continue;
                }

                int dlcOrder;
                var dlc = DlcForPath(type.Path, out dlcOrder);
                entries.Add(new PickerEntry
                {
                    TypePath = type.Path,
                    DisplayName = FriendlyTypeName(type.Path),
                    Detail = group,
                    Group = group,
                    GroupOrder = GroupOrder(group),
                    Dlc = dlc,
                    DlcOrder = dlcOrder,
                    IsWeapon = true,
                });
            }

            // Unique / pearlescent / stock weapons: the stock
            // definitions ride in the grade slot. Each lists by
            // its real name and builds on its family type.
            foreach (var stock in Bl1Data.PartsForSlot("Grade", true))
            {
                if (stock.Path.IndexOf("CustomWeap_", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                var typePath = TypeForStockWeapon(stock.Path);
                if (typePath == null)
                {
                    continue;
                }

                int dlcOrder;
                var dlc = DlcForPath(stock.Path, out dlcOrder);
                entries.Add(new PickerEntry
                {
                    TypePath = typePath,
                    GradeOverride = stock.Path,
                    TitleOverride = TitleForStockWeapon(stock.Path),
                    DisplayName = FriendlyStockName(stock.Path),
                    Detail = "Unique Weapon",
                    Group = "Unique Weapons",
                    GroupOrder = GroupOrder("Unique Weapons"),
                    Dlc = dlc,
                    DlcOrder = dlcOrder,
                    IsWeapon = true,
                });
            }

            entries.Sort((a, b) =>
            {
                var dlc = a.DlcOrder.CompareTo(b.DlcOrder);
                if (dlc != 0)
                {
                    return dlc;
                }

                var group = a.GroupOrder.CompareTo(b.GroupOrder);
                return group != 0
                    ? group
                    : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            return entries;
        }

        private static string FriendlyStockName(string stockPath)
        {
            var last = LastSegment(stockPath);
            const string token = "CustomWeap_";
            if (last.StartsWith(token, StringComparison.OrdinalIgnoreCase) == true)
            {
                last = last.Substring(token.Length);
            }

            var parts = last.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            // CustomWeap_<Family>_<Manufacturer><Name>: the name
            // is the last token with the manufacturer split off
            // when it is a known manufacturer word.
            var name = parts.Length > 0 ? parts[parts.Length - 1] : last;
            foreach (var manufacturer in Bl1Data.PartsForSlot("Manufacturer", true))
            {
                var mfrName = Bl1Data.ManufacturerDisplayName(manufacturer.Path).Trim();
                if (mfrName.Length > 0 &&
                    name.StartsWith(mfrName, StringComparison.OrdinalIgnoreCase) == true &&
                    name.Length > mfrName.Length)
                {
                    return mfrName + " " + name.Substring(mfrName.Length);
                }
            }

            return name.Replace('_', ' ');
        }

        private static string TypeForStockWeapon(string stockPath)
        {
            var last = LastSegment(stockPath);
            var familyToken = last.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (familyToken.Length < 2)
            {
                return null;
            }

            // CustomWeap_<Family>_<...>: family token in CamelCase.
            var camel = familyToken[1];
            foreach (var type in Bl1Data.PartsForSlot("Type", true))
            {
                var family = FamilyOfType(type.Path).Replace("_", string.Empty);
                if (string.Equals(family, camel, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return type.Path;
                }
            }

            // A few stock families name the type differently.
            switch (camel)
            {
                case "Repeater":
                    return "gd_weap_repeater_pistol.A_Weapon.WeaponType_repeater_pistol";
                case "Revolver":
                    return "gd_weap_revolver_pistol.A_Weapon.WeaponType_revolver_pistol";
                case "SMG":
                    return "gd_weap_patrol_smg.A_Weapon.WeaponType_patrol_smg";
                case "SupportMG":
                    return "gd_weap_support_machinegun.A_Weapon.WeaponType_support_machinegun";
                case "Eridan":
                    return "gd_weap_alien_rifle.A_Rifle.a_weap.WeaponType_Eridan_Elementalgun";
                default:
                    return null;
            }
        }

        private static string TitleForStockWeapon(string stockPath)
        {
            var stockName = FriendlyStockName(stockPath).Replace(" ", string.Empty);
            foreach (var title in Bl1Data.PartsForSlot("Title", true))
            {
                var last = LastSegment(title.Path).Replace("_", string.Empty);
                if (last.IndexOf(stockName, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return title.Path;
                }
            }

            return null;
        }

        public static List<PickerEntry> GetItemEntries()
        {
            var entries = new List<PickerEntry>();
            foreach (var type in Bl1Data.PartsForSlot("Type", false))
            {
                var group = ItemGroupForType(type.Path);
                var grade = GradeForItemType(type.Path);
                int dlcOrder;
                var dlc = DlcForPath(grade ?? type.Path, out dlcOrder);
                entries.Add(new PickerEntry
                {
                    TypePath = type.Path,
                    GradeOverride = grade,
                    DisplayName = FriendlyItemName(type.Path),
                    Detail = group,
                    Group = group,
                    GroupOrder = GroupOrder(group),
                    Dlc = dlc,
                    DlcOrder = dlcOrder,
                    IsWeapon = false,
                });
            }

            entries.Sort((a, b) =>
            {
                var dlc = a.DlcOrder.CompareTo(b.DlcOrder);
                if (dlc != 0)
                {
                    return dlc;
                }

                var group = a.GroupOrder.CompareTo(b.GroupOrder);
                return group != 0
                    ? group
                    : string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            return entries;
        }

        private static string ItemGroupForType(string typePath)
        {
            var path = typePath ?? string.Empty;
            if (path.IndexOf("gd_shields", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Shields";
            }

            if (path.IndexOf("CommandDeck", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("ClassMod", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("LoyaltyDeck", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Class Mods";
            }

            if (path.IndexOf("GrenadeMod", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("GrenadeMOD", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("FireGrenade", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Grenade Mods";
            }

            if (path.IndexOf("ElementalArtifact", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("CustomItem_Elemental", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Elemental Artifacts";
            }

            return "Other Items";
        }

        private static string FriendlyItemName(string typePath)
        {
            var last = LastSegment(typePath);
            foreach (var token in new[] { "CustomItem_", "Item_", "INV_" })
            {
                if (last.StartsWith(token, StringComparison.OrdinalIgnoreCase) == true)
                {
                    last = last.Substring(token.Length);
                    break;
                }
            }

            return last.Replace('_', ' ');
        }

        private static string GradeForItemType(string typePath)
        {
            var path = typePath ?? string.Empty;
            // Custom items carry their definition in the grade
            // slot (real saves: grade=CustomItem_Shield_KingWeeWee,
            // type=Item_Shield).
            if (path.IndexOf("CustomItem_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return path;
            }

            if (path.IndexOf("gd_shields.A_Item_stock", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "gd_itemgrades.Gear.ItemGrade_Gear_Shield_Stock";
            }

            if (path.IndexOf("gd_shields", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "gd_itemgrades.Gear.ItemGrade_Gear_Shield";
            }

            foreach (var character in new[] { "Brick", "Lilith", "Mordecai", "Roland" })
            {
                if (path.IndexOf("CommandDeck_" + character, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "gd_itemgrades.Gear.ItemGrade_Gear_ComDeck_" + character;
                }

                if (path.IndexOf("ElementalArtifact_" + character, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "gd_itemgrades.ElementalUpgrades.ItemGrade_Elemental_" + character;
                }

                if (path.IndexOf("LoyaltyDeck_" + character, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "dlc3_gd_itemgrades.dlc3_Gear.ItemGrade_Gear_LoyaltyDeck_" + character;
                }
            }

            if (path.IndexOf("LoyaltyDeck_Gearbox", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "dlc3_gd_itemgrades.dlc3_Gear.ItemGrade_Gear_LoyaltyDeck_Gearbox";
            }

            if (path.IndexOf("CommandDeck_Loyalty", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "gd_itemgrades.Gear.ItemGrade_Gear_ComDeck_Loyalty";
            }

            if (path.IndexOf("GrenadeModulator_Stock", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "gd_itemgrades.Gear.ItemGrade_Gear_GrenadeMODs_Stock";
            }

            if (path.IndexOf("GrenadeModulator", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "gd_itemgrades.Gear.ItemGrade_Gear_GrenadeMODs";
            }

            if (path.IndexOf("FireGrenade", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "gd_itemgrades.Gear.ItemGrade_Gear_FireGrenadeForPsychos";
            }

            return null;
        }

        // The type a custom item builds on: custom shields sit
        // on Item_Shield, custom elemental artifacts on the
        // character's ElementalArtifact type.
        private static string BuildTypeForItem(PickerEntry entry)
        {
            var path = entry.TypePath;
            if (path.IndexOf("CustomItem_Shield", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("CustomItem_Gear_Shield", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "gd_shields.A_Item.Item_Shield";
            }

            if (path.IndexOf("CustomItem_GrenadeMOD", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "gd_tunercuffs.A_Item.Item_GrenadeModulator";
            }

            if (path.IndexOf("CustomItem_Elemental_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                foreach (var character in new[] { "Brick", "Lilith", "Mordecai", "Roland" })
                {
                    if (path.IndexOf("Elemental_" + character, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return "gd_ElementalUpgrade.A_Item.ElementalArtifact_" + character;
                    }
                }
            }

            if (path.IndexOf("CustomItem_ClassMod_", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // DLC3 class mods: Marine=Roland, Ogre=Brick,
                // Specter=Lilith, Truxican=Mordecai.
                if (path.IndexOf("Marine", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "gd_CommandDecks.A_Item.Item_CommandDeck_Roland";
                }

                if (path.IndexOf("Ogre", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "gd_CommandDecks.A_Item.Item_CommandDeck_Brick";
                }

                if (path.IndexOf("Specter", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "gd_CommandDecks.A_Item.Item_CommandDeck_Lilith";
                }

                if (path.IndexOf("Truxican", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "gd_CommandDecks.A_Item.Item_CommandDeck_Mordecai";
                }
            }

            if (path.IndexOf("LoyaltyDeck", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                foreach (var character in new[] { "Brick", "Lilith", "Mordecai", "Roland" })
                {
                    if (path.IndexOf("LoyaltyDeck_" + character, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return "gd_CommandDecks.A_Item.Item_CommandDeck_" + character;
                    }
                }
            }

            return path;
        }

        // Default manufacturer for a family: the one with the
        // most sample-verified parts in the family (deterministic).
        public static string DefaultManufacturerForFamily(string family, bool isWeapon)
        {
            var best = (string)null;
            var bestScore = -1;
            foreach (var manufacturer in Bl1Data.PartsForSlot("Manufacturer", isWeapon))
            {
                var mfrName = Bl1Data.ManufacturerDisplayName(manufacturer.Path).Trim();
                var score = 0;
                foreach (var slot in new[] { "Body", "Barrel", "Material", "Title" })
                {
                    foreach (var part in Bl1Data.PartsForSlot(slot, isWeapon))
                    {
                        if (FamilyMatches(part.Path, family) == true &&
                            string.Equals((part.Manufacturer ?? string.Empty).Trim(), mfrName, StringComparison.OrdinalIgnoreCase) == true)
                        {
                            score += part.SampleVerified == true ? 2 : 1;
                        }
                    }
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = manufacturer.Path;
                }
            }

            return best;
        }

        private static bool FamilyMatches(string partPath, string family)
        {
            if (partPath == null || family == null)
            {
                return false;
            }

            if (partPath.StartsWith("gd_weap_" + family + ".", StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }

            string[] aliases;
            if (_FamilyAliases.TryGetValue(family, out aliases) == true)
            {
                foreach (var alias in aliases)
                {
                    if (partPath.StartsWith("gd_weap_" + alias + ".", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static int PartScore(Bl1PartEntry part, string family, string manufacturerName, bool isWeapon)
        {
            var score = 0;
            if (family != null &&
                (isWeapon == true
                    ? FamilyMatches(part.Path, family)
                    : ItemFamilyMatches(part.Path, family)) == true)
            {
                score += 3;
            }

            if (string.IsNullOrEmpty(manufacturerName) == false &&
                string.Equals((part.Manufacturer ?? string.Empty).Trim(), manufacturerName, StringComparison.OrdinalIgnoreCase) == true)
            {
                score += 2;
            }

            if (part.SampleVerified == true)
            {
                score += 1;
            }

            return score;
        }

        // Pick the default part for one slot. Required slots
        // (body, grip, magazine, barrel, material, title) always
        // land on a real part; optional slots (sight, stock,
        // action, accessory, prefix, sides) land on None when
        // nothing in the pool fits the family/manufacturer —
        // a clean base gun, like the BL2 picker.
        private static string PickPart(string slot, bool isWeapon, string family, string manufacturerName, bool required)
        {
            var pool = Bl1Data.PartsForSlot(slot, isWeapon)
                .Where(p => Bl1Data.IsNone(p.Path) == false)
                .ToList();
            if (pool.Count == 0)
            {
                return "None";
            }

            Bl1PartEntry best = null;
            var bestScore = -1;
            foreach (var part in pool)
            {
                var score = PartScore(part, family, manufacturerName, isWeapon);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = part;
                }
            }

            if (required == false && bestScore == 0)
            {
                return "None";
            }

            return best.Path;
        }

        public static Bl1Weapon BuildWeapon(PickerEntry entry, string manufacturerPath, int quality, int levelRequirement)
        {
            var family = FamilyOfType(entry.TypePath);
            var manufacturerName = Bl1Data.ManufacturerDisplayName(manufacturerPath).Trim();
            string grade;
            if (entry.GradeOverride != null)
            {
                grade = entry.GradeOverride;
            }
            else if (_WeaponGrades.TryGetValue(family, out grade) == false)
            {
                // Eridian subtypes key on their subtype name.
                var subtype = LastSegment(entry.TypePath).Replace("WeaponType_", string.Empty).ToLowerInvariant();
                if (_WeaponGrades.TryGetValue(subtype, out grade) == false)
                {
                    grade = PickPart("Grade", true, family, manufacturerName, true);
                }
            }

            var weapon = new Bl1Weapon
            {
                Grade = grade,
                Manufacturer = manufacturerPath,
                Type = entry.TypePath,
                Body = PickPart("Body", true, family, manufacturerName, true),
                Grip = PickPart("Grip", true, family, manufacturerName, true),
                Magazine = PickPart("Magazine", true, family, manufacturerName, true),
                Barrel = PickPart("Barrel", true, family, manufacturerName, true),
                Sight = PickPart("Sight", true, family, manufacturerName, false),
                Stock = PickPart("Stock", true, family, manufacturerName, false),
                Action = PickPart("Action", true, family, manufacturerName, false),
                Accessory = PickPart("Accessory", true, family, manufacturerName, false),
                Material = PickPart("Material", true, family, manufacturerName, true),
                Prefix = PickPart("Prefix", true, family, manufacturerName, false),
                Title = entry.TitleOverride ?? PickPart("Title", true, family, manufacturerName, true),
                Quality = Math.Max(0, Math.Min(5, quality)),
                LevelIndex = levelRequirement <= 0 ? 0 : levelRequirement + 2,
                AmmoOrQuantity = 0,
                EquipSlot = 0,
            };
            return weapon;
        }

        public static Bl1Item BuildItem(PickerEntry entry, string manufacturerPath, int quality, int levelRequirement)
        {
            var typePath = BuildTypeForItem(entry);
            var family = ItemFamilyToken(typePath);
            var manufacturerName = Bl1Data.ManufacturerDisplayName(manufacturerPath).Trim();
            var grade = entry.GradeOverride ?? PickPart("Grade", false, null, manufacturerName, true);
            var item = new Bl1Item
            {
                Grade = grade,
                Type = typePath,
                Body = PickPart("Body", false, family, manufacturerName, true),
                LeftSide = PickPart("LeftSide", false, family, manufacturerName, false),
                RightSide = PickPart("RightSide", false, family, manufacturerName, false),
                Material = PickPart("Material", false, family, manufacturerName, true),
                Manufacturer = manufacturerPath,
                Prefix = PickPart("Prefix", false, family, manufacturerName, false),
                Title = PickPart("Title", false, family, manufacturerName, true),
                Quality = Math.Max(0, Math.Min(5, quality)),
                LevelIndex = levelRequirement <= 0 ? 0 : levelRequirement + 2,
                AmmoOrQuantity = 1,
                EquipSlot = 0,
            };
            return item;
        }

        // Item part families ride the package token (gd_shields,
        // gd_CommandDecks, gd_tunercuffs, gd_ElementalUpgrade).
        private static string ItemFamilyToken(string typePath)
        {
            var first = (typePath ?? string.Empty).Split('.')[0];
            return first;
        }

        // Item part family matching uses the package token
        // directly (FamilyMatches is weapon-shaped, so items
        // score on package prefix instead).
        private static bool ItemFamilyMatches(string partPath, string familyToken)
        {
            return partPath != null && familyToken != null &&
                   partPath.StartsWith(familyToken + ".", StringComparison.OrdinalIgnoreCase) == true;
        }
    }
}
