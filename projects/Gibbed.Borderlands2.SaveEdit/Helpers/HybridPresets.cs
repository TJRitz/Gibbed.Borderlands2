// Added 2026-12-02 (TJRitz fork): Hybrid Presets — one-click part
// swaps for famous "hybrid" combos on specific unique guns (asked
// for by NAureliosV). Each preset targets one base weapon balance
// and swaps one or two parts on the gun selected in the Backpack
// tab, leaving everything else untouched. The swaps go through the
// normal view-model setters, so the display name, warnings and
// dirty state all follow, exactly like TJ's Perfect does.
//
// Honesty rule (hard): NO preset here is verified to survive an
// in-game load. Every preset ships labelled "Unverified — needs
// in-game test", in the UI, the README, the CHANGELOG and the
// Updates tab. Nothing here may be described as surviving or
// working until Terry has loaded it in-game and confirmed it.
//
// Why these combos are *believed* to survive: every swapped part
// is in the base balance's resolved part pool for its slot — the
// same pool membership the game's sanity check tests (and the
// same test this editor's own checker runs). A part outside the
// pool is what the game deletes on load; those combos already
// live in Custom Items' "Hybrids — Bank / sanity check off"
// group and are NOT repeated here. Pool membership is a belief,
// not a proof: only an in-game load settles it, which is why
// every card says so. A side effect of pool-legal parts: the
// editor's black-rarity highlight does NOT light up for these
// presets — the swapped part is legal for the balance. That is
// expected, and the cards say so instead of promising a warning
// that will not appear.
//
// Derivation (2026-12-02, verified programmatically against the
// game-data dumps in Gibbed.Borderlands2.GameInfo/Resources —
// Weapon Balance.json + Weapon Balance Part Lists.json resolved
// through the base chain with the Additive / Selective /
// Complete modes, the same resolution the app itself uses;
// part paths checked in Weapon Parts.json, the Sand Hawk prefix
// in Weapon Name Parts.json):
//   Bullets Go Fasterfied Sand Hawk — Sand Hawk balance
//     GD_Orchid_BossWeapons.SMG.SMG_Dahl_3_SandHawk; accessory #1
//     -> GD_Weap_SMG.Accessory.SMG_Accessory_Body3_Accelerated
//     (in the resolved accessory pool; its Bandit prefix is
//     "Bulets Go Fasterifed"); prefix part ->
//     GD_Weap_SMG.Name.Prefix_Bandit.Prefix_Body3_Accellerated
//     so the gun carries the famous name. Prefix parts are not
//     sanity-checked; the accessory is the gameplay swap.
//   Jakobs-Grip Twister — grip -> SG_Grip_Jakobs, stock ->
//     SG_Stock_Torgue (both in the Twister's pools).
//   Maliwan-Grip Torgue-Exhaust Norfleet — grip ->
//     L_Grip_Maliwan, exhaust (stock slot) -> L_Exhaust_Torgue;
//     verified on both Norfleet balances (base + Anemone).
//   Jakobs-Grip Pimpernel — grip -> SR_Grip_Jakobs.
//   Rapid Infinity — accessory #1 ->
//     Pistol_Accessory_Tech_3_Firerate; verified on both
//     Infinity balances (base + Anemone).
//   Double Lady Fist — accessory #1 ->
//     Pistol_Accessory_Laser_Double.
//   Vertical-Grip Interfacer — accessory #1 ->
//     SG_Accessory_VerticalGrip.
//   Vertical-Grip Conference Call — grip -> SG_Grip_Jakobs,
//     accessory #1 -> SG_Accessory_VerticalGrip.
//   Pre-Sequel (same derivation against Resources/Tps/Dumps;
//     TPS classic part paths are shared with BL2's data):
//   Dahl Torrent — grip -> SMG_Grip_Dahl, stock ->
//     SMG_Stock_Dahl. Jakobs-Grip Vertical-Grip Flakker — grip
//     -> SG_Grip_Jakobs, accessory #1 -> SG_Accessory_VerticalGrip.
//     Double 88 Fragnum — accessory #1 ->
//     Pistol_Accessory_Laser_Double.
//
// Candidates checked and skipped, with the data reason:
//   Interfacer + a sight — the Interfacer's sight pool is
//     empty, so any sight is outside the pool and the game
//     deletes it. Skipped.
//   Rapier bayonet (accessory #2) on other guns — accessory #2
//     pools are empty outside the Rapier's own balance, so the
//     swap is outside the pool. Skipped.
//   Non-shock Twister — the Twister's elemental pool is shock
//     only. Skipped.
//   Barrel swaps on uniques (e.g. a Norfleet barrel elsewhere)
//     — unique barrel pools hold only the gun's own barrel.
//     Skipped. Cross-type parts and other guns' unique parts
//     appear in no resolved pool at all (scanned every balance),
//     so no preset of that kind can be derived honestly.
//   Anemone (Commander Lilith) sniper parts on base-game
//     snipers — different part paths, absent from the base
//     pools. Skipped.
//
// Relationship to the existing preset systems (dedupe check,
// 2026-12-02): TJ's Perfect (Helpers/TJPerfect.cs) applies
// wholesale per-type parts to every gun of a type and refuses
// parts outside a gun's pool; Hybrid Presets are surgical —
// one named gun, one or two named swaps, everything else left
// alone — and reuse the same setter path. Custom Items'
// Hybrids group builds whole out-of-pool guns that the game
// deletes unless the sanity check is disabled; Hybrid Presets
// only ever swap in pool-legal parts on a gun you already own.

using System;
using System.Collections.Generic;
using Gibbed.Borderlands2.GameInfo;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class HybridPresets
    {
        public const string UnverifiedLabel = "Unverified — needs in-game test";

        internal enum PartSlot
        {
            Grip,
            Stock,
            Accessory1,
        }

        internal sealed class PartSwap
        {
            public PartSlot Slot;
            public string PartPath;
            public string PlainWords; // e.g. "grip → Jakobs grip"
        }

        internal sealed class HybridPreset
        {
            public string Name;
            public string BaseWeaponName; // e.g. "Sand Hawk"
            public GameKind Game;
            public string[] Balances;
            public PartSwap[] Swaps;
            public string PrefixPart; // may be null
            public string SwapText;   // the swap in plain words, for the card

            public string StatusLabel
            {
                get { return UnverifiedLabel; }
            }
        }

        internal enum ApplyOutcome
        {
            Applied,
            AlreadyApplied,
            Mismatch,
            NoWeapon,
        }

        internal sealed class ApplyResult
        {
            public ApplyOutcome Outcome;
            public string Message;
        }

        private static readonly HybridPreset[] _Presets = new[]
        {
            new HybridPreset()
            {
                Name = "Bullets Go Fasterfied Sand Hawk",
                BaseWeaponName = "Sand Hawk",
                Game = GameKind.Borderlands2,
                Balances = new[] { "GD_Orchid_BossWeapons.SMG.SMG_Dahl_3_SandHawk" },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Accessory1,
                        PartPath = "GD_Weap_SMG.Accessory.SMG_Accessory_Body3_Accelerated",
                        PlainWords = "accessory → fire-rate accessory",
                    },
                },
                PrefixPart = "GD_Weap_SMG.Name.Prefix_Bandit.Prefix_Body3_Accellerated",
                SwapText = "Accessory → the fire-rate accessory (\"Bulets Go Fasterifed\"), and the name prefix set to match. Everything else stays as it is.",
            },
            new HybridPreset()
            {
                Name = "Jakobs-Grip Twister",
                BaseWeaponName = "Twister",
                Game = GameKind.Borderlands2,
                Balances = new[] { "GD_Sage_Weapons.Shotgun.SG_Jakobs_3_Twister" },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Grip,
                        PartPath = "GD_Weap_Shotgun.Grip.SG_Grip_Jakobs",
                        PlainWords = "grip → Jakobs grip",
                    },
                    new PartSwap()
                    {
                        Slot = PartSlot.Stock,
                        PartPath = "GD_Weap_Shotgun.Stock.SG_Stock_Torgue",
                        PlainWords = "stock → Torgue stock",
                    },
                },
                SwapText = "Grip → Jakobs grip, stock → Torgue stock. Everything else stays as it is.",
            },
            new HybridPreset()
            {
                Name = "Maliwan-Grip Torgue-Exhaust Norfleet",
                BaseWeaponName = "Norfleet",
                Game = GameKind.Borderlands2,
                Balances = new[]
                {
                    "GD_Weap_Launchers.A_Weapons_Unique.RL_Maliwan_Alien_Norfleet",
                    "GD_Anemone_Weapons.A_Weapons_Unique.RL_Maliwan_Alien_Norfleet_Fire_100",
                },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Grip,
                        PartPath = "GD_Weap_Launchers.Grip.L_Grip_Maliwan",
                        PlainWords = "grip → Maliwan grip",
                    },
                    new PartSwap()
                    {
                        Slot = PartSlot.Stock,
                        PartPath = "GD_Weap_Launchers.Exhaust.L_Exhaust_Torgue",
                        PlainWords = "exhaust → Torgue exhaust",
                    },
                },
                SwapText = "Grip → Maliwan grip, exhaust → Torgue exhaust. Everything else stays as it is.",
            },
            new HybridPreset()
            {
                Name = "Jakobs-Grip Pimpernel",
                BaseWeaponName = "Pimpernel",
                Game = GameKind.Borderlands2,
                Balances = new[] { "GD_Orchid_BossWeapons.SniperRifles.Sniper_Maliwan_3_Pimpernel" },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Grip,
                        PartPath = "GD_Weap_SniperRifles.Grip.SR_Grip_Jakobs",
                        PlainWords = "grip → Jakobs grip",
                    },
                },
                SwapText = "Grip → Jakobs grip. Sight, stock, accessory and everything else stay as they are.",
            },
            new HybridPreset()
            {
                Name = "Rapid Infinity",
                BaseWeaponName = "Infinity",
                Game = GameKind.Borderlands2,
                Balances = new[]
                {
                    "GD_Weap_Pistol.A_Weapons_Legendary.Pistol_Vladof_5_Infinity",
                    "GD_Anemone_Weapons.A_Weapons_Legendary.Pistol_Vladof_5_Infinity_DD",
                },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Accessory1,
                        PartPath = "GD_Weap_Pistol.Accessory.Pistol_Accessory_Tech_3_Firerate",
                        PlainWords = "accessory → fire-rate accessory",
                    },
                },
                SwapText = "Accessory → the fire-rate accessory. Everything else stays as it is.",
            },
            new HybridPreset()
            {
                Name = "Double Lady Fist",
                BaseWeaponName = "Lady Fist",
                Game = GameKind.Borderlands2,
                Balances = new[] { "GD_Weap_Pistol.A_Weapons_Unique.Pistol_Hyperion_3_LadyFist" },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Accessory1,
                        PartPath = "GD_Weap_Pistol.Accessory.Pistol_Accessory_Laser_Double",
                        PlainWords = "accessory → double accessory",
                    },
                },
                SwapText = "Accessory → the double accessory (two pellets per shot). Everything else stays as it is.",
            },
            new HybridPreset()
            {
                Name = "Vertical-Grip Interfacer",
                BaseWeaponName = "Interfacer",
                Game = GameKind.Borderlands2,
                Balances = new[] { "GD_Sage_RaidWeapons.Shotgun.Sage_Seraph_Interfacer_Balance" },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Accessory1,
                        PartPath = "GD_Weap_Shotgun.Accessory.SG_Accessory_VerticalGrip",
                        PlainWords = "accessory → vertical grip",
                    },
                },
                SwapText = "Accessory → vertical grip. Everything else stays as it is.",
            },
            new HybridPreset()
            {
                Name = "Vertical-Grip Conference Call",
                BaseWeaponName = "Conference Call",
                Game = GameKind.Borderlands2,
                Balances = new[] { "GD_Weap_Shotgun.A_Weapons_Legendary.SG_Hyperion_5_ConferenceCall" },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Grip,
                        PartPath = "GD_Weap_Shotgun.Grip.SG_Grip_Jakobs",
                        PlainWords = "grip → Jakobs grip",
                    },
                    new PartSwap()
                    {
                        Slot = PartSlot.Accessory1,
                        PartPath = "GD_Weap_Shotgun.Accessory.SG_Accessory_VerticalGrip",
                        PlainWords = "accessory → vertical grip",
                    },
                },
                SwapText = "Grip → Jakobs grip, accessory → vertical grip. Everything else stays as it is.",
            },
            new HybridPreset()
            {
                Name = "Dahl Torrent",
                BaseWeaponName = "Torrent",
                Game = GameKind.PreSequel,
                Balances = new[] { "GD_Cork_Weap_SMG.A_Weapons_Legendary.SMG_Dahl_5_Torrent" },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Grip,
                        PartPath = "GD_Weap_SMG.Grip.SMG_Grip_Dahl",
                        PlainWords = "grip → Dahl grip",
                    },
                    new PartSwap()
                    {
                        Slot = PartSlot.Stock,
                        PartPath = "GD_Weap_SMG.Stock.SMG_Stock_Dahl",
                        PlainWords = "stock → Dahl stock",
                    },
                },
                SwapText = "Grip → Dahl grip, stock → Dahl stock. Everything else stays as it is.",
            },
            new HybridPreset()
            {
                Name = "Jakobs-Grip Vertical-Grip Flakker",
                BaseWeaponName = "Flakker",
                Game = GameKind.PreSequel,
                Balances = new[] { "GD_Cork_Weap_Shotgun.A_Weapons_Legendary.SG_Torgue_5_Flakker" },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Grip,
                        PartPath = "GD_Weap_Shotgun.Grip.SG_Grip_Jakobs",
                        PlainWords = "grip → Jakobs grip",
                    },
                    new PartSwap()
                    {
                        Slot = PartSlot.Accessory1,
                        PartPath = "GD_Weap_Shotgun.Accessory.SG_Accessory_VerticalGrip",
                        PlainWords = "accessory → vertical grip",
                    },
                },
                SwapText = "Grip → Jakobs grip, accessory → vertical grip. Everything else stays as it is.",
            },
            new HybridPreset()
            {
                Name = "Double 88 Fragnum",
                BaseWeaponName = "88 Fragnum",
                Game = GameKind.PreSequel,
                Balances = new[] { "GD_Cork_Weap_Pistol.A_Weapons_Legendary.Pistol_Torgue_5_88Fragnum" },
                Swaps = new[]
                {
                    new PartSwap()
                    {
                        Slot = PartSlot.Accessory1,
                        PartPath = "GD_Weap_Pistol.Accessory.Pistol_Accessory_Laser_Double",
                        PlainWords = "accessory → double accessory",
                    },
                },
                SwapText = "Accessory → the double accessory (two pellets per shot). Everything else stays as it is.",
            },
        };

        public static List<HybridPreset> GetForCurrentGame()
        {
            var game = Games.GameModules.Current.Kind;
            var result = new List<HybridPreset>();
            foreach (var preset in _Presets)
            {
                if (preset.Game == game)
                {
                    result.Add(preset);
                }
            }
            return result;
        }

        // Applies one preset to one gun through the normal VM
        // setters. A gun that is not the preset's base weapon is
        // never touched — the result explains and changes nothing.
        public static ApplyResult Apply(HybridPreset preset, BaseWeaponViewModel weapon)
        {
            if (preset == null)
            {
                return new ApplyResult()
                {
                    Outcome = ApplyOutcome.NoWeapon,
                    Message = "No preset picked — nothing was changed.",
                };
            }

            if (weapon == null)
            {
                return new ApplyResult()
                {
                    Outcome = ApplyOutcome.NoWeapon,
                    Message = string.Format(
                        "Select a {0} in the Backpack tab first — this preset applies to the selected gun. Nothing was changed.",
                        preset.BaseWeaponName),
                };
            }

            // Safe Load (2026-12-02): hybrid presets never rewrite
            // a custom/modded gun.
            if (weapon.IsCustomUnknown == true)
            {
                return new ApplyResult()
                {
                    Outcome = ApplyOutcome.Mismatch,
                    Message = string.Format(
                        "Your {0} is a custom/modded gun — hybrid presets don't touch modded gear, because this editor doesn't know its parts. Nothing was changed.",
                        weapon.DisplayName),
                };
            }

            var matches = false;
            foreach (var balance in preset.Balances)
            {
                if (string.Equals(weapon.Balance, balance, StringComparison.Ordinal) == true)
                {
                    matches = true;
                    break;
                }
            }

            if (matches == false)
            {
                return new ApplyResult()
                {
                    Outcome = ApplyOutcome.Mismatch,
                    Message = string.Format(
                        "This preset is for a {0}. The selected gun is a {1} — select a {0} in the Backpack tab and try again. Nothing was changed.",
                        preset.BaseWeaponName,
                        weapon.DisplayName),
                };
            }

            var changed = new List<string>();
            foreach (var swap in preset.Swaps)
            {
                if (ApplySwap(weapon, swap) == true)
                {
                    changed.Add(swap.PlainWords);
                }
            }

            if (preset.PrefixPart != null &&
                string.Equals(weapon.PrefixPart, preset.PrefixPart, StringComparison.Ordinal) == false)
            {
                weapon.PrefixPart = preset.PrefixPart;
                changed.Add("name prefix → \"Bulets Go Fasterifed\"");
            }

            if (changed.Count == 0)
            {
                return new ApplyResult()
                {
                    Outcome = ApplyOutcome.AlreadyApplied,
                    Message = string.Format(
                        "Your {0} already has this preset's parts — nothing to change. Still {1}: save, load in-game, and check the gun is still there.",
                        weapon.DisplayName,
                        UnverifiedLabel.ToLowerInvariant()),
                };
            }

            var verdict = weapon.FailsSanityCheck == true
                ? "Heads-up: this gun flags black-rarity in the editor (it carries a part outside its balance pool), so the game may delete it on load."
                : "The editor's sanity check passes this gun — the swapped part is in the balance's pool, which is why it's believed to survive.";

            return new ApplyResult()
            {
                Outcome = ApplyOutcome.Applied,
                Message = string.Format(
                    "Applied {0} to your {1}: {2}. {3} {4} — save, load in-game, and check the gun is still there with the swapped part.",
                    preset.Name,
                    weapon.DisplayName,
                    string.Join("; ", changed.ToArray()),
                    verdict,
                    UnverifiedLabel),
            };
        }

        private static bool ApplySwap(BaseWeaponViewModel weapon, PartSwap swap)
        {
            switch (swap.Slot)
            {
                case PartSlot.Grip:
                    if (string.Equals(weapon.GripPart, swap.PartPath, StringComparison.Ordinal) == true)
                    {
                        return false;
                    }
                    weapon.GripPart = swap.PartPath;
                    return true;
                case PartSlot.Stock:
                    if (string.Equals(weapon.StockPart, swap.PartPath, StringComparison.Ordinal) == true)
                    {
                        return false;
                    }
                    weapon.StockPart = swap.PartPath;
                    return true;
                case PartSlot.Accessory1:
                    if (string.Equals(weapon.Accessory1Part, swap.PartPath, StringComparison.Ordinal) == true)
                    {
                        return false;
                    }
                    weapon.Accessory1Part = swap.PartPath;
                    return true;
                default:
                    return false;
            }
        }
    }
}
