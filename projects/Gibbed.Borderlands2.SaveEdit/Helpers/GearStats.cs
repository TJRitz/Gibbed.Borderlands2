// Added 2026-12-01: gear stat engine for the weapon/item browser
// (TJ Ritz's fork of Gibbed's Borderlands 2 Save Editor, zlib
// license, see LICENSE.txt). Loads the segregated GearStats.json
// embedded in the GameInfo assembly (numbers derived from
// bl2.parts by tools/generate_gear_stats.py; see
// docs/gear-stat-data.md) and computes live weapon/shield/grenade
// stat cards with the math in docs/weapon-stat-math.md (class-mod
// and relic cards use sections 18-19: gradeCount comes from the
// item's actual parts -- relic grade is the Theta Upgrade_Grade
// index, class-mod skill boosts come from the Alpha
// specialization part; class-mod stats count OP, relics don't):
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
using Gibbed.Borderlands2.SaveEdit.Games;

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

    // ---- Class-mod / relic data (GearStats.json sections
    // classMods, classModParts, relics, relicEnableParts,
    // gradeTables, balanceConstants; math in
    // docs/weapon-stat-math.md sections 18-19). ----

    internal sealed class ClassModSkillSlot
    {
        public string Slot;
        public string Skill;
        public double DefinitionIncrease;
        public bool DefinitionActivated;
    }

    internal sealed class ClassModStat
    {
        public string Slot;
        public string Attribute;
        public string Label;
        public string Init;
        public double Scale = 1;
        public double PerGrade;

        // Per-grade initialization (game-verified 2026-12-06):
        // some stats' per-grade term is an init curve evaluated
        // at item level (Eridian Vanquisher shield recharge:
        // Medium per grade), not a flat constant. When set, the
        // per-grade value is InitValue(PerGradeInit) x
        // PerGradeScale.
        public string PerGradeInit;
        public double PerGradeScale = 1;
        public double DefinitionIncrease;
        public bool DefinitionActivated;
    }

    internal sealed class ClassModFlat
    {
        public string Slot;
        public string Attribute;
        public string Label;
        public string Kind;
        public double Scale;
        public double PerGrade;
        public double Base;
        public bool ScalesWithLevel;
        public double DefinitionIncrease;
        public bool DefinitionActivated;
    }

    internal sealed class ClassModDefinition
    {
        public string Character;
        public List<ClassModSkillSlot> SkillSlots = new List<ClassModSkillSlot>();
        public List<ClassModStat> Stats = new List<ClassModStat>();
        public List<ClassModFlat> Flats = new List<ClassModFlat>();
    }

    internal sealed class ClassModPart
    {
        public string Kind;
        public string Slot;
        public double Increase;
        // Whether this part's upgrade activates its slot
        // (bActivateSlot). Defaults to true when the data omits
        // the field: A0 stat parts activate their slot in
        // practice.
        public bool Activated = true;
        public Dictionary<string, double> Increases =
            new Dictionary<string, double>(StringComparer.Ordinal);
    }

    internal sealed class RelicEffect
    {
        public string Slot;
        public string Attribute;
        public string Label;
        public double ScaleConstant;
        public double PerGrade;
        public double BaseConstant = 1;
        public bool Flat;

        // TPS Oz-kit extensions (absent in the BL2 file): the
        // attribute resolver init that produces the value
        // (Init_ModifierBase_Linear, a stat-init curve name,
        // Init_PlayerSlamMaxDamage, or a kit-specific init) and
        // the modifier type (MT_Scale / MT_PreAdd / MT_PostAdd).
        public string Init;
        public string ModifierType;

        // Per-grade scale/init (TPS Oz kits, game-verified
        // 2026-12-06): the per-grade term can be the init curve
        // itself scaled (Astrotech shield bonus: init x
        // (0.2 + 0.01 x grade)) or a different init curve
        // (SystemsPurge Attribute1: Strong x 22 + Weak x grade).
        public double PerGradeScale = 1;
        public string PerGradeInit;
    }

    internal sealed class RelicDefinition
    {
        public List<RelicEffect> Effects = new List<RelicEffect>();
        public List<string> DefinitionActivatedSlots = new List<string>();
    }

    internal sealed class ItemGradeBand
    {
        public int MinLevel;
        public int MaxLevel;
        public double Grade;
    }

    internal sealed class GearGradeTables
    {
        public int RelicGradeMin;
        public int RelicGradeMax = 15;
        public List<ItemGradeBand> ClassModItemGrade = new List<ItemGradeBand>();
        public int? SkillPointCap;
        public string CombinationRule;
    }

    internal sealed class GearBalanceConstants
    {
        public double? UniversalBalanceScaler;
        public double? UniversalBalanceMultiplierHealthShields;
        public double? HealthRegenerationScaler;

        public bool HasHealthShieldConstants
        {
            get
            {
                return this.UniversalBalanceScaler.HasValue == true &&
                       this.UniversalBalanceMultiplierHealthShields.HasValue == true;
            }
        }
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

        public static readonly Dictionary<string, ClassModDefinition> ClassMods =
            new Dictionary<string, ClassModDefinition>(StringComparer.Ordinal);
        public static readonly Dictionary<string, ClassModPart> ClassModParts =
            new Dictionary<string, ClassModPart>(StringComparer.Ordinal);
        public static readonly Dictionary<string, RelicDefinition> Relics =
            new Dictionary<string, RelicDefinition>(StringComparer.Ordinal);
        public static readonly Dictionary<string, List<string>> RelicEnableParts =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        public static readonly GearGradeTables GradeTables = new GearGradeTables();
        public static readonly GearBalanceConstants BalanceConstants = new GearBalanceConstants();

        // Pre-Sequel tables (2026-12-05): TPS definitions carry
        // TPS-selected bonuses for paths both games share, so
        // definitions and parts live per game instead of merged
        // (the old merge let TPS rows overwrite BL2 rows for the
        // 33 shared weapon types). Lookups prefer the current
        // game's table and fall back to the other game's for
        // parts, whose shared rows are identical in the source
        // except a handful of per-game twins the current game's
        // row wins. Class mods share no paths between games and
        // stay in the merged ClassMods/ClassModParts tables.
        public static readonly Dictionary<string, GearDefinition> TpsWeaponDefinitions =
            new Dictionary<string, GearDefinition>(StringComparer.Ordinal);
        public static readonly Dictionary<string, GearPart> TpsWeaponParts =
            new Dictionary<string, GearPart>(StringComparer.Ordinal);
        public static readonly Dictionary<string, GearDefinition> TpsItemDefinitions =
            new Dictionary<string, GearDefinition>(StringComparer.Ordinal);
        public static readonly Dictionary<string, GearPart> TpsItemParts =
            new Dictionary<string, GearPart>(StringComparer.Ordinal);
        public static readonly Dictionary<string, RelicDefinition> TpsRelics =
            new Dictionary<string, RelicDefinition>(StringComparer.Ordinal);
        public static readonly Dictionary<string, List<string>> TpsRelicEnableParts =
            new Dictionary<string, List<string>>(StringComparer.Ordinal);
        public static readonly GearGradeTables TpsGradeTables = new GearGradeTables();
        public static readonly GearBalanceConstants TpsBalanceConstants = new GearBalanceConstants();

        public static bool IsTps
        {
            get { return GameModules.Current.Kind == GameKind.PreSequel; }
        }

        public static GearDefinition WeaponDefinitionFor(string weaponType)
        {
            GearDefinition definition;
            if (weaponType == null)
            {
                return null;
            }

            if (IsTps == true &&
                TpsWeaponDefinitions.TryGetValue(weaponType, out definition) == true)
            {
                return definition;
            }

            return WeaponDefinitions.TryGetValue(weaponType, out definition) == true
                ? definition
                : null;
        }

        public static GearDefinition ItemDefinitionFor(string item)
        {
            GearDefinition definition;
            if (item == null)
            {
                return null;
            }

            if (IsTps == true &&
                TpsItemDefinitions.TryGetValue(item, out definition) == true)
            {
                return definition;
            }

            return ItemDefinitions.TryGetValue(item, out definition) == true
                ? definition
                : null;
        }

        public static GearPart WeaponPartFor(string path)
        {
            GearPart part;
            if (path == null)
            {
                return null;
            }

            if (IsTps == true &&
                TpsWeaponParts.TryGetValue(path, out part) == true)
            {
                return part;
            }

            if (WeaponParts.TryGetValue(path, out part) == true)
            {
                return part;
            }

            return TpsWeaponParts.TryGetValue(path, out part) == true ? part : null;
        }

        public static GearPart ItemPartFor(string path)
        {
            GearPart part;
            if (path == null)
            {
                return null;
            }

            if (IsTps == true &&
                TpsItemParts.TryGetValue(path, out part) == true)
            {
                return part;
            }

            if (ItemParts.TryGetValue(path, out part) == true)
            {
                return part;
            }

            return TpsItemParts.TryGetValue(path, out part) == true ? part : null;
        }

        // Part lookup for descriptions: weapon parts first, then
        // item parts, current game's rows winning.
        public static GearPart AnyPartFor(string path)
        {
            return WeaponPartFor(path) ?? ItemPartFor(path);
        }

        public static Dictionary<string, GearDefinition> WeaponDefinitionsForCurrentGame
        {
            get { return IsTps == true ? TpsWeaponDefinitions : WeaponDefinitions; }
        }

        public static Dictionary<string, GearDefinition> ItemDefinitionsForCurrentGame
        {
            get { return IsTps == true ? TpsItemDefinitions : ItemDefinitions; }
        }

        public static IEnumerable<GearPart> PartsForCurrentGame
        {
            get
            {
                return IsTps == true
                    ? TpsWeaponParts.Values.Concat(TpsItemParts.Values)
                    : WeaponParts.Values.Concat(ItemParts.Values);
            }
        }

        public static GearGradeTables GradeTablesForCurrentGame
        {
            get { return IsTps == true ? TpsGradeTables : GradeTables; }
        }

        public static GearBalanceConstants BalanceConstantsForCurrentGame
        {
            get { return IsTps == true ? TpsBalanceConstants : BalanceConstants; }
        }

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
                    LoadClassMods(root);
                    LoadClassModParts(root);
                    LoadRelics(root, Relics);
                    LoadRelicEnableParts(root, RelicEnableParts);
                    LoadGradeTables(root, GradeTables);
                    LoadBalanceConstants(root, BalanceConstants);
                }

                LoadTpsDataset(assembly);
            }
            catch (Exception ex)
            {
                _LoadError = "GearStats.json failed to load: " + ex.Message;
            }
        }

        // Pre-Sequel dataset (2026-12-04, per-game tables
        // 2026-12-05): same schema. Definitions and parts load
        // into the TPS tables (shared paths carry per-game
        // bonuses, so merging would overwrite BL2 rows). Oz
        // kits ride in the TPS file's relics section and
        // compute through ComputeOzKit with the TPS grade
        // rules. TPS part paths are remembered so descriptions
        // can present Bandit as Scav.
        public static readonly HashSet<string> TpsPartPaths =
            new HashSet<string>(StringComparer.Ordinal);

        private static void LoadTpsDataset(Assembly assembly)
        {
            try
            {
                using (var stream = assembly.GetManifestResourceStream(
                    "Gibbed.Borderlands2.GameInfo.Resources.Tps.GearStats.json"))
                {
                    if (stream == null)
                    {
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
                        return;
                    }

                    LoadDefinitions(root, "weaponDefinitions", TpsWeaponDefinitions);
                    LoadDefinitions(root, "itemDefinitions", TpsItemDefinitions);
                    LoadParts(root, "weaponParts", TpsWeaponParts);
                    LoadParts(root, "itemParts", TpsItemParts);
                    LoadClassMods(root);
                    LoadClassModParts(root);
                    LoadRelics(root, TpsRelics);
                    LoadRelicEnableParts(root, TpsRelicEnableParts);
                    LoadGradeTables(root, TpsGradeTables);
                    LoadBalanceConstants(root, TpsBalanceConstants);

                    foreach (var path in TpsWeaponParts.Keys)
                    {
                        if (IsTpsPath(path) == true)
                        {
                            TpsPartPaths.Add(path);
                        }
                    }

                    foreach (var path in TpsItemParts.Keys)
                    {
                        if (IsTpsPath(path) == true)
                        {
                            TpsPartPaths.Add(path);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("TPS GearStats.json failed to load", ex);
            }
        }

        private static bool IsTpsPath(string path)
        {
            return path.StartsWith("GD_Cork", StringComparison.Ordinal) == true ||
                   path.StartsWith("Crocus", StringComparison.Ordinal) == true ||
                   path.StartsWith("Quince", StringComparison.Ordinal) == true ||
                   path.StartsWith("GD_Petunia", StringComparison.Ordinal) == true;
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
                // First dataset wins: the TPS merge never
                // overwrites a BL2 entry on a shared path.
                if (target.ContainsKey(member.Key) == false)
                {
                    target[member.Key] = definition;
                }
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

                if (target.ContainsKey(member.Key) == false)
                {
                    target[member.Key] = new GearPart()
                    {
                        Name = GetString(partObj, "name"),
                        Slot = GetString(partObj, "slot"),
                        Effects = LoadEffects(partObj, "effects"),
                    };
                }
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

        // Class-mod / relic sections are optional: an older
        // GearStats.json without them simply leaves the
        // dictionaries empty and those cards report no data.
        private static void LoadClassMods(JsonObject root)
        {
            JsonValue value;
            if (root.TryGetValue("classMods", out value) == false)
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

                var definition = new ClassModDefinition()
                {
                    Character = GetString(defObj, "character"),
                };

                JsonValue slotsValue;
                if (defObj.TryGetValue("skillSlots", out slotsValue) == true)
                {
                    var array = slotsValue as JsonArray;
                    if (array != null)
                    {
                        foreach (var item in array.Items)
                        {
                            var itemObj = item as JsonObject;
                            if (itemObj == null)
                            {
                                continue;
                            }

                            definition.SkillSlots.Add(new ClassModSkillSlot()
                            {
                                Slot = GetString(itemObj, "slot"),
                                Skill = GetString(itemObj, "skill"),
                                DefinitionIncrease = GetNumber(itemObj, "definitionIncrease"),
                                DefinitionActivated = GetBool(itemObj, "definitionActivated"),
                            });
                        }
                    }
                }

                JsonValue statsValue;
                if (defObj.TryGetValue("stats", out statsValue) == true)
                {
                    var array = statsValue as JsonArray;
                    if (array != null)
                    {
                        foreach (var item in array.Items)
                        {
                            var itemObj = item as JsonObject;
                            if (itemObj == null)
                            {
                                continue;
                            }

                            var scale = GetNullableNumber(itemObj, "scale");
                            definition.Stats.Add(new ClassModStat()
                            {
                                Slot = GetString(itemObj, "slot"),
                                Attribute = GetString(itemObj, "attribute"),
                                Label = GetString(itemObj, "label"),
                                Init = GetString(itemObj, "init"),
                                Scale = scale.HasValue == true ? scale.Value : 1,
                                PerGrade = GetNumber(itemObj, "perGrade"),
                                PerGradeInit = GetString(itemObj, "perGradeInit"),
                                PerGradeScale = GetNullableNumber(itemObj, "perGradeScale") ?? 1,
                                DefinitionIncrease = GetNumber(itemObj, "definitionIncrease"),
                                DefinitionActivated = GetBool(itemObj, "definitionActivated"),
                            });
                        }
                    }
                }

                JsonValue flatsValue;
                if (defObj.TryGetValue("flats", out flatsValue) == true)
                {
                    var array = flatsValue as JsonArray;
                    if (array != null)
                    {
                        foreach (var item in array.Items)
                        {
                            var itemObj = item as JsonObject;
                            if (itemObj == null)
                            {
                                continue;
                            }

                            definition.Flats.Add(new ClassModFlat()
                            {
                                Slot = GetString(itemObj, "slot"),
                                Attribute = GetString(itemObj, "attribute"),
                                Label = GetString(itemObj, "label"),
                                Kind = GetString(itemObj, "kind"),
                                Scale = GetNumber(itemObj, "scale"),
                                PerGrade = GetNumber(itemObj, "perGrade"),
                                Base = GetNumber(itemObj, "base"),
                                ScalesWithLevel = GetBool(itemObj, "scalesWithLevel"),
                                DefinitionIncrease = GetNumber(itemObj, "definitionIncrease"),
                                DefinitionActivated = GetBool(itemObj, "definitionActivated"),
                            });
                        }
                    }
                }

                ClassMods[member.Key] = definition;
            }
        }

        private static void LoadClassModParts(JsonObject root)
        {
            JsonValue value;
            if (root.TryGetValue("classModParts", out value) == false)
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

                var part = new ClassModPart()
                {
                    Kind = GetString(partObj, "kind"),
                    Slot = GetString(partObj, "slot"),
                    Increase = GetNumber(partObj, "increase"),
                    Activated = GetBoolDefault(partObj, "activated", true),
                };

                JsonValue increasesValue;
                if (partObj.TryGetValue("increases", out increasesValue) == true)
                {
                    var increases = increasesValue as JsonObject;
                    if (increases != null)
                    {
                        foreach (var increase in increases.Members)
                        {
                            var num = increase.Value as JsonNumber;
                            if (num != null)
                            {
                                part.Increases[increase.Key] = num.Value;
                            }
                        }
                    }
                }

                ClassModParts[member.Key] = part;
            }
        }

        private static void LoadRelics(
            JsonObject root, Dictionary<string, RelicDefinition> target)
        {
            JsonValue value;
            if (root.TryGetValue("relics", out value) == false)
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

                var definition = new RelicDefinition();
                JsonValue effectsValue;
                if (defObj.TryGetValue("effects", out effectsValue) == true)
                {
                    var array = effectsValue as JsonArray;
                    if (array != null)
                    {
                        foreach (var item in array.Items)
                        {
                            var itemObj = item as JsonObject;
                            if (itemObj == null)
                            {
                                continue;
                            }

                            var baseConstant = GetNullableNumber(itemObj, "baseConstant");
                            definition.Effects.Add(new RelicEffect()
                            {
                                Slot = GetString(itemObj, "slot"),
                                Attribute = GetString(itemObj, "attribute"),
                                Label = GetString(itemObj, "label"),
                                ScaleConstant = GetNumber(itemObj, "scaleConstant"),
                                PerGrade = GetNumber(itemObj, "perGrade"),
                                BaseConstant = baseConstant.HasValue == true ? baseConstant.Value : 1,
                                Flat = GetBool(itemObj, "flat"),
                                Init = GetString(itemObj, "init"),
                                ModifierType = GetString(itemObj, "modifierType"),
                                PerGradeScale = GetNullableNumber(itemObj, "perGradeScale") ?? 1,
                                PerGradeInit = GetString(itemObj, "perGradeInit"),
                            });
                        }
                    }
                }

                JsonValue activatedValue;
                if (defObj.TryGetValue("definitionActivatedSlots", out activatedValue) == true)
                {
                    var activatedArray = activatedValue as JsonArray;
                    if (activatedArray != null)
                    {
                        foreach (var item in activatedArray.Items)
                        {
                            var str = item as JsonString;
                            if (str != null)
                            {
                                definition.DefinitionActivatedSlots.Add(str.Value);
                            }
                        }
                    }
                }

                target[member.Key] = definition;
            }
        }

        private static void LoadRelicEnableParts(
            JsonObject root, Dictionary<string, List<string>> target)
        {
            JsonValue value;
            if (root.TryGetValue("relicEnableParts", out value) == false)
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
                var array = member.Value as JsonArray;
                if (array == null)
                {
                    continue;
                }

                var slots = new List<string>();
                foreach (var item in array.Items)
                {
                    var str = item as JsonString;
                    if (str != null)
                    {
                        slots.Add(str.Value);
                    }
                }

                target[member.Key] = slots;
            }
        }

        private static void LoadGradeTables(JsonObject root, GearGradeTables target)
        {
            JsonValue value;
            if (root.TryGetValue("gradeTables", out value) == false)
            {
                return;
            }

            var obj = value as JsonObject;
            if (obj == null)
            {
                return;
            }

            target.RelicGradeMin = (int)Math.Round(GetNumber(obj, "relicGradeMin"));
            var relicMax = GetNullableNumber(obj, "relicGradeMax");
            if (relicMax.HasValue == true)
            {
                target.RelicGradeMax = (int)Math.Round(relicMax.Value);
            }

            var cap = GetNullableNumber(obj, "skillPointCap");
            target.SkillPointCap = cap.HasValue == true
                ? (int?)((int)Math.Round(cap.Value))
                : null;
            target.CombinationRule = GetString(obj, "combinationRule");

            JsonValue bandsValue;
            if (obj.TryGetValue("classModItemGrade", out bandsValue) == true)
            {
                var array = bandsValue as JsonArray;
                if (array != null)
                {
                    foreach (var item in array.Items)
                    {
                        var itemObj = item as JsonObject;
                        if (itemObj == null)
                        {
                            continue;
                        }

                        target.ClassModItemGrade.Add(new ItemGradeBand()
                        {
                            MinLevel = (int)Math.Round(GetNumber(itemObj, "minLevel")),
                            MaxLevel = (int)Math.Round(GetNumber(itemObj, "maxLevel")),
                            Grade = GetNumber(itemObj, "grade"),
                        });
                    }
                }
            }
        }

        private static void LoadBalanceConstants(
            JsonObject root, GearBalanceConstants target)
        {
            JsonValue value;
            if (root.TryGetValue("balanceConstants", out value) == false)
            {
                return;
            }

            var obj = value as JsonObject;
            if (obj == null)
            {
                return;
            }

            target.UniversalBalanceScaler =
                GetNullableNumber(obj, "universalBalanceScaler");
            target.UniversalBalanceMultiplierHealthShields =
                GetNullableNumber(obj, "universalBalanceMultiplierHealthShields");
            target.HealthRegenerationScaler =
                GetNullableNumber(obj, "healthRegenerationScaler");
        }

        private static double? GetNullableNumber(JsonObject obj, string key)
        {
            JsonValue value;
            if (obj.TryGetValue(key, out value) == false)
            {
                return null;
            }

            var num = value as JsonNumber;
            return num == null ? (double?)null : num.Value;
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

        private static bool GetBoolDefault(JsonObject obj, string key, bool fallback)
        {
            JsonValue value;
            if (obj.TryGetValue(key, out value) == false)
            {
                return fallback;
            }

            var boolean = value as JsonBool;
            return boolean == null ? fallback : boolean.Value;
        }
    }

    internal sealed class GearStatLine
    {
        // Properties, not fields: WPF bindings only see
        // properties, so field-backed lines rendered as a
        // blank Stat Card (found 2026-12-04 on Terry's
        // screenshot — same bug class as the BL1 pickers).
        public string Label { get; set; }
        public string Value { get; set; }
        public string Detail { get; set; }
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
            // TPS scales at 1.10 per level with no overpower
            // (its balanceConstants.universalBalanceScaler).
            return GameModules.Current.Kind == GameKind.PreSequel
                ? Math.Pow(1.10, level)
                : Math.Pow(1.13, level + overpower);
        }

        private sealed class Accumulator
        {
            public double Base;
            public double PreAdd;

            // Normalized PreAdd sum (game-verified 2026-12-06):
            // WeaponDamage/SED manuflag PreAdds normalize
            // against the base value (Base x (1 + sum)) and
            // apply BEFORE the scale stage, so they cross-multiply
            // with scales instead of adding into them.
            public double NormPreAdd;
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

            // Final = [(Base + PreAdd) * (1 + NormPreAdd) *
            // (1 + PositiveScale) / (1 - NegativeScale)] + PostAdd,
            // NegativeScale being the signed (negative) sum — so a
            // -0.2 element scale divides damage by 1.2, per the
            // verified math. The normalized PreAdd stage (WD/SED
            // manuflags) multiplies the base before scales.
            public double Final()
            {
                var value = (this.Base + this.PreAdd) *
                            (1 + this.NormPreAdd) *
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
            List<string> zoomNotes,
            double rarityGrade = 0)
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
                    case "norm-pre-add":
                        acc.NormPreAdd += value;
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

                // Shield rarity grade (game-verified 2026-12-06):
                // every shield grade slot's count includes the
                // balance rarity tier x 2 (Common 0 .. Effervescent
                // 12) on top of the parts' GradeIncrease sum.
                // Weapons and grenades pass 0.
                count += rarityGrade;
                if (hasGrades == false && grade.Base == 0 && count == 0)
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

        // Shield grade counts include the balance rarity tier x 2
        // (game-verified 2026-12-06: WillowShield gradeCount =
        // sum(GradeIncrease) + rarity x 2; tier Common 0,
        // Uncommon 1, Rare 2, Epic/VeryRare 3, Legendary 4,
        // Seraph 5, Effervescent 6). Pearlescent balances carry
        // no game tier in the extracted data; they read as
        // tier 5 (Seraph) until an in-game card settles it.
        private static double ShieldRarityGrade(string balance)
        {
            if (string.IsNullOrEmpty(balance) == false &&
                balance.IndexOf("Seraph", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return 10;
            }

            switch (PickerBuilder.RarityForBalance(balance))
            {
                case "Uncommon":
                    return 2;
                case "Rare":
                    return 4;
                case "Epic":
                    return 6;
                case "Legendary":
                    return 8;
                case "Seraph":
                case "Pearlescent":
                    return 10;
                case "Effervescent":
                    return 12;
                default:
                    return 0;
            }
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

            GearDefinition definition = weapon == null
                ? null
                : GearStatsData.WeaponDefinitionFor(weapon.WeaponType);
            if (definition == null)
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

                GearPart part = GearStatsData.WeaponPartFor(path);
                if (part == null)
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
                    (2 + critAcc.PreAdd) * (1 + critAcc.NormPreAdd) *
                    (1 + critAcc.PositiveScale) /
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
                    chanceMod = (1 + chanceAcc.PreAdd) * (1 + chanceAcc.NormPreAdd) *
                                (1 + chanceAcc.PositiveScale) /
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

            // TPS lasers are continuous beams: the data's damage
            // is per beam tick and the fire interval is the tick
            // rate, so the card's Damage number is damage per
            // second (per-tick damage x ticks per second), the
            // same figure the in-game card leads with. The score
            // math above already treats Damage as per-tick.
            var isLaser = GearStatsData.IsTps == true &&
                weapon.WeaponType != null &&
                weapon.WeaponType.IndexOf("Laser", StringComparison.OrdinalIgnoreCase) >= 0;
            var displayDamage = isLaser == true
                ? result.Damage * result.FireRate
                : result.Damage;

            var damageText = FormatNumber(displayDamage);
            if (result.Projectiles > 1)
            {
                damageText += " × " + result.Projectiles.ToString(CultureInfo.InvariantCulture);
            }

            result.Lines.Add(new GearStatLine()
            {
                Label = "Damage",
                Value = damageText,
                Detail = isLaser == true
                    ? "Per second — continuous beam, level " + level
                    : "Level " + level + (overpower > 0 && GearStatsData.IsTps == false
                        ? " OP" + overpower
                        : string.Empty),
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
                Detail = isLaser == true ? "Beam ticks per second" : null,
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

            if (item == null)
            {
                result.Message = "No stat data for this item yet.";
                return result;
            }

            ClassModDefinition classMod;
            if (GearStatsData.ClassMods.TryGetValue(item.Item, out classMod) == true)
            {
                return ComputeClassMod(item, classMod, level, overpower);
            }

            RelicDefinition relic;
            if (GearStatsData.Relics.TryGetValue(item.Item, out relic) == true)
            {
                return ComputeRelic(item, relic, level, overpower);
            }

            RelicDefinition ozKit;
            if (GearStatsData.TpsRelics.TryGetValue(item.Item, out ozKit) == true)
            {
                return ComputeOzKit(item, ozKit, level);
            }

            GearDefinition definition = GearStatsData.ItemDefinitionFor(item.Item);
            if (definition == null)
            {
                result.Message = "No stat data for this item yet. " +
                                 "Stat cards cover weapons, shields, grenade mods, " +
                                 "class mods and relics that have data.";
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

                GearPart part = GearStatsData.ItemPartFor(path);
                if (part == null)
                {
                    result.MissingData.Add(slot.Item1 + ": " + HybridViewModel.FriendlyPartName(path));
                    continue;
                }

                effects.AddRange(part.Effects);
                result.PartEffects.Add(DescribePart(slot.Item1, part));
            }

            var rarityGrade = definition.Kind == "Shield"
                ? ShieldRarityGrade(item.Balance)
                : 0;
            var attributes = ComputeAttributes(
                definition, effects, manufacturerName, beta, level + overpower,
                item.DeltaPart, null, rarityGrade);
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

        // ---- Class mods and relics (rule resolved from the
        // dumps; see gradeTables.combinationRule and
        // docs/weapon-stat-math.md sections 18-19):
        //   gradeCount(slot) = AttributeSlotBaseGrade +
        //     sum(GradeIncrease from definition + equipped parts)
        //     - 1, clamped >= 0; a slot applies only if an
        //     upgrade with bActivateSlot=True targets it.
        // Class mods (BaseGrade 1): gradeCount =
        // definitionIncrease + partIncrease (max 6, no level
        // table). Stat bonus = Init(ItemLevel + OPLevel) x scale
        // + perGrade x gradeCount -- OP counts for class-mod
        // stats. Skill points = floor(base(ItemLevel) + 0.34 x
        // gradeCount), base 1/2/3/4 at <25/25/38/50, OP not
        // counted. Relics (BaseGrade 0): gradeCount = Theta
        // Upgrade part index 0-15; bonus = scaleConstant x
        // ItemLevel + perGrade x gradeCount, OP does not add;
        // flat effects use baseConstant + perGrade x gradeCount.

        public static bool IsClassMod(BaseItem item)
        {
            GearStatsData.EnsureLoaded();
            return item != null && GearStatsData.ClassMods.ContainsKey(item.Item);
        }

        // Relics in BL2, Oz kits in the Pre-Sequel — both ride
        // the artifact slot and rate the same way.
        public static bool IsRelic(BaseItem item)
        {
            GearStatsData.EnsureLoaded();
            return item != null &&
                   (GearStatsData.Relics.ContainsKey(item.Item) == true ||
                    GearStatsData.TpsRelics.ContainsKey(item.Item) == true);
        }

        // Relic level and class-mod skill-point level: item
        // level only, OP excluded. The cap is the game's own
        // (80 in BL2, 70 in the Pre-Sequel).
        public static int EffectiveItemLevel(int level)
        {
            return Math.Max(1, Math.Min(GameModules.Current.LevelCap, level));
        }

        // Class-mod stat/flat level: OP counts in BL2 (up to
        // 90); the Pre-Sequel has no overpower, so its class
        // mods read at item level, capped at 70.
        public static int ClassModEffectiveLevel(int level, int overpower)
        {
            if (GearStatsData.IsTps == true)
            {
                return EffectiveItemLevel(level);
            }

            return Math.Max(1, Math.Min(80, level)) + Math.Max(0, Math.Min(10, overpower));
        }

        private static ClassModPart SpecPart(BaseItem item)
        {
            ClassModPart spec;
            if (item != null &&
                GearStatsData.ClassModParts.TryGetValue(item.AlphaPart, out spec) == true &&
                spec.Kind == "spec")
            {
                return spec;
            }

            return null;
        }

        // A skill slot applies when the definition activates it
        // or the specialization part names it (presence in the
        // increases map is activation, even at 0 or negative;
        // Spec_NoSkill names none).
        public static bool SkillSlotActivated(BaseItem item, ClassModSkillSlot slot)
        {
            if (slot.DefinitionActivated == true)
            {
                return true;
            }

            var spec = SpecPart(item);
            return spec != null && slot.Slot != null &&
                   spec.Increases.ContainsKey(slot.Slot);
        }

        public static double SkillGradeCount(BaseItem item, ClassModSkillSlot slot)
        {
            var gradeCount = slot.DefinitionIncrease;
            var spec = SpecPart(item);
            double increase;
            if (spec != null && slot.Slot != null &&
                spec.Increases.TryGetValue(slot.Slot, out increase) == true)
            {
                gradeCount += increase;
            }

            return Math.Max(0, gradeCount);
        }

        private static ClassModPart StatPartForSlot(BaseItem item, string slot)
        {
            if (item == null || string.IsNullOrEmpty(slot) == true)
            {
                return null;
            }

            foreach (var partPath in new[] { item.BetaPart, item.GammaPart, item.MaterialPart })
            {
                ClassModPart part;
                if (string.IsNullOrEmpty(partPath) == false &&
                    GearStatsData.ClassModParts.TryGetValue(partPath, out part) == true &&
                    part.Kind == "stat" &&
                    string.Equals(part.Slot, slot, StringComparison.Ordinal) == true)
                {
                    return part;
                }
            }

            return null;
        }

        public static double StatGradeCount(
            BaseItem item, string slot, double definitionIncrease)
        {
            var gradeCount = definitionIncrease;
            var part = StatPartForSlot(item, slot);
            if (part != null)
            {
                gradeCount += part.Increase;
            }

            return Math.Max(0, gradeCount);
        }

        public static bool StatSlotActivated(
            BaseItem item, string slot, bool definitionActivated)
        {
            if (definitionActivated == true)
            {
                return true;
            }

            var part = StatPartForSlot(item, slot);
            return part != null && part.Activated == true;
        }

        public static int SkillPointBase(int level)
        {
            var effective = EffectiveItemLevel(level);
            if (effective < 25)
            {
                return 1;
            }

            if (effective < 38)
            {
                return 2;
            }

            if (effective < 50)
            {
                return 3;
            }

            return 4;
        }

        public static int SkillPoints(int level, double gradeCount)
        {
            return Math.Max(0,
                (int)Math.Floor(SkillPointBase(level) + 0.34 * Math.Max(0, gradeCount)));
        }

        // Points this slot actually grants (0 when the slot is
        // not activated).
        public static int SkillSlotPoints(BaseItem item, ClassModSkillSlot slot, int level)
        {
            return SkillSlotActivated(item, slot) == true
                ? SkillPoints(level, SkillGradeCount(item, slot))
                : 0;
        }

        // The next item level at which this slot gains a point,
        // or -1 when it never does again.
        public static int NextSkillPointLevel(int level, double gradeCount)
        {
            var current = SkillPoints(level, gradeCount);
            for (var next = EffectiveItemLevel(level) + 1; next <= GameModules.Current.LevelCap; next++)
            {
                if (SkillPoints(next, gradeCount) > current)
                {
                    return next;
                }
            }

            return -1;
        }

        // effectiveLevel includes OP for class mods (up to 90).
        public static double ClassModInitValue(string init, int effectiveLevel)
        {
            var level = Math.Max(1, Math.Min(90, effectiveLevel));
            switch (init)
            {
                case "Weak":
                    return 0.01 * (10 + 0.40 * level);
                case "Medium":
                    return 0.01 * (12 + 0.45 * level);
                case "Strong":
                    return 0.01 * (15 + 0.50 * level);
                case "WeakNegative":
                    return -0.01 * (10 + 0.40 * level);
                case "MediumNegative":
                    return -0.01 * (12 + 0.45 * level);
                case "StrongNegative":
                    return -0.01 * (15 + 0.50 * level);
                case "AmmoRegen":
                    return 0.04 * level;
                default:
                    return 0;
            }
        }

        public static double ClassModStatValue(
            ClassModStat stat, int effectiveLevel, double gradeCount)
        {
            var perGrade = stat.PerGradeInit != null
                ? ClassModInitValue(stat.PerGradeInit, effectiveLevel) * stat.PerGradeScale
                : stat.PerGrade;
            return ClassModInitValue(stat.Init, effectiveLevel) * stat.Scale +
                   perGrade * Math.Max(0, gradeCount);
        }

        // Flat health/shield/regen value:
        // multiplier x scaler^effLevel x (scale + perGrade x
        // gradeCount). Returns null when the constants are not
        // in the data.
        public static double? ClassModFlatValue(
            ClassModFlat flat, int effectiveLevel, double gradeCount)
        {
            var constants = GearStatsData.BalanceConstantsForCurrentGame;
            var level = Math.Max(1, Math.Min(90, effectiveLevel));
            var bracket = flat.Scale + flat.PerGrade * Math.Max(0, gradeCount);
            switch (flat.Kind)
            {
                case "health":
                case "shield":
                    if (constants.HasHealthShieldConstants == false)
                    {
                        return null;
                    }

                    return constants.UniversalBalanceMultiplierHealthShields.Value *
                           Math.Pow(constants.UniversalBalanceScaler.Value, level) * bracket;
                case "healthRegen":
                    if (constants.UniversalBalanceScaler.HasValue == false ||
                        constants.HealthRegenerationScaler.HasValue == false)
                    {
                        return null;
                    }

                    return constants.HealthRegenerationScaler.Value *
                           Math.Pow(constants.UniversalBalanceScaler.Value, level) * bracket;
                default:
                    return null;
            }
        }

        public static double RelicEffectValue(
            RelicEffect effect, int level, double gradeCount)
        {
            if (effect.Flat == true)
            {
                return effect.BaseConstant + effect.PerGrade * Math.Max(0, gradeCount);
            }

            return effect.BaseConstant * effect.ScaleConstant *
                   EffectiveItemLevel(level) + effect.PerGrade * Math.Max(0, gradeCount);
        }

        // Relic gradeCount = the Theta part's Upgrade_Grade
        // index (GD_Artifacts.Upgrade.Upgrade_Grade0..15).
        // Returns -1 when the part path carries no grade index.
        public static int RelicGrade(BaseItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.ThetaPart) == true)
            {
                return -1;
            }

            var marker = item.ThetaPart.LastIndexOf("Upgrade_Grade", StringComparison.Ordinal);
            if (marker < 0)
            {
                return -1;
            }

            var digits = string.Empty;
            for (var i = marker + "Upgrade_Grade".Length; i < item.ThetaPart.Length; i++)
            {
                if (char.IsDigit(item.ThetaPart[i]) == false)
                {
                    break;
                }

                digits += item.ThetaPart[i];
            }

            int grade;
            return int.TryParse(digits, NumberStyles.None,
                CultureInfo.InvariantCulture, out grade) == true ? grade : -1;
        }

        // Effects that apply: definition-activated slots plus
        // slots switched on by equipped Enable parts. When
        // neither source names any slot, every effect shows.
        public static List<RelicEffect> EnabledRelicEffects(
            BaseItem item, RelicDefinition definition)
        {
            var enableParts = item != null &&
                              GearStatsData.TpsRelics.ContainsKey(item.Item) == true
                ? GearStatsData.TpsRelicEnableParts
                : GearStatsData.RelicEnableParts;
            var enabledSlots = new List<string>(definition.DefinitionActivatedSlots);
            if (item != null)
            {
                foreach (var partPath in ItemPartPaths(item))
                {
                    List<string> slots;
                    if (string.IsNullOrEmpty(partPath) == false &&
                        enableParts.TryGetValue(partPath, out slots) == true)
                    {
                        enabledSlots.AddRange(slots);
                    }
                }
            }

            if (enabledSlots.Count == 0)
            {
                return new List<RelicEffect>(definition.Effects);
            }

            return definition.Effects
                .Where(e => e.Slot != null && enabledSlots.Contains(e.Slot))
                .ToList();
        }

        public static IEnumerable<string> ItemPartPaths(BaseItem item)
        {
            yield return item.AlphaPart;
            yield return item.BetaPart;
            yield return item.GammaPart;
            yield return item.DeltaPart;
            yield return item.EpsilonPart;
            yield return item.ZetaPart;
            yield return item.EtaPart;
            yield return item.ThetaPart;
            yield return item.MaterialPart;
        }

        private static string SkillDisplayName(string skillPath)
        {
            var definition = SkillsViewModel.GetSkillDefinition(skillPath) ??
                SkillsViewModel.GetSkillDefinitionByName(
                    SkillsViewModel.GetSkillName(skillPath));
            if (definition != null)
            {
                return definition.DisplayName;
            }

            return SkillsViewModel.SplitSkillName(
                SkillsViewModel.GetSkillName(skillPath));
        }

        private static GearStatResult ComputeClassMod(
            BaseItem item, ClassModDefinition definition, int level, int overpower)
        {
            var result = new GearStatResult();
            var itemLevel = EffectiveItemLevel(level);
            var effectiveLevel = ClassModEffectiveLevel(level, overpower);
            result.HasData = true;

            if (string.IsNullOrEmpty(definition.Character) == false)
            {
                result.Lines.Add(new GearStatLine()
                {
                    Label = "Character",
                    Value = definition.Character,
                });
            }

            foreach (var slot in definition.SkillSlots)
            {
                if (SkillSlotActivated(item, slot) == false)
                {
                    continue;
                }

                var gradeCount = SkillGradeCount(item, slot);
                var points = SkillPoints(itemLevel, gradeCount);
                var detail = "At level " + itemLevel;
                var next = NextSkillPointLevel(itemLevel, gradeCount);
                if (next > 0)
                {
                    detail += "; +" + (points + 1) + " at level " + next;
                }

                result.Lines.Add(new GearStatLine()
                {
                    Label = SkillDisplayName(slot.Skill),
                    Value = "+" + points,
                    Detail = detail,
                });
            }

            foreach (var stat in definition.Stats)
            {
                if (StatSlotActivated(item, stat.Slot, stat.DefinitionActivated) == false)
                {
                    continue;
                }

                var gradeCount = StatGradeCount(item, stat.Slot, stat.DefinitionIncrease);
                var value = ClassModStatValue(stat, effectiveLevel, gradeCount);
                result.Lines.Add(new GearStatLine()
                {
                    Label = string.IsNullOrEmpty(stat.Label) == false
                        ? stat.Label
                        : FriendlyAttribute(stat.Attribute, stat.Slot) ?? "Bonus",
                    Value = FormatClassModStatValue(stat, value),
                    Detail = ClassModStatDetail(stat, value, gradeCount, effectiveLevel),
                });
            }

            foreach (var flat in definition.Flats)
            {
                if (StatSlotActivated(item, flat.Slot, flat.DefinitionActivated) == false)
                {
                    continue;
                }

                result.Lines.Add(ComputeClassModFlat(item, flat, effectiveLevel));
            }

            DescribeClassModParts(item, definition, result);

            if (overpower > 0 && GearStatsData.IsTps == false)
            {
                result.Message = "Class-mod stats scale with OP (effective level " +
                                 effectiveLevel + "); skill points use item level only.";
            }

            return result;
        }

        private static string FormatClassModStatValue(ClassModStat stat, double value)
        {
            if (stat.Init == "AmmoRegen")
            {
                return value.ToString("0.00", CultureInfo.InvariantCulture) + " ammo/s";
            }

            return Percent(value);
        }

        private static string ClassModStatDetail(
            ClassModStat stat, double value, double gradeCount, int effectiveLevel)
        {
            var detail = "Grade " + gradeCount.ToString("0.##", CultureInfo.InvariantCulture) +
                         " at effective level " + effectiveLevel;
            if (value < 0)
            {
                var label = (stat.Label ?? string.Empty) + " " + (stat.Attribute ?? string.Empty);
                if (label.IndexOf("Reload", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    detail += " — penalty: slower reload";
                }
                else if (label.IndexOf("Recoil", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         label.IndexOf("Spread", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         label.IndexOf("Accuracy", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    detail += " — improvement: tighter accuracy";
                }
                else
                {
                    detail += " — penalty";
                }
            }

            return detail;
        }

        private static GearStatLine ComputeClassModFlat(
            BaseItem item, ClassModFlat flat, int effectiveLevel)
        {
            var label = string.IsNullOrEmpty(flat.Label) == false ? flat.Label : "Bonus";
            var gradeCount = StatGradeCount(item, flat.Slot, flat.DefinitionIncrease);

            switch (flat.Kind)
            {
                case "grenadeCapacity":
                    return new GearStatLine()
                    {
                        Label = label,
                        Value = SignedCount(flat.Base + flat.PerGrade * gradeCount),
                        Detail = "Fixed count, grade " +
                                 gradeCount.ToString("0.##", CultureInfo.InvariantCulture),
                    };
                case "killSkillDuration":
                    if (flat.Base == 0 && flat.PerGrade == 0)
                    {
                        return new GearStatLine()
                        {
                            Label = label,
                            Value = "—",
                            Detail = "Exact value is stored in the save",
                        };
                    }

                    return new GearStatLine()
                    {
                        Label = label,
                        Value = "+" + (flat.Base + flat.PerGrade * gradeCount)
                            .ToString("0.00", CultureInfo.InvariantCulture) + "s",
                    };
                case "health":
                case "shield":
                case "healthRegen":
                    var value = ClassModFlatValue(flat, effectiveLevel, gradeCount);
                    if (value.HasValue == false)
                    {
                        return ScalesWithLevelLine(label);
                    }

                    return new GearStatLine()
                    {
                        Label = label,
                        Value = (value.Value >= 0 ? "+" : string.Empty) +
                                FormatNumber(value.Value) +
                                (flat.Kind == "healthRegen" ? "/s" : string.Empty),
                        Detail = value.Value < 0 ? "Penalty" : null,
                    };
                default:
                    if (flat.ScalesWithLevel == true)
                    {
                        var scaled = ClassModFlatValue(
                            new ClassModFlat()
                            {
                                Kind = "health",
                                Scale = flat.Scale,
                                PerGrade = flat.PerGrade,
                            },
                            effectiveLevel, gradeCount);
                        if (scaled.HasValue == false)
                        {
                            return ScalesWithLevelLine(label);
                        }

                        return new GearStatLine()
                        {
                            Label = label,
                            Value = (scaled.Value >= 0 ? "+" : string.Empty) +
                                    FormatNumber(scaled.Value),
                        };
                    }

                    return new GearStatLine()
                    {
                        Label = label,
                        Value = (flat.Base + flat.PerGrade * gradeCount >= 0
                            ? "+"
                            : string.Empty) +
                            FormatNumber(flat.Base + flat.PerGrade * gradeCount),
                    };
            }
        }

        private static string SignedCount(double value)
        {
            var count = Math.Round(value);
            return (count > 0 ? "+" : string.Empty) +
                   count.ToString(CultureInfo.InvariantCulture);
        }

        private static GearStatLine ScalesWithLevelLine(string label)
        {
            return new GearStatLine()
            {
                Label = label,
                Value = "—",
                Detail = "Scales with level (exact value is stored in the save)",
            };
        }

        private static void DescribeClassModParts(
            BaseItem item, ClassModDefinition definition, GearStatResult result)
        {
            var spec = SpecPart(item);
            if (spec != null)
            {
                var parts = new List<string>();
                foreach (var slot in definition.SkillSlots)
                {
                    double increase;
                    if (slot.Slot != null &&
                        spec.Increases.TryGetValue(slot.Slot, out increase) == true)
                    {
                        parts.Add(SkillDisplayName(slot.Skill) + " " +
                                  Signed(increase) + " grades");
                    }
                }

                result.PartEffects.Add("Alpha — Specialization: " +
                    (parts.Count > 0 ? string.Join("; ", parts.ToArray()) : "no skill slots activated") +
                    ".");
            }

            var statSlots = new[]
            {
                Tuple.Create("Beta", item.BetaPart),
                Tuple.Create("Gamma", item.GammaPart),
                Tuple.Create("Material", item.MaterialPart),
            };
            foreach (var statSlot in statSlots)
            {
                ClassModPart part;
                if (string.IsNullOrEmpty(statSlot.Item2) == true ||
                    GearStatsData.ClassModParts.TryGetValue(statSlot.Item2, out part) == false ||
                    part.Kind != "stat")
                {
                    continue;
                }

                var label = part.Slot;
                foreach (var stat in definition.Stats)
                {
                    if (stat.Slot == part.Slot && string.IsNullOrEmpty(stat.Label) == false)
                    {
                        label = stat.Label;
                        break;
                    }
                }

                result.PartEffects.Add(statSlot.Item1 + " — " + label + " " +
                                       Signed(part.Increase) + " grades" +
                                       (part.Activated == true ? string.Empty : " (slot not activated)") +
                                       ".");
            }
        }

        private static GearStatResult ComputeRelic(
            BaseItem item, RelicDefinition definition, int level, int overpower)
        {
            var result = new GearStatResult();
            var itemLevel = EffectiveItemLevel(level);
            result.HasData = true;

            var grade = RelicGrade(item);
            var gradeMax = GearStatsData.GradeTables.RelicGradeMax;
            if (grade < 0)
            {
                grade = GearStatsData.GradeTables.RelicGradeMin;
                result.MissingData.Add("Theta grade part");
            }

            result.Lines.Add(new GearStatLine()
            {
                Label = "Relic Grade",
                Value = grade.ToString(CultureInfo.InvariantCulture),
                Detail = "Grade " + grade + " of " + gradeMax +
                         " (Theta part), at level " + itemLevel,
            });

            var enabled = EnabledRelicEffects(item, definition);
            foreach (var effect in enabled)
            {
                var value = RelicEffectValue(effect, itemLevel, grade);
                result.Lines.Add(new GearStatLine()
                {
                    Label = RelicEffectLabel(effect, value),
                    Value = FormatRelicEffectValue(effect, value),
                    Detail = RelicEffectDetail(effect, value),
                });
            }

            if (enabled.Count < definition.Effects.Count)
            {
                result.PartEffects.Add("Enable parts switch on " + enabled.Count +
                    " of " + definition.Effects.Count + " effect slots.");
            }

            var notes = new List<string>();
            if (result.MissingData.Count > 0)
            {
                notes.Add("The Theta part carries no grade index, so grade " +
                          grade + " is assumed.");
            }

            if (overpower > 0)
            {
                notes.Add("OP levels don't raise relic bonuses past level 80, " +
                          "but they improve the odds of a max-grade roll.");
            }

            if (notes.Count > 0)
            {
                result.Message = string.Join(" ", notes.ToArray());
            }

            return result;
        }

        // ---- Oz kits (Pre-Sequel artifacts) ----
        // Grade rules from the TPS data's combinationRule:
        // gradeCount is the Theta Upgrade_Grade index (0-15)
        // for Attribute/Effect slots; Element (slam) slots are
        // switched on only by EnableSpecial parts and carry no
        // per-grade term; the Oxygen slot's gradeCount is 0.
        // Values by resolver init: Init_ModifierBase_Linear ->
        // scaleConstant x level + perGrade x gradeCount; stat
        // inits (Weak/Medium/Strong/...) -> the class-mod init
        // curve at item level x scaleConstant + perGrade x
        // gradeCount; Init_PlayerSlamMaxDamage -> the TPS
        // health/shield balance anchor (multiplier x
        // scaler^level) x scaleConstant; no init -> flat
        // baseConstant + perGrade x gradeCount. Kit-specific
        // inits keep their raw constants in the data but their
        // formulas are not expanded there, so those lines say
        // so instead of showing an invented number.

        public static bool IsOzKit(BaseItem item)
        {
            GearStatsData.EnsureLoaded();
            return item != null && GearStatsData.TpsRelics.ContainsKey(item.Item);
        }

        // Oz-kit init curves (game-verified 2026-12-06 against
        // the extracted TPS packages). Returns null for inits
        // with no extracted formula.
        private static double? OzInitValue(string init, int itemLevel)
        {
            var constants = GearStatsData.TpsBalanceConstants;
            switch (init)
            {
                case "Weak":
                case "Medium":
                case "Strong":
                case "WeakNegative":
                case "MediumNegative":
                case "StrongNegative":
                case "AmmoRegen":
                    return ClassModInitValue(init, itemLevel);
                case "Init_StatBonus_HyperventilatorBonus":
                    return 0.0002 + 0.00005 * itemLevel;
                case "Init_StatBonus_TranqDamage":
                    return 0.0008 + 0.000003 * itemLevel;
                case "Init_ShieldCapacityBonus":
                    if (constants.HasHealthShieldConstants == false)
                    {
                        return null;
                    }

                    return constants.UniversalBalanceMultiplierHealthShields.Value * 0.8 *
                           Math.Pow(constants.UniversalBalanceScaler.Value, itemLevel);
                case "Init_MoonLightSaga_LifeSteal":
                    return 0.01 * (1 + 0.03 * itemLevel);
                case "Init_HealthRegenerationBonusFromMoonItems_Formula":
                    if (constants.UniversalBalanceScaler.HasValue == false ||
                        constants.HealthRegenerationScaler.HasValue == false)
                    {
                        return null;
                    }

                    return constants.HealthRegenerationScaler.Value *
                           Math.Pow(constants.UniversalBalanceScaler.Value, itemLevel);
                case "Init_MoonItemDamage":
                    if (constants.UniversalBalanceScaler.HasValue == false)
                    {
                        return null;
                    }

                    return 8 * Math.Pow(constants.UniversalBalanceScaler.Value, itemLevel);
                case "Init_SpringsOxygen":
                    // Playthrough 1 value; playthrough 2 reads 150
                    // in game. The card shows the PT1 number.
                    return 100;
                default:
                    return null;
            }
        }

        public static double? OzEffectValue(RelicEffect effect, int level, double gradeCount)
        {
            var itemLevel = EffectiveItemLevel(level);
            var grade = Math.Max(0, gradeCount);
            if (effect.Init == null)
            {
                return effect.BaseConstant + effect.PerGrade * grade;
            }

            if (effect.Init == "Init_ModifierBase_Linear")
            {
                return effect.ScaleConstant * itemLevel +
                       effect.PerGrade * grade;
            }

            if (effect.Init.StartsWith("Init_PlayerSlamMaxDamage", StringComparison.Ordinal) == true)
            {
                // Real game formula, extracted from Startup.upk
                // (GD_MoonItems.Misc.Init_PlayerSlamMaxDamage and
                // GD_Balance_HealthAndDamage.Init_PlayerSlamDamage):
                //   SlamDamage = 0.00005 * Scaler^itemLevel
                //   MaxSlam    = SlamDamage * 1400^2.1
                //   Juggernaut = MaxSlam * (1 + 0.012 * itemLevel)
                // The BalanceFormula Power attribute wins over its
                // Constant 1.0 (proven in game 2026-12-06: level 24
                // kit card reads 2390 = 202.23 * 1.10^24 * 1.2).
                // The slot value is MaxSlam x (ScaleConstant +
                // PerGradeScale x max(0, Theta - 1)): elemental
                // 1.0/0.035, non-elemental 1.2/0.042, Juggernaut
                // 1.0/1.2 per 0.04/0.048 (game-verified 2026-12-06).
                var constants = GearStatsData.TpsBalanceConstants;
                if (constants.HasHealthShieldConstants == false)
                {
                    return null;
                }

                var maxSlam = 0.00005 *
                              Math.Pow(constants.UniversalBalanceScaler.Value, itemLevel) *
                              Math.Pow(1400.0, 2.1);
                if (effect.Init == "Init_PlayerSlamMaxDamage_Juggernaut")
                {
                    maxSlam = maxSlam * (1.0 + 0.012 * itemLevel);
                }

                return maxSlam * (effect.ScaleConstant +
                                  effect.PerGradeScale * Math.Max(0, grade - 1));
            }

            var baseValue = OzInitValue(effect.Init, itemLevel);
            if (baseValue.HasValue == false)
            {
                return null;
            }

            // Per-grade AID evaluation (game-verified 2026-12-06):
            // value = Init(L) x ScaleConstant + PerGradeValue(L) x
            // grade, where the per-grade value is a second init
            // curve when PerGradeInit is set, the same init scaled
            // when PerGradeScale != 1, else the flat PerGrade.
            double perGradeValue;
            if (effect.PerGradeInit != null)
            {
                var perInit = OzInitValue(effect.PerGradeInit, itemLevel);
                if (perInit.HasValue == false)
                {
                    return null;
                }

                perGradeValue = perInit.Value * effect.PerGradeScale;
            }
            else if (effect.PerGradeScale != 1)
            {
                perGradeValue = baseValue.Value * effect.PerGradeScale;
            }
            else
            {
                perGradeValue = effect.PerGrade;
            }

            return baseValue.Value * effect.ScaleConstant + perGradeValue * grade;
        }

        // Effect value for either game's artifact: Oz kits use
        // the TPS init rules, BL2 relics the BL2 formula.
        public static double? ArtifactEffectValue(
            BaseItem item, RelicEffect effect, int level, double gradeCount)
        {
            if (IsOzKit(item) == true)
            {
                return OzEffectValue(effect, level, gradeCount);
            }

            return RelicEffectValue(effect, level, gradeCount);
        }

        private static GearStatResult ComputeOzKit(
            BaseItem item, RelicDefinition definition, int level)
        {
            var result = new GearStatResult();
            var itemLevel = EffectiveItemLevel(level);
            result.HasData = true;

            var grade = RelicGrade(item);
            var gradeMax = GearStatsData.TpsGradeTables.RelicGradeMax;
            if (grade < 0)
            {
                grade = GearStatsData.TpsGradeTables.RelicGradeMin;
                result.MissingData.Add("Theta grade part");
            }

            result.Lines.Add(new GearStatLine()
            {
                Label = "Oz Kit Grade",
                Value = grade.ToString(CultureInfo.InvariantCulture),
                Detail = "Grade " + grade + " of " + gradeMax +
                         " (Theta part), at level " + itemLevel,
            });

            var enabled = EnabledRelicEffects(item, definition);

            // Oxygen capacity is the sum of the OxygenMaxValue
            // effects: the Oxygen slot's flat base tank plus
            // the kit's level/grade bonus.
            var oxygenTotal = 0.0;
            var oxygenSeen = false;
            foreach (var effect in enabled)
            {
                if (effect.Attribute != null &&
                    effect.Attribute.IndexOf("OxygenMaxValue", StringComparison.Ordinal) >= 0)
                {
                    var oxygenValue = OzEffectValue(effect, itemLevel, grade);
                    if (oxygenValue.HasValue == true)
                    {
                        oxygenTotal += oxygenValue.Value;
                        oxygenSeen = true;
                    }
                }
            }

            if (oxygenSeen == true)
            {
                result.Lines.Add(new GearStatLine()
                {
                    Label = "Oxygen Capacity",
                    Value = FormatNumber(oxygenTotal),
                    Detail = "Base tank plus kit bonus at grade " + grade,
                });
            }

            foreach (var effect in enabled)
            {
                if (effect.Attribute != null &&
                    effect.Attribute.IndexOf("OxygenMaxValue", StringComparison.Ordinal) >= 0)
                {
                    continue;
                }

                var label = RelicEffectLabel(effect, 0);
                var value = OzEffectValue(effect, itemLevel, grade);
                if (value.HasValue == false)
                {
                    result.Lines.Add(new GearStatLine()
                    {
                        Label = label,
                        Value = "—",
                        Detail = "Scales with level (kit-specific formula isn't in the data)",
                    });
                    continue;
                }

                var isSlam = effect.Init != null &&
                    effect.Init.StartsWith("Init_PlayerSlamMaxDamage", StringComparison.Ordinal) == true;
                result.Lines.Add(new GearStatLine()
                {
                    Label = label,
                    Value = isSlam == true
                        ? FormatNumber(value.Value)
                        : FormatRelicEffectValue(effect, value.Value),
                    Detail = isSlam == true
                        ? "Maximum slam damage at level " + itemLevel
                        : RelicEffectDetail(effect, value.Value),
                });
            }

            if (enabled.Count < definition.Effects.Count)
            {
                result.PartEffects.Add("Enable parts switch on " + enabled.Count +
                    " of " + definition.Effects.Count + " effect slots.");
            }

            if (result.MissingData.Count > 0)
            {
                result.Message = "The Theta part carries no grade index, so grade " +
                                 grade + " is assumed.";
            }

            return result;
        }

        private static string RelicEffectLabel(RelicEffect effect, double value)
        {
            var label = string.IsNullOrEmpty(effect.Label) == false
                ? effect.Label
                : FriendlyAttribute(effect.Attribute, effect.Slot) ?? "Bonus";
            var probe = label + " " + (effect.Attribute ?? string.Empty);
            if (probe.IndexOf("Resistance", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var element = label.Replace("Resistance", string.Empty)
                    .Replace("resistance", string.Empty).Trim();
                return (string.IsNullOrEmpty(element) == false ? element + " " : string.Empty) +
                       "damage taken";
            }

            return label;
        }

        private static string FormatRelicEffectValue(RelicEffect effect, double value)
        {
            // Flat capacity effects (Stockpile grenades) are
            // counts; other flat effects (SlotGrade reload /
            // fire-rate, Deputy-style damage) are fractions and
            // display as percentages.
            if (effect.Flat == true &&
                (effect.Label ?? string.Empty).IndexOf(
                    "Capacity", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return SignedCount(value);
            }

            return Percent(value);
        }

        private static string RelicEffectDetail(RelicEffect effect, double value)
        {
            var probe = (effect.Label ?? string.Empty) + " " + (effect.Attribute ?? string.Empty);
            if (probe.IndexOf("Resistance", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Resistance — less damage taken";
            }

            if (value < 0 &&
                (probe.IndexOf("Reload", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 probe.IndexOf("FireInterval", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 probe.IndexOf("Recoil", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 probe.IndexOf("Spread", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 probe.IndexOf("Accuracy", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return "Improvement — faster reload / fire rate, tighter accuracy";
            }

            if (value < 0)
            {
                return "Penalty";
            }

            return null;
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

            if (attribute.IndexOf("PercentChanceToAbsorbLaser", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Laser Absorb Chance";
            }

            if (attribute.IndexOf("PercentDamageToNegateWhenAmmoAbsorbed", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Absorbed Damage Negated";
            }

            if (attribute.IndexOf("AbsorbChance", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Absorb Chance";
            }

            if (attribute.IndexOf("IEDDamage", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Booster IED Damage";
            }

            if (attribute.IndexOf("BoosterChance", StringComparison.OrdinalIgnoreCase) >= 0 ||
                attribute.IndexOf("BoosterShield_ProcChance", StringComparison.OrdinalIgnoreCase) >= 0)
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
                case "norm-pre-add":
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

        // Plain-words part effects for picker rows (2026-12-04):
        // what the part does, in real percentages. Grade effects
        // resolve through the grade tables' typical per-grade
        // values (the modal PerGrade per slot across the weapon
        // and item definitions — a part row has no single weapon
        // context, and the modal value is what the overwhelming
        // majority of definitions use). Fire-interval scales
        // convert to the fire-rate percent a player feels.
        // Returns null for parts with no gear-stats data (never
        // guesses), "no stat changes" for known-inert parts.
        // Effect text is a pure function of the part path (the
        // game data never changes at runtime), so it is computed
        // once and cached. List rendering asks for the same rows
        // over and over; recomputing them was editor lag
        // (Terry, Dec 5 2026).
        private static readonly Dictionary<string, string> _PartEffectsCache =
            new Dictionary<string, string>(StringComparer.Ordinal);

        public static string DescribePartEffects(string path)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return null;
            }

            // Per-game rows can differ for shared paths, so the
            // cache key carries the game.
            var cacheKey = (GearStatsData.IsTps == true ? "TPS|" : "BL2|") + path;
            string cached;
            if (_PartEffectsCache.TryGetValue(cacheKey, out cached) == true)
            {
                return cached;
            }

            var result = DescribePartEffectsUncached(path);
            _PartEffectsCache[cacheKey] = result;
            return result;
        }

        private static string DescribePartEffectsUncached(string path)
        {

            GearStatsData.EnsureLoaded();
            GearPart part = GearStatsData.AnyPartFor(path);
            if (part == null)
            {
                ClassModPart classModPart;
                if (GearStatsData.ClassModParts.TryGetValue(path, out classModPart) == true)
                {
                    return DescribeClassModPart(classModPart);
                }

                // Not a part: Type, Manufacturer and Balance
                // rows say what they do too (Terry, 2026-12-05).
                var typeEffects = DescribeTypeEffects(path);
                if (string.IsNullOrEmpty(typeEffects) == false)
                {
                    return typeEffects;
                }

                var manuEffects = DescribeManufacturerEffects(path);
                if (string.IsNullOrEmpty(manuEffects) == false)
                {
                    return manuEffects;
                }

                return PickerBuilder.DescribeBalanceEffects(path);
            }

            if (part.Effects.Count == 0)
            {
                return "no stat changes";
            }

            var texts = new List<string>();
            foreach (var effect in part.Effects)
            {
                var text = DescribeEffectPlain(effect, path);
                if (string.IsNullOrEmpty(text) == false &&
                    texts.Contains(text) == false)
                {
                    texts.Add(text);
                }
            }

            if (texts.Count == 0)
            {
                return null;
            }

            var shown = texts.Take(4).ToList();
            var result = string.Join(" | ", shown.ToArray());
            if (texts.Count > 4)
            {
                result += ", +" + (texts.Count - 4) + " more";
            }

            return result;
        }

        // Type, Balance and Manufacturer rows say what they do
        // too (Terry, 2026-12-05: all three change the gun
        // besides the parts). Same plain-words rule as part
        // rows: real numbers from the gear-stats data, never
        // guessed. DescribePartEffects falls through to these
        // for paths that are not parts, so both display
        // converters pick them up with no XAML change.

        // What a weapon/item type does: its headline base
        // traits (projectiles, magazine, fire rate, reload,
        // ammo per shot) plus its definition bonuses in the
        // same plain percentages part rows use.
        public static string DescribeTypeEffects(string path)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None")
            {
                return null;
            }

            GearStatsData.EnsureLoaded();
            GearDefinition definition = GearStatsData.WeaponDefinitionFor(path);
            var isWeapon = definition != null;
            if (isWeapon == false)
            {
                definition = GearStatsData.ItemDefinitionFor(path);
                if (definition == null)
                {
                    return null;
                }
            }

            var texts = new List<string>();

            // Bonuses first — they are the type's identity (the
            // Jakobs sniper's crit bonus must not hide behind
            // magazine size). Scale bonuses (the percentages a
            // player feels) lead, biggest first; accuracy-pool
            // plumbing stays out of the row.
            var orderedBonuses = definition.Bonuses
                .Where(b => IsAccuracyPool(b.Attribute) == false)
                .OrderByDescending(b => b.Type == "scale" ? 1 : 0)
                .ThenByDescending(b => Math.Abs(b.Value))
                .ToList();
            var bonusTexts = new List<string>();
            foreach (var bonus in orderedBonuses)
            {
                var text = DescribeEffectPlain(bonus, path);
                if (string.IsNullOrEmpty(text) == false &&
                    bonusTexts.Contains(text) == false)
                {
                    bonusTexts.Add(text);
                }
            }

            var traitTexts = new List<string>();
            if (isWeapon == true)
            {
                foreach (var baseValue in definition.Base)
                {
                    var trait = DescribeBaseTrait(baseValue);
                    if (string.IsNullOrEmpty(trait) == false &&
                        traitTexts.Contains(trait) == false)
                    {
                        traitTexts.Add(trait);
                    }
                }
            }

            // Lead bonuses, then the base traits, then the
            // rest — both halves of the identity stay visible.
            texts.AddRange(bonusTexts.Take(3));
            texts.AddRange(traitTexts);
            texts.AddRange(bonusTexts.Skip(3));

            if (texts.Count == 0)
            {
                return null;
            }

            var shown = texts.Take(5).ToList();
            var result = string.Join(" | ", shown.ToArray());
            if (texts.Count > 5)
            {
                result += ", +" + (texts.Count - 5) + " more";
            }

            return result;
        }

        private static string DescribeBaseTrait(GearBaseValue baseValue)
        {
            var last = LastSegment(baseValue.Attribute);
            switch (last)
            {
                case "WeaponProjectilesPerShot":
                    return baseValue.Value == 1
                        ? null
                        : FormatCount(baseValue.Value) + " projectiles per shot";
                case "WeaponClipSize":
                    return FormatCount(baseValue.Value) + "-round magazine";
                case "WeaponFireInterval":
                    return baseValue.Value > 0
                        ? (1.0 / baseValue.Value).ToString("0.0", CultureInfo.InvariantCulture) + " shots/s"
                        : null;
                case "WeaponReloadSpeed":
                    return baseValue.Value.ToString("0.0", CultureInfo.InvariantCulture) + "s reload";
                case "WeaponShotCost":
                    return baseValue.Value == 1
                        ? null
                        : FormatCount(baseValue.Value) + " ammo per shot";
                default:
                    return null;
            }
        }

        private static string FormatCount(double value)
        {
            return value == Math.Floor(value)
                ? ((long)value).ToString(CultureInfo.InvariantCulture)
                : value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static readonly Dictionary<string, string> _ManufacturerTexts =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // What a manufacturer does: the signature traits its
        // weapon types carry (bonuses present across most of
        // the maker's types, at their typical value), plus
        // the maker-only part effects its name unlocks. The
        // maker's identity lives in its types in this data —
        // WT_Jakobs_Sniper carries the crit bonus — so the
        // signature is read from them, never invented.
        public static string DescribeManufacturerEffects(string path)
        {
            if (string.IsNullOrEmpty(path) == true || path == "None" ||
                path.IndexOf(".Manufacturers.", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return null;
            }

            var cacheKey = (GearStatsData.IsTps == true ? "TPS|" : "BL2|") + path;
            string cached;
            if (_ManufacturerTexts.TryGetValue(cacheKey, out cached) == true)
            {
                return cached;
            }

            GearStatsData.EnsureLoaded();
            var manu = LastSegment(path);

            var definitions = new List<GearDefinition>();
            foreach (var pair in GearStatsData.WeaponDefinitionsForCurrentGame)
            {
                if (PathHasToken(pair.Key, manu) == true)
                {
                    definitions.Add(pair.Value);
                }
            }

            foreach (var pair in GearStatsData.ItemDefinitionsForCurrentGame)
            {
                if (PathHasToken(pair.Key, manu) == true)
                {
                    definitions.Add(pair.Value);
                }
            }

            // Group bonuses by attribute+kind+slot; a signature
            // trait is one most of the maker's types carry.
            var groups = new Dictionary<string, List<double>>(StringComparer.Ordinal);
            var groupEffects = new Dictionary<string, GearEffect>(StringComparer.Ordinal);
            foreach (var definition in definitions)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var bonus in definition.Bonuses)
                {
                    var key = (bonus.Attribute ?? "") + "|" + (bonus.Type ?? "") + "|" + (bonus.Slot ?? "");
                    if (seen.Add(key) == false)
                    {
                        continue;
                    }

                    List<double> values;
                    if (groups.TryGetValue(key, out values) == false)
                    {
                        values = new List<double>();
                        groups[key] = values;
                        groupEffects[key] = bonus;
                    }

                    values.Add(bonus.Value);
                }
            }

            var threshold = definitions.Count >= 2
                ? Math.Max(2, (definitions.Count + 1) / 2)
                : 1;
            var traits = groups
                .Where(g => g.Value.Count >= threshold &&
                    IsAccuracyPool(groupEffects[g.Key].Attribute) == false)
                .OrderByDescending(g => groupEffects[g.Key].Type == "scale" ? 1 : 0)
                .ThenByDescending(g => Math.Abs(Median(g.Value)))
                .ThenByDescending(g => g.Value.Count)
                .Take(3)
                .Select(g =>
                {
                    var sample = groupEffects[g.Key];
                    var synthetic = new GearEffect()
                    {
                        Attribute = sample.Attribute,
                        Slot = sample.Slot,
                        Type = sample.Type,
                        Value = Median(g.Value),
                        LevelScaled = sample.LevelScaled,
                    };
                    return DescribeEffectPlain(synthetic, path);
                })
                .Where(s => string.IsNullOrEmpty(s) == false)
                .ToList();

            var makerParts = 0;
            foreach (var part in GearStatsData.PartsForCurrentGame)
            {
                if (part.Effects.Any(e =>
                        string.Equals(e.RestrictManu, manu, StringComparison.OrdinalIgnoreCase) == true) == true)
                {
                    makerParts++;
                }
            }

            if (makerParts > 0)
            {
                // Plain words (Terry, 1.4.3): "maker-only
                // effects on 21 parts" was jargon. What it
                // means: parts restricted to this maker carry
                // their bonus only on this maker's guns.
                traits.Add(manu + " parts only get their bonuses on " + manu + " guns");
            }

            var result = traits.Count == 0 ? null : string.Join(" | ", traits.ToArray());
            _ManufacturerTexts[cacheKey] = result;
            return result;
        }

        // Accuracy-pool values are plumbing (pool size/regen
        // absolutes), not identity — rows skip them so the
        // felt traits (crit, elemental, spread) lead.
        private static bool IsAccuracyPool(string attribute)
        {
            return string.IsNullOrEmpty(attribute) == false &&
                attribute.IndexOf("AccuracyResourcePool", StringComparison.Ordinal) >= 0;
        }

        private static bool PathHasToken(string path, string token)
        {
            var last = LastSegment(path);
            return last.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries)
                .Any(t => string.Equals(t, token, StringComparison.OrdinalIgnoreCase) == true);
        }

        private static double Median(List<double> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            var mid = sorted.Count / 2;
            return sorted.Count % 2 == 1
                ? sorted[mid]
                : (sorted[mid - 1] + sorted[mid]) / 2.0;
        }

        private static string DescribeClassModPart(ClassModPart part)
        {
            if (part == null)
            {
                return null;
            }

            if (part.Kind == "spec")
            {
                var bits = new List<string>();
                foreach (var pair in part.Increases)
                {
                    if (pair.Value != 0)
                    {
                        bits.Add("skill " + pair.Key + " " + Signed(pair.Value));
                    }
                }

                return bits.Count == 0 ? "no stat changes" : string.Join(" | ", bits.ToArray());
            }

            if (part.Activated == false || part.Increase == 0)
            {
                return "no stat changes";
            }

            var label = part.Slot == "StatPenalty" ? "penalty stat" : "stat";
            return label + " " + Signed(part.Increase) + " grades";
        }

        private static string DescribeEffectPlain(GearEffect effect, string partPath)
        {
            string text = null;
            switch (effect.Type)
            {
                case "grade":
                    text = DescribeGradeEffect(effect, partPath);
                    break;
                case "scale":
                case "norm-pre-add":
                    text = DescribeScaleEffect(effect);
                    break;
                case "pre-add":
                case "post-add":
                    text = DescribeAddEffect(effect);
                    break;
                default:
                    return null;
            }

            if (text == null)
            {
                return null;
            }

            if (effect.RestrictZoom == true)
            {
                text += " (while zoomed)";
            }

            if (string.IsNullOrEmpty(effect.RestrictManu) == false)
            {
                var manu = effect.RestrictManu;
                // TPS presents Bandit as Scav (the dataset keeps
                // the asset segment name).
                if (manu == "Bandit" &&
                    GearStatsData.TpsPartPaths.Contains(partPath) == true)
                {
                    manu = "Scav";
                }
                else if (manu == "Hyperion_Old")
                {
                    manu = "Old Hyperion";
                }

                text += " (on " + manu + ")";
            }

            return text;
        }

        private static string DescribeGradeEffect(GearEffect effect, string partPath)
        {
            var slot = effect.Slot;
            var grades = effect.Value;
            if (string.IsNullOrEmpty(slot) == true || grades == 0)
            {
                return null;
            }

            switch (slot)
            {
                case "WeaponDamage":
                    return "Damage " + Percent(0.03 * grades);
                case "WeaponFireRate":
                    return "Fire rate " + Percent(IntervalToRate(-0.03 * grades));
                case "WeaponMagSize":
                    return "Magazine size " + Percent(0.05 * grades);
                case "WeaponReloadSpeed":
                    return "Reload time " + Percent(-0.05 * grades);
                case "WeaponSpread":
                    return "Spread " + Percent(-0.05 * grades);
                case "WeaponAccuracyImpulse":
                    return "Accuracy impulse " + Percent(0.05 * grades);
                case "WeaponBurstImpulse":
                    return "Burst impulse " + Percent(-0.05 * grades);
                case "AccuracyMax":
                    return "Max accuracy " + Percent(0.05 * grades);
                case "AccuracyMin":
                    return "Min accuracy " + Percent(0.05 * grades);
                case "AccuracyRegen":
                    return "Accuracy regen " + Percent(0.05 * grades);
                case "WeaponZoomFOV":
                    return "Zoom " + Percent(0.13 * grades);
                case "WeaponRocketSpeed":
                    return "Projectile speed " + Percent(0.4 * grades);
                case "ContinuousDamageScaleMax":
                    return "Continuous damage cap " + Percent(0.05 * grades);
                case "ProjectilesPerShot":
                    return "Projectiles " + Signed(grades);
                case "ShotCost":
                    return "Ammo per shot " + Percent(-0.05 * grades);
                case "WeaponBurstInterval":
                    return "Burst interval " + Percent(-0.05 * grades);
                case "WeaponFireInterval":
                    return "Fire rate " + Percent(IntervalToRate(-0.05 * grades));
                case "AccuracyOnIdleRegen":
                    return "Accuracy regen " + Percent(-0.05 * grades);
                case "Capacity":
                    return "Capacity " + Percent(0.03 * grades);
                case "RechargeRate":
                    return "Recharge rate " + Percent(0.03 * grades);
                case "RechargeDelay":
                    return "Recharge delay " + Percent(-0.04 * grades);
                case "Damage":
                    return "Grenade damage " + Percent(0.03 * grades);
                case "ChildCount":
                    return "Child grenades " + Signed(grades);
                case "FuseTime":
                    return "Fuse time " + Signed(0.6 * grades) + "s";
                case "DamageRadius":
                    return "Blast radius " + Signed(120 * grades);
                case "FireResist":
                case "FireDamageResist":
                    return grades > 0 ? "fire resistance" : "fire weakness";
                case "ShockResist":
                case "ShockDamageResist":
                    return grades > 0 ? "shock resistance" : "shock weakness";
                case "CorrosiveResist":
                case "CorrosiveDamageResist":
                    return grades > 0 ? "corrosive resistance" : "corrosive weakness";
                case "SlagDamageResist":
                    return grades > 0 ? "slag resistance" : "slag weakness";
                case "ExplosiveDamageResist":
                case "ExplosiveDamageResistance":
                    return grades > 0 ? "explosive resistance" : "explosive weakness";
                case "CorrosiveImpactResistance":
                case "CorrosivePassiveResistance":
                    return grades > 0 ? "corrosive resistance" : "corrosive weakness";
                case "IncendiaryImpactResistance":
                case "IncendiaryPassiveResistance":
                    return grades > 0 ? "fire resistance" : "fire weakness";
                case "ShockImpactResistance":
                case "ShockPassiveResistance":
                    return grades > 0 ? "shock resistance" : "shock weakness";
                case "NormalDamageResist":
                    return grades > 0 ? "bullet resistance" : "bullet weakness";
                case "IceResist":
                    return grades > 0 ? "cryo resistance" : "cryo weakness";
                case "OxygenDamage":
                    return "Oxygen damage " + Percent(0.03 * grades);
                case "Special01":
                case "Special02":
                case "Special03":
                case "Special04":
                    return DescribeSpecialGrade(slot, grades, partPath);
                default:
                    if (slot.StartsWith("StatusEffectChanceModifier", StringComparison.Ordinal) == true)
                    {
                        return "Elemental chance " + Percent(0.13 * grades);
                    }

                    if (slot.StartsWith("StatusEffectDamage", StringComparison.Ordinal) == true)
                    {
                        return "Elemental damage " + Signed(grades) + " grades (level-scaled)";
                    }

                    if (slot.StartsWith("Is", StringComparison.Ordinal) == true)
                    {
                        return null;
                    }

                    return slot + " " + Signed(grades) + " grades";
            }
        }

        // Shield "Special" grade slots mean different things per
        // shield family; the part's own name usually carries the
        // family (Roid, Nova, Spike, Booster...). Per-grade
        // values are the modal ones from the item definitions.
        // A generic Body/Battery/Capacitor part keeps the honest
        // "special effect" wording — its special depends on the
        // shield it lands in.
        private static string DescribeSpecialGrade(string slot, double grades, string partPath)
        {
            var name = LastSegment(partPath ?? "");
            var slotNumber = slot.Substring("Special".Length);
            if (name.IndexOf("Roid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Pun-chee", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Order", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return slotNumber == "02"
                    ? "booster drop chance " + Percent(0.00275 * grades)
                    : "roid melee damage " + Percent(0.64 * grades);
            }

            if (name.IndexOf("Nova", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Singularity", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return slotNumber == "01"
                    ? "nova damage " + Signed(4.4 * grades) + " (level-scaled)"
                    : "nova size " + Signed(28 * grades);
            }

            if (name.IndexOf("Spike", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "spike damage " + Signed(1.6 * grades) + " (level-scaled)";
            }

            if (name.IndexOf("Booster", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "booster drop chance " + Percent(0.00275 * grades);
            }

            if (name.IndexOf("Sponge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Absorb", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return slotNumber == "01"
                    ? "ammo absorb chance " + Percent(0.008 * grades)
                    : "absorbed damage negated " + Percent(0.01 * grades);
            }

            if (name.IndexOf("Amp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Bee", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "amp shot damage " + Percent(0.76 * grades);
            }

            if (name.IndexOf("Antagonist", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Reflect", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "reflected bullet damage " + Percent(0.2 * grades);
            }

            if (name.IndexOf("Buckler", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Turtle", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "max health " + Signed(0.72 * grades) + " (level-scaled)";
            }

            if (name.IndexOf("Anshin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Adaptive", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "max health " + Signed(0.72 * grades) + " (level-scaled)";
            }

            if (name.IndexOf("Chimera", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "elemental resistance " + Percent(0.013 * grades);
            }

            return "special effect " + Signed(grades) + " grades";
        }

        private static string DescribeScaleEffect(GearEffect effect)
        {
            var target = FriendlyAttribute(effect.Attribute, effect.Slot);
            if (target == null)
            {
                return null;
            }

            var last = LastSegment(effect.Attribute);
            if (last == "WeaponFireInterval")
            {
                return "Fire rate " + Percent(IntervalToRate(effect.Value));
            }

            return target + " " + Percent(effect.Value);
        }

        private static string DescribeAddEffect(GearEffect effect)
        {
            var target = FriendlyAttribute(effect.Attribute, effect.Slot);
            if (target == null)
            {
                return null;
            }

            var last = LastSegment(effect.Attribute);
            switch (last)
            {
                // Fractions the player reads as percents.
                case "InstigatedMeleeDamageModifier":
                case "PlayerCriticalHitBonus":
                case "WeaponBaseStatusEffectChanceModifier":
                case "WeaponStatusEffectChanceModifier":
                case "PercentChanceInstigatedBulletDmgIgnoresShields":
                case "PlayerConvertDamageToHealingPercent":
                case "BulletReflectionOffSelfChance":
                case "WeaponExtraShotChance":
                case "ReceivedMeleeDamageModifier":
                case "FootSpeed":
                case "WeaponProjectileSpeedMultiplier":
                case "BulletReflectionOffEnemyChance":
                case "BulletRicochetTowardsEnemyChance":
                case "BulletReflectedOffEnemyDamageScale":
                case "BulletRicochetedTowardsEnemyDamageScale":
                case "InstigatedGrenadeDamageModifier":
                case "PlayerAirborneTargetBonus":
                case "VacuumStatusEffectDamageModifier":
                case "GearDrops_CommonWeightModifier":
                case "GearDrops_RareWeightModifier":
                    return target + " " + Percent(effect.Value);
                case "ExperiencePointsFromCombatScale":
                    // Fast Learner: XP scale grows with player
                    // level (0.1% per level), not a flat bonus.
                    return "Combat XP +0.1% per level";
                case "WeaponFireInterval":
                    return "Fire interval " + Signed(effect.Value) + "s";
                case "WeaponReloadSpeed":
                    return "Reload time " + Signed(effect.Value) + "s";
                case "FuseTime":
                    return "Fuse time " + Signed(effect.Value) + "s";
                default:
                    var text = target + " " + Signed(effect.Value);
                    if (effect.LevelScaled == true)
                    {
                        text += " (level-scaled)";
                    }

                    return text;
            }
        }

        // Interval scale -> the fire-rate percent it produces:
        // interval x0.82 is rate +22%.
        private static double IntervalToRate(double intervalScale)
        {
            var factor = 1 + intervalScale;
            if (factor <= 0)
            {
                return 0;
            }

            return 1 / factor - 1;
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
                case "PercentChanceInstigatedBulletDmgIgnoresShields":
                    return "Shield-piercing chance";
                case "PlayerConvertDamageToHealingPercent":
                    return "Damage converted to health";
                case "BulletReflectionOffSelfChance":
                    return "Bullet reflection chance";
                case "WeaponExtraShotChance":
                    return "Extra shot chance";
                case "ReceivedMeleeDamageModifier":
                    return "Melee damage taken";
                case "FootSpeed":
                    return "Move speed";
                case "WeaponMeleeDamage":
                    return "Melee damage";
                case "WeaponBulletSpeed":
                    return "Bullet speed";
                case "WeaponAdditionalRicochets":
                    return "Ricochets";
                case "WeaponAutomaticBurstCount":
                    return "Burst count";
                case "WeaponBarrelSpinUpDuration":
                    return "Spin-up time";
                case "WeaponBarrelSpinDownDuration":
                    return "Spin-down time";
                case "WeaponEquipTime":
                    return "Equip time";
                case "WeaponPutDownTime":
                    return "Put-down time";
                case "WeaponBurstInterval":
                    return "Burst interval";
                case "WeaponBurstShotAccuracyImpulseScale":
                    return "Burst impulse";
                case "Ammo_Patrol_SMG_RegenerationRate":
                    return "SMG ammo regen";
                case "Ammo_Rocket_Launcher_RegenerationRate":
                    return "Rocket ammo regen";
                case "BaseArmor":
                    return "Armor";
                case "CorrosiveImpactDamageModifier":
                    return "Corrosive damage taken";
                case "IncendiaryImpactDamageModifier":
                    return "Fire damage taken";
                case "ShockImpactDamageModifier":
                    return "Shock damage taken";
                case "CorrosiveStatusEffectDamageModifier":
                    return "Corrosive damage";
                case "IncendiaryStatusEffectDamageModifier":
                    return "Fire damage";
                case "ShockStatusEffectDamageModifier":
                    return "Shock damage";
                case "ContinuousDamage_MaxValue":
                    return "Continuous damage cap";
                case "WeaponContinuousDamageScale":
                    return "Continuous damage";
                case "ContinuousDamage_OnIdleRegenerationDelay":
                    return "Continuous damage reset delay";
                case "ExperiencePointsFromCombatScale":
                    return "Combat XP";
                case "InstigatedGrenadeDamageModifier":
                    return "Grenade damage";
                case "PlayerAirborneTargetBonus":
                    return "Airborne damage bonus";
                case "BulletReflectionOffEnemyChance":
                    return "Bullet reflection chance";
                case "BulletRicochetTowardsEnemyChance":
                    return "Ricochet chance";
                case "BulletReflectedOffEnemyDamageScale":
                    return "Reflected bullet damage";
                case "BulletRicochetedTowardsEnemyDamageScale":
                    return "Ricochet damage";
                case "GearDrops_CommonWeightModifier":
                    return "Common loot drops";
                case "GearDrops_RareWeightModifier":
                    return "Rare loot drops";
                case "Attribute_Oxygenator_OxygenSteal":
                    return "Oxygen steal";
                case "VacuumStatusEffectDamageModifier":
                    return "Vacuum elemental damage";
                case "ShieldMaxValue_Player":
                    return "Capacity";
                case "Des_Glitch_Amp_Weight":
                    return "Glitch (Amp) weight";
                case "Des_Glitch_Loop_Weight":
                    return "Glitch (Loop) weight";
                case "Des_Glitch_Multishot_Weight":
                    return "Glitch (Multishot) weight";
                case "Des_Glitch_Overload_Weight":
                    return "Glitch (Overload) weight";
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
