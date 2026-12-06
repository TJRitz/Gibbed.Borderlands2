using System;
using System.Collections.Generic;
using System.Globalization;

namespace Gibbed.Borderlands2.GameInfo.Bl1
{
    // BL1 God-Roll rating (1.4.3, Terry: all three games).
    // BL1 has no per-part rating model like BL2/TPS, so the
    // score comes straight off the computed stat card — the
    // same numbers the editor shows — and the verdict is the
    // current score as a percentage of the best legal build
    // for this type and grade at this level.
    //
    // Weapons: sustained DPS = damage x projectiles x
    // magazine / (magazine / fire rate + reload), mirroring
    // the BL2 card; burst DPS when the card carries no
    // reload. Shields: capacity, recharge delay breaking
    // ties. Grenade mods: damage. Command decks: total
    // bonuses, skill points counting x10.
    //
    // "Legal" mirrors the game: a part belongs to a weapon
    // family (its package), so only same-family parts are
    // tried. Type, grade, manufacturer, prefix and title are
    // the item's identity and are never varied — the same
    // rule the BL2/TPS analyzer follows.
    public sealed class Bl1GodRollResult
    {
        public bool Rated;
        public string Message;      // why not rated
        public string Rating;       // God Roll / Great / Good / Holding You Back
        public double Percent;      // 0-100 of the best legal build
        public string Detail;       // weak link + what the score is based on
        public string[] BestPaths;  // per slot index; null = keep current
    }

    public static class Bl1GodRoll
    {
        private struct Score : IComparable<Score>
        {
            public double Primary;
            public double Tiebreak; // shields: -delay, then rate folded in

            public int CompareTo(Score other)
            {
                var c = this.Primary.CompareTo(other.Primary);
                return c != 0 ? c : this.Tiebreak.CompareTo(other.Tiebreak);
            }
        }

        private static readonly string[] WeaponVariableSlots =
        {
            "Body", "Grip", "Magazine", "Barrel", "Sight",
            "Stock", "Action", "Accessory", "Material",
        };

        private static readonly string[] ItemVariableSlots =
        {
            "Body", "LeftSide", "RightSide", "Material",
        };

        private static readonly string[] OptionalSlots =
        {
            "Sight", "Stock", "Action", "Accessory", "Material",
            "LeftSide", "RightSide",
        };

        public static Bl1GodRollResult Analyze(
            string[] partPaths, bool isWeapon, int quality, int levelIndex, bool enhanced)
        {
            var result = new Bl1GodRollResult();
            if (partPaths == null)
            {
                result.Message = "No gear selected.";
                return result;
            }

            var slotNames = isWeapon == true
                ? Bl1Data.WeaponSlotNames
                : Bl1Data.ItemSlotNames;
            result.BestPaths = new string[slotNames.Length];

            var basis = string.Empty;
            var current = ScoreFor(partPaths, isWeapon, quality, levelIndex, enhanced, out basis);
            if (current.HasValue == false || current.Value.Primary <= 0)
            {
                result.Message =
                    "Not rated — this gear has no computed stat card to score.";
                return result;
            }

            // Legal pools per variable slot.
            var typePath = partPaths[Array.IndexOf(slotNames, "Type")];
            var manufacturerIndex = Array.IndexOf(slotNames, "Manufacturer");
            var manufacturerPath = manufacturerIndex >= 0 && manufacturerIndex < partPaths.Length
                ? partPaths[manufacturerIndex]
                : null;
            var pools = new Dictionary<int, List<string>>();
            foreach (var slotName in isWeapon == true ? WeaponVariableSlots : ItemVariableSlots)
            {
                var index = Array.IndexOf(slotNames, slotName);
                if (index < 0 || index >= partPaths.Length)
                {
                    continue;
                }
                pools[index] = LegalPool(slotName, isWeapon, typePath, partPaths[index], manufacturerPath);
            }

            // Two greedy passes: per-slot best against the
            // current build, then again against the improved
            // build so slot interactions settle.
            var best = (string[])partPaths.Clone();
            var bestScore = current.Value;
            var weakSlot = -1;
            var weakGain = 0.0;
            string weakBestPath = null;

            for (var pass = 0; pass < 2; pass++)
            {
                foreach (var pair in pools)
                {
                    var index = pair.Key;
                    var slotBest = best[index];
                    var slotBestScore = ScoreFor(best, isWeapon, quality, levelIndex, enhanced, out basis)
                        ?? bestScore;
                    foreach (var candidate in pair.Value)
                    {
                        if (string.Equals(candidate, best[index], StringComparison.OrdinalIgnoreCase) == true)
                        {
                            continue;
                        }
                        var trial = (string[])best.Clone();
                        trial[index] = candidate;
                        var trialScore = ScoreFor(trial, isWeapon, quality, levelIndex, enhanced, out basis);
                        if (trialScore.HasValue == true &&
                            trialScore.Value.CompareTo(slotBestScore) > 0)
                        {
                            slotBestScore = trialScore.Value;
                            slotBest = candidate;
                        }
                    }

                    if (pass == 0)
                    {
                        // Weak link = biggest single-slot gain
                        // over the build Terry actually has.
                        var gain = slotBestScore.Primary - current.Value.Primary;
                        if (gain > weakGain &&
                            string.Equals(slotBest, partPaths[index], StringComparison.OrdinalIgnoreCase) == false)
                        {
                            weakGain = gain;
                            weakSlot = index;
                            weakBestPath = slotBest;
                        }
                    }

                    best[index] = slotBest;
                    if (slotBestScore.CompareTo(bestScore) > 0)
                    {
                        bestScore = slotBestScore;
                    }
                }
            }

            if (bestScore.Primary <= 0)
            {
                result.Message =
                    "Not rated — no legal build scored above zero.";
                return result;
            }

            for (var i = 0; i < slotNames.Length && i < best.Length; i++)
            {
                if (string.Equals(best[i], partPaths[i], StringComparison.OrdinalIgnoreCase) == false)
                {
                    result.BestPaths[i] = best[i];
                }
            }

            result.Percent = Math.Min(100.0, current.Value.Primary / bestScore.Primary * 100.0);
            result.Rating = result.Percent >= 99.5
                ? "God Roll"
                : result.Percent >= 95.0
                    ? "Great"
                    : result.Percent >= 85.0
                        ? "Good"
                        : "Holding You Back";
            result.Rated = true;

            var detail = weakSlot >= 0
                ? "Weak link: " + slotNames[weakSlot] + " — swap '" +
                  Bl1Data.PartDisplayName(partPaths[weakSlot]).Trim() + "' for '" +
                  Bl1Data.PartDisplayName(weakBestPath).Trim() + "'."
                : "Every slot is already the best legal pick.";
            result.Detail = detail + " " + basis +
                " Name and maker parts are left as they are.";
            return result;
        }

        private static List<string> LegalPool(
            string slotName, bool isWeapon, string typePath, string currentPath, string manufacturerPath)
        {
            var pool = new List<string>();
            var typeToken = FamilyToken(typePath);
            var currentToken = FamilyToken(currentPath);
            var manufacturerToken = ManufacturerToken(manufacturerPath);

            // A unique-bound part (the Bitch's barrel, the
            // Cracked Sash's body) IS the item's identity:
            // the slot is fixed, exactly like type and title.
            if (UniqueTokenOf(currentPath) != null)
            {
                pool.Add(currentPath);
                return pool;
            }

            foreach (var entry in Bl1Data.PartsForSlot(slotName, isWeapon))
            {
                var isCurrent = string.Equals(
                    entry.Path, currentPath, StringComparison.OrdinalIgnoreCase);
                if (isCurrent == false)
                {
                    // Unique parts belong to their unique; the
                    // game never spawns them on other gear.
                    if (entry.Path.IndexOf("uniqueparts", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        UniqueTokenOf(entry.Path) != null)
                    {
                        continue;
                    }

                    if (slotName == "Material" && manufacturerToken != null)
                    {
                        // Materials spawn from the maker's own
                        // pool (Material_Hyperion_3 and kin);
                        // special materials like chameleon
                        // (+250% damage) are not legal picks
                        // for other makers' gear.
                        if (entry.Path.IndexOf("ManufacturerMaterials.Material_" + manufacturerToken + "_",
                                StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            continue;
                        }
                        pool.Add(entry.Path);
                        continue;
                    }
                }

                var token = FamilyToken(entry.Path);
                if (token == typeToken || token == currentToken)
                {
                    pool.Add(entry.Path);
                }
            }

            if (Bl1Data.IsNone(currentPath) == false &&
                pool.Exists(p => string.Equals(p, currentPath, StringComparison.OrdinalIgnoreCase)) == false)
            {
                pool.Add(currentPath);
            }

            if (Array.IndexOf(OptionalSlots, slotName) >= 0)
            {
                pool.Add("None");
            }

            return pool;
        }

        // Unique titles (TitleM_Hyperion1_Bitch,
        // TitleP_Atlas_Aries) name the uniques; a part whose
        // name carries one of those names (barrel5_Hyperion_
        // Bitch, acc5_SandSCrux, body4_CrackedSash) belongs
        // to that unique and no other gear.
        private static HashSet<string> _UniqueTokens;

        private static string UniqueTokenOf(string path)
        {
            if (string.IsNullOrEmpty(path) == true || Bl1Data.IsNone(path) == true)
            {
                return null;
            }

            if (_UniqueTokens == null)
            {
                _UniqueTokens = new HashSet<string>();
                foreach (var isWeapon in new[] { true, false })
                {
                    foreach (var title in Bl1Data.PartsForSlot("Title", isWeapon))
                    {
                        var last = title.Path.Substring(title.Path.LastIndexOf('.') + 1);
                        if (last.StartsWith("TitleM_", StringComparison.OrdinalIgnoreCase) == true ||
                            last.StartsWith("TitleP_", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            var token = last.Substring(last.LastIndexOf('_') + 1).ToLowerInvariant();
                            if (token.Length >= 3)
                            {
                                _UniqueTokens.Add(token);
                            }
                        }
                    }
                }
            }

            var segment = path.Substring(path.LastIndexOf('.') + 1).ToLowerInvariant();
            foreach (var piece in segment.Split('_'))
            {
                foreach (var token in _UniqueTokens)
                {
                    if (piece == token || piece.EndsWith(token) == true)
                    {
                        return token;
                    }
                }
            }
            return null;
        }

        // "gd_manufacturers.Manufacturers.Hyperion" -> "Hyperion",
        // the token manufacturer materials carry in their paths.
        private static string ManufacturerToken(string manufacturerPath)
        {
            if (string.IsNullOrEmpty(manufacturerPath) == true ||
                Bl1Data.IsNone(manufacturerPath) == true)
            {
                return null;
            }
            var last = manufacturerPath.Substring(manufacturerPath.LastIndexOf('.') + 1);
            return last.Length == 0 ? null : last;
        }

        // The family a part belongs to, from its package:
        // gd_weap_combat_rifle -> combatrifle,
        // dlc3_gd_weap_UniqueParts.CombatRifle -> combatrifle,
        // dlc3_gd_CommandDecks -> commanddecks.
        private static string FamilyToken(string path)
        {
            if (string.IsNullOrEmpty(path) == true || Bl1Data.IsNone(path) == true)
            {
                return string.Empty;
            }

            var segments = path.Split('.');
            var package = segments[0].ToLowerInvariant();
            if (package.StartsWith("startup_int") == true && segments.Length > 1)
            {
                package = segments[1].ToLowerInvariant();
                segments = path.Substring(path.IndexOf('.') + 1).Split('.');
            }
            if (package.StartsWith("dlc") == true)
            {
                var underscore = package.IndexOf('_');
                if (underscore > 0)
                {
                    package = package.Substring(underscore + 1);
                }
            }

            string token;
            if (package.Contains("uniqueparts") == true && segments.Length > 1)
            {
                token = segments[1].ToLowerInvariant();
            }
            else
            {
                token = package;
                if (token.StartsWith("gd_weap_") == true)
                {
                    token = token.Substring("gd_weap_".Length);
                }
                else if (token.StartsWith("gd_") == true)
                {
                    token = token.Substring("gd_".Length);
                }
            }

            return token.Replace("_", string.Empty).Replace("-", string.Empty);
        }

        private static Score? ScoreFor(
            string[] partPaths, bool isWeapon, int quality, int levelIndex, bool enhanced,
            out string basis)
        {
            basis = string.Empty;
            var card = isWeapon == true
                ? Bl1Data.ComputedWeaponCard(partPaths, quality, levelIndex, enhanced)
                : Bl1Data.ComputedItemCard(partPaths, quality, levelIndex, enhanced);
            if (card == null)
            {
                return null;
            }

            if (isWeapon == true)
            {
                double damage, projectiles, fireRate, magazine, reload;
                if (TryWeaponNumbers(card, out damage, out projectiles, out fireRate, out magazine, out reload) == false)
                {
                    return null;
                }

                if (reload > 0 && magazine > 0 && fireRate > 0)
                {
                    basis = "Rated on sustained DPS (damage x projectiles over the magazine + reload) against the best legal build for this type and grade.";
                    return new Score
                    {
                        Primary = damage * projectiles * magazine / (magazine / fireRate + reload),
                    };
                }

                basis = "Rated on burst DPS (damage x projectiles x fire rate — this card carries no reload) against the best legal build for this type and grade.";
                return new Score { Primary = damage * projectiles * fireRate };
            }

            // Items: the card's own headline decides.
            double capacity, delay, rate, grenadeDamage;
            if (TryLineNumber(card, "Capacity", out capacity) == true)
            {
                TryLineNumber(card, "Recharge Delay", out delay);
                TryLineNumber(card, "Recharge Rate", out rate);
                basis = "Rated on shield capacity against the best legal build for this type and grade; recharge delay breaks ties.";
                return new Score
                {
                    Primary = capacity,
                    Tiebreak = -delay * 1000.0 + rate,
                };
            }

            if (TryLineNumber(card, "Damage", out grenadeDamage) == true)
            {
                basis = "Rated on grenade damage against the best legal build for this type and grade.";
                return new Score { Primary = grenadeDamage };
            }

            // Command decks: total bonuses, skill points x10.
            var total = 0.0;
            var sawBonus = false;
            foreach (var line in card)
            {
                double value;
                if (line.Label == "Skill boost" &&
                    TryLeadingNumber(line.Value, out value) == true)
                {
                    total += value * 10.0;
                    sawBonus = true;
                }
                else if (line.Value != null && line.Value.Contains("%") == true &&
                    TryLeadingNumber(line.Value, out value) == true)
                {
                    total += value;
                    sawBonus = true;
                }
            }

            if (sawBonus == false || total <= 0)
            {
                return null;
            }

            basis = "Rated on total bonuses (skill points count x10) against the best legal build for this type and grade.";
            return new Score { Primary = total };
        }

        private static bool TryWeaponNumbers(
            List<Bl1StatLine> card,
            out double damage, out double projectiles,
            out double fireRate, out double magazine, out double reload)
        {
            damage = projectiles = fireRate = magazine = reload = 0;
            projectiles = 1;
            var sawDamage = false;
            var sawFireRate = false;
            foreach (var line in card)
            {
                double value;
                if (line.Label == "Damage")
                {
                    if (TryLeadingNumber(line.Value, out value) == false)
                    {
                        return false;
                    }
                    damage = value;
                    sawDamage = true;
                    var x = line.Value.IndexOf(" x", StringComparison.Ordinal);
                    if (x >= 0)
                    {
                        double proj;
                        if (TryLeadingNumber(line.Value.Substring(x + 2), out proj) == true && proj > 0)
                        {
                            projectiles = proj;
                        }
                    }
                }
                else if (line.Label == "Fire Rate" && TryLeadingNumber(line.Value, out value) == true)
                {
                    fireRate = value;
                    sawFireRate = true;
                }
                else if (line.Label == "Magazine" && TryLeadingNumber(line.Value, out value) == true)
                {
                    magazine = value;
                }
                else if (line.Label == "Reload" && TryLeadingNumber(line.Value, out value) == true)
                {
                    reload = value;
                }
            }

            return sawDamage == true && sawFireRate == true && damage > 0 && fireRate > 0;
        }

        private static bool TryLineNumber(List<Bl1StatLine> card, string label, out double value)
        {
            value = 0;
            foreach (var line in card)
            {
                if (line.Label == label)
                {
                    return TryLeadingNumber(line.Value, out value);
                }
            }
            return false;
        }

        // Card values are display text ("1,234", "12.5", "+35%",
        // "1.2s"); the score reads the leading number back.
        private static bool TryLeadingNumber(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text) == true)
            {
                return false;
            }

            var end = 0;
            while (end < text.Length &&
                (char.IsDigit(text[end]) == true || text[end] == '.' ||
                 text[end] == ',' || text[end] == '+' || text[end] == '-'))
            {
                end++;
            }

            if (end == 0)
            {
                return false;
            }

            var cleaned = text.Substring(0, end).Replace(",", string.Empty);
            return double.TryParse(
                cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }
}
