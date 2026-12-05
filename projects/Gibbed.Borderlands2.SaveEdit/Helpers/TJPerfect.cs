// Added 2026-11-30: "Add TJ's Presets" (TJ Ritz's fork of Gibbed's
// Borderlands 2 Save Editor, zlib license, see LICENSE.txt). Shared by
// the Backpack and Bank tabs: the button next to Sync Parts applies
// Terry's Perfect parts to every weapon of the selected sync type.
//
// Terry's Perfect is his personal definition of perfect (Nov 29 —
// everyone has their own, this is his, and he wants EVERYTHING set
// like this). The Nov 30 addition: TWO presets, because some types
// have two variants — the presets differ only in the accessory, the
// sight/grip/stock are the same in both:
//   Pistols: Maliwan sight, Jakobs grip. Accessory: damage (Preset 1)
//     or binary (Preset 2).
//   SMGs: Maliwan sight, Dahl grip, Dahl stock. Accessory: damage
//     (Preset 1) or flying (Preset 2). SMGs also have grip/stock
//     variants HH/DH/HD (Hyperion/Dahl combos, damage accessory).
//   Sniper rifles: Maliwan sight, Jakobs grip, Dahl stock. Accessory:
//     damage (Preset 1) or crit chance (Preset 2).
//   Assault rifles: Vladof sight, Jakobs grip, Dahl stock. Accessory:
//     damage (Preset 1) or wild (Preset 2).
//   Shotguns: Torgue sight, Jakobs grip, Hyperion stock. Accessory:
//     vertical grip, ALWAYS, both presets.
//   Rocket launchers: all Torgue (sight + grip). Accessory: damage
//     always, both presets.
// Barrel, Body, Element, Manufacturer, Manufacturer Grade and
// Accessory #2 are NOT in the preset and are never touched.
//
// How each friendly part was resolved to a real asset path (verified
// against the fork's dumps, not guessed):
//   Sights/grips/stocks: exactly one part per manufacturer per weapon
//     type in Weapon Parts.json, e.g. the Vladof assault-rifle sight
//     is GD_Weap_AssaultRifle.Sight.AR_Sight_Vladof.
//   Accessories: by the prefix names the part carries (Weapon
//     Parts.json "prefixes" -> Weapon Name Parts.json "name"):
//     binary = the pistol Laser_Double (its prefixes include
//     "Binary"); damage (pistol) = Tech_2_Damage; flying = the SMG
//     Body3_Accelerated (its prefixes include "Flying"); damage
//     (SMG) = Body2_Damage; damage (sniper) = Mount3_Damage; crit
//     chance = Bipod2_Critical; damage (AR) = BanditClamp_Damage;
//     wild = BanditClamp_Wild (its prefixes include "Wild"); vertical
//     grip = SG_Accessory_VerticalGrip; damage (launcher) =
//     TipCover_Damage.
//   Every resolved path was checked against the resolved balance part
//     pools (Weapon Balance.json + Weapon Balance Part Lists.json,
//     walked through the base chain with the Additive / Selective /
//     Complete modes, the same resolution the app itself uses): each
//     path is in the pool of at least one balance of its weapon type.
//     Coverage is not 100% of balances (e.g. the Maliwan pistol sight
//     is in 76 of 86 pistol balances — unique/legendary balances with
//     restricted pools don't take it), so ApplyPreset checks each gun's
//     own balance pool and skips a part that gun can't take, instead
//     of inventing a path or blanking the part.
//   Sniper sight/grip/stock carry a second candidate, the Commander
//     Lilith DLC (Anemone) duplicate of the same part: the four Lilith
//     Jakobs sniper balances carry ONLY the Anemone variants, never
//     the base-game ones, so without the fallback those guns would
//     keep their own parts.
//   Accessory #2 has NO preset part for any type: the only
//     accessory2 entry in the whole data set is the Rapier's bayonet
//     (a unique gun's own part, not a preset part). The AR presets
//     set accessory #1 to the damage/wild clamp and leave accessory
//     #2 alone — Wild IS the fire-rate accessory (Terry, Nov 30:
//     "wild is the fire accessory, it's just called wild"), so the
//     Nov 29 "damage + fire rate" and the Nov 30 "damage vs wild"
//     are the same choice.

using System;
using System.Collections.Generic;
using System.Linq;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class TJPerfect
    {
        // The sync dropdown's lowercase aspect strings, in the order
        // "All Parts" applies them.
        private static readonly string[] _OrderedAspects = new[]
        {
            "Sight",
            "Grip",
            "Stock",
            "Accessory #1",
            // Phase 1: The Pre-Sequel's second accessory slot
            // (Piercing Rounds). BL2 tables never list it, so BL2
            // presets are unchanged.
            "Accessory #2",
        };

        // Phase 1 (unified editor): TJ's Perfect for The Pre-Sequel
        // is the same Perfect (Terry's definition), plus Piercing
        // Rounds (30% chance to ignore shields) in accessory #2 on
        // every gun, and a Laser entry (Maliwan sight, Dahl front
        // grip + stock — lasers have no Jakobs grip; Terry to
        // confirm). Classic-type part paths are shared with BL2's
        // data; the balance-pool check in ApplyPart skips anything
        // a TPS gun can't take.
        private const string _PiercingRounds =
            "GD_Weap_Accessories.Moonstone.Moonstone_Attachment_PiercingRounds";

        // Preset tables: sync weapon-type string ("Shotgun", "Pistol",
        // "SMG", "Sniper", "Assault Rifle", "Rocket Launcher") ->
        // aspect -> candidate part paths in priority order. The first
        // candidate present in the gun's own balance pool wins.
        private static readonly Dictionary<string, Dictionary<string, string[]>> _Preset1 =
            new Dictionary<string, Dictionary<string, string[]>>
        {
            {
                "Pistol",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_Pistol.Sight.Pistol_Sight_Maliwan" } },
                    { "Grip", new[] { "GD_Weap_Pistol.Grip.Pistol_Grip_Jakobs" } },
                    { "Accessory #1", new[] { "GD_Weap_Pistol.Accessory.Pistol_Accessory_Tech_2_Damage" } },
                }
            },
            {
                "SMG",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_SMG.Sight.SMG_Sight_Maliwan" } },
                    { "Grip", new[] { "GD_Weap_SMG.Grip.SMG_Grip_Dahl" } },
                    { "Stock", new[] { "GD_Weap_SMG.Stock.SMG_Stock_Dahl" } },
                    { "Accessory #1", new[] { "GD_Weap_SMG.Accessory.SMG_Accessory_Body2_Damage" } },
                }
            },
            {
                "Sniper",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_SniperRifles.Sight.Sniper_Sight_Maliwan", "GD_Anemone_Weap_SniperRifles.Sight.Sniper_Sight_Maliwan" } },
                    { "Grip", new[] { "GD_Weap_SniperRifles.Grip.SR_Grip_Jakobs", "GD_Anemone_Weap_SniperRifles.Grip.SR_Grip_Jakobs" } },
                    { "Stock", new[] { "GD_Weap_SniperRifles.Stock.SR_Stock_Dahl", "GD_Anemone_Weap_SniperRifles.Stock.SR_Stock_Dahl" } },
                    { "Accessory #1", new[] { "GD_Weap_SniperRifles.Accessory.Sniper_Accessory_Mount3_Damage" } },
                }
            },
            {
                "Assault Rifle",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_AssaultRifle.Sight.AR_Sight_Vladof" } },
                    { "Grip", new[] { "GD_Weap_AssaultRifle.Grip.AR_Grip_Jakobs" } },
                    { "Stock", new[] { "GD_Weap_AssaultRifle.Stock.AR_Stock_Dahl" } },
                    { "Accessory #1", new[] { "GD_Weap_AssaultRifle.Accessory.AR_Accessory_BanditClamp_Damage" } },
                }
            },
            {
                "Shotgun",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_Shotgun.Sight.SG_Sight_Torgue" } },
                    { "Grip", new[] { "GD_Weap_Shotgun.Grip.SG_Grip_Jakobs" } },
                    { "Stock", new[] { "GD_Weap_Shotgun.Stock.SG_Stock_Hyperion" } },
                    { "Accessory #1", new[] { "GD_Weap_Shotgun.Accessory.SG_Accessory_VerticalGrip" } },
                }
            },
            {
                "Rocket Launcher",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_Launchers.Sight.RL_Sight_Torgue" } },
                    { "Grip", new[] { "GD_Weap_Launchers.Grip.L_Grip_Torgue" } },
                    { "Accessory #1", new[] { "GD_Weap_Launchers.Accessory.RL_Accessory_TipCover_Damage" } },
                }
            },
        };

        // Preset 2 differs from Preset 1 only in the accessory: binary
        // pistols, flying SMGs, crit snipers, wild assault rifles.
        // Shotguns and launchers are identical in both presets.
        private static readonly Dictionary<string, Dictionary<string, string[]>> _Preset2 =
            new Dictionary<string, Dictionary<string, string[]>>
        {
            {
                "Pistol",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_Pistol.Sight.Pistol_Sight_Maliwan" } },
                    { "Grip", new[] { "GD_Weap_Pistol.Grip.Pistol_Grip_Jakobs" } },
                    { "Accessory #1", new[] { "GD_Weap_Pistol.Accessory.Pistol_Accessory_Laser_Double" } },
                }
            },
            {
                "SMG",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_SMG.Sight.SMG_Sight_Maliwan" } },
                    { "Grip", new[] { "GD_Weap_SMG.Grip.SMG_Grip_Dahl" } },
                    { "Stock", new[] { "GD_Weap_SMG.Stock.SMG_Stock_Dahl" } },
                    { "Accessory #1", new[] { "GD_Weap_SMG.Accessory.SMG_Accessory_Body3_Accelerated" } },
                }
            },
            {
                "Sniper",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_SniperRifles.Sight.Sniper_Sight_Maliwan", "GD_Anemone_Weap_SniperRifles.Sight.Sniper_Sight_Maliwan" } },
                    { "Grip", new[] { "GD_Weap_SniperRifles.Grip.SR_Grip_Jakobs", "GD_Anemone_Weap_SniperRifles.Grip.SR_Grip_Jakobs" } },
                    { "Stock", new[] { "GD_Weap_SniperRifles.Stock.SR_Stock_Dahl", "GD_Anemone_Weap_SniperRifles.Stock.SR_Stock_Dahl" } },
                    { "Accessory #1", new[] { "GD_Weap_SniperRifles.Accessory.Sniper_Accessory_Bipod2_Critical" } },
                }
            },
            {
                "Assault Rifle",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_AssaultRifle.Sight.AR_Sight_Vladof" } },
                    { "Grip", new[] { "GD_Weap_AssaultRifle.Grip.AR_Grip_Jakobs" } },
                    { "Stock", new[] { "GD_Weap_AssaultRifle.Stock.AR_Stock_Dahl" } },
                    { "Accessory #1", new[] { "GD_Weap_AssaultRifle.Accessory.AR_Accessory_BanditClamp_Wild" } },
                }
            },
            {
                "Shotgun",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_Shotgun.Sight.SG_Sight_Torgue" } },
                    { "Grip", new[] { "GD_Weap_Shotgun.Grip.SG_Grip_Jakobs" } },
                    { "Stock", new[] { "GD_Weap_Shotgun.Stock.SG_Stock_Hyperion" } },
                    { "Accessory #1", new[] { "GD_Weap_Shotgun.Accessory.SG_Accessory_VerticalGrip" } },
                }
            },
            {
                "Rocket Launcher",
                new Dictionary<string, string[]>
                {
                    { "Sight", new[] { "GD_Weap_Launchers.Sight.RL_Sight_Torgue" } },
                    { "Grip", new[] { "GD_Weap_Launchers.Grip.L_Grip_Torgue" } },
                    { "Accessory #1", new[] { "GD_Weap_Launchers.Accessory.RL_Accessory_TipCover_Damage" } },
                }
            },
        };

        private static Dictionary<string, Dictionary<string, string[]>> BuildTpsTable(
            Dictionary<string, Dictionary<string, string[]>> source)
        {
            var table = new Dictionary<string, Dictionary<string, string[]>>();
            foreach (var kv in source)
            {
                var parts = new Dictionary<string, string[]>(kv.Value);
                parts["Accessory #2"] = new[] { _PiercingRounds };
                table[kv.Key] = parts;
            }

            table["Laser"] = new Dictionary<string, string[]>
            {
                { "Sight", new[] { "GD_Cork_Weap_Lasers.Sight.Laser_Sight_Maliwan" } },
                { "Grip", new[] { "GD_Cork_Weap_Lasers.FrontGrip.Laser_FrontGrip_Dahl" } },
                { "Stock", new[] { "GD_Cork_Weap_Lasers.Stock.Laser_Stock_Dahl" } },
                { "Accessory #2", new[] { _PiercingRounds } },
            };
            return table;
        }

        private static readonly Dictionary<string, Dictionary<string, string[]>> _Preset1Tps =
            BuildTpsTable(_Preset1);

        private static readonly Dictionary<string, Dictionary<string, string[]>> _Preset2Tps =
            BuildTpsTable(_Preset2);

        // The preset's part paths for a weapon type (sync dropdown
        // string) and preset number (1 or 2; anything else reads as
        // Preset 1). Empty when the type is unknown.
        public static Dictionary<string, string[]> GetPresetParts(string weaponType, int preset)
        {
            var table = GameModules.Current.Kind == GameKind.PreSequel
                            ? (preset == 2 ? _Preset2Tps : _Preset1Tps)
                            : (preset == 2 ? _Preset2 : _Preset1);
            Dictionary<string, string[]> parts;
            if (table.TryGetValue(weaponType, out parts) == false)
            {
                return new Dictionary<string, string[]>();
            }
            return parts;
        }

        // The aspects a sync-dropdown choice actually applies, in
        // order: "All Parts" expands to every aspect the preset covers
        // for this type; a single aspect comes back only when the
        // preset covers it. Anything else (barrel, body, elemental,
        // material, prefix, title, game stage, level, accessory #2)
        // comes back empty — the preset has nothing to do there.
        // Both presets cover the same aspects, so the preset number
        // only changes which part path is used, never the list.
        public static string[] AspectsFor(string weaponType, string aspect, int preset)
        {
            var parts = GetPresetParts(weaponType, preset);
            if (parts.Count == 0)
            {
                return new string[0];
            }
            if (aspect == "All Parts")
            {
                var list = new List<string>();
                foreach (var ordered in _OrderedAspects)
                {
                    if (parts.ContainsKey(ordered) == true)
                    {
                        list.Add(ordered);
                    }
                }
                return list.ToArray();
            }
            if (parts.ContainsKey(aspect) == true)
            {
                return new[] { aspect };
            }
            return new string[0];
        }

        // Whether the menu button should be enabled for the current
        // sync-dropdown state: weapons only, a known weapon type, and
        // an aspect the preset covers. Pistols and rocket launchers
        // have no stock in the preset, so stock is disabled for them.
        // Accessory #2 is covered only by the Pre-Sequel tables
        // (Piercing Rounds), so it stays disabled for Borderlands 2.
        public static bool CanApply(string kind, string weaponType, string aspect)
        {
            if (kind != "weapon")
            {
                return false;
            }
            return AspectsFor(weaponType, aspect, 1).Length > 0;
        }

        // Applies the preset to every weapon in targets (already
        // filtered to one sync type by the caller). Returns how many
        // guns actually changed; skippedParts counts the parts that
        // were skipped because the gun's own balance pool can't take
        // them. Parts are set through the normal property setters, so
        // the display name, warnings and dirty state all follow.
        public static int ApplyPreset(
            IEnumerable<BaseWeaponViewModel> targets,
            string weaponType,
            string aspect,
            int preset,
            out int skippedParts)
        {
            skippedParts = 0;
            var parts = GetPresetParts(weaponType, preset);
            var aspects = AspectsFor(weaponType, aspect, preset);
            int changed = 0;
            foreach (var target in targets)
            {
                bool anyChanged = false;
                foreach (var applied in aspects)
                {
                    string[] candidates;
                    if (parts.TryGetValue(applied, out candidates) == false)
                    {
                        continue;
                    }
                    if (ApplyPart(target, applied, candidates, ref skippedParts) == true)
                    {
                        anyChanged = true;
                    }
                }
                if (anyChanged == true)
                {
                    changed++;
                }
            }
            return changed;
        }

        // Applies the whole Perfect preset for one weapon type to one
        // gun — the TJ's Picks page calls this, working gun by gun
        // across both tabs, where ApplyPreset's bulk form doesn't fit.
        // weaponType is the lowercase sync word ("Pistol", "SMG",
        // "Sniper", "Assault Rifle", "Shotgun", "Rocket Launcher");
        // preset is 1 or 2 (the two accessory variants). Barrel, body,
        // element, manufacturer and grade are never touched.
        public static void ApplyPerfect(
            BaseWeaponViewModel weapon,
            string weaponType,
            int preset)
        {
            int skippedParts;
            ApplyPerfectCounted(weapon, weaponType, preset, out skippedParts);
        }

        // Counting form of ApplyPerfect, for the single-weapon button:
        // returns how many parts actually changed, and skippedParts
        // counts the parts the gun's balance pool can't take - so the
        // button can say what it did instead of always claiming the
        // preset landed. A gun that already has the part counts as
        // unchanged, not skipped, same as ApplyPreset.
        public static int ApplyPerfectCounted(
            BaseWeaponViewModel weapon,
            string weaponType,
            int preset,
            out int skippedParts)
        {
            return ApplyPerfectCore(weapon, weaponType, preset, null, null, out skippedParts);
        }

        // SMG grip/stock variants (v1.1 preset menu): the four
        // Hyperion/Dahl grip+stock combos. Sight stays Maliwan and
        // the accessory follows the preset (1 = damage, 2 = flying);
        // only the grip and stock candidates are swapped. grip and
        // stock are "Hyperion" or "Dahl". Returns parts changed,
        // same counting as ApplyPerfectCounted.
        public static int ApplySmgVariantCounted(
            BaseWeaponViewModel weapon,
            string grip,
            string stock,
            int preset,
            out int skippedParts)
        {
            return ApplyPerfectCore(
                weapon,
                "SMG",
                preset,
                new[] { "GD_Weap_SMG.Grip.SMG_Grip_" + grip },
                new[] { "GD_Weap_SMG.Stock.SMG_Stock_" + stock },
                out skippedParts);
        }

        private static int ApplyPerfectCore(
            BaseWeaponViewModel weapon,
            string weaponType,
            int preset,
            string[] gripOverride,
            string[] stockOverride,
            out int skippedParts)
        {
            var parts = GetPresetParts(weaponType, preset);
            var aspects = AspectsFor(weaponType, "All Parts", preset);
            skippedParts = 0;
            int changed = 0;
            foreach (var aspect in aspects)
            {
                string[] candidates;
                if (aspect == "Grip" && gripOverride != null)
                {
                    candidates = gripOverride;
                }
                else if (aspect == "Stock" && stockOverride != null)
                {
                    candidates = stockOverride;
                }
                else if (parts.TryGetValue(aspect, out candidates) == false)
                {
                    continue;
                }
                if (ApplyPart(weapon, aspect, candidates, ref skippedParts) == true)
                {
                    changed++;
                }
            }
            return changed;
        }

        // Sets one part on one gun from its candidate paths (first one
        // present in the gun's own balance pool wins). Returns true
        // when the gun actually changed. A part the gun's balance
        // can't take is skipped (counted, never invented, never
        // blanked); a gun that already has the part counts as
        // unchanged, not skipped.
        private static bool ApplyPart(
            BaseWeaponViewModel target,
            string aspect,
            string[] candidates,
            ref int skippedParts)
        {
            IEnumerable<string> pool = null;
            string current = null;
            switch (aspect)
            {
                case "Sight":
                    pool = target.SightPartAssets.Cast<string>();
                    current = target.SightPart;
                    break;
                case "Grip":
                    pool = target.GripPartAssets.Cast<string>();
                    current = target.GripPart;
                    break;
                case "Stock":
                    pool = target.StockPartAssets.Cast<string>();
                    current = target.StockPart;
                    break;
                case "Accessory #1":
                    pool = target.Accessory1PartAssets.Cast<string>();
                    current = target.Accessory1Part;
                    break;
                case "Accessory #2":
                    pool = target.Accessory2PartAssets.Cast<string>();
                    current = target.Accessory2Part;
                    break;
                default:
                    return false;
            }
            if (pool == null)
            {
                skippedParts++;
                return false;
            }
            foreach (var candidate in candidates)
            {
                if (pool.Contains(candidate) == false)
                {
                    continue;
                }
                if (current == candidate)
                {
                    return false;
                }
                switch (aspect)
                {
                    case "Sight":
                        target.SightPart = candidate;
                        break;
                    case "Grip":
                        target.GripPart = candidate;
                        break;
                    case "Stock":
                        target.StockPart = candidate;
                        break;
                    case "Accessory #1":
                        target.Accessory1Part = candidate;
                        break;
                    case "Accessory #2":
                        target.Accessory2Part = candidate;
                        break;
                }
                return true;
            }
            skippedParts++;
            return false;
        }
    }
}
