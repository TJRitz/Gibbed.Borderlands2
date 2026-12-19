// Borderlands 3 / Wonderlands display data (2026-12-18): level curves,
// Vault Hunter class names, equipped-slot names and SDU names
// the editor surfaces need. Format facts only (field paths and
// the XP curve), verified against preserved real saves: the
// float curve reproduces the level anchors in those saves
// (590 XP is Level 2, 2,317 XP is Level 3, cap 72).

using System;

namespace TJ.Borderlands.GameInfo.Oak
{
    public static class OakData
    {
        public const int Borderlands3LevelCap = 72;

        // XP needed to reach a level: ceil(60 * level^2.8 - 60),
        // computed in float like the game does. Double math
        // drifts a point at the cap; float lands on the game's
        // own numbers.
        public static int Borderlands3ExperienceForLevel(int level)
        {
            if (level <= 1)
            {
                return 0;
            }

            float needed = 60f * (float)Math.Pow((float)level, 2.8f) - 60f;
            return (int)Math.Ceiling(needed);
        }

        // Level is derived from XP, never stored in the save.
        public static int Borderlands3LevelForExperience(int experience)
        {
            int level = 1;
            while (level < Borderlands3LevelCap &&
                   Borderlands3ExperienceForLevel(level + 1) <= experience)
            {
                level++;
            }

            return level;
        }

        public const int WonderlandsLevelCap = 40;

        // XP needed to reach a level: ceil(65 * level^2.8 - 65),
        // float like the game. Anchors from preserved saves:
        // 90,694 XP is Level 13 and 1,989,148 XP is Level 40.
        public static int WonderlandsExperienceForLevel(int level)
        {
            if (level <= 1)
            {
                return 0;
            }

            float needed = 65f * (float)Math.Pow((float)level, 2.8f) - 65f;
            return (int)Math.Ceiling(needed);
        }

        public static int WonderlandsLevelForExperience(int experience)
        {
            int level = 1;
            while (level < WonderlandsLevelCap &&
                   WonderlandsExperienceForLevel(level + 1) <= experience)
            {
                level++;
            }

            return level;
        }

        // Wonderlands dual-class branch path -> class name.
        public static string WonderlandsClassDisplayName(string branchPath)
        {
            if (string.IsNullOrEmpty(branchPath) == true)
            {
                return "Unknown Class";
            }

            if (branchPath.IndexOf("Barbarian", StringComparison.Ordinal) >= 0) return "Brr-Zerker";
            if (branchPath.IndexOf("DragonCleric", StringComparison.Ordinal) >= 0) return "Clawbringer";
            if (branchPath.IndexOf("Necromancer", StringComparison.Ordinal) >= 0) return "Graveborn";
            if (branchPath.IndexOf("GunMage", StringComparison.Ordinal) >= 0) return "Spellshot";
            if (branchPath.IndexOf("Ranger", StringComparison.Ordinal) >= 0) return "Spore Warden";
            if (branchPath.IndexOf("Rogue", StringComparison.Ordinal) >= 0) return "Stabbomancer";
            if (branchPath.IndexOf("Shaman", StringComparison.Ordinal) >= 0) return "Blightcaller";
            return LastPathSegment(branchPath);
        }

        // PlayerClassId path -> the name players use. An unknown
        // path (modded class) shows its own last segment instead
        // of a guessed name.
        public static string Borderlands3ClassDisplayName(string classPath)
        {
            if (string.IsNullOrEmpty(classPath) == true)
            {
                return "Unknown Class";
            }

            if (classPath.IndexOf("PlayerClassId_Beastmaster", StringComparison.Ordinal) >= 0)
            {
                return "FL4K The Beastmaster";
            }

            if (classPath.IndexOf("PlayerClassId_Gunner", StringComparison.Ordinal) >= 0)
            {
                return "Moze The Gunner";
            }

            if (classPath.IndexOf("PlayerClassId_Operative", StringComparison.Ordinal) >= 0)
            {
                return "Zane The Operative";
            }

            if (classPath.IndexOf("PlayerClassId_Siren", StringComparison.Ordinal) >= 0)
            {
                return "Amara The Siren";
            }

            return LastPathSegment(classPath);
        }

        // Equipped-slot path -> Title Case slot name.
        public static string SlotDisplayName(string slotPath)
        {
            if (string.IsNullOrEmpty(slotPath) == true)
            {
                return "Unknown Slot";
            }

            if (slotPath.IndexOf("Weapon1", StringComparison.Ordinal) >= 0) return "Weapon 1";
            if (slotPath.IndexOf("Weapon2", StringComparison.Ordinal) >= 0) return "Weapon 2";
            if (slotPath.IndexOf("Weapon3", StringComparison.Ordinal) >= 0) return "Weapon 3";
            if (slotPath.IndexOf("Weapon4", StringComparison.Ordinal) >= 0) return "Weapon 4";
            if (slotPath.IndexOf("Shield", StringComparison.Ordinal) >= 0) return "Shield";
            if (slotPath.IndexOf("GrenadeMod", StringComparison.Ordinal) >= 0) return "Grenade Mod";
            if (slotPath.IndexOf("ClassMod", StringComparison.Ordinal) >= 0) return "Class Mod";
            if (slotPath.IndexOf("Artifact", StringComparison.Ordinal) >= 0) return "Artifact";
            if (slotPath.IndexOf("SecondSpell", StringComparison.Ordinal) >= 0) return "Second Spell";
            if (slotPath.IndexOf("Spell2", StringComparison.Ordinal) >= 0) return "Second Spell";
            if (slotPath.IndexOf("Spell", StringComparison.Ordinal) >= 0) return "Spell";
            if (slotPath.IndexOf("Melee", StringComparison.Ordinal) >= 0) return "Melee";
            if (slotPath.IndexOf("Armor", StringComparison.Ordinal) >= 0) return "Armor";
            if (slotPath.IndexOf("Pauldron", StringComparison.Ordinal) >= 0) return "Armor";
            if (slotPath.IndexOf("Amulet", StringComparison.Ordinal) >= 0) return "Amulet";
            if (slotPath.IndexOf("Ring_1", StringComparison.Ordinal) >= 0) return "Ring 1";
            if (slotPath.IndexOf("Ring_2", StringComparison.Ordinal) >= 0) return "Ring 2";
            if (slotPath.IndexOf("Ring1", StringComparison.Ordinal) >= 0) return "Ring 1";
            if (slotPath.IndexOf("Ring2", StringComparison.Ordinal) >= 0) return "Ring 2";
            if (slotPath.IndexOf("Ward", StringComparison.Ordinal) >= 0) return "Ward";

            return LastPathSegment(slotPath);
        }

        // SDU path -> Title Case name, plus the stock max level
        // the game sells. A level past the max is modded; the
        // editor shows it as stored and never clamps it.
        public static string SduDisplayName(string sduPath)
        {
            if (string.IsNullOrEmpty(sduPath) == true)
            {
                return "Unknown SDU";
            }

            if (sduPath.IndexOf("SDU_Backpack", StringComparison.Ordinal) >= 0) return "Backpack SDU";
            if (sduPath.IndexOf("SDU_Bank", StringComparison.Ordinal) >= 0) return "Bank SDU";
            if (sduPath.IndexOf("SDU_LostLoot", StringComparison.Ordinal) >= 0) return "Lost Loot SDU";
            if (sduPath.IndexOf("SDU_AssaultRifle", StringComparison.Ordinal) >= 0) return "Assault Rifle Ammo SDU";
            if (sduPath.IndexOf("SDU_Pistol", StringComparison.Ordinal) >= 0) return "Pistol Ammo SDU";
            if (sduPath.IndexOf("SDU_Shotgun", StringComparison.Ordinal) >= 0) return "Shotgun Ammo SDU";
            if (sduPath.IndexOf("SDU_SMG", StringComparison.Ordinal) >= 0) return "SMG Ammo SDU";
            if (sduPath.IndexOf("SDU_SniperRifle", StringComparison.Ordinal) >= 0) return "Sniper Rifle Ammo SDU";
            if (sduPath.IndexOf("SDU_Heavy", StringComparison.Ordinal) >= 0) return "Heavy Ammo SDU";
            if (sduPath.IndexOf("SDU_Grenade", StringComparison.Ordinal) >= 0) return "Grenade Ammo SDU";
            if (sduPath.IndexOf("SDU_Spell", StringComparison.Ordinal) >= 0) return "Spell SDU";
            if (sduPath.IndexOf("SDU_Melee", StringComparison.Ordinal) >= 0) return "Melee SDU";

            return LastPathSegment(sduPath);
        }

        public static int SduStockMaxLevel(string sduPath)
        {
            return SduStockMaxLevel(GameKind.Borderlands3, sduPath);
        }

        public static int SduStockMaxLevel(GameKind game, string sduPath)
        {
            if (string.IsNullOrEmpty(sduPath) == true)
            {
                return 0;
            }

            if (sduPath.IndexOf("SDU_Backpack", StringComparison.Ordinal) >= 0) return 13;
            if (sduPath.IndexOf("SDU_Bank", StringComparison.Ordinal) >= 0)
            {
                return game == GameKind.Wonderlands ? 23 : 28;
            }

            if (sduPath.IndexOf("SDU_LostLoot", StringComparison.Ordinal) >= 0)
            {
                return game == GameKind.Wonderlands ? 8 : 10;
            }
            if (sduPath.IndexOf("SDU_SniperRifle", StringComparison.Ordinal) >= 0) return 13;
            if (sduPath.IndexOf("SDU_Heavy", StringComparison.Ordinal) >= 0) return 13;
            if (sduPath.IndexOf("SDU_", StringComparison.Ordinal) >= 0) return 10;

            return 0;
        }

        // Playthrough index -> the name the game uses.
        public static string PlaythroughDisplayName(int index)
        {
            return PlaythroughDisplayName(GameKind.Borderlands3, index);
        }

        public static string PlaythroughDisplayName(GameKind game, int index)
        {
            if (game == GameKind.Wonderlands)
            {
                return index <= 0 ? "Normal" : "Playthrough " + (index + 1);
            }

            switch (index)
            {
                case 0: return "Normal";
                case 1: return "True Vault Hunter Mode";
                default: return "Playthrough " + (index + 1);
            }
        }

        private static string LastPathSegment(string path)
        {
            var slash = path.LastIndexOf('/');
            var segment = slash >= 0 ? path.Substring(slash + 1) : path;
            var dot = segment.IndexOf('.');
            if (dot > 0)
            {
                segment = segment.Substring(0, dot);
            }

            return segment.Length == 0 ? "Unknown" : segment;
        }
    }
}
