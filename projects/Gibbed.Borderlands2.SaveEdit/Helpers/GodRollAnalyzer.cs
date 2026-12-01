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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Gibbed.Borderlands2.FileFormats.Items;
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
                    typeKey = "pistol";
                    break;
                case "SMGs":
                    typeKey = "smg";
                    break;
                case "Shotguns":
                    typeKey = "shotgun";
                    break;
                case "Sniper Rifles":
                    typeKey = "sniper";
                    break;
                case "Assault Rifles":
                    typeKey = "assault rifle";
                    break;
                case "Launchers":
                    typeKey = "rocket launcher";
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
                    case "grip":
                        current = weapon.GripPart;
                        break;
                    case "sight":
                        current = weapon.SightPart;
                        break;
                    case "stock":
                        current = weapon.StockPart;
                        break;
                    case "accessory #1":
                        current = weapon.Accessory1Part;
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

            return text;
        }
    }
}
