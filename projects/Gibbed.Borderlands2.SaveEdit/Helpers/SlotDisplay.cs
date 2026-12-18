/* Borderlands 2 Save Editor -- TJRitz fork addition (2026-12-01).
 *
 * Shared slot display logic: the name, category and level text the
 * Backpack and Bank lists show for a weapon or item.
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

// Added 2026-12-01 (TJRitz fork): the slot-list naming and category
// logic used to live as private helpers inside BaseWeaponViewModel
// and BaseItemViewModel. Search Saves needs exactly the names the
// Backpack list shows (a search result that names a gun differently
// from its own backpack row would be a bug), so the logic moved here
// verbatim and both view models now call it — one naming system, no
// second copy to drift. PickerBuilder.WeaponDisplayName /
// ItemDisplayName are deliberately NOT this: the picker falls back
// to the type name ("Dahl Assault Rifle") where the slot list says
// "Unknown Weapon" (or the raw balance name for modded gear), and
// search follows the slot list.
//
// Precondition for the InfoManager-backed lookups below:
// InfoManager.CurrentGame must be the game the slot belongs to.
// The slot view models satisfy this by construction (the game
// switcher is disabled while a save is open, so the current game is
// always the open save's game). Search Saves satisfies it by
// switching the game atomically around each file it indexes and
// restoring it before the UI can render (see SaveSearchIndexer).
// The explicit GameKind parameter covers the two lookups that can
// be answered per game without the global state: the weapon
// balance -> category map and the Artifact label ("Relics" /
// "Oz Kits").

using System;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;
using WeaponTypeKind = Gibbed.Borderlands2.GameInfo.WeaponType;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class SlotDisplay
    {
        #region Weapons
        // The slot-list name: prefix + title from the name parts; a
        // modded (custom) balance with no resolvable name parts shows
        // its raw balance name instead of "Unknown Weapon" so the
        // user can see what they have. (Moved verbatim from
        // BaseWeaponViewModel.GenerateDisplayName /
        // UpdateDisplayName, 2026-12-01.)
        public static string WeaponDisplayName(BaseWeapon weapon, GameKind game)
        {
            var name = GenerateWeaponDisplayName(
                weapon.WeaponType, weapon.PrefixPart, weapon.TitlePart);
            if (name == "Unknown Weapon" &&
                IsCustomWeaponBalance(weapon.Balance, game) == true)
            {
                name = HybridViewModel.FriendlyPartName(weapon.Balance);
            }

            return name;
        }

        private static string GenerateWeaponDisplayName(
            string weaponTypePath, string prefixPartPath, string titlePartPath)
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

        // A balance outside the game's explicit balance -> category
        // mapping is a modded (custom) weapon. It groups under
        // "Custom Items" and is not black-rarity.
        public static bool IsCustomWeaponBalance(string balance, GameKind game)
        {
            return string.IsNullOrEmpty(balance) == false &&
                CategoryMap(game).ContainsKey(balance) == false;
        }

        // The weapon's kind in the lists, from its balance — the
        // balance is the data truth (a gun is an assault rifle
        // because its balance says so, not because the game has seen
        // it). Every game balance is recognized explicitly through
        // the generated category data, so gemstones and every other
        // game weapon land in their real category. A balance outside
        // that mapping is a modded (custom) weapon and groups under
        // "Custom Items".
        public static string WeaponCategory(BaseWeapon weapon, GameKind game)
        {
            // Guarded: the slot list groups and sorts by these
            // properties during its first refresh, so a throw here
            // (odd balance, game-data gap) must never take the whole
            // Backpack/Bank page down with it.
            try
            {
                return IsCustomWeaponBalance(weapon.Balance, game) == true
                    ? "Custom Items"
                    : GetDisplayNameForWeaponType(
                        GetWeaponType(weapon.Balance, weapon.WeaponType, game));
            }
            catch
            {
                return "Custom Items";
            }
        }

        public static int WeaponCategoryOrder(BaseWeapon weapon, GameKind game)
        {
            try
            {
                return IsCustomWeaponBalance(weapon.Balance, game) == true
                    ? 7
                    : GetWeaponTypeOrder(
                        GetWeaponType(weapon.Balance, weapon.WeaponType, game));
            }
            catch
            {
                return 7;
            }
        }

        // The active game's explicit balance -> category mapping.
        private static System.Collections.Generic.Dictionary<string, WeaponTypeKind> CategoryMap(GameKind game)
        {
            return game == GameKind.PreSequel
                       ? WeaponCategoryDataTps.ByBalance
                       : WeaponCategoryData.ByBalance;
        }

        private static WeaponTypeKind GetWeaponType(
            string balance, string weaponTypeAsset, GameKind game)
        {
            // 1. Explicit category data: every game balance is listed.
            if (string.IsNullOrEmpty(balance) == false &&
                CategoryMap(game).TryGetValue(balance, out var category) == true)
            {
                return category;
            }

            // 2. Modded balances only from here: the slot's own weapon
            // type asset, when the game data knows it.
            if (string.IsNullOrEmpty(weaponTypeAsset) == false &&
                InfoManager.WeaponTypes.TryGetValue(weaponTypeAsset, out var typeDefinition) == true)
            {
                return typeDefinition.Type;
            }

            // 3. The balance definition's type, inherited through its
            // base chain (covers a balance added to the data before the
            // category map is regenerated).
            if (string.IsNullOrEmpty(balance) == false &&
                InfoManager.WeaponBalance.TryGetValue(balance, out var definition) == true)
            {
                for (var current = definition; current != null; current = current.Base)
                {
                    if (current.WeaponType != null)
                    {
                        return current.WeaponType.Type;
                    }
                }
            }

            if (string.IsNullOrEmpty(balance) == false)
            {
                if (balance.IndexOf("Weap_Pistol", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return WeaponTypeKind.Pistol;
                }
                if (balance.IndexOf("Weap_SMG", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return WeaponTypeKind.SMG;
                }
                if (balance.IndexOf("Weap_AssaultRifle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return WeaponTypeKind.AssaultRifle;
                }
                if (balance.IndexOf("Weap_Shotgun", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return WeaponTypeKind.Shotgun;
                }
                if (balance.IndexOf("Weap_SniperRifle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return WeaponTypeKind.SniperRifle;
                }
                if (balance.IndexOf("Weap_Launcher", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return WeaponTypeKind.RocketLauncher;
                }
            }

            return WeaponTypeKind.Unknown;
        }

        private static string GetDisplayNameForWeaponType(WeaponTypeKind weaponType)
        {
            switch (weaponType)
            {
                case WeaponTypeKind.Pistol:
                {
                    return "Pistols";
                }
                case WeaponTypeKind.SMG:
                {
                    return "SMGs";
                }
                case WeaponTypeKind.AssaultRifle:
                {
                    return "Assault Rifles";
                }
                case WeaponTypeKind.Shotgun:
                {
                    return "Shotguns";
                }
                case WeaponTypeKind.SniperRifle:
                {
                    return "Sniper Rifles";
                }
                case WeaponTypeKind.RocketLauncher:
                {
                    return "Rocket Launchers";
                }
                case WeaponTypeKind.Laser:
                {
                    return "Lasers";
                }
            }

            return "Unknown";
        }

        private static int GetWeaponTypeOrder(WeaponTypeKind weaponType)
        {
            switch (weaponType)
            {
                case WeaponTypeKind.Pistol:
                {
                    return 0;
                }
                case WeaponTypeKind.SMG:
                {
                    return 1;
                }
                case WeaponTypeKind.AssaultRifle:
                {
                    return 2;
                }
                case WeaponTypeKind.Shotgun:
                {
                    return 3;
                }
                case WeaponTypeKind.SniperRifle:
                {
                    return 4;
                }
                case WeaponTypeKind.RocketLauncher:
                {
                    return 5;
                }
                case WeaponTypeKind.Laser:
                {
                    return 6;
                }
            }

            return 7;
        }
        #endregion

        #region Items
        // The slot-list name: the item's own name, else its title
        // word, plus prefix; a custom (unknown) item shows its raw
        // item name so the user can see what they have. (Moved
        // verbatim from BaseItemViewModel.GenerateDisplayName /
        // UpdateDisplayName, 2026-12-01.)
        public static string ItemDisplayName(BaseItem item)
        {
            var name = GenerateItemDisplayName(item.Item, item.PrefixPart, item.TitlePart);
            if (name == "Unknown Item" &&
                string.IsNullOrEmpty(item.Item) == false &&
                InfoManager.Items.TryGetValue(item.Item, out var _) == false)
            {
                name = HybridViewModel.FriendlyPartName(item.Item);
            }

            return name;
        }

        private static string GenerateItemDisplayName(
            string itemPath, string prefixPartPath, string titlePartPath)
        {
            string name = null;
            bool hasFullName = false;

            if (itemPath != "None" && InfoManager.Items.TryGetValue(itemPath, out var item) == true)
            {
                name = item.Name;
                hasFullName = item.HasFullName;
            }

            if (hasFullName == false &&
                titlePartPath != "None" &&
                InfoManager.ItemNameParts.TryGetValue(titlePartPath, out var titlePart) == true)
            {
                name = titlePart.Name;
            }

            if (name != null &&
                prefixPartPath != "None" &&
                InfoManager.ItemNameParts.TryGetValue(prefixPartPath, out var prefixPart) == true &&
                string.IsNullOrEmpty(prefixPart.Name) == false)
            {
                name = prefixPart.Name + " " + name;
            }

            if (string.IsNullOrEmpty(name) == false)
            {
                return name;
            }

            return "Unknown Item";
        }

        // The item's kind in the lists. An item the game data
        // doesn't know is a modded (custom) item — it groups under
        // "Custom Items" instead of "Unknown".
        public static string ItemCategory(BaseItem item, GameKind game)
        {
            // Guarded for the same reason as WeaponCategory: a throw
            // here must never take the Backpack/Bank page down.
            try
            {
                if (InfoManager.Items.TryGetValue(item.Item, out var itemDef) == false)
                {
                    return "Custom Items";
                }
                return GetDisplayNameForItemType(itemDef.Type, game);
            }
            catch
            {
                return "Custom Items";
            }
        }

        public static int ItemCategoryOrder(BaseItem item)
        {
            try
            {
                if (InfoManager.Items.TryGetValue(item.Item, out var itemDef) == false)
                {
                    return 7;
                }
                return GetItemTypeOrder(itemDef.Type);
            }
            catch
            {
                return 7;
            }
        }

        public static string GetDisplayNameForItemType(ItemType itemType, GameKind game)
        {
            switch (itemType)
            {
                case ItemType.Artifact:
                {
                    // Artifacts are Oz Kits in The Pre-Sequel.
                    return GameModules.For(game).ArtifactLabel;
                }

                case ItemType.ClassMod:
                case ItemType.CrossDLCClassMod:
                {
                    return "Class Mods";
                }

                case ItemType.GrenadeMod:
                {
                    return "Grenade Mods";
                }

                case ItemType.MissionItem:
                {
                    return "Mission Items";
                }

                case ItemType.Shield:
                {
                    return "Shields";
                }

                case ItemType.UsableCustomizationItem:
                {
                    return "Customizations";
                }

                case ItemType.UsableItem:
                {
                    return "Personal";
                }
            }

            return "Unknown";
        }

        // The order the item kinds sort in inside the Items group —
        // shields, grenade mods, class mods, relics, customizations,
        // mission items, personal, unknown.
        private static int GetItemTypeOrder(ItemType itemType)
        {
            switch (itemType)
            {
                case ItemType.Shield:
                {
                    return 0;
                }
                case ItemType.GrenadeMod:
                {
                    return 1;
                }
                case ItemType.ClassMod:
                case ItemType.CrossDLCClassMod:
                {
                    return 2;
                }
                case ItemType.Artifact:
                {
                    return 3;
                }
                case ItemType.UsableCustomizationItem:
                {
                    return 4;
                }
                case ItemType.MissionItem:
                {
                    return 5;
                }
                case ItemType.UsableItem:
                {
                    return 6;
                }
            }

            return 7;
        }
        #endregion

        #region Levels
        // A slot's level is its ManufacturerGradeIndex (GameStage
        // normally carries the same number; Sync Parts' "level"
        // aspect sets both together). Borderlands 2 grades above 80
        // are overpower levels: grade 85 is level 80 OP5. The
        // Pre-Sequel has no OP, so its grade is the level as stored.
        public static string LevelText(int grade, GameKind game)
        {
            int level;
            int overpower;
            StatLevel(grade, game, out level, out overpower);
            return overpower > 0
                ? string.Format("{0} OP{1}", level, overpower)
                : level.ToString();
        }

        // Splits a stored grade into the (level, overpower) pair the
        // stat engine takes. Grades past the game's real ceiling
        // (modded gear: BL2 grade 91+ is past OP10) clamp to the
        // ceiling for stat purposes; the raw grade stays visible in
        // the search details.
        public static void StatLevel(
            int grade, GameKind game, out int level, out int overpower)
        {
            var cap = GameModules.For(game).LevelCap;
            level = Math.Max(0, Math.Min(cap, grade));
            overpower = 0;
            if (game == GameKind.Borderlands2 && grade > cap)
            {
                overpower = Math.Min(10, grade - cap);
            }
        }
        #endregion

        #region Characters
        // Display name for a save's player class path ("Siren",
        // "Lawbringer", ...): the class word when the data carries
        // one, else the class name, else a prettified path. Reads
        // InfoManager.PlayerClasses, so the precondition at the top
        // of this file applies.
        public static string CharacterClassName(string playerClassPath)
        {
            if (string.IsNullOrEmpty(playerClassPath) == true)
            {
                return "Unknown class";
            }

            PlayerClassDefinition definition;
            if (InfoManager.PlayerClasses.TryGetValue(playerClassPath, out definition) == true &&
                definition != null)
            {
                if (string.IsNullOrEmpty(definition.Class) == false)
                {
                    return definition.Class;
                }
                if (string.IsNullOrEmpty(definition.Name) == false)
                {
                    return definition.Name;
                }
            }

            return HybridViewModel.FriendlyPartName(playerClassPath);
        }
        #endregion
    }
}
