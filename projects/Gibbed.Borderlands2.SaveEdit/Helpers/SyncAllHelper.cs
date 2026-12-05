// Added 2026-12-01 (TJRitz fork, v1.1): the shared logic behind
// Sync All and the per-type TJ's Presets menu, used by both the
// Backpack and Bank tabs so the two tabs can never drift apart.
//
// Sync All raises every weapon and item in the tab to the saved cap
// (SettingsViewModel.CurrentSyncAllCapLevel: Normal 30, TVHM 50,
// UVHM 80 + OP level, OP10 max). It reuses the Sync Parts "Level"
// rule — the level is ManufacturerGradeIndex + GameStage, set
// together — and it NEVER syncs gear down: anything already at or
// above the cap is left exactly as it is.
//
// The preset menu applies TJ's Perfect (TJPerfect) to the guns the
// user has selected/ticked. Menu entries either target one weapon
// type ("pistol|1") or every selected gun by its own type
// ("all|1"); SMG entries can carry a grip/stock variant
// ("smg|1|HH" — grip letter then stock letter, H = Hyperion,
// D = Dahl). Barrel, body and element are never touched (that rule
// lives in TJPerfect).

using System;
using System.Collections.Generic;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class SyncAllHelper
    {
        // Raises one weapon to the cap. Returns true when it
        // changed. Every level field is raised on its own —
        // ManufacturerGradeIndex AND GameStage (Terry, Dec 5
        // 2026: sync every level, not just the main one) — so
        // gear whose grade is at cap but whose game stage lags
        // still gets its game stage brought up. Nothing is
        // ever synced down.
        public static bool RaiseWeaponToCap(BaseWeaponViewModel weapon, int capLevel)
        {
            if (weapon == null)
            {
                return false;
            }

            bool changed = false;
            if (weapon.ManufacturerGradeIndex < capLevel)
            {
                weapon.ManufacturerGradeIndex = capLevel;
                changed = true;
            }

            if (weapon.GameStage < capLevel)
            {
                weapon.GameStage = capLevel;
                changed = true;
            }

            return changed;
        }

        // Raises one item to the cap. Returns true when it changed.
        // Same every-level rule as weapons.
        public static bool RaiseItemToCap(BaseItemViewModel item, int capLevel)
        {
            if (item == null)
            {
                return false;
            }

            bool changed = false;
            if (item.ManufacturerGradeIndex < capLevel)
            {
                item.ManufacturerGradeIndex = capLevel;
                changed = true;
            }

            if (item.GameStage < capLevel)
            {
                item.GameStage = capLevel;
                changed = true;
            }

            return changed;
        }

        // Sync All over a tab's gear. raised counts weapons+items
        // brought up to the cap; alreadyThere counts gear that was
        // already at or above it (left untouched). Safe Load
        // (2026-12-02): custom/modded gear is skipped and counted
        // in skippedCustom — bulk operations never rewrite modded
        // content (its level can still be edited by hand).
        public static void SyncAllGear(
            IEnumerable<BaseWeaponViewModel> weapons,
            IEnumerable<BaseItemViewModel> items,
            int capLevel,
            out int raised,
            out int alreadyThere,
            out int skippedCustom)
        {
            raised = 0;
            alreadyThere = 0;
            skippedCustom = 0;

            foreach (var weapon in weapons)
            {
                if (weapon != null && weapon.IsCustomUnknown == true)
                {
                    skippedCustom++;
                    continue;
                }

                if (RaiseWeaponToCap(weapon, capLevel) == true)
                {
                    raised++;
                }
                else
                {
                    alreadyThere++;
                }
            }

            foreach (var item in items)
            {
                if (item != null && item.IsCustomUnknown == true)
                {
                    skippedCustom++;
                    continue;
                }

                if (RaiseItemToCap(item, capLevel) == true)
                {
                    raised++;
                }
                else
                {
                    alreadyThere++;
                }
            }
        }

        // Applies one preset-menu entry to the scoped weapons.
        // parameter: "type|preset" or "type|preset|variant", where
        // type is a sync type ("Pistol", "SMG", ...) or "all" (each
        // gun by its own type), preset is 1 or 2, and variant is an
        // SMG grip/stock code (HH, DD, DH, HD). matchedGuns counts
        // scoped guns the entry applies to; changedGuns/changedParts
        // count what actually changed; skippedParts counts parts a
        // gun's balance pool can't take.
        public static void ApplyPresetSelection(
            IEnumerable<BaseWeaponViewModel> scopedWeapons,
            Func<BaseWeaponViewModel, string> typeOf,
            string parameter,
            out int matchedGuns,
            out int changedGuns,
            out int changedParts,
            out int skippedParts,
            out int skippedCustom)
        {
            matchedGuns = 0;
            changedGuns = 0;
            changedParts = 0;
            skippedParts = 0;
            skippedCustom = 0;

            var fields = (parameter ?? string.Empty).Split('|');
            if (fields.Length < 2)
            {
                return;
            }

            var wantedType = fields[0];
            int preset;
            if (int.TryParse(fields[1], out preset) == false)
            {
                preset = 1;
            }
            var variant = fields.Length > 2 ? fields[2] : null;

            foreach (var weapon in scopedWeapons)
            {
                // Safe Load (2026-12-02): presets never rewrite a
                // custom/modded gun.
                if (weapon != null && weapon.IsCustomUnknown == true)
                {
                    skippedCustom++;
                    continue;
                }

                var type = typeOf(weapon);
                if (type == null)
                {
                    continue;
                }
                if (wantedType != "all" && type != wantedType)
                {
                    continue;
                }

                matchedGuns++;
                int skipped;
                int changed;
                if (type == "SMG" && string.IsNullOrEmpty(variant) == false)
                {
                    changed = TJPerfect.ApplySmgVariantCounted(
                        weapon,
                        VariantManufacturer(variant, 0),
                        VariantManufacturer(variant, 1),
                        preset,
                        out skipped);
                }
                else
                {
                    changed = TJPerfect.ApplyPerfectCounted(
                        weapon,
                        type,
                        preset,
                        out skipped);
                }

                skippedParts += skipped;
                changedParts += changed;
                if (changed > 0)
                {
                    changedGuns++;
                }
            }
        }

        private static string VariantManufacturer(string variant, int index)
        {
            if (variant == null || index >= variant.Length)
            {
                return "Dahl";
            }

            return variant[index] == 'H' ? "Hyperion" : "Dahl";
        }

        // Friendly plural label for a sync type, for result
        // messages ("3 pistols").
        public static string TypeLabel(string syncType)
        {
            switch (syncType)
            {
                case "Pistol":
                    return "pistols";
                case "SMG":
                    return "SMGs";
                case "Sniper":
                    return "sniper rifles";
                case "Assault Rifle":
                    return "assault rifles";
                case "Shotgun":
                    return "shotguns";
                case "Rocket Launcher":
                    return "rocket launchers";
                case "Laser":
                    return "lasers";
                default:
                    return "weapons";
            }
        }
    }
}
