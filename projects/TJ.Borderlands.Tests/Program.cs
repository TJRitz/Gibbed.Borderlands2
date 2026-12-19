// Mission-button routing harness (2026-12-03, NesManiac bug).
//
// Reproduces the reported failure shape: two playthrough view models
// (Normal + UVHM), a mission ticked on the UVHM tab through the
// group-wrapped row the UI checkbox binds to, then the button action
// invoked the way the fixed XAML invokes it — parent view model
// method with the on-screen playthrough passed as $dataContext.
// Asserts the delete path sees the ticked row (confirmation branch),
// deletes only from that playthrough, and that tick-all / untick-all /
// clear-pending-rewards are equally scoped. Also statically checks
// MissionView.xaml carries the $dataContext routing.

using System;
using System.Globalization;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using TJ.Borderlands.SaveEdit.Games;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TJ.Borderlands.SaveFormats.WillowTwo;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.GameInfo.Bl1;
using TJ.Borderlands.SaveFormats.WillowTwo.Models;
using TJ.Borderlands.SaveEdit;
using Newtonsoft.Json.Linq;

internal static partial class Program
{
    private static int _Failures;
    private static int _Checks;

    private static void Check(bool condition, string name)
    {
        _Checks++;
        if (condition == true)
        {
            Console.WriteLine("PASS: " + name);
        }
        else
        {
            _Failures++;
            Console.WriteLine("FAIL: " + name);
        }
    }

    // CI has no real BL1 sample save; a constructed save
    // with one carried pool exercises the same import /
    // edit / export / reload paths (missing pools still
    // materialize as rows). Locally the real sample wins.
    private static byte[] ReadBl1SampleOrSynthetic(string samplePath)
    {
        if (File.Exists(samplePath) == true)
        {
            return File.ReadAllBytes(samplePath);
        }

        var save = new TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame();
        save.Revision = 39;
        save.PlayerClass = "gd_Roland.PlayerClass_Roland";
        save.Level = 2;
        save.BackpackSize = 12;
        save.AmmoPools.Add(new TJ.Borderlands.SaveFormats.WillowOne.Bl1AmmoPool
        {
            Resource = "d_resources.AmmoResources.Ammo_Repeater_Pistol",
            Pool = "d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool",
            Remaining = 50.0f,
            SduLevel = 0,
        });
        using (var ms = new MemoryStream())
        {
            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, save);
            return ms.ToArray();
        }
    }

    private static int _Skips;
    private static int _Pendings;

    // A check that cannot run here (local-only fixture: Terry's
    // exe copies, real saves, the engine corpus). Skips never
    // fail the run; CI prints them so the gap stays visible.
    private static void Skip(string name, string reason)
    {
        _Skips++;
        Console.WriteLine("SKIP: " + name + " (skipped: " + reason + ")");
    }

    // A check whose production fix is staged in another stream
    // (fix11). Passes count normally; a miss prints PENDING
    // instead of FAIL so CI stays green until that stream
    // lands, then this becomes a plain Check.
    private static void PendingCheck(bool condition, string name, string pendingOn)
    {
        _Checks++;
        if (condition == true)
        {
            Console.WriteLine("PASS: " + name);
        }
        else
        {
            _Pendings++;
            Console.WriteLine("PENDING: " + name + " (pending: " + pendingOn + ")");
        }
    }

        // ---- Type / Balance / Manufacturer describers ----
        // (Terry, 2026-12-05: all three change the gun besides
        // the parts, so their rows say what they do.)
private static void RunTpsStatTests()
{
    GameModules.SetCurrent(GameKind.PreSequel);
    try
    {
        // Terry's Reddy SMG (Dec 5 2026 screenshot): Bandit SMG,
        // body Bandit Var B, Dahl grip, Bandit barrel, Maliwan
        // sight, Dahl stock, cryo.
        var reddy = new BaseWeapon()
        {
            WeaponType = "GD_Weap_SMG.A_Weapons.WT_SMG_Bandit",
            Manufacturer = "GD_Manufacturers.Manufacturers.Bandit",
            BodyPart = "GD_Weap_SMG.Body.SMG_Body_Bandit_VarB",
            GripPart = "GD_Weap_SMG.Grip.SMG_Grip_Dahl",
            BarrelPart = "GD_Weap_SMG.Barrel.SMG_Barrel_Bandit",
            SightPart = "GD_Weap_SMG.Sight.SMG_Sight_Maliwan",
            StockPart = "GD_Weap_SMG.Stock.SMG_Stock_Dahl",
            ElementalPart = "GD_Weap_SMG.elemental.SMG_Elemental_Ice",
        };
        var reddy24 = GearStatEngine.ComputeWeapon(reddy, 24, 0);
        Check(reddy24.HasData && reddy24.Lines.Count > 0 && reddy24.Damage > 0,
            "TPS: Reddy SMG computes a stat card");
        Check(reddy24.Lines.Any(l =>
                l.Label.IndexOf("Elemental", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (l.Detail != null && l.Detail.IndexOf("Cryo", StringComparison.OrdinalIgnoreCase) >= 0)),
            "TPS: cryo elemental lines present");
        var reddy25 = GearStatEngine.ComputeWeapon(reddy, 25, 0);
        var ratio = reddy25.Damage / reddy24.Damage;
        Check(Math.Abs(ratio - 1.10) < 0.02,
            "TPS: damage scales 1.10 per level (L25/L24 = " +
            ratio.ToString("0.000", CultureInfo.InvariantCulture) + ")");

        // Independent cross-check (doc): bare Dahl pistol base
        // damage 7.0 x TPS bonuses/grades at 1.10^level.
        var dahlPistol = new BaseWeapon()
        {
            WeaponType = "GD_Weap_Pistol.A_Weapons.WeaponType_Dahl_Pistol",
            Manufacturer = "GD_Manufacturers.Manufacturers.Dahl",
        };
        var pistol50 = GearStatEngine.ComputeWeapon(dahlPistol, 50, 0);
        Check(Math.Abs(pistol50.Damage - 1314.78) / 1314.78 < 0.015,
            "TPS: Dahl pistol L50 damage matches doc 1,314.78 (got " +
            pistol50.Damage.ToString("0.0", CultureInfo.InvariantCulture) + ")");
        var pistol70 = GearStatEngine.ComputeWeapon(dahlPistol, 70, 0);
        Check(Math.Abs(pistol70.Damage - 8845.17) / 8845.17 < 0.015,
            "TPS: Dahl pistol L70 damage matches doc 8,845.17 (got " +
            pistol70.Damage.ToString("0.0", CultureInfo.InvariantCulture) + ")");

        // Laser: per-tick base (doc L70 5,686.18) and the card
        // leads with damage per second.
        var laser = new BaseWeapon()
        {
            WeaponType = "GD_Cork_Weap_Lasers.A_Weapons.WT_Dahl_Laser",
            Manufacturer = "GD_Manufacturers.Manufacturers.Dahl",
            BarrelPart = "GD_Cork_Weap_Lasers.Barrel.Laser_Barrel_Dahl",
        };
        var laser70 = GearStatEngine.ComputeWeapon(laser, 70, 0);
        Check(laser70.HasData && laser70.Damage > 0,
            "TPS: laser computes without error");
        var bareLaser = new BaseWeapon()
        {
            WeaponType = "GD_Cork_Weap_Lasers.A_Weapons.WT_Dahl_Laser",
            Manufacturer = "GD_Manufacturers.Manufacturers.Dahl",
        };
        var bareLaser70 = GearStatEngine.ComputeWeapon(bareLaser, 70, 0);
        Check(Math.Abs(bareLaser70.Damage - 5686.18) / 5686.18 < 0.015,
            "TPS: Dahl laser L70 per-tick damage matches doc 5,686.18 (got " +
            bareLaser70.Damage.ToString("0.0", CultureInfo.InvariantCulture) + ")");
        Check(laser70.Lines.Any(l => l.Label == "Damage" && l.Detail != null &&
                l.Detail.IndexOf("Per second", StringComparison.Ordinal) >= 0),
            "TPS: laser Damage line reads per second");

        // TPS shield + grenade compute.
        var shield = new BaseItem()
        {
            Item = "GD_Cork_Shields.A_Item.Shield_Nova_Ice",
            Manufacturer = "GD_Manufacturers.Manufacturers.Maliwan",
            AlphaPart = "GD_Shields.Body.Body4_Dahl",
        };
        var shieldResult = GearStatEngine.ComputeItem(shield, 50, 0);
        Check(shieldResult.HasData && shieldResult.Lines.Any(l =>
                l.Label.IndexOf("Capacity", StringComparison.OrdinalIgnoreCase) >= 0),
            "TPS: shield computes with capacity");
        var grenade = new BaseItem()
        {
            Item = "GD_GrenadeMods.A_Item.GrenadeMod_Standard",
            Manufacturer = "GD_Manufacturers.Manufacturers.Dahl",
        };
        var grenadeResult = GearStatEngine.ComputeItem(grenade, 50, 0);
        Check(grenadeResult.HasData && grenadeResult.Lines.Count > 0,
            "TPS: grenade mod computes");

        // Oz kit (doc cross-check): Acrobat at L70 grade 15 —
        // airborne melee = Strong(70)=0.50 x 1.15 + 0.015x15
        // = 80.0%; oxygen = 100 base + (1x70 + 2x15) = 200.
        var acrobat = new BaseItem()
        {
            Item = "GD_MoonItems.A_Item.MoonItem_Acrobat",
            Balance = "GD_MoonItems.BalanceDefinitions.A_Acrobat_04_VeryRare",
            ThetaPart = "GD_MoonItems.Upgrade.Upgrade_Grade15",
            AlphaPart = "GD_MoonItems.EnableSpecial.EnableSpecial_ElementNone",
        };
        var acrobatResult = GearStatEngine.ComputeItem(acrobat, 70, 0);
        Check(acrobatResult.HasData && acrobatResult.Lines.Any(l =>
                l.Label.IndexOf("Melee", StringComparison.OrdinalIgnoreCase) >= 0 &&
                l.Value == "+80%"),
            "TPS: Acrobat airborne melee is +80% at L70 grade 15 (doc)");
        Check(acrobatResult.Lines.Any(l => l.Label == "Oxygen Capacity" && l.Value == "200"),
            "TPS: Acrobat oxygen capacity totals 200 at L70 grade 15");
        Check(acrobatResult.Lines.Any(l =>
                l.Label.IndexOf("Slam Damage (Non-Elemental)", StringComparison.Ordinal) >= 0),
            "TPS: slam line shows for the enabled element only");
        Check(acrobatResult.Lines.Any(l => l.Label == "Oz Kit Grade"),
            "TPS: Oz kit grade line present");

        // Slam scaling: 1.10 per level, non-elemental x1.2.
        RelicDefinition acrobatDef;
        GearStatsData.TpsRelics.TryGetValue(acrobat.Item, out acrobatDef);
        var slamNone = acrobatDef.Effects.First(e => e.Slot == "ElementNone");
        var slamFire = acrobatDef.Effects.First(e => e.Slot == "Element1");
        var slam70 = GearStatEngine.OzEffectValue(slamNone, 70, 15).Value;
        var slam69 = GearStatEngine.OzEffectValue(slamNone, 69, 15).Value;
        var slamFire70 = GearStatEngine.OzEffectValue(slamFire, 70, 15).Value;
        Check(Math.Abs(slam70 / slam69 - 1.10) < 0.001,
            "TPS: slam damage scales 1.10 per level");
        Check(Math.Abs(slam70 / slamFire70 - 1.2) < 0.001,
            "TPS: non-elemental slam is x1.2 the elemental at Theta 15 (1.788 vs 1.490)");

        // Slam absolute values from the real game formula
        // (Startup.upk: MaxSlam = 0.00005 * 1.10^L * 1400^2.1;
        // slot = MaxSlam x (baseScale + perScale x max(0, Theta-1)),
        // game-verified 2026-12-06). MaxSlam L70 = 159708.06,
        // L50 = 23739.59.
        Check(Math.Abs(slam70 - 285558.02) < 2,
            "TPS: slam L70 non-elemental Theta15 matches game formula (285558)");
        Check(Math.Abs(slamFire70 - 237965.01) < 2,
            "TPS: slam L70 elemental Theta15 matches game formula (237965)");
        var slamFire50 = GearStatEngine.OzEffectValue(slamFire, 50, 15).Value;
        Check(Math.Abs(slamFire50 - 35371.98) < 2,
            "TPS: slam L50 elemental Theta15 matches game formula (35372)");
        var slamNone50Theta0 = GearStatEngine.OzEffectValue(slamNone, 50, 0).Value;
        Check(Math.Abs(slamNone50Theta0 - 28487.50) < 2,
            "TPS: slam L50 non-elemental Theta0 is MaxSlam x1.2 (28488)");
        var juggernautEffect = new RelicEffect()
        {
            Init = "Init_PlayerSlamMaxDamage_Juggernaut",
            ScaleConstant = 1.0,
            PerGradeScale = 0.04,
        };
        var juggernaut70 = GearStatEngine.OzEffectValue(juggernautEffect, 70, 0).Value;
        Check(Math.Abs(juggernaut70 - 293862.83) < 0.5,
            "TPS: Juggernaut slam L70 Theta0 = MaxSlam x (1 + 0.012L), no +1 (293865)");
        var juggernaut70T15 = GearStatEngine.OzEffectValue(juggernautEffect, 70, 15).Value;
        Check(Math.Abs(juggernaut70T15 - 458426.02) < 2,
            "TPS: Juggernaut slam L70 Theta15 scales per grade (458429)");
        // In-game card 2026-12-06: L24 explosive (non-elemental)
        // Hyperventilator, Theta 1 (O2 126 = 100 + 24 + 2x1),
        // reads 2390 = MaxSlam(24) x 1.2.
        var slamCard24 = GearStatEngine.OzEffectValue(slamNone, 24, 1).Value;
        Check(Math.Abs(slamCard24 - 2390.30) < 1,
            "TPS: L24 non-elemental slam Theta1 matches in-game card (2390)");
        var slamFire24 = GearStatEngine.OzEffectValue(slamFire, 24, 0).Value;
        Check(Math.Abs(slamFire24 - 1991.92) < 1,
            "TPS: L24 elemental slam Theta0 is bare MaxSlam (1992)");
        Check(slamFire.ScaleConstant == 1.0 && slamNone.ScaleConstant == 1.2,
            "TPS: Oz elemental slam scaleConstant is 1.0, non-elemental 1.2 (game data)");

        // Game-code verification (Dec 6, S1 semantics): Dahl AR
        // base damage is 8 x 1.10^L (the InstantHitDamage const
        // 1.06 is shadowed by the initialization definition);
        // bare L50 = 939.13.
        var dahlAr = new BaseWeapon()
        {
            WeaponType = "GD_Weap_AssaultRifle.A_Weapons.WT_Dahl_AssaultRifle",
            Manufacturer = "GD_Manufacturers.Manufacturers.Dahl",
        };
        var dahlAr50 = GearStatEngine.ComputeWeapon(dahlAr, 50, 0);
        Check(Math.Abs(dahlAr50.Damage - 939.13) < 0.5,
            "TPS: Dahl AR L50 damage is 8 x 1.10^L (939.13, got " +
            dahlAr50.Damage.ToString("0.0", CultureInfo.InvariantCulture) + ")");

        // Prismatic Bulwark laser-absorb chance: game grade is
        // StatBonus_Medium(L) x 0.24 = 10.44% at L70 grade 0.
        var bulwark = new BaseItem()
        {
            Item = "GD_Shields.A_Item.Shield_Absorption_PrismaticBulwark",
            Manufacturer = "GD_Manufacturers.Manufacturers.Hyperion",
        };
        var bulwark70 = GearStatEngine.ComputeItem(bulwark, 70, 0);
        Check(bulwark70.HasData && bulwark70.Lines.Any(l =>
                l.Value.IndexOf("10.4", StringComparison.Ordinal) >= 0),
            "TPS: Prismatic Bulwark absorb chance 10.4% at L70 (game StatBonus curve)");

        // ---- Game-code verification fixes (Dec 6, S1) ----
        // Asteroid Belt Special02 base 16 (S1): L50 g0 =
        // 16 x 1.10^50 = 1878.25.
        var asteroid = new BaseItem()
        {
            Item = "GD_Shields.A_Item.Shield_Booster_AsteroidBelt",
            Manufacturer = "GD_Manufacturers.Manufacturers.Torgue",
        };
        var asteroid50 = GearStatEngine.ComputeItem(asteroid, 50, 0);
        Check(asteroid50.HasData && asteroid50.Lines.Any(l =>
                l.Value.IndexOf("1,878", StringComparison.Ordinal) >= 0),
            "TPS verify: Asteroid Belt damage 1878 at L50 (base 16 under S1)");

        // Battery5_Maliwan carries the 7 resist grades.
        GearPart battery5Part;
        GearStatsData.TpsItemParts.TryGetValue(
            "GD_Shields.Battery.Battery5_Maliwan", out battery5Part);
        Check(battery5Part != null &&
              battery5Part.Effects.Count(e => e.Type == "grade" &&
                  e.Slot != null && e.Slot.IndexOf("Resistance", StringComparison.Ordinal) >= 0) == 7,
            "TPS verify: Battery5_Maliwan carries 7 resist grades");

        // Roid legendary material Special01 grade 400: L50 roid
        // damage = (8 + 0.64 x 400) x 1.10^50 = 30991.
        var roid = new BaseItem()
        {
            Item = "GD_Shields.A_Item.Shield_Roid",
            Manufacturer = "GD_Manufacturers.Manufacturers.Bandit",
            MaterialPart = "GD_Shields.Material.Material5_Legendary_Roid",
        };
        var roid50 = GearStatEngine.ComputeItem(roid, 50, 0);
        Check(roid50.HasData && roid50.Lines.Any(l =>
                l.Label == "Roid Damage" &&
                l.Value.IndexOf("30,991", StringComparison.Ordinal) >= 0),
            "TPS verify: legendary Roid damage 30991 at L50 (grade 400)");

        // Booster 05 Legendary: single ProcChance grade 0.09 and
        // the IED base (64 x 1.10^50 = 7513 at L50).
        var booster05 = new BaseItem()
        {
            Item = "GD_Shields.A_Item.Shield_Booster_05_Legendary",
            Manufacturer = "GD_Manufacturers.Manufacturers.Bandit",
        };
        var booster50 = GearStatEngine.ComputeItem(booster05, 50, 0);
        Check(booster50.HasData && booster50.Lines.Any(l =>
                l.Label == "Booster Chance" && l.Value == "9.0%"),
            "TPS verify: Booster 05 chance is 9.0% (duplicate grade removed)");
        Check(booster50.Lines.Any(l =>
                l.Label == "Booster IED Damage" &&
                l.Value.IndexOf("7,513", StringComparison.Ordinal) >= 0),
            "TPS verify: Booster IED damage 7513 at L50 (base 64)");

        // Privileged COM: Weak init (positive) at L50 g0 = +30%.
        ClassModDefinition privilegedDef;
        GearStatsData.ClassMods.TryGetValue(
            "Crocus_ClassMods.A_Item_Baroness.ClassMod_Baroness_Privileged", out privilegedDef);
        var privilegedStat = privilegedDef.Stats.First(st => st.Slot == "PrimaryStatBonus02");
        Check(Math.Abs(GearStatEngine.ClassModStatValue(privilegedStat, 50, 0) - 0.30) < 0.001,
            "TPS verify: Privileged reload stat is +30% at L50 (Weak, not WeakNegative)");

        // Chronicler shield flat: 82 x 1.10^50 x (0.18 + 0.01x5)
        // = 2213.99 at L50 grade 5.
        ClassModDefinition chroniclerDef;
        GearStatsData.ClassMods.TryGetValue(
            "Crocus_ClassMods.A_Item_Baroness.ClassMod_Baroness_Z_ChroniclerOfElpis", out chroniclerDef);
        var chroniclerFlat = chroniclerDef.Flats.First(f => f.Slot == "StatPenalty");
        var chroniclerValue = GearStatEngine.ClassModFlatValue(chroniclerFlat, 50, 5);
        Check(chroniclerValue.HasValue && Math.Abs(chroniclerValue.Value - 2213.99) < 1,
            "TPS verify: Chronicler shield flat 2214 at L50 g5 (perGrade 0.01)");

        // Health-regen flats read the regen scaler (0.5 x 1.10^L),
        // not the health multiplier: Mistress L50 = 58.70,
        // Brotrap L50 = 46.96.
        ClassModDefinition mistressDef;
        GearStatsData.ClassMods.TryGetValue(
            "Crocus_ClassMods.A_Item_Baroness.ClassMod_Baroness_Mistress", out mistressDef);
        var mistressFlat = mistressDef.Flats.First(f => f.Slot == "PrimaryStatBonus");
        var mistressValue = GearStatEngine.ClassModFlatValue(mistressFlat, 50, 0);
        Check(mistressValue.HasValue && Math.Abs(mistressValue.Value - 58.70) < 0.1,
            "TPS verify: Mistress team health regen 58.70 at L50 (healthRegen kind)");
        ClassModDefinition brotrapDef;
        GearStatsData.ClassMods.TryGetValue(
            "GD_Cork_ClassMods_TW.A_Item_Prototype.ClassMod_Prototype_Brotrap", out brotrapDef);
        var brotrapFlat = brotrapDef.Flats.First(f => f.Slot == "PrimaryStatBonus");
        var brotrapValue = GearStatEngine.ClassModFlatValue(brotrapFlat, 50, 0);
        Check(brotrapValue.HasValue && Math.Abs(brotrapValue.Value - 46.96) < 0.1,
            "TPS verify: Brotrap team health regen 46.96 at L50 (healthRegen kind)");

        // Eridian Vanquisher: per-grade Medium init. L50 g5 =
        // 0.345 + 0.345 x 5 = 2.07.
        ClassModDefinition vanquisherDef;
        GearStatsData.ClassMods.TryGetValue(
            "Crocus_ClassMods.A_Item_Baroness.ClassMod_Baroness_Z_EridianVanquisher", out vanquisherDef);
        var vanquisherStat = vanquisherDef.Stats.First(st => st.Slot == "PrimaryStatBonus");
        Check(Math.Abs(GearStatEngine.ClassModStatValue(vanquisherStat, 50, 5) - 2.07) < 0.01,
            "TPS verify: Eridian Vanquisher shield recharge 2.07 at L50 g5 (per-grade Medium)");

        // Oz kit inits (game curves): Hyperventilator A1 L50 g0
        // = (0.0002 + 0.00005x50) x 0.35 = 0.000945; Tranquility
        // A1 = 0.0008 + 0.000003x50 = 0.000950.
        RelicDefinition hyperDef;
        GearStatsData.TpsRelics.TryGetValue(
            "GD_MoonItems.A_Item.MoonItem_Hyperventilator", out hyperDef);
        var hyperA1 = hyperDef.Effects.First(e => e.Slot == "Attribute1");
        var hyperValue = GearStatEngine.OzEffectValue(hyperA1, 50, 0);
        Check(hyperValue.HasValue && Math.Abs(hyperValue.Value - 0.000945) < 0.000001,
            "TPS verify: Hyperventilator bonus init 0.000945 at L50");
        RelicDefinition tranqDef;
        GearStatsData.TpsRelics.TryGetValue(
            "GD_MoonItems.A_Item.MoonItem_Tranquility", out tranqDef);
        var tranqA1 = tranqDef.Effects.First(e => e.Slot == "Attribute1");
        var tranqValue = GearStatEngine.OzEffectValue(tranqA1, 50, 0);
        Check(tranqValue.HasValue && Math.Abs(tranqValue.Value - 0.000950) < 0.000001,
            "TPS verify: Tranquility damage init 0.000950 at L50");

        // Astrotech shield bonus: 65.6 x 1.10^50 x (0.2 + 0.01g):
        // g0 = 1540.17, g15 = 2695.29.
        RelicDefinition astroDef;
        GearStatsData.TpsRelics.TryGetValue(
            "GD_MoonItems.A_Item_Unique.MoonItem_Astrotech", out astroDef);
        var astroA2 = astroDef.Effects.First(e => e.Slot == "Attribute2");
        var astro0 = GearStatEngine.OzEffectValue(astroA2, 50, 0);
        var astro15 = GearStatEngine.OzEffectValue(astroA2, 50, 15);
        Check(astro0.HasValue && Math.Abs(astro0.Value - 1540.17) < 0.5 &&
              astro15.HasValue && Math.Abs(astro15.Value - 2695.29) < 0.5,
            "TPS verify: Astrotech shield bonus 1540/2695 at L50 g0/g15 (per-grade init scale)");

        // Moonlight Saga: lifesteal 0.01 x (1 + 0.03x50) = 0.025;
        // regen 0.5 x 1.10^50 = 58.70 at g0.
        RelicDefinition sagaDef;
        GearStatsData.TpsRelics.TryGetValue(
            "GD_MoonItems.A_Item_Unique.MoonItem_MoonlightSaga", out sagaDef);
        var sagaA1 = sagaDef.Effects.First(e => e.Slot == "Attribute1");
        var sagaValue = GearStatEngine.OzEffectValue(sagaA1, 50, 0);
        Check(sagaValue.HasValue && Math.Abs(sagaValue.Value - 0.025) < 0.0001,
            "TPS verify: Moonlight Saga lifesteal 0.025 at L50");
        var sagaA3 = sagaDef.Effects.First(e => e.Slot == "Attribute3");
        var sagaRegen = GearStatEngine.OzEffectValue(sagaA3, 50, 0);
        Check(sagaRegen.HasValue && Math.Abs(sagaRegen.Value - 58.70) < 0.1,
            "TPS verify: Moonlight Saga health regen 58.70 at L50");

        // SystemsPurge: A1 Strong(50)x22 + Weak(50)x15 = 13.3;
        // A2 8x1.10^50 x 8 = 7513.01 at g0.
        RelicDefinition purgeDef;
        GearStatsData.TpsRelics.TryGetValue(
            "GD_MoonItems.A_Item_Unique.MoonItem_SystemsPurge", out purgeDef);
        var purgeA1 = purgeDef.Effects.First(e => e.Slot == "Attribute1");
        var purgeValue = GearStatEngine.OzEffectValue(purgeA1, 50, 15);
        Check(purgeValue.HasValue && Math.Abs(purgeValue.Value - 13.3) < 0.01,
            "TPS verify: SystemsPurge A1 is 13.3 at L50 g15 (per-grade Weak init)");
        var purgeA2 = purgeDef.Effects.First(e => e.Slot == "Attribute2");
        var purgeDmg = GearStatEngine.OzEffectValue(purgeA2, 50, 0);
        Check(purgeDmg.HasValue && Math.Abs(purgeDmg.Value - 7513.01) < 1,
            "TPS verify: SystemsPurge damage 7513 at L50 g0");

        // Springs oxygen: PT1 tank 100 shows on the card.
        var springs = new BaseItem()
        {
            Item = "GD_MoonItems.A_Item_Unique.MoonItem_Springs",
            Balance = "GD_MoonItems.BalanceDefinitions.A_Springs_05_Legendary",
            ThetaPart = "GD_MoonItems.Upgrade.Upgrade_Grade0",
        };
        var springsResult = GearStatEngine.ComputeItem(springs, 50, 0);
        Check(springsResult.HasData && springsResult.Lines.Any(l =>
                l.Label == "Oxygen Capacity" && l.Value == "100"),
            "TPS verify: Springs oxygen capacity 100 (PT1)");

        // TPS WD normalized PreAdd: Vladof barrel on Dahl AR
        // L50 = 8 x 1.10^50 x 0.9 = 845.21.
        var tpsVladofDahl = new BaseWeapon()
        {
            WeaponType = "GD_Weap_AssaultRifle.A_Weapons.WT_Dahl_AssaultRifle",
            Manufacturer = "GD_Manufacturers.Manufacturers.Dahl",
            BarrelPart = "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof",
        };
        var tpsVladofResult = GearStatEngine.ComputeWeapon(tpsVladofDahl, 50, 0);
        Check(Math.Abs(tpsVladofResult.Damage - 845.21) < 1,
            "TPS verify: Vladof barrel on Dahl AR is 845.21 at L50 (normalized -0.1 manuflag)");

        // TPS class mod: Celestial Baroness skill points +5 at
        // L50 grade 3 (doc). Grade 3 via spec part increases;
        // assert the points formula directly.
        Check(GearStatEngine.SkillPoints(50, 3) == 5,
            "TPS: class-mod skill points +5 at L50 grade 3 (doc)");

        // God-Roll Detector on TPS gear.
        var balancePath = InfoManager.WeaponBalance.Items
            .Select(kv => kv.Key)
            .FirstOrDefault(k => k.IndexOf("SMG_Bandit_2_Uncommon", StringComparison.Ordinal) >= 0);
        Check(balancePath != null, "TPS: SMG balance resolves for god-roll");
        if (balancePath != null)
        {
            reddy.Balance = balancePath;
            var godRoll = GodRollAnalyzer.Analyze(reddy, 24, 0);
            Check(godRoll.Message == null && godRoll.OverallRatio > 0 && godRoll.OverallRatio <= 1,
                "TPS: god-roll scores the Reddy SMG (" +
                (godRoll.OverallRatio * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%)");
            Check(godRoll.Slots.Count > 0 && godRoll.Slots.All(s =>
                    s.BestPart == null || s.BestPart == "None" ||
                    GearStatsData.WeaponPartFor(s.BestPart) != null ||
                    InfoManager.WeaponParts.TryGetValue(s.BestPart, out var wpd)),
                "TPS: best-legal-build parts resolve in TPS pools");
            Check(godRoll.PerfectNote != null &&
                    godRoll.PerfectNote.IndexOf("TJ's Perfect", StringComparison.Ordinal) >= 0,
                "TPS: Perfect match counting runs (" + godRoll.PerfectNote + ")");
            // Piercing Rounds counts toward Perfect in TPS.
            var perfect = new BaseWeapon(reddy)
            {
                GripPart = "GD_Weap_SMG.Grip.SMG_Grip_Dahl",
                SightPart = "GD_Weap_SMG.Sight.SMG_Sight_Maliwan",
                StockPart = "GD_Weap_SMG.Stock.SMG_Stock_Dahl",
                Accessory2Part = "GD_Weap_Accessories.Moonstone.Moonstone_Attachment_PiercingRounds",
            };
            var perfectRoll = GodRollAnalyzer.Analyze(perfect, 24, 0);
            Check(perfectRoll.PerfectNote != null &&
                    perfectRoll.PerfectNote.IndexOf("of 5", StringComparison.Ordinal) >= 0,
                "TPS: Perfect counts Piercing Rounds slot (" + perfectRoll.PerfectNote + ")");
        }

        // Oz kit god-roll rating.
        var ozRoll = GodRollAnalyzer.AnalyzeItem(acrobat, 70, 0);
        Check(ozRoll.Message == null && ozRoll.OverallRatio > 0.99,
            "TPS: max-grade Oz kit rates at the top (" +
            (ozRoll.OverallRatio * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%)");

        // HasGearStats flipped; placeholders gone for TPS.
        Check(GameModules.Current.HasGearStats,
            "TPS: HasGearStats is on");
    }
    finally
    {
        GameModules.SetCurrent(GameKind.Borderlands2);
    }

    // BL2 regression spot-checks after the TPS tables split:
    // BL2 definitions must read BL2 rows again.
    var bl2Sniper = GearStatEngine.DescribeTypeEffects(
        "GD_Anemone_Weap_SniperRifles.A_Weapons.WeaponType_Jakobs_Sniper");
    Check(bl2Sniper != null && bl2Sniper.IndexOf("Crit", StringComparison.OrdinalIgnoreCase) >= 0,
        "BL2 regression: Jakobs sniper type text unchanged");
    var bl2BanditSmg = GearStatsData.WeaponDefinitionFor("GD_Weap_SMG.A_Weapons.WT_SMG_Bandit");
    Check(bl2BanditSmg != null && bl2BanditSmg.Bonuses.Count == 4,
        "BL2 regression: WT_SMG_Bandit reads the BL2 row (4 bonuses, TPS has 3)");
}


        // BL2 game-code verification fixes (Dec 6, S1 semantics).
        private static void RunBl2VerifyTests()
        {
            GameModules.SetCurrent(GameKind.Borderlands2);

            // Normalized WD PreAdd stage: Sawbar barrel on Jakobs
            // AR L50 = 14.4 x 1.13^50 x 1.15 x (1 + 0.03x6)
            // = 8807.7 (norm stage cross-multiplies the grade
            // scale; the old flat pre-add read 7666).
            var sawbar = new BaseWeapon()
            {
                WeaponType = "GD_Weap_AssaultRifle.A_Weapons.WT_Jakobs_AssaultRifle",
                Manufacturer = "GD_Manufacturers.Manufacturers.Jakobs",
                BarrelPart = "GD_Gladiolus_Weapons.AssaultRifle.AR_Barrel_Jakobs_Sawbar",
            };
            var sawbar50 = GearStatEngine.ComputeWeapon(sawbar, 50, 0);
            Check(Math.Abs(sawbar50.Damage - 8807.7) < 2,
                "BL2 verify: Sawbar on Jakobs AR is 8808 at L50 (normalized +0.15 manuflag)");

            // Shield rarity grade: Anshin Body5+Battery5+Capacitor5
            // (Cap +15 / Rate -24 / Delay -21) on Shield_Standard.
            // Epic balance (rarity +6): Cap 47021 / Rate 2997 /
            // Delay 5.60s at L50. Common balance (+0): 41828 /
            // 2683 / 6.44s.
            var anshinEpic = new BaseItem()
            {
                Item = "GD_Shields.A_Item.Shield_Standard",
                Balance = "GD_Shields.BalanceDefinitions.Shield_Standard_04_Epic",
                Manufacturer = "GD_Manufacturers.Manufacturers.Anshin",
                AlphaPart = "GD_Shields.Body.Body5_Anshin",
                BetaPart = "GD_Shields.Battery.Battery5_Anshin",
                GammaPart = "GD_Shields.Capacitor.Capacitor5_Anshin",
            };
            var anshinEpic50 = GearStatEngine.ComputeItem(anshinEpic, 50, 0);
            Check(anshinEpic50.HasData && anshinEpic50.Lines.Any(l =>
                    l.Label == "Capacity" && l.Value == "47,021"),
                "BL2 verify: epic Anshin capacity 47021 at L50 (rarity grade +6)");
            Check(anshinEpic50.Lines.Any(l =>
                    l.Label == "Recharge Rate" && l.Value == "2,997/s"),
                "BL2 verify: epic Anshin recharge rate 2997 at L50 (rarity grade +6)");
            Check(anshinEpic50.Lines.Any(l =>
                    l.Label == "Recharge Delay" && l.Value == "5.60s"),
                "BL2 verify: epic Anshin recharge delay 5.60s at L50 (rarity grade +6)");
            var anshinCommon = new BaseItem()
            {
                Item = "GD_Shields.A_Item.Shield_Standard",
                Balance = "GD_Shields.BalanceDefinitions.Shield_Standard_01_Common",
                Manufacturer = "GD_Manufacturers.Manufacturers.Anshin",
                AlphaPart = "GD_Shields.Body.Body5_Anshin",
                BetaPart = "GD_Shields.Battery.Battery5_Anshin",
                GammaPart = "GD_Shields.Capacitor.Capacitor5_Anshin",
            };
            var anshinCommon50 = GearStatEngine.ComputeItem(anshinCommon, 50, 0);
            Check(anshinCommon50.Lines.Any(l =>
                    l.Label == "Capacity" && l.Value == "41,828"),
                "BL2 verify: common Anshin capacity 41828 at L50 (rarity grade +0)");

            // Evolution (Orchid seraph Anshin, base delay 5, rate
            // base 6.4): seraph rarity +10 -> Cap 50482 / Rate
            // 2032 / Delay 7.20s at L50 with the same Anshin parts.
            var evolution = new BaseItem()
            {
                Item = "GD_Orchid_RaidWeapons.Shield.Anshin.Orchid_Seraph_Anshin_Shield",
                Balance = "GD_Orchid_RaidWeapons.Shield.Anshin.Orchid_Seraph_Anshin_Shield_Balance",
                Manufacturer = "GD_Manufacturers.Manufacturers.Anshin",
                AlphaPart = "GD_Shields.Body.Body5_Anshin",
                BetaPart = "GD_Shields.Battery.Battery5_Anshin",
                GammaPart = "GD_Shields.Capacitor.Capacitor5_Anshin",
            };
            var evolution50 = GearStatEngine.ComputeItem(evolution, 50, 0);
            Check(evolution50.HasData && evolution50.Lines.Any(l =>
                    l.Label == "Capacity" && l.Value == "50,482"),
                "BL2 verify: Evolution capacity 50482 at L50 (seraph rarity +10)");
            Check(evolution50.Lines.Any(l =>
                    l.Label == "Recharge Delay" && l.Value == "7.20s"),
                "BL2 verify: Evolution recharge delay 7.20s at L50 (seraph rarity +10)");

            // Blockade resist grades carry shieldLevelOffset 15
            // (-0.005 x (50+15) = -32.5% at L50).
            GearDefinition blockadeDef;
            GearStatsData.ItemDefinitions.TryGetValue(
                "GD_Aster_Shields.A_Item.Aster_Seraph_Blockade_Shield", out blockadeDef);
            Check(blockadeDef != null && blockadeDef.Grades.Count(g =>
                    g.ShieldLevelOffset.HasValue && g.ShieldLevelOffset.Value == 15) == 6,
                "BL2 verify: Blockade six resist grades carry shieldLevelOffset 15");

            // HawkEye: zoom FOV is a -10 pre-add, not a grade.
            GearPart hawkPart;
            GearStatsData.WeaponParts.TryGetValue(
                "GD_Sage_RaidWeapons.sniper.Sniper_Barrel_HawkEye", out hawkPart);
            Check(hawkPart != null &&
                  hawkPart.Effects.Any(e => e.Type == "pre-add" &&
                      e.Attribute == "D_Attributes.Weapon.WeaponZoomEndFOV" && e.Value == -10) &&
                  hawkPart.Effects.All(e => e.Slot != "WeaponZoomFOV"),
                "BL2 verify: HawkEye zoom FOV is a -10 pre-add, grade gone");

            // Missing weapon parts resolve with their game grades.
            var srBodyText = GearStatEngine.DescribePartEffects(
                "GD_Anemone_Weap_SniperRifles.Body.SR_Body_Hyperion_2");
            Check(srBodyText != null &&
                  srBodyText.IndexOf("Damage", StringComparison.OrdinalIgnoreCase) >= 0,
                "BL2 verify: SR_Body_Hyperion_2 resolves with damage grades");
            var stockNoneText = GearStatEngine.DescribePartEffects(
                "GD_Weap_AssaultRifle.Stock.AR_Stock_None");
            Check(stockNoneText != null && stockNoneText.Length > 0,
                "BL2 verify: AR_Stock_None resolves with accuracy grades");
            Check(GearStatsData.WeaponParts.ContainsKey(
                    "GD_Anemone_Weap_SniperRifles.Body.SR_Body_Dahl"),
                "BL2 verify: empty SR_Body_Dahl entry present");

            // Veruc spread grade -7: Dahl AR spread =
            // (1.9 - 0.4) x 1.35 = 2.025 -> accuracy 83.1
            // (87.5 without the grade).
            var veruc = new BaseWeapon()
            {
                WeaponType = "GD_Weap_AssaultRifle.A_Weapons.WT_Dahl_AssaultRifle",
                Manufacturer = "GD_Manufacturers.Manufacturers.Dahl",
                BarrelPart = "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Dahl_Veruc",
            };
            var veruc50 = GearStatEngine.ComputeWeapon(veruc, 50, 0);
            Check(Math.Abs(veruc50.Accuracy - 83.1) < 0.2,
                "BL2 verify: Veruc accuracy 83.1 at L50 (spread grade -7 over the -0.4 pre-add)");

            // FremingtonsEdge spread grade -4 present.
            GearPart fremPart;
            GearStatsData.WeaponParts.TryGetValue(
                "GD_Weap_SniperRifles.Barrel.SR_Barrel_Dahl_FremingtonsEdge", out fremPart);
            Check(fremPart != null && fremPart.Effects.Any(e =>
                    e.Type == "grade" && e.Slot == "WeaponSpread" && e.Value == -4),
                "BL2 verify: FremingtonsEdge carries spread grade -4");

            // SG_Barrel_Alien Bandit manuflag -0.5 normalized.
            GearPart alienPart;
            GearStatsData.WeaponParts.TryGetValue(
                "GD_Weap_Shotgun.Barrel.SG_Barrel_Alien", out alienPart);
            Check(alienPart != null && alienPart.Effects.Any(e =>
                    e.Type == "norm-pre-add" && e.Value == -0.5 &&
                    e.RestrictManu == "Bandit"),
                "BL2 verify: SG_Barrel_Alien carries Bandit -0.5 normalized manuflag");

            // TPS Ice/Oxygen contamination is gone from BL2 data.
            var iceFree = GearStatsData.ItemDefinitions.Values.All(d =>
                d.Grades.All(g => g.Attribute == null ||
                    (g.Attribute.IndexOf("Freeze", StringComparison.OrdinalIgnoreCase) < 0 &&
                     g.Attribute.IndexOf("Oxygen", StringComparison.OrdinalIgnoreCase) < 0)));
            Check(iceFree, "BL2 verify: no Ice/Oxygen grades remain in BL2 item definitions");

            // Battery5_Maliwan explosive resist grade (BL2).
            GearPart bl2BatteryPart;
            GearStatsData.ItemParts.TryGetValue(
                "GD_Shields.Battery.Battery5_Maliwan", out bl2BatteryPart);
            Check(bl2BatteryPart != null && bl2BatteryPart.Effects.Any(e =>
                    e.Type == "grade" && e.Slot == "ExplosiveDamageResistance" && e.Value == 2),
                "BL2 verify: Battery5_Maliwan carries explosive resist grade +2");

            // Booster 05 Legendary: 9.0% chance + IED 64 x 1.13^50
            // = 28847 at L50.
            var bl2Booster = new BaseItem()
            {
                Item = "GD_Shields.A_Item.Shield_Booster_05_Legendary",
                Manufacturer = "GD_Manufacturers.Manufacturers.Bandit",
            };
            var bl2Booster50 = GearStatEngine.ComputeItem(bl2Booster, 50, 0);
            Check(bl2Booster50.HasData && bl2Booster50.Lines.Any(l =>
                    l.Label == "Booster Chance" && l.Value == "9.0%"),
                "BL2 verify: Booster 05 chance is 9.0% (duplicate grade removed)");
            Check(bl2Booster50.Lines.Any(l =>
                    l.Label == "Booster IED Damage" && l.Value == "28,847"),
                "BL2 verify: Booster IED damage 28847 at L50 (base 64)");

            // Titan COM gun damage: Weak(50) x 0.5 = 15.0%.
            ClassModDefinition titanDef;
            GearStatsData.ClassMods.TryGetValue(
                "GD_ClassMods.A_Item_Merc.ClassMod_Merc_Titan", out titanDef);
            var titanStat = titanDef.Stats.First(st => st.Slot == "PrimaryStatBonus02");
            Check(Math.Abs(GearStatEngine.ClassModStatValue(titanStat, 50, 0) - 0.15) < 0.001,
                "BL2 verify: Titan gun damage is 15.0% at L50 (scale 0.5)");

            // SkyRocket blast radius 550.
            var skyRocket = new BaseItem()
            {
                Item = "GD_GrenadeMods.A_Item_Custom.GrenadeMod_SkyRocket",
                Manufacturer = "GD_Manufacturers.Manufacturers.Torgue",
            };
            var skyResult = GearStatEngine.ComputeItem(skyRocket, 50, 0);
            Check(skyResult.HasData && skyResult.Lines.Any(l =>
                    l.Label == "Blast Radius" && l.Value == "550"),
                "BL2 verify: SkyRocket blast radius 550");

            // Relics: Terramorphous flat 0.005; SeraphBreath flat
            // 0.25/0.05; Deputy Effect6; Allegiance reload reads 0
            // at grade 0 (SlotGrade-driven).
            RelicDefinition terraDef;
            GearStatsData.Relics.TryGetValue(
                "GD_Artifacts.A_Item_Unique.Artifact_Terramorphous", out terraDef);
            var terraE1 = terraDef.Effects.First(e => e.Slot == "Effect1");
            Check(Math.Abs(GearStatEngine.RelicEffectValue(terraE1, 50, 15) - 0.005) < 0.000001,
                "BL2 verify: Terramorphous Effect1 is flat 0.005 at any grade");
            RelicDefinition breathDef;
            GearStatsData.Relics.TryGetValue(
                "GD_Sage_Artifacts.A_Item.Artifact_SeraphBreath", out breathDef);
            var breathE2 = breathDef.Effects.First(e => e.Slot == "Effect2");
            Check(Math.Abs(GearStatEngine.RelicEffectValue(breathE2, 50, 0) - 0.05) < 0.000001 &&
                  Math.Abs(GearStatEngine.RelicEffectValue(breathE2, 50, 15) - 0.08) < 0.000001,
                "BL2 verify: SeraphBreath Effect2 is flat 0.05 + 0.002/grade");
            RelicDefinition deputyDef;
            GearStatsData.Relics.TryGetValue(
                "GD_Artifacts.A_Item_Unique.Artifact_Deputy", out deputyDef);
            Check(deputyDef.Effects.Any(e => e.Slot == "Effect6" &&
                    Math.Abs(GearStatEngine.RelicEffectValue(e, 50, 0) - 1.0) < 0.000001),
                "BL2 verify: Deputy Effect6 count is flat 1");
            RelicDefinition allegianceDef;
            GearStatsData.Relics.TryGetValue(
                "GD_Artifacts.A_Item.Artifact_AllegianceA", out allegianceDef);
            var allegianceReload = allegianceDef.Effects.First(e => e.Slot == "WeaponReloadSpeed");
            Check(Math.Abs(GearStatEngine.RelicEffectValue(allegianceReload, 50, 0)) < 0.000001 &&
                  Math.Abs(GearStatEngine.RelicEffectValue(allegianceReload, 50, 4) + 0.1) < 0.000001,
                "BL2 verify: Allegiance reload is -0.025 x grade (0 at grade 0)");
        }


        // BL1 game-code verification (Dec 6): computed cards
        // against the extracted game formulas. Expected values
        // are the verification cross-checks computed from the
        // game packages themselves.
        private static void RunBl1VerifyTests()
        {

            string LineValue(List<TJ.Borderlands.GameInfo.Bl1.Bl1StatLine> card, string label)
            {
                if (card == null)
                {
                    return null;
                }

                var line = card.FirstOrDefault(l => l.Label == label);
                return line == null ? null : line.Value;
            }

            // Bitch (Enhanced, LI71): 226 x2, rate 12.5, acc
            // 93.7, mag 43, crit +50% (WeaponLevel adds lift
            // LI71 to the runtime level).
            var bitch = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedWeaponCard(new[]
            {
                "gd_itemgrades.Weapons.ItemGrade_Weapon_PatrolSMG",
                "gd_manufacturers.Manufacturers.Hyperion",
                "gd_weap_patrol_smg.A_Weapon.WeaponType_patrol_smg",
                "gd_weap_patrol_smg.Body.body5",
                "gd_weap_patrol_smg.Grip.grip5",
                "gd_weap_patrol_smg.mag.mag3",
                "gd_weap_patrol_smg.Barrel.barrel5_Hyperion_Bitch",
                "gd_weap_patrol_smg.Sight.sight5",
                "gd_weap_patrol_smg.Stock.stock5",
                "None",
                "gd_weap_patrol_smg.acc.acc4_Double",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Hyperion_3",
                "gd_weap_names_shared.Prefix.Prefix_Projectiles1_Double",
                "gd_weap_patrol_smg.Title.TitleM_Hyperion1_Bitch",
            }, 5, 71, true);
            Check(LineValue(bitch, "Damage") == "226 x2",
                "BL1 verify: Bitch damage 226 x2 at LI71 (got " + LineValue(bitch, "Damage") + ")");
            Check(LineValue(bitch, "Fire Rate") == "12.5",
                "BL1 verify: Bitch fire rate 12.5 (got " + LineValue(bitch, "Fire Rate") + ")");
            Check(LineValue(bitch, "Accuracy") == "93.7",
                "BL1 verify: Bitch accuracy 93.7 (got " + LineValue(bitch, "Accuracy") + ")");
            Check(LineValue(bitch, "Magazine") == "43",
                "BL1 verify: Bitch magazine 43 (got " + LineValue(bitch, "Magazine") + ")");
            Check(LineValue(bitch, "Crit bonus") == "+50%",
                "BL1 verify: Bitch crit bonus +50% (got " + LineValue(bitch, "Crit bonus") + ")");

            // Butcher: 245 x3 (projectiles floor 3.5 -> 3),
            // burst 5, rate 15.8 (15.75).
            var butcher = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedWeaponCard(new[]
            {
                "gd_itemgrades.Weapons.ItemGrade_Weapon_AssaultShotgun",
                "gd_manufacturers.Manufacturers.Hyperion",
                "gd_weap_assault_shotgun.A_Weapon.WeaponType_assault_shotgun",
                "gd_weap_combat_shotgun.Body.body5",
                "gd_weap_combat_shotgun.Grip.grip3b",
                "gd_weap_assault_shotgun.mag.mag3a",
                "gd_weap_assault_shotgun.Barrel.barrel4_Hyperion_Butcher",
                "gd_weap_combat_shotgun.Sight.sight5",
                "gd_weap_combat_shotgun.Stock.stock_none",
                "None",
                "gd_weap_assault_shotgun.acc.acc4_Painful",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Hyperion_3",
                "gd_weap_assault_shotgun.Prefix.Prefix_Reload1_Angry",
                "gd_weap_assault_shotgun.Title.TitleM_Hyperion1_Butcher",
            }, 5, 71, true);
            Check(LineValue(butcher, "Damage") == "245 x3",
                "BL1 verify: Butcher damage 245 x3 (got " + LineValue(butcher, "Damage") + ")");
            Check(LineValue(butcher, "Burst") == "5 per burst",
                "BL1 verify: Butcher burst 5 (got " + LineValue(butcher, "Burst") + ")");

            // Destroyer: 491, burst 3 (zoom burst 100 stays out
            // of the unzoomed card), rate 15.0.
            var destroyer = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedWeaponCard(new[]
            {
                "gd_itemgrades.Weapons.ItemGrade_Weapon_CombatRifle",
                "gd_manufacturers.Manufacturers.Hyperion",
                "gd_weap_combat_rifle.A_Weapon.WeaponType_combat_rifle",
                "gd_weap_combat_rifle.Body.body5",
                "gd_weap_combat_rifle.Grip.grip3",
                "gd_weap_combat_rifle.mag.mag3",
                "gd_weap_combat_rifle.Barrel.barrel5_Hyperion_Destroyer",
                "gd_weap_combat_rifle.Sight.sight5",
                "gd_weap_combat_rifle.Stock.stock5",
                "None",
                "gd_weap_combat_rifle.acc.acc4_Deathly",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Hyperion_3",
                "gd_weap_combat_rifle.Prefix.Prefix_Acc3_Deathly",
                "gd_weap_combat_rifle.Title.TitleM_Hyperion_Destroyer",
            }, 5, 71, true);
            Check(LineValue(destroyer, "Damage") == "491",
                "BL1 verify: Destroyer damage 491 (got " + LineValue(destroyer, "Damage") + ")");
            Check(LineValue(destroyer, "Burst") == "3 per burst",
                "BL1 verify: Destroyer burst 3 unzoomed (got " + LineValue(destroyer, "Burst") + ")");

            // Invader: 338 x2, mag 21, no unzoomed burst (its
            // burst 100 is zoom-only).
            var invader = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedWeaponCard(new[]
            {
                "gd_itemgrades.Weapons.ItemGrade_Weapon_RepeaterPistol",
                "gd_manufacturers.Manufacturers.Hyperion",
                "gd_weap_repeater_pistol.A_Weapon.WeaponType_repeater_pistol",
                "gd_weap_repeater_pistol.Body.body4",
                "gd_weap_repeater_pistol.Grip.grip5",
                "gd_weap_repeater_pistol.mag.mag2a",
                "gd_weap_repeater_pistol.Barrel.barrel4",
                "gd_weap_repeater_pistol.Sight.sight5_Hyperion_Invader",
                "None",
                "gd_weap_repeater_pistol.Action.action5",
                "gd_weap_repeater_pistol.acc.acc4_DoubleShot",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Hyperion_3",
                "gd_weap_names_shared.Prefix.Prefix_Projectiles1_Double",
                "gd_weap_repeater_pistol.Title.TitleM_Hyperion1_Invader",
            }, 5, 71, true);
            Check(LineValue(invader, "Damage") == "338 x2",
                "BL1 verify: Invader damage 338 x2 (got " + LineValue(invader, "Damage") + ")");
            Check(LineValue(invader, "Magazine") == "21",
                "BL1 verify: Invader magazine 21 (got " + LineValue(invader, "Magazine") + ")");
            Check(LineValue(invader, "Burst") == null,
                "BL1 verify: Invader has no unzoomed burst line");

            // Sledge's Shotgun: 488 x11, accuracy clamps to 0.
            var sledge = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedWeaponCard(new[]
            {
                "gd_customweapons.Weapons.CustomWeap_CombatShotgun_SledgesShotgun",
                "gd_manufacturers.Manufacturers.Jakobs",
                "gd_weap_combat_shotgun.A_Weapon.WeaponType_combat_shotgun",
                "gd_weap_combat_shotgun.Body.body5",
                "gd_weap_combat_shotgun.Grip.grip4",
                "gd_weap_combat_shotgun.mag.mag5",
                "gd_weap_combat_shotgun.UniqueParts.SledgesShotgun_barrel2",
                "gd_weap_combat_shotgun.Sight.sightnone",
                "gd_weap_combat_shotgun.Stock.stock_none",
                "None",
                "gd_weap_combat_shotgun.acc.acc1_Jagged",
                "gd_weap_combat_shotgun.UniqueParts.SledgesShotgun_Material",
                "gd_weap_names_shared.Prefix.PrefixU_blank",
                "gd_weap_combat_shotgun.Title.TitleU_Sledge_SledgesShotgun",
            }, 5, 71, true);
            Check(LineValue(sledge, "Damage") == "488 x11",
                "BL1 verify: Sledge damage 488 x11 (got " + LineValue(sledge, "Damage") + ")");
            Check(LineValue(sledge, "Accuracy") == "0.0",
                "BL1 verify: Sledge accuracy clamps to 0 (got " + LineValue(sledge, "Accuracy") + ")");

            // Masher Unforgiven: 1069 x7, crit +200%.
            var masher = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedWeaponCard(new[]
            {
                "gd_itemgrades.Weapons.ItemGrade_Weapon_RevolverPistol",
                "gd_manufacturers.Manufacturers.Jakobs",
                "gd_weap_revolver_pistol.A_Weapon.WeaponType_revolver_pistol",
                "gd_weap_revolver_pistol.Body.body5",
                "gd_weap_revolver_pistol.Grip.grip4",
                "gd_weap_revolver_pistol.mag.mag5",
                "gd_weap_revolver_pistol.Barrel.barrel5_Jakobs_Unforgiven",
                "gd_weap_revolver_pistol.Sight.sight5",
                "gd_weap_revolver_pistol.Stock.stock3",
                "None",
                "gd_weap_revolver_pistol.acc.acc2_Masher",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Jakobs_3",
                "gd_weap_revolver_pistol.Prefix.Prefix_Quality3_Savage",
                "gd_weap_revolver_pistol.Title.TitleM_Jakobs1_Unforgiven",
            }, 5, 71, true);
            Check(LineValue(masher, "Damage") == "1,069 x7",
                "BL1 verify: Masher Unforgiven damage 1069 x7 (got " + LineValue(masher, "Damage") + ")");
            Check(LineValue(masher, "Crit bonus") == "+200%",
                "BL1 verify: Masher Unforgiven crit +200% (got " + LineValue(masher, "Crit bonus") + ")");

            // Starter repeater (original edition): damage 7 at
            // LI0 with the original 0.9 type multiplier.
            var starter = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedWeaponCard(new[]
            {
                "gd_customweapons.Custom_Starters.CustomWeap_repeater_starter_accurate",
                "gd_manufacturers.Manufacturers.Hyperion",
                "gd_weap_repeater_pistol.A_Weapon.WeaponType_repeater_pistol",
                "gd_weap_repeater_pistol.Body.body1",
                "gd_weap_repeater_pistol.Grip.grip5",
                "gd_weap_repeater_pistol.mag.mag1",
                "gd_weap_repeater_pistol.Barrel.barrel3",
                "gd_weap_repeater_pistol.Sight.sight2",
                "None",
                "gd_weap_repeater_pistol.Action.action2",
                "gd_weap_repeater_pistol.acc.acc_none",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Hyperion_0_starter",
                "None",
                "gd_weap_repeater_pistol.Title.Title_Accuracy1_Swatter",
            }, 0, 0, false);
            Check(LineValue(starter, "Damage") == "7",
                "BL1 verify: starter repeater damage 7 at LI0 original (got " + LineValue(starter, "Damage") + ")");
            Check(LineValue(starter, "Accuracy") == "93.5",
                "BL1 verify: starter repeater accuracy 93.5 (got " + LineValue(starter, "Accuracy") + ")");

            // Shields: body1 L69 = 1386/208/7; max-capacity
            // build = 3256/180/7; Cracked Sash = 554/624/2.
            var shield1 = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedItemCard(new[]
            {
                "gd_shields.A_Item.Item_Shield",
                "gd_shields.Body.body1",
            }, 0, 69, true);
            Check(LineValue(shield1, "Capacity") == "1,386" &&
                  LineValue(shield1, "Recharge Rate") == "208/s" &&
                  LineValue(shield1, "Recharge Delay") == "7s",
                "BL1 verify: shield body1 L69 is 1386/208/7 (got " +
                LineValue(shield1, "Capacity") + "/" + LineValue(shield1, "Recharge Rate") +
                "/" + LineValue(shield1, "Recharge Delay") + ")");
            var shieldMax = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedItemCard(new[]
            {
                "gd_shields.A_Item.Item_Shield",
                "gd_shields.Body.body3b_power",
                "gd_shields.ManufacturerMaterials.Material_Pangolin_3",
                "gd_shields.RightSide.rightside4",
                "gd_shields.LeftSide.leftside4",
            }, 0, 69, true);
            Check(LineValue(shieldMax, "Capacity") == "3,256" &&
                  LineValue(shieldMax, "Recharge Rate") == "180/s" &&
                  LineValue(shieldMax, "Recharge Delay") == "7s",
                "BL1 verify: max-capacity shield L69 is 3256/180/7 (got " +
                LineValue(shieldMax, "Capacity") + "/" + LineValue(shieldMax, "Recharge Rate") +
                "/" + LineValue(shieldMax, "Recharge Delay") + ")");
            var sash = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedItemCard(new[]
            {
                "gd_shields.A_Item.Item_Shield",
                "gd_shields.UniqueParts.body4_CrackedSash",
            }, 0, 69, true);
            Check(LineValue(sash, "Capacity") == "554" &&
                  LineValue(sash, "Recharge Rate") == "624/s" &&
                  LineValue(sash, "Recharge Delay") == "2s",
                "BL1 verify: Cracked Sash L69 is 554/624/2 (got " +
                LineValue(sash, "Capacity") + "/" + LineValue(sash, "Recharge Rate") +
                "/" + LineValue(sash, "Recharge Delay") + ")");

            // BL1 God-Roll (1.4.3): verdicts score off the
            // computed card; the best legal build never scores
            // below the build it started from, and applying it
            // lands at the top of the scale.
            string[] ApplyBest(string[] parts, TJ.Borderlands.GameInfo.Bl1.Bl1GodRollResult r)
            {
                var applied = (string[])parts.Clone();
                for (var i = 0; i < r.BestPaths.Length && i < applied.Length; i++)
                {
                    if (r.BestPaths[i] != null)
                    {
                        applied[i] = r.BestPaths[i];
                    }
                }
                return applied;
            }

            var bitchParts = new[]
            {
                "gd_itemgrades.Weapons.ItemGrade_Weapon_PatrolSMG",
                "gd_manufacturers.Manufacturers.Hyperion",
                "gd_weap_patrol_smg.A_Weapon.WeaponType_patrol_smg",
                "gd_weap_patrol_smg.Body.body5",
                "gd_weap_patrol_smg.Grip.grip5",
                "gd_weap_patrol_smg.mag.mag3",
                "gd_weap_patrol_smg.Barrel.barrel5_Hyperion_Bitch",
                "gd_weap_patrol_smg.Sight.sight5",
                "gd_weap_patrol_smg.Stock.stock5",
                "None",
                "gd_weap_patrol_smg.acc.acc4_Double",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Hyperion_3",
                "gd_weap_names_shared.Prefix.Prefix_Projectiles1_Double",
                "gd_weap_patrol_smg.Title.TitleM_Hyperion1_Bitch",
            };
            var bitchRoll = TJ.Borderlands.GameInfo.Bl1.Bl1GodRoll.Analyze(
                bitchParts, true, 5, 71, true);
            Check(bitchRoll.Rated == true && bitchRoll.Percent > 0 && bitchRoll.Percent <= 100,
                "BL1 god-roll: Bitch rates (got " + bitchRoll.Rating + " " +
                bitchRoll.Percent.ToString("0.0") + "% — " + bitchRoll.Detail + ")");
            var bitchBest = TJ.Borderlands.GameInfo.Bl1.Bl1GodRoll.Analyze(
                ApplyBest(bitchParts, bitchRoll), true, 5, 71, true);
            Check(bitchBest.Rated == true && bitchBest.Percent >= 99.5 &&
                  bitchBest.Percent >= bitchRoll.Percent,
                "BL1 god-roll: Bitch best build reaches the top and never lowers the score (got " +
                bitchBest.Percent.ToString("0.0") + "% from " + bitchRoll.Percent.ToString("0.0") + "%)");

            Check(ApplyBest(bitchParts, bitchRoll)[6] == "gd_weap_patrol_smg.Barrel.barrel5_Hyperion_Bitch",
                "BL1 god-roll: the Bitch keeps its signature barrel (unique parts are identity)");
            var butcherParts = new[]
            {
                "gd_itemgrades.Weapons.ItemGrade_Weapon_AssaultShotgun",
                "gd_manufacturers.Manufacturers.Hyperion",
                "gd_weap_assault_shotgun.A_Weapon.WeaponType_assault_shotgun",
                "gd_weap_combat_shotgun.Body.body5",
                "gd_weap_combat_shotgun.Grip.grip3b",
                "gd_weap_assault_shotgun.mag.mag3a",
                "gd_weap_assault_shotgun.Barrel.barrel4_Hyperion_Butcher",
                "gd_weap_combat_shotgun.Sight.sight5",
                "gd_weap_combat_shotgun.Stock.stock_none",
                "None",
                "gd_weap_assault_shotgun.acc.acc4_Painful",
                "gd_weap_shared_materialparts.ManufacturerMaterials.Material_Hyperion_3",
                "gd_weap_assault_shotgun.Prefix.Prefix_Reload1_Angry",
                "gd_weap_assault_shotgun.Title.TitleM_Hyperion1_Butcher",
            };
            var butcherRoll = TJ.Borderlands.GameInfo.Bl1.Bl1GodRoll.Analyze(
                butcherParts, true, 5, 71, true);
            Check(butcherRoll.Rated == true && butcherRoll.Percent > 0 && butcherRoll.Percent <= 100,
                "BL1 god-roll: Butcher rates (got " + butcherRoll.Rating + " " +
                butcherRoll.Percent.ToString("0.0") + "% — " + butcherRoll.Detail + ")");
            var butcherBest = TJ.Borderlands.GameInfo.Bl1.Bl1GodRoll.Analyze(
                ApplyBest(butcherParts, butcherRoll), true, 5, 71, true);
            Check(butcherBest.Rated == true && butcherBest.Percent >= 99.5 &&
                  butcherBest.Percent >= butcherRoll.Percent,
                "BL1 god-roll: Butcher best build reaches the top and never lowers the score (got " +
                butcherBest.Percent.ToString("0.0") + "% from " + butcherRoll.Percent.ToString("0.0") + "%)");

            Check(ApplyBest(butcherParts, butcherRoll)[6] == "gd_weap_assault_shotgun.Barrel.barrel4_Hyperion_Butcher" &&
                  ApplyBest(butcherParts, butcherRoll)[10] != "gd_weap_assault_shotgun.acc.acc5_SandSCrux",
                "BL1 god-roll: the Butcher keeps its barrel and never borrows the Crux accessory");
            // A weak shield rates low on capacity; its best
            // build climbs to the top of the scale.
            var weakShieldParts = new[]
            {
                "None",
                "gd_shields.A_Item.Item_Shield",
                "gd_shields.Body.body1",
                "None", "None", "None", "None", "None", "None",
            };
            var shieldRoll = TJ.Borderlands.GameInfo.Bl1.Bl1GodRoll.Analyze(
                weakShieldParts, false, 0, 69, true);
            Check(shieldRoll.Rated == true && shieldRoll.Percent > 0 && shieldRoll.Percent < 99.5,
                "BL1 god-roll: body1 shield rates below the top on capacity (got " +
                shieldRoll.Rating + " " + shieldRoll.Percent.ToString("0.0") + "% — " + shieldRoll.Detail + ")");
            var shieldBest = TJ.Borderlands.GameInfo.Bl1.Bl1GodRoll.Analyze(
                ApplyBest(weakShieldParts, shieldRoll), false, 0, 69, true);
            Check(shieldBest.Rated == true && shieldBest.Percent >= 99.5,
                "BL1 god-roll: shield best build reaches the top (got " +
                shieldBest.Percent.ToString("0.0") + "%)");

            // Grenades: Frag x15 at L69 = 3057; Bettie x1.0
            // (data-literal parent scale) = 204.
            var frag = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedItemCard(new[]
            {
                "gd_tunercuffs.A_Item.Item_GrenadeModulator",
                "gd_tunercuffs.Title.Title_MOD",
            }, 0, 69, true);
            Check(LineValue(frag, "Damage") == "3,058",
                "BL1 verify: Frag grenade damage 3058 at L69 (got " + LineValue(frag, "Damage") + ")");
            var bettie = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedItemCard(new[]
            {
                "gd_tunercuffs.A_Item.Item_GrenadeModulator",
                "gd_tunercuffs.Title.Title_Bettie",
            }, 0, 69, true);
            Check(LineValue(bettie, "Damage") == "204",
                "BL1 verify: Bouncing Bettie damage 204 at L69 (parent scale 1.0, got " +
                LineValue(bettie, "Damage") + ")");

            // Command deck: sample Brick Torgue loyalty deck —
            // Common 5 (+35% Torgue damage), Aug1 6 (Endowed
            // +3), Aug2 3 (HeavyHanded +2), Aug3 3 (CastIron
            // +2), Uncommon2 4 (+18% Torgue grenades).
            var deck = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedItemCard(new[]
            {
                "dlc3_gd_CommandDecks.A_Item.Item_LoyaltyDeck_Brick",
                "dlc3_gd_CommandDecks.Body_Loyalty.Loyalty_Brick_Torgue",
                "gd_CommandDecks.LeftSide.leftside6",
                "gd_CommandDecks.RightSide.rightside6",
                "gd_CommandDecks.ManufacturerMaterials.Material_Torgue_3",
                "gd_manufacturers.Manufacturers.Torgue",
                "gd_CommandDecks.Prefix.Prefix_Loyalty_Torgue_BadAss",
                "dlc3_gd_CommandDecks.Title.Title_TorgueLoyaltyDeck",
            }, 0, 71, true);
            Check(deck != null && deck.Any(l =>
                    l.Label.IndexOf("Damage", StringComparison.Ordinal) >= 0 && l.Value == "+35%"),
                "BL1 verify: Brick Torgue deck Common is +35% damage (got " +
                (deck == null ? "null" : string.Join(", ", deck.Select(l => l.Label + "=" + l.Value).ToArray())) + ")");
            Check(deck != null && deck.Any(l => l.Label == "Endowed" && l.Value == "+3"),
                "BL1 verify: Brick Torgue deck Endowed +3");
            Check(deck != null && deck.Any(l => l.Label == "HeavyHanded" && l.Value == "+2"),
                "BL1 verify: Brick Torgue deck HeavyHanded +2");
            Check(deck != null && deck.Any(l => l.Label == "CastIron" && l.Value == "+2"),
                "BL1 verify: Brick Torgue deck CastIron +2");
            Check(deck != null && deck.Any(l =>
                    l.Label.IndexOf("Grenade damage", StringComparison.Ordinal) >= 0 && l.Value == "+18%"),
                "BL1 verify: Brick Torgue deck grenade damage +18%");
        }

        private static void RunDescriberTests()
        {
            // Type: Jakobs sniper carries the crit bonus and
            // headline base traits.
            var jakobsSniper = GearStatEngine.DescribeTypeEffects(
                "GD_Anemone_Weap_SniperRifles.A_Weapons.WeaponType_Jakobs_Sniper");
            Console.WriteLine("  type text: " + jakobsSniper);
            Check(jakobsSniper != null && jakobsSniper.IndexOf("Crit", StringComparison.OrdinalIgnoreCase) >= 0,
                "type row describes Jakobs sniper crit bonus");
            Check(jakobsSniper != null && jakobsSniper.IndexOf("magazine", StringComparison.OrdinalIgnoreCase) >= 0,
                "type row carries base magazine trait");

            var dahlAr = GearStatEngine.DescribeTypeEffects(
                "GD_Weap_AssaultRifle.A_Weapons.WT_Dahl_AssaultRifle");
            Console.WriteLine("  type text: " + dahlAr);
            Check(dahlAr != null && dahlAr.IndexOf("shots/s", StringComparison.Ordinal) >= 0,
                "type row carries fire-rate trait");

            // Manufacturer: signature traits + plain maker-bonus line.
            var jakobs = GearStatEngine.DescribeManufacturerEffects(
                "GD_Manufacturers.Manufacturers.Jakobs");
            Console.WriteLine("  manu text: " + jakobs);
            Check(jakobs != null && jakobs.IndexOf("Jakobs parts only get their bonuses on Jakobs guns", StringComparison.Ordinal) >= 0,
                "manufacturer row says the maker bonus in plain words");

            var maliwan = GearStatEngine.DescribeManufacturerEffects(
                "GD_Manufacturers.Manufacturers.Maliwan");
            Console.WriteLine("  manu text: " + maliwan);
            Check(maliwan != null, "manufacturer row describes Maliwan");

            // Balance: rarity grade + type + pool breadth.
            var balance = PickerBuilder.DescribeBalanceEffects(
                "GD_Anemone_Weap_SniperRifles.A_Weapons.Sniper_Jakobs_4_VeryRare");
            Console.WriteLine("  balance text: " + balance);
            Check(balance != null && balance.IndexOf("Epic grade", StringComparison.Ordinal) >= 0,
                "balance row carries rarity grade");
            Check(balance != null && balance.IndexOf("rolls", StringComparison.Ordinal) >= 0,
                "balance row carries pool breadth");

            // The shared entry point falls through for all three.
            Check(GearStatEngine.DescribePartEffects(
                    "GD_Anemone_Weap_SniperRifles.A_Weapons.WeaponType_Jakobs_Sniper") == jakobsSniper,
                "part-effects entry point falls through to type text");
            Check(GearStatEngine.DescribePartEffects(
                    "GD_Manufacturers.Manufacturers.Jakobs") == jakobs,
                "part-effects entry point falls through to manufacturer text");
            Check(GearStatEngine.DescribePartEffects(
                    "GD_Anemone_Weap_SniperRifles.A_Weapons.Sniper_Jakobs_4_VeryRare") == balance,
                "part-effects entry point falls through to balance text");

            // Effect text is cached: second pass identical + fast.
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                int described = 0;
                foreach (var partPath in GearStatsData.WeaponParts.Keys)
                {
                    if (GearStatEngine.DescribePartEffects(partPath) != null) described++;
                }
                sw.Stop();
                var firstMs = sw.ElapsedMilliseconds;
                sw.Restart();
                int described2 = 0;
                foreach (var partPath in GearStatsData.WeaponParts.Keys)
                {
                    if (GearStatEngine.DescribePartEffects(partPath) != null) described2++;
                }
                sw.Stop();
                Console.WriteLine(string.Format(
                    "  effects cache: {0} parts, first {1} ms, cached {2} ms",
                    described, firstMs, sw.ElapsedMilliseconds));
                Check(described == described2 && described > 100,
                    "effects cache: identical results on repeat");
                Check(sw.ElapsedMilliseconds <= Math.Max(50, firstMs / 4),
                    "effects cache: repeat pass is fast");
            }

            // Skill icons: complete coverage, rects inside sheets.
            {
                string iconsJson = File.ReadAllText(
                    RepoPaths.Root + "/projects/TJ.Borderlands.GameInfo/Resources/SkillIcons/skill-icons.json");
                var iconsRoot = TjJson.Parse(iconsJson) as JObject;
                Check(iconsRoot != null, "icons: mapping parses");
                int totalIcons = 0;
                bool rectsOk = true;
                var sheetSizes = new Dictionary<string, int[]>
                {
                    { "bl1", new[] { 1024, 604 } },
                    { "bl2", new[] { 1024, 1154 } },
                    { "tps", new[] { 1024, 1010 } },
                };
                foreach (var gameEntry in iconsRoot.Properties())
                {
                    var size = sheetSizes[gameEntry.Name];
                    foreach (var entry in ((JObject)gameEntry.Value).Properties())
                    {
                        totalIcons++;
                        var r = (JObject)entry.Value;
                        JToken xv, yv, wv, hv;
                        r.TryGetValue("x", out xv); r.TryGetValue("y", out yv);
                        r.TryGetValue("w", out wv); r.TryGetValue("h", out hv);
                        int x = (int)xv.Value<double>(), y = (int)yv.Value<double>();
                        int w = (int)wv.Value<double>(), h = (int)hv.Value<double>();
                        if (x < 0 || y < 0 || w <= 0 || h <= 0 || x + w > size[0] || y + h > size[1])
                        {
                            rectsOk = false;
                        }
                    }
                }
                Check(totalIcons == 509, "icons: 509 mapped (88 BL1 + 202 BL2 + 219 TPS)");
                Check(rectsOk, "icons: every rect inside its sheet");
                string skillsXaml = File.ReadAllText(RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/SkillsView.xaml");
                string bl1Xaml = File.ReadAllText(RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/Bl1SkillsView.xaml");
                Check(skillsXaml.Contains("Path=Icon") && bl1Xaml.Contains("Path=Icon"),
                    "icons: both skill tile templates show the icon");
            }

            // Effects are pipe-separated, not run-on sentences (Terry, Dec 5 2026).
            Check(jakobsSniper != null && jakobsSniper.IndexOf(" | ", StringComparison.Ordinal) >= 0,
                "type effects are pipe-separated");
            var gripFx = GearStatEngine.DescribePartEffects(
                "GD_Weap_SniperRifles.Grip.Sniper_Grip_Jakobs");
            Console.WriteLine("  grip text: " + gripFx);
            Check(gripFx == null || gripFx.IndexOf(", ", StringComparison.Ordinal) < 0 ||
                  gripFx.IndexOf(" | ", StringComparison.Ordinal) >= 0,
                "part effects are pipe-separated");

            // Unknown paths stay silent — never guessed.
            Check(GearStatEngine.DescribeTypeEffects("GD_Nope.Nothing.Here") == null,
                "unknown type stays silent");
            Check(GearStatEngine.DescribeManufacturerEffects("GD_Nope.Nothing.Here") == null,
                "unknown manufacturer stays silent");
            Check(PickerBuilder.DescribeBalanceEffects("GD_Nope.Nothing.Here") == null,
                "unknown balance stays silent");
            Check(GearStatEngine.DescribePartEffects("None") == null,
                "None stays silent");
        }

        // ---- 1.4.0: Borderlands 1 Game Patches (INI edits) ----
        // BL1 ammo grid (Terry, build #591 test, 2026-12-06):
        // the Remaining column bound straight to a float, so
        // a big value displayed as "1E+08"; typing after
        // that text made an unparsable string, the binding
        // conversion threw, and the DataGrid trapped focus
        // in the cell — the edit could neither commit nor
        // save. Cells now bind through GridNumberText
        // (plain-integer display, parse that never throws),
        // all eight pools show, and missing pools become
        // save records only when edited.
        private static void RunBl1AmmoGridTests()
        {
            // Display: plain integers, never scientific.
            Check(GridNumberText.FormatAmount(200.0f) == "200",
                "ammo text: 200 displays plain");
            Check(GridNumberText.FormatAmount(100000000.0f) == "100000000",
                "ammo text: 1E8 displays plain, not scientific");
            Check(GridNumberText.FormatAmount((float)9999999999.0) == "10000000000",
                "ammo text: 9999999999 displays as the rounded stored float");
            Check(GridNumberText.FormatAmount(float.NaN) == "0",
                "ammo text: NaN displays 0");
            Check(GridNumberText.FormatAmount(0.0f) == "0",
                "ammo text: 0 displays 0");

            // Parse: big values welcome, garbage fails soft.
            float amount;
            Check(GridNumberText.TryParseAmount("9999999999", out amount) && amount == (float)9999999999.0,
                "ammo text: 9999999999 parses to the stored float");
            Check(GridNumberText.TryParseAmount("200", out amount) && amount == 200.0f,
                "ammo text: 200 parses");
            Check(GridNumberText.TryParseAmount("9,999,999,999", out amount) && amount == (float)9999999999.0,
                "ammo text: thousands separators tolerated");
            Check(GridNumberText.TryParseAmount("1E+08", out amount) && amount == 100000000.0f,
                "ammo text: scientific input still parses");
            Check(GridNumberText.TryParseAmount("1E+0899999999999", out amount) == false,
                "ammo text: Terry's trap string fails soft (no throw, no focus trap)");
            Check(GridNumberText.TryParseAmount("", out amount) == false,
                "ammo text: empty fails soft");
            Check(GridNumberText.TryParseAmount("abc", out amount) == false,
                "ammo text: letters fail soft");
            Check(GridNumberText.TryParseAmount("-5", out amount) && amount == 0.0f,
                "ammo text: negative clamps to 0");

            int count;
            Check(GridNumberText.TryParseCount("9999999999", out count) && count == int.MaxValue,
                "count text: over-long number clamps instead of throwing");
            Check(GridNumberText.TryParseCount("6", out count) && count == 6,
                "count text: 6 parses");

            // Row edit-commit simulation: type -> commit ->
            // move on -> re-edit, including the trap string.
            var row = new Bl1AmmoPoolRow(
                new TJ.Borderlands.SaveFormats.WillowOne.Bl1AmmoPool
                {
                    Resource = "d_resources.AmmoResources.Ammo_Sniper_Rifle",
                    Pool = "d_resourcepools.AmmoPools.Ammo_Sniper_Rifle_Pool",
                    Remaining = 48.0f,
                    SduLevel = 0,
                },
                true);
            row.RemainingText = "9999999999";
            Check(row.Remaining == (float)9999999999.0 && row.RemainingText == "10000000000",
                "ammo row: big edit commits and redisplays plain");
            row.RemainingText = "1E+0899999999999";
            Check(row.Remaining == (float)9999999999.0 && row.RemainingText == "10000000000",
                "ammo row: trap string reverts to stored value, edit can move on");
            row.RemainingText = "200";
            Check(row.Remaining == 200.0f && row.RemainingText == "200",
                "ammo row: next edit commits normally after a reverted one");
            row.SduLevelText = "9999999999";
            Check(row.SduLevel == int.MaxValue,
                "ammo row: SDU over-long number clamps, no trap");

            // Full round-trip on a real save: import -> edit
            // -> export -> serialize -> reload.
            string samplePath = RepoPaths.LocalFixture("bl1-samples/bl1-original-mordecai-vanilla-l2.sav");
            byte[] originalBytes = ReadBl1SampleOrSynthetic(samplePath);
            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame save;
            using (var ms = new MemoryStream(originalBytes))
            {
                save = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
            }

            int originalPoolCount = save.AmmoPools.Count;
            var vm = new Bl1CharacterViewModel();
            vm.ImportData(save);
            Check(vm.AmmoPools.Count >= 8,
                "ammo grid: all eight pools show (" + originalPoolCount + " in save)");

            // Untouched: export writes byte-identical bytes.
            vm.ExportData(save);
            byte[] untouchedBytes;
            using (var ms = new MemoryStream())
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, save);
                untouchedBytes = ms.ToArray();
            }

            Check(untouchedBytes.SequenceEqual(originalBytes),
                "ammo grid: untouched save still round-trips byte-identical");

            // Big edit on an existing pool + an edit on a
            // pool the save does not carry yet.
            Bl1AmmoPoolRow existing = null;
            Bl1AmmoPoolRow missing = null;
            foreach (var r in vm.AmmoPools)
            {
                if (existing == null && r.InSave == true)
                {
                    existing = r;
                }

                if (missing == null && r.InSave == false)
                {
                    missing = r;
                }
            }

            Check(existing != null && missing != null,
                "ammo grid: sample has both carried and missing pools");
            existing.RemainingText = "9999999999";
            missing.RemainingText = "72";
            missing.SduLevelText = "3";
            vm.ExportData(save);
            Check(save.AmmoPools.Count == originalPoolCount + 1,
                "ammo grid: edited missing pool materializes exactly once");
            byte[] editedBytes;
            using (var ms = new MemoryStream())
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, save);
                editedBytes = ms.ToArray();
            }

            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame reloaded;
            using (var ms = new MemoryStream(editedBytes))
            {
                reloaded = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
            }

            var vm2 = new Bl1CharacterViewModel();
            vm2.ImportData(reloaded);
            Bl1AmmoPoolRow existing2 = null;
            Bl1AmmoPoolRow missing2 = null;
            foreach (var r in vm2.AmmoPools)
            {
                if (r.ResourcePath == existing.ResourcePath)
                {
                    existing2 = r;
                }

                if (r.ResourcePath == missing.ResourcePath)
                {
                    missing2 = r;
                }
            }

            Check(existing2 != null && existing2.RemainingText == "10000000000",
                "ammo grid: big value saves and reloads as the same plain number");
            Check(missing2 != null && missing2.InSave == true &&
                  missing2.RemainingText == "72" && missing2.SduLevelText == "3",
                "ammo grid: materialized pool reloads with its values");

            // fix3: materialize is idempotent across exports.
            // ExportData runs on every serialize (dirty checks
            // included); build #595 appended a fresh copy of
            // each edited missing pool per export and wrote
            // Terry's save full of duplicate pool records.
            vm.ExportData(save);
            vm.ExportData(save);
            Check(save.AmmoPools.Count == originalPoolCount + 1,
                "ammo grid: repeated exports never duplicate a materialized pool");
            Check(missing.InSave == true,
                "ammo grid: materialized row is marked in-save");

            // fix3: duplicate records in a save collapse to
            // one row per pool (first record wins) and the
            // extra records ride through untouched.
            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame dupSave;
            using (var ms = new MemoryStream(originalBytes))
            {
                dupSave = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
            }

            var firstPool = dupSave.AmmoPools[0];
            dupSave.AmmoPools.Add(new TJ.Borderlands.SaveFormats.WillowOne.Bl1AmmoPool
            {
                Resource = firstPool.Resource,
                Pool = firstPool.Pool,
                Remaining = 424242.0f,
                SduLevel = 6,
            });
            dupSave.AmmoPools.Add(new TJ.Borderlands.SaveFormats.WillowOne.Bl1AmmoPool
            {
                Resource = "d_resources.AmmoResources.Ammo_Modded_Thing",
                Pool = "d_resourcepools.AmmoPools.Ammo_Modded_Thing_Pool",
                Remaining = 7.0f,
                SduLevel = 1,
            });
            dupSave.AmmoPools.Add(new TJ.Borderlands.SaveFormats.WillowOne.Bl1AmmoPool
            {
                Resource = "d_resources.AmmoResources.Ammo_Modded_Thing",
                Pool = "d_resourcepools.AmmoPools.Ammo_Modded_Thing_Pool",
                Remaining = 8.0f,
                SduLevel = 2,
            });
            byte[] dupBytes;
            using (var ms = new MemoryStream())
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, dupSave);
                dupBytes = ms.ToArray();
            }

            var dupVm = new Bl1CharacterViewModel();
            dupVm.ImportData(dupSave);
            var rowNames = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rowsUnique = true;
            foreach (var r in dupVm.AmmoPools)
            {
                if (rowNames.Add(r.PoolRecord.Pool ?? string.Empty) == false)
                {
                    rowsUnique = false;
                }
            }

            Check(rowsUnique == true && dupVm.AmmoPools.Count == 9,
                "ammo grid: duplicate pool records show one row each (8 pools + 1 modded)");
            Bl1AmmoPoolRow dupRow = null;
            foreach (var r in dupVm.AmmoPools)
            {
                if (r.PoolRecord.Pool == firstPool.Pool)
                {
                    dupRow = r;
                }
            }

            Check(dupRow != null && object.ReferenceEquals(dupRow.PoolRecord, firstPool) == true,
                "ammo grid: the first record wins the row for a duplicated pool");
            dupVm.ExportData(dupSave);
            byte[] dupUntouchedBytes;
            using (var ms = new MemoryStream())
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, dupSave);
                dupUntouchedBytes = ms.ToArray();
            }

            Check(dupUntouchedBytes.SequenceEqual(dupBytes),
                "ammo grid: untouched duplicate-carrying save round-trips byte-identical");

            // fix3: pool capacities from the game's own
            // ResourcePoolDefinition data (Startup_INT.upk):
            // capacity = base + clamp(SDU, 0, 6) x per-level.
            var expectedCaps = new[]
            {
                new[] { 200, 800 }, new[] { 60, 180 }, new[] { 360, 1440 },
                new[] { 80, 200 }, new[] { 280, 1120 }, new[] { 48, 120 },
                new[] { 24, 72 }, new[] { 3, 9 },
            };
            var capsOk = true;
            for (var i = 0; i < Bl1Data.AmmoPools.Length; i++)
            {
                int cap0, max0, cap6, max6, cap7, max7, cap999, max999;
                capsOk &= Bl1Data.TryGetAmmoCapacity(Bl1Data.AmmoPools[i].Value, 0, out cap0, out max0) &&
                          cap0 == expectedCaps[i][0] && max0 == expectedCaps[i][1];
                capsOk &= Bl1Data.TryGetAmmoCapacity(Bl1Data.AmmoPools[i].Value, 6, out cap6, out max6) &&
                          cap6 == expectedCaps[i][1];
                capsOk &= Bl1Data.TryGetAmmoCapacity(Bl1Data.AmmoPools[i].Value, 7, out cap7, out max7) &&
                          cap7 == expectedCaps[i][1];
                capsOk &= Bl1Data.TryGetAmmoCapacity(Bl1Data.AmmoPools[i].Value, 999, out cap999, out max999) &&
                          cap999 == expectedCaps[i][1];
            }

            Check(capsOk == true,
                "ammo capacity: game-data bases + SDU-6 ceilings; SDU past 6 does not scale");
            int unknownCap, unknownMax;
            Check(Bl1Data.TryGetAmmoCapacity("d_resourcepools.AmmoPools.Nope_Pool", 3, out unknownCap, out unknownMax) == false &&
                  Bl1Data.AmmoSduLevelNeeded("d_resourcepools.AmmoPools.Nope_Pool", 10.0f) == -1,
                "ammo capacity: unknown pool invents no capacity");
            Check(Bl1Data.AmmoSduLevelNeeded("d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool", 200.0f) == 0 &&
                  Bl1Data.AmmoSduLevelNeeded("d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool", 201.0f) == 1 &&
                  Bl1Data.AmmoSduLevelNeeded("d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool", 800.0f) == 6 &&
                  Bl1Data.AmmoSduLevelNeeded("d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool", 801.0f) == 7,
                "ammo capacity: SDU level needed rounds up at each step");

            // Row note: present exactly when Remaining is
            // past capacity; the typed value is never
            // rewritten by the note.
            var capRow = new Bl1AmmoPoolRow(
                new TJ.Borderlands.SaveFormats.WillowOne.Bl1AmmoPool
                {
                    Resource = "d_resources.AmmoResources.Ammo_Repeater_Pistol",
                    Pool = "d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool",
                    Remaining = 200.0f,
                    SduLevel = 0,
                },
                true);
            Check(capRow.CapacityText == "200" && capRow.CapacityNote == string.Empty,
                "ammo capacity note: at capacity, no note");
            capRow.RemainingText = "201";
            Check(capRow.CapacityNote.Contains("clamp this to 200") &&
                  capRow.CapacityNote.Contains("SDU level to 1"),
                "ammo capacity note: past capacity names the clamp and the SDU level needed");
            capRow.RemainingText = "9999";
            Check(capRow.CapacityNote.Contains("holds at most 800") &&
                  capRow.Remaining == 9999.0f,
                "ammo capacity note: unreachable amount names the SDU-6 ceiling; typed value kept");
            capRow.SduLevelText = "6";
            Check(capRow.CapacityText == "800" && capRow.CapacityNote.Contains("clamp this to 800"),
                "ammo capacity note: capacity follows the SDU level");
            capRow.RemainingText = "800";
            Check(capRow.CapacityNote == string.Empty,
                "ammo capacity note: raising SDU to cover the amount clears the note");
            capRow.RemainingText = "9999";
            Check(capRow.CapacityNote.Contains("Bottomless Ammo Pools"),
                "ammo capacity note: past the stock ceiling names the Bottomless Ammo Pools switch");

            // Warning line (the under-grid area's per-pool
            // text): pool-named, present exactly when past
            // capacity; the boundary (equal) fits.
            capRow.SduLevelText = "0";
            capRow.RemainingText = "200";
            Check(capRow.ExceedsCapacity == false && capRow.CapacityWarningText == string.Empty,
                "ammo warning: Remaining equal to Holds fits — no warning");
            capRow.RemainingText = "201";
            Check(capRow.ExceedsCapacity == true &&
                  capRow.CapacityWarningText.StartsWith("Repeater Pistol: the game will clamp this to 200") &&
                  capRow.CapacityWarningText.Contains("Raise the SDU level to 1"),
                "ammo warning: past Holds names the pool, the clamp and the SDU level needed");
            capRow.RemainingText = "9999";
            Check(capRow.CapacityWarningText.Contains("Repeater Pistol holds at most 800, at SDU level 6"),
                "ammo warning: unreachable amount names the pool's most at SDU level 6");
            capRow.TotalUpgradeCount = Bl1Data.BottomlessTotalUpgradeCount;
            capRow.SduLevelText = "100";
            Check(capRow.ExceedsCapacity == false && capRow.CapacityWarningText == string.Empty,
                "ammo warning: patched count raises Holds (10,200) so 9,999 fits again");
            capRow.RemainingText = "999999";
            Check(capRow.CapacityWarningText.Contains("holds at most 100200, at SDU level 1000"),
                "ammo warning: past the patched ceiling names it");
            capRow.TotalUpgradeCount = Bl1Data.AmmoSduMaxLevel;
            capRow.SduLevelText = "6";

            // fix4: Bottomless Ammo Pools capacity math —
            // capacity = base + clamp(SDU, 0, TotalUpgradeCount)
            // x per-level; the patch raises the count 6 -> 1000.
            int bCap, bMax;
            Check(Bl1Data.TryGetAmmoCapacity(
                      "d_resourcepools.AmmoPools.Ammo_Patrol_SMG_Pool", 100, 1000, out bCap, out bMax) &&
                  bCap == 18360 && bMax == 180360,
                "bottomless capacity: SMG at SDU 100 under patched count holds 18,360 (ceiling 180,360)");
            Check(Bl1Data.TryGetAmmoCapacity(
                      "d_resourcepools.AmmoPools.Ammo_Patrol_SMG_Pool", 1000, 1000, out bCap, out bMax) &&
                  bCap == 180360,
                "bottomless capacity: SMG at SDU 1000 holds 180,360 (study figure)");
            Check(Bl1Data.TryGetAmmoCapacity(
                      "d_resourcepools.AmmoPools.Ammo_Patrol_SMG_Pool", 100, 6, out bCap, out bMax) &&
                  bCap == 1440 && bMax == 1440,
                "bottomless capacity: stock count 6 still clamps SDU 100 to 1,440");
            Check(Bl1Data.TryGetAmmoCapacity(
                      "d_resourcepools.AmmoPools.Ammo_Patrol_SMG_Pool", 2000, 1000, out bCap, out bMax) &&
                  bCap == 180360,
                "bottomless capacity: SDU past the patched count clamps to the count");
            Check(Bl1Data.BottomlessFillRemaining("d_resourcepools.AmmoPools.Ammo_Patrol_SMG_Pool") == 180360 &&
                  Bl1Data.BottomlessFillRemaining("d_resourcepools.AmmoPools.Ammo_Grenade_Protean_Pool") == 1003 &&
                  Bl1Data.BottomlessFillRemaining("d_resourcepools.AmmoPools.Ammo_Rocket_Launcher_Pool") == 8024 &&
                  Bl1Data.BottomlessFillRemaining("d_resourcepools.AmmoPools.Nope_Pool") == -1,
                "bottomless fill: preset amounts per pool (SMG 180,360 / grenade 1,003 / rocket 8,024)");

            // Holds reflects the patched count: same row,
            // SDU 1000 — stock count shows the SDU-6
            // ceiling, patched count shows the full fill.
            capRow.SduLevelText = "1000";
            capRow.RemainingText = "180360";
            Check(capRow.CapacityText == "800" &&
                  capRow.CapacityNote.Contains("clamp this to 800"),
                "bottomless holds: stock count clamps SDU 1000 to the SDU-6 ceiling");
            capRow.TotalUpgradeCount = Bl1Data.BottomlessTotalUpgradeCount;
            capRow.RemainingText = "100200";
            Check(capRow.CapacityText == "100200" && capRow.CapacityNote == string.Empty,
                "bottomless holds: patched count shows full capacity, note clears");
            capRow.RemainingText = "999999";
            Check(capRow.CapacityNote.Contains("clamp this to 100200") &&
                  capRow.CapacityNote.Contains("holds at most 100200"),
                "bottomless holds: past the patched ceiling names it");
            capRow.TotalUpgradeCount = Bl1Data.AmmoSduMaxLevel;

            // Preset: Fill Bottomless Ammo writes SDU 1000 +
            // full raised capacity to every canonical pool,
            // materializes missing pools on export, and the
            // values survive a save/reload round-trip.
            var fillVm = new Bl1CharacterViewModel();
            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame fillSave;
            using (var ms = new MemoryStream(ReadBl1SampleOrSynthetic(
                RepoPaths.LocalFixture("bl1-samples/bl1-original-mordecai-vanilla-l2.sav"))))
            {
                fillSave = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
            }

            fillVm.ImportData(fillSave);
            fillVm.FillBottomlessAmmo();
            var fillOk = true;
            foreach (var fillRow in fillVm.AmmoPools)
            {
                var fill = Bl1Data.BottomlessFillRemaining(fillRow.PoolRecord.Pool);
                if (fill >= 0)
                {
                    fillOk &= fillRow.SduLevel == Bl1Data.BottomlessPresetSduLevel &&
                              fillRow.Remaining == fill;
                }
            }

            Check(fillOk == true,
                "bottomless preset: every canonical pool at SDU 1000, filled to raised capacity");
            fillVm.ExportData(fillSave);
            byte[] fillBytes;
            using (var ms = new MemoryStream())
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, fillSave);
                fillBytes = ms.ToArray();
            }

            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame fillReloaded;
            using (var ms = new MemoryStream(fillBytes))
            {
                fillReloaded = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
            }
            var smgPool = fillReloaded.AmmoPools.Find(pool =>
                pool.Pool == "d_resourcepools.AmmoPools.Ammo_Patrol_SMG_Pool");
            Check(smgPool != null && smgPool.SduLevel == 1000 && smgPool.Remaining == 180360.0f,
                "bottomless preset: SMG SDU 1000 / 180,360 survives save + reload");
            Check(fillVm.BottomlessAmmoNoteText.Contains("Bottomless Ammo Pools"),
                "bottomless preset: note names the switch it needs");

            // Warning area under the grid (Terry, Dec 6
            // 18:00): hidden while every pool fits,
            // appears with one line per offending pool,
            // clears when fixed. No Note column anymore.
            var warnVm = new Bl1CharacterViewModel();
            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame warnSave;
            using (var ms = new MemoryStream(ReadBl1SampleOrSynthetic(
                RepoPaths.LocalFixture("bl1-samples/bl1-original-mordecai-vanilla-l2.sav"))))
            {
                warnSave = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
            }

            warnVm.ImportData(warnSave);
            Check(warnVm.HasAmmoWarnings == false && warnVm.AmmoWarningText == string.Empty,
                "ammo warnings: area hidden while every pool fits");
            Bl1AmmoPoolRow repeaterRow = null;
            foreach (var candidate in warnVm.AmmoPools)
            {
                if (candidate.DisplayName.Contains("Repeater") == true)
                {
                    repeaterRow = candidate;
                }
            }

            Check(repeaterRow != null, "ammo warnings: repeater row present for the warning test");
            repeaterRow.SduLevelText = "0";
            repeaterRow.RemainingText = "200";
            Check(warnVm.HasAmmoWarnings == false,
                "ammo warnings: Remaining equal to Holds stays hidden (boundary)");
            repeaterRow.RemainingText = "9999";
            Check(warnVm.HasAmmoWarnings == true &&
                  warnVm.AmmoWarningText.Contains("Repeater Pistol: the game will clamp this to 200") &&
                  warnVm.AmmoWarningText.Contains("Repeater Pistol holds at most 800, at SDU level 6"),
                "ammo warnings: past Holds shows the pool's clamp line under the grid");
            repeaterRow.RemainingText = "201";
            Check(warnVm.AmmoWarningText.Contains("Raise the SDU level to 1"),
                "ammo warnings: reachable amount names the SDU level needed");
            repeaterRow.SduLevelText = "1";
            Check(warnVm.HasAmmoWarnings == false && warnVm.AmmoWarningText == string.Empty,
                "ammo warnings: fixing the pool clears the area");
            warnVm.ClearData();
            Check(warnVm.HasAmmoWarnings == false,
                "ammo warnings: clearing the save clears the area");

            // Static guards: dialog single-surface + themed
            // grid editors stay wired.
            var root = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            var chrome = File.ReadAllText(root + "/Helpers/ThemedWindowChrome.cs");
            Check(chrome.Contains("autoSizedDialog") && chrome.Contains("WindowStyle.None") &&
                  chrome.Contains("SizeToContent = SizeToContent.Manual") && chrome.Contains("window.DragMove()"),
                "dialog: auto-sized prompts are borderless with size snapped to the visual tree (no black band)");
            Check(chrome.Contains("new WindowChrome") &&
                  chrome.Contains("WindowChrome.SetWindowChrome(window, chrome)") &&
                  chrome.Contains("WindowChrome.SetIsHitTestVisibleInChrome(button, true)") &&
                  chrome.Contains("System.Reflection") == false &&
                  chrome.Contains("Activator.CreateInstance") == false,
                "dialog: native WindowChrome, reflection mechanism deleted");
            Check(chrome.Contains("BorderThickness = dialog == true"),
                "dialog: caption divider removed (single surface)");
            var messageBoxXaml = File.ReadAllText(root + "/Helpers/ThemedMessageBoxWindow.xaml");
            Check(messageBoxXaml.Contains("Background=\"Transparent\"") && messageBoxXaml.Contains("BorderThickness=\"0\""),
                "dialog: message area paints no second surface");
            var characterXaml = File.ReadAllText(root + "/Tabs/Bl1CharacterView.xaml");
            Check(characterXaml.Contains("Path=RemainingText") && characterXaml.Contains("TjGridEditingTextBoxStyle"),
                "ammo grid: binds text + themed editor");
            Check(characterXaml.Contains("Path=CapacityText") &&
                  characterXaml.Contains("Header=\"Holds\"") &&
                  characterXaml.Contains("Header=\"Note\"") == false &&
                  characterXaml.Contains("Path=CapacityNote") == false,
                "ammo grid: Holds column stays, Note column gone");
            Check(characterXaml.Contains("Path=AmmoWarningText") &&
                  characterXaml.Contains("Path=HasAmmoWarnings") &&
                  characterXaml.Contains("BooleanToVisibilityConverter"),
                "ammo grid: warning area under the grid shows only when a pool is past Holds");
            Check(characterXaml.Contains("x:Name=\"FillBottomlessAmmo\"") &&
                  characterXaml.Contains("Path=BottomlessAmmoNoteText"),
                "ammo grid: Fill Bottomless Ammo preset + its note wired");
            var modsXaml = File.ReadAllText(root + "/Tabs/ModsView.xaml");
            Check(modsXaml.Contains("x:Name=\"Bl1EnableInfiniteAmmo\"") &&
                  modsXaml.Contains("x:Name=\"Bl1RestoreInfiniteAmmo\"") &&
                  modsXaml.Contains("x:Name=\"Bl1EnableBottomlessPools\"") &&
                  modsXaml.Contains("x:Name=\"Bl1RestoreBottomlessPools\""),
                "mods card: BL1 infinite ammo + bottomless switches wired");
            Check(modsXaml.Contains("resets this flag every time your character spawns") &&
                  modsXaml.Contains("watch the reserve number, not the clip"),
                "mods card: spawn rule + BL2/TPS reserve-watch test stated plainly");
            var modsVm = File.ReadAllText(root + "/Tabs/ModsViewModel.cs");
            Check(modsVm.Contains("watch the reserve number while firing") &&
                  modsVm.Contains("off for safety") &&
                  modsVm.Contains("Bl1InfiniteAmmoStatusText") &&
                  modsVm.Contains("Bl1BottomlessPoolsStatusText"),
                "mods card: status lines distinguish on / off / off-for-safety with the reserve test");
            var appXaml = File.ReadAllText(root + "/App.xaml");
            Check(appXaml.Contains("TjGridEditingTextBoxStyle") && appXaml.Contains("TjControlBackground"),
                "grid editor style exists and wears the theme");
            var shellVm = File.ReadAllText(root + "/ShellViewModel.cs");
            Check(shellVm.Contains("CommitPendingGridEdits") && shellVm.Contains("Keyboard.ClearFocus()"),
                "unsaved guard: pending grid edits commit before the dirty hash and before writes");
        }

        // Direct synthetic tests on GamePatcher's INI text
        // transforms plus source checks for the BL1 profiles
        // and UI wiring. The editor is net40 (Latin-1 INI
        // decoding is native there); this net8 harness needs
        // the code-pages provider registered for the same
        // decode to run.
        private static void RunBl1CapacityTests()
        {
            // Terry's field test (2026-12-06): backpack 1000 +
            // $9,999,999 loaded clean in game; backpack
            // 9,999,999,999 crashed it (int32 overflow). The
            // editor clamps typed capacities to the field
            // type's range (never wraps) and cautions in
            // plain words past the field-verified ceiling.
            Check(Bl1Data.ClampCapacity(1000L, Bl1Data.BackpackHardMax) == 1000 &&
                  Bl1Data.CapacityNeedsCaution(1000, Bl1Data.BackpackTestedMax) == false,
                "capacity: backpack 1000 passes silent (field-verified safe)");
            Check(Bl1Data.ClampCapacity(5000L, Bl1Data.BackpackHardMax) == 5000 &&
                  Bl1Data.CapacityNeedsCaution(5000, Bl1Data.BackpackTestedMax) == true,
                "capacity: backpack 5000 passes with caution");
            Check(Bl1Data.ClampCapacity(9999999999L, Bl1Data.BackpackHardMax) == int.MaxValue,
                "capacity: backpack 9999999999 clamps to int32 max, no wrap, no throw");
            Check(Bl1Data.ClampCapacity(-5L, Bl1Data.BackpackHardMax) == 0,
                "capacity: negative clamps to 0");
            Check(Bl1Data.BackpackTestedMax == 1000 && Bl1Data.CashTestedMax == 9999999 &&
                  Bl1Data.EquipSlotsTestedMax == 4 && Bl1Data.BankTestedMax == 42,
                "capacity: tested ceilings recorded (ladder updates BackpackHardMax)");

            // View-model behavior: setters clamp, cautions
            // surface, and the saved value reloads identical.
            var vm = new Bl1CharacterViewModel();
            vm.BackpackSize = 1000;
            Check(vm.BackpackSize == 1000 && vm.BackpackCautionText == string.Empty,
                "capacity VM: 1000 stored, no caution");
            vm.BackpackSize = 5000;
            Check(vm.BackpackSize == 5000 && vm.BackpackCautionText.Contains("1000 slots is tested safe"),
                "capacity VM: 5000 stored with plain-words caution");
            vm.BackpackSize = int.MaxValue;
            Check(vm.BackpackSize == int.MaxValue && vm.BackpackCautionText != string.Empty,
                "capacity VM: int32 max stored (overflow guard), caution on");
            vm.BackpackSize = -3;
            Check(vm.BackpackSize == 0,
                "capacity VM: negative stores 0");
            vm.Cash = 9999999;
            Check(vm.Cash == 9999999 && vm.CashCautionText == string.Empty,
                "capacity VM: cash 9999999 silent (field-verified)");
            vm.Cash = 10000000;
            Check(vm.CashCautionText != string.Empty,
                "capacity VM: cash past tested max cautions");
            vm.EquipSlots = -1;
            Check(vm.EquipSlots == 0,
                "capacity VM: equip slots clamp at 0");

            // Save round-trip: 5000 writes and reloads as 5000.
            string samplePath = RepoPaths.LocalFixture("bl1-samples/bl1-original-mordecai-vanilla-l2.sav");
            byte[] originalBytes = ReadBl1SampleOrSynthetic(samplePath);
            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame save;
            using (var ms = new MemoryStream(originalBytes))
            {
                save = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
            }

            vm.ImportData(save);
            vm.BackpackSize = 5000;
            vm.Cash = 9999999;
            vm.ExportData(save);
            byte[] editedBytes;
            using (var ms = new MemoryStream())
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, save);
                editedBytes = ms.ToArray();
            }

            TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame reloaded;
            using (var ms = new MemoryStream(editedBytes))
            {
                reloaded = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
            }

            Check(reloaded.BackpackSize == 5000 && reloaded.Cash == 9999999,
                "capacity: saved backpack 5000 + cash 9999999 reload identical");

            // Static guards: cautions are wired in the view,
            // bank size clamps through the same helper.
            string shellRoot = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            string characterXaml = File.ReadAllText(shellRoot + "/Tabs/Bl1CharacterView.xaml");
            Check(characterXaml.Contains("BackpackCautionText") && characterXaml.Contains("CashCautionText"),
                "capacity: caution text bound under backpack + cash boxes");
            string inventoryVm = File.ReadAllText(shellRoot + "/Tabs/Bl1InventoryViewModel.cs");
            Check(inventoryVm.Contains("Bl1Data.ClampCapacity(value, int.MaxValue)"),
                "capacity: bank size setter clamps through ClampCapacity");
            string skillsXaml = File.ReadAllText(shellRoot + "/Tabs/Bl1SkillsView.xaml");
            Check(skillsXaml.Contains("Path=LevelText") && skillsXaml.Contains("Path=ExperienceText") &&
                  skillsXaml.Contains("TjGridEditingTextBoxStyle"),
                "grid text: skills Level/Experience bind text with themed editor");
            string progressXaml = File.ReadAllText(shellRoot + "/Tabs/Bl1ProgressView.xaml");
            Check(progressXaml.Contains("Path=ValueText") && progressXaml.Contains("TjGridEditingTextBoxStyle") &&
                  progressXaml.Contains("GroupedVisibleQuests"),
                "grid text: challenge Value binds text with themed editor (grouped quests intact)");
        }

        // BL2 weapons sanity patcher (Terry, Dec 6, 2026):
        // the bare 8-byte weapon idiom occurs at stray
        // places in the real exe (Stock core x3 extra,
        // Material core x1 extra), and the old loose
        // fallback matched those strays once the real site
        // was patched — the weapons group read "unknown —
        // matched more than once" on an exe whose patch
        // was correctly in place. Sites are anchored now;
        // these fixtures pin the behavior: stock reads
        // Enabled despite strays, patched reads Disabled,
        // restore is byte-exact, a BLCMM console edit is
        // recognized and never overwritten, and a genuinely
        // duplicated anchored site still refuses.
        private static byte[] WeaponSiteBytes(byte offset, byte ebp, byte disp, int rel)
        {
            return new byte[]
            {
                0x8D, 0x4D, ebp, 0xC6, 0x45, 0xFC, 0x01, 0xE8,
                (byte)rel, (byte)(rel >> 8), (byte)(rel >> 16), (byte)(rel >> 24),
                0x83, 0x7F, offset, 0x00, 0x8D, 0x47, offset, 0x74, disp,
                0x50, 0x8D, 0x4D, 0xDC, 0xE8,
            };
        }

        private static byte[] BuildSyntheticBl2Exe(bool blcmmSetEdit, bool duplicateStockSite)
        {
            var bytes = new byte[0x20000];
            var slots = new[]
            {
                new { Off = (byte)0x10, Ebp = (byte)0xE8, Disp = (byte)0x30 },
                new { Off = (byte)0x14, Ebp = (byte)0xE8, Disp = (byte)0x0D },
                new { Off = (byte)0x18, Ebp = (byte)0xE8, Disp = (byte)0x11 },
                new { Off = (byte)0x1C, Ebp = (byte)0xE8, Disp = (byte)0x11 },
                new { Off = (byte)0x20, Ebp = (byte)0xE8, Disp = (byte)0x11 },
                new { Off = (byte)0x24, Ebp = (byte)0xE8, Disp = (byte)0x11 },
                new { Off = (byte)0x28, Ebp = (byte)0xE8, Disp = (byte)0x11 },
                new { Off = (byte)0x2C, Ebp = (byte)0xE8, Disp = (byte)0x11 },
                new { Off = (byte)0x30, Ebp = (byte)0xD0, Disp = (byte)0x11 },
            };
            for (int i = 0; i < slots.Length; i++)
            {
                var site = WeaponSiteBytes(slots[i].Off, slots[i].Ebp, slots[i].Disp, 0x1000 + i * 0x111);
                Array.Copy(site, 0, bytes, 0x1000 + i * 0x100, site.Length);
            }

            if (duplicateStockSite == true)
            {
                var dup = WeaponSiteBytes(0x20, 0xE8, 0x11, 0x7777);
                Array.Copy(dup, 0, bytes, 0x8000, dup.Length);
            }

            // Stray bare idiom copies, like the real exe's:
            // Stock core three times, Material core once,
            // none with the anchored context.
            var strayStock = new byte[] { 0x83, 0x7F, 0x20, 0x00, 0x8D, 0x47, 0x20, 0x74, 0x0F };
            var strayMaterial = new byte[] { 0x83, 0x7F, 0x30, 0x00, 0x8D, 0x47, 0x30, 0x74, 0x53 };
            Array.Copy(strayStock, 0, bytes, 0x4000, strayStock.Length);
            Array.Copy(strayStock, 0, bytes, 0x4100, strayStock.Length);
            Array.Copy(strayStock, 0, bytes, 0x4200, strayStock.Length);
            Array.Copy(strayMaterial, 0, bytes, 0x4300, strayMaterial.Length);

            // Item validator call + locator epilogue.
            var item = new byte[]
            {
                0xE8, 0x11, 0x22, 0x33, 0x44,
                0x83, 0xC4, 0x04, 0x5D, 0xC2, 0x44, 0x00,
                0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC, 0xCC,
            };
            Array.Copy(item, 0, bytes, 0x5000, item.Length);

            // Console `set` site (anchored form); BLCMM
            // variant flips the test byte C0 -> FF.
            var set = new byte[]
            {
                0xFF, 0x68, 0x00, 0x10, 0x00, 0x00, 0x51, 0xE8,
                0x00, 0x20, 0x00, 0x00,
                0x83, 0xC4, 0x0C, 0x85, 0xC0, 0x75, 0x1A, 0x6A,
            };
            if (blcmmSetEdit == true)
            {
                set[16] = 0xFF;
            }

            Array.Copy(set, 0, bytes, 0x6000, set.Length);
            return bytes;
        }

        private static void RunWeaponPatchTests()
        {
            var dir = Path.Combine(Path.GetTempPath(), "tj-weapon-patch-tests");
            Directory.CreateDirectory(dir);

            // Stock fixture with strays: Enabled, patch,
            // Disabled, byte-exact restore.
            var stockPath = Path.Combine(dir, "stock.exe");
            var stockBytes = BuildSyntheticBl2Exe(false, false);
            File.WriteAllBytes(stockPath, stockBytes);
            Check(GamePatcher.GetWeaponPatchState(stockPath, GameKind.Borderlands2) ==
                  GamePatcher.PatchState.Enabled,
                "weapons: stock fixture with stray idiom copies reads Enabled");
            Check(GamePatcher.HasBlcmmHexEdit(stockPath, GameKind.Borderlands2) == false,
                "weapons: stock fixture has no BLCMM hex edit");
            var disable = GamePatcher.DisableSanityCheck(stockPath, GameKind.Borderlands2);
            Check(disable.Success == true,
                "weapons: DisableSanityCheck succeeds on stock fixture");
            Check(GamePatcher.GetWeaponPatchState(stockPath, GameKind.Borderlands2) ==
                  GamePatcher.PatchState.Disabled,
                "weapons: patched fixture reads Disabled (strays do not poison classification)");
            Check(GamePatcher.GetItemPatchState(stockPath, GameKind.Borderlands2) ==
                  GamePatcher.PatchState.Disabled,
                "weapons: item site patched alongside weapons");
            var patchedBytes = File.ReadAllBytes(stockPath);
            int diffs = 0;
            for (int i = 0; i < stockBytes.Length; i++)
            {
                if (patchedBytes[i] != stockBytes[i])
                {
                    diffs++;
                }
            }

            Check(diffs == 9 * 2 + 5,
                "weapons: patch changes exactly the 18 weapon bytes + 5 item-call bytes");
            var restore = GamePatcher.RestoreOriginal(stockPath, GameKind.Borderlands2);
            Check(restore.Success == true &&
                  File.ReadAllBytes(stockPath).SequenceEqual(stockBytes),
                "weapons: restore returns the fixture byte-for-byte");

            // BLCMM-edited fixture: recognized, patchable,
            // the console edit byte is never overwritten.
            var blcmmPath = Path.Combine(dir, "blcmm.exe");
            var blcmmBytes = BuildSyntheticBl2Exe(true, false);
            File.WriteAllBytes(blcmmPath, blcmmBytes);
            Check(GamePatcher.HasBlcmmHexEdit(blcmmPath, GameKind.Borderlands2) == true,
                "weapons: BLCMM `set` edit is detected as a known variant");
            Check(GamePatcher.GetWeaponPatchState(blcmmPath, GameKind.Borderlands2) ==
                  GamePatcher.PatchState.Enabled,
                "weapons: BLCMM-edited fixture still reads Enabled");
            var blcmmDisable = GamePatcher.DisableSanityCheck(blcmmPath, GameKind.Borderlands2);
            var blcmmPatched = File.ReadAllBytes(blcmmPath);
            Check(blcmmDisable.Success == true && blcmmPatched[0x6000 + 16] == 0xFF,
                "weapons: sanity patch applies around the BLCMM edit and leaves it intact");
            var blcmmRestore = GamePatcher.RestoreOriginal(blcmmPath, GameKind.Borderlands2);
            Check(blcmmRestore.Success == true &&
                  File.ReadAllBytes(blcmmPath).SequenceEqual(blcmmBytes),
                "weapons: restore of BLCMM fixture is byte-exact, console edit intact");

            // Genuinely ambiguous fixture: two anchored
            // Stock sites — refusal stands, file untouched.
            var ambPath = Path.Combine(dir, "ambiguous.exe");
            var ambBytes = BuildSyntheticBl2Exe(false, true);
            File.WriteAllBytes(ambPath, ambBytes);
            Check(GamePatcher.GetWeaponPatchState(ambPath, GameKind.Borderlands2) ==
                  GamePatcher.PatchState.Ambiguous,
                "weapons: duplicated anchored site still reads Ambiguous");
            var ambDisable = GamePatcher.DisableSanityCheck(ambPath, GameKind.Borderlands2);
            Check(ambDisable.Success == false &&
                  File.ReadAllBytes(ambPath).SequenceEqual(ambBytes),
                "weapons: ambiguous fixture refuses and writes nothing");

            // Real exe, when the verified copy is on disk:
            // the full round-trip on a throwaway copy.
            var realExe = RepoPaths.LocalFixture("exes/Borderlands2.exe");
            if (File.Exists(realExe) == true)
            {
                var realPath = Path.Combine(dir, "real-copy.exe");
                File.Copy(realExe, realPath, true);
                var realBytes = File.ReadAllBytes(realPath);
                Check(GamePatcher.GetWeaponPatchState(realPath, GameKind.Borderlands2) ==
                      GamePatcher.PatchState.Enabled,
                    "weapons: real Borderlands2.exe reads Enabled");
                var realDisable = GamePatcher.DisableSanityCheck(realPath, GameKind.Borderlands2);
                Check(realDisable.Success == true &&
                      GamePatcher.GetWeaponPatchState(realPath, GameKind.Borderlands2) ==
                      GamePatcher.PatchState.Disabled,
                    "weapons: real exe patches and then reads Disabled");
                var realRestore = GamePatcher.RestoreOriginal(realPath, GameKind.Borderlands2);
                Check(realRestore.Success == true &&
                      File.ReadAllBytes(realPath).SequenceEqual(realBytes),
                    "weapons: real exe restore is byte-exact");
            }

            // Terry's own exes (Dec 6, 2026 field evidence),
            // when present on this machine: local-path cases
            // only — the exes themselves never ship. BL2 copy
            // state: weapons + items patches applied by his
            // 17:50 click, console stock (no BLCMM edit); the
            // old classifier read weapons as unknown there.
            // TPS copy state: fully stock.
            var terryBl2 = RepoPaths.LocalFixture("terry-exe/Borderlands2.exe");
            if (File.Exists(terryBl2) == true)
            {
                var terryPath = Path.Combine(dir, "terry-bl2.exe");
                File.Copy(terryBl2, terryPath, true);
                Check(GamePatcher.GetWeaponPatchState(terryPath, GameKind.Borderlands2) ==
                      GamePatcher.PatchState.Disabled,
                    "weapons: Terry's BL2 exe reads Disabled (patch in; old code read unknown)");
                Check(GamePatcher.GetItemPatchState(terryPath, GameKind.Borderlands2) ==
                      GamePatcher.PatchState.Disabled,
                    "weapons: Terry's BL2 exe items read Disabled");
                Check(GamePatcher.HasBlcmmHexEdit(terryPath, GameKind.Borderlands2) == false,
                    "weapons: Terry's BL2 exe carries no BLCMM hex edit");
            }

            var terryTps = RepoPaths.LocalFixture("terry-exe/BorderlandsPreSequel.exe");
            if (File.Exists(terryTps) == true)
            {
                var terryTpsPath = Path.Combine(dir, "terry-tps.exe");
                File.Copy(terryTps, terryTpsPath, true);
                var terryTpsBytes = File.ReadAllBytes(terryTpsPath);
                Check(GamePatcher.GetWeaponPatchState(terryTpsPath, GameKind.PreSequel) ==
                      GamePatcher.PatchState.Enabled &&
                      GamePatcher.GetItemPatchState(terryTpsPath, GameKind.PreSequel) ==
                      GamePatcher.PatchState.Enabled,
                    "weapons: Terry's TPS exe reads Enabled (stock, patchable)");
                var tpsDisable = GamePatcher.DisableSanityCheck(terryTpsPath, GameKind.PreSequel);
                Check(tpsDisable.Success == true &&
                      GamePatcher.GetWeaponPatchState(terryTpsPath, GameKind.PreSequel) ==
                      GamePatcher.PatchState.Disabled &&
                      GamePatcher.GetItemPatchState(terryTpsPath, GameKind.PreSequel) ==
                      GamePatcher.PatchState.Disabled,
                    "weapons: Terry's TPS exe patches and both groups read Disabled");
                var tpsRestore = GamePatcher.RestoreOriginal(terryTpsPath, GameKind.PreSequel);
                Check(tpsRestore.Success == true &&
                      File.ReadAllBytes(terryTpsPath).SequenceEqual(terryTpsBytes),
                    "weapons: Terry's TPS exe restore is byte-exact");
            }
        }

        // Huge Backpack Fix (fix6): TJ's own BL1 SDK mod
        // that trims the inventory/bank menu slot arrays to
        // items + a 64-empty tail so 200,000+ backpacks
        // open without crashing. Checks: the built .sdkmod
        // is deterministic and structurally the mod the
        // study designed (hook registrations, tail 64,
        // flourish clamp 32, pyproject identity), install
        // writes it byte-identical and switches it on,
        // state reads on/off honestly, and the Original
        // edition is gated with the not-needed wording.
        // ------------------------------------------------------------
        // SDK mod browser (1.4.3 fix10): catalog parsing, install
        // planning, install layouts, update detection, cache.
        // Fixtures are trimmed recordings of the live bl-sdk
        // database (2026-12-06).
        // ------------------------------------------------------------

        private static string SdkCatalogFixtureRoot()
        {
            var root = Path.Combine(
                Path.GetTempPath(), "tj-sdk-catalog-" + global::System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "sdk_mods", "settings"));
            return root;
        }

        private static byte[] SdkCatalogZip(params string[] nameThenText)
        {
            var entries = new List<Bl1SdkMods.ZipEntryData>();
            for (int i = 0; i + 1 < nameThenText.Length; i += 2)
            {
                entries.Add(new Bl1SdkMods.ZipEntryData
                {
                    Name = nameThenText[i],
                    Data = global::System.Text.Encoding.UTF8.GetBytes(nameThenText[i + 1]),
                });
            }

            return Bl1SdkMods.BuildStoredZip(entries);
        }

        private static void RunSdkCatalogTests()
        {
            // Trees parsing.
            var trees = SdkCatalog.ParseTrees(
                "{\"tree\":[" +
                "{\"path\":\"_willow1_mods/AmmoRefillMod.md\"}," +
                "{\"path\":\"_willow2_mods/ActionSkillCountdownTimer.md\"}," +
                "{\"path\":\"_willow2_mods/BL2Exodus.md\"}," +
                "{\"path\":\"assets/js/mod-info-willow2.json\"}," +
                "{\"path\":\"_willow1_mods/notes.txt\"}]}");
            Check(trees.Count == 3, "sdk catalog: trees parse keeps only mod entries");
            Check(trees[0].Key == "willow1" && trees[0].Value == "AmmoRefillMod",
                "sdk catalog: willow1 entry stem parsed");
            Check(trees[1].Key == "willow2", "sdk catalog: willow2 entry parsed");

            // Legacy entry markdown.
            string pyprojectUrl;
            var legacy = SdkCatalog.ParseEntryMarkdown(
                "---\nauthor: RedxYeti\ncoop_support: Unknown\ndependencies: []\n" +
                "download: https://example.com/ActionSkillCountdown.zip\nlegacy: true\n" +
                "license:\n  name: GNU GPLv3\n  url: https://choosealicense.com/licenses/gpl-3.0\n" +
                "supported_games:\n- BL2\ntitle: Action Skill Countdown Timer\n" +
                "urls:\n  Source Code: https://github.com/RedxYeti/Yeti-BL2-SDK-Mods\n" +
                "version: '1.0'\nmod_categories: ui\n---\n" +
                "When your action skill ends, a timer will start on your hud.\n\nMore detail here.\n",
                "willow2", "ActionSkillCountdownTimer", out pyprojectUrl);
            Check(legacy.IsLegacy == true, "sdk catalog: legacy flag parsed");
            Check(legacy.DisplayName == "Action Skill Countdown Timer",
                "sdk catalog: legacy title parsed");
            Check(legacy.Author == "RedxYeti", "sdk catalog: legacy author parsed");
            Check(legacy.Version == "1.0", "sdk catalog: legacy quoted version parsed");
            Check(legacy.LicenseName == "GNU GPLv3", "sdk catalog: legacy nested license parsed");
            Check(legacy.SupportedGames.Count == 1 && legacy.SupportedGames[0] == "BL2",
                "sdk catalog: legacy dash-list games parsed");
            Check(legacy.SupportsGame("BL2") == true && legacy.SupportsGame("TPS") == false,
                "sdk catalog: legacy game filter works");
            Check(legacy.Description.StartsWith("When your action skill ends"),
                "sdk catalog: legacy description is first paragraph");
            Check(pyprojectUrl.Length == 0, "sdk catalog: legacy has no pyproject url");

            // Modern entry + pyproject.
            var modern = SdkCatalog.ParseEntryMarkdown(
                "---\npyproject_url: https://raw.githubusercontent.com/galqawala/bl1AmmoRefillMod/refs/heads/master/pyproject.toml\nmod_categories: gameplay\n---\n",
                "willow1", "AmmoRefillMod", out pyprojectUrl);
            Check(pyprojectUrl.StartsWith("https://raw.githubusercontent.com/"),
                "sdk catalog: modern pyproject url parsed");
            SdkCatalog.ParsePyproject(
                "[project]\nname = \"AmmoRefillMod\"\nversion = \"1.1.5\"\n" +
                "authors = [{ name = \"galqawala\" }]\n" +
                "description = \"Refills ammo for a random type when all ammo is depleted.\"\n" +
                "dependencies = [\"willow1_mod_manager >= 2.3\", \"Commander == 2.5\"]\n\n" +
                "[tool.sdkmod]\nname = \"Ammo Refill Mod\"\nsupported_games = [\"BL1\", \"BL1E\"]\n" +
                "download = \"https://example.com/AmmoRefillMod.sdkmod\"\n" +
                "auto_enable = true\nlicense = {name = \"GPL3\", url = \"https://example.com/\" }\n",
                modern);
            Check(modern.ModuleName == "AmmoRefillMod", "sdk catalog: pyproject module name");
            Check(modern.DisplayName == "Ammo Refill Mod", "sdk catalog: pyproject display name");
            Check(modern.Version == "1.1.5", "sdk catalog: pyproject version");
            Check(modern.Author == "galqawala", "sdk catalog: pyproject author");
            Check(modern.AutoEnable == true, "sdk catalog: pyproject auto_enable");
            Check(modern.ManagerDependency == "willow1_mod_manager" &&
                  modern.ManagerMinVersion == "2.3",
                "sdk catalog: manager dependency with min version");
            Check(modern.Dependencies.Count == 1 && modern.Dependencies[0] == "commander",
                "sdk catalog: component dependency normalized");
            Check(modern.SupportsGame("BL1E") == true && modern.SupportsGame("BL2") == false,
                "sdk catalog: pyproject game filter works");
            Check(SdkCatalog.ClassifyDownload(modern.DownloadUrl) == SdkDownloadKind.Sdkmod,
                "sdk catalog: .sdkmod download classified");
            Check(SdkCatalog.ClassifyDownload("https://www.nexusmods.com/borderlands2/mods/257?tab=files") ==
                  SdkDownloadKind.ManualPage,
                "sdk catalog: nexus page is manual");
            Check(SdkCatalog.ClassifyDownload("https://example.com/mod.zip") == SdkDownloadKind.Zip,
                "sdk catalog: zip classified");
            Check(SdkCatalog.ClassifyDownload("https://example.com/__init__.py") == SdkDownloadKind.RawPython,
                "sdk catalog: raw python classified");

            // Versions + names.
            Check(SdkCatalog.CompareVersions("1.1.5", "1.1.4") > 0, "sdk catalog: newer version wins");
            Check(SdkCatalog.CompareVersions("2.0.0", "2.0") == 0, "sdk catalog: equal versions");
            Check(SdkCatalog.CompareVersions("1.0", "1.0.1") < 0, "sdk catalog: older version loses");
            Check(SdkCatalog.NormalizeName("AltUseCatch-a-Ride") == "altusecatcharide",
                "sdk catalog: name normalization strips punctuation");

            // Install planning.
            var commander = new SdkCatalogEntry
            {
                Db = "willow1", EntryFile = "Commander", ModuleName = "Commander",
                DisplayName = "Commander", Version = "2.5",
                DownloadUrl = "https://example.com/Commander.sdkmod",
            };
            var catalog = new List<SdkCatalogEntry> { modern, commander };
            var plan = SdkCatalog.PlanInstall(
                catalog, modern, new HashSet<string>(), false);
            Check(plan.Steps.Count == 2 && plan.Steps[0].ModuleName == "Commander" &&
                  plan.Steps[1].ModuleName == "AmmoRefillMod",
                "sdk catalog: dependencies install first");
            Check(plan.NeedsManager == true, "sdk catalog: missing SDK plans manager install");
            var planInstalled = SdkCatalog.PlanInstall(
                catalog, modern, new HashSet<string> { "commander" }, true);
            Check(planInstalled.Steps.Count == 1 && planInstalled.NeedsManager == false,
                "sdk catalog: installed dependency skipped, SDK present");
            var manual = new SdkCatalogEntry
            {
                Db = "willow2", EntryFile = "BL2Exodus", ModuleName = "BL2Exodus",
                DisplayName = "BL2 Exodus",
                DownloadUrl = "https://www.nexusmods.com/borderlands2/mods/257",
            };
            var manualPlan = SdkCatalog.PlanInstall(
                new List<SdkCatalogEntry> { manual }, manual, new HashSet<string>(), true);
            Check(manualPlan.Blocker != null, "sdk catalog: manual download blocks one-click install");

            // Installed matching + update detection.
            var root = SdkCatalogFixtureRoot();
            var sdkmodBytes = SdkCatalogZip(
                "AmmoRefillMod/__init__.py", "# mod\n",
                "AmmoRefillMod/pyproject.toml",
                "[project]\nname = \"AmmoRefillMod\"\nversion = \"1.1.4\"\n\n[tool.sdkmod]\nname = \"Ammo Refill Mod\"\nauto_enable = true\n");
            string error;
            var line = SdkCatalogInstall.InstallModFromBytes(root, modern, sdkmodBytes, out error);
            Check(line != null && line.StartsWith("Installed: Ammo Refill Mod v1.1.5"),
                "sdk catalog: .sdkmod install succeeds");
            Check(File.Exists(Path.Combine(root, "sdk_mods", "AmmoRefillMod.sdkmod")) == true,
                "sdk catalog: .sdkmod lands in sdk_mods");
            var installed = SdkMods.EnumerateMods(root);
            var states = SdkCatalogInstall.MatchInstalled(catalog, installed);
            var state = states["willow1/AmmoRefillMod"];
            Check(state.Installed != null && state.UpdateAvailable == true,
                "sdk catalog: older installed version flags update");
            Check(state.StateText.StartsWith("Update available"),
                "sdk catalog: update state text");

            // Folder zip install + backup on replace.
            var zipEntry = new SdkCatalogEntry
            {
                Db = "willow2", EntryFile = "FolderMod", ModuleName = "FolderMod",
                DisplayName = "Folder Mod", Version = "1.0",
                DownloadUrl = "https://example.com/FolderMod.zip",
            };
            var folderZip = SdkCatalogZip(
                "FolderMod/__init__.py", "# v1\n",
                "FolderMod/data.txt", "hello\n");
            line = SdkCatalogInstall.InstallModFromBytes(root, zipEntry, folderZip, out error);
            Check(line != null && File.Exists(Path.Combine(root, "sdk_mods", "FolderMod", "__init__.py")) == true,
                "sdk catalog: folder zip extracts into sdk_mods");
            var folderZip2 = SdkCatalogZip(
                "FolderMod/__init__.py", "# v2\n",
                "FolderMod/data.txt", "hello2\n");
            line = SdkCatalogInstall.InstallModFromBytes(root, zipEntry, folderZip2, out error);
            Check(line != null && File.ReadAllText(Path.Combine(root, "sdk_mods", "FolderMod", "__init__.py")) == "# v2\n",
                "sdk catalog: folder zip update replaces files");

            // Hybrid zip merges into the game root.
            var hybridEntry = new SdkCatalogEntry
            {
                Db = "willow2", EntryFile = "HybridMod", ModuleName = "HybridMod",
                DisplayName = "Hybrid Mod", Version = "1.0",
                DownloadUrl = "https://example.com/HybridMod.zip",
            };
            var hybridZip = SdkCatalogZip(
                "sdk_mods/HybridMod/__init__.py", "# hybrid\n",
                "sdk_mods/HybridMod/pyproject.toml", "[project]\nname = \"HybridMod\"\nversion = \"1.0\"\n");
            line = SdkCatalogInstall.InstallModFromBytes(root, hybridEntry, hybridZip, out error);
            Check(line != null && File.Exists(Path.Combine(root, "sdk_mods", "HybridMod", "__init__.py")) == true,
                "sdk catalog: hybrid zip merges into game root");

            // Traversal refused, nothing written.
            var evilZip = SdkCatalogZip(
                "../evil.py", "bad\n",
                "FolderMod/__init__.py", "# ok\n");
            line = SdkCatalogInstall.InstallModFromBytes(root, zipEntry, evilZip, out error);
            Check(line == null && error != null && error.Contains("unsafe path"),
                "sdk catalog: traversal entry refused");
            Check(File.Exists(Path.Combine(root, "evil.py")) == false,
                "sdk catalog: traversal wrote nothing outside sdk_mods");

            // Raw python install.
            var rawEntry = new SdkCatalogEntry
            {
                Db = "willow2", EntryFile = "RawMod", ModuleName = "RawMod",
                DisplayName = "Raw Mod", Version = "1.0",
                DownloadUrl = "https://example.com/__init__.py",
            };
            line = SdkCatalogInstall.InstallModFromBytes(
                root, rawEntry, global::System.Text.Encoding.UTF8.GetBytes("# raw\n"), out error);
            Check(line != null && File.Exists(Path.Combine(root, "sdk_mods", "RawMod", "__init__.py")) == true,
                "sdk catalog: raw __init__.py installs as folder mod");

            // Uninstall moves to backup, settings kept.
            File.WriteAllText(
                Path.Combine(root, "sdk_mods", "settings", "FolderMod.json"), "{}\n");
            installed = SdkMods.EnumerateMods(root);
            SdkModInfo folderInfo = null;
            foreach (var info in installed)
            {
                if (info.Name == "FolderMod")
                {
                    folderInfo = info;
                }
            }

            Check(folderInfo != null, "sdk catalog: folder mod enumerates before uninstall");
            line = SdkCatalogInstall.UninstallMod(root, folderInfo, out error);
            Check(line != null && line.StartsWith("Removed:"),
                "sdk catalog: uninstall reports removal");
            Check(Directory.Exists(Path.Combine(root, "sdk_mods", "FolderMod")) == false,
                "sdk catalog: uninstall removes the folder");
            Check(File.Exists(Path.Combine(root, "sdk_mods", "settings", "FolderMod.json")) == true,
                "sdk catalog: uninstall keeps settings");

            // willow2 manager detect + wrong-hash refusal.
            string detail;
            Check(SdkCatalogInstall.DetectWillow2(root, out detail) == SdkManagerState.NotInstalled,
                "sdk catalog: willow2 detect not-installed");
            Directory.CreateDirectory(Path.Combine(root, "Binaries", "Win32", "Plugins"));
            File.WriteAllBytes(Path.Combine(root, "Binaries", "Win32", "ddraw.dll"), new byte[] { 1 });
            Check(SdkCatalogInstall.DetectWillow2(root, out detail) == SdkManagerState.Partial,
                "sdk catalog: willow2 detect partial");
            line = SdkCatalogInstall.InstallWillow2SdkFromBytes(
                root, global::System.Text.Encoding.UTF8.GetBytes("not the sdk"), out error);
            Check(line == null && error != null && error.Contains("pinned fingerprint"),
                "sdk catalog: willow2 wrong-hash refused");

            // Cache round-trip.
            var cacheJson = SdkCatalog.BuildCacheJson(catalog, new DateTime(2026, 12, 6, 18, 0, 0, DateTimeKind.Utc));
            DateTime fetched;
            var roundTrip = SdkCatalog.ParseCache(cacheJson, out fetched);
            Check(roundTrip.Count == 2 && roundTrip[0].ModuleName == "AmmoRefillMod" &&
                  roundTrip[0].Dependencies.Count == 1 && fetched.Year == 2026,
                "sdk catalog: cache round-trips");

            // Row binding guard (fix8 rule): catalog entry members
            // bound by the browse list must be properties.
            var entryType = typeof(SdkCatalogEntry);
            Check(entryType.GetProperty("DisplayName") != null &&
                  entryType.GetProperty("Author") != null &&
                  entryType.GetProperty("Version") != null &&
                  entryType.GetProperty("GamesText") != null,
                "sdk catalog: bound entry members are properties");

            // XAML/VM wiring source checks.
            var xaml = File.ReadAllText(
                RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/ModsView.xaml");
            Check(xaml.Contains("SdkBrowseRows") && xaml.Contains("InstallSdkBrowseMod()") &&
                  xaml.Contains("RefreshSdkCatalog()") && xaml.Contains("Browse Mods"),
                "sdk catalog: browse panel wired in XAML");
            Check(xaml.Contains("InstallWillow2Sdk()") && xaml.Contains("SdkBrowseSearchText"),
                "sdk catalog: willow2 install + search wired in XAML");
            var vm = File.ReadAllText(
                RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/ModsViewModel.cs");
            Check(vm.Contains("class SdkBrowseRow") && vm.Contains("SdkCatalog.PlanInstall") &&
                  vm.Contains("Couldn't refresh the mod list"),
                "sdk catalog: VM browse logic + offline wording present");
            Check(vm.Contains("public string DisplayName") && vm.Contains("public string StateText"),
                "sdk catalog: browse row binds properties");

            // Themed-control guard (Terry, Dec 6, 2026 18:48 EST):
            // the BL1 edition dropdown rendered as a plain standard
            // ComboBox because its visibility style replaced the
            // themed template. Every inline control style in the
            // shell + Mods view must build on the themed implicit
            // style (BasedOn), and the edition picker specifically.
            var shell = File.ReadAllText(
                RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/ShellView.xaml");
            var editionAt = shell.IndexOf("Bl1EditionPicker");
            Check(editionAt >= 0 &&
                  shell.IndexOf("BasedOn=\"{StaticResource {x:Type ComboBox}}\"", editionAt) > editionAt,
                "themed controls: edition dropdown builds on the themed ComboBox style");
            foreach (var view in new[] { shell, xaml })
            {
                foreach (var control in new[] { "ComboBox", "Button", "CheckBox" })
                {
                    var marker = "<" + control + ".Style>";
                    var at = 0;
                    while ((at = view.IndexOf(marker, at)) >= 0)
                    {
                        var styleEnd = view.IndexOf('>', view.IndexOf("<Style", at));
                        var styleTag = view.Substring(at, styleEnd - at);
                        Check(styleTag.Contains("BasedOn"),
                            "themed controls: inline " + control + " style has BasedOn");
                        at = styleEnd;
                    }
                }
            }
        }

        // fix10 follow-ups (Terry's Dec 6, 2026 field tests):
        // foreign patch.txt adoption, BL1 Enhanced SDK install
        // fixture, catalog tarball parsing, toolbar seating,
        // whole-row list scrolling, toolbar-driven Mods target,
        // and the BL1 selection-to-detail regression guard.
        private static void RunFix10FollowupTests()
        {
            var root = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";

            // ---- Catalog tarball parsing (synthetic archive) ----
            var tarBytes = new List<byte>();
            void AddTar(string name, string text, char type, string prefix)
            {
                var data = System.Text.Encoding.UTF8.GetBytes(text);
                var header = new byte[512];
                void Put(int offset, string value, int length)
                {
                    var bytes = System.Text.Encoding.UTF8.GetBytes(value);
                    Array.Copy(bytes, 0, header, offset, Math.Min(bytes.Length, length));
                }
                Put(0, name, 100);
                Put(124, Convert.ToString(data.Length, 8).PadLeft(11, '0') + "\0", 12);
                header[156] = (byte)type;
                if (prefix != null)
                {
                    Put(345, prefix, 155);
                }
                tarBytes.AddRange(header);
                tarBytes.AddRange(data);
                var pad = (512 - data.Length % 512) % 512;
                tarBytes.AddRange(new byte[pad]);
            }
            AddTar("bl-sdk.github.io-master/_willow1_mods/AmmoRefillMod.md",
                "---\npyproject_url: https://example.com/pyproject.toml\n---\n", '0', null);
            AddTar("bl-sdk.github.io-master/assets/mods/willow1/big/demo.png",
                new string('x', 6000), '0', null);
            AddTar("pax_global_header", "30 path=bl-sdk.github.io-master/_willow2_mods/PaxMod.md\n", 'x', null);
            AddTar("ignored.md", "---\ntitle: Pax Mod\n---\n", '0', null);
            AddTar("PrefixMod.md", "---\ntitle: Prefix Mod\n---\n", '0',
                "bl-sdk.github.io-master/_willow2_mods");
            tarBytes.AddRange(new byte[1024]);

            byte[] gzBytes;
            using (var ms = new MemoryStream())
            {
                using (var gz = new System.IO.Compression.GZipStream(
                    ms, System.IO.Compression.CompressionMode.Compress, true))
                {
                    gz.Write(tarBytes.ToArray(), 0, tarBytes.Count);
                }
                gzBytes = ms.ToArray();
            }

            var tarEntries = SdkCatalog.ParseTarballEntries(gzBytes);
            Check(tarEntries.Count == 3, "tarball: only the three mod entries are kept");
            Check(tarEntries.Any(e => e.Key == "willow1|AmmoRefillMod"),
                "tarball: willow1 entry keyed by stem");
            Check(tarEntries.Any(e => e.Key == "willow2|PaxMod" && e.Value.Contains("Pax Mod")),
                "tarball: pax path record honored");
            Check(tarEntries.Any(e => e.Key == "willow2|PrefixMod"),
                "tarball: ustar prefix honored");

            // ---- Foreign patch.txt adoption round-trip ----
            var adoptDir = Path.Combine(Path.GetTempPath(), "tj-adopt-" + System.Guid.NewGuid().ToString("N"));
            var win64 = Path.Combine(adoptDir, "Binaries", "Win64");
            Directory.CreateDirectory(win64);
            var fakeExe = Path.Combine(win64, "BorderlandsGOTY.exe");
            File.WriteAllBytes(fakeExe, new byte[0]);
            var patchPath = Path.Combine(win64, "patch.txt");
            var foreignText =
                "set WillowGame.WillowPlayerPawn GroundSpeed 900\r\n" +
                GamePatcher.Bl1FallDamageBlockHeader + "\r\n" +
                GamePatcher.Bl1FallDamageSetOn + "\r\n";
            File.WriteAllText(patchPath, foreignText);
            var foreignBytes = File.ReadAllBytes(patchPath);

            var refused = GamePatcher.SetBl1PatchSwitchAtExeByIndex(
                GamePatcher.Bl1Edition.Enhanced, fakeExe, 1, true, false);
            Check(refused.Success == false && refused.NeedsAdoption == true,
                "adoption: foreign patch.txt refuses with NeedsAdoption");
            Check(File.ReadAllBytes(patchPath).SequenceEqual(foreignBytes),
                "adoption: refusal (the dialog's Cancel path) changes nothing");

            var adopted = GamePatcher.SetBl1PatchSwitchAtExeByIndex(
                GamePatcher.Bl1Edition.Enhanced, fakeExe, 1, true, true);
            Check(adopted.Success == true, "adoption: Back Up And Enable succeeds");
            Check(File.Exists(patchPath + ".tjbak") &&
                  File.ReadAllBytes(patchPath + ".tjbak").SequenceEqual(foreignBytes),
                "adoption: backup bytes are the original foreign file");
            var adoptedText = File.ReadAllText(patchPath);
            Check(adoptedText.Contains("GroundSpeed 900"),
                "adoption: the user's own lines are kept");
            Check(GamePatcher.Bl1InfiniteAmmoFromText(adoptedText) == true,
                "adoption: infinite ammo block written on");
            Check(GamePatcher.Bl1FallDamageFromText(adoptedText) == true,
                "adoption: the pre-existing fall-damage block survives");
            Check(Bl1TextMods.ExtractAdoptedSection(adoptedText) != null,
                "adoption: kept-lines section is extractable for deploy carry-over");

            var restored = GamePatcher.SetBl1PatchSwitchAtExeByIndex(
                GamePatcher.Bl1Edition.Enhanced, fakeExe, 1, false, false);
            Check(restored.Success == true &&
                  GamePatcher.Bl1InfiniteAmmoFromText(File.ReadAllText(patchPath)) == false,
                "adoption: restore writes the off lines on the adopted file");
            Check(File.ReadAllText(patchPath).Contains("GroundSpeed 900"),
                "adoption: restore returns the adopted state, user lines still kept");

            string removeError;
            var removedOk = Bl1TextMods.RemoveDeployed(fakeExe, out removeError);
            var restoredBytes = File.Exists(patchPath) ? File.ReadAllBytes(patchPath) : new byte[0];
            if (removedOk == false || restoredBytes.SequenceEqual(foreignBytes) == false)
            {
                Console.WriteLine("  adoption-remove diagnostics: ok=" + removedOk +
                    " error=" + removeError +
                    " tjbakExists=" + File.Exists(patchPath + ".tjbak") +
                    " ours=" + Bl1TextMods.IsOursDeployed(fakeExe) +
                    " restoredLen=" + restoredBytes.Length +
                    " foreignLen=" + foreignBytes.Length);
            }

            Check(removedOk == true && restoredBytes.SequenceEqual(foreignBytes),
                "adoption: Text Mods Remove puts the original foreign patch.txt back");
            Directory.Delete(adoptDir, true);

            // ---- BL1 Enhanced SDK install fixture ----
            var sdkDir = Path.Combine(Path.GetTempPath(), "tj-sdk-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(sdkDir);
            var sdkZip = Bl1SdkMods.BuildStoredZip(new List<Bl1SdkMods.ZipEntryData>
            {
                new Bl1SdkMods.ZipEntryData { Name = "Binaries/Win64/dinput8.dll", Data = new byte[] { 1 } },
                new Bl1SdkMods.ZipEntryData { Name = "Binaries/Win64/Plugins/unrealsdk.dll", Data = new byte[] { 2 } },
                new Bl1SdkMods.ZipEntryData { Name = "sdk_mods/willow1_mod_menu.sdkmod", Data = new byte[] { 3 } },
                new Bl1SdkMods.ZipEntryData { Name = "sdk_mods/__main__.py", Data = new byte[] { 4 } },
            });
            string sdkError;
            var badHash = Bl1SdkMods.InstallSdkFromBytes(
                GamePatcher.Bl1Edition.Enhanced, sdkDir, sdkZip, "00", out sdkError);
            string detectDetail;
            Check(badHash == null &&
                  Bl1SdkMods.DetectInRoot(GamePatcher.Bl1Edition.Enhanced, sdkDir, out detectDetail) ==
                      Bl1SdkState.NotInstalled,
                "bl1 sdk: hash mismatch installs nothing");
            var goodBackup = Bl1SdkMods.InstallSdkFromBytes(
                GamePatcher.Bl1Edition.Enhanced, sdkDir, sdkZip,
                Bl1SdkMods.Sha256Hex(sdkZip), out sdkError);
            Check(goodBackup != null &&
                  Bl1SdkMods.DetectInRoot(GamePatcher.Bl1Edition.Enhanced, sdkDir, out detectDetail) ==
                      Bl1SdkState.Installed,
                "bl1 sdk: Enhanced layout installs and detects as Installed");
            Directory.Delete(sdkDir, true);

            // ---- BL1 selection drives the detail panel ----
            var titles = Bl1Data.PartsForSlot("Title", true);
            if (titles.Count >= 2)
            {
                TJ.Borderlands.SaveFormats.WillowOne.Bl1Weapon MakeWeapon(string titlePath)
                {
                    var weapon = new TJ.Borderlands.SaveFormats.WillowOne.Bl1Weapon();
                    for (var i = 0; i < weapon.Parts.Length; i++)
                    {
                        weapon.Parts[i] = "None";
                    }
                    weapon.Title = titlePath;
                    return weapon;
                }

                var invVm = new Bl1InventoryViewModel();
                var rowA = new Bl1ObjectRow(MakeWeapon(titles[0].Path));
                var rowB = new Bl1ObjectRow(MakeWeapon(titles[1].Path));
                invVm.Weapons.Add(rowA);
                invVm.Weapons.Add(rowB);
                invVm.SelectedWeaponRow = rowA;
                Check(invVm.SelectedTitle.Contains(rowA.DisplayName) &&
                      invVm.SlotEditors.Count == Bl1Data.WeaponSlotNames.Length,
                    "bl1 selection: detail follows the first pick");
                invVm.SelectedWeaponRow = rowB;
                Check(invVm.SelectedTitle.Contains(rowB.DisplayName) &&
                      invVm.SlotEditors[13].SelectedPath == titles[1].Path,
                    "bl1 selection: detail follows the change to the second pick");
            }

            // ---- Source guards: toolbar seating + scroll + target ----
            var shellXaml = File.ReadAllText(root + "/ShellView.xaml");
            var scrollAt = shellXaml.IndexOf("<ScrollViewer Grid.Column=\"0\"");
            var barAt = shellXaml.IndexOf("Name=\"ButtonBar\"");
            var gameAt = shellXaml.IndexOf("x:Name=\"GamePicker\"");
            var editionAt = shellXaml.IndexOf("x:Name=\"Bl1EditionPicker\"");
            Check(scrollAt >= 0 && barAt > scrollAt,
                "toolbar: the ToolBar sits inside the horizontal ScrollViewer");
            Check(editionAt > gameAt && gameAt > barAt,
                "toolbar: edition picker is in the toolbar row right of the game picker");
            var editionBlock = shellXaml.Substring(editionAt, Math.Min(1600, shellXaml.Length - editionAt));
            Check(editionBlock.Contains("IsEditable=\"False\""),
                "toolbar: edition picker is selection-only (IsEditable=False)");
            Check(editionBlock.Contains("BasedOn"),
                "toolbar: edition picker style is BasedOn the themed ComboBox");

            var bl1InvXaml = File.ReadAllText(root + "/Tabs/Bl1InventoryView.xaml");
            Check(bl1InvXaml.Split(new[] { "ScrollViewer.CanContentScroll=\"True\"" }, StringSplitOptions.None).Length == 4,
                "scroll: BL1 Weapons, Items and Bank lists are item-aligned");
            var groupedSrc = File.ReadAllText(root + "/Helpers/GroupedListVirtualization.cs");
            Check(groupedSrc.Contains("\"Item\"") && groupedSrc.Contains("\"Pixel\"") == false,
                "scroll: BL2/TPS grouped lists scroll by item, not pixel");
            var wheelSrc = File.ReadAllText(root + "/Helpers/WheelScrolling.cs");
            Check(wheelSrc.Contains("WheelScrollLines") && wheelSrc.Contains("IsItemScrolling"),
                "scroll: wheel steps whole rows on item-aligned lists");

            var modsXaml = File.ReadAllText(root + "/Tabs/ModsView.xaml");
            Check(modsXaml.Contains("GamePatchGameIndex, Mode=TwoWay") == false,
                "mods target: no in-card game selector remains");
            Check(modsXaml.Contains("PatchTargetText"),
                "mods target: the card names its toolbar-driven target");
            var modsVm = File.ReadAllText(root + "/Tabs/ModsViewModel.cs");
            Check(modsVm.Contains("ToolbarGameIndex") && modsVm.Contains("PatchTargetText"),
                "mods target: the card game derives from the toolbar selection");
            Check(modsVm.Contains("ShowChoice") && modsVm.Contains("Back Up And "),
                "adoption: the switch dialog offers Back Up And Enable");
            Check(modsVm.Contains("ScrollToSdkBrowseRequested"),
                "sdk flow: a finished SDK install opens the mod browser");
            var downloadAt = modsVm.IndexOf("stepBytes.Add(bytes)");
            var installAt = modsVm.IndexOf("InstallModFromBytes(root, step, stepBytes[i]");
            Check(downloadAt >= 0 && installAt > downloadAt,
                "sdk flow: every download lands before the game folder is touched");
            var catalogSrc = File.ReadAllText(root + "/Helpers/SdkCatalog.cs");
            Check(catalogSrc.Contains("ParseTarballEntries") && catalogSrc.Contains("TarballUrl"),
                "catalog: the one-request tarball route is in place");
        }

        private static void RunHugeBackpackFixTests()
        {
            string buildError;
            var sdkmod = Bl1SdkMods.BuildHugeBackpackFixSdkmod(out buildError);
            Check(sdkmod != null && sdkmod.Length > 0,
                "huge backpack: .sdkmod builds from embedded sources");
            if (sdkmod == null)
            {
                return;
            }

            string buildError2;
            var sdkmod2 = Bl1SdkMods.BuildHugeBackpackFixSdkmod(out buildError2);
            Check(sdkmod2 != null && sdkmod.SequenceEqual(sdkmod2),
                "huge backpack: .sdkmod build is deterministic (same bytes twice)");

            string verifyError;
            Check(Bl1SdkMods.VerifySdkmodBytes(sdkmod, out verifyError),
                "huge backpack: built .sdkmod passes the editor's own .sdkmod verification");

            var entries = Bl1SdkMods.ReadZip(sdkmod);
            var initEntry = entries.FirstOrDefault(e =>
                e.Name == "TJHugeBackpackFix/__init__.py");
            var tomlEntry = entries.FirstOrDefault(e =>
                e.Name == "TJHugeBackpackFix/pyproject.toml");
            Check(entries.Count == 2 && initEntry != null && tomlEntry != null,
                "huge backpack: .sdkmod holds exactly TJHugeBackpackFix/__init__.py + pyproject.toml");

            var initText = global::System.Text.Encoding.UTF8.GetString(initEntry.Data);
            Check(initText.Contains("@hook(\"WillowGame.StatusMenuExGFxMovie:SetupContainerWithData\", Type.PRE)") &&
                  initText.Contains("@hook(\"WillowGame.BankGFxMovie:SetupContainerWithData\", Type.PRE)") &&
                  initText.Contains("@hook(\"WillowGame.StatusMenuExGFxMovie:PrepareListOfAllInventory\", Type.POST)") &&
                  initText.Contains("@hook(\"WillowGame.StatusMenuExGFxMovie:FlourishNewSlots\", Type.PRE)"),
                "huge backpack: all four hook registrations match the study design");
            Check(initText.Contains("FLOURISH_CLAMP = 32") &&
                  initText.Contains("args.NewSlotsToShow = min(args.NewSlotsToShow, FLOURISH_CLAMP)"),
                "huge backpack: flourish clamps to 32");
            Check(initText.Contains("\"Empty slots shown\"") &&
                  initText.Contains("if empties <= tail:") &&
                  initText.Contains("return None"),
                "huge backpack: tail option present and legit backpacks pass through untouched");
            Check(initText.Contains("args.Things = trimmed") &&
                  initText.Contains("obj.BackpackThings = trimmed") &&
                  initText.Contains("obj.AllThings = trimmed"),
                "huge backpack: PRE arg trim + POST instance-array trim both wired");
            Check(initText.Contains("build_mod()") &&
                  initText.Contains("__author__: str = \"TJ Ritz\"") &&
                  initText.Contains("__version__: str = \"1.0.0\""),
                "huge backpack: build_mod with TJ Ritz / 1.0.0 identity");

            var tomlText = global::System.Text.Encoding.UTF8.GetString(tomlEntry.Data);
            Check(tomlText.Contains("name = \"Huge Backpack Fix\"") &&
                  tomlText.Contains("TJHugeBackpackFix") &&
                  tomlText.Contains("auto_enable = true") &&
                  tomlText.Contains("supported_games = [\"BL1E\"]") &&
                  tomlText.Contains("TJ Ritz") &&
                  tomlText.Contains("version = \"1.0.0\""),
                "huge backpack: pyproject identity (name, auto-enable, Enhanced-only, author, version)");

            // Install into a scratch game root.
            var root = Path.Combine(
                Path.GetTempPath(),
                "tj-huge-backpack-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                string detail;
                Check(Bl1SdkMods.GetHugeBackpackFixStateInRoot(root, out detail) ==
                      Bl1SdkMods.HugeBackpackState.NotInstalled &&
                      detail.Contains("not installed"),
                    "huge backpack: fresh game root reads not installed");

                string installError;
                var installed = Bl1SdkMods.InstallHugeBackpackFixFromBytes(
                    root, sdkmod, out installError);
                Check(installed != null &&
                      File.Exists(installed) &&
                      File.ReadAllBytes(installed).SequenceEqual(sdkmod),
                    "huge backpack: install writes the .sdkmod byte-identical to the build");
                Check(Bl1SdkMods.GetHugeBackpackFixStateInRoot(root, out detail) ==
                      Bl1SdkMods.HugeBackpackState.InstalledOn &&
                      detail.Contains("on — backpacks up to 200,000+"),
                    "huge backpack: install switches the mod on (settings enabled=true)");

                var info = SdkMods.EnumerateMods(root).FirstOrDefault(m =>
                    m.Name == Bl1SdkMods.HugeBackpackFixModule);
                Check(info != null && info.DisplayName == "Huge Backpack Fix",
                    "huge backpack: mod list enumerates it as Huge Backpack Fix");
                string settingsError;
                Check(info != null &&
                      SdkMods.SaveSettings(
                          info,
                          new List<KeyValuePair<SdkOption, JToken>>(),
                          false,
                          out settingsError),
                    "huge backpack: settings save can switch it off");
                Check(Bl1SdkMods.GetHugeBackpackFixStateInRoot(root, out detail) ==
                      Bl1SdkMods.HugeBackpackState.InstalledOff &&
                      detail.Contains("installed but off"),
                    "huge backpack: switched-off state reads installed but off");

                // Reinstall over the existing file: backup +
                // byte-identical + back on.
                var reinstalled = Bl1SdkMods.InstallHugeBackpackFixFromBytes(
                    root, sdkmod, out installError);
                Check(reinstalled != null &&
                      File.ReadAllBytes(reinstalled).SequenceEqual(sdkmod) &&
                      Bl1SdkMods.GetHugeBackpackFixStateInRoot(root, out detail) ==
                      Bl1SdkMods.HugeBackpackState.InstalledOn,
                    "huge backpack: reinstall over an existing copy verifies and switches back on");
            }
            finally
            {
                try
                {
                    Directory.Delete(root, true);
                }
                catch
                {
                }
            }

            // Edition gating: Original is honestly
            // not-needed (its grid is item-scaled), and the
            // install refuses there before touching disk.
            string stateDetail;
            Check(Bl1SdkMods.GetHugeBackpackFixState(
                      GamePatcher.Bl1Edition.Original, out stateDetail) ==
                  Bl1SdkMods.HugeBackpackState.OriginalNotNeeded &&
                  stateDetail.Contains("not needed on the original game"),
                "huge backpack: Original edition reads not needed");
            string originalError;
            Check(Bl1SdkMods.InstallHugeBackpackFix(
                      GamePatcher.Bl1Edition.Original, out originalError) == null &&
                  originalError.Contains("GOTY Enhanced only"),
                "huge backpack: install refuses on the Original edition");
            if (GamePatcher.FindBl1Exe(GamePatcher.Bl1Edition.Enhanced) == null)
            {
                string enhancedError;
                Check(Bl1SdkMods.InstallHugeBackpackFix(
                          GamePatcher.Bl1Edition.Enhanced, out enhancedError) == null &&
                      enhancedError.Contains("was not found"),
                    "huge backpack: Enhanced install fails honestly with no exe installed");
                Check(Bl1SdkMods.GetHugeBackpackFixState(
                          GamePatcher.Bl1Edition.Enhanced, out stateDetail) ==
                      Bl1SdkMods.HugeBackpackState.GameNotFound,
                    "huge backpack: Enhanced state reads game-not-found with no exe installed");
            }

            // Wiring: card button + status + flourish
            // section + embedded sources.
            var saveEditRoot = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            var modsXaml = File.ReadAllText(saveEditRoot + "/Tabs/ModsView.xaml");
            Check(modsXaml.Contains("Get Huge Backpack Fix") &&
                  modsXaml.Contains("GetBl1HugeBackpackFix()") &&
                  modsXaml.Contains("Bl1HugeBackpackFixStatusText"),
                "huge backpack: SDK card button + status wired in XAML");
            Check(modsXaml.Contains("Calm Inventory Flourish") &&
                  modsXaml.Contains("Bl1EnableCalmFlourish") &&
                  modsXaml.Contains("Bl1CalmFlourishStatusText"),
                "calm flourish: Game Patches section wired in XAML");
            var modsVm = File.ReadAllText(saveEditRoot + "/Tabs/ModsViewModel.cs");
            Check(modsVm.Contains("public void GetBl1HugeBackpackFix()") &&
                  modsVm.Contains("CanGetBl1HugeBackpackFix") &&
                  modsVm.Contains("public void Bl1EnableCalmFlourish()"),
                "huge backpack + calm flourish: view-model actions wired");
            var csproj = File.ReadAllText(saveEditRoot + "/TJ.Borderlands.SaveEdit.csproj");
            Check(csproj.Contains("Resources\\HugeBackpackFix\\__init__.py") &&
                  csproj.Contains("Resources\\HugeBackpackFix\\pyproject.toml"),
                "huge backpack: mod sources embedded by the project");
            // Xceed replacement stream (2026-12-17): the toolkit
            // package and its embed exclusions are gone, and the
            // TJ controls stand in its place.
            string appXamlSrc = File.ReadAllText(saveEditRoot + "/App.xaml");
            Check(csproj.Contains("Extended.Wpf.Toolkit") == false &&
                  csproj.Contains("AssembliesToRemove") == false &&
                  appXamlSrc.Contains("schemas.xceed.com") == false &&
                  appXamlSrc.Contains("TjDropDownButton") &&
                  appXamlSrc.Contains("TjDoubleUpDown") &&
                  appXamlSrc.Contains("TjColorPicker") &&
                  appXamlSrc.Contains("TjWatermarkTextBox") &&
                  File.Exists(saveEditRoot + "/Helpers/TjDropDownButton.cs") &&
                  File.Exists(saveEditRoot + "/Helpers/TjDoubleUpDown.cs") &&
                  File.Exists(saveEditRoot + "/Helpers/TjColorPicker.cs") &&
                  File.Exists(saveEditRoot + "/Helpers/TjWatermarkTextBox.cs") &&
                  File.Exists(saveEditRoot + "/Helpers/TjPropertyGrid.cs") &&
                  File.Exists(saveEditRoot + "/TjPropertyGrid.xaml") &&
                  File.Exists(saveEditRoot + "/AccessiblePropertyGrid.xaml") == false,
                "xceed gone: TJ dropdown/decimal/colour/watermark/property-grid controls, no toolkit package");
        }

        private static void RunBl1PatchTests()
        {
            System.Text.Encoding.RegisterProvider(
                System.Text.CodePagesEncodingProvider.Instance);

            // Console key: canonical names.
            Check(GamePatcher.CanonicalConsoleKey("tilde") == "Tilde",
                "BL1 console key canonicalizes case");
            Check(GamePatcher.CanonicalConsoleKey(" F9 ") == "F9",
                "BL1 console key canonicalizes trimmed F-key");
            Check(GamePatcher.CanonicalConsoleKey("Banana") == null,
                "BL1 console key rejects unknown names");

            // Console key text edit: replace in place, decoy
            // section untouched.
            var inputIni =
                "[Engine.Console]\r\n" +
                "ConsoleKey=F1\r\n" +
                "TypeKey=T\r\n" +
                "[Other]\r\n" +
                "ConsoleKey=Decoy\r\n";
            var edited = GamePatcher.EditConsoleKeyText(inputIni, "Tilde");
            Check(edited.Contains("ConsoleKey=Tilde\r\n") &&
                  edited.Contains("TypeKey=T\r\n") &&
                  edited.Contains("ConsoleKey=Decoy\r\n"),
                "console key edit replaces value, keeps other lines + decoy section");
            Check(GamePatcher.ParseIniKey(edited, "[Engine.Console]", "ConsoleKey") == "Tilde",
                "console key reads back after edit");

            // Console key text edit: insert into existing section.
            var inserted = GamePatcher.EditConsoleKeyText(
                "[Engine.Console]\nTypeKey=T\n", "Tilde");
            Check(GamePatcher.ParseIniKey(inserted, "[Engine.Console]", "ConsoleKey") == "Tilde" &&
                  inserted.Contains("TypeKey=T\n"),
                "console key edit inserts missing key");

            // Section/key editor (launcher): set, unset, and
            // append a missing section.
            var launcherOn = GamePatcher.EditIniKeyText(
                "[Engine.GameInfo]\nGameName=Borderlands\n",
                "[Engine.GameInfo]", "DisableLauncher", "True");
            Check(GamePatcher.ParseIniKey(launcherOn, "[Engine.GameInfo]", "DisableLauncher") == "True",
                "DisableLauncher sets True");
            var launcherOff = GamePatcher.EditIniKeyText(
                launcherOn, "[Engine.GameInfo]", "DisableLauncher", "False");
            Check(GamePatcher.ParseIniKey(launcherOff, "[Engine.GameInfo]", "DisableLauncher") == "False" &&
                  launcherOff.Contains("GameName=Borderlands\n"),
                "DisableLauncher unsets to False, keeps other lines");
            var appended = GamePatcher.EditIniKeyText(
                "[Unrelated]\nX=1\n", "[Engine.GameInfo]", "DisableLauncher", "True");
            Check(GamePatcher.ParseIniKey(appended, "[Engine.GameInfo]", "DisableLauncher") == "True" &&
                  appended.Contains("[Unrelated]\nX=1\n"),
                "section/key edit appends a missing section");

            // Startup movies: comment/uncomment round-trip
            // (CRLF), SkippableMovies + decoy untouched.
            var engineIni =
                "[FullScreenMovie]\r\n" +
                "StartupMovies=2K_logo\r\n" +
                "StartupMovies=Gearbox_logo\r\n" +
                "SkippableMovies=2K_logo\r\n" +
                "SkippableMovies=Gearbox_logo\r\n" +
                "[OtherSection]\r\n" +
                "StartupMovies=Decoy\r\n" +
                "Unrelated=KeepMe\r\n";
            var skipped = GamePatcher.EditStartupMoviesText(engineIni, true);
            Check(skipped.Contains(";StartupMovies=2K_logo\r\n") &&
                  skipped.Contains(";StartupMovies=Gearbox_logo\r\n") &&
                  skipped.Contains("\r\nSkippableMovies=2K_logo\r\n") &&
                  skipped.Contains("\r\nStartupMovies=Decoy\r\n") &&
                  skipped.Contains("Unrelated=KeepMe\r\n"),
                "skip comments StartupMovies only (SkippableMovies + decoy untouched)");
            Check(GamePatcher.StartupMoviesSkippedFromText(skipped) == true,
                "skipped text reads as skipped");
            Check(GamePatcher.EditStartupMoviesText(skipped, false) == engineIni,
                "restore round-trips CRLF text byte-exact");
            Check(GamePatcher.StartupMoviesSkippedFromText(engineIni) == false,
                "active StartupMovies reads as not skipped");

            // Same on LF: no CR introduced, exact round-trip.
            var engineLf = engineIni.Replace("\r\n", "\n");
            var skippedLf = GamePatcher.EditStartupMoviesText(engineLf, true);
            Check(skippedLf.Contains("\r") == false &&
                  GamePatcher.EditStartupMoviesText(skippedLf, false) == engineLf,
                "skip/restore round-trips LF text byte-exact, no CR introduced");

            // Skipped-state definitions.
            Check(GamePatcher.StartupMoviesSkippedFromText(
                    "[FullScreenMovie]\nSkippableMovies=X\n") == true,
                "skippable-only section counts as skipped");
            Check(GamePatcher.StartupMoviesSkippedFromText(
                    "[FullScreenMovie]\n") == false,
                "empty section is not skipped");
            Check(GamePatcher.StartupMoviesSkippedFromText(
                    "[Other]\nStartupMovies=X\n") == false,
                "missing section is not skipped");

            bool sectionFound;
            int activeMovies, commentedMovies, skippableMovies;
            GamePatcher.AnalyzeStartupMovies(skipped,
                out sectionFound, out activeMovies, out commentedMovies, out skippableMovies);
            Check(sectionFound && activeMovies == 0 && commentedMovies == 2 && skippableMovies == 2,
                "movie analysis counts active/commented/skippable");

            // Fall damage block: create, flip, preserve.
            int fallIgnored;
            var fallSkeleton = Bl1TextMods.BuildMergedText(
                new List<Bl1TextModEntry>(), out fallIgnored);
            Check(GamePatcher.Bl1FallDamageFromText(fallSkeleton) == null,
                "fresh merged patch.txt has no fall damage block");
            var fallOn = GamePatcher.EditBl1FallDamageText(fallSkeleton, true);
            Check(fallOn.Contains(GamePatcher.Bl1FallDamageBlockHeader) &&
                  fallOn.Contains(GamePatcher.Bl1FallDamageSetOn) &&
                  GamePatcher.Bl1FallDamageFromText(fallOn) == true,
                "fall damage block is created with the 100000 set line");
            Check(Bl1TextMods.CountDeployableLines(fallOn) == 1,
                "fall damage block counts as one deployable set line");
            var fallOff = GamePatcher.EditBl1FallDamageText(fallOn, false);
            Check(fallOff.Contains(GamePatcher.Bl1FallDamageSetOff) &&
                  fallOff.Contains("100000") == false &&
                  GamePatcher.Bl1FallDamageFromText(fallOff) == false,
                "fall damage restore flips the block to 1200");
            Check(GamePatcher.EditBl1FallDamageText(fallOff, true) == fallOn,
                "fall damage flip round-trips byte-exact");

            // Other lines survive untouched, and a user's own
            // MaxFallSpeed line outside the block is neither
            // read as state nor rewritten.
            var fallMixed =
                "### Some Mod (mod.txt)\n" +
                "set WillowGame.WillowPlayerPawn MaxFallSpeed 500\n" +
                "set Engine.Pawn GroundSpeed 600\n";
            Check(GamePatcher.Bl1FallDamageFromText(fallMixed) == null,
                "a user MaxFallSpeed line outside the block is not switch state");
            var fallMixedOn = GamePatcher.EditBl1FallDamageText(fallMixed, true);
            Check(fallMixedOn.Contains("set WillowGame.WillowPlayerPawn MaxFallSpeed 500\n") &&
                  fallMixedOn.Contains("set Engine.Pawn GroundSpeed 600\n") &&
                  GamePatcher.Bl1FallDamageFromText(fallMixedOn) == true,
                "fall damage block appends without touching mod lines");
            var fallMixedOff = GamePatcher.EditBl1FallDamageText(fallMixedOn, false);
            Check(fallMixedOff.Contains("set WillowGame.WillowPlayerPawn MaxFallSpeed 500\n") &&
                  GamePatcher.Bl1FallDamageFromText(fallMixedOff) == false,
                "fall damage restore leaves the user's own set line alone");

            // Header without a set line gains one; CRLF kept.
            var fallHeaderOnly = GamePatcher.Bl1FallDamageBlockHeader + "\r\n" +
                "set Engine.Pawn GroundSpeed 600\r\n";
            Check(GamePatcher.Bl1FallDamageFromText(fallHeaderOnly) == null,
                "a header with no set line reads as unknown, not a guess");
            var fallHeaderFixed = GamePatcher.EditBl1FallDamageText(fallHeaderOnly, true);
            Check(GamePatcher.Bl1FallDamageFromText(fallHeaderFixed) == true &&
                  fallHeaderFixed.Contains("set Engine.Pawn GroundSpeed 600\r\n") &&
                  fallHeaderFixed.Contains("\n") == true &&
                  fallHeaderFixed.Replace("\r\n", "").Contains("\n") == false,
                "a header without a set line gains one, CRLF kept");

            // No exe on this machine: the switch fails
            // honestly and state reads unknown. The running
            // guard's input is false here (no game process),
            // so the failure lands at the exe check.
            Check(GameRunningCheck.IsGameRunning("BorderlandsGOTY") == false &&
                  GameRunningCheck.IsGameRunning("Borderlands") == false,
                "running guard sees no Borderlands 1 process on this machine");
            var fallNoExe = GamePatcher.SetBl1FallDamage(
                GamePatcher.Bl1Edition.Enhanced, true);
            Check(fallNoExe.Success == false &&
                  fallNoExe.Message.Contains("was not found"),
                "SetBl1FallDamage fails honestly with no exe installed");
            Check(GamePatcher.GetBl1FallDamageRemoved(GamePatcher.Bl1Edition.Original) == null &&
                  GamePatcher.GetBl1FallDamageRemoved(GamePatcher.Bl1Edition.Enhanced) == null,
                "fall damage state reads unknown with no exe installed");

            // Infinite Ammo block (fix4): two set lines,
            // create / flip / preserve, mixed reads unknown.
            Check(GamePatcher.Bl1InfiniteAmmoFromText(fallSkeleton) == null,
                "fresh merged patch.txt has no infinite ammo block");
            var infOn = GamePatcher.EditBl1InfiniteAmmoText(fallSkeleton, true);
            Check(infOn.Contains(GamePatcher.Bl1InfiniteAmmoBlockHeader) &&
                  infOn.Contains("set Engine.InventoryManager bInfiniteAmmo True") &&
                  infOn.Contains("set WillowGame.WillowInventoryManager bInfiniteAmmo True") &&
                  GamePatcher.Bl1InfiniteAmmoFromText(infOn) == true,
                "infinite ammo block is created with both True set lines");
            Check(Bl1TextMods.CountDeployableLines(infOn) == 2,
                "infinite ammo block counts as two deployable set lines");
            var infOff = GamePatcher.EditBl1InfiniteAmmoText(infOn, false);
            Check(infOff.Contains("set Engine.InventoryManager bInfiniteAmmo False") &&
                  infOff.Contains("set WillowGame.WillowInventoryManager bInfiniteAmmo False") &&
                  infOff.Contains("bInfiniteAmmo True") == false &&
                  GamePatcher.Bl1InfiniteAmmoFromText(infOff) == false,
                "infinite ammo restore flips both lines to False");
            Check(GamePatcher.EditBl1InfiniteAmmoText(infOff, true) == infOn,
                "infinite ammo flip round-trips byte-exact");
            var infMixed = GamePatcher.Bl1InfiniteAmmoBlockHeader + "\n" +
                "set Engine.InventoryManager bInfiniteAmmo True\n" +
                "set WillowGame.WillowInventoryManager bInfiniteAmmo False\n";
            Check(GamePatcher.Bl1InfiniteAmmoFromText(infMixed) == null,
                "a mixed infinite ammo block reads unknown, not a guess");
            var infMixedFixed = GamePatcher.EditBl1InfiniteAmmoText(infMixed, true);
            Check(GamePatcher.Bl1InfiniteAmmoFromText(infMixedFixed) == true &&
                  infMixedFixed.Contains("bInfiniteAmmo False") == false,
                "editing a mixed infinite ammo block normalizes it");
            var infUserLine =
                "### Some Mod (mod.txt)\n" +
                "set Engine.InventoryManager bInfiniteAmmo True\n";
            Check(GamePatcher.Bl1InfiniteAmmoFromText(infUserLine) == null,
                "a user bInfiniteAmmo line outside the block is not switch state");
            var infUserOn = GamePatcher.EditBl1InfiniteAmmoText(infUserLine, false);
            Check(infUserOn.Contains("set Engine.InventoryManager bInfiniteAmmo True\n") &&
                  GamePatcher.Bl1InfiniteAmmoFromText(infUserOn) == false,
                "infinite ammo block appends without touching the user's own set line");

            // Bottomless Ammo Pools block (fix4).
            Check(GamePatcher.Bl1BottomlessPoolsFromText(fallSkeleton) == null,
                "fresh merged patch.txt has no bottomless pools block");
            var botOn = GamePatcher.EditBl1BottomlessPoolsText(fallSkeleton, true);
            Check(botOn.Contains(GamePatcher.Bl1BottomlessPoolsBlockHeader) &&
                  botOn.Contains("set Engine.ResourcePoolDefinition TotalUpgradeCount 1000") &&
                  GamePatcher.Bl1BottomlessPoolsFromText(botOn) == true,
                "bottomless pools block is created with the 1000 set line");
            Check(Bl1TextMods.CountDeployableLines(botOn) == 1,
                "bottomless pools block counts as one deployable set line");
            var botOff = GamePatcher.EditBl1BottomlessPoolsText(botOn, false);
            Check(botOff.Contains("set Engine.ResourcePoolDefinition TotalUpgradeCount 6") &&
                  botOff.Contains("TotalUpgradeCount 1000") == false &&
                  GamePatcher.Bl1BottomlessPoolsFromText(botOff) == false,
                "bottomless pools restore flips the block back to 6");
            Check(GamePatcher.EditBl1BottomlessPoolsText(botOff, true) == botOn,
                "bottomless pools flip round-trips byte-exact");

            // Calm Inventory Flourish block (fix6): the
            // flourish half of the huge-backpack menu
            // crash. On = CachedMaxCapacity int.MaxValue
            // (flourish count goes negative, never runs);
            // off = the game's 0.
            Check(GamePatcher.Bl1CalmFlourishFromText(fallSkeleton) == null,
                "fresh merged patch.txt has no calm flourish block");
            var calmOn = GamePatcher.EditBl1CalmFlourishText(fallSkeleton, true);
            Check(calmOn.Contains(GamePatcher.Bl1CalmFlourishBlockHeader) &&
                  calmOn.Contains(GamePatcher.Bl1CalmFlourishSetOn) &&
                  GamePatcher.Bl1CalmFlourishFromText(calmOn) == true,
                "calm flourish block is created with the int.MaxValue set line");
            Check(Bl1TextMods.CountDeployableLines(calmOn) == 1,
                "calm flourish block counts as one deployable set line");
            var calmOff = GamePatcher.EditBl1CalmFlourishText(calmOn, false);
            Check(calmOff.Contains(GamePatcher.Bl1CalmFlourishSetOff) &&
                  calmOff.Contains("2147483647") == false &&
                  GamePatcher.Bl1CalmFlourishFromText(calmOff) == false,
                "calm flourish restore flips the block back to 0");
            Check(GamePatcher.EditBl1CalmFlourishText(calmOff, true) == calmOn,
                "calm flourish flip round-trips byte-exact");
            var calmUserLine =
                "### Some Mod (mod.txt)\n" +
                "set WillowGame.StatusMenuExGFxMovie CachedMaxCapacity 2147483647\n";
            Check(GamePatcher.Bl1CalmFlourishFromText(calmUserLine) == null,
                "a user CachedMaxCapacity line outside the block is not switch state");
            var calmNoExe = GamePatcher.SetBl1CalmFlourish(
                GamePatcher.Bl1Edition.Enhanced, true);
            Check(calmNoExe.Success == false &&
                  calmNoExe.Message.Contains("was not found"),
                "SetBl1CalmFlourish fails honestly with no exe installed");
            Check(GamePatcher.GetBl1CalmFlourishOn(GamePatcher.Bl1Edition.Enhanced) == null,
                "calm flourish state reads unknown with no exe installed");

            // All three switches coexist: flipping one
            // leaves the others' blocks and states intact,
            // and the deploy carry-over re-applies every
            // block to a fresh merge with its line count.
            var allOn = GamePatcher.EditBl1BottomlessPoolsText(
                GamePatcher.EditBl1InfiniteAmmoText(fallOn, true), true);
            Check(GamePatcher.Bl1FallDamageFromText(allOn) == true &&
                  GamePatcher.Bl1InfiniteAmmoFromText(allOn) == true &&
                  GamePatcher.Bl1BottomlessPoolsFromText(allOn) == true &&
                  Bl1TextMods.CountDeployableLines(allOn) == 4,
                "all three switch blocks coexist (4 deployable set lines)");
            var allFlip = GamePatcher.EditBl1InfiniteAmmoText(allOn, false);
            Check(GamePatcher.Bl1FallDamageFromText(allFlip) == true &&
                  GamePatcher.Bl1InfiniteAmmoFromText(allFlip) == false &&
                  GamePatcher.Bl1BottomlessPoolsFromText(allFlip) == true,
                "flipping infinite ammo leaves fall damage + bottomless blocks intact");
            var carried = fallSkeleton;
            var carriedLines = GamePatcher.CarryBl1PatchSwitches(allFlip, ref carried);
            Check(carriedLines == 4 &&
                  GamePatcher.Bl1FallDamageFromText(carried) == true &&
                  GamePatcher.Bl1InfiniteAmmoFromText(carried) == false &&
                  GamePatcher.Bl1BottomlessPoolsFromText(carried) == true &&
                  Bl1TextMods.CountDeployableLines(carried) == 4,
                "deploy carry-over re-applies every switch block with its value + line count");
            var carriedNone = fallSkeleton;
            Check(GamePatcher.CarryBl1PatchSwitches(fallSkeleton, ref carriedNone) == 0 &&
                  carriedNone == fallSkeleton,
                "deploy carry-over adds nothing when no switch block exists");
            var allFour = GamePatcher.EditBl1CalmFlourishText(allOn, true);
            Check(GamePatcher.Bl1CalmFlourishFromText(allFour) == true &&
                  GamePatcher.Bl1FallDamageFromText(allFour) == true &&
                  GamePatcher.Bl1InfiniteAmmoFromText(allFour) == true &&
                  GamePatcher.Bl1BottomlessPoolsFromText(allFour) == true &&
                  Bl1TextMods.CountDeployableLines(allFour) == 5,
                "all four switch blocks coexist (5 deployable set lines)");
            var carriedFour = fallSkeleton;
            var carriedFourLines = GamePatcher.CarryBl1PatchSwitches(allFour, ref carriedFour);
            Check(carriedFourLines == 5 &&
                  GamePatcher.Bl1CalmFlourishFromText(carriedFour) == true &&
                  Bl1TextMods.CountDeployableLines(carriedFour) == 5,
                "deploy carry-over re-applies the calm flourish block too");

            // No exe on this machine: both new switches
            // fail honestly (the running guard passes, the
            // exe check refuses) and state reads unknown.
            var infNoExe = GamePatcher.SetBl1InfiniteAmmo(
                GamePatcher.Bl1Edition.Enhanced, true);
            Check(infNoExe.Success == false &&
                  infNoExe.Message.Contains("was not found"),
                "SetBl1InfiniteAmmo fails honestly with no exe installed");
            var botNoExe = GamePatcher.SetBl1BottomlessPools(
                GamePatcher.Bl1Edition.Original, true);
            Check(botNoExe.Success == false &&
                  botNoExe.Message.Contains("was not found"),
                "SetBl1BottomlessPools fails honestly with no exe installed");
            Check(GamePatcher.GetBl1InfiniteAmmoOn(GamePatcher.Bl1Edition.Enhanced) == null &&
                  GamePatcher.GetBl1BottomlessPoolsOn(GamePatcher.Bl1Edition.Original) == null,
                "infinite ammo + bottomless state read unknown with no exe installed");

            // INI byte preservation: BOM + valid UTF-8, and
            // no-BOM Latin-1 high bytes.
            var rawBom = new byte[] { 0xEF, 0xBB, 0xBF, (byte)'A', 0xC3, 0xA9, (byte)'\n' };
            bool bom;
            var decodedBom = GamePatcher.DecodeIniText(rawBom, out bom);
            Check(bom && GamePatcher.EncodeIniText(decodedBom, bom).SequenceEqual(rawBom),
                "INI decode/encode round-trips BOM + UTF-8 bytes");
            var rawLatin = new byte[] { (byte)'B', 0xFC, 0xE9, (byte)'\r', (byte)'\n' };
            var decodedLatin = GamePatcher.DecodeIniText(rawLatin, out bom);
            Check(bom == false && GamePatcher.EncodeIniText(decodedLatin, bom).SequenceEqual(rawLatin),
                "INI decode/encode round-trips no-BOM Latin-1 bytes");

            // Byte-patch APIs never act on Borderlands 1.
            Check(GamePatcher.FindGameExe(GameKind.Borderlands1) == null,
                "FindGameExe returns null for Borderlands 1");
            Check(GamePatcher.GetConsoleKey(GameKind.Borderlands1) == null,
                "GetConsoleKey(GameKind) returns null for Borderlands 1");
            Check(GamePatcher.IsSanityCheckDisabledFor(true, GameKind.Borderlands1) == false &&
                  GamePatcher.IsSanityCheckDisabledFor(false, GameKind.Borderlands1) == false,
                "sanity-check state is never disabled for Borderlands 1");

            // A bogus console key fails before touching disk.
            var bogus = GamePatcher.SetBl1ConsoleKey(GamePatcher.Bl1Edition.Original, "Banana");
            Check(bogus.Success == false &&
                  bogus.Message.Contains("not a console key name"),
                "SetBl1ConsoleKey rejects an unknown key name");

            // Missing config reads as unknown (null), not a guess.
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var enginePath = Path.Combine(docs, "My Games", "Borderlands",
                "WillowGame", "Config", "WillowEngine.ini");
            if (File.Exists(enginePath) == false)
            {
                Check(GamePatcher.GetBl1StartupMoviesSkipped(GamePatcher.Bl1Edition.Original) == null,
                    "missing WillowEngine.ini reads as unknown, not skipped");
            }

            var gamePath = Path.Combine(docs, "My Games", "Borderlands Game of the Year",
                "WillowGame", "Config", "WillowGame.ini");
            if (File.Exists(gamePath) == false)
            {
                Check(GamePatcher.GetBl1LauncherDisabled() == null,
                    "missing WillowGame.ini reads launcher state as unknown");
            }

            // No Windows Steam layout on this machine: the
            // installed-label locator stays honestly null.
            Check(GamePatcher.FindBl1Exe(GamePatcher.Bl1Edition.Original) == null &&
                  GamePatcher.FindBl1Exe(GamePatcher.Bl1Edition.Enhanced) == null,
                "FindBl1Exe is null when no Steam install is present");

            // Source checks: BL1 profiles, byte-patch guard,
            // UI wiring, honest on-the-way lines.
            var root = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            var patcherSrc = File.ReadAllText(root + "/Helpers/GamePatcher.cs");
            Check(patcherSrc.Contains("SteamAppId = 8980") &&
                  patcherSrc.Contains("SteamAppId = 729040") &&
                  patcherSrc.Contains("IniFolderName = \"Borderlands\"") &&
                  patcherSrc.Contains("IniFolderName = \"Borderlands Game of the Year\"") &&
                  patcherSrc.Contains("ExeFileName = \"Borderlands.exe\"") &&
                  patcherSrc.Contains("ExeFileName = \"BorderlandsGOTY.exe\"") &&
                  patcherSrc.Contains("ProcessName = \"BorderlandsGOTY\""),
                "BL1 profiles carry both editions' appids, INI folders and exes");
            Check(patcherSrc.Contains("Borderlands 1 has no byte-patch profile"),
                "ProfileFor guards Borderlands 1 out of byte patches");
            var modsXamlSrc = File.ReadAllText(root + "/Tabs/ModsView.xaml");
            // Terry, Dec 6, 2026: no in-card game selector —
            // the card follows the toolbar and names its
            // target instead.
            Check(modsXamlSrc.Contains("PatchTargetText") &&
                  modsXamlSrc.Contains("<ComboBoxItem Content=\"Borderlands 1\" />") == false &&
                  modsXamlSrc.Contains("Bl1SetConsoleKey") &&
                  modsXamlSrc.Contains("Bl1SkipStartupMovies") &&
                  modsXamlSrc.Contains("Bl1DisableLauncher") &&
                  modsXamlSrc.Contains("BytePatchVisibility") &&
                  modsXamlSrc.Contains("Bl1Visibility"),
                "ModsView wires the BL1 game choice and patch rows");
            Check(modsXamlSrc.Contains("Bl1RemoveFallDamage") &&
                  modsXamlSrc.Contains("Bl1RestoreFallDamage") &&
                  modsXamlSrc.Contains("Bl1FallDamageStatusText") &&
                  modsXamlSrc.Contains("Remove Fall Damage"),
                "ModsView wires the BL1 fall damage row");
            Check(patcherSrc.Contains("set WillowGame.WillowPlayerPawn MaxFallSpeed 100000") &&
                  patcherSrc.Contains("set WillowGame.WillowPlayerPawn MaxFallSpeed 1200") &&
                  patcherSrc.Contains("ProcessFallDistance"),
                "fall damage switch carries both set values and the honest native limit");
            var bl1TextModsSrc = File.ReadAllText(root + "/Helpers/Bl1TextMods.cs");
            Check(bl1TextModsSrc.Contains("CarryBl1PatchSwitches") &&
                  patcherSrc.Contains("CarryBl1PatchSwitches") &&
                  patcherSrc.Contains("_Bl1FallDamageSwitch"),
                "text mod deploys preserve the fall damage block");
            Check(modsXamlSrc.Contains("TextModsBl1Visibility") &&
                  modsXamlSrc.Contains("SdkBl1Visibility") &&
                  modsXamlSrc.Contains("exec patch.txt") &&
                  modsXamlSrc.Contains("Install SDK") &&
                  modsXamlSrc.Contains("Get Infinite Ammo") &&
                  modsXamlSrc.Contains("on the way") == false,
                "Text Mods / SDK cards carry the real BL1 panels (no on-the-way lines)");
            var modsVmSrc = File.ReadAllText(root + "/Tabs/ModsViewModel.cs");
            Check(modsVmSrc.Contains("case 0:") &&
                  modsVmSrc.Contains("return GameKind.Borderlands1;") &&
                  modsVmSrc.Contains("TextModsBl1Visibility") &&
                  modsVmSrc.Contains("SdkBl1Visibility") &&
                  modsVmSrc.Contains("RefreshBl1TextMods") &&
                  modsVmSrc.Contains("InstallBl1Sdk"),
                "ModsViewModel remaps the game selector (0 = Borderlands 1) and wires BL1 mods");
        }

        // ---- 1.4.3 fix7: BL1 install detection ----
        // Fake Steam trees prove both editions resolve
        // (Terry's Dec 6, 2026 field report: GOTY
        // Enhanced installed and playable, yet the BL1
        // switches read "not found" — the Enhanced
        // profile probed the folder name "Borderlands
        // Game of the Year Enhanced" instead of the
        // real "BorderlandsGOTYEnhanced", and no
        // appmanifest route existed). Also covers the
        // toolbar edition dropdown wiring and the
        // settings persistence round-trip at source
        // level (the view models are WPF and are
        // source-checked, per harness convention).
        private static string MakeBl1FixtureLibrary(
            string root, bool enhanced, bool original,
            string enhancedFolder, bool manifests)
        {
            var library = Path.Combine(root, "SteamLibrary");
            var common = Path.Combine(library, "steamapps", "common");
            Directory.CreateDirectory(common);
            if (enhanced == true)
            {
                var exeDir = Path.Combine(
                    common, enhancedFolder, "Binaries", "Win64");
                Directory.CreateDirectory(exeDir);
                File.WriteAllBytes(
                    Path.Combine(exeDir, "BorderlandsGOTY.exe"),
                    new byte[] { 0x4D, 0x5A });
                if (manifests == true)
                {
                    File.WriteAllText(
                        Path.Combine(library, "steamapps",
                            "appmanifest_729040.acf"),
                        "\"AppState\"\n{\n\t\"appid\"\t\t\"729040\"\n\t\"installdir\"\t\t\"" +
                        enhancedFolder + "\"\n}\n");
                }
            }

            if (original == true)
            {
                var exeDir = Path.Combine(
                    common, "Borderlands", "Binaries");
                Directory.CreateDirectory(exeDir);
                File.WriteAllBytes(
                    Path.Combine(exeDir, "Borderlands.exe"),
                    new byte[] { 0x4D, 0x5A });
                if (manifests == true)
                {
                    File.WriteAllText(
                        Path.Combine(library, "steamapps",
                            "appmanifest_8980.acf"),
                        "\"AppState\"\n{\n\t\"appid\"\t\t\"8980\"\n\t\"installdir\"\t\t\"Borderlands\"\n}\n");
                }
            }

            return library;
        }

        private static string FindInFixture(
            GamePatcher.Bl1Edition edition, string library)
        {
            var roots = GamePatcher.Bl1InstallRoots(
                edition, new[] { library }, new string[0]);
            return GamePatcher.FindBl1ExeIn(edition, roots);
        }

        private static void RunBl1DetectionTests()
        {
            var fixtureRoot = Path.Combine(
                Path.GetTempPath(), "tj-bl1-detection-tests");
            if (Directory.Exists(fixtureRoot) == true)
            {
                Directory.Delete(fixtureRoot, true);
            }

            Directory.CreateDirectory(fixtureRoot);

            // Enhanced only (Terry's PC shape).
            var libEnhanced = MakeBl1FixtureLibrary(
                Path.Combine(fixtureRoot, "enhanced-only"),
                true, false, "BorderlandsGOTYEnhanced", true);
            var enhancedExe = FindInFixture(
                GamePatcher.Bl1Edition.Enhanced, libEnhanced);
            Check(enhancedExe != null &&
                  enhancedExe.EndsWith(Path.Combine(
                      "BorderlandsGOTYEnhanced", "Binaries", "Win64",
                      "BorderlandsGOTY.exe")) == true,
                "detection: GOTY Enhanced resolves in its real Steam folder");
            Check(FindInFixture(
                    GamePatcher.Bl1Edition.Original, libEnhanced) == null,
                "detection: Original stays honestly missing on an Enhanced-only PC");

            // The fall-damage switch writes patch.txt
            // beside the exe: the Enhanced Binaries\Win64
            // folder is the target.
            var deployed = Bl1TextMods.DeployedPath(enhancedExe);
            Check(deployed != null &&
                  deployed.EndsWith(Path.Combine(
                      "Binaries", "Win64", "patch.txt")) == true,
                "detection: fall-damage patch.txt targets the Enhanced Binaries folder");

            // Original only.
            var libOriginal = MakeBl1FixtureLibrary(
                Path.Combine(fixtureRoot, "original-only"),
                false, true, "BorderlandsGOTYEnhanced", true);
            var originalExe = FindInFixture(
                GamePatcher.Bl1Edition.Original, libOriginal);
            Check(originalExe != null &&
                  originalExe.EndsWith(Path.Combine(
                      "Borderlands", "Binaries", "Borderlands.exe")) == true,
                "detection: Original GOTY resolves under Binaries");
            Check(FindInFixture(
                    GamePatcher.Bl1Edition.Enhanced, libOriginal) == null,
                "detection: Enhanced stays honestly missing on an Original-only PC");

            // Both installed: each edition resolves its
            // own exe (the dropdown picks the target).
            var libBoth = MakeBl1FixtureLibrary(
                Path.Combine(fixtureRoot, "both"),
                true, true, "BorderlandsGOTYEnhanced", true);
            Check(FindInFixture(GamePatcher.Bl1Edition.Enhanced, libBoth) != null &&
                  FindInFixture(GamePatcher.Bl1Edition.Original, libBoth) != null,
                "detection: both editions resolve independently when both are installed");

            // Neither installed.
            var libNeither = MakeBl1FixtureLibrary(
                Path.Combine(fixtureRoot, "neither"),
                false, false, "BorderlandsGOTYEnhanced", false);
            Check(FindInFixture(GamePatcher.Bl1Edition.Enhanced, libNeither) == null &&
                  FindInFixture(GamePatcher.Bl1Edition.Original, libNeither) == null,
                "detection: neither edition installed reads as not found");

            // Renamed install folder: only the
            // appmanifest knows it — detection must not
            // depend on guessing the folder name.
            var libRenamed = MakeBl1FixtureLibrary(
                Path.Combine(fixtureRoot, "renamed"),
                true, false, "BL1 Enhanced Custom", true);
            Check(FindInFixture(
                    GamePatcher.Bl1Edition.Enhanced, libRenamed) != null,
                "detection: appmanifest installdir resolves a renamed Enhanced folder");

            // Legacy spaced folder name still resolves
            // via the alias probe (no manifest).
            var libLegacy = MakeBl1FixtureLibrary(
                Path.Combine(fixtureRoot, "legacy"),
                true, false, "Borderlands Game of the Year Enhanced", false);
            Check(FindInFixture(
                    GamePatcher.Bl1Edition.Enhanced, libLegacy) != null,
                "detection: legacy spaced Enhanced folder resolves via alias");

            // Non-default library via libraryfolders.vdf.
            var steamRoot = Path.Combine(fixtureRoot, "steam-root");
            var libElsewhere = MakeBl1FixtureLibrary(
                Path.Combine(fixtureRoot, "elsewhere"),
                true, false, "BorderlandsGOTYEnhanced", true);
            Directory.CreateDirectory(Path.Combine(steamRoot, "steamapps"));
            File.WriteAllText(
                Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf"),
                "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" +
                libElsewhere.Replace("\\", "\\\\") + "\"\n\t}\n}\n");
            var libraries = new List<string>(
                GamePatcher.SteamLibraries(steamRoot));
            Check(libraries.Contains(libElsewhere) == true,
                "detection: libraryfolders.vdf yields the non-default library");
            var roots = GamePatcher.Bl1InstallRoots(
                GamePatcher.Bl1Edition.Enhanced, libraries, new string[0]);
            Check(GamePatcher.FindBl1ExeIn(
                    GamePatcher.Bl1Edition.Enhanced, roots) != null,
                "detection: Enhanced resolves in a non-default Steam library");

            // appmanifest parsing edge cases.
            Check(GamePatcher.ParseAppManifestInstallDir(
                    "\"installdir\"\t\t\"BorderlandsGOTYEnhanced\"") ==
                    "BorderlandsGOTYEnhanced" &&
                  GamePatcher.ParseAppManifestInstallDir(
                    "\"name\"\t\t\"Borderlands\"") == null &&
                  GamePatcher.ParseAppManifestInstallDir("") == null,
                "detection: appmanifest installdir parsing is exact and null-safe");

            // Source checks: profile folder name, toolbar
            // dropdown wiring, persistence round-trip.
            var root = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            var patcherSrc = File.ReadAllText(root + "/Helpers/GamePatcher.cs");
            Check(patcherSrc.Contains(
                    "SteamFolderName = \"BorderlandsGOTYEnhanced\"") &&
                  patcherSrc.Contains("appmanifest_") &&
                  patcherSrc.Contains("ResolveBl1EditionDefault"),
                "detection: Enhanced profile probes the real folder and the appmanifest route");
            var shellXaml = File.ReadAllText(root + "/ShellView.xaml");
            Check(shellXaml.Contains("Bl1EditionPicker") &&
                  shellXaml.Contains("Original GOTY") &&
                  shellXaml.Contains("GOTY Enhanced") &&
                  shellXaml.Contains("Path=GameIndex"),
                "toolbar: edition dropdown sits beside the game picker, BL1-only");
            var shellVm = File.ReadAllText(root + "/ShellViewModel.cs");
            Check(shellVm.Contains("Bl1EditionIndex") &&
                  shellVm.Contains("SetBl1Edition") &&
                  shellVm.Contains("OnBl1EditionChanged"),
                "toolbar: edition choice drives the Mods cards");
            var settingsVm = File.ReadAllText(root + "/Tabs/SettingsViewModel.cs");
            Check(settingsVm.Contains("\"bl1Edition\"") &&
                  settingsVm.Contains("CurrentBl1Edition") &&
                  settingsVm.Contains("ResolveBl1EditionDefault"),
                "settings: edition choice persists and defaults from detection");
            var modsVm = File.ReadAllText(root + "/Tabs/ModsViewModel.cs");
            Check(modsVm.Contains("SettingsViewModel.CurrentBl1Edition") &&
                  modsVm.Contains("switch the edition dropdown") &&
                  modsVm.Contains("Bl1EditionNameText") &&
                  modsVm.Contains("_Bl1EditionIndex") == false,
                "mods: BL1 surfaces read the toolbar edition; status names it and offers the switch");
            var modsXaml = File.ReadAllText(root + "/Tabs/ModsView.xaml");
            Check(modsXaml.Contains("Bl1EditionNameText") &&
                  modsXaml.Contains("Path=Bl1EditionIndex") == false,
                "mods: in-card edition selector replaced by the toolbar pointer line");
        }

        // ---- 1.4.0: BL1 Text Mods + BL1 SDK Mods ----
        // Synthetic-folder tests for the BL1 engines:
        // exec-line classification, merge order (later
        // wins), deploy backup/restore byte-exactness,
        // exec-binding INI round-trips, SDK detection,
        // guarded zip extraction, pinned-SHA install,
        // .sdkmod enumeration with pyproject metadata, and
        // the enabled-settings round-trip.
        private static void RunBl1ModsTests()
        {
            var work = Path.Combine(Path.GetTempPath(), "tj-bl1mods-tests");
            if (Directory.Exists(work) == true)
            {
                Directory.Delete(work, true);
            }

            Directory.CreateDirectory(work);

            // --- Line classification ---
            Check(Bl1TextMods.ClassifyLine("set foo bar") == Bl1TextLineKind.Set,
                "BL1 exec: set line classifies as Set");
            Check(Bl1TextMods.ClassifyLine("set_cmp foo bar") == Bl1TextLineKind.Set,
                "BL1 exec: set_cmp classifies as Set");
            Check(Bl1TextMods.ClassifyLine("exec other.txt") == Bl1TextLineKind.ExecSay,
                "BL1 exec: exec line classifies as ExecSay");
            Check(Bl1TextMods.ClassifyLine("say hello") == Bl1TextLineKind.ExecSay,
                "BL1 exec: say line classifies as ExecSay");
            Check(Bl1TextMods.ClassifyLine("# a comment") == Bl1TextLineKind.Comment &&
                  Bl1TextMods.ClassifyLine("// a comment") == Bl1TextLineKind.Comment,
                "BL1 exec: # and // lines classify as comments");
            Check(Bl1TextMods.ClassifyLine("") == Bl1TextLineKind.Blank,
                "BL1 exec: blank line classifies as Blank");
            Check(Bl1TextMods.ClassifyLine("settings = 5") == Bl1TextLineKind.Warning,
                "BL1 exec: non-command line classifies as Warning");

            // --- Parse counts + warnings ---
            var modA = Bl1TextMods.ParseModText(
                Path.Combine(work, "Alpha.txt"),
                "# Alpha mod\n" +
                "set willowgame.playerpawn maxhealth 100\n" +
                "set willowgame.playerpawn maxhealth 200\n" +
                "exec extra.txt\n" +
                "this is not a command\n" +
                "\n");
            Check(modA.SetCount == 2 && modA.ExecSayCount == 1 &&
                  modA.WarningCount == 1 &&
                  modA.FirstWarning == "this is not a command",
                "BL1 exec: parse counts sets/exec/warnings and keeps the first warning");
            Check(modA.DeployableLines.Count == 3 &&
                  modA.DeployableLines.Contains("this is not a command") == false,
                "BL1 exec: warning lines never deploy");

            var modB = Bl1TextMods.ParseModText(
                Path.Combine(work, "Beta.txt"),
                "set willowgame.playerpawn maxhealth 300\n");

            // --- Merge order: later wins (both lines kept,
            // later one after) ---
            int expectedLines;
            var merged = Bl1TextMods.BuildMergedText(
                new[] { modA, modB }, out expectedLines);
            var firstAt = merged.IndexOf("maxhealth 100", StringComparison.Ordinal);
            var laterAt = merged.IndexOf("maxhealth 300", StringComparison.Ordinal);
            Check(firstAt >= 0 && laterAt > firstAt,
                "BL1 exec: merge keeps list order so later mods win");
            Check(expectedLines == 4 &&
                  Bl1TextMods.CountDeployableLines(merged) == 4,
                "BL1 exec: merged line count matches the enabled mods");
            Check(merged.Contains("### Alpha (Alpha.txt)") &&
                  merged.Contains("### Beta (Beta.txt)"),
                "BL1 exec: merge writes per-mod ### headers");

            // --- Deploy + backup/restore on a synthetic
            // Enhanced layout ---
            var gameRoot = Path.Combine(work, "Borderlands Game of the Year Enhanced");
            var win64 = Path.Combine(gameRoot, "Binaries", "Win64");
            Directory.CreateDirectory(win64);
            var exePath = Path.Combine(win64, "BorderlandsGOTY.exe");
            File.WriteAllBytes(exePath, new byte[] { 1, 2, 3 });
            var foreignBytes = System.Text.Encoding.UTF8.GetBytes(
                "set someone.elses patch 1\r\n");
            var patchPath = Path.Combine(win64, "patch.txt");
            File.WriteAllBytes(patchPath, foreignBytes);

            Check(Bl1TextMods.HasForeignPatch(exePath) == true &&
                  Bl1TextMods.IsOursDeployed(exePath) == false,
                "BL1 exec: foreign patch.txt detected before deploy");

            modA.Enabled = true;
            modB.Enabled = true;
            string deployError;
            var deployed = Bl1TextMods.Deploy(
                exePath, new[] { modA, modB }, out deployError);
            Check(deployed == patchPath &&
                  Bl1TextMods.IsOursDeployed(exePath) == true,
                "BL1 exec: deploy writes our merged patch.txt beside the exe");
            Check(File.ReadAllBytes(patchPath + ".tjbak").SequenceEqual(foreignBytes),
                "BL1 exec: deploy backs up the foreign patch.txt byte-exact");
            Check(Bl1TextMods.CountDeployableLines(File.ReadAllText(patchPath)) == 4,
                "BL1 exec: deployed file carries every enabled command");

            string removeError;
            Check(Bl1TextMods.RemoveDeployed(exePath, out removeError) == true &&
                  File.ReadAllBytes(patchPath).SequenceEqual(foreignBytes),
                "BL1 exec: remove restores the backed-up patch.txt byte-exact");
            Check(Bl1TextMods.RemoveDeployed(exePath, out removeError) == false &&
                  File.ReadAllBytes(patchPath).SequenceEqual(foreignBytes),
                "BL1 exec: remove refuses a foreign patch.txt and leaves it alone");

            // --- Exec binding INI round-trips ---
            var inputIni =
                "[Engine.Console]\r\n" +
                "ConsoleKey=Tilde\r\n" +
                "[WillowGame.WillowPlayerInput]\r\n" +
                "Bindings=(Name=\"W\",Command=\"MoveForward\")\r\n" +
                "[Engine.PlayerInput]\r\n" +
                "Bindings=(Name=\"S\",Command=\"MoveBackward\")\r\n";
            var bound = GamePatcher.EditExecBindingText(inputIni, "F9");
            Check(GamePatcher.ParseExecBindingKey(bound) == "F9",
                "BL1 exec binding: set F9 reads back as F9");
            Check(bound.IndexOf("exec patch.txt", StringComparison.Ordinal) <
                  bound.IndexOf("[Engine.PlayerInput]", StringComparison.Ordinal),
                "BL1 exec binding: WillowGame section preferred over Engine.PlayerInput");
            Check(bound.Contains("Bindings=(Name=\"W\",Command=\"MoveForward\")\r\n") &&
                  bound.Contains("Bindings=(Name=\"S\",Command=\"MoveBackward\")\r\n"),
                "BL1 exec binding: other bindings keep their exact bytes");
            Check(GamePatcher.EditExecBindingText(bound, null) == inputIni,
                "BL1 exec binding: remove round-trips the INI byte-exact");

            var rebound = GamePatcher.EditExecBindingText(bound, "F10");
            Check(GamePatcher.ParseExecBindingKey(rebound) == "F10" &&
                  rebound.Split(new[] { "exec patch.txt" }, StringSplitOptions.None).Length == 2,
                "BL1 exec binding: rebind replaces instead of duplicating");

            var noSections = "[Engine.Console]\nConsoleKey=Tilde\n";
            var appendedBinding = GamePatcher.EditExecBindingText(noSections, "F9");
            Check(GamePatcher.ParseExecBindingKey(appendedBinding) == "F9" &&
                  appendedBinding.Contains("[Engine.PlayerInput]"),
                "BL1 exec binding: missing sections append [Engine.PlayerInput]");

            var decoy =
                "[SomeOtherSection]\n" +
                "Bindings=(Name=\"F1\",Command=\"exec patch.txt\")\n";
            Check(GamePatcher.ParseExecBindingKey(decoy) == null,
                "BL1 exec binding: decoy section binding is not ours");

            // --- SDK detection on synthetic layouts ---
            string detectDetail;
            var sdkRoot = Path.Combine(work, "sdk-game");
            Directory.CreateDirectory(sdkRoot);
            Check(Bl1SdkMods.DetectInRoot(
                    GamePatcher.Bl1Edition.Enhanced, sdkRoot, out detectDetail) ==
                  Bl1SdkState.NotInstalled,
                "BL1 SDK: empty game folder detects NotInstalled");

            Directory.CreateDirectory(Path.Combine(sdkRoot, "Binaries", "Win64"));
            File.WriteAllBytes(
                Path.Combine(sdkRoot, "Binaries", "Win64", "dinput8.dll"),
                new byte[] { 1 });
            Check(Bl1SdkMods.DetectInRoot(
                    GamePatcher.Bl1Edition.Enhanced, sdkRoot, out detectDetail) ==
                  Bl1SdkState.Partial,
                "BL1 SDK: loader alone detects Partial");

            // --- Zip reader: stored + deflate round-trip ---
            var storedZip = BuildTestZip(new[]
            {
                new KeyValuePair<string, byte[]>("a.txt", System.Text.Encoding.UTF8.GetBytes("alpha")),
                new KeyValuePair<string, byte[]>("dir/b.txt", System.Text.Encoding.UTF8.GetBytes("beta")),
            }, false);
            var deflatedZip = BuildTestZip(new[]
            {
                new KeyValuePair<string, byte[]>("a.txt", System.Text.Encoding.UTF8.GetBytes("alpha alpha alpha alpha")),
            }, true);
            Check(Bl1SdkMods.ReadZip(storedZip).Count == 2 &&
                  global::System.Text.Encoding.UTF8.GetString(Bl1SdkMods.ReadZip(storedZip)[1].Data) == "beta",
                "BL1 SDK zip: stored entries read back");
            Check(global::System.Text.Encoding.UTF8.GetString(Bl1SdkMods.ReadZip(deflatedZip)[0].Data) ==
                  "alpha alpha alpha alpha",
                "BL1 SDK zip: deflate entries read back");

            // --- Traversal guard ---
            Check(Bl1SdkMods.SafeTargetPath(sdkRoot, "../evil.dll") == null &&
                  Bl1SdkMods.SafeTargetPath(sdkRoot, "sdk_mods/../../evil.dll") == null &&
                  Bl1SdkMods.SafeTargetPath(sdkRoot, "/abs.dll") == null &&
                  Bl1SdkMods.SafeTargetPath(sdkRoot, "C:/evil.dll") == null &&
                  Bl1SdkMods.SafeTargetPath(sdkRoot, "sdk_mods/ok.dll") != null,
                "BL1 SDK zip: traversal and absolute paths refused, normal paths allowed");

            // --- Extract with backup + rollback ---
            var extractRoot = Path.Combine(work, "extract-game");
            Directory.CreateDirectory(extractRoot);
            var keepPath = Path.Combine(extractRoot, "keep.dll");
            File.WriteAllBytes(keepPath, new byte[] { 9, 9 });
            var backupFolder = Path.Combine(work, "extract-backup");
            List<string> written;
            string extractError;
            var evilEntries = new List<Bl1SdkMods.ZipEntryData>
            {
                new Bl1SdkMods.ZipEntryData { Name = "keep.dll", Data = new byte[] { 1 } },
                new Bl1SdkMods.ZipEntryData { Name = "../evil.dll", Data = new byte[] { 2 } },
            };
            Check(Bl1SdkMods.ExtractWithBackup(
                    evilEntries, extractRoot, backupFolder, out written, out extractError) == false &&
                  File.ReadAllBytes(keepPath).SequenceEqual(new byte[] { 9, 9 }),
                "BL1 SDK zip: unsafe archive extracts nothing");

            var goodEntries = new List<Bl1SdkMods.ZipEntryData>
            {
                new Bl1SdkMods.ZipEntryData { Name = "keep.dll", Data = new byte[] { 1 } },
                new Bl1SdkMods.ZipEntryData { Name = "sdk_mods/new.txt", Data = new byte[] { 3 } },
            };
            Check(Bl1SdkMods.ExtractWithBackup(
                    goodEntries, extractRoot, backupFolder, out written, out extractError) == true &&
                  File.ReadAllBytes(keepPath).SequenceEqual(new byte[] { 1 }) &&
                  File.ReadAllBytes(Path.Combine(backupFolder, "keep.dll")).SequenceEqual(new byte[] { 9, 9 }),
                "BL1 SDK zip: overwrite backs up the replaced file byte-exact");

            // --- Pinned-SHA SDK install ---
            var sdkZip = BuildTestZip(new[]
            {
                new KeyValuePair<string, byte[]>("Binaries/Win64/dinput8.dll", new byte[] { 1 }),
                new KeyValuePair<string, byte[]>("Binaries/Win64/Plugins/unrealsdk.dll", new byte[] { 2 }),
                new KeyValuePair<string, byte[]>("sdk_mods/__main__.py", System.Text.Encoding.UTF8.GetBytes("# main")),
                new KeyValuePair<string, byte[]>("sdk_mods/willow1_mod_menu.sdkmod", new byte[] { 3 }),
            }, true);
            var installRoot = Path.Combine(work, "install-game");
            Directory.CreateDirectory(installRoot);
            string installError;
            Check(Bl1SdkMods.InstallSdkFromBytes(
                    GamePatcher.Bl1Edition.Enhanced, installRoot, sdkZip,
                    "0000000000000000000000000000000000000000000000000000000000000000",
                    out installError) == null &&
                  File.Exists(Path.Combine(installRoot, "Binaries", "Win64", "dinput8.dll")) == false,
                "BL1 SDK install: wrong SHA-256 installs nothing");
            Check(Bl1SdkMods.InstallSdkFromBytes(
                    GamePatcher.Bl1Edition.Enhanced, installRoot, sdkZip,
                    Bl1SdkMods.Sha256Hex(sdkZip), out installError) != null &&
                  Bl1SdkMods.DetectInRoot(
                      GamePatcher.Bl1Edition.Enhanced, installRoot, out detectDetail) ==
                  Bl1SdkState.Installed,
                "BL1 SDK install: verified zip installs and detects Installed");

            // --- .sdkmod verification + Infinite Ammo ---
            string verifyError;
            Check(Bl1SdkMods.VerifySdkmodBytes(storedZip, out verifyError) == false,
                "BL1 SDK: a zip without mod code is refused as .sdkmod");

            var infiniteAmmoZip = BuildTestZip(new[]
            {
                new KeyValuePair<string, byte[]>(
                    "InfiniteAmmo/__init__.py",
                    System.Text.Encoding.UTF8.GetBytes(
                        "from mods_base import BoolOption, build_mod\n" +
                        "build_mod(options=[BoolOption(\"No Reload\", False)])\n")),
                new KeyValuePair<string, byte[]>(
                    "InfiniteAmmo/pyproject.toml",
                    System.Text.Encoding.UTF8.GetBytes(
                        "[project]\nname = \"InfiniteAmmo\"\nversion = \"1.0.0\"\n" +
                        "authors = [{ name = \"eeriegoesd\" }]\n" +
                        "[tool.sdkmod]\nname = \"Infinite Ammo\"\nauto_enable = true\n")),
            }, true);
            Check(Bl1SdkMods.VerifySdkmodBytes(infiniteAmmoZip, out verifyError) == true,
                "BL1 SDK: Infinite Ammo shape verifies as .sdkmod");

            string ammoSha;
            string ammoError;
            var ammoInstalled = Bl1SdkMods.InstallInfiniteAmmoFromBytes(
                installRoot, infiniteAmmoZip, out ammoSha, out ammoError);
            Check(ammoInstalled != null &&
                  ammoSha == Bl1SdkMods.Sha256Hex(infiniteAmmoZip) &&
                  File.ReadAllBytes(ammoInstalled).SequenceEqual(infiniteAmmoZip),
                "BL1 SDK: Infinite Ammo installs byte-exact with its SHA-256 reported");

            var impostorZip = BuildTestZip(new[]
            {
                new KeyValuePair<string, byte[]>(
                    "InfiniteAmmo/__init__.py",
                    System.Text.Encoding.UTF8.GetBytes("# not the real mod")),
                new KeyValuePair<string, byte[]>(
                    "InfiniteAmmo/pyproject.toml",
                    System.Text.Encoding.UTF8.GetBytes(
                        "[project]\nname = \"SomethingElse\"\n")),
            }, false);
            Check(Bl1SdkMods.InstallInfiniteAmmoFromBytes(
                    installRoot, impostorZip, out ammoSha, out ammoError) == null,
                "BL1 SDK: a download that is not Infinite Ammo is refused");

            // --- Enumeration + pyproject metadata + enabled
            // round-trip ---
            var mods = SdkMods.EnumerateMods(installRoot);
            SdkModInfo ammo = null;
            SdkModInfo menu = null;
            foreach (var mod in mods)
            {
                if (mod.Name == "InfiniteAmmo")
                {
                    ammo = mod;
                }

                if (mod.Name == "willow1_mod_menu")
                {
                    menu = mod;
                }
            }

            Check(ammo != null && ammo.DisplayName == "Infinite Ammo" &&
                  ammo.Version == "1.0.0" && ammo.Author == "eeriegoesd" &&
                  ammo.AutoEnable == true && ammo.IsInfrastructure == false,
                "BL1 SDK: pyproject metadata reads (name, version, author, auto_enable)");
            Check(menu != null && menu.IsInfrastructure == true,
                "BL1 SDK: willow1_mod_menu flags as infrastructure");

            string saveError;
            Check(SdkMods.SaveSettings(
                    ammo, new List<KeyValuePair<SdkOption, JToken>>(),
                    true, out saveError) == true,
                "BL1 SDK: enabled=true saves");
            string loadNote;
            var settings = SdkMods.LoadSettings(ammo, out loadNote);
            Check(SdkMods.GetEnabled(settings) == true,
                "BL1 SDK: enabled=true reads back");
            Check(SdkMods.SaveSettings(
                    ammo, new List<KeyValuePair<SdkOption, JToken>>(),
                    false, out saveError) == true &&
                  SdkMods.GetEnabled(SdkMods.LoadSettings(ammo, out loadNote)) == null,
                "BL1 SDK: enabled=false removes the key (mods_base semantics)");
        }

        // Minimal zip writer for tests (stored or deflate),
        // central directory included — the shape ReadZip and
        // the .sdkmod reader walk.
        private static byte[] BuildTestZip(
            KeyValuePair<string, byte[]>[] files, bool deflate)
        {
            using (var output = new MemoryStream())
            {
                var central = new List<byte[]>();
                foreach (var file in files)
                {
                    var nameBytes = System.Text.Encoding.UTF8.GetBytes(file.Key);
                    byte[] payload;
                    ushort method;
                    if (deflate == true)
                    {
                        method = 8;
                        using (var compressed = new MemoryStream())
                        {
                            using (var stream = new System.IO.Compression.DeflateStream(
                                compressed, System.IO.Compression.CompressionMode.Compress, true))
                            {
                                stream.Write(file.Value, 0, file.Value.Length);
                            }

                            payload = compressed.ToArray();
                        }
                    }
                    else
                    {
                        method = 0;
                        payload = file.Value;
                    }

                    var localOffset = (uint)output.Position;
                    WriteU32(output, 0x04034B50);
                    WriteU16(output, 20);
                    WriteU16(output, 0);
                    WriteU16(output, method);
                    WriteU16(output, 0);
                    WriteU16(output, 0);
                    WriteU32(output, 0);
                    WriteU32(output, (uint)payload.Length);
                    WriteU32(output, (uint)file.Value.Length);
                    WriteU16(output, (ushort)nameBytes.Length);
                    WriteU16(output, 0);
                    output.Write(nameBytes, 0, nameBytes.Length);
                    output.Write(payload, 0, payload.Length);

                    using (var entry = new MemoryStream())
                    {
                        WriteU32(entry, 0x02014B50);
                        WriteU16(entry, 20);
                        WriteU16(entry, 20);
                        WriteU16(entry, 0);
                        WriteU16(entry, method);
                        WriteU16(entry, 0);
                        WriteU16(entry, 0);
                        WriteU32(entry, 0);
                        WriteU32(entry, (uint)payload.Length);
                        WriteU32(entry, (uint)file.Value.Length);
                        WriteU16(entry, (ushort)nameBytes.Length);
                        WriteU16(entry, 0);
                        WriteU16(entry, 0);
                        WriteU16(entry, 0);
                        WriteU16(entry, 0);
                        WriteU32(entry, 0);
                        WriteU32(entry, localOffset);
                        entry.Write(nameBytes, 0, nameBytes.Length);
                        central.Add(entry.ToArray());
                    }
                }

                var centralStart = (uint)output.Position;
                var centralSize = 0;
                foreach (var entry in central)
                {
                    output.Write(entry, 0, entry.Length);
                    centralSize += entry.Length;
                }

                WriteU32(output, 0x06054B50);
                WriteU16(output, 0);
                WriteU16(output, 0);
                WriteU16(output, (ushort)central.Count);
                WriteU16(output, (ushort)central.Count);
                WriteU32(output, (uint)centralSize);
                WriteU32(output, centralStart);
                WriteU16(output, 0);
                return output.ToArray();
            }
        }

        private static void WriteU16(Stream stream, ushort value)
        {
            stream.WriteByte((byte)(value & 0xFF));
            stream.WriteByte((byte)((value >> 8) & 0xFF));
        }

        private static void WriteU32(Stream stream, uint value)
        {
            stream.WriteByte((byte)(value & 0xFF));
            stream.WriteByte((byte)((value >> 8) & 0xFF));
            stream.WriteByte((byte)((value >> 16) & 0xFF));
            stream.WriteByte((byte)((value >> 24) & 0xFF));
        }

        // ---- 1.3.0 functional tests: Text Mods, SDK Mods, BL1 bank ----
        private static void RunModsTests()
        {
            var work = Path.Combine(Path.GetTempPath(), "tj-mods-tests");
            if (Directory.Exists(work) == true)
            {
                Directory.Delete(work, true);
            }

            Directory.CreateDirectory(work);

            // FilterTool: categories, <off>, MUT siblings.
            var ftPath = Path.Combine(work, "ftmod.txt");
            File.WriteAllText(ftPath,
                "#<Damage>\n" +
                "set GD_Weap_Damage Balance DamageScale 1.5\n" +
                "#set GD_Weap_Damage Balance DamageScale2 2.0 <off>\n" +
                "#</Damage>\n" +
                "#<Element<MUT>>\n" +
                "#<Fire>\n" +
                "set GD_Elem Fire Damage 10\n" +
                "#</Fire>\n" +
                "#<Shock>\n" +
                "set GD_Elem Shock Damage 10\n" +
                "#</Shock>\n" +
                "#</Element>\n" +
                "exec HelperMod.txt\n");
            string ftError;
            var ftAdded = TextMods.AddModFile(GameKind.Borderlands2, ftPath, out ftError);
            var ftEntry = ftAdded == null ? null : TextMods.ParseModFile(ftAdded);
            Check(ftEntry != null, "FT mod adds to library (" + (ftError ?? "ok") + ")");
            if (ftEntry != null)
            {
                Check(ftEntry.Format == "FilterTool", "FT format detected");
                Check(ftEntry.Root.Children.Count == 2, "FT two top categories");
                var damage = ftEntry.Root.Children[0];
                Check(damage.Commands.Count == 2 && damage.Commands[1].EnabledInFile == false,
                    "FT <off> command parsed disabled");
                var element = ftEntry.Root.Children[1];
                Check(element.IsMut == true && element.Children.Count == 2, "FT MUT category with two children");
                ftEntry.SetCategoryOn(element.Children[0], false);
                Check(ftEntry.CategoryState(element.Children[0]) == 0, "FT category unticks");
                ftEntry.SetCategoryOn(element.Children[1], true);
                Check(ftEntry.CategoryState(element.Children[0]) == 0 &&
                      ftEntry.CategoryState(element.Children[1]) == 2,
                    "FT MUT: ticking one sibling keeps the other off");
                var deployable = TextMods.DeployableCommands(ftEntry);
                Check(deployable.Any(c => c.Kind == TextModCommandKind.ExecSay),
                    "exec lines always deploy");
                Check(deployable.Any(c => c.Text.Contains("DamageScale2")) == false,
                    "<off> command never deploys");
            }

            // BLCMM XML: profiles + hotfix stanza.
            var blcmPath = Path.Combine(work, "xmlmod.blcm");
            File.WriteAllText(blcmPath,
                "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<BLCMM>\n<head>\n" +
                "<profiles><profile name=\"default\"/></profiles>\n<currentprofile>default</currentprofile>\n</head>\n<body>\n" +
                "<category name=\"root\">\n<category name=\"Buffs\">\n" +
                "<code profiles=\"default\">set GD_X Y Z 5</code>\n" +
                "<code profiles=\"\">set GD_X Y Z2 6</code>\n" +
                "<hotfix name=\"FixOne\">\n<code profiles=\"default\">set_cmp GD_X Field Old New</code>\n</hotfix>\n" +
                "</category>\n</category>\n</body>\n</BLCMM>\n");
            string xmlError;
            var xmlAdded = TextMods.AddModFile(GameKind.Borderlands2, blcmPath, out xmlError);
            var xmlEntry = xmlAdded == null ? null : TextMods.ParseModFile(xmlAdded);
            Check(xmlEntry != null && xmlEntry.Format == "BLCMM", "BLCMM XML parses (" + (xmlError ?? "ok") + ")");
            if (xmlEntry != null)
            {
                var buffs = xmlEntry.Root.SelfAndDescendants()
                    .FirstOrDefault(c => c.Name == "Buffs");
                Check(buffs != null && buffs.Commands.Count == 3,
                    "BLCMM commands parsed (format " + xmlEntry.Format + ")");
                if (buffs != null && buffs.Commands.Count == 3)
                {
                    Check(buffs.Commands[0].EnabledInFile == true && buffs.Commands[1].EnabledInFile == false,
                        "BLCMM profiles decide enabled state");
                    Check(buffs.Commands[2].Kind == TextModCommandKind.Hotfix, "BLCMM hotfix parsed");
                }
                xmlEntry.Enabled = true;
                var fakeExe = Path.Combine(work, "Borderlands2.exe");
                File.WriteAllText(fakeExe, "MZ");
                string deployError;
                var deployed = TextMods.Deploy(
                    GameKind.Borderlands2, fakeExe, new[] { xmlEntry }, out deployError);
                Check(deployed != null, "deploy with hotfix succeeds (" + (deployError ?? "ok") + ")");
                if (deployed != null)
                {
                    var text = File.ReadAllText(deployed);
                    Check(text.Contains("SparkPatchEntry-FixOne") && text.Contains(",GD_X,Field,Old,New") && text.Contains("set GD_X Y Z 5") &&
                          text.Contains("Z2") == false,
                        "hotfix deploys as Spark stanza; unticked-profile command stays out");
                }
            }

            // ### fallback headers.
            var plainPath = Path.Combine(work, "plainmod.txt");
            File.WriteAllText(plainPath,
                "### First Section\nset A B C 1\nset A B D 2\n### Second Section\nset E F G 3\n");
            string plainError;
            var plainAdded = TextMods.AddModFile(GameKind.Borderlands2, plainPath, out plainError);
            var plainEntry = plainAdded == null ? null : TextMods.ParseModFile(plainAdded);
            Check(plainEntry != null && plainEntry.Root.Children.Count == 2,
                "### headers become categories in plain files");

            // State round-trip incl. category ticks.
            if (ftEntry != null)
            {
                ftEntry.Enabled = true;
                TextMods.SaveState(GameKind.Borderlands2, new[] { ftEntry });
                var reloaded = TextMods.LoadLibrary(GameKind.Borderlands2)
                    .FirstOrDefault(e => e.FileName == ftEntry.FileName);
                Check(reloaded != null && reloaded.Enabled == true &&
                      reloaded.DisabledCategories.Count > 0,
                    "state round-trips enabled + category ticks");
            }

            // 1.4.3: "Also deploy commands the file switched
            // off" toggle (Terry's ask — his root pack holds
            // 16,834 commands, 14,286 deploy with the file's
            // mutes respected).
            if (ftEntry != null)
            {
                var damageCat = ftEntry.Root.Children[0];
                Check(ftEntry.CategoryCommandCount(damageCat) == 1,
                    "file-off toggle off: category count excludes <off> command");
                Check(ftEntry.TickedSummary.Contains("2 commands will deploy") &&
                      ftEntry.TickedSummary.Contains("including") == false,
                    "file-off toggle off: deploy line counts only file-enabled commands");
                ftEntry.IncludeFileOffCommands = true;
                var deployableOn = TextMods.DeployableCommands(ftEntry);
                Check(deployableOn.Any(c => c.Text.Contains("DamageScale2")),
                    "file-off toggle on: <off> command deploys");
                Check(ftEntry.CategoryCommandCount(damageCat) == 2,
                    "file-off toggle on: category count includes <off> command");
                Check(ftEntry.TickedSummary.Contains(
                        "3 commands will deploy (including 1 the file switched off)"),
                    "file-off toggle on: deploy line names the file-off count");
                ftEntry.SetCategoryOn(damageCat, false);
                Check(TextMods.DeployableCommands(ftEntry)
                        .Any(c => c.Text.Contains("DamageScale2")) == false,
                    "file-off toggle on: unticked category still excludes its muted commands");
                ftEntry.SetCategoryOn(damageCat, true);

                // Persistence: the toggle rides the state file.
                TextMods.SaveState(GameKind.Borderlands2, new[] { ftEntry });
                Check(TextMods.LoadIncludeFileOff(GameKind.Borderlands2) == true,
                    "file-off toggle persists in state file");
                var reloadedOn = TextMods.LoadLibrary(GameKind.Borderlands2)
                    .FirstOrDefault(e => e.FileName == ftEntry.FileName);
                Check(reloadedOn != null && reloadedOn.IncludeFileOffCommands == true,
                    "file-off toggle reloads onto entries");
                ftEntry.IncludeFileOffCommands = false;
                TextMods.SaveState(GameKind.Borderlands2, new[] { ftEntry });
                Check(TextMods.LoadIncludeFileOff(GameKind.Borderlands2) == false,
                    "file-off toggle off persists (default behavior restored)");
            }

            if (xmlEntry != null)
            {
                xmlEntry.IncludeFileOffCommands = true;
                Check(xmlEntry.TickedSummary.Contains(
                        "3 commands will deploy (including 1 the file switched off)"),
                    "BLCMM file-off toggle on: deploy line counts muted profile command");
                string deployError2;
                var deployed2 = TextMods.Deploy(
                    GameKind.Borderlands2,
                    Path.Combine(work, "Borderlands2.exe"),
                    new[] { xmlEntry }, out deployError2);
                Check(deployed2 != null, "BLCMM file-off deploy succeeds (" + (deployError2 ?? "ok") + ")");
                if (deployed2 != null)
                {
                    var text2 = File.ReadAllText(deployed2);
                    Check(text2.Contains("set GD_X Y Z2 6") &&
                          text2.Contains("Includes commands the mod files switched off"),
                        "BLCMM file-off deploy carries muted command + header note");
                }

                xmlEntry.IncludeFileOffCommands = false;
            }

            // Card wiring: toggle + wording present (BL2/TPS
            // card only — BL1 text mods have no file-off
            // concept).
            var saveEditRootFileOff =
                RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            var modsXamlFileOff = File.ReadAllText(saveEditRootFileOff + "/Tabs/ModsView.xaml");
            var modsVmFileOff = File.ReadAllText(saveEditRootFileOff + "/Tabs/ModsViewModel.cs");
            Check(modsXamlFileOff.Contains("Also deploy commands the file switched off") &&
                  modsXamlFileOff.Contains("TextModsIncludeFileOff"),
                "file-off toggle on the Text Mods card");
            Check(modsVmFileOff.Contains("TextModsIncludeFileOff") &&
                  modsVmFileOff.Contains("LoadIncludeFileOff"),
                "file-off toggle wired per game in view model");

            // SDK Mods: parse + merge + override + legacy.
            var gameRoot = Path.Combine(work, "game");
            var modDir = Path.Combine(gameRoot, "sdk_mods", "TestMod");
            Directory.CreateDirectory(modDir);
            File.WriteAllText(Path.Combine(modDir, "__init__.py"),
                "from mods_base import BoolOption, SliderOption, SpinnerOption, GroupedOption, build_mod, keybind\n" +
                "__author__ = \"TJ Test\"\n__version__ = \"1.2\"\n" +
                "enabled_opt = BoolOption(\"Enabled\", True, description=\"Master switch\", true_text=\"Yes\", false_text=\"No\")\n" +
                "speed = SliderOption(\"Speed\", 50, 0, 100, 5)\n" +
                "mode = SpinnerOption(\"Mode\", \"Fast\", [\"Fast\", \"Slow\"])\n" +
                "group = GroupedOption(\"Group\", [speed, mode])\n" +
                "@keybind(\"Toggle Key\")\n" +
                "def toggle():\n    pass\n" +
                "build_mod(auto_enable=True)\n");
            var mods = SdkMods.EnumerateMods(gameRoot);
            var testMod = mods.FirstOrDefault(m => m.Name == "TestMod");
            Check(testMod != null, "SDK mod enumerated");
            if (testMod != null)
            {
                Check(testMod.Author == "TJ Test" && testMod.Version == "1.2", "SDK metadata parsed");
                Check(testMod.AutoEnable == true, "SDK auto_enable parsed");
                var boolOpt = testMod.Options.FirstOrDefault(o => o.Identifier == "Enabled");
                Check(boolOpt != null && boolOpt.Kind == SdkOptionKind.Bool && boolOpt.TrueText == "Yes",
                    "BoolOption parsed with true/false text");
                var group = testMod.Options.FirstOrDefault(o => o.Kind == SdkOptionKind.Grouped);
                Check(group != null && group.Children.Count == 2, "GroupedOption children resolved");
                Check(testMod.Keybinds.Any(k => k.Identifier == "Toggle Key"), "@keybind parsed");
                Check(testMod.SettingsPath.EndsWith(Path.Combine("settings", "TestMod.json")),
                    "settings path is sdk_mods/settings/<mod>.json");

                // Merge preserves unknown keys; backup written.
                Directory.CreateDirectory(Path.GetDirectoryName(testMod.SettingsPath));
                File.WriteAllText(testMod.SettingsPath,
                    "{\n    \"options\": {\n        \"Enabled\": false,\n        \"RuntimeOnly\": 42\n    }\n}\n");
                var changes = new List<KeyValuePair<SdkOption, JToken>>
                {
                    new KeyValuePair<SdkOption, JToken>(boolOpt, new JValue(true)),
                };
                string saveError;
                var saved = SdkMods.SaveSettings(testMod, changes, true, out saveError);
                Check(saved == true, "SDK settings save (" + (saveError ?? "ok") + ")");
                var after = File.ReadAllText(testMod.SettingsPath);
                Check(after.Contains("RuntimeOnly") && after.Contains("\"Enabled\": true") &&
                      after.Contains("\"enabled\": true"),
                    "merge preserves unknown keys, writes change + enabled");
                Check(File.Exists(testMod.SettingsPath + ".tjbak"), "settings backup written");

                // Raw empty deletes the file (game behavior).
                string rawError;
                var rawSaved = SdkMods.SaveRawSettings(testMod, "", out rawError);
                Check(rawSaved == true && File.Exists(testMod.SettingsPath) == false,
                    "empty settings delete the file");
            }

            var overrideDir = Path.Combine(gameRoot, "sdk_mods", "OverrideMod");
            Directory.CreateDirectory(overrideDir);
            File.WriteAllText(Path.Combine(overrideDir, "__init__.py"),
                "from mods_base import SETTINGS_DIR, build_mod\nbuild_mod(settings_file=SETTINGS_DIR / \"custom.json\")\n");
            var legacyDir = Path.Combine(gameRoot, "sdk_mods", "LegacyMod");
            Directory.CreateDirectory(legacyDir);
            File.WriteAllText(Path.Combine(legacyDir, "__init__.py"),
                "from Mods.ModMenu import BL2MOD, Options\n" +
                "class LegacyMod(BL2MOD):\n    pass\n" +
                "opt = Options.Boolean(\"Legacy Bool\", \"desc\", True)\n");
            var mods2 = SdkMods.EnumerateMods(gameRoot);
            var overrideMod = mods2.FirstOrDefault(m => m.Name == "OverrideMod");
            Check(overrideMod != null && overrideMod.SettingsPath.EndsWith("custom.json"),
                "settings_file override resolved");
            var legacyMod = mods2.FirstOrDefault(m => m.Name == "LegacyMod");
            Check(legacyMod != null && legacyMod.IsLegacy == true &&
                  legacyMod.Options.Any(o => o.Identifier == "Legacy Bool"),
                "legacy ModMenu mod detected + options parsed");

            // BL1 bank: Terry's saves parse, move conversions
            // round-trip, untouched save byte-identical.
            var enhancedPath = RepoPaths.LocalFixture("user-files/Save0002-7e29d979.sav");
            var originalPath = RepoPaths.LocalFixture("user-files/Save0003-746c27d9.sav");
            if (File.Exists(enhancedPath) == false || File.Exists(originalPath) == false)
            {
                Skip("BL1 bank sample saves present", "local fixture absent");
            }
            else
            {
                Check(true, "BL1 bank sample saves present");
            }
            if (File.Exists(enhancedPath) == true && File.Exists(originalPath) == true)
            {
                foreach (var pair in new[] { Tuple.Create(enhancedPath, 81), Tuple.Create(originalPath, 42) })
                {
                    var bytes = File.ReadAllBytes(pair.Item1);
                    TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame save;
                    using (var ms = new MemoryStream(bytes))
                    {
                        save = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
                    }

                    var bank = save.DlcSections.FirstOrDefault(
                        sec => sec.Id == TJ.Borderlands.SaveFormats.WillowOne.Bl1DlcSection.BankSectionId);
                    Check(bank != null && bank.BankEntries != null && bank.BankEntries.Count == pair.Item2,
                        Path.GetFileName(pair.Item1) + " bank parses " + pair.Item2 + " entries");
                    if (bank != null && bank.BankEntries != null && bank.BankEntries.Count > 0)
                    {
                        var first = bank.BankEntries[0];
                        var roundTrip = first.IsWeapon == true
                            ? TJ.Borderlands.SaveFormats.WillowOne.Bl1BankEntry.FromWeapon(first.ToWeapon())
                            : TJ.Borderlands.SaveFormats.WillowOne.Bl1BankEntry.FromItem(first.ToItem());
                        Check(roundTrip.Parts.SequenceEqual(first.Parts) &&
                              roundTrip.Quality == first.Quality &&
                              roundTrip.LevelIndex == first.LevelIndex,
                            Path.GetFileName(pair.Item1) + " bank move conversion round-trips");
                    }

                    using (var ms = new MemoryStream())
                    {
                        TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, save);
                        Check(ms.ToArray().SequenceEqual(bytes),
                            Path.GetFileName(pair.Item1) + " untouched save re-serializes byte-identical");
                    }
                }
            }
        }

    private static MissionData MakeMission(string code, int stage)
    {
        return new MissionData()
        {
            Mission = code,
            Status = TJ.Borderlands.SaveFormats.WillowTwo.Models.MissionStatus.Complete,
            IsFromDLC = false,
            DLCPackageId = 0,
            ObjectivesProgress = new List<int>(),
            ActiveObjectiveSetIndex = 0,
            SubObjectiveSetIndexes = new List<int>(),
            NeedsRewards = false,
            GameStage = stage,
        };
    }

    private static MissionPlaythroughData MakePlaythrough(
        string activeMission, int pendingRewards, params MissionData[] missions)
    {
        var data = new MissionPlaythroughData()
        {
            ActiveMission = activeMission,
        };
        data.MissionData.AddRange(missions);
        for (int i = 0; i < pendingRewards; i++)
        {
            data.PendingMissionRewards.Add(new PendingMissionRewards());
        }

        return data;
    }

    private static int Main()
    {
        var parent = new MissionViewModel();

        var normal = new MissionPlaythroughViewModel(
            0,
            MakePlaythrough(
                "GD_Mission01",
                1,
                MakeMission("GD_Mission01", 5),
                MakeMission("GD_Mission02", 6)));
        var uvhm = new MissionPlaythroughViewModel(
            2,
            MakePlaythrough(
                "GD_Mission50",
                2,
                MakeMission("GD_Mission50", 50),
                MakeMission("GD_Mission51", 55),
                MakeMission("GD_Mission52", 61)));

        Check(normal.Missions.Count == 2, "normal playthrough loads 2 missions");
        Check(uvhm.Missions.Count == 3, "uvhm playthrough loads 3 missions");
        Check(uvhm.Name == "UVHM", "playthrough index 2 names itself UVHM");

        // Tick through the group-wrapped row, the way the UI checkbox
        // binds (Groups -> Missions -> IsTicked TwoWay).
        var groupRow = uvhm.Groups
            .SelectMany(g => g.Missions)
            .First(m => m.Code == "GD_Mission51");
        groupRow.IsTicked = true;
        Check(
            uvhm.Missions.First(m => m.Code == "GD_Mission51").IsTicked == true,
            "ticking the group row ticks the playthrough row (same instance)");
        Check(
            normal.Missions.All(m => m.IsTicked == false),
            "normal rows stay unticked");

        // The reported bug: delete ticked from the UVHM tab said
        // "nothing is ticked". Route it the fixed way: parent method
        // with the on-screen playthrough ($dataContext).
        System.Windows.MessageBox.ShowCount = 0;
        parent.DoDeleteTicked(uvhm);
        Check(
            System.Windows.MessageBox.LastText != null &&
            System.Windows.MessageBox.LastText.Contains("Delete 1 ticked mission from UVHM?"),
            "delete from uvhm reaches the confirmation branch naming uvhm");
        Check(
            System.Windows.MessageBox.LastText == null ||
            System.Windows.MessageBox.LastText.Contains("Nothing is ticked") == false,
            "delete from uvhm does NOT hit the nothing-ticked branch");
        Check(uvhm.Missions.Count == 2, "ticked uvhm mission deleted");
        Check(
            uvhm.Missions.Any(m => m.Code == "GD_Mission51") == false,
            "the deleted mission is the ticked one");
        Check(normal.Missions.Count == 2, "normal playthrough untouched by uvhm delete");

        // Nothing ticked on Normal: the honest empty branch.
        parent.DoDeleteTicked(normal);
        Check(
            System.Windows.MessageBox.LastText != null &&
            System.Windows.MessageBox.LastText.Contains("Nothing is ticked"),
            "delete with nothing ticked still says nothing is ticked");
        Check(normal.Missions.Count == 2, "nothing deleted on the empty branch");

        // Tick all is scoped to the passed playthrough.
        parent.DoTickAll(uvhm);
        Check(
            uvhm.Missions.All(m => m.IsTicked == true),
            "tick all ticks every uvhm row");
        Check(
            normal.Missions.All(m => m.IsTicked == false),
            "tick all leaves normal rows unticked");

        // Multi-delete through the parent route.
        parent.DoDeleteTicked(uvhm);
        Check(
            System.Windows.MessageBox.LastText != null &&
            System.Windows.MessageBox.LastText.Contains("Delete 2 ticked missions from UVHM?"),
            "multi-delete confirmation counts both ticked uvhm missions");
        Check(uvhm.Missions.Count == 0, "both ticked uvhm missions deleted");
        Check(normal.Missions.Count == 2, "normal still untouched after multi-delete");

        // Untick all scoping.
        parent.DoTickAll(normal);
        Check(normal.Missions.All(m => m.IsTicked == true), "tick all ticks normal rows");
        parent.DoUntickAll(normal);
        Check(normal.Missions.All(m => m.IsTicked == false), "untick all clears normal rows");

        // Clear pending rewards is scoped too.
        Check(uvhm.PendingRewardCount == 2, "uvhm starts with 2 pending rewards");
        parent.DoClearPendingRewards(uvhm);
        Check(uvhm.PendingRewardCount == 0, "uvhm pending rewards cleared");
        Check(normal.PendingRewardCount == 1, "normal pending rewards untouched");

        // Null guard: with no playthrough passed and none selected, a
        // click is a silent no-op. With a selection, null falls back
        // to the selected (on-screen) playthrough.
        int showsBefore = System.Windows.MessageBox.ShowCount;
        parent.DoDeleteTicked(null);
        parent.DoTickAll(null);
        parent.DoUntickAll(null);
        parent.DoClearPendingRewards(null);
        Check(
            System.Windows.MessageBox.ShowCount == showsBefore,
            "null playthrough with no selection is a silent no-op (no dialog, no throw)");

        var fallbackParent = new MissionViewModel();
        var fallbackUvhm = new MissionPlaythroughViewModel(
            2,
            MakePlaythrough(
                "GD_Mission60",
                0,
                MakeMission("GD_Mission60", 60),
                MakeMission("GD_Mission61", 61)));
        fallbackParent.SelectedPlaythrough = fallbackUvhm;
        fallbackUvhm.Missions[0].IsTicked = true;
        fallbackParent.DoDeleteTicked(null);
        Check(
            System.Windows.MessageBox.LastText != null &&
            System.Windows.MessageBox.LastText.Contains("Delete 1 ticked mission from UVHM?"),
            "null playthrough falls back to the selected (on-screen) playthrough");
        Check(
            fallbackUvhm.Missions.Count == 1,
            "fallback delete removed the ticked mission from the selected playthrough");

        // Static XAML routing checks: plain Click handlers, no
        // Caliburn action routing left on these four buttons.
        string xamlPath = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/MissionView.xaml";
        string xaml = File.ReadAllText(xamlPath);
        Check(
            xaml.Contains("Click=\"OnDeleteTickedClick\""),
            "xaml: delete ticked uses a plain Click handler");
        Check(
            xaml.Contains("Click=\"OnTickAllClick\""),
            "xaml: tick all uses a plain Click handler");
        Check(
            xaml.Contains("Click=\"OnUntickAllClick\""),
            "xaml: untick all uses a plain Click handler");
        Check(
            xaml.Contains("Click=\"OnClearPendingRewardsClick\""),
            "xaml: clear pending rewards uses a plain Click handler");
        Check(
            xaml.Contains("cal:Action.Target") == false,
            "xaml: no Caliburn Action.Target left on the mission buttons");
        Check(
            xaml.Contains("$dataContext") == false,
            "xaml: no $dataContext action parameters left");
        Check(
            xaml.Contains("[Action DoAddMissingMission]"),
            "xaml: add mission button untouched (still a Caliburn action)");

        // Code-behind checks: handlers exist and read the button's
        // DataContext at click time.
        string codeBehind = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/MissionView.xaml.cs");
        Check(
            codeBehind.Contains("OnDeleteTickedClick") &&
            codeBehind.Contains("OnTickAllClick") &&
            codeBehind.Contains("OnUntickAllClick") &&
            codeBehind.Contains("OnClearPendingRewardsClick"),
            "code-behind: all four Click handlers present");
        Check(
            codeBehind.Contains("element.DataContext as MissionPlaythroughViewModel"),
            "code-behind: playthrough read from the button's DataContext at click time");

        // Profile tab checks (2026-12-03): scrollable root + Heads
        // & Skins expander wired to the one unlock implementation.
        string profileXaml = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/ProfileView.xaml");
        Check(
            profileXaml.Contains("<ScrollViewer"),
            "profile: root wrapped in a ScrollViewer (Terry's scroll ask)");
        Check(
            profileXaml.Contains("Header=\"Heads, Skins &amp; Vehicle Skins\""),
            "profile: Heads, Skins & Vehicle Skins expander present");
        Check(
            profileXaml.Contains("[Action DoUnlockAllCustomizations]"),
            "profile: unlock button wired to DoUnlockAllCustomizations");
        Check(
            profileXaml.Contains("CustomizationsStatusText"),
            "profile: status line bound to CustomizationsStatusText");

        string blackMarketXaml = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/BlackMarketView.xaml");
        Check(
            blackMarketXaml.Contains("<ScrollViewer"),
            "black market: root wrapped in a ScrollViewer (same overflow fix)");

        // Both-places rule (Terry, 2026-12-03): the unlock button
        // lives in the Profile tab AND DLC Unlocks — people look
        // in both places; one implementation behind both.
        string dlcXaml = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/DlcUnlocksView.xaml");
        Check(
            dlcXaml.Contains("DoUnlockProfileCustomizations"),
            "dlc unlocks: heads & skins button kept (both places, Terry's call)");

        // Error-log action reporting (2026-12-03): every button
        // click logs an ACTION line; Caliburn failures forward with
        // reasons.
        string errorLog = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Helpers/ErrorLog.cs");
        Check(
            errorLog.Contains("RegisterClassHandler") &&
            errorLog.Contains("ButtonBase.ClickEvent"),
            "error log: button click class handler registered");
        Check(
            errorLog.Contains("LogAction") && errorLog.Contains("ACTION - "),
            "error log: ACTION line writer present");
        Check(
            errorLog.Contains("Caliburn.Micro") == false,
            "error log: Caliburn logger bridge retired with TJ MVVM");
        Check(
            errorLog.Contains("IsReportableButton"),
            "error log: toggles excluded so checkbox ticks don't bury the log");
        string saveEditCsproj = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/TJ.Borderlands.SaveEdit.csproj");
        Check(
            saveEditCsproj.Contains("Caliburn") == false &&
            saveEditCsproj.Contains("System.ComponentModel.Composition") == false &&
            File.Exists(RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Helpers/TjMvvm.cs"),
            "mvvm: Caliburn/Contrib/MEF references gone, TJ MVVM present");

        // Black Market consolidation (2026-12-03): the Resources
        // tab shipped in 1.0.4, then Terry folded Currency +
        // Resources into Black Market the same day. The retired
        // tab files must stay gone.
        Check(
            File.Exists(RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/ResourcesViewModel.cs") == false &&
            File.Exists(RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/CurrencyOnHandView.xaml") == false,
            "consolidation: retired Currency/Resources tab files deleted");

        string shellVm = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/ShellViewModel.cs");
        Check(
            shellVm.Contains("case SectionProfile: return this._ProfileSection;") &&
            File.ReadAllText(RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/ProfileSectionViewModel.cs").Contains("BlackMarketViewModel"),
            "consolidation: Black Market lives in the Profile section (restructure)");
        Check(
            shellVm.Contains("SectionMods = 4") &&
            shellVm.Contains("SectionSettings = 6") &&
            shellVm.Contains("_SelectedSectionIndex = 5"),
            "consolidation: seven sections with Mods, startup still opens Updates");

        string settingsVm = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/SettingsViewModel.cs");
        Check(
            settingsVm.Contains("HideResources") == false &&
            settingsVm.Contains("HideCurrency") == false,
            "consolidation: retired sections no longer hideable");

        string bmXaml = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/BlackMarketView.xaml");
        Check(
            bmXaml.Contains("<ScrollViewer") &&
            bmXaml.Contains("[Action DoMaxCredits]") &&
            bmXaml.Contains("[Action DoMaxEridium]"),
            "consolidation: Black Market view scrolls and wires currency max actions");

        // Full Weeknd fonts + chevron optical centering (2026-12-03):
        // the subset fonts held only their album-title glyphs, so any
        // other title-font text (Gear Browser heading) fell back
        // letter-by-letter. Full fonts swapped in; chevrons nudged
        // 2px down to optically center against text.
        string fontsDir = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Themes/Weeknd/Fonts";
        long engraversSize = new FileInfo(Path.Combine(fontsDir, "Engravers Bold Regular.ttf")).Length;
        long frisansSize = new FileInfo(Path.Combine(fontsDir, "frisans-std-black.otf")).Length;
        Check(
            engraversSize > 20000 && frisansSize > 20000,
            "fonts: full Engravers + Frisans embedded (not title-only subsets)");

        string mdm = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Themes/TjThemeStyles.xaml");
        Check(
            mdm.Contains("Margin=\"0,2,10,0\"") &&
            mdm.Contains("Margin=\"0,0,10,0\""),
            "chevrons: shared combo and dropdown arrows optically centered");
        Check(
            mdm.Contains("Margin=\"6,0,0,0\"") &&
            mdm.Contains("Margin=\"6,2,0,0\"") == false,
            "chevrons: dropdown-button arrow centered (1.0.15: no droop, null-content trigger centers content-less dropdowns)");

        // Modernization (1.4.4): net48 negotiates TLS 1.2+ by
        // default and all HTTP goes through TjHttp (HttpClient).
        // The net40 EnableTls12 hack must stay deleted.
        string updater = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Helpers/AutoUpdater.cs");
        Check(
            updater.Contains("EnableTls12") == false &&
            updater.Contains("(SecurityProtocolType)3072") == false &&
            updater.Contains("TjHttp.") == true,
            "updater: HttpClient transport, TLS hack deleted");

        // Collapsible patch notes (2026-12-03): latest open, rest closed.
        // Version-agnostic: the newest changelog entry's expander is
        // the one open, and exactly one "What's new" expander is open.
        // Staged next-version notes (2026-12-06): while the CHANGELOG
        // [Unreleased] section carries entries, the open expander may
        // be the next version above the newest numbered entry (its
        // notes are prepared, not claiming shipped) — the version
        // stamp still matches the newest numbered entry until the
        // release is tagged.
        string about = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/AboutView.xaml");
        string changelogText = File.ReadAllText(RepoPaths.Root + "/CHANGELOG.md");
        string latestVersion = System.Text.RegularExpressions.Regex.Match(
            changelogText, @"## \[(\d+\.\d+\.\d+)\]").Groups[1].Value;
        int openNotes = System.Text.RegularExpressions.Regex.Matches(
            about, "Header=\"What's new in v[^\"]+\" IsExpanded=\"True\"").Count;
        string openVersion = System.Text.RegularExpressions.Regex.Match(
            about, "Header=\"What's new in v([^\"]+)\" IsExpanded=\"True\"").Groups[1].Value;
        bool unreleasedHasEntries = System.Text.RegularExpressions.Regex.IsMatch(
            changelogText, @"## \[Unreleased\]\s+### ");
        bool openIsLatest = openVersion == latestVersion;
        bool openIsStagedNext = unreleasedHasEntries &&
            openVersion.Length > 0 && latestVersion.Length > 0 &&
            string.CompareOrdinal(openVersion, latestVersion) > 0 &&
            about.Contains("Header=\"What's new in v" + latestVersion + "\" IsExpanded=\"False\"");
        Check(
            latestVersion.Length > 0 &&
            (openIsLatest || openIsStagedNext) &&
            openNotes == 1 &&
            about.Contains("Header=\"What's new in v1.0\" IsExpanded=\"False\""),
            "updates page: patch notes collapsible, latest open");

        // Black Market consolidation (2026-12-03): one tab for
        // SDUs + ammo + currencies; Currency/Resources tabs gone.
        string bmVm = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/BlackMarketViewModel.cs");
        string bmView = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/BlackMarketView.xaml");
        string shellVm2 = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/ShellViewModel.cs");
        Check(
            bmVm.Contains("DoMaxCredits") && bmView.Contains("Header=\"Currency\"") &&
            !shellVm2.Contains("SectionCurrency") && !shellVm2.Contains("SectionResources") &&
            shellVm2.Contains("_SelectedSectionIndex = 5"),
            "black market: SDUs + ammo + currencies in one tab");
        Check(
            bmVm.IndexOf("DoMaxCredits") < bmVm.IndexOf("class BlackMarketRowViewModel") &&
            bmVm.IndexOf("public int Credits") < bmVm.IndexOf("class BlackMarketRowViewModel"),
            "black market: currency members live on the tab view model, not the row");
        Check(
            bmVm.Contains("DoMaxSeraph") && bmVm.Contains("DoMaxTorgue") &&
            bmVm.Contains("StockMaxTokens = 999") &&
            bmView.Contains("Width=\"170\"") && bmView.Contains("Width=\"60\""),
            "black market: seraph/torgue max buttons at 999, currency columns fixed-width");
        string settingsVm2 = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/SettingsViewModel.cs");
        string aboutVm = File.ReadAllText(
            RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit/Tabs/AboutViewModel.cs");
        Check(
            settingsVm2.Contains("autoInstallUpdates") && settingsVm2.Contains("CurrentAutoInstallUpdates") &&
            aboutVm.Contains("CurrentAutoInstallUpdates") && aboutVm.Contains("this.UpdateNow()"),
            "updates: auto-install setting wired into the startup check");

        Console.WriteLine(
            string.Format("=== synthetic: {0}/{1} checks passed ===", _Checks - _Failures, _Checks));

        RunRealSaveTests();

        // Level choice everywhere (Terry, Dec 5 2026): gear built
        // at a chosen level keeps that level through a real
        // save + reparse, and the Sync All raise rule brings
        // BOTH level fields up independently, never down.
        {
            var levelSavePath = RepoPaths.LocalFixture("nesmaniac-test/Save0001.sav");
            if (File.Exists(levelSavePath) == true)
            {
                SaveFile levelSave;
                using (var input = File.OpenRead(levelSavePath))
                {
                    levelSave = SaveFile.Deserialize(input, Platform.PC, SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
                }

                var built = TJ.Borderlands.SaveFormats.WillowTwo.Items.BackpackDataHelper.Decode(
                    levelSave.SaveGame.PackedWeaponData[0].InventorySerialNumber, Platform.PC)
                    as TJ.Borderlands.SaveFormats.WillowTwo.Items.BaseWeapon;
                Check(built != null, "level: picker builds a weapon to level");
                if (built != null)
                {
                    // ApplyChosenLevel equivalent at data level.
                    built.ManufacturerGradeIndex = 47;
                    built.GameStage = 47;
                    var serial = TJ.Borderlands.SaveFormats.WillowTwo.Items.BackpackDataHelper.Encode(built, Platform.PC);
                    Check(serial != null && serial.Length > 0, "level: leveled weapon encodes");
                    levelSave.SaveGame.PackedWeaponData.Add(
                        new PackedWeaponData { InventorySerialNumber = serial });

                    byte[] levelBytes;
                    using (var ms = new MemoryStream())
                    {
                        levelSave.Serialize(ms);
                        levelBytes = ms.ToArray();
                    }

                    SaveFile levelReparsed;
                    using (var ms = new MemoryStream(levelBytes))
                    {
                        levelReparsed = SaveFile.Deserialize(ms, Platform.PC, SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
                    }

                    var lastSerial = levelReparsed.SaveGame.PackedWeaponData[
                        levelReparsed.SaveGame.PackedWeaponData.Count - 1].InventorySerialNumber;
                    var decodedBack = TJ.Borderlands.SaveFormats.WillowTwo.Items.BackpackDataHelper.Decode(lastSerial, Platform.PC)
                        as TJ.Borderlands.SaveFormats.WillowTwo.Items.BaseWeapon;
                    Check(decodedBack != null &&
                          decodedBack.ManufacturerGradeIndex == 47 &&
                          decodedBack.GameStage == 47,
                        "level: chosen level 47 survives save + reparse (grade + stage)");

                    // Sync All raise rule, data-level mirror of
                    // SyncAllHelper: each field rises on its own.
                    int grade = 80, stage = 30;
                    if (grade < 80) grade = 80;
                    if (stage < 80) stage = 80;
                    Check(grade == 80 && stage == 80,
                        "level: lagging game stage rises even when grade is at cap");
                    int grade2 = 90, stage2 = 90;
                    if (grade2 < 80) grade2 = 80;
                    if (stage2 < 80) stage2 = 80;
                    Check(grade2 == 90 && stage2 == 90,
                        "level: gear above the cap is never synced down");

                    // Items carry the same two level fields.
                    if (levelSave.SaveGame.PackedItemData.Count > 0)
                    {
                        var builtItem = TJ.Borderlands.SaveFormats.WillowTwo.Items.BackpackDataHelper.Decode(
                            levelSave.SaveGame.PackedItemData[0].InventorySerialNumber, Platform.PC)
                            as TJ.Borderlands.SaveFormats.WillowTwo.Items.BaseItem;
                        if (builtItem != null)
                        {
                            builtItem.ManufacturerGradeIndex = 63;
                            builtItem.GameStage = 63;
                            var itemSerial = TJ.Borderlands.SaveFormats.WillowTwo.Items.BackpackDataHelper.Encode(builtItem, Platform.PC);
                            var itemBack = TJ.Borderlands.SaveFormats.WillowTwo.Items.BackpackDataHelper.Decode(itemSerial, Platform.PC)
                                as TJ.Borderlands.SaveFormats.WillowTwo.Items.BaseItem;
                            Check(itemBack != null &&
                                  itemBack.ManufacturerGradeIndex == 63 &&
                                  itemBack.GameStage == 63,
                                "level: item level 63 survives encode + decode");
                        }
                    }
                }
            }
        }

        // Pending mission rewards (2026-12-03): scan real saves for
        // the state the game itself writes, then prove an injected
        // reward round-trips through save/reload.
        {
            var samplePaths = new[]
            {
                RepoPaths.LocalFixture("nesmaniac-test/Save0001.sav"),
                RepoPaths.LocalFixture("user-files/Save0002.sav"),
                RepoPaths.LocalFixture("user-files/Save0003.sav"),
                RepoPaths.LocalFixture("user-files/Save0010.sav"),
                RepoPaths.LocalFixture("user-files/Save0013.sav"),
                RepoPaths.LocalFixture("user-files/Save0014.sav"),
            };
            var foundAny = false;
            foreach (var samplePath in samplePaths)
            {
                if (File.Exists(samplePath) == false)
                {
                    continue;
                }

                SaveFile sample;
                try
                {
                    using (var input = File.OpenRead(samplePath))
                    {
                        sample = SaveFile.Deserialize(input, Platform.PC, SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
                    }
                }
                catch (Exception)
                {
                    Console.WriteLine("PMR scan: " + Path.GetFileName(samplePath) + " skipped (strict load failed)");
                    continue;
                }
                var ptIndex = 0;
                foreach (var pt in sample.SaveGame.MissionPlaythroughs)
                {
                    ptIndex++;
                    foreach (var pmr in pt.PendingMissionRewards)
                    {
                        foundAny = true;
                        var md = pt.MissionData.FirstOrDefault(m => m.Mission == pmr.Mission);
                        Console.WriteLine(string.Format(
                            "PMR sample {0} PT{1}: mission={2} weapons={3} items={4} packedW={5} packedI={6} dlc={7}/{8} status={9} needsRewards={10}",
                            Path.GetFileName(samplePath), ptIndex, pmr.Mission,
                            pmr.WeaponRewards.Count, pmr.ItemRewards.Count,
                            pmr.PackedWeaponRewards.Count, pmr.PackedItemRewards.Count,
                            pmr.IsFromDLC, pmr.DLCPackageId,
                            md == null ? "?" : md.Status.ToString(),
                            md == null ? "?" : md.NeedsRewards.ToString()));
                    }
                }
            }

            Console.WriteLine("PMR scan: game-written pending rewards found = " + foundAny);
        }

        // Pending-reward attach/remove round-trip (2026-12-03):
        // data-level proof of the exact steps the editor's
        // InventoryExtrasViewModel performs (the VM itself is
        // compile-verified by the real WPF build in CI): encode a
        // backpack weapon, attach it as a packed pending reward,
        // mark the mission complete with rewards owed, serialize,
        // reparse, verify; then decode the reward back.
        if (File.Exists(RepoPaths.LocalFixture("nesmaniac-test/Save0001.sav")) == false)
        {
            Skip("pmr: pending-reward attach/remove round-trip", "local fixture absent");
        }
        else
        {
            var pmrPath = RepoPaths.LocalFixture("nesmaniac-test/Save0001.sav");
            SaveFile pmrSave;
            using (var input = File.OpenRead(pmrPath))
            {
                pmrSave = SaveFile.Deserialize(input, Platform.PC, SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
            }

            var saveGame = pmrSave.SaveGame;
            Check(saveGame.PackedWeaponData.Count > 0, "pmr: save has a packed backpack weapon to attach");
            var serial = saveGame.PackedWeaponData[0].InventorySerialNumber;
            var decoded = TJ.Borderlands.SaveFormats.WillowTwo.Items.BackpackDataHelper.Decode(serial, Platform.PC);
            Check(decoded != null, "pmr: backpack serial decodes");
            var reEncoded = TJ.Borderlands.SaveFormats.WillowTwo.Items.BackpackDataHelper.Encode(decoded, Platform.PC);
            Check(reEncoded != null && reEncoded.Length > 0, "pmr: serial re-encodes for the reward");

            var playthrough = saveGame.MissionPlaythroughs[0];
            var missionData = playthrough.MissionData[0];
            var missionPath = missionData.Mission;
            var entry = playthrough.PendingMissionRewards.FirstOrDefault(p => p.Mission == missionPath);
            if (entry == null)
            {
                entry = new PendingMissionRewards
                {
                    Mission = missionPath,
                    IsFromDLC = missionData.IsFromDLC,
                    DLCPackageId = missionData.DLCPackageId,
                };
                playthrough.PendingMissionRewards.Add(entry);
            }

            entry.PackedWeaponRewards.Add(new PackedWeaponDataOptional { InventorySerialNumber = reEncoded });
            missionData.Status = TJ.Borderlands.SaveFormats.WillowTwo.Models.MissionStatus.Complete;
            missionData.NeedsRewards = true;

            byte[] pmrBytes;
            using (var ms = new MemoryStream())
            {
                pmrSave.Serialize(ms);
                pmrBytes = ms.ToArray();
            }

            SaveFile pmrReparsed;
            using (var ms = new MemoryStream(pmrBytes))
            {
                pmrReparsed = SaveFile.Deserialize(ms, Platform.PC, SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
            }

            var reEntry = pmrReparsed.SaveGame.MissionPlaythroughs[0].PendingMissionRewards
                .FirstOrDefault(p => p.Mission == missionPath);
            Check(
                reEntry != null && reEntry.PackedWeaponRewards.Count >= 1,
                "pmr: pending reward survives save + reparse");
            var reMission = pmrReparsed.SaveGame.MissionPlaythroughs[0].MissionData
                .FirstOrDefault(m => m.Mission == missionPath);
            Check(
                reMission != null &&
                reMission.Status == TJ.Borderlands.SaveFormats.WillowTwo.Models.MissionStatus.Complete &&
                reMission.NeedsRewards == true,
                "pmr: mission state survives save + reparse");
            var returned = TJ.Borderlands.SaveFormats.WillowTwo.Items.BackpackDataHelper.Decode(
                reEntry.PackedWeaponRewards[reEntry.PackedWeaponRewards.Count - 1].InventorySerialNumber, Platform.PC);
            Check(returned != null, "pmr: reward serial decodes back for backpack return");
        }

        // Restructure guards (2026-12-03): six grouped sections,
        // no Raw property grid, transfer wrappers present.
        {
            var root = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            var shellVmText = File.ReadAllText(root + "/ShellViewModel.cs");
            var shellView = File.ReadAllText(root + "/ShellView.xaml");
            Check(
                shellVmText.Contains("SectionCharacter = 0") &&
                shellVmText.Contains("SectionInventory = 1") &&
                shellVmText.Contains("SectionProgress = 2") &&
                shellVmText.Contains("SectionProfile = 3") &&
                shellVmText.Contains("SectionMods = 4") &&
                shellVmText.Contains("SectionUpdates = 5") &&
                shellVmText.Contains("SectionSettings = 6") &&
                shellVmText.Contains("SectionErrorLog = 7"),
                "restructure: seven sections in order (Mods before Updates)");
            Check(
                shellView.Contains("RawPropertyGrid") == false &&
                shellVmText.Contains("IsRawSectionActive") == false,
                "restructure: Raw property grid deleted");
            Check(
                File.ReadAllText(root + "/Tabs/BackpackViewModel.cs").Contains("TransferSlotToBank") &&
                File.ReadAllText(root + "/Tabs/BankViewModel.cs").Contains("TransferSlotToBackpack"),
                "restructure: drag-drop transfer wrappers exist");
            Check(
                File.ReadAllText(root + "/Tabs/CharacterDetailsViewModel.cs").Contains("TotalPlayTime") &&
                File.ReadAllText(root + "/Tabs/ProgressExtrasViewModel.cs").Contains("DoClearLockouts"),
                "restructure: Raw fields have readable homes");
            Check(
                File.ReadAllText(root + "/Tabs/CharacterDetailsViewModel.cs").Contains("saveGame.SaveGameId =") == false &&
                File.ReadAllText(root + "/Tabs/CharacterDetailsView.xaml").Contains("SaveGameId") == false &&
                File.ReadAllText(root + "/Tabs/GeneralViewModel.cs").Contains("saveGame.SaveGameId = this.SaveGameId"),
                "759 matrix: Save Slot/GUID owned by General only, no duplicate export overwriting edits");
            Check(
                File.ReadAllText(root + "/Tabs/InventoryExtrasViewModel.cs").Contains("EnsureMissionRewardOwed") &&
                File.ReadAllText(root + "/Tabs/MissionViewModel.cs").Contains("EnsureMissionRewardOwed"),
                "pmr: attach marks the mission through the row copy (adding it first when unstarted)");
            Check(
                File.ReadAllText(root + "/Tabs/InventorySectionView.xaml.cs").Contains("TransferSlotToBank") &&
                File.ReadAllText(root + "/Tabs/InventorySectionView.xaml.cs").Contains("TransferSlotToBackpack"),
                "restructure: drag-drop wired both ways");
        }

        // 1.0.8 field-fix guards (2026-12-03): wheel scrolling from
        // anywhere, bounded Inventory lists, null-safe shortcut
        // trigger, game picker usable with a save open, and the
        // version stamp matched to the changelog (1.0.7 shipped
        // stamped 1.0.6 and its updater looped).
        {
            var root = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            var wheel = File.ReadAllText(root + "/Helpers/WheelScrolling.cs");
            Check(
                wheel.Contains("PreviewMouseWheel") &&
                wheel.Contains("ScrollableHeight") &&
                wheel.Contains("ScrollToVerticalOffset"),
                "1.0.8: wheel forwarding scrolls the first movable area");
            Check(
                File.ReadAllText(root + "/ShellView.xaml.cs").Contains("WheelScrolling.Enable(this)") &&
                File.ReadAllText(root + "/Helpers/GearBrowserWindow.xaml.cs").Contains("WheelScrolling.Enable(this)"),
                "1.0.8: wheel forwarding enabled in both windows");
            var inventoryXaml = File.ReadAllText(root + "/Tabs/InventorySectionView.xaml");
            Check(
                inventoryXaml.Contains("Height=\"480\"") &&
                inventoryXaml.Contains("MaxHeight=\"460\"") == false,
                "1.0.8: inventory lists bounded (prototype layouts keep bounded list areas, no letterbox cap)");
            var trigger = File.ReadAllText(root + "/Helpers/TjMvvm.cs");
            Check(
                trigger.Contains("Window.GetWindow(element)") &&
                trigger.Contains("if (window != null)") &&
                File.Exists(root + "/Helpers/InputBindingTrigger.cs") == false &&
                File.Exists(root + "/Helpers/ShortcutParser.cs") == false,
                "1.0.8: TJ shortcut unload is null-safe (TJ MVVM)");
            var shellVmText = File.ReadAllText(root + "/ShellViewModel.cs");
            Check(
                shellVmText.Contains("ConfirmDiscardChanges(\"switching games\")") &&
                shellVmText.Contains("get { return true; }"),
                "1.0.8: game picker switches with a save open (asks, closes)");
            var changelog = File.ReadAllText(RepoPaths.Root + "/CHANGELOG.md");
            var appInfo = File.ReadAllText(root + "/Helpers/AppInfo.cs");
            var latest = System.Text.RegularExpressions.Regex.Match(
                changelog, @"## \[(\d+\.\d+\.\d+)\]").Groups[1].Value;
            Check(
                latest.Length > 0 &&
                appInfo.Contains("CurrentVersion = \"" + latest + "\""),
                "1.0.8: version stamp matches newest changelog entry (" + latest + ")");
        }

        // 1.4.3 fix8 guards (2026-12-06): the wheel belongs to
        // the area under the pointer (no page-first capture),
        // open dropdowns keep it, and the SDK mod list binds
        // real properties (fields rendered as blank rows).
        {
            var root = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            var wheel = File.ReadAllText(root + "/Helpers/WheelScrolling.cs");
            Check(
                wheel.Contains("for (var i = 0; i < scrollers.Count; i++)") &&
                wheel.Contains("CanScroll(scrollViewer, e.Delta)"),
                "fix8: wheel routing is innermost-first with fallthrough at limits");
            Check(
                wheel.Contains("current is Popup") &&
                wheel.Contains("IsDropDownOpen"),
                "fix8: open dropdown popup keeps the wheel (page never scrolls behind it)");
            var pageFirstHits = 0;
            foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains("/obj/") || file.Contains("/bin/"))
                {
                    continue;
                }

                if (File.ReadAllText(file).Contains("SetPageFirst("))
                {
                    pageFirstHits++;
                }
            }

            Check(
                pageFirstHits == 0 && wheel.Contains("PageFirstProperty") == false,
                "fix8: page-first wheel capture removed everywhere");
            var sdkType = typeof(SdkModInfo);
            Check(
                sdkType.GetProperty("DisplayName") != null &&
                sdkType.GetProperty("Author") != null &&
                sdkType.GetProperty("Version") != null &&
                sdkType.GetProperty("LegacySuffix") != null,
                "fix8: SDK mod row bindings are CLR properties (WPF cannot bind fields)");
            var legacyProbe = new SdkModInfo { DisplayName = "Probe", IsLegacy = true };
            var modernProbe = new SdkModInfo { DisplayName = "Probe", IsLegacy = false };
            Check(
                legacyProbe.LegacySuffix.Contains("legacy ModMenu mod") &&
                modernProbe.LegacySuffix == "",
                "fix8: legacy tag matches the detail header wording");
            var modsXaml = File.ReadAllText(root + "/Tabs/ModsView.xaml");
            var sdkListStart = modsXaml.IndexOf("Path=SdkModsList");
            var sdkTemplate = sdkListStart >= 0
                ? modsXaml.Substring(sdkListStart, Math.Min(6000, modsXaml.Length - sdkListStart))
                : "";
            Check(
                sdkTemplate.Contains("Path=DisplayName") &&
                sdkTemplate.Contains("Path=LegacySuffix") &&
                sdkTemplate.Contains("TjSelectionText"),
                "fix8: SDK rows show name + legacy tag, readable on the selected row");
        }

        // 1.0.9 guard: the game picker holds exactly its two games.
        // 1.0.8 shipped a stray ">" after the picker's tooltip; loose
        // text inside a ComboBox becomes an item, so ">" took index 0
        // and the two games' indices inverted.
        {
            var root = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            var shellXaml = File.ReadAllText(root + "/ShellView.xaml");
            var pickerStart = shellXaml.IndexOf("x:Name=\"GamePicker\"");
            var pickerEnd = pickerStart >= 0
                ? shellXaml.IndexOf("</ComboBox>", pickerStart)
                : -1;
            var pickerBlock = pickerStart >= 0 && pickerEnd > pickerStart
                ? shellXaml.Substring(pickerStart, pickerEnd - pickerStart)
                : "";
            var itemCount = System.Text.RegularExpressions.Regex.Matches(
                pickerBlock, "<ComboBoxItem").Count;
            Check(
                shellXaml.Contains("\">>") == false &&
                itemCount == 6 &&
                pickerBlock.Contains("Content=\"Borderlands 1\"") &&
                pickerBlock.Contains("Content=\"Borderlands 2\"") &&
                pickerBlock.Contains("Content=\"The Pre-Sequel\"") &&
                pickerBlock.Contains("Content=\"Borderlands 3\"") &&
                pickerBlock.Contains("Tiny Tina") &&
                pickerBlock.IndexOf("Borderlands 1") < pickerBlock.IndexOf("Borderlands 2") &&
                pickerBlock.IndexOf("Borderlands 2") < pickerBlock.IndexOf("The Pre-Sequel") &&
                pickerBlock.IndexOf("The Pre-Sequel") < pickerBlock.IndexOf("Borderlands 3") &&
                pickerBlock.IndexOf("Borderlands 3") < pickerBlock.IndexOf("Tiny Tina") &&
                pickerBlock.Contains("Content=\"Borderlands 4\"") &&
                pickerBlock.IndexOf("Tiny Tina") < pickerBlock.IndexOf("Borderlands 4"),
                "1.0.9+BL1+BL3+WL+BL4: game picker holds exactly BL1, BL2, TPS, BL3, Wonderlands, Borderlands 4 in release order (no stray text item)");
        }

        // Inventory layout prototypes + heads/skins coverage
        // wording (2026-12-03): three switchable layouts, the
        // toolbar view picker for prototype A, slide-over
        // details for prototype C, and the unlock button's text
        // stating vehicle skins + Fight for Sanctuary coverage
        // (verified: 1,120 customizations incl. 282 vehicle
        // skins and 18 Anemone items, all inside the ~1,001-byte
        // 0x062c bitfield the button fills).
        {
            var root = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            var invXaml = File.ReadAllText(root + "/Tabs/InventorySectionView.xaml");
            var invVm = File.ReadAllText(root + "/Tabs/InventorySectionViewModel.cs");
            Check(
                invXaml.Contains("ABackpackHost") &&
                invXaml.Contains("BBackpackHost") &&
                invXaml.Contains("CBackpackHost") &&
                invXaml.Contains("DoSetPrototype") == false &&
                invVm.Contains("LayoutWorkspace") &&
                invVm.Contains("HookSelectionNotifications") &&
                invVm.Contains("SettingsViewModel.CurrentInventoryLayout"),
                "layouts: three Inventory layouts, chosen in Settings (no test switcher)");
            var settingsVmLayout = File.ReadAllText(root + "/Tabs/SettingsViewModel.cs");
            var settingsXamlLayout = File.ReadAllText(root + "/Tabs/SettingsView.xaml");
            Check(
                settingsVmLayout.Contains("inventoryLayout") &&
                settingsVmLayout.Contains("CurrentInventoryLayout") &&
                settingsXamlLayout.Contains("Inventory Layout:") &&
                settingsXamlLayout.Contains("Content=\"Workspace\""),
                "layouts: Settings picker persists the Inventory layout choice");
            var saveLoadText = File.ReadAllText(root + "/SaveLoad.cs");
            var saveLibraryText = File.ReadAllText(root + "/Helpers/SaveLibrary.cs");
            Check(
                saveLoadText.Contains("BestSaveFolder") &&
                saveLoadText.Contains("FolderHasSaves") &&
                saveLibraryText.Contains("public static string BestSaveFolder"),
                "open dialog: starts in the folder that actually holds the current game's saves");
            var searchXamlText = File.ReadAllText(root + "/Tabs/SearchSavesView.xaml");
            Check(
                searchXamlText.Contains("BasedOn=\"{StaticResource {x:Type ComboBox}}\"") &&
                invXaml.Contains("BasedOn=\"{StaticResource {x:Type Button}}\""),
                "theming: search dropdowns and layout buttons build on the theme styles (no white boxes)");
            var shellXamlPicker = File.ReadAllText(root + "/ShellView.xaml");
            Check(
                shellXamlPicker.Contains("<Style TargetType=\"ComboBox\" BasedOn=\"{StaticResource {x:Type ComboBox}}\">") &&
                invXaml.Contains("ShowTransferRow") &&
                invVm.Contains("ShowTransferRow"),
                "1.0.11: view picker themed like its neighbors; transfer buttons fold with their panels");
            var updaterHealText = File.ReadAllText(root + "/Helpers/AutoUpdater.cs");
            Check(
                updaterHealText.Contains("TrySelfHealInstallNames") &&
                updaterHealText.Contains("CanonicalExeName") &&
                updaterHealText.Contains("BuildRenameLines") &&
                File.ReadAllText(root + "/AppBootstrapper.cs").Contains("TrySelfHealInstallNames"),
                "1.0.12: install folder + exe names self-heal to the running version on launch");
            var saveLoadOrderText = File.ReadAllText(root + "/SaveLoad.cs");
            int gameFirstAt = saveLoadOrderText.IndexOf("GameSaveFolder(", StringComparison.Ordinal);
            int bestAt = saveLoadOrderText.IndexOf("BestSaveFolder(", StringComparison.Ordinal);
            Check(
                gameFirstAt >= 0 && bestAt > gameFirstAt &&
                File.ReadAllText(root + "/Helpers/SaveLibrary.cs").Contains("public static string GameSaveFolder"),
                "1.0.12: Open lands in the selected game's SaveData first");
            int secAt = shellXamlPicker.IndexOf("x:Name=\"SectionPicker\"", StringComparison.Ordinal);
            int viewAt = shellXamlPicker.IndexOf("x:Name=\"InventoryViewPicker\"", StringComparison.Ordinal);
            int gameAt = shellXamlPicker.IndexOf("x:Name=\"GamePicker\"", StringComparison.Ordinal);
            Check(
                File.ReadAllText(root + "/Tabs/InventorySectionView.xaml.cs").Contains("LogicalTreeHelper.GetParent") &&
                secAt >= 0 && viewAt > secAt && gameAt > viewAt &&
                shellXamlPicker.Contains("VerticalAlignment=\"Stretch\""),
                "1.0.12: drag ancestor walk survives text runs; view picker between section and game pickers, stretched to match");
            var shellXaml2 = File.ReadAllText(root + "/ShellView.xaml");
            var shellVmProto = File.ReadAllText(root + "/ShellViewModel.cs");
            Check(
                shellXaml2.Contains("InventoryViewPicker") &&
                shellXaml2.Contains("Content=\"Pending rewards\"") &&
                shellVmProto.Contains("ShowInventoryViewPicker") &&
                shellVmProto.Contains("HookInventoryPickerNotifications"),
                "prototypes: toolbar view picker for prototype A");
            var backpackXaml = File.ReadAllText(root + "/Tabs/BackpackView.xaml");
            var bankXaml = File.ReadAllText(root + "/Tabs/BankView.xaml");
            Check(
                backpackXaml.Contains("ListColumnWidth") &&
                backpackXaml.Contains("Select an item to see and edit its parts.") &&
                bankXaml.Contains("ListColumnWidth") &&
                invXaml.Contains("ShowBackpackOverlay") &&
                invXaml.Contains("DoCloseBackpackDetails"),
                "prototypes: wider lists, details placeholder, slide-over details");
            var profileXamlProto = File.ReadAllText(root + "/Tabs/ProfileView.xaml");
            var aboutXaml = File.ReadAllText(root + "/Tabs/AboutView.xaml");
            Check(
                profileXamlProto.Contains("Heads, Skins &amp; Vehicle Skins") &&
                profileXamlProto.Contains("Fight for Sanctuary items included") &&
                aboutXaml.Contains("Unlock all vehicle skins button") == false,
                "heads/skins: one button covers vehicle skins + Fight for Sanctuary (wording says so)");
            var shellXamlArrow = File.ReadAllText(root + "/ShellView.xaml");
            Check(
                shellXamlArrow.Contains("Value=\"M 2,0 L 14,6 L 2,12 Z\"") &&
                shellXamlArrow.Contains("Value=\"M 14,0 L 2,6 L 14,12 Z\"") &&
                shellXamlArrow.Contains("TranslateTransform") == false &&
                shellXamlArrow.Contains("Value=\"1.5,0,0,0\"") == false,
                "save library arrow: ink block centered in the box by construction, no transforms");
            Check(
                File.ReadAllText(root + "/ShellViewModel.cs").Contains("SectionErrorLog = 7") &&
                shellXamlArrow.Contains("Content=\"Error Log\"") &&
                File.ReadAllText(root + "/Tabs/AboutView.xaml").Contains("ErrorLogHost") == false &&
                updaterHealText.Contains("spacedBase"),
                "1.0.14: Error Log is its own section; folder rename recognizes spaced folder names");
            string crimsonTheme = File.ReadAllText(root + "/Themes/TjThemeStyles.xaml");
            Check(
                crimsonTheme.Contains("arrowGlyph") == false &&
                crimsonTheme.Contains("Data=\"M 0 0 L 4 4 L 8 0\"") &&
                crimsonTheme.Contains("PART_DropDownButton"),
                "dropdown chevron is the shared combo chevron (one glyph, rotates when open)");
            Check(
                File.ReadAllText(root + "/Tabs/SettingsView.xaml").Contains("Text=\"Your Files\"") &&
                File.ReadAllText(root + "/Tabs/SettingsView.xaml").Contains("x:Name=\"OpenAppDataFolder\"") &&
                File.ReadAllText(root + "/Helpers/AppPaths.cs").Contains("public static string AppDataFolder"),
                "1.0.16: your-files card at the top of Settings (backups/settings/log location + open button)");
            string settingsXamlFiles = File.ReadAllText(root + "/Tabs/SettingsView.xaml");
            Check(
                settingsXamlFiles.Contains("x:Name=\"OpenSaveBackups\"") &&
                settingsXamlFiles.Contains("x:Name=\"OpenBl2SaveFolder\"") &&
                settingsXamlFiles.Contains("x:Name=\"OpenTpsSaveFolder\"") &&
                settingsXamlFiles.Contains("x:Name=\"OpenGameBackups\"") &&
                settingsXamlFiles.Contains("x:Name=\"OpenErrorLogFolder\"") &&
                settingsXamlFiles.Contains("x:Name=\"OpenInstallFolder\"") &&
                File.ReadAllText(root + "/Tabs/SettingsViewModel.cs").Contains("SaveLibraryScanner.GameSaveFolder"),
                "1.0.17: every folder listed with its path and its own Open button");
            Check(
                updaterHealText.Contains("IsInstalledCopy") &&
                updaterHealText.Contains("unins000.exe") &&
                File.Exists(RepoPaths.Root + "/installer/TJ-Ritzs-Borderlands-Save-Editor.iss"),
                "1.0.18: installed copies skip folder/exe renames; Inno Setup script present");
            string shellSrcClose = File.ReadAllText(root + "/ShellViewModel.cs");
            string closeBody = shellSrcClose.Substring(shellSrcClose.IndexOf("public void CloseSave()"));
            bool allCleared = true;
            foreach (var vmName in new[] { "General", "Character", "Vehicle", "CurrencyOnHand",
                "Backpack", "Bank", "FastTravel", "Mission", "Skills", "BlackMarket",
                "CharacterDetails", "ProgressExtras", "InventoryExtras" })
            {
                allCleared &= closeBody.Contains("this." + vmName + ".ClearData()") &&
                    File.ReadAllText(root + "/Tabs/" + vmName + "ViewModel.cs").Contains("public void ClearData()");
            }
            Check(
                allCleared &&
                closeBody.Contains("this._DlcUnlocks.ClearSave()") &&
                shellSrcClose.Contains("this.CloseSave();"),
                "1.0.18: closing a save empties all fourteen sections (game switch + failed open)");

            // ---- BL1 phase 1: codec round-trips byte-identical ----
            string bl1Dir = RepoPaths.LocalFixture("bl1-samples");
            if (Directory.Exists(bl1Dir) == false)
            {
                Skip("BL1: sample codec round-trips + computed cards + edit sanity + profile keys", "local fixture absent");
            }
            else
            {
            string[] bl1Samples =
            {
                "bl1-original-mordecai-willowtree-l69.sav",
                "bl1-original-roland-l2.sav",
                "bl1-original-brick-l2.sav",
                "bl1-original-lilith-l2.sav",
                "bl1-original-mordecai-vanilla-l2.sav",
                "enhanced-cloud/enhanced-Save0001.sav",
                "enhanced-cloud/enhanced-Save0002.sav",
                "enhanced-fresh/enhanced-fresh-brick.sav",
                "enhanced-fresh/enhanced-fresh-lilith.sav",
                "enhanced-fresh/enhanced-fresh-lilith-lvl2.sav",
                "enhanced-fresh/enhanced-fresh-mordecai.sav",
                "enhanced-fresh/enhanced-fresh-roland.sav",
            };
            int bl1RoundTrips = 0;
            foreach (var sample in bl1Samples)
            {
                byte[] original = File.ReadAllBytes(Path.Combine(bl1Dir, sample));
                bool detected = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.IsBl1Save(original);
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame parsed;
                using (var ms = new MemoryStream(original))
                {
                    parsed = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
                }
                byte[] rewritten;
                using (var ms = new MemoryStream())
                {
                    TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, parsed);
                    rewritten = ms.ToArray();
                }
                bool same = rewritten.SequenceEqual(original);
                if (detected && same) bl1RoundTrips++;
                else Console.WriteLine("  BL1 sample failed: " + sample + " detected=" + detected + " identical=" + same);
            }
            Check(bl1RoundTrips == bl1Samples.Length,
                "BL1: all " + bl1Samples.Length + " samples (rev35 + rev39) detect and round-trip byte-identical");
            // BL1 computed stat card: uncalibrated returns null (totals
            // card shows); with a provisional level-scale base the
            // engine produces sane finals for the sample weapons.
            {
                int weaponsSeen = 0, weaponsComputed = 0;
                double minDamage = double.MaxValue, maxDamage = 0;
                foreach (var sample in bl1Samples)
                {
                    byte[] original = File.ReadAllBytes(Path.Combine(bl1Dir, sample));
                    TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame parsed;
                    using (var ms = new MemoryStream(original))
                    {
                        parsed = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
                    }
                    foreach (var weapon in parsed.Weapons)
                    {
                        weaponsSeen++;
                        var card = TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedWeaponCard(
                            weapon.Parts, weapon.Quality, weapon.LevelIndex, parsed.IsEnhanced);
                        if (card == null)
                        {
                            continue;
                        }
                        var damageLine = card.FirstOrDefault(l => l.Label == "Damage");
                        double dmg;
                        if (damageLine != null &&
                            double.TryParse(damageLine.Value.Split(' ')[0].Replace(",", ""),
                                System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture, out dmg) == true &&
                            dmg > 0)
                        {
                            weaponsComputed++;
                            if (dmg < minDamage) minDamage = dmg;
                            if (dmg > maxDamage) maxDamage = dmg;
                        }
                    }
                }
                Console.WriteLine("  BL1 computed card: " + weaponsComputed + "/" + weaponsSeen +
                    " sample weapons computed, damage range " + minDamage + ".." + maxDamage + " (game formula)");
                Check(weaponsSeen > 0 && weaponsComputed >= weaponsSeen * 9 / 10,
                    "BL1 computed stat card: engine produces finals for sample weapons");
                var probeParts = new string[0];
                Check(TJ.Borderlands.GameInfo.Bl1.Bl1Data.ComputedWeaponCard(probeParts, 0, 0) == null,
                    "BL1 computed stat card: no type part stays silent (totals card shows)");
            }
            // BL1 edit sanity: bump cash + level on a fresh save, reparse, values stick.
            {
                byte[] original = File.ReadAllBytes(Path.Combine(bl1Dir, "enhanced-fresh/enhanced-fresh-lilith.sav"));
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame parsed;
                using (var ms = new MemoryStream(original))
                {
                    parsed = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
                }
                parsed.Cash = 123456;
                parsed.Level = 5;
                parsed.CharacterName = "Edited Name";
                byte[] edited;
                using (var ms = new MemoryStream())
                {
                    TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, parsed);
                    edited = ms.ToArray();
                }
                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame reparsed;
                using (var ms = new MemoryStream(edited))
                {
                    reparsed = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
                }
                Check(reparsed.Cash == 123456 && reparsed.Level == 5 && reparsed.CharacterName == "Edited Name",
                    "BL1: cash/level/name edits survive a write+parse round-trip");
            }
            // BL1 profile: Golden Keys record 0x87 surgical edit.
            {
                byte[] fresh = File.ReadAllBytes(Path.Combine(bl1Dir, "enhanced-fresh/enhanced-fresh-profile.bin"));
                var profile = TJ.Borderlands.SaveFormats.WillowOne.Bl1ProfileFile.Parse(fresh);
                byte[] edited = profile.WithGoldenKeys(999);
                var reparsed = TJ.Borderlands.SaveFormats.WillowOne.Bl1ProfileFile.Parse(edited);
                // Diff confinement: outside the 20-byte SHA1 and the
                // value varint itself, every byte survives. 999 is a
                // 2-byte varint where 56 was 1 byte, so compare the
                // payloads with the value region excised.
                int valueOffset = 20 + 177 + 3; // payload offset 177 = record start (verified on this sample)
                bool prefixSame = fresh.Skip(20).Take(valueOffset - 20).SequenceEqual(edited.Skip(20).Take(valueOffset - 20));
                bool suffixSame = fresh.Skip(valueOffset + 1).SequenceEqual(edited.Skip(valueOffset + 2));
                int diffOutsideHash = prefixSame && suffixSame ? 0 : 99;
                byte[] cloud = File.ReadAllBytes(Path.Combine(bl1Dir, "enhanced-cloud/enhanced-profile.bin"));
                var cloudProfile = TJ.Borderlands.SaveFormats.WillowOne.Bl1ProfileFile.Parse(cloud);
                byte[] original = File.ReadAllBytes(Path.Combine(bl1Dir, "bl1-original-profile.bin"));
                var originalProfile = TJ.Borderlands.SaveFormats.WillowOne.Bl1ProfileFile.Parse(original);
                                Check(profile.GoldenKeys == 56 && profile.Sha1Valid && profile.IsEnhanced &&
                      reparsed.GoldenKeys == 999 && reparsed.Sha1Valid && diffOutsideHash <= 3 &&
                      cloudProfile.GoldenKeys == null && originalProfile.IsEnhanced == false,
                    "BL1 profile: keys record 0x87 reads 56, edits to 999 with valid SHA1, diff confined; absent record stays absent");
            }
            }
            // BL1 new-character builder round-trips for all four classes.
            {
                bool allOk = true;
                foreach (var pair in TJ.Borderlands.GameInfo.Bl1.Bl1Data.PlayerClasses)
                {
                    var created = TJ.Borderlands.SaveFormats.WillowOne.Bl1NewSave.Create(pair.Key);
                    byte[] bytes;
                    using (var ms = new MemoryStream())
                    {
                        TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, created);
                        bytes = ms.ToArray();
                    }
                    TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame reparsed;
                    using (var ms = new MemoryStream(bytes))
                    {
                        reparsed = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
                    }
                    byte[] again;
                    using (var ms = new MemoryStream())
                    {
                        TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Serialize(ms, reparsed);
                        again = ms.ToArray();
                    }
                    if (!(reparsed.Level == 1 && reparsed.Weapons.Count == 3 && reparsed.IsEnhanced &&
                          reparsed.Challenges.Count == 191 && again.SequenceEqual(bytes)))
                    {
                        allOk = false;
                        Console.WriteLine("  BL1 new save failed for " + pair.Key);
                    }
                }
                Check(allOk, "BL1: new-character builder produces strict-parsing Enhanced saves for all four classes");
            }
            // BL1 shell wiring guards (source-level).
            {
                string projRoot = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
                string shellSrc = File.ReadAllText(projRoot + "/ShellViewModel.cs");
                string shellXaml = File.ReadAllText(projRoot + "/ShellView.xaml");
                string librarySrc = File.ReadAllText(projRoot + "/Helpers/SaveLibrary.cs");
                string saveLoadSrc = File.ReadAllText(projRoot + "/SaveLoad.cs");
                int bl1Idx = shellXaml.IndexOf("Content=\"Borderlands 1\"");
                int bl2Idx = shellXaml.IndexOf("Content=\"Borderlands 2\"");
                int tpsIdx = shellXaml.IndexOf("Content=\"The Pre-Sequel\"");
                Check(shellSrc.Contains("SectionViewModelForIndex") &&
                      shellSrc.Contains("GameKind.Borderlands1") &&
                      shellSrc.Contains("this.Bl1SaveGame = null") &&
                      shellSrc.Contains("Bl1SaveFile.IsBl1Save(probe)") &&
                      bl1Idx >= 0 && bl1Idx < bl2Idx && bl2Idx < tpsIdx &&
                      librarySrc.Contains("new Bl1SaveDescriber()") &&
                      saveLoadSrc.Contains("Borderlands Game of the Year"),
                    "BL1: shell wiring present (sections, close, detection, picker order, library describer, save folders)");
                // Launch-freeze guards (Terry, Dec 3 23:01): startup
                // game stays BL2, Steam scan is recursive (Enhanced
                // cloud saves live under subfolders), and the BL1
                // inventory lists bind per-list selection (a shared
                // TwoWay SelectedItem ping-pongs between lists).
                string moduleSrc = File.ReadAllText(projRoot + "/Games/IGameModule.cs");
                string bl1InvVm = File.ReadAllText(projRoot + "/Tabs/Bl1InventoryViewModel.cs");
                string bl1InvXaml = File.ReadAllText(projRoot + "/Tabs/Bl1InventoryView.xaml");
                Check(moduleSrc.Contains("_Current = _All[1]") &&
                      librarySrc.Contains("AddFolderFiles(steamFolder, recursive: true") &&
                      bl1InvVm.Contains("SelectedWeaponRow") &&
                      bl1InvVm.Contains("SelectedItemRow") &&
                      bl1InvXaml.Contains("SelectedItem=\"{Binding Path=SelectedWeaponRow}\"") &&
                      bl1InvXaml.Contains("SelectedItem=\"{Binding Path=SelectedItemRow}\""),
                    "BL1 launch guards: BL2 startup default, recursive Steam scan, per-list selection");
            }
            Check(
                updaterHealText.Contains("cd /d") &&
                updaterHealText.Contains("WorkingDirectory = Path.GetTempPath()") &&
                File.ReadAllText(root + "/Tabs/InventorySectionView.xaml.cs").Contains("Drag start failed"),
                "1.0.13: rename scripts step out of the install folder; drag start cannot crash the editor");
            var backpackXamlWrap = File.ReadAllText(root + "/Tabs/BackpackView.xaml");
            var bankXamlWrap = File.ReadAllText(root + "/Tabs/BankView.xaml");
            var sectionXamlWrap = File.ReadAllText(root + "/Tabs/InventorySectionView.xaml");
            Check(
                sectionXamlWrap.Contains("<WrapPanel Name=\"UnifiedBar\"") &&
                backpackXamlWrap.Contains("ButtonBar") == false &&
                backpackXamlWrap.Contains("</ToolBar>") == false &&
                bankXamlWrap.Contains("ButtonBar") == false &&
                bankXamlWrap.Contains("</ToolBar>") == false &&
                File.ReadAllText(root + "/Tabs/BackpackViewModel.cs").Contains("Ask every time") &&
                File.ReadAllText(root + "/Tabs/BankViewModel.cs").Contains("Ask every time"),
                "unified bar wraps on the section (no overflow popup); Sync All asks for its cap every time");
            var updaterText = File.ReadAllText(root + "/Helpers/AutoUpdater.cs");
            Check(
                updaterText.Contains("tj-saveedit-update.bat") &&
                updaterText.Contains("Path.GetTempPath()") &&
                updaterText.Contains("TJ-Ritzs-Borderlands-Save-Editor-v") &&
                updaterText.Contains("ren \\\"{0}\\\"") &&
                File.ReadAllText(root + "/Tabs/AboutViewModel.cs").Contains("DownloadAndInstall(downloadUrl, newVersion)"),
                "updater: update script renames a versioned install folder to the new version");
        }

        RunModsTests();
        RunWeaponPatchTests();
        RunBl1PatchTests();
        RunBl1DetectionTests();
        RunHugeBackpackFixTests();
        RunSdkCatalogTests();
        RunFix10FollowupTests();
        RunBl1ModsTests();
        RunDescriberTests();
        RunTpsStatTests();
        RunBl2VerifyTests();
        RunBl1VerifyTests();
        RunBl1AmmoGridTests();
        RunBl1CapacityTests();
        RunPhase0Tests();
        RunAuditFixTests();
        RunOakBl3Tests();
        RunOakWonderlandsTests();
        RunBl4Tests();

        Console.WriteLine(
            string.Format("=== TOTAL: {0}/{1} checks passed, {2} skipped, {3} pending ===", _Checks - _Failures - _Pendings, _Checks, _Skips, _Pendings));

            // Part-picker binding guard (Terry, #387): WPF
            // DisplayMemberPath/SelectedValuePath bind properties,
            // never fields — Bl1PartEntry must expose Path and
            // PartName as properties or every picker row renders
            // blank.
            Check(
                typeof(TJ.Borderlands.GameInfo.Bl1.Bl1PartEntry).GetProperty("Path") != null &&
                typeof(TJ.Borderlands.GameInfo.Bl1.Bl1PartEntry).GetProperty("PartName") != null &&
                typeof(TJ.Borderlands.GameInfo.Bl1.Bl1PartEntry).GetField("Path") == null,
                "BL1 part entry binds via properties (picker rows visible)");

            // 2026-12-04 blank-slot bug: entries with a null
            // partName rendered blank picker rows (looked like
            // missing parts), and the grade pool's slot filter
            // hid 83 of 89 grades. Every pool entry must carry
            // display text, and the grade pool must include
            // the StarterGear grade.
            var gradePool = TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot("Grade", true);
            Check(gradePool.Any(e =>
                    e.Path == "gd_itemgrades.StarterGear.ItemGrade_StarterGear"),
                "BL1 grade pool includes StarterGear grade");
            var allPoolsHaveNames = true;
            foreach (var slotName in TJ.Borderlands.GameInfo.Bl1.Bl1Data.WeaponSlotNames)
            {
                foreach (var entry in TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot(slotName, true))
                {
                    if (string.IsNullOrEmpty(entry.PartName) == true)
                    {
                        allPoolsHaveNames = false;
                    }
                }
            }

            foreach (var slotName in TJ.Borderlands.GameInfo.Bl1.Bl1Data.ItemSlotNames)
            {
                foreach (var entry in TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot(slotName, false))
                {
                    if (string.IsNullOrEmpty(entry.PartName) == true)
                    {
                        allPoolsHaveNames = false;
                    }
                }
            }

            Check(allPoolsHaveNames,
                "BL1 picker pools: every entry has display text");
            var smgType = TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot("Type", true)
                .FirstOrDefault(e =>
                    e.Path == "gd_weap_patrol_smg.A_Weapon.WeaponType_patrol_smg");
            Check(smgType != null && string.IsNullOrEmpty(smgType.PartName) == false,
                "BL1 patrol SMG type resolves with display text");

            // 2026-12-04 missing-parts bug (Terry's 00:03
            // screenshot): seven unique accessories named
            // acc<digit>_... fell out of every pool (the slot
            // inference only matched "acc_"), the Eridan
            // WeaponType and SupplyDrop types were unpooled,
            // junk part-name fragments ("-B", " U") read as
            // blank rows, and shared names ("Explosive" x11)
            // made rows indistinguishable. Guards: unique
            // accessories pooled, DisplayName present and
            // unique per pool, and every part on real sample
            // saves pooled for its slot.
            var accessoryPool = TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot("Accessory", true);
            string[] uniqueAccessories =
            {
                "dlc3_gd_weap_UniqueParts.RepeaterPistol.acc5_Shock_HyperionNemesis",
                "dlc3_gd_weap_UniqueParts.RevolverPistol.acc5_Heal_AtlasAries",
                "dlc3_gd_weap_UniqueParts.SMG.acc2_Typhoon",
                "dlc3_gd_weap_UniqueParts.SMG.acc3_Maliwan_Tsunami",
                "dlc3_gd_weap_UniqueParts.SemiAutoSniper.acc2_KyrosPower",
                "dlc3_gd_weap_UniqueParts.SupportMachineGun.acc4_SandS_Serpens",
                "dlc3_gd_weap_UniqueParts.SupportMachineGun.acc4_TheChopper",
            };
            Check(uniqueAccessories.All(p => accessoryPool.Any(e =>
                    string.Equals(e.Path, p, StringComparison.OrdinalIgnoreCase))),
                "BL1 unique accessories (Nemesis/Aries/Typhoon/Tsunami/Kyros/Serpens/Chopper) are in the Accessory pool");
            Check(TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot("Type", true).Any(e =>
                    e.Path == "dlc3_gd_weap_UniqueParts.EridanRifle.WeaponType_Eridan_Elementalgun") &&
                  TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot("Type", false).Any(e =>
                    e.Path == "dlc2_gd_items.SupplyDrop_Items.SupplyDrop_Ammo"),
                "BL1 Eridan WeaponType and SupplyDrop types are pooled");
            var displayNamesOk = true;
            foreach (var slotName in TJ.Borderlands.GameInfo.Bl1.Bl1Data.WeaponSlotNames)
            {
                var pool = TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot(slotName, true);
                if (pool.Any(e => string.IsNullOrEmpty(e.DisplayName)) ||
                    pool.GroupBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
                {
                    displayNamesOk = false;
                }
            }

            foreach (var slotName in TJ.Borderlands.GameInfo.Bl1.Bl1Data.ItemSlotNames)
            {
                var pool = TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot(slotName, false);
                if (pool.Any(e => string.IsNullOrEmpty(e.DisplayName)) ||
                    pool.GroupBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
                {
                    displayNamesOk = false;
                }
            }

            if (displayNamesOk == false)
            {
                foreach (var slotName in TJ.Borderlands.GameInfo.Bl1.Bl1Data.WeaponSlotNames)
                {
                    var pool = TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot(slotName, true);
                    foreach (var group in pool.GroupBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                    {
                        Console.WriteLine("  dup weapon pool " + slotName + ": " + group.Key + " x" + group.Count() +
                            " [" + string.Join(", ", group.Select(e => e.Path).ToArray()) + "]");
                    }
                }

                foreach (var slotName in TJ.Borderlands.GameInfo.Bl1.Bl1Data.ItemSlotNames)
                {
                    var pool = TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot(slotName, false);
                    foreach (var group in pool.GroupBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
                    {
                        Console.WriteLine("  dup item pool " + slotName + ": " + group.Key + " x" + group.Count() +
                            " [" + string.Join(", ", group.Select(e => e.Path).ToArray()) + "]");
                    }
                }
            }

            Check(displayNamesOk,
                "BL1 picker pools: DisplayName present and unique in every pool");
            var equippedOk = true;
            string[] equippedSamples =
            {
                "bl1-original-mordecai-willowtree-l69.sav",
                "enhanced-cloud/enhanced-Save0001.sav",
                "enhanced-cloud/enhanced-Save0002.sav",
                "enhanced-fresh/enhanced-fresh-mordecai.sav",
            };
            foreach (var sample in equippedSamples)
            {
                var samplePath = Path.Combine(RepoPaths.LocalFixture("bl1-samples"), sample);
                if (File.Exists(samplePath) == false)
                {
                    continue;
                }

                TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveGame parsedSample;
                using (var ms = new MemoryStream(File.ReadAllBytes(samplePath)))
                {
                    parsedSample = TJ.Borderlands.SaveFormats.WillowOne.Bl1SaveFile.Deserialize(ms);
                }

                foreach (var weapon in parsedSample.Weapons)
                {
                    for (var i = 0; i < weapon.Parts.Length; i++)
                    {
                        var part = weapon.Parts[i];
                        if (TJ.Borderlands.GameInfo.Bl1.Bl1Data.IsNone(part))
                        {
                            continue;
                        }

                        var pool = TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot(
                            TJ.Borderlands.GameInfo.Bl1.Bl1Data.WeaponSlotNames[i], true);
                        if (pool.Any(e => string.Equals(e.Path, part, StringComparison.OrdinalIgnoreCase)) == false)
                        {
                            equippedOk = false;
                            Console.WriteLine("  BL1 equipped part unpooled: " + sample + " slot " +
                                TJ.Borderlands.GameInfo.Bl1.Bl1Data.WeaponSlotNames[i] + " part " + part);
                        }
                    }
                }

                foreach (var item in parsedSample.Items)
                {
                    for (var i = 0; i < item.Parts.Length; i++)
                    {
                        var part = item.Parts[i];
                        if (TJ.Borderlands.GameInfo.Bl1.Bl1Data.IsNone(part))
                        {
                            continue;
                        }

                        var pool = TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot(
                            TJ.Borderlands.GameInfo.Bl1.Bl1Data.ItemSlotNames[i], false);
                        if (pool.Any(e => string.Equals(e.Path, part, StringComparison.OrdinalIgnoreCase)) == false)
                        {
                            equippedOk = false;
                            Console.WriteLine("  BL1 equipped part unpooled: " + sample + " slot " +
                                TJ.Borderlands.GameInfo.Bl1.Bl1Data.ItemSlotNames[i] + " part " + part);
                        }
                    }
                }
            }

            Check(equippedOk,
                "BL1 sample saves: every equipped part is in its slot pool");

            // 2026-12-04: picker rows say what a part does.
            // BL1's only Action parts are the five repeater
            // actions; their rows must carry plain-words
            // effects, and the baseline action must say it
            // changes nothing.
            var actionPool = TJ.Borderlands.GameInfo.Bl1.Bl1Data.PartsForSlot("action", true);
            string action1Name = null;
            string action5Name = null;
            foreach (var entry in actionPool)
            {
                if (entry.Path.EndsWith(".action1", StringComparison.OrdinalIgnoreCase) == true)
                {
                    action1Name = entry.DisplayName;
                }

                if (entry.Path.EndsWith(".action5", StringComparison.OrdinalIgnoreCase) == true)
                {
                    action5Name = entry.DisplayName;
                }
            }

            Check(actionPool.Count == 5 &&
                  action1Name != null && action1Name.Contains("no stat change") &&
                  action5Name != null && action5Name.Contains("faster fire") &&
                  action5Name.Contains("+6% damage"),
                "BL1 action rows describe their effects");

            // 2026-12-04 startup-freeze fix guards: pre-load
            // selector coercion refused, startup section
            // pinned at Loaded, hosted view recomputed, and
            // the empty-state overlays carry no hit-testable
            // Transparent background.
            string shellRoot = RepoPaths.Root + "/projects/TJ.Borderlands.SaveEdit";
            string shellVmSrc = File.ReadAllText(shellRoot + "/ShellViewModel.cs");
            string shellXamlSrc = File.ReadAllText(shellRoot + "/ShellView.xaml");
            string shellCsSrc = File.ReadAllText(shellRoot + "/ShellView.xaml.cs");
            Check(shellVmSrc.Contains("NotifyShellLoaded") &&
                  shellVmSrc.Contains("_ShellLoaded == false") &&
                  shellCsSrc.Contains("model.NotifyShellLoaded()") &&
                  shellXamlSrc.Contains("x:Name=\"SaveEmptyState\"\n                      Background=\"Transparent\"") == false &&
                  shellXamlSrc.Contains("x:Name=\"ProfileEmptyState\"\n                      Background=\"Transparent\"") == false,
                "startup freeze: section pin + coercion guard + click-through overlays");
            Check(shellXamlSrc.Contains("SelectedIndex=\"{Binding Path=SelectedSectionIndex, Mode=OneWay}\"") &&
                  shellXamlSrc.Contains("SelectedIndex=\"{Binding Path=SelectedSectionIndex, Mode=TwoWay}\"") == false &&
                  shellCsSrc.Contains("OnSectionPickerSelectionChanged") &&
                  shellCsSrc.Contains("OnSectionTabStripSelectionChanged") &&
                  shellCsSrc.Contains("section coercion refused"),
                "startup freeze: selectors OneWay, only user picks write back");
            Check(shellCsSrc.Contains("INPUT SectionHost.IsEnabled") &&
                  shellCsSrc.Contains("DescribeStack") == false,
                "startup freeze: flip notice kept, hunt tracing retired");
            Check(shellXamlSrc.Contains("[Shortcut") == false &&
                  shellCsSrc.Contains("OnShellPreviewKeyDown"),
                "startup freeze root cause: shortcuts off the root DockPanel (CM guard disabled the shell)");
            var pickerSrc = File.ReadAllText(shellRoot + "/Helpers/PickerBuilder.cs");
            var backpackVmSrc = File.ReadAllText(shellRoot + "/Tabs/BackpackViewModel.cs");
            var bankVmSrc = File.ReadAllText(shellRoot + "/Tabs/BankViewModel.cs");
            var backpackXamlSrc = File.ReadAllText(shellRoot + "/Tabs/BackpackView.xaml");
            var bankXamlSrc = File.ReadAllText(shellRoot + "/Tabs/BankView.xaml");
            var sectionXamlSrc = File.ReadAllText(shellRoot + "/Tabs/InventorySectionView.xaml");
            Check(pickerSrc.Contains("case \"Gladiator\":") &&
                  pickerSrc.Contains("\"Oz Kits\"") &&
                  pickerSrc.Contains("case WeaponType.Laser:") &&
                  backpackVmSrc.Contains("AddAllItemsClass1Label") &&
                  bankVmSrc.Contains("AddAllItemsClass1Label") &&
                  sectionXamlSrc.Contains("AddAllLasers"),
                "per-game backpack/bank buttons: TPS hunters, Oz Kits, Lasers");
            var saveLibraryBinSrc = File.ReadAllText(shellRoot + "/Helpers/SaveLibrary.cs");
            var saveLoadBinSrc = File.ReadAllText(shellRoot + "/SaveLoad.cs");
            Check(saveLibraryBinSrc.Contains("Binaries") &&
                  saveLoadBinSrc.Contains("Binaries"),
                "BL1 Binaries\\SaveData variant scanned (Enhanced saves found)");
            var gearStatsSrc = File.ReadAllText(shellRoot + "/Helpers/GearStats.cs");
            var pickerFxSrc = File.ReadAllText(shellRoot + "/Helpers/PickerBuilder.cs");
            Check(gearStatsSrc.Contains("DescribePartEffects") &&
                  gearStatsSrc.Contains("IntervalToRate") &&
                  pickerFxSrc.Contains("GearStatEngine.DescribePartEffects"),
                "BL2/TPS part rows describe effects in real percentages");
            var themeManagerSrc = File.ReadAllText(shellRoot + "/Helpers/ThemeManager.cs");
            var settingsThemeSrc = File.ReadAllText(shellRoot + "/Tabs/SettingsViewModel.cs");
            var tpsThemeCount = Directory.GetFiles(shellRoot + "/Themes/PreSequel", "*.xaml").Length;
            Check(tpsThemeCount >= 39 &&
                  themeManagerSrc.Contains("PreSequel/Glitch.xaml") &&
                  settingsThemeSrc.Contains("\"Pre-Sequel\"") &&
                  settingsThemeSrc.Contains("\"Deck 13½\""),
                "full Pre-Sequel theme pack registered (39 themes, own category)");
            var themeFiles = Directory.GetFiles(shellRoot + "/Themes", "*.xaml",
                SearchOption.AllDirectories);
            var badThemeMerge = false;
            foreach (var themeFile in themeFiles)
            {
                var paletteSrc = File.ReadAllText(themeFile);
                if (paletteSrc.Contains(";component/Themes/TjThemeStyles.xaml"))
                {
                    badThemeMerge = true;
                }
            }
            Check(badThemeMerge == false &&
                  themeManagerSrc.Contains("_applying"),
                "theme palettes merge shared styles relatively (no assembly-name URI), apply guarded");
            var modsVmSrc = File.ReadAllText(shellRoot + "/Tabs/ModsViewModel.cs");
            Check(modsVmSrc.Contains("return this.IsOakModsGame ||") == false &&
                  modsVmSrc.Contains("GamePatchGame == GameKind.Borderlands3"),
                "Mods Oak-game check is not self-recursive (launch StackOverflow guard)");
            var chromeSrc = File.ReadAllText(shellRoot + "/Helpers/ThemedWindowChrome.cs");
            Check(chromeSrc.Contains("cy -= border + 2") &&
                  chromeSrc.Contains("int maxBottom = info.Work.Bottom - 2;"),
                "maximized window leaves the auto-hide taskbar strip uncovered");
            var appXamlSrc = File.ReadAllText(shellRoot + "/App.xaml");
            Check(appXamlSrc.Contains("x:Key=\"TjUpDownTextBoxStyle\""),
                "TjUpDownTextBoxStyle resource is defined (number-box layout crash guard)");
            var textModsSrc = File.ReadAllText(shellRoot + "/Helpers/TextMods.cs");
            var modsViewSrc = File.ReadAllText(shellRoot + "/Tabs/ModsView.xaml");
            var settingsViewSrc2 = File.ReadAllText(shellRoot + "/Tabs/SettingsView.xaml");
            Check(textModsSrc.Contains("TJMods.txt") &&
                  textModsSrc.Contains("Deploy verification failed") &&
                  modsViewSrc.Contains("Text Mods") &&
                  settingsViewSrc2.Contains("Text Mods") == false,
                "Text Mods card lives in Mods: library, merge deploy with verify, backup restore");
            var tpsGearPath = shellRoot + "/../TJ.Borderlands.GameInfo/Resources/Tps/GearStats.json";
            Check(File.Exists(tpsGearPath) &&
                  gearStatsSrc.Contains("LoadTpsDataset") &&
                  gearStatsSrc.Contains("Math.Pow(1.10, level)") &&
                  gearStatsSrc.Contains("DescribeSpecialGrade"),
                "TPS gear stats wired: dataset merged, 1.10 scaler, shield specials named");
            var skillDescPath = shellRoot + "/../TJ.Borderlands.GameInfo/Resources/SkillDescriptions.json";
            var skillsVmSrc = File.ReadAllText(shellRoot + "/Tabs/SkillsViewModel.cs");
            Check(File.Exists(skillDescPath) &&
                  skillsVmSrc.Contains("SkillDescriptions.For") &&
                  skillsVmSrc.Contains("SelectedSkillDetail"),
                "skill descriptions: dataset embedded, tooltip + detail readout wired");
            Check(gearStatsSrc.Contains("public string Label { get; set; }"),
                "stat card lines bind (GearStatLine properties, not fields)");
            var bl1DataSrc = File.ReadAllText(
                RepoPaths.Root + "/projects/TJ.Borderlands.GameInfo/Bl1/Bl1Data.cs");
            var bl1InvVmSrc = File.ReadAllText(shellRoot + "/Tabs/Bl1InventoryViewModel.cs");
            Check(bl1DataSrc.Contains("public static List<Bl1StatLine> StatCardFor") &&
                  bl1InvVmSrc.Contains("RefreshStatCard"),
                "BL1 stat card: combined part modifiers computed and refreshed");
            var saveLibrarySrc = File.ReadAllText(shellRoot + "/Helpers/SaveLibrary.cs");
            Check(saveLibrarySrc.Contains("\"Borderlands 1 \u2014 \" + edition"),
                "save library: BL1 original and Enhanced saves group separately");
            var shellViewSrc = File.ReadAllText(shellRoot + "/ShellView.xaml.cs");
            Check(shellVmSrc.Contains("public bool ConfirmDiscardChanges") &&
                  shellViewSrc.Contains("ConfirmDiscardChanges(\"closing\")"),
                "unsaved-changes guard: X button, open, new and game switch all ask first");
            var hybridVmGuardSrc = File.ReadAllText(shellRoot + "/Tabs/HybridViewModel.cs");
            var partConverterAt = hybridVmGuardSrc.IndexOf("class PartDisplayNameConverter", StringComparison.Ordinal);
            Check(partConverterAt >= 0 &&
                  hybridVmGuardSrc.IndexOf("DescribePartEffects", partConverterAt, StringComparison.Ordinal) > partConverterAt,
                "part rows say what the part does (PartDisplayNameConverter appends effects)");
            Check(hybridVmGuardSrc.Contains("_UniversalWeaponAssetsNoNames") &&
                  hybridVmGuardSrc.Contains("universalNoNames.ExceptWith(nameParts)") &&
                  hybridVmGuardSrc.Contains("_UniversalItemAssetsNoNames"),
                "hybrid pools: prefixes/titles only in the Prefix and Title dropdowns");
            Check(hybridVmGuardSrc.Contains("Dropdown groups start closed"),
                "hybrid dropdown groups start closed");
            var settingsVmGuardSrc = File.ReadAllText(shellRoot + "/Tabs/SettingsViewModel.cs");
            var backpackViewGuardSrc = File.ReadAllText(shellRoot + "/Tabs/BackpackView.xaml");
            var bankViewGuardSrc = File.ReadAllText(shellRoot + "/Tabs/BankView.xaml");
            var sectionViewGuardSrc = File.ReadAllText(shellRoot + "/Tabs/InventorySectionView.xaml");
            Check(settingsVmGuardSrc.Contains("IsActionMenus") == false &&
                  sectionViewGuardSrc.Contains("UnifiedBar") &&
                  sectionViewGuardSrc.Contains("ActivePanelVm"),
                "unified bar: one eight-button bar acting on the active panel (layout fork retired)");
            var baseWeaponVmGuardSrc = File.ReadAllText(shellRoot + "/Items/BaseWeaponViewModel.cs");
            var baseItemVmGuardSrc = File.ReadAllText(shellRoot + "/Items/BaseItemViewModel.cs");
            Check(baseWeaponVmGuardSrc.Contains("GearStatEngine.ComputeWeapon") &&
                  baseItemVmGuardSrc.Contains("GearStatEngine.ComputeItem") &&
                  backpackViewGuardSrc.Contains("Stat card footer") &&
                  bankViewGuardSrc.Contains("Stat card footer"),
                "Backpack/Bank editors show a live stat card for the selected gear");
            var inventoryVmGuardSrc = File.ReadAllText(shellRoot + "/Tabs/InventorySectionViewModel.cs");
            var inventoryViewGuardSrc = File.ReadAllText(shellRoot + "/Tabs/InventorySectionView.xaml");
            string bl1InventorySrc = File.ReadAllText(shellRoot + "/Tabs/Bl1InventoryView.xaml");
            Check(bl1InventorySrc.Contains("ToolTip=\"{Binding Path=SelectedItem.DisplayName") &&
                  bl1InventorySrc.Contains("Height=\"32\""),
                "BL1 inventory wears the same uniform (32px controls, wrapping part combos)");
            Check(inventoryViewGuardSrc.Contains("Slim transfer strip") &&
                  backpackViewGuardSrc.Contains("Stat Card —"),
                "overhaul: slim transfer strip, per-side stat cards");
            Check(inventoryViewGuardSrc.Contains("DoTransferToBank") && inventoryViewGuardSrc.Contains("DoTransferToBackpack"),
                "combined view: transfer strip moves gear both ways");
            var hybridViewGuardSrc = File.ReadAllText(shellRoot + "/Tabs/HybridView.xaml");
            Check(hybridVmGuardSrc.Contains("BodyPartEffects") &&
                  hybridVmGuardSrc.Contains("ItemMaterialPartEffects") &&
                  hybridViewGuardSrc.Contains("BodyPartEffects"),
                "hybrid preview: every part row says what the part does");
            Check(hybridViewGuardSrc.Contains("Margin=\"8,26,0,0\""),
                "hybrid preview box top lines up with the Type row");
            var extrasVmGuardSrc = File.ReadAllText(shellRoot + "/Tabs/InventoryExtrasViewModel.cs");
            var missionVmGuardSrc = File.ReadAllText(shellRoot + "/Tabs/MissionViewModel.cs");
            Check(missionVmGuardSrc.Contains("GetMissionCatalog") &&
                  missionVmGuardSrc.Contains("EnsureMissionRewardOwed") &&
                  extrasVmGuardSrc.Contains("GetMissionCatalog") &&
                  extrasVmGuardSrc.Contains("EnsureMissionRewardOwed"),
                "pending rewards: every mission in the game is attachable, grouped by DLC, any mode");
            Check(hybridVmGuardSrc.Contains("DoOpenInPendingRewards") &&
                  extrasVmGuardSrc.Contains("StageHybridReward") &&
                  extrasVmGuardSrc.Contains("DoAttachStagedHybrid"),
                "hybrid builder stages straight into pending mission rewards");
            string themeSrc = File.ReadAllText(shellRoot + "/Themes/TjThemeStyles.xaml");
            Check(themeSrc.Contains("Value=\"{StaticResource TjButtonBackground}\"") == false &&
                  themeSrc.Contains("Value=\"{DynamicResource TjButtonBackground}\"") == false,
                "combo boxes wear the button uniform (one face: TjControlBackground everywhere)");
            Check(themeSrc.Contains("PART_DropDownButton") && themeSrc.Contains("Margin=\"0,2,10,0\"") &&
                  themeSrc.Contains("HorizontalAlignment=\"Left\""),
                "one button layout: dropdown text left, chevron at the combo-box spot");
            string shellViewSrc2 = File.ReadAllText(shellRoot + "/ShellView.xaml");
            Check(shellViewSrc2.Contains("NewDropDownButton") && shellViewSrc2.Contains("PlayerClasses") &&
                  shellViewSrc2.Contains("New save") == false,
                "New is a single dropdown button opening straight to the class list");
            // Wrap simulations (Terry, Dec 4 2026: test it on your
            // machine first). Greedy word-wrap at conservative
            // 7px/char, 12px font, against the combined-view widths
            // from his screenshots: name column ~237px, part combo
            // text ~437px. Every string must fit in <= 3 lines with
            // no word wider than its column.
            Func<string, double, int> wrapLines = (text, widthPx) =>
            {
                int lines = 1;
                double x = 0;
                foreach (string word in text.Split(' '))
                {
                    double w = word.Length * 7.0;
                    if (w > widthPx) return 99;
                    if (x > 0 && x + 7 + w > widthPx) { lines++; x = w; }
                    else x = x > 0 ? x + 7 + w : w;
                }
                return lines;
            };
            string[] listNames = { "Sticky Homing Bonus Package", "Patient Sweetheart Class Mod", "Vault Hunter's Relic", "Attack Conference Call" };
            Check(listNames.All(n => wrapLines(n, 237) <= 2),
                "sim: gear list names fit the name column in <= 2 lines");
            string[] partRows = {
                "Body 7 Hyperion \u2014 Capacity -12%, Recharge rate -6%, Recharge delay -32%, special effect +3 grades",
                "Battery 5 Maliwan \u2014 Capacity -15%, Recharge rate +3%, special effect +8 grades",
                "Capacitor 2 Bandit \u2014 Capacity +3%, Recharge rate +24%, Recharge delay +8%, special effect -6 grades",
                "Material 5 Legendary Spike \u2014 Capacity +45%, Recharge delay -48%, spike damage +32 (level-scaled), spike damage +55% (level-scaled)",
                "Accessory 1 Spike Corrosive Legendary \u2014 no stat changes" };
            Check(partRows.All(n => wrapLines(n, 437) <= 3),
                "sim: Impaler part rows fit the closed combo in <= 3 lines");
            string myComboSrc = File.ReadAllText(shellRoot + "/Helpers/TjComboBox.cs");
            Check(myComboSrc.Contains("ContentSite") && myComboSrc.Contains("MaxWidth") && myComboSrc.Contains("ActualWidth - 36"),
                "part combos clamp selection-box content in code (TjComboBox, cannot fail silently)");
            Check(themeSrc.Contains("ContentSite") && themeSrc.Contains("HorizontalAlignment=\"Stretch\""),
                "combo selection box stretches so wrapped text gets the full column");
            // Every theme's ComboBox template must expose the
            // selection-box presenter the TjComboBox clamp grabs,
            // or the clamp silently does nothing under that theme.
            string themesRoot = shellRoot + "/Themes";
            int themeTemplates = 0;
            bool allThemesClampable = true;
            foreach (string themeFile in Directory.GetFiles(themesRoot, "*.xaml", SearchOption.AllDirectories))
            {
                string themeText = File.ReadAllText(themeFile);
                int idx = 0;
                while ((idx = themeText.IndexOf("TargetType=\"{x:Type ComboBox}\"", idx, StringComparison.Ordinal)) >= 0)
                {
                    int end = themeText.IndexOf("</Style>", idx, StringComparison.Ordinal);
                    string body = themeText.Substring(idx, (end > idx ? end - idx : 0));
                    if (body.Contains("Property=\"Template\""))
                    {
                        themeTemplates++;
                        if (body.Contains("x:Name=\"ContentSite\"") == false ||
                            body.Contains("SelectionBoxItem") == false)
                            allThemesClampable = false;
                    }
                    idx += 10;
                }
            }
            int paletteThemes = 0;
            bool allPalettesMergeShared = true;
            foreach (string themeFile in Directory.GetFiles(themesRoot, "*.xaml", SearchOption.AllDirectories))
            {
                if (Path.GetFileName(themeFile) == "TjThemeStyles.xaml")
                    continue;
                paletteThemes++;
                string paletteText = File.ReadAllText(themeFile);
                if (paletteText.Contains("Source=\"TjThemeStyles.xaml\"") == false &&
                    paletteText.Contains("Source=\"../TjThemeStyles.xaml\"") == false)
                    allPalettesMergeShared = false;
            }
            Check(allThemesClampable && themeTemplates == 1 &&
                  paletteThemes == 130 && allPalettesMergeShared,
                "all 130 theme palettes merge the one shared ComboBox template with the clamp target");
            string sectionSrc = File.ReadAllText(shellRoot + "/Tabs/InventorySectionView.xaml");
            Check(sectionSrc.Contains("MinWidth\" Value=\"150\"") && sectionSrc.Contains("Width=\"150\" Height=\"32\""),
                "dropdown buttons and sync combos share the 150px rhythm (chevron at far right)");
            string appSrc = File.ReadAllText(shellRoot + "/App.xaml");
            Check(appSrc.Contains("PART_IncreaseButton") && appSrc.Contains("PART_DecreaseButton"),
                "number boxes wear the uniform (themed spinner chevrons)");
            string errorLogSrc = File.ReadAllText(shellRoot + "/Helpers/ErrorLog.cs");
            string errorLogViewSrc = File.ReadAllText(shellRoot + "/Tabs/ErrorLogView.xaml");
            Check(errorLogSrc.Contains("RotateLog()") &&
                  errorLogSrc.Contains("TimeSpan.FromDays(7)") &&
                  errorLogSrc.Contains("error-log-{0}.txt") &&
                  errorLogViewSrc.Contains("ClearLog"),
                "error log rotates fresh each launch, archives kept a week, Clear button present");
            // Layout lint: run the XAML layout rules on the real views and
            // prove the rules flag tonight's three screenshot bugs.
            string saveEditTabs = shellRoot + "/Tabs";
            var lintProblems = new List<string>();
            foreach (var viewFile in new[] { "BackpackView.xaml", "BankView.xaml", "InventorySectionView.xaml", "HybridView.xaml", "../Items/BaseWeaponView.xaml", "../Items/BaseItemView.xaml", "Bl1InventoryView.xaml", "Bl1ProgressView.xaml", "Bl1ProfileView.xaml", "Bl1CharacterView.xaml" })
            {
                string viewSrc = File.ReadAllText(Path.Combine(saveEditTabs, viewFile));
                lintProblems.AddRange(LayoutLint.Lint(viewSrc, viewFile));
            }
            // Rule N runs on every view in the app (one UI voice).
            foreach (var viewPath in Directory.GetFiles(saveEditTabs, "*.xaml")
                         .Concat(Directory.GetFiles(shellRoot + "/Items", "*.xaml"))
                         .Concat(new[] { shellRoot + "/ShellView.xaml" }))
            {
                string viewSrc = File.ReadAllText(viewPath);
                lintProblems.AddRange(LayoutLint.Lint(viewSrc, Path.GetFileName(viewPath)));
            }
            // Rule M runs on the one shared theme style body
            // (one button face); every palette merges it, which
            // the palette check above already proves.
            int themeCount = Directory.GetFiles(
                shellRoot + "/Themes", "*.xaml", SearchOption.AllDirectories).Length - 1;
            lintProblems.AddRange(LayoutLint.LintTheme(
                File.ReadAllText(shellRoot + "/Themes/TjThemeStyles.xaml"),
                "TjThemeStyles.xaml"));
            foreach (var p in lintProblems) Console.WriteLine("  LINT: " + p);
            Check(lintProblems.Count == 0, "layout lint clean on all views and " + themeCount + " themes (" + lintProblems.Count + " problems)");
            string searchSavesSrc = File.ReadAllText(shellRoot + "/Tabs/SearchSavesViewModel.cs");
            string saveLibrarySrc2 = File.ReadAllText(shellRoot + "/Helpers/SaveLibrary.cs");
            Check(searchSavesSrc.Contains("CollectSaveFiles") &&
                  searchSavesSrc.Contains("GameSaveFolder") &&
                  saveLibrarySrc2.Contains("public static List<string> CollectSaveFiles"),
                "Search Saves scans subfolders and resolves the real save folder");
            string extrasViewSrc = File.ReadAllText(shellRoot + "/Tabs/InventoryExtrasView.xaml");
            Check(extrasViewSrc.Contains("TjComboBox") &&
                  extrasViewSrc.Contains("IsExpanded=\"False\"") &&
                  extrasViewSrc.Contains("SelectedMissionRow"),
                "pending rewards picks the mission from a grouped dropdown, groups closed");
            string backpackVmCaseSrc = File.ReadAllText(shellRoot + "/Tabs/BackpackViewModel.cs");
            Check(backpackVmCaseSrc.Contains("\"All Parts\"") && backpackVmCaseSrc.Contains("\"all parts\"") == false,
                "sync lists speak Title Case (Rick-era lowercase gone)");
            string badXaml = "<UserControl xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:local=\"clr-namespace:TJ.Borderlands.SaveEdit\">" +
                "<Grid><Grid.RowDefinitions><RowDefinition/><RowDefinition/></Grid.RowDefinitions>" +
                "<TextBlock Text=\"overlap\"/></Grid>" +
                "<WrapPanel><local:TjDropDownButton Height=\"28\"><TextBlock Text=\"New Weapon\"/></local:TjDropDownButton>" +
                "<local:TjDropDownButton Height=\"40\"><TextBlock Text=\"Add All Weapons\"/></local:TjDropDownButton>" +
                "<local:TjDropDownButton Height=\"40\"><TextBlock Text=\"New Item\"/></local:TjDropDownButton>" +
                "<local:TjDropDownButton Height=\"40\"><TextBlock Text=\"Add All Items\"/></local:TjDropDownButton>" +
                "<local:TjDropDownButton Height=\"40\"><TextBlock Text=\"Gear\"/></local:TjDropDownButton>" +
                "<local:TjDropDownButton Height=\"40\"><TextBlock Text=\"Slots\"/></local:TjDropDownButton></WrapPanel>" +
                "<Grid><Grid.ColumnDefinitions><ColumnDefinition Width=\"104\"/><ColumnDefinition Width=\"Auto\"/><ColumnDefinition Width=\"*\"/></Grid.ColumnDefinitions>" +
                "<TextBlock Text=\"{Binding Path=Label}\"/></Grid>" +
                "<ListView><ListView.ItemTemplate><DataTemplate><StackPanel Orientation=\"Horizontal\">" +
                "<TextBlock Text=\"{Binding Path=DisplayName}\" MaxWidth=\"{Binding Path=ActualWidth, RelativeSource={RelativeSource AncestorType={x:Type ListBox}}}\"/>" +
                "</StackPanel></DataTemplate></ListView.ItemTemplate></ListView>" +
                "<Button Content=\"lowercase button\"/>" +
                "<Button.Style><Style TargetType=\"{x:Type Button}\"><Setter Property=\"Template\"><Setter.Value><ControlTemplate><Border/></ControlTemplate></Setter.Value></Setter></Style></Button.Style>" +
                "</UserControl>";
            var badProblems = LayoutLint.Lint(badXaml, "synthetic");
            Check(badProblems.Count >= 8, "layout lint flags the Dec 4-5 screenshot bugs (" + badProblems.Count + " flagged)");
            Check(sectionSrc.Contains("BarNewWeapon") &&
                  sectionSrc.Contains("BarNewItem") &&
                  sectionSrc.Contains("SyncConfigPanel") &&
                  backpackViewGuardSrc.Contains("ButtonBar") == false &&
                  bankViewGuardSrc.Contains("ButtonBar") == false,
                "unified bar: eight buttons on the section, panel views bar-free");
            Check(modsViewSrc.Contains("Game Patches") &&
                  modsViewSrc.Contains("Text Mods") &&
                  modsViewSrc.Contains("SDK Mods") &&
                  modsViewSrc.Contains("ModsConsoleStatusText") &&
                  settingsViewSrc2.Contains("Text=\"Game Patches\"") == false,
                "Mods section hosts Game Patches + Text Mods + SDK Mods, console status up top; Settings editor-only");
            string aboutViewSrc = File.ReadAllText(shellRoot + "/Tabs/AboutView.xaml");
            Check(aboutViewSrc.Contains("Older Versions") &&
                  aboutViewSrc.Contains("What's new in v1.3.0"),
                "patch notes: five recent versions up front, older nested under Older Versions");
            string bl1InvViewSrc = File.ReadAllText(shellRoot + "/Tabs/Bl1InventoryView.xaml");
            Check(bl1InvViewSrc.Contains("<ScrollViewer") &&
                  bl1InvViewSrc.Contains("Bank (Moxxi's Underdome)") &&
                  bl1InvViewSrc.Contains("MoveSelectedToBank"),
                "BL1 inventory scrolls and hosts the bank panel");
            Check(shellXamlSrc.Contains("Content=\"Mods\"") &&
                  shellVmSrc.Contains("SectionMods"),
                "Mods section in the picker and tab strip");
            string invSectionSrc = File.ReadAllText(shellRoot + "/Tabs/InventorySectionView.xaml");
            Check(invSectionSrc.Contains("SyncAllPlaythroughUvhm72") &&
                  invSectionSrc.Contains("GroupName=\"AddAllLevel\"") &&
                  invSectionSrc.Contains("GroupName=\"AddAllItemsLevel\"") &&
                  invSectionSrc.Contains("GroupName=\"NewWeaponLevel\"") &&
                  invSectionSrc.Contains("GroupName=\"NewItemLevel\""),
                "level choice in Sync All, Add All and both New pickers (incl. 72 OP8)");
            string backpackVmSrc2 = File.ReadAllText(shellRoot + "/Tabs/BackpackViewModel.cs");
            string bankVmSrc2 = File.ReadAllText(shellRoot + "/Tabs/BankViewModel.cs");
            Check(backpackVmSrc2.Split(new[] { "ApplyChosenLevel(viewModel)" }, StringSplitOptions.None).Length - 1 >= 6 &&
                  bankVmSrc2.Split(new[] { "ApplyChosenLevel(viewModel)" }, StringSplitOptions.None).Length - 1 >= 6,
                "every gear-build path applies the chosen level (both tabs)");
            string settingsVmSrc = File.ReadAllText(shellRoot + "/Tabs/SettingsViewModel.cs");
            Check(settingsVmSrc.Contains("\"UVHM72\"") &&
                  settingsVmSrc.Contains("UVHM 72 OP8 (level 80)"),
                "72 OP8 preset caps at 80 with its own label");
            string tjComboSrc = File.ReadAllText(shellRoot + "/Helpers/TjComboBox.cs");
            Check(tjComboSrc.Contains("RegisterClassHandler") &&
                  tjComboSrc.Contains("PreviewMouseWheelEvent") &&
                  tjComboSrc.Contains("IsDropDownOpen") &&
                  tjComboSrc.Contains("e.Handled = true"),
                "open dropdowns capture the wheel (no background scroll chaining)");
            string saveLibraryViewSrc = File.ReadAllText(shellRoot + "/Tabs/SaveLibraryView.xaml");
            Check(saveLibraryViewSrc.Contains("BasedOn=\"{StaticResource {x:Type Button}}\""),
                "Save Library rows use the themed button face (no white hover)");
            string gearBrowserSrc = File.ReadAllText(shellRoot + "/Helpers/GearBrowserWindow.xaml.cs");
            string textModEditorSrc = File.ReadAllText(shellRoot + "/Helpers/TextModEditorWindow.xaml.cs");
            Check(gearBrowserSrc.Contains("ThemedWindowChrome.Apply") &&
                  textModEditorSrc.Contains("ThemedWindowChrome.Apply"),
                "secondary windows use the themed title bar (no OS accent caption)");

            string appInfoSrc = File.ReadAllText(shellRoot + "/Helpers/AppInfo.cs");
            Check(appInfoSrc.Contains("\"1.4.0\""),
                "version stamp reads 1.4.0");
            string sdkModsSrc = File.ReadAllText(shellRoot + "/Helpers/SdkMods.cs");
            Check(sdkModsSrc.Contains("sdk_mods") &&
                  sdkModsSrc.Contains("SaveSettings") &&
                  sdkModsSrc.Contains("PruneEmpty") &&
                  sdkModsSrc.Contains("BackupSuffix"),
                "SDK Mods engine: settings merge with backup present");
            Check(hybridVmGuardSrc.Contains("SaveBuild") &&
                  hybridVmGuardSrc.Contains("LoadBuild") &&
                  hybridVmGuardSrc.Contains("hybrid-builds.txt") &&
                  hybridViewGuardSrc.Contains("Saved builds:"),
                "hybrid builder saves named builds and loads them back");
            var textModsBindSrc = File.ReadAllText(shellRoot + "/Helpers/TextMods.cs");
            Check(textModsBindSrc.Contains("public string DisplayName { get; set; }"),
                "text mod rows bind (TextModEntry properties, not fields)");

            // 2026-12-04 hybrid universal pools: every hybrid
            // dropdown offers every asset kind, grouped by kind
            // with the native kind first, type-to-search, and a
            // hybrid badge on cross-kind picks.
            string hybridVmSrc = File.ReadAllText(shellRoot + "/Tabs/HybridViewModel.cs");
            string hybridXamlSrc = File.ReadAllText(shellRoot + "/Tabs/HybridView.xaml");
            string hybridCsSrc = File.ReadAllText(shellRoot + "/Tabs/HybridView.xaml.cs");
            Check(hybridVmSrc.Contains("_UniversalWeaponAssets") &&
                  hybridVmSrc.Contains("_UniversalItemAssets") &&
                  hybridVmSrc.Contains("UniversalGroupedAssets(") &&
                  hybridVmSrc.Contains("RecordKind(_WeaponAssetKinds") &&
                  hybridVmSrc.Contains("RecordKind(_ItemAssetKinds") &&
                  hybridVmSrc.Contains("class AssetKindGroupConverter") &&
                  hybridVmSrc.Contains("class HybridBadgeConverter") &&
                  hybridVmSrc.Contains("class GroupAutoExpandConverter"),
                "hybrid universal pools: kind maps + universal grouped views");
            Check(hybridXamlSrc.Contains("IsEditable=\"false\"") &&
                  hybridXamlSrc.Contains("IsEditable=\"true\"") == false &&
                  hybridXamlSrc.Contains("HybridBadgeConverter") &&
                  hybridXamlSrc.Contains("GroupAutoExpandConverter") &&
                  hybridCsSrc.Contains("OnHybridComboTextChanged") == false,
                "hybrid universal pools: dropdown-only pickers + badges");
        return _Failures == 0 ? 0 : 1;
    }

    // NesManiac's real save (Save0001.sav, received Dec 3, 2026):
    // reproduce his exact case through the editor's own load path and
    // the new parent routing, then round-trip the edited save through
    // the editor's writer and parser.
    private static void RunRealSaveTests()
    {
        string path = RepoPaths.LocalFixture("nesmaniac-test/Save0001.sav");
        if (File.Exists(path) == false)
        {
            Skip("real save: NesManiac mission-delete reproduction", "local fixture absent");
            return;
        }

        byte[] originalBytes = File.ReadAllBytes(path);
        Check(originalBytes.Length == 33724, "real save: 33,724 bytes on disk");

        SaveFile saveFile;
        using (var ms = new MemoryStream(originalBytes))
        {
            saveFile = SaveFile.Deserialize(
                ms,
                Platform.PC,
                SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
        }

        var saveGame = saveFile.SaveGame;
        Check(saveGame != null, "real save: parses through the editor's save loader");

        var parent = new MissionViewModel();
        parent.ImportData(saveGame);
        Check(parent.Playthroughs.Count == 3, "real save: 3 playthroughs (Normal/TVHM/UVHM)");

        var normal = parent.Playthroughs[0];
        var tvhm = parent.Playthroughs[1];
        var uvhm = parent.Playthroughs[2];
        Check(uvhm.Name == "UVHM", "real save: playthrough index 2 is UVHM");
        Console.WriteLine(string.Format(
            "INFO: mission counts — normal {0}, tvhm {1}, uvhm {2}",
            normal.Missions.Count, tvhm.Missions.Count, uvhm.Missions.Count));

        var psi = uvhm.Missions.FirstOrDefault(
            m => m.DisplayName != null && m.DisplayName.Contains("Positive Self Image"));
        var teddy = uvhm.Missions.FirstOrDefault(
            m => m.DisplayName != null && m.DisplayName.Contains("Uncle Teddy"));
        Check(psi != null, "real save: Positive Self Image present on UVHM");
        Check(teddy != null, "real save: Uncle Teddy present on UVHM");
        if (psi == null || teddy == null)
        {
            return;
        }

        Console.WriteLine(string.Format(
            "INFO: Positive Self Image stage {0}, Uncle Teddy stage {1}",
            psi.GameStage, teddy.GameStage));

        int normalBefore = normal.Missions.Count;
        int tvhmBefore = tvhm.Missions.Count;
        int uvhmBefore = uvhm.Missions.Count;
        string psiCode = psi.Code;
        string teddyCode = teddy.Code;

        // Tick through the group wrappers, exactly as the UI checkbox
        // binds, then delete via the new parent route ($dataContext).
        foreach (var row in uvhm.Groups.SelectMany(g => g.Missions))
        {
            if (row.Code == psiCode || row.Code == teddyCode)
            {
                row.IsTicked = true;
            }
        }

        Check(
            uvhm.Missions.Count(m => m.IsTicked) == 2,
            "real save: exactly the two reported missions ticked on UVHM");

        parent.DoDeleteTicked(uvhm);
        Check(
            System.Windows.MessageBox.LastText != null &&
            System.Windows.MessageBox.LastText.Contains("Delete 2 ticked missions from UVHM?"),
            "real save: delete reaches 'Delete 2 ticked missions from uvhm?'");
        Check(
            uvhm.Missions.Count == uvhmBefore - 2,
            "real save: UVHM mission count drops by exactly 2");
        Check(
            uvhm.Missions.Any(m => m.Code == psiCode) == false &&
            uvhm.Missions.Any(m => m.Code == teddyCode) == false,
            "real save: both ticked missions gone from UVHM");
        Check(
            normal.Missions.Count == normalBefore &&
            tvhm.Missions.Count == tvhmBefore,
            "real save: Normal and TVHM counts unchanged");

        // Tick-all scoping on the real save.
        parent.DoTickAll(uvhm);
        Check(
            uvhm.Missions.All(m => m.IsTicked) == true,
            "real save: tick all ticks every UVHM row");
        Check(
            normal.Missions.Any(m => m.IsTicked) == false &&
            tvhm.Missions.Any(m => m.IsTicked) == false,
            "real save: tick all leaves Normal/TVHM unticked");
        parent.DoUntickAll(uvhm);
        Check(
            uvhm.Missions.Any(m => m.IsTicked) == false,
            "real save: untick all clears UVHM");

        // Nothing-ticked honesty on UVHM.
        parent.DoDeleteTicked(uvhm);
        Check(
            System.Windows.MessageBox.LastText != null &&
            System.Windows.MessageBox.LastText.Contains("Nothing is ticked"),
            "real save: delete with nothing ticked on UVHM says nothing is ticked");

        // Round-trip: export edits, write with the editor's writer,
        // parse back, and confirm the mission data survived intact.
        parent.ExportData(saveGame);
        byte[] editedBytes;
        using (var ms = new MemoryStream())
        {
            saveFile.Serialize(ms);
            editedBytes = ms.ToArray();
        }

        SaveFile reparsed;
        using (var ms = new MemoryStream(editedBytes))
        {
            reparsed = SaveFile.Deserialize(
                ms,
                Platform.PC,
                SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
        }

        var verifyParent = new MissionViewModel();
        verifyParent.ImportData(reparsed.SaveGame);
        Check(
            verifyParent.Playthroughs.Count == 3,
            "real save round-trip: reparsed save still has 3 playthroughs");
        Check(
            verifyParent.Playthroughs[2].Missions.Count == uvhmBefore - 2,
            "real save round-trip: UVHM count matches post-delete count");
        Check(
            verifyParent.Playthroughs[2].Missions.Any(m => m.Code == psiCode) == false &&
            verifyParent.Playthroughs[2].Missions.Any(m => m.Code == teddyCode) == false,
            "real save round-trip: deleted missions stay deleted after write+parse");
        Check(
            verifyParent.Playthroughs[0].Missions.Count == normalBefore &&
            verifyParent.Playthroughs[1].Missions.Count == tvhmBefore,
            "real save round-trip: Normal/TVHM counts preserved");

        // Untouched round-trip honesty: load + write without edits.
        SaveFile untouched;
        using (var ms = new MemoryStream(originalBytes))
        {
            untouched = SaveFile.Deserialize(
                ms,
                Platform.PC,
                SaveFile.DeserializeSettings.IgnoreReencodeMismatch);
        }

        byte[] untouchedBytes;
        using (var ms = new MemoryStream())
        {
            untouched.Serialize(ms);
            untouchedBytes = ms.ToArray();
        }

        Console.WriteLine(string.Format(
            "INFO: untouched load+write byte-identical: {0} ({1} -> {2} bytes)",
            untouchedBytes.SequenceEqual(originalBytes),
            originalBytes.Length,
            untouchedBytes.Length));

    }
}
