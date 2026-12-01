// Added 2026-12-01: gear stat engine for the weapon/item browser
// (TJ Ritz's fork of Gibbed's Borderlands 2 Save Editor, zlib
// license, see LICENSE.txt). Loads the segregated GearStats.json
// embedded in the GameInfo assembly (numbers derived from
// bl2.parts by tools/generate_gear_stats.py; see
// docs/gear-stat-data.md) and computes live weapon/shield/grenade
// stat cards with the math in docs/weapon-stat-math.md:
//   beta = 1.13 ^ (level + OP); only damage and elemental damage
//   scale with level. Per attribute:
//   Final = [(Base + PreAdd) * (1 + ScaleSum)] + PostAdd, with
//   Grade bonuses converted first via Bonus = Base + PerGrade*Grades
//   and applied as scale fractions. Post-init effects apply in a
//   second pass on the computed value. Zoom-only effects are kept
//   out of the hip-fire card and reported separately. Missing data
//   is reported, never invented.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Gibbed.Borderlands2.FileFormats.Items;
using Gibbed.Borderlands2.GameInfo;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal sealed class GearEffect
    {
        public string Attribute;
        public string Slot;
        public string Type;
        public double Value;
        public bool LevelScaled;
        public string RestrictManu;
        public bool RestrictZoom;
        public bool PostInit;
    }

    internal sealed class GearBaseValue
    {
        public string Attribute;
        public double Value;
        public bool LevelScaled;
    }

    internal sealed class GearGrade
    {
        public string Slot;
        public string Attribute;
        public double Base;
        public double PerGrade;
        public string Type;
        public bool LevelScaled;
        public double? ShieldLevelOffset;
        public string Constraint;
    }

    internal sealed class GearDefinition
    {
        public string Name;
        public string Kind;
        public List<GearBaseValue> Base = new List<GearBaseValue>();
        public List<GearGrade> Grades = new List<GearGrade>();
        public List<GearEffect> Bonuses = new List<GearEffect>();
    }

    internal sealed class GearPart
    {
        public string Name;
        public string Slot;
        public List<GearEffect> Effects = new List<GearEffect>();
    }

    internal static class GearStatsData
    {
        private static bool _Loaded;
        private static string _LoadError;

        public static readonly Dictionary<string, GearDefinition> WeaponDefinitions =
            new Dictionary<string, GearDefinition>(StringComparer.Ordinal);
        public static readonly Dictionary<string, GearPart> WeaponParts =
            new Dictionary<string, GearPart>(StringComparer.Ordinal);
        public static readonly Dictionary<string, GearDefinition> ItemDefinitions =
            new Dictionary<string, GearDefinition>(StringComparer.Ordinal);
        public static readonly Dictionary<string, GearPart> ItemParts =
            new Dictionary<string, GearPart>(StringComparer.Ordinal);

        public static string LoadError
        {
            get { EnsureLoaded(); return _LoadError; }
        }

        public static void EnsureLoaded()
        {
            if (_Loaded == true)
            {
                return;
            }

            _Loaded = true;
            try
            {
                var assembly = Assembly.GetAssembly(typeof(InfoManager));
                using (var stream = assembly.GetManifestResourceStream(
                    "Gibbed.Borderlands2.GameInfo.Resources.GearStats.json"))
                {
                    if (stream == null)
                    {
                        _LoadError = "GearStats.json is missing from the build.";
                        return;
                    }

                    string text;
                    using (var reader = new StreamReader(stream))
                    {
                        text = reader.ReadToEnd();
                    }

                    var root = JsonParser.Parse(text) as JsonObject;
                    if (root == null)
                    {
                        _LoadError = "GearStats.json did not parse.";
                        return;
                    }

                    LoadDefinitions(root, "weaponDefinitions", WeaponDefinitions);
                    LoadParts(root, "weaponParts", WeaponParts);
                    LoadDefinitions(root, "itemDefinitions", ItemDefinitions);
                    LoadParts(root, "itemParts", ItemParts);
                }
            }
            catch (Exception ex)
            {
                _LoadError = "GearStats.json failed to load: " + ex.Message;
            }
        }

        private static void LoadDefinitions(
            JsonObject root, string key, Dictionary<string, GearDefinition> target)
        {
            JsonValue value;
            if (root.TryGetValue(key, out value) == false)
            {
                return;
            }

            var obj = value as JsonObject;
            if (obj == null)
            {
                return;
            }

            foreach (var member in obj.Members)
            {
                var defObj = member.Value as JsonObject;
                if (defObj == null)
                {
                    continue;
                }

                var definition = new GearDefinition()
                {
                    Name = GetString(defObj, "name"),
                    Kind = GetString(defObj, "kind"),
                };

                JsonValue baseValue;
                if (defObj.TryGetValue("base", out baseValue) == true)
                {
                    var array = baseValue as JsonArray;
                    if (array != null)
                    {
                        foreach (var item in array.Items)
                        {
                            var itemObj = item as JsonObject;
                            if (itemObj == null)
                            {
                                continue;
                            }

                            definition.Base.Add(new GearBaseValue()
                            {
                                Attribute = GetString(itemObj, "attribute"),
                                Value = GetNumber(itemObj, "value"),
                                LevelScaled = GetBool(itemObj, "levelScaled"),
                            });
                        }
                    }
                }

                JsonValue gradesValue;
                if (defObj.TryGetValue("grades", out gradesValue) == true)
                {
                    var array = gradesValue as JsonArray;
                    if (array != null)
                    {
                        foreach (var item in array.Items)
                        {
                            var itemObj = item as JsonObject;
                            if (itemObj == null)
                            {
                                continue;
                            }

                            var grade = new GearGrade()
                            {
                                Slot = GetString(itemObj, "slot"),
                                Attribute = GetString(itemObj, "attribute"),
                                Base = GetNumber(itemObj, "base"),
                                PerGrade = GetNumber(itemObj, "perGrade"),
                                Type = GetString(itemObj, "type") ?? "scale",
                                LevelScaled = GetBool(itemObj, "levelScaled"),
                                Constraint = GetString(itemObj, "constraint"),
                            };

                            JsonValue offsetValue;
                            if (itemObj.TryGetValue("shieldLevelOffset", out offsetValue) == true &&
                                offsetValue is JsonNumber)
                            {
                                grade.ShieldLevelOffset = ((JsonNumber)offsetValue).Value;
                            }

                            definition.Grades.Add(grade);
                        }
                    }
                }

                definition.Bonuses = LoadEffects(defObj, "bonuses");
                target[member.Key] = definition;
            }
        }

        private static void LoadParts(
            JsonObject root, string key, Dictionary<string, GearPart> target)
        {
            JsonValue value;
            if (root.TryGetValue(key, out value) == false)
            {
                return;
            }

            var obj = value as JsonObject;
            if (obj == null)
            {
                return;
            }

            foreach (var member in obj.Members)
            {
                var partObj = member.Value as JsonObject;
                if (partObj == null)
                {
                    continue;
                }

                target[member.Key] = new GearPart()
                {
                    Name = GetString(partObj, "name"),
                    Slot = GetString(partObj, "slot"),
                    Effects = LoadEffects(partObj, "effects"),
                };
            }
        }

        private static List<GearEffect> LoadEffects(JsonObject parent, string key)
        {
            var effects = new List<GearEffect>();
            JsonValue value;
            if (parent.TryGetValue(key, out value) == false)
            {
                return effects;
            }

            var array = value as JsonArray;
            if (array == null)
            {
                return effects;
            }

            foreach (var item in array.Items)
            {
                var itemObj = item as JsonObject;
                if (itemObj == null)
                {
                    continue;
                }

                effects.Add(new GearEffect()
                {
                    Attribute = GetString(itemObj, "attribute"),
                    Slot = GetString(itemObj, "slot"),
                    Type = GetString(itemObj, "type"),
                    Value = GetNumber(itemObj, "value"),
                    LevelScaled = GetBool(itemObj, "levelScaled"),
                    RestrictManu = GetString(itemObj, "restrictManu"),
                    RestrictZoom = GetBool(itemObj, "restrictZoom"),
                    PostInit = GetBool(itemObj, "postInit"),
                });
            }

            return effects;
        }

        private static string GetString(JsonObject obj, string key)
        {
            JsonValue value;
            if (obj.TryGetValue(key, out value) == false)
            {
                return null;
            }

            var str = value as JsonString;
            return str == null ? null : str.Value;
        }

        private static double GetNumber(JsonObject obj, string key)
        {
            JsonValue value;
            if (obj.TryGetValue(key, out value) == false)
            {
                return 0;
            }

            var num = value as JsonNumber;
            return num == null ? 0 : num.Value;
        }

        private static bool GetBool(JsonObject obj, string key)
        {
            JsonValue value;
            if (obj.TryGetValue(key, out value) == false)
            {
                return false;
            }

            var boolean = value as JsonBool;
            return boolean != null && boolean.Value;
        }
    }

    internal sealed class GearStatLine
    {
        public string Label;
        public string Value;
        public string Detail;
    }

    internal sealed class GearStatResult
    {
        public bool HasData;
        public string Message;
        public List<GearStatLine> Lines = new List<GearStatLine>();
        public List<string> PartEffects = new List<string>();
        public List<string> MissingData = new List<string>();

        // Weapon card numbers (also used by the god-roll score).
        public double Damage;
        public double Projectiles = 1;
        public double Accuracy;
        public double FireRate;
        public double Reload;
        public double Magazine;
        public double CritMultiplier = 2;
        public double ElementalDamage;
        public double ElementalChance;
        public bool HasElement;
        public double SustainedDps;
        public double Score;
    }

    internal static class GearStatEngine
    {
        public const string AttrDamage = "D_Attributes.Weapon.WeaponDamage";
        public const string AttrStatusDamage = "D_Attributes.Weapon.WeaponStatusEffectDamage";
        public const string AttrSpread = "D_Attributes.Weapon.WeaponSpread";
        public const string AttrFireInterval = "D_Attributes.Weapon.WeaponFireInterval";
        public const string AttrReload = "D_Attributes.Weapon.WeaponReloadSpeed";
        public const string AttrMag = "D_Attributes.Weapon.WeaponClipSize";
        public const string AttrProjectiles = "D_Attributes.Weapon.WeaponProjectilesPerShot";
        public const string AttrShotCost = "D_Attributes.Weapon.WeaponShotCost";
        public const string AttrBaseChance = "D_Attributes.Weapon.WeaponBaseStatusEffectChanceModifier";
        public const string AttrChanceMod = "D_Attributes.Weapon.WeaponStatusEffectChanceModifier";
        public const string AttrCrit = "D_Attributes.GameplayAttributes.PlayerCriticalHitBonus";

        public static double Beta(int level, int overpower)
        {
            return Math.Pow(1.13, level + overpower);
        }

        private sealed class Accumulator
        {
            public double Base;
            public double PreAdd;
            public double PositiveScale;
            public double NegativeScale;
            public double PostAdd;
            public double PostInitPositiveScale;
            public double PostInitNegativeScale;
            public double PostInitAdd;

            public void AddScale(double value, bool postInit)
            {
                if (postInit == true)
                {
                    if (value >= 0)
                    {
                        this.PostInitPositiveScale += value;
                    }
                    else
                    {
                        this.PostInitNegativeScale += value;
                    }
                }
                else if (value >= 0)
                {
                    this.PositiveScale += value;
                }
                else
                {
                    this.NegativeScale += value;
                }
            }

            // Final = [(Base + PreAdd) * (1 + PositiveScale) /
            // (1 - NegativeScale)] + PostAdd, NegativeScale being the
            // signed (negative) sum — so a -0.2 element scale divides
            // damage by 1.2, per the verified math.
            public double Final()
            {
                var value = (this.Base + this.PreAdd) *
                            (1 + this.PositiveScale) / (1 - this.NegativeScale) +
                            this.PostAdd;
                value = value * (1 + this.PostInitPositiveScale) /
                        (1 - this.PostInitNegativeScale) + this.PostInitAdd;
                return value;
            }
        }

        private static Dictionary<string, Accumulator> ComputeAttributes(
            GearDefinition definition,
            IEnumerable<GearEffect> effects,
            string manufacturerName,
            double beta,
            int effectiveLevel,
            string constraintContext,
            List<string> zoomNotes)
        {
            var attributes = new Dictionary<string, Accumulator>(StringComparer.Ordinal);
            var grades = new Dictionary<string, double>(StringComparer.Ordinal);

            Func<string, Accumulator> get = attribute =>
            {
                Accumulator acc;
                if (attributes.TryGetValue(attribute, out acc) == false)
                {
                    acc = new Accumulator();
                    attributes.Add(attribute, acc);
                }

                return acc;
            };

            foreach (var baseValue in definition.Base)
            {
                if (string.IsNullOrEmpty(baseValue.Attribute) == true)
                {
                    continue;
                }

                get(baseValue.Attribute).Base +=
                    baseValue.LevelScaled == true ? baseValue.Value * beta : baseValue.Value;
            }

            var applicable = new List<GearEffect>();
            foreach (var effect in effects)
            {
                if (string.IsNullOrEmpty(effect.RestrictManu) == false &&
                    string.Equals(effect.RestrictManu, manufacturerName, StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                if (effect.RestrictZoom == true)
                {
                    if (zoomNotes != null)
                    {
                        zoomNotes.Add(DescribeEffect(effect, true));
                    }

                    continue;
                }

                applicable.Add(effect);
            }

            foreach (var effect in applicable)
            {
                if (effect.Type == "grade")
                {
                    if (string.IsNullOrEmpty(effect.Slot) == false)
                    {
                        double current;
                        grades.TryGetValue(effect.Slot, out current);
                        grades[effect.Slot] = current + effect.Value;
                    }

                    continue;
                }

                if (string.IsNullOrEmpty(effect.Attribute) == true)
                {
                    continue;
                }

                var value = effect.LevelScaled == true ? effect.Value * beta : effect.Value;
                var acc = get(effect.Attribute);
                if (effect.PostInit == true)
                {
                    if (effect.Type == "scale")
                    {
                        acc.AddScale(value, true);
                    }
                    else
                    {
                        acc.PostInitAdd += value;
                    }

                    continue;
                }

                switch (effect.Type)
                {
                    case "pre-add":
                        acc.PreAdd += value;
                        break;
                    case "scale":
                        acc.AddScale(value, false);
                        break;
                    case "post-add":
                        acc.PostAdd += value;
                        break;
                }
            }

            foreach (var grade in definition.Grades)
            {
                if (string.IsNullOrEmpty(grade.Slot) == true ||
                    string.IsNullOrEmpty(grade.Attribute) == true)
                {
                    continue;
                }

                double count;
                var hasGrades = grades.TryGetValue(grade.Slot, out count);
                if (hasGrades == false && grade.Base == 0)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(grade.Constraint) == false &&
                    ConstraintMatches(grade.Constraint, constraintContext) == false)
                {
                    continue;
                }

                // Bonus = Base + PerGrade * Grades. A nonzero Base
                // applies even at 0 grades (shield immunities ride on
                // this). Item conversions may be pre-add/post-add and
                // may scale with beta or shield level.
                var bonus = grade.Base + grade.PerGrade * count;
                if (grade.LevelScaled == true)
                {
                    bonus *= beta;
                }

                if (grade.ShieldLevelOffset.HasValue == true)
                {
                    bonus *= effectiveLevel + grade.ShieldLevelOffset.Value;
                }

                var acc = get(grade.Attribute);
                switch (grade.Type)
                {
                    case "pre-add":
                        acc.PreAdd += bonus;
                        break;
                    case "post-add":
                        acc.PostAdd += bonus;
                        break;
                    default:
                        acc.AddScale(bonus, false);
                        break;
                }
            }

            return attributes;
        }

        private static bool ConstraintMatches(string constraint, string context)
        {
            if (string.IsNullOrEmpty(context) == true)
            {
                return false;
            }

            if (context.IndexOf(constraint, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            // The data says Fire and Incendiary for the same element.
            if (string.Equals(constraint, "Fire", StringComparison.OrdinalIgnoreCase) == true &&
                context.IndexOf("Incendiary", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (string.Equals(constraint, "Incendiary", StringComparison.OrdinalIgnoreCase) == true &&
                context.IndexOf("Fire", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return false;
        }

        private static double Attr(
            Dictionary<string, Accumulator> attributes, string attribute, double fallback)
        {
            Accumulator acc;
            return attributes.TryGetValue(attribute, out acc) == true ? acc.Final() : fallback;
        }

        public static GearStatResult ComputeWeapon(BaseWeapon weapon, int level, int overpower)
        {
            var result = new GearStatResult();
            GearStatsData.EnsureLoaded();
            if (GearStatsData.LoadError != null)
            {
                result.Message = GearStatsData.LoadError;
                return result;
            }

            GearDefinition definition;
            if (weapon == null ||
                GearStatsData.WeaponDefinitions.TryGetValue(weapon.WeaponType, out definition) == false)
            {
                result.Message = "No stat data for this weapon type yet.";
                return result;
            }

            var beta = Beta(level, overpower);
            var manufacturerName = LastSegment(weapon.Manufacturer);
            var effects = new List<GearEffect>(definition.Bonuses);
            var zoomNotes = new List<string>();

            var slots = new[]
            {
                Tuple.Create("Body", weapon.BodyPart),
                Tuple.Create("Grip", weapon.GripPart),
                Tuple.Create("Barrel", weapon.BarrelPart),
                Tuple.Create("Sight", weapon.SightPart),
                Tuple.Create("Stock", weapon.StockPart),
                Tuple.Create("Elemental", weapon.ElementalPart),
                Tuple.Create("Accessory #1", weapon.Accessory1Part),
                Tuple.Create("Accessory #2", weapon.Accessory2Part),
                Tuple.Create("Material", weapon.MaterialPart),
            };

            foreach (var slot in slots)
            {
                var path = slot.Item2;
                if (string.IsNullOrEmpty(path) == true || path == "None")
                {
                    continue;
                }

                GearPart part;
                if (GearStatsData.WeaponParts.TryGetValue(path, out part) == false)
                {
                    result.MissingData.Add(slot.Item1 + ": " + HybridViewModel.FriendlyPartName(path));
                    continue;
                }

                effects.AddRange(part.Effects);
                result.PartEffects.Add(DescribePart(slot.Item1, part));
            }

            var attributes = ComputeAttributes(
                definition, effects, manufacturerName, beta, level + overpower,
                weapon.ElementalPart, zoomNotes);

            result.HasData = true;
            result.Damage = Attr(attributes, AttrDamage, 0);
            result.Projectiles = Math.Max(1, Math.Floor(Attr(attributes, AttrProjectiles, 1)));
            var spread = Attr(attributes, AttrSpread, 0);
            result.Accuracy = Math.Max(0, Math.Min(100, 100 * (1 - spread / 12.0)));
            var fireInterval = Attr(attributes, AttrFireInterval, 0);
            result.FireRate = fireInterval > 0 ? 1 / fireInterval : 0;
            result.Reload = Attr(attributes, AttrReload, 0);
            result.Magazine = Math.Max(1, Math.Round(Attr(attributes, AttrMag, 1)));
            var shotCost = Math.Max(1, Math.Round(Attr(attributes, AttrShotCost, 1)));

            // Crit: (2 + pre-adds) * (1 + scales), from the crit bonus
            // attribute's own accumulator parts.
            Accumulator critAcc;
            if (attributes.TryGetValue(AttrCrit, out critAcc) == true)
            {
                result.CritMultiplier =
                    (2 + critAcc.PreAdd) * (1 + critAcc.PositiveScale) /
                    (1 - critAcc.NegativeScale) + critAcc.PostAdd;
            }

            result.HasElement =
                string.IsNullOrEmpty(weapon.ElementalPart) == false && weapon.ElementalPart != "None" &&
                weapon.ElementalPart.IndexOf("Elemental_None", StringComparison.OrdinalIgnoreCase) < 0;
            if (result.HasElement == true)
            {
                result.ElementalDamage = Attr(attributes, AttrStatusDamage, 0);
                var baseChance = Attr(attributes, AttrBaseChance, 0);
                Accumulator chanceAcc;
                var chanceMod = 1.0;
                if (attributes.TryGetValue(AttrChanceMod, out chanceAcc) == true)
                {
                    chanceMod = (1 + chanceAcc.PreAdd) * (1 + chanceAcc.PositiveScale) /
                                (1 - chanceAcc.NegativeScale) + chanceAcc.PostAdd;
                }

                result.ElementalChance = baseChance * chanceMod;
            }

            var shotsPerMag = Math.Max(1, Math.Floor(result.Magazine / shotCost));
            var cycle = result.FireRate > 0
                ? shotsPerMag / result.FireRate + result.Reload
                : 0;
            result.SustainedDps = cycle > 0
                ? result.Damage * result.Projectiles * shotsPerMag / cycle
                : 0;

            // God-roll score: sustained DPS, crit-weighted, accuracy-
            // weighted, plus an elemental DoT approximation. The
            // weights are documented in docs/gear-stat-data.md and
            // are TJ-tunable constants, not game facts.
            var critFactor = 1 + 0.2 * Math.Max(0, result.CritMultiplier - 2);
            var accuracyFactor = 0.7 + 0.3 * (result.Accuracy / 100.0);
            var elementalDps = result.HasElement == true
                ? result.ElementalDamage * result.ElementalChance * result.FireRate * 0.35
                : 0;
            result.Score = result.SustainedDps * critFactor * accuracyFactor + elementalDps;

            var damageText = FormatNumber(result.Damage);
            if (result.Projectiles > 1)
            {
                damageText += " × " + result.Projectiles.ToString(CultureInfo.InvariantCulture);
            }

            result.Lines.Add(new GearStatLine()
            {
                Label = "Damage",
                Value = damageText,
                Detail = "Level " + level + (overpower > 0 ? " OP" + overpower : string.Empty),
            });
            result.Lines.Add(new GearStatLine()
            {
                Label = "Accuracy",
                Value = result.Accuracy.ToString("0.0", CultureInfo.InvariantCulture) + "%",
                Detail = "Hip-fire; sights help while zoomed",
            });
            result.Lines.Add(new GearStatLine()
            {
                Label = "Fire Rate",
                Value = result.FireRate.ToString("0.00", CultureInfo.InvariantCulture) + "/s",
            });
            result.Lines.Add(new GearStatLine()
            {
                Label = "Reload Speed",
                Value = result.Reload.ToString("0.0", CultureInfo.InvariantCulture) + "s",
            });
            result.Lines.Add(new GearStatLine()
            {
                Label = "Magazine Size",
                Value = result.Magazine.ToString(CultureInfo.InvariantCulture),
                Detail = shotCost > 1 ? shotCost + " ammo per shot" : null,
            });
            result.Lines.Add(new GearStatLine()
            {
                Label = "Crit Damage",
                Value = "×" + result.CritMultiplier.ToString("0.00", CultureInfo.InvariantCulture),
            });
            if (result.HasElement == true)
            {
                result.Lines.Add(new GearStatLine()
                {
                    Label = "Elemental Damage",
                    Value = FormatNumber(result.ElementalDamage) + "/s",
                });
                result.Lines.Add(new GearStatLine()
                {
                    Label = "Elemental Chance",
                    Value = (result.ElementalChance * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%",
                });
            }

            result.Lines.Add(new GearStatLine()
            {
                Label = "Sustained DPS",
                Value = FormatNumber(result.SustainedDps),
                Detail = "Damage over a full magazine + reload",
            });

            foreach (var note in zoomNotes.Distinct())
            {
                result.PartEffects.Add(note);
            }

            if (result.MissingData.Count > 0)
            {
                result.Message = "Some parts have no stat data yet, so these numbers may be off: " +
                                 string.Join(", ", result.MissingData.ToArray()) + ".";
            }

            return result;
        }

        public static GearStatResult ComputeItem(BaseItem item, int level, int overpower)
        {
            var result = new GearStatResult();
            GearStatsData.EnsureLoaded();
            if (GearStatsData.LoadError != null)
            {
                result.Message = GearStatsData.LoadError;
                return result;
            }

            GearDefinition definition;
            if (item == null ||
                GearStatsData.ItemDefinitions.TryGetValue(item.Item, out definition) == false)
            {
                result.Message = "Stat cards cover shields and grenade mods so far. " +
                                 "Class mods and relics don't have stat data yet.";
                return result;
            }

            var beta = Beta(level, overpower);
            var manufacturerName = LastSegment(item.Manufacturer);
            var effects = new List<GearEffect>(definition.Bonuses);

            var slots = new[]
            {
                Tuple.Create("Alpha", item.AlphaPart),
                Tuple.Create("Beta", item.BetaPart),
                Tuple.Create("Gamma", item.GammaPart),
                Tuple.Create("Delta", item.DeltaPart),
                Tuple.Create("Epsilon", item.EpsilonPart),
                Tuple.Create("Zeta", item.ZetaPart),
                Tuple.Create("Eta", item.EtaPart),
                Tuple.Create("Theta", item.ThetaPart),
                Tuple.Create("Material", item.MaterialPart),
            };

            foreach (var slot in slots)
            {
                var path = slot.Item2;
                if (string.IsNullOrEmpty(path) == true || path == "None")
                {
                    continue;
                }

                GearPart part;
                if (GearStatsData.ItemParts.TryGetValue(path, out part) == false)
                {
                    result.MissingData.Add(slot.Item1 + ": " + HybridViewModel.FriendlyPartName(path));
                    continue;
                }

                effects.AddRange(part.Effects);
                result.PartEffects.Add(DescribePart(slot.Item1, part));
            }

            var attributes = ComputeAttributes(
                definition, effects, manufacturerName, beta, level + overpower,
                item.DeltaPart, null);
            result.HasData = true;

            if (definition.Kind == "Shield")
            {
                result.Lines.Add(new GearStatLine()
                {
                    Label = "Capacity",
                    Value = FormatNumber(Attr(attributes,
                        "D_Attributes.ShieldResourcePool.ShieldMaxValue", 0)),
                });
                result.Lines.Add(new GearStatLine()
                {
                    Label = "Recharge Delay",
                    Value = Attr(attributes,
                        "D_Attributes.ShieldResourcePool.ShieldOnIdleRegenerationDelay", 0)
                        .ToString("0.00", CultureInfo.InvariantCulture) + "s",
                });
                result.Lines.Add(new GearStatLine()
                {
                    Label = "Recharge Rate",
                    Value = FormatNumber(Attr(attributes,
                        "D_Attributes.ShieldResourcePool.ShieldOnIdleRegenerationRate", 0)) + "/s",
                });
            }
            else if (definition.Kind == "GrenadeMod")
            {
                result.Lines.Add(new GearStatLine()
                {
                    Label = "Grenade Damage",
                    Value = FormatNumber(Attr(attributes,
                        "D_Attributes.GrenadeMod.GrenadeDamage", 0)),
                });
                result.Lines.Add(new GearStatLine()
                {
                    Label = "Blast Radius",
                    Value = FormatNumber(Attr(attributes,
                        "D_Attributes.GrenadeMod.BlastRadius", 0)),
                });
                var fuse = Attr(attributes, "D_Attributes.GrenadeMod.FuseTime", 0);
                if (fuse > 0)
                {
                    result.Lines.Add(new GearStatLine()
                    {
                        Label = "Fuse Time",
                        Value = fuse.ToString("0.0", CultureInfo.InvariantCulture) + "s",
                    });
                }

                var children = Attr(attributes, "D_Attributes.GrenadeMod.ChildCount", 0);
                if (children > 0)
                {
                    result.Lines.Add(new GearStatLine()
                    {
                        Label = "Child Grenades",
                        Value = Math.Round(children).ToString(CultureInfo.InvariantCulture),
                    });
                }
            }

            // Special attributes (amp/nova/roid/spike/absorb/etc.) —
            // show any the definition actually drives.
            foreach (var kv in attributes.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                var label = SpecialLabel(kv.Key);
                if (label == null)
                {
                    continue;
                }

                var value = kv.Value.Final();
                if (Math.Abs(value) < 0.0001)
                {
                    continue;
                }

                result.Lines.Add(new GearStatLine()
                {
                    Label = label,
                    Value = FormatSpecialValue(kv.Key, value),
                });
            }

            if (result.MissingData.Count > 0)
            {
                result.Message = "Some parts have no stat data yet, so these numbers may be off: " +
                                 string.Join(", ", result.MissingData.ToArray()) + ".";
            }

            return result;
        }

        private static string SpecialLabel(string attribute)
        {
            if (attribute.IndexOf("AmpDamage", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Amp Damage";
            }

            if (attribute.IndexOf("AmpDrain", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Amp Drain";
            }

            if (attribute.IndexOf("NovaDamage", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Nova Damage";
            }

            if (attribute.IndexOf("NovaRadius", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Nova Radius";
            }

            if (attribute.IndexOf("Roid", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Roid Damage";
            }

            if (attribute.IndexOf("Spike", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Spike Damage";
            }

            if (attribute.IndexOf("AbsorbChance", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Absorb Chance";
            }

            if (attribute.IndexOf("BoosterChance", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Booster Chance";
            }

            if (attribute.IndexOf("MaxHealth", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Max Health";
            }

            if (attribute.IndexOf("StatusEffectDamage", StringComparison.OrdinalIgnoreCase) >= 0 &&
                attribute.IndexOf("Grenade", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Elemental Damage";
            }

            return null;
        }

        private static string FormatSpecialValue(string attribute, double value)
        {
            if (attribute.IndexOf("Chance", StringComparison.OrdinalIgnoreCase) >= 0 &&
                value <= 1.5)
            {
                return (value * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
            }

            return FormatNumber(value);
        }

        public static string FormatNumber(double value)
        {
            if (double.IsNaN(value) == true || double.IsInfinity(value) == true)
            {
                return "—";
            }

            if (Math.Abs(value) >= 1000)
            {
                return Math.Round(value).ToString("#,##0", CultureInfo.InvariantCulture);
            }

            if (Math.Abs(value) >= 100)
            {
                return value.ToString("0", CultureInfo.InvariantCulture);
            }

            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string DescribePart(string slotLabel, GearPart part)
        {
            var name = string.IsNullOrEmpty(part.Name) == false ? part.Name : slotLabel;
            if (part.Effects.Count == 0)
            {
                return slotLabel + " — " + name + ": no stat changes.";
            }

            var descriptions = part.Effects
                .Select(e => DescribeEffect(e, false))
                .Where(s => string.IsNullOrEmpty(s) == false)
                .ToList();
            return slotLabel + " — " + name + ": " + string.Join("; ", descriptions.ToArray()) + ".";
        }

        public static string DescribeEffect(GearEffect effect, bool zoomContext)
        {
            var target = FriendlyAttribute(effect.Attribute, effect.Slot);
            if (target == null)
            {
                return null;
            }

            string text;
            switch (effect.Type)
            {
                case "grade":
                    text = target + " " + Signed(effect.Value) + " grades";
                    break;
                case "scale":
                    text = target + " " + Percent(effect.Value);
                    break;
                case "pre-add":
                case "post-add":
                    text = target + " " + Signed(effect.Value);
                    break;
                default:
                    return null;
            }

            if (effect.RestrictZoom == true || zoomContext == true)
            {
                text += " (while zoomed)";
            }

            if (string.IsNullOrEmpty(effect.RestrictManu) == false)
            {
                text += " (on " + effect.RestrictManu + ")";
            }

            return text;
        }

        private static string Signed(double value)
        {
            var text = Math.Abs(value) >= 100
                ? Math.Round(value).ToString(CultureInfo.InvariantCulture)
                : value.ToString("0.##", CultureInfo.InvariantCulture);
            return value > 0 ? "+" + text : text;
        }

        private static string Percent(double fraction)
        {
            var percent = fraction * 100;
            var text = percent.ToString("0.#", CultureInfo.InvariantCulture);
            return percent > 0 ? "+" + text + "%" : text + "%";
        }

        private static string FriendlyAttribute(string attribute, string slot)
        {
            var key = string.IsNullOrEmpty(attribute) == false ? attribute : slot;
            if (string.IsNullOrEmpty(key) == true)
            {
                return null;
            }

            var last = LastSegment(key);
            switch (last)
            {
                case "WeaponDamage":
                    return "Damage";
                case "WeaponStatusEffectDamage":
                    return "Elemental damage";
                case "WeaponSpread":
                    return "Spread";
                case "WeaponFireInterval":
                case "WeaponFireRate":
                    return "Fire rate";
                case "WeaponReloadSpeed":
                    return "Reload time";
                case "WeaponClipSize":
                case "WeaponMagSize":
                    return "Magazine size";
                case "WeaponProjectilesPerShot":
                    return "Projectiles";
                case "WeaponShotCost":
                    return "Ammo per shot";
                case "WeaponPerShotAccuracyImpulse":
                case "WeaponAccuracyImpulse":
                    return "Accuracy impulse";
                case "AccuracyMinValue":
                case "AccuracyMin":
                    return "Min accuracy";
                case "AccuracyMaxValue":
                case "AccuracyMax":
                    return "Max accuracy";
                case "AccuracyOnIdleRegenerationRate":
                case "AccuracyRegen":
                    return "Accuracy regen";
                case "WeaponZoomEndFOV":
                case "WeaponZoomFOV":
                    return "Zoom";
                case "WeaponBaseStatusEffectChanceModifier":
                case "WeaponStatusEffectChanceModifier":
                    return "Elemental chance";
                case "PlayerCriticalHitBonus":
                    return "Crit damage";
                case "WeaponProjectileSpeedMultiplier":
                    return "Projectile speed";
                case "InstigatedMeleeDamageModifier":
                    return "Melee damage";
                case "ShieldMaxValue":
                case "Capacity":
                    return "Capacity";
                case "ShieldOnIdleRegenerationDelay":
                case "RechargeDelay":
                    return "Recharge delay";
                case "ShieldOnIdleRegenerationRate":
                case "RechargeRate":
                    return "Recharge rate";
                case "GrenadeDamage":
                    return "Grenade damage";
                case "BlastRadius":
                    return "Blast radius";
                case "FuseTime":
                    return "Fuse time";
                case "ChildCount":
                    return "Child grenades";
                default:
                    return null;
            }
        }

        private static string LastSegment(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return path;
            }

            var index = path.LastIndexOf('.');
            return index < 0 ? path : path.Substring(index + 1);
        }
    }
}
