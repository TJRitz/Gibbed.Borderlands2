// Parts Guide checks folded into the repo suite (Dec 6, 2026):
// catalog completeness against the GameInfo tables, plain-words
// effect lines, pool legality verdicts on a fixture gun, apply
// round-trip, and entry-button presence. Folded from the mission
// harness so CI guards them. The whole file is PARTSGUIDE-gated:
// the Parts Guide sources land with their own stream, and the
// suite builds without them until then.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit;
using Gibbed.Borderlands2.SaveEdit.Games;

internal static partial class Program
{
    private static void RunPartsGuideTests()
    {
#if PARTSGUIDE
        PartsGuideCatalog.EnsureLoaded();
        Check(PartsGuideCatalog.LoadError == null,
            "parts guide: catalog loads (" + (PartsGuideCatalog.LoadError ?? "ok") + ")");
        Check(PartsGuideCatalog.Entries.Count > 3900,
            "parts guide: catalog covers all games (" + PartsGuideCatalog.Entries.Count + " parts)");

        GearStatsData.EnsureLoaded();
        var catalogPaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in PartsGuideCatalog.Entries)
        {
            if (entry.Game == "BL2" && entry.Kind == "weapon")
            {
                catalogPaths.Add(entry.Path);
            }
        }
        var missing = 0;
        foreach (var path in GearStatsData.WeaponParts.Keys)
        {
            if (catalogPaths.Contains(path) == false)
            {
                missing++;
            }
        }
        Check(missing == 0,
            "parts guide: every BL2 GearStats weapon part is in the catalog (missing " + missing + ")");

        PartsGuideEntry bayonet = null;
        foreach (var entry in PartsGuideCatalog.Entries)
        {
            if (entry.Path == "GD_Anemone_Weap_SniperRifles.Accessory.Sniper_Accessory_Bayonet1")
            {
                bayonet = entry;
            }
        }
        Check(bayonet != null && bayonet.Effects.Count == 1 &&
              bayonet.Effects[0].Text == "+50% Melee Damage",
            "parts guide: bayonet effect reads +50% Melee Damage in plain words");

        var bl1Slots = PartsGuideCatalog.SlotsFor("BL1", "weapon");
        Check(bl1Slots.Contains("Barrel") && bl1Slots.Contains("Magazine"),
            "parts guide: BL1 slots use the editor's slot names (Barrel, Magazine)");

        // Legality + apply on a fixture SMG.
        GameModules.SetCurrent(GameKind.Borderlands2);
        var smgBalance = InfoManager.WeaponBalance.Items
            .Select(kv => kv.Key)
            .FirstOrDefault(k => k.IndexOf("SMG_Bandit_2_Uncommon", StringComparison.Ordinal) >= 0);
        Check(smgBalance != null, "parts guide: fixture SMG balance resolves");
        var smg = new BaseWeapon()
        {
            WeaponType = "GD_Weap_SMG.A_Weapons.WT_SMG_Bandit",
            Balance = smgBalance,
            Manufacturer = "GD_Manufacturers.Manufacturers.Bandit",
        };
        string appliedSlot = null;
        string appliedPath = null;
        var vm = new PartsGuideViewModel("BL2", "weapon", smg, null, "Barrel",
            (slot, path) => { appliedSlot = slot; appliedPath = path; });
        Check(vm.VisibleParts.Count > 0,
            "parts guide: barrel slot lists parts (" + vm.VisibleParts.Count + ")");

        PartsGuideEntry inPool = null;
        PartsGuideEntry outPool = null;
        foreach (var entry in vm.VisibleParts)
        {
            vm.SelectedPart = entry;
            if (vm.LegalityLine.StartsWith("Legal on this gun") == true && inPool == null)
            {
                inPool = entry;
            }
            if (vm.LegalityLine.StartsWith("Not in this gun") == true && outPool == null)
            {
                outPool = entry;
            }
        }
        Check(inPool != null, "parts guide: an in-pool barrel reads legal on the fixture SMG");
        Check(outPool != null, "parts guide: an out-of-pool barrel reads the hybrid warning");

        if (inPool != null)
        {
            vm.SelectedPart = inPool;
            vm.ApplySelected();
            Check(appliedSlot == "Barrel" && appliedPath == inPool.Path,
                "parts guide: Apply lands the selected part on the gun's slot");
        }

        // Manufacturer paint variants: a part with legal paints
        // returns them (standard first), selecting one swaps the
        // detail picture; a part without renders stays standard-only.
        PartsGuideEntry variantPart = null;
        PartsGuideEntry plainPart = null;
        foreach (var entry in PartsGuideCatalog.Entries)
        {
            if (entry.Game == "BL2" && entry.Kind == "weapon" &&
                entry.Variants.Count > 1 && variantPart == null)
            {
                variantPart = entry;
            }
            if (entry.Variants.Count == 0 && plainPart == null)
            {
                plainPart = entry;
            }
        }
        Check(variantPart != null,
            "parts guide: catalog carries manufacturer paint variants");
        if (variantPart != null)
        {
            Check(variantPart.Thumb == variantPart.Variants[0].Thumb,
                "parts guide: grid picture is the standard paint (" +
                variantPart.Variants[0].Manufacturer + ")");
            vm.SelectedPart = variantPart;
            Check(vm.HasVariants == true && vm.DetailThumb == variantPart.Thumb,
                "parts guide: detail opens on the standard paint");
            vm.SelectVariant(variantPart.Variants[1]);
            Check(vm.DetailThumb == variantPart.Variants[1].Thumb &&
                  vm.DetailManufacturerLine.StartsWith(variantPart.Variants[1].Manufacturer),
                "parts guide: picking a paint swaps the detail picture (" +
                variantPart.Variants[1].Manufacturer + ")");
            var assembly = System.Reflection.Assembly.GetAssembly(
                typeof(Gibbed.Borderlands2.GameInfo.InfoManager));
            var missingThumbs = 0;
            foreach (var variant in variantPart.Variants)
            {
                using (var stream = assembly.GetManifestResourceStream(
                    "Gibbed.Borderlands2.GameInfo.Resources.PartThumbs." + variant.Thumb + ".png"))
                {
                    if (stream == null)
                    {
                        missingThumbs++;
                    }
                }
            }
            Check(missingThumbs == 0,
                "parts guide: variant pictures are embedded in the build (missing " + missingThumbs + ")");
        }
        if (plainPart != null)
        {
            vm.SelectedPart = plainPart;
            Check(vm.HasVariants == false && vm.DetailThumb == plainPart.Thumb,
                "parts guide: a part without paints shows the standard picture only");
        }

        // BL1 paints stay inside the type's legal manufacturers
        // (combat rifles: Dahl, Hyperion, Tediore).
        var bl1PaintsLegal = true;
        foreach (var entry in PartsGuideCatalog.Entries)
        {
            if (entry.Game == "BL1" &&
                entry.Path.StartsWith("gd_weap_combat_rifle.", StringComparison.OrdinalIgnoreCase) == true)
            {
                foreach (var variant in entry.Variants)
                {
                    if (variant.Manufacturer != "Dahl" &&
                        variant.Manufacturer != "Hyperion" &&
                        variant.Manufacturer != "Tediore")
                    {
                        bl1PaintsLegal = false;
                    }
                }
            }
        }
        Check(bl1PaintsLegal,
            "parts guide: BL1 combat rifle paints stay legal (Dahl, Hyperion, Tediore)");

        var root = RepoPaths.Root + "/projects/Gibbed.Borderlands2.SaveEdit";
        Check(File.ReadAllText(root + "/Helpers/PartsGuideWindow.xaml").Contains("Apply To Item"),
            "parts guide: window carries the Apply To Item button");
        Check(File.ReadAllText(root + "/Tabs/BackpackView.xaml").Contains("OpenPartsGuide"),
            "parts guide: backpack gear editor carries the Parts Guide button");
        Check(File.ReadAllText(root + "/Tabs/Bl1InventoryView.xaml").Contains("OpenPartsGuide"),
            "parts guide: BL1 inventory carries the Parts Guide button");
#endif
    }
}
