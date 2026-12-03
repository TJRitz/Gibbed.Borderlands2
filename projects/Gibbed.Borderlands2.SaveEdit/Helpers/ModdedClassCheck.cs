// New file added 2026-12-02 (TJRitz fork): Safe Load detection
// for saves with a modded/custom player class (requested by
// PapaSquirtz on Reddit — e.g. the BL2 Doppelganger mod).
//
// A save counts as modded/custom when its player class is not
// one of the game's own classes, or when it carries skill
// entries the editor's skill table does not know. Detection is
// warn-only: the editor still loads the save, preserves every
// value it does not understand, and limits only the
// class-specific bulk operations (respec / add-all) so they
// never zero or raise unknown skill data.

using System;
using System.Collections.Generic;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class ModdedClassCheck
    {
        internal sealed class Result
        {
            public bool IsModded;
            public bool ClassKnown;
            public string PlayerClass;
            public string ClassDisplayName;
            public int UnknownSkillCount;
            public List<string> UnknownSkills = new List<string>();
        }

        public static Result Check(WillowTwoPlayerSaveGame saveGame)
        {
            var result = new Result();
            if (saveGame == null)
            {
                result.ClassKnown = true;
                return result;
            }

            result.PlayerClass = saveGame.PlayerClass;
            result.ClassKnown = IsKnownClass(saveGame.PlayerClass);
            result.ClassDisplayName = FriendlyClassName(saveGame.PlayerClass);

            if (saveGame.SkillData != null)
            {
                foreach (var data in saveGame.SkillData)
                {
                    if (data == null || string.IsNullOrEmpty(data.Skill) == true)
                    {
                        continue;
                    }

                    if (SkillsViewModel.GetSkillDefinition(data.Skill) == null)
                    {
                        result.UnknownSkillCount++;
                        result.UnknownSkills.Add(data.Skill);
                    }
                }
            }

            result.IsModded = result.ClassKnown == false || result.UnknownSkillCount > 0;
            return result;
        }

        public static bool IsKnownClass(string playerClass)
        {
            if (string.IsNullOrEmpty(playerClass) == true)
            {
                return false;
            }

            PlayerClassDefinition definition;
            return InfoManager.PlayerClasses.TryGetValue(playerClass, out definition) == true &&
                   definition != null;
        }

        // "GD_Doppelganger.Character.CharClass_Doppelganger" ->
        // "Doppelganger". Falls back to the raw path so the user
        // always sees exactly what the save carries.
        public static string FriendlyClassName(string playerClass)
        {
            if (string.IsNullOrEmpty(playerClass) == true)
            {
                return "Unknown class";
            }

            PlayerClassDefinition definition;
            if (InfoManager.PlayerClasses.TryGetValue(playerClass, out definition) == true &&
                definition != null &&
                string.IsNullOrEmpty(definition.Class) == false)
            {
                return definition.Class;
            }

            var lastDot = playerClass.LastIndexOf('.');
            var tail = lastDot >= 0 ? playerClass.Substring(lastDot + 1) : playerClass;
            const string prefix = "CharClass_";
            if (tail.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true)
            {
                tail = tail.Substring(prefix.Length);
            }

            return string.IsNullOrEmpty(tail) == true ? playerClass : tail;
        }

        // The plain-words explanation shown when a save carrying
        // modded/custom content opens. Covers all three kinds:
        // a custom class, custom skills, and custom gear
        // (decodable gear using unknown balances/parts, plus
        // preserved gear whose serials cannot be decoded at
        // all). Backups are mentioned because the editor
        // already makes them (auto-backup on open + pre-save
        // backup) — this feature adds no second backup layer.
        public static string Describe(Result result, int customItemCount, int preservedItemCount)
        {
            var lines = new List<string>();

            if (result != null && result.ClassKnown == false)
            {
                lines.Add(
                    "This save uses a modded/custom character class (" +
                    result.ClassDisplayName + ") that is not one of the game's own classes.");
            }

            if (result != null && result.UnknownSkillCount > 0)
            {
                lines.Add(
                    "It carries " + result.UnknownSkillCount +
                    " custom skill(s) from a mod that the editor does not know (for example a modded skill tree).");
            }

            if (customItemCount > 0)
            {
                lines.Add(
                    "It holds " + customItemCount +
                    " custom/modded weapon(s) or item(s) built from balances or parts the editor does not know.");
            }

            if (preservedItemCount > 0)
            {
                lines.Add(
                    "It also holds " + preservedItemCount +
                    " custom/modded slot(s) whose data the editor cannot read at all (shown as Custom / Unknown). " +
                    "Those are kept exactly as stored, byte for byte.");
            }

            if (lines.Count == 0)
            {
                return null;
            }

            lines.Add(
                "Safe Load is on: the editor keeps every value it does not understand exactly as stored " +
                "(class, DLC flags, custom head/skin, unknown skills, custom gear), so opening and saving will not strip your mod data. " +
                "Custom gear is never deleted or \"fixed\" by the sanity checker, and bulk operations (Sync All, presets, part sync) skip it and say so.");
            lines.Add(
                "Backpack, bank, currency, level and other general editing work as normal. " +
                "Respec and add-all-skills leave unknown skills untouched instead of zeroing or raising them.");
            lines.Add(
                "As always, a backup copy of your save was made when it opened, and another is made before saving.");
            return string.Join("\n\n", lines);
        }
    }
}
