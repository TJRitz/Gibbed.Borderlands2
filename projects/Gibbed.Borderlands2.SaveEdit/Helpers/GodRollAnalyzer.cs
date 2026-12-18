// Added 2026-12-01: god-roll detector for the weapon browser
// (TJ Ritz's fork, zlib). Rules (TJ-tunable, documented in
// docs/gear-stat-data.md): every legal part in every slot of the
// gun's balance is tried; the score is the stat engine's
// crit/accuracy-weighted sustained DPS plus an elemental DoT
// approximation. A slot's ratio is current score / best score for
// that slot; the weak link is the lowest ratio. The overall ratio
// compares the current build against the per-slot-best build:
//   >= 99.5% God Roll, >= 95% Great, >= 85% Good, else Holding
//   You Back. TJ's Perfect preset match is reported alongside.
// Class mods and relics are rated from their parts instead:
// a class mod's score is its stat bonuses and skill points,
// each normalized against the best its legal parts can reach;
// a relic's score is its Theta grade (blended with how many
// effect slots its Enable parts switch on, when the balance
// offers a choice). Same rating bands.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal sealed class GodRollSlotResult
    {
        public string Slot;
        public string CurrentPart;
        public string BestPart;
        public double Ratio;
        public double GainPercent;
    }

    internal sealed class GodRollResult
    {
        public string Rating;
        public double OverallRatio;
        public GodRollSlotResult WeakLink;
        public List<GodRollSlotResult> Slots = new List<GodRollSlotResult>();
        public string PerfectNote;
        public string Message;
        public string ItemNote;
    }

    internal static class GodRollAnalyzer
    {
        public static GodRollResult Analyze(BaseWeapon weapon, int level, int overpower)
        {
            var result = new GodRollResult();
            if (weapon == null)
            {
                result.Message = "Pick a weapon first.";
                return result;
            }

            WeaponBalanceDefinition balance;
            WeaponTypeDefinition weaponType;
            if (InfoManager.WeaponBalance.TryGetValue(weapon.Balance, out balance) == false ||
                InfoManager.WeaponTypes.TryGetValue(weapon.WeaponType, out weaponType) == false)
            {
                result.Message = "This gun's balance isn't in the data, so it can't be rated.";
                return result;
            }

            WeaponBalanceDefinition resolved;
            try
            {
                resolved = balance.Create(weaponType);
            }
            catch (ResourceNotFoundException)
            {
                result.Message = "This gun's balance doesn't fit its type, so it can't be rated.";
                return result;
            }

            var current = GearStatEngine.ComputeWeapon(weapon, level, overpower);
            if (current.HasData == false || current.Score <= 0)
            {
                result.Message = "No stat data for this gun yet, so it can't be rated.";
                return result;
            }

            var slotPools = new[]
            {
                Tuple.Create("Body", resolved.Parts.BodyParts, (Func<BaseWeapon, string>)(w => w.BodyPart),
                    (Action<BaseWeapon, string>)((w, v) => w.BodyPart = v)),
                Tuple.Create("Grip", resolved.Parts.GripParts, (Func<BaseWeapon, string>)(w => w.GripPart),
                    (Action<BaseWeapon, string>)((w, v) => w.GripPart = v)),
                Tuple.Create("Barrel", resolved.Parts.BarrelParts, (Func<BaseWeapon, string>)(w => w.BarrelPart),
                    (Action<BaseWeapon, string>)((w, v) => w.BarrelPart = v)),
                Tuple.Create("Sight", resolved.Parts.SightParts, (Func<BaseWeapon, string>)(w => w.SightPart),
                    (Action<BaseWeapon, string>)((w, v) => w.SightPart = v)),
                Tuple.Create("Stock", resolved.Parts.StockParts, (Func<BaseWeapon, string>)(w => w.StockPart),
                    (Action<BaseWeapon, string>)((w, v) => w.StockPart = v)),
                Tuple.Create("Elemental", resolved.Parts.ElementalParts, (Func<BaseWeapon, string>)(w => w.ElementalPart),
                    (Action<BaseWeapon, string>)((w, v) => w.ElementalPart = v)),
                Tuple.Create("Accessory #1", resolved.Parts.Accessory1Parts, (Func<BaseWeapon, string>)(w => w.Accessory1Part),
                    (Action<BaseWeapon, string>)((w, v) => w.Accessory1Part = v)),
                Tuple.Create("Accessory #2", resolved.Parts.Accessory2Parts, (Func<BaseWeapon, string>)(w => w.Accessory2Part),
                    (Action<BaseWeapon, string>)((w, v) => w.Accessory2Part = v)),
                Tuple.Create("Material", resolved.Parts.MaterialParts, (Func<BaseWeapon, string>)(w => w.MaterialPart),
                    (Action<BaseWeapon, string>)((w, v) => w.MaterialPart = v)),
            };

            var bestBuild = new BaseWeapon(weapon);
            foreach (var slotPool in slotPools)
            {
                var pool = slotPool.Item2;
                if (pool == null || pool.Count == 0)
                {
                    continue;
                }

                var currentPart = slotPool.Item3(weapon);
                var bestPart = currentPart;
                var bestScore = current.Score;

                foreach (var candidate in pool.Distinct())
                {
                    if (candidate == currentPart)
                    {
                        continue;
                    }

                    var trial = new BaseWeapon(weapon);
                    slotPool.Item4(trial, candidate);
                    var trialResult = GearStatEngine.ComputeWeapon(trial, level, overpower);
                    if (trialResult.HasData == true && trialResult.Score > bestScore)
                    {
                        bestScore = trialResult.Score;
                        bestPart = candidate;
                    }
                }

                slotPool.Item4(bestBuild, bestPart);
                result.Slots.Add(new GodRollSlotResult()
                {
                    Slot = slotPool.Item1,
                    CurrentPart = currentPart,
                    BestPart = bestPart,
                    Ratio = bestScore > 0 ? current.Score / bestScore : 1,
                    GainPercent = current.Score > 0
                        ? (bestScore / current.Score - 1) * 100
                        : 0,
                });
            }

            var bestResult = GearStatEngine.ComputeWeapon(bestBuild, level, overpower);
            result.OverallRatio = bestResult.Score > 0
                ? Math.Min(1, current.Score / bestResult.Score)
                : 1;

            result.Rating = result.OverallRatio >= 0.995
                ? "God Roll"
                : result.OverallRatio >= 0.95
                    ? "Great"
                    : result.OverallRatio >= 0.85
                        ? "Good"
                        : "Holding You Back";

            result.WeakLink = result.Slots
                .Where(s => s.BestPart != s.CurrentPart)
                .OrderBy(s => s.Ratio)
                .FirstOrDefault();

            result.PerfectNote = PerfectNote(weapon);
            return result;
        }

        // ---- Class mods and relics ----

        private sealed class ItemSlotPool
        {
            public string Label;
            public List<string> Pool;
            public Func<BaseItem, string> Get;
            public Action<BaseItem, string> Set;
        }

        private static List<ItemSlotPool> GetItemPools(BaseItem item)
        {
            ItemBalanceDefinition balance;
            ItemDefinition itemDef;
            if (InfoManager.ItemBalance.TryGetValue(item.Balance, out balance) == false ||
                InfoManager.Items.TryGetValue(item.Item, out itemDef) == false)
            {
                return null;
            }

            ItemBalanceDefinition resolved;
            try
            {
                resolved = balance.Create(itemDef);
            }
            catch (ResourceNotFoundException)
            {
                return null;
            }

            return new List<ItemSlotPool>()
            {
                new ItemSlotPool() { Label = "Alpha", Pool = resolved.Parts.AlphaParts,
                    Get = i => i.AlphaPart, Set = (i, v) => i.AlphaPart = v },
                new ItemSlotPool() { Label = "Beta", Pool = resolved.Parts.BetaParts,
                    Get = i => i.BetaPart, Set = (i, v) => i.BetaPart = v },
                new ItemSlotPool() { Label = "Gamma", Pool = resolved.Parts.GammaParts,
                    Get = i => i.GammaPart, Set = (i, v) => i.GammaPart = v },
                new ItemSlotPool() { Label = "Delta", Pool = resolved.Parts.DeltaParts,
                    Get = i => i.DeltaPart, Set = (i, v) => i.DeltaPart = v },
                new ItemSlotPool() { Label = "Epsilon", Pool = resolved.Parts.EpsilonParts,
                    Get = i => i.EpsilonPart, Set = (i, v) => i.EpsilonPart = v },
                new ItemSlotPool() { Label = "Zeta", Pool = resolved.Parts.ZetaParts,
                    Get = i => i.ZetaPart, Set = (i, v) => i.ZetaPart = v },
                new ItemSlotPool() { Label = "Eta", Pool = resolved.Parts.EtaParts,
                    Get = i => i.EtaPart, Set = (i, v) => i.EtaPart = v },
                new ItemSlotPool() { Label = "Theta", Pool = resolved.Parts.ThetaParts,
                    Get = i => i.ThetaPart, Set = (i, v) => i.ThetaPart = v },
                new ItemSlotPool() { Label = "Material", Pool = resolved.Parts.MaterialParts,
                    Get = i => i.MaterialPart, Set = (i, v) => i.MaterialPart = v },
            };
        }

        public static GodRollResult AnalyzeItem(BaseItem item, int level, int overpower)
        {
            var result = new GodRollResult();
            if (item == null)
            {
                result.Message = "Pick an item first.";
                return result;
            }

            GearStatsData.EnsureLoaded();
            ClassModDefinition classMod;
            RelicDefinition relic = null;
            var isClassMod = GearStatsData.ClassMods.TryGetValue(item.Item, out classMod);
            var isRelic = isClassMod == false &&
                          (GearStatsData.Relics.TryGetValue(item.Item, out relic) == true ||
                           GearStatsData.TpsRelics.TryGetValue(item.Item, out relic) == true);
            if (isClassMod == false && isRelic == false)
            {
                result.Message = "God-roll rating covers weapons, class mods and relics.";
                return result;
            }

            var pools = GetItemPools(item);
            if (pools == null)
            {
                result.Message = "This item's balance isn't in the data, so it can't be rated.";
                return result;
            }

            Func<BaseItem, double> score = isClassMod == true
                ? (Func<BaseItem, double>)(i => ClassModScore(i, classMod, level, overpower, pools))
                : (i => RelicScore(i, relic));

            var currentScore = score(item);
            var bestBuild = new BaseItem(item);
            foreach (var slotPool in pools)
            {
                if (slotPool.Pool == null || slotPool.Pool.Count == 0)
                {
                    continue;
                }

                var currentPart = slotPool.Get(item);
                var bestPart = currentPart;
                var bestScore = currentScore;
                foreach (var candidate in slotPool.Pool.Distinct())
                {
                    if (candidate == currentPart)
                    {
                        continue;
                    }

                    var trial = new BaseItem(item);
                    slotPool.Set(trial, candidate);
                    var trialScore = score(trial);
                    if (trialScore > bestScore)
                    {
                        bestScore = trialScore;
                        bestPart = candidate;
                    }
                }

                slotPool.Set(bestBuild, bestPart);
                result.Slots.Add(new GodRollSlotResult()
                {
                    Slot = slotPool.Label,
                    CurrentPart = currentPart,
                    BestPart = bestPart,
                    Ratio = bestScore > 0 ? currentScore / bestScore : 1,
                    GainPercent = currentScore > 0
                        ? (bestScore / currentScore - 1) * 100
                        : 0,
                });
            }

            var bestScoreTotal = score(bestBuild);
            result.OverallRatio = bestScoreTotal > 0
                ? Math.Min(1, currentScore / bestScoreTotal)
                : 1;
            result.Rating = result.OverallRatio >= 0.995
                ? "God Roll"
                : result.OverallRatio >= 0.95
                    ? "Great"
                    : result.OverallRatio >= 0.85
                        ? "Good"
                        : "Holding You Back";
            result.WeakLink = result.Slots
                .Where(s => s.BestPart != s.CurrentPart)
                .OrderBy(s => s.Ratio)
                .FirstOrDefault();

            if (isClassMod == true)
            {
                result.PerfectNote =
                    "Skill points are set by your level and the specialization " +
                    "part, not rolled per skill.";
                result.ItemNote =
                    "Rated on stat bonuses and skill points against the best " +
                    "legal parts for this balance.";
            }
            else
            {
                result.ItemNote = RelicShortfallNote(item, relic, level);
            }

            return result;
        }

        // Normalized score with the real formulas: every stat
        // bonus (Init at effective level incl. OP, gradeCount
        // from definition + equipped part) scaled 0-1 between
        // the worst and best its legal stat parts can reach,
        // plus every skill slot's points as a fraction of the
        // best its legal specialization parts reach. Inactive
        // slots score 0 for that slot.
        private static double ClassModScore(
            BaseItem item, ClassModDefinition definition, int level, int overpower,
            List<ItemSlotPool> pools)
        {
            var effectiveLevel = GearStatEngine.ClassModEffectiveLevel(level, overpower);
            var total = 0.0;

            foreach (var stat in definition.Stats)
            {
                var values = new List<double>();
                foreach (var slotPool in pools)
                {
                    if (slotPool.Pool == null)
                    {
                        continue;
                    }

                    foreach (var candidate in slotPool.Pool.Distinct())
                    {
                        var trial = new BaseItem(item);
                        slotPool.Set(trial, candidate);
                        if (GearStatEngine.StatSlotActivated(
                                trial, stat.Slot, stat.DefinitionActivated) == true)
                        {
                            values.Add(GearStatEngine.ClassModStatValue(
                                stat, effectiveLevel,
                                GearStatEngine.StatGradeCount(
                                    trial, stat.Slot, stat.DefinitionIncrease)));
                        }
                    }
                }

                if (values.Count == 0)
                {
                    continue;
                }

                var min = values.Min();
                var max = values.Max();
                if (GearStatEngine.StatSlotActivated(
                        item, stat.Slot, stat.DefinitionActivated) == false)
                {
                    continue;
                }

                var current = GearStatEngine.ClassModStatValue(
                    stat, effectiveLevel,
                    GearStatEngine.StatGradeCount(item, stat.Slot, stat.DefinitionIncrease));
                total += Math.Abs(max - min) < 0.000001
                    ? 1
                    : (current - min) / (max - min);
            }

            foreach (var slot in definition.SkillSlots)
            {
                var points = GearStatEngine.SkillSlotPoints(item, slot, level);
                var maxPoints = points;
                foreach (var slotPool in pools)
                {
                    if (slotPool.Label != "Alpha" || slotPool.Pool == null)
                    {
                        continue;
                    }

                    foreach (var candidate in slotPool.Pool.Distinct())
                    {
                        var trial = new BaseItem(item);
                        trial.AlphaPart = candidate;
                        var trialPoints = GearStatEngine.SkillSlotPoints(trial, slot, level);
                        if (trialPoints > maxPoints)
                        {
                            maxPoints = trialPoints;
                        }
                    }
                }

                total += maxPoints > 0 ? (double)points / maxPoints : 1;
            }

            return total;
        }

        private static double RelicScore(BaseItem item, RelicDefinition definition)
        {
            var gradeTables = GearStatEngine.IsOzKit(item) == true
                ? GearStatsData.TpsGradeTables
                : GearStatsData.GradeTables;
            var grade = GearStatEngine.RelicGrade(item);
            if (grade < 0)
            {
                grade = gradeTables.RelicGradeMin;
            }

            var gradeMax = Math.Max(1, gradeTables.RelicGradeMax);
            var gradeRatio = Math.Min(1, (double)grade / gradeMax);

            var enableParts = GearStatEngine.IsOzKit(item) == true
                ? GearStatsData.TpsRelicEnableParts
                : GearStatsData.RelicEnableParts;
            var hasEnableParts = definition.DefinitionActivatedSlots.Count > 0 ||
                GearStatEngine.ItemPartPaths(item).Any(p =>
                    string.IsNullOrEmpty(p) == false &&
                    enableParts.ContainsKey(p));
            if (hasEnableParts == false || definition.Effects.Count == 0)
            {
                return gradeRatio;
            }

            var enabledFraction = (double)GearStatEngine
                .EnabledRelicEffects(item, definition).Count / definition.Effects.Count;
            return 0.5 * gradeRatio + 0.5 * enabledFraction;
        }

        private static string RelicShortfallNote(
            BaseItem item, RelicDefinition definition, int level)
        {
            var gradeTables = GearStatEngine.IsOzKit(item) == true
                ? GearStatsData.TpsGradeTables
                : GearStatsData.GradeTables;
            var grade = GearStatEngine.RelicGrade(item);
            var gradeMax = gradeTables.RelicGradeMax;
            if (grade < 0)
            {
                grade = gradeTables.RelicGradeMin;
            }

            if (grade >= gradeMax)
            {
                return "Rated on Theta grade — already at the max grade.";
            }

            RelicEffect worst = null;
            var worstShortfall = 0.0;
            foreach (var effect in GearStatEngine.EnabledRelicEffects(item, definition))
            {
                var currentValue = GearStatEngine.ArtifactEffectValue(item, effect, level, grade);
                var maxValue = GearStatEngine.ArtifactEffectValue(item, effect, level, gradeMax);
                if (currentValue.HasValue == false || maxValue.HasValue == false)
                {
                    continue;
                }

                var current = currentValue.Value;
                var max = maxValue.Value;
                if (Math.Abs(max) < 0.000001)
                {
                    continue;
                }

                var shortfall = (max - current) / Math.Abs(max);
                if (shortfall > worstShortfall)
                {
                    worstShortfall = shortfall;
                    worst = effect;
                }
            }

            if (worst == null)
            {
                return "Rated on Theta grade (grade " + grade + " of " + gradeMax + ").";
            }

            var label = string.IsNullOrEmpty(worst.Label) == false ? worst.Label : "Bonus";
            return "Rated on Theta grade (grade " + grade + " of " + gradeMax +
                   "). Biggest shortfall: " + label + " is " +
                   (worstShortfall * 100).ToString("0.0", CultureInfo.InvariantCulture) +
                   "% below its max-grade value.";
        }

        private static string PerfectNote(BaseWeapon weapon)
        {
            // TJ's Perfect presets are keyed by family name in
            // TJPerfect; report how many of the preset's named slots
            // the current build already matches (Preset 1).
            var family = PickerBuilder.FamilyNameForPath(weapon.WeaponType);
            if (string.IsNullOrEmpty(family) == true)
            {
                return null;
            }

            string typeKey;
            switch (family)
            {
                case "Pistols":
                    typeKey = "Pistol";
                    break;
                case "SMGs":
                    typeKey = "SMG";
                    break;
                case "Shotguns":
                    typeKey = "Shotgun";
                    break;
                case "Sniper Rifles":
                    typeKey = "Sniper";
                    break;
                case "Assault Rifles":
                    typeKey = "Assault Rifle";
                    break;
                case "Launchers":
                    typeKey = "Rocket Launcher";
                    break;
                case "Lasers":
                    typeKey = "Laser";
                    break;
                default:
                    return null;
            }
            var preset = TJPerfect.GetPresetParts(typeKey, 1);
            if (preset == null || preset.Count == 0)
            {
                return null;
            }

            var matched = 0;
            var total = 0;
            foreach (var kv in preset)
            {
                string current;
                switch (kv.Key)
                {
                    case "Grip":
                        current = weapon.GripPart;
                        break;
                    case "Sight":
                        current = weapon.SightPart;
                        break;
                    case "Stock":
                        current = weapon.StockPart;
                        break;
                    case "Accessory #1":
                        current = weapon.Accessory1Part;
                        break;
                    case "Accessory #2":
                        // TPS Perfect always carries Piercing
                        // Rounds here (30% chance to ignore
                        // shields); BL2 presets never name it.
                        current = weapon.Accessory2Part;
                        break;
                    default:
                        continue;
                }

                total++;
                if (kv.Value != null &&
                    kv.Value.Any(v => current != null &&
                        current.IndexOf(v, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    matched++;
                }
            }

            if (total == 0)
            {
                return null;
            }

            return "TJ's Perfect (Preset 1): " + matched + " of " + total +
                   " preset parts already match.";
        }

        // Stat-card lines for the slot editor (1.4.3, Terry:
        // "where is the god roll button inside the gear
        // editor?"). The verdict lives on the Backpack/Bank
        // stat card now, not only in the Gear Browser: rating +
        // percentage up front, the weak link (or the all-best
        // note) as the detail, TJ's Perfect match on its own
        // line. Unratable gear says so instead of vanishing.
        public static List<GearStatLine> ToStatLines(GodRollResult result)
        {
            var lines = new List<GearStatLine>();
            if (result == null)
            {
                return lines;
            }

            if (string.IsNullOrEmpty(result.Message) == false)
            {
                lines.Add(new GearStatLine
                {
                    Label = "God Roll",
                    Value = "Not Rated",
                    Detail = result.Message,
                });
                return lines;
            }

            var detail = result.WeakLink != null
                ? "Weak link: " + result.WeakLink.Slot + " (" +
                  HybridViewModel.FriendlyPartName(result.WeakLink.CurrentPart) +
                  "). Best legal pick: " +
                  HybridViewModel.FriendlyPartName(result.WeakLink.BestPart) +
                  " (+" + result.WeakLink.GainPercent.ToString("0.0", CultureInfo.InvariantCulture) +
                  "% score)."
                : "Every slot is already the best legal pick.";
            if (string.IsNullOrEmpty(result.ItemNote) == false)
            {
                detail += " " + result.ItemNote;
            }

            lines.Add(new GearStatLine
            {
                Label = "God Roll",
                Value = result.Rating + " — " +
                        (result.OverallRatio * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%",
                Detail = detail,
            });

            if (string.IsNullOrEmpty(result.PerfectNote) == false)
            {
                lines.Add(new GearStatLine
                {
                    Label = "TJ's Perfect",
                    Value = result.PerfectNote,
                    Detail = string.Empty,
                });
            }

            return lines;
        }

        public static string Describe(GodRollResult result)
        {
            if (result == null)
            {
                return string.Empty;
            }

            if (string.IsNullOrEmpty(result.Message) == false)
            {
                return result.Message;
            }

            var text = result.Rating + " — " +
                       (result.OverallRatio * 100).ToString("0.0", CultureInfo.InvariantCulture) +
                       "% of the best legal build for this balance.";
            if (result.WeakLink != null)
            {
                text += " Weak link: " + result.WeakLink.Slot + " (" +
                        HybridViewModel.FriendlyPartName(result.WeakLink.CurrentPart) +
                        "). Best legal pick: " +
                        HybridViewModel.FriendlyPartName(result.WeakLink.BestPart) +
                        " (+" + result.WeakLink.GainPercent.ToString("0.0", CultureInfo.InvariantCulture) +
                        "% score).";
            }
            else
            {
                text += " Every slot is already the best legal pick.";
            }

            if (string.IsNullOrEmpty(result.PerfectNote) == false)
            {
                text += " " + result.PerfectNote;
            }

            if (string.IsNullOrEmpty(result.ItemNote) == false)
            {
                text += " " + result.ItemNote;
            }

            return text;
        }
    }
}
