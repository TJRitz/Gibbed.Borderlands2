// Borderlands 1 part data (TJRitz fork, BL1 phase 1).
//
// Loads the embedded BL1 manifest tables (1,785 entries built
// Dec 3 from game-package dumps + sample verification; every
// part reference in 12 real saves resolves). BL1 parts are
// string paths; display names come from each entry's partName.
// Picker pools are per canonical slot and deliberately NOT
// filtered by weapon type: BL1 part pools cross types (a
// sample-proven manifest finding), so hard-filtering would
// hide legal parts. The deleted-slot placeholder parts are
// hidden from pickers.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;

namespace Gibbed.Borderlands2.GameInfo.Bl1
{
    public sealed class Bl1PartEntry
    {
        // Properties, not fields: the part pickers bind
        // DisplayMemberPath/SelectedValuePath to PartName/Path,
        // and WPF binding cannot see plain fields — with fields
        // every picker row rendered blank (Terry's #387 test).
        public string Path { get; set; }
        public string Kind { get; set; }
        public string Slot { get; set; }        // canonical slot (see Bl1Data.CanonicalSlot)
        public string PartName { get; set; }    // display name when the table carries one
        // Picker text: PartName, disambiguated with the part's
        // own name when several parts share one PartName
        // ("Explosive" alone names eleven different parts), so
        // no picker row is blank or indistinguishable.
        public string DisplayName { get; set; }
        // Plain-words stat effects from the part's attribute
        // modifiers ("+15% damage, much faster fire"), shown
        // after the name in the pickers so a row says what
        // the part DOES (Terry, 2026-12-04: "action1..5 —
        // make them say what the action does"). Null when
        // the part carries no stat modifiers.
        public string Effects { get; set; }
        public string Manufacturer { get; set; }
        public bool SampleVerified { get; set; }
        // Parsed numeric attribute modifiers (leading number
        // of each prop), kept for the stat card's combined
        // totals. Null when the part carries none.
        public Dictionary<string, double> Modifiers { get; set; }
        // The part's Description prop — BL1 red text lives
        // here on title/prefix parts.
        public string Description { get; set; }
        // Class-mod skill text (SkillName/SkillDescription),
        // combined for the stat card.
        public string SkillText { get; set; }
    }

    // One row of the BL1 stat card. Properties, not fields —
    // the card binds these and WPF ignores fields.
    public sealed class Bl1StatLine
    {
        public string Label { get; set; }
        public string Value { get; set; }
        public string Detail { get; set; }
    }

    public static class Bl1Data
    {
        private static readonly object _Lock = new object();
        private static Dictionary<string, Bl1PartEntry> _ByPath;
        private static List<Bl1PartEntry> _WeaponParts;
        private static List<Bl1PartEntry> _ItemParts;
        private static List<Bl1PartEntry> _Grades;
        private static List<Bl1PartEntry> _Manufacturers;

        public static readonly string[] WeaponSlotNames =
        {
            "Grade", "Manufacturer", "Type", "Body", "Grip", "Magazine",
            "Barrel", "Sight", "Stock", "Action", "Accessory", "Material",
            "Prefix", "Title",
        };

        public static readonly string[] ItemSlotNames =
        {
            "Grade", "Type", "Body", "LeftSide", "RightSide", "Material",
            "Manufacturer", "Prefix", "Title",
        };

        // The four BL1 classes (paths as stored; case varies in
        // real saves, matching is case-insensitive).
        public static readonly KeyValuePair<string, string>[] PlayerClasses =
        {
            new KeyValuePair<string, string>("gd_Roland.Character.CharacterClass_Roland", "Roland (Soldier)"),
            new KeyValuePair<string, string>("gd_mordecai.Character.CharacterClass_Mordecai", "Mordecai (Hunter)"),
            new KeyValuePair<string, string>("gd_Brick.Character.CharacterClass_Brick", "Brick (Berserker)"),
            new KeyValuePair<string, string>("gd_lilith.Character.CharacterClass_Lilith", "Lilith (Siren)"),
        };

        // The four classes as New-character menu entries (the
        // shell's New dropdown binds PlayerClassDefinition).
        private static PlayerClassDefinition[] _NewCharacterClasses;

        public static PlayerClassDefinition[] NewCharacterClasses
        {
            get
            {
                if (_NewCharacterClasses == null)
                {
                    var list = new List<PlayerClassDefinition>();
                    var order = 0;
                    foreach (var pair in PlayerClasses)
                    {
                        list.Add(new PlayerClassDefinition
                        {
                            ResourcePath = pair.Key,
                            Name = pair.Value,
                            Class = pair.Value,
                            SortOrder = order++,
                        });
                    }

                    _NewCharacterClasses = list.ToArray();
                }

                return _NewCharacterClasses;
            }
        }

        public static string ClassDisplayName(string classPath)
        {
            foreach (var pair in PlayerClasses)
            {
                if (string.Equals(pair.Key, classPath, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return pair.Value;
                }
            }

            return classPath ?? string.Empty;
        }

        public static Bl1PartEntry Lookup(string path)
        {
            EnsureLoaded();
            if (path == null)
            {
                return null;
            }

            Bl1PartEntry entry;
            return _ByPath.TryGetValue(path, out entry) == true ? entry : null;
        }

        public static string PartDisplayName(string path)
        {
            var entry = Lookup(path);
            if (entry != null && string.IsNullOrEmpty(entry.PartName) == false)
            {
                return entry.PartName;
            }

            return PrettifyPath(path);
        }

        public static string ManufacturerDisplayName(string path)
        {
            var entry = Lookup(path);
            if (entry != null && string.IsNullOrEmpty(entry.Manufacturer) == false)
            {
                return entry.Manufacturer;
            }

            return PartDisplayName(path);
        }

        // BL1 naming: [Prefix] + [Title]; the title carries the
        // base name ("Repeater") or a unique name ("Equalizer").
        public static string ObjectDisplayName(string prefixPath, string titlePath, string typePath)
        {
            var title = PartDisplayName(titlePath);
            var prefix = IsNone(prefixPath) == true ? null : PartDisplayName(prefixPath);
            if (string.IsNullOrEmpty(title) == false && title != "None")
            {
                return string.IsNullOrEmpty(prefix) == true ? title : prefix + " " + title;
            }

            return PartDisplayName(typePath);
        }

        public static bool IsNone(string path)
        {
            return string.IsNullOrEmpty(path) == true ||
                   string.Equals(path, "None", StringComparison.OrdinalIgnoreCase) == true;
        }

        public static string PrettifyPath(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return string.Empty;
            }

            var last = path;
            var dot = path.LastIndexOf('.');
            if (dot >= 0 && dot + 1 < path.Length)
            {
                last = path.Substring(dot + 1);
            }

            return last.Replace('_', ' ');
        }

        // Picker pool for one canonical slot. Includes "None"
        // first (a literal legal value in BL1 part strings).
        public static List<Bl1PartEntry> PartsForSlot(string slotName, bool isWeapon)
        {
            EnsureLoaded();
            var canonical = CanonicalSlotName(slotName);
            var pool = new List<Bl1PartEntry>();
            if (canonical == "grade")
            {
                // The grades table's slot field is a category
                // (weapons/gear/startergear/...), not the grade
                // slot — filtering on it hid 83 of 89 grades
                // (Terry, 2026-12-04). The whole table is the
                // grade pool, plus the stock/custom definitions
                // (CustomWeap_*/CustomItem_*), which real saves
                // carry in the grade slot.
                pool.AddRange(_Grades);
                var stockSource = isWeapon == true ? _WeaponParts : _ItemParts;
                foreach (var entry in stockSource)
                {
                    if (entry.Slot == "grade")
                    {
                        pool.Add(entry);
                    }
                }
            }
            else
            {
                var source = canonical == "manufacturer" ? _Manufacturers
                    : isWeapon == true ? _WeaponParts
                    : _ItemParts;
                foreach (var entry in source)
                {
                    if (entry.Slot == canonical)
                    {
                        pool.Add(entry);
                    }
                }
            }

            pool.Sort((a, b) => string.Compare(
                a.DisplayName ?? a.PartName ?? a.Path,
                b.DisplayName ?? b.PartName ?? b.Path,
                StringComparison.OrdinalIgnoreCase));
            return pool;
        }

        private static string CanonicalSlotName(string slotName)
        {
            switch (slotName)
            {
                case "LeftSide": return "leftside";
                case "RightSide": return "rightside";
                default: return slotName.ToLowerInvariant();
            }
        }

        private static void EnsureLoaded()
        {
            if (_ByPath != null)
            {
                return;
            }

            lock (_Lock)
            {
                if (_ByPath != null)
                {
                    return;
                }

                _ByPath = new Dictionary<string, Bl1PartEntry>(StringComparer.OrdinalIgnoreCase);
                _WeaponParts = LoadTable("weapon-parts");
                _ItemParts = LoadTable("item-parts");
                _Grades = LoadTable("grades");
                _Manufacturers = LoadTable("manufacturers");
                // Stock/custom weapon definitions ride in the
                // weapon parts list: saves carry them in the
                // grade slot (one BSG entry is a prefix), and
                // CanonicalSlot maps them there.
                _WeaponParts.AddRange(LoadTable("stock-and-custom-weapons"));
                _ItemParts.AddRange(LoadTable("other-parts"));
                BuildDisplayNames();
            }
        }

        private static List<Bl1PartEntry> LoadTable(string name)
        {
            var list = new List<Bl1PartEntry>();
            var resource = "Gibbed.Borderlands2.GameInfo.Resources.Bl1." + name + ".json";
            var assembly = Assembly.GetExecutingAssembly();
            using (var stream = assembly.GetManifestResourceStream(resource))
            {
                if (stream == null)
                {
                    return list;
                }

                using (var reader = new StreamReader(stream))
                {
                    var root = JObject.Parse(reader.ReadToEnd());
                    foreach (var property in root.Properties())
                    {
                        var obj = property.Value as JObject;
                        if (obj == null)
                        {
                            continue;
                        }

                        var entry = new Bl1PartEntry
                        {
                            Path = (string)obj["path"] ?? property.Name,
                            Kind = (string)obj["kind"],
                            PartName = (string)obj["partName"],
                            Manufacturer = (string)obj["manufacturer"],
                            SampleVerified = (string)obj["provenance"] == "sample-verified",
                        };
                        entry.Slot = CanonicalSlot((string)obj["slot"], entry.Path, entry.Kind);
                        entry.Effects = DescribeEffects(obj["props"] as JObject, entry.Slot);
                        entry.Modifiers = ParseModifiers(obj["props"] as JObject);
                        var props = obj["props"] as JObject;
                        if (props != null)
                        {
                            entry.Description = (string)props["Description"];
                            var skillName = (string)props["SkillName"];
                            var skillDesc = (string)props["SkillDescription"];
                            entry.SkillText = string.IsNullOrEmpty(skillName) == true
                                ? skillDesc
                                : string.IsNullOrEmpty(skillDesc) == true
                                    ? skillName
                                    : skillName + " — " + skillDesc;
                        }

                        // Picker rows bind the part name directly; a
                        // table entry without one rendered as a
                        // blank row (Terry, 2026-12-04: Type /
                        // Barrel / Sight / Stock / Accessory /
                        // Material looked missing). Some entries
                        // carry a junk fragment instead ("-B",
                        // " U", ".99" — material-name scraps from
                        // the dumps), which reads as blank too.
                        // Fall back to the prettified path so
                        // every row shows real text.
                        if (IsJunkPartName(entry.PartName) == true)
                        {
                            entry.PartName = PrettifyPath(entry.Path);
                        }

                        if (entry.Slot == "deleted")
                        {
                            continue;
                        }

                        list.Add(entry);
                        if (_ByPath.ContainsKey(entry.Path) == false)
                        {
                            _ByPath.Add(entry.Path, entry);
                        }
                    }
                }
            }

            return list;
        }

        // A part name is junk when it carries no readable
        // text: empty, a single letter, or starting with
        // punctuation ("-B", ".N", "/V3"). Real BL1 part codes
        // ("CR", "HVY", "100") start with a letter or digit
        // and run at least two characters.
        private static bool IsJunkPartName(string partName)
        {
            if (string.IsNullOrEmpty(partName) == true)
            {
                return true;
            }

            var trimmed = partName.Trim();
            if (trimmed.Length < 2)
            {
                return true;
            }

            return char.IsLetterOrDigit(trimmed[0]) == false;
        }

        // Picker display names: the part name, plus the
        // part's own prettified tail when the name is shared
        // by several parts ("Explosive" x11, "100" x7), so
        // every row is identifiable. PartName itself stays
        // raw for object naming (prefix + title).
        private static void BuildDisplayNames()
        {
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in _ByPath.Values)
            {
                int count;
                counts.TryGetValue(entry.PartName ?? string.Empty, out count);
                counts[entry.PartName ?? string.Empty] = count + 1;
            }

            foreach (var entry in _ByPath.Values)
            {
                int count;
                counts.TryGetValue(entry.PartName ?? string.Empty, out count);
                var name = count > 1
                    ? entry.PartName + " · " + FamilyName(entry.Path) + " " + PrettifyPath(entry.Path)
                    : entry.PartName;
                entry.DisplayName = string.IsNullOrEmpty(entry.Effects) == true
                    ? name
                    : name + " — " + entry.Effects;
            }
        }

        // Plain-words stat effects from a part's attribute
        // modifiers. BL1 modifiers are additive on attribute
        // values where LOWER is better for fire interval,
        // spread, accuracy and reload time — the wording
        // follows the player-facing direction ("faster
        // fire", "tighter spread"), never the raw sign.
        // Unparseable values (dump scraps) are skipped, and
        // the list caps at four effects plus rarity so rows
        // stay readable.
        private static string DescribeEffects(JObject props, string slot)
        {
            if (props == null)
            {
                return null;
            }

            var effects = new List<string>();

            double value;
            if (TryProp(props, "WeaponDamage", out value) == true && value != 0)
            {
                effects.Add(Percent(value) + " damage");
            }

            if (TryProp(props, "WeaponFireRate", out value) == true && value != 0)
            {
                effects.Add(Magnitude(value, 0.1, 0.25) +
                            (value < 0 ? "faster fire" : "slower fire"));
            }

            if (TryProp(props, "WeaponProjectiles", out value) == true ||
                TryProp(props, "ProjectilesPerShot", out value) == true)
            {
                var count = (int)Math.Round(value);
                if (count >= 1)
                {
                    effects.Add("+" + count + (count == 1 ? " projectile" : " projectiles"));
                }
                else if (count <= -1)
                {
                    effects.Add(count + " projectiles");
                }
            }

            if (TryProp(props, "WeaponBurstCount", out value) == true && value != 0)
            {
                var count = (int)Math.Round(value);
                if (count != 0)
                {
                    effects.Add("burst " + (count > 0 ? "+" : string.Empty) + count);
                }
            }

            if (TryProp(props, "WeaponSpread", out value) == true ||
                TryProp(props, "Spread", out value) == true)
            {
                if (value != 0)
                {
                    effects.Add(Magnitude(value, 0.5, 1.5) +
                                (value < 0 ? "tighter spread" : "more spread"));
                }
            }

            if (TryProp(props, "WeaponPerShotAccuracyImpulse", out value) == true ||
                TryProp(props, "PerShotAccuracyImpulse", out value) == true ||
                TryProp(props, "CardWeaponPerShotAccuracyImpulse", out value) == true)
            {
                if (value != 0)
                {
                    effects.Add(Magnitude(value, 0.15, 0.4) +
                                (value < 0 ? "less spread per shot" : "more spread per shot"));
                }
            }

            if (TryProp(props, "MinAccuracy", out value) == true && value != 0)
            {
                effects.Add(Magnitude(value, 0.3, 1.0) +
                            (value < 0 ? "tighter accuracy" : "looser accuracy"));
            }

            if (TryProp(props, "MaxAccuracy", out value) == true && value != 0)
            {
                effects.Add(Magnitude(value, 0.3, 1.0) +
                            (value < 0 ? "tighter max accuracy" : "looser max accuracy"));
            }

            if (TryProp(props, "ZoomMinAccuracy", out value) == true ||
                TryProp(props, "ZoomMaxAccuracy", out value) == true ||
                TryProp(props, "ZoomAccuracyImpuse", out value) == true)
            {
                if (value != 0)
                {
                    effects.Add(value < 0 ? "tighter zoom accuracy" : "looser zoom accuracy");
                }
            }

            if (TryProp(props, "WeaponReloadSpeed", out value) == true ||
                TryProp(props, "ReloadTime", out value) == true)
            {
                if (value != 0)
                {
                    effects.Add(Magnitude(value, 0.15, 0.4) +
                                (value < 0 ? "faster reload" : "slower reload"));
                }
            }

            if (TryProp(props, "WeaponClipSize", out value) == true ||
                TryProp(props, "ClipSize", out value) == true)
            {
                if (Math.Abs(value) >= 1)
                {
                    var count = (int)Math.Round(value);
                    effects.Add((count > 0 ? "+" : string.Empty) + count + " magazine");
                }
                else if (value != 0)
                {
                    effects.Add(Percent(value) + " magazine");
                }
            }

            if (TryProp(props, "TechLevelIncrease", out value) == true &&
                value != 0 && Math.Abs(value) < 100)
            {
                var count = (int)Math.Round(value);
                effects.Add((count > 0 ? "+" : string.Empty) + count + " tech level");
            }

            if (TryProp(props, "WeaponCritBonus", out value) == true && value != 0)
            {
                effects.Add(Percent(value) + " crit bonus");
            }

            if (TryProp(props, "WeaponKnockback", out value) == true && value != 0)
            {
                effects.Add(value > 0 ? "more knockback" : "less knockback");
            }

            if (TryProp(props, "ShotCost", out value) == true && value != 0)
            {
                var count = (int)Math.Round(value);
                if (count != 0)
                {
                    effects.Add((count > 0 ? "+" : string.Empty) + count + " ammo per shot");
                }
            }

            if (effects.Count > 4)
            {
                effects = effects.GetRange(0, 4);
            }

            if (TryProp(props, "Rarity", out value) == true && value > 0)
            {
                effects.Add("rarity +" + (int)Math.Round(value));
            }

            if (effects.Count == 0)
            {
                // The action slot's baseline part carries no
                // modifiers at all — say so instead of leaving
                // a bare "action1".
                return slot == "action" ? "standard, no stat change" : null;
            }

            return string.Join(", ", effects.ToArray());
        }

        private static Dictionary<string, double> ParseModifiers(JObject props)
        {
            if (props == null)
            {
                return null;
            }

            Dictionary<string, double> modifiers = null;
            foreach (var property in props.Properties())
            {
                double value;
                if (TryProp(props, property.Name, out value) == true)
                {
                    if (modifiers == null)
                    {
                        modifiers = new Dictionary<string, double>();
                    }

                    modifiers[property.Name] = value;
                }
            }

            return modifiers;
        }

        // Modifier keys that are bookkeeping, not stats:
        // rarity feeds the rarity color, cash values feed
        // price, part numbers feed naming. Material grade
        // curves ("Pangolin(0)" etc.) are lookup tables, not
        // modifiers — showing them raw would mislead.
        private static bool IsBookkeepingKey(string key)
        {
            switch (key)
            {
                case "Rarity":
                case "BaseRarity":
                case "CashValueModifier":
                case "BaseCashValueModifier":
                case "PartNumberAddend":
                    return true;
                default:
                    return key.IndexOf('(') >= 0;
            }
        }

        // The BL1 stat card (Terry, 2026-12-04): every part's
        // modifiers combined into one readout. Borderlands 1
        // keeps base stats in the weapon type definitions,
        // which the manifest tables do not carry — so the
        // card honestly totals what the PARTS add (the same
        // numbers the picker rows describe, summed) instead
        // of inventing final card numbers. Summing follows
        // DescribeEffects' per-attribute handling so a part
        // row and the card never disagree about direction.
        public static List<Bl1StatLine> StatCardFor(string[] partPaths, bool isWeapon)
        {
            EnsureLoaded();
            var totals = new Dictionary<string, double>();
            var descriptions = new List<string>();
            var skillTexts = new List<string>();
            var unknown = 0;
            if (partPaths != null)
            {
                foreach (var path in partPaths)
                {
                    if (IsNone(path) == true)
                    {
                        continue;
                    }

                    var entry = Lookup(path);
                    if (entry == null)
                    {
                        unknown++;
                        continue;
                    }

                    if (entry.Modifiers != null)
                    {
                        foreach (var pair in entry.Modifiers)
                        {
                            if (IsBookkeepingKey(pair.Key) == true)
                            {
                                continue;
                            }

                            double current;
                            totals.TryGetValue(pair.Key, out current);
                            totals[pair.Key] = current + pair.Value;
                        }
                    }

                    if (string.IsNullOrEmpty(entry.Description) == false &&
                        descriptions.Contains(entry.Description) == false)
                    {
                        descriptions.Add(entry.Description);
                    }

                    if (string.IsNullOrEmpty(entry.SkillText) == false &&
                        skillTexts.Contains(entry.SkillText) == false)
                    {
                        skillTexts.Add(entry.SkillText);
                    }
                }
            }

            var lines = new List<Bl1StatLine>();
            var handled = new HashSet<string>();

            double Sum(params string[] keys)
            {
                var sum = 0.0;
                foreach (var key in keys)
                {
                    handled.Add(key);
                    double value;
                    if (totals.TryGetValue(key, out value) == true)
                    {
                        sum += value;
                    }
                }

                return sum;
            }

            void PercentLine(string label, double value, string detail)
            {
                if (value != 0)
                {
                    lines.Add(new Bl1StatLine
                    {
                        Label = label,
                        Value = Percent(value),
                        Detail = detail,
                    });
                }
            }

            void RateLine(string label, double value, string faster, string slower)
            {
                if (value != 0)
                {
                    var pct = (int)Math.Round(Math.Abs(value) * 100);
                    lines.Add(new Bl1StatLine
                    {
                        Label = label,
                        Value = pct + "% " + (value < 0 ? faster : slower),
                        Detail = "combined from parts",
                    });
                }
            }

            void CountLine(string label, double value, string suffix)
            {
                var count = (int)Math.Round(value);
                if (count != 0)
                {
                    lines.Add(new Bl1StatLine
                    {
                        Label = label,
                        Value = (count > 0 ? "+" : string.Empty) + count + suffix,
                        Detail = "combined from parts",
                    });
                }
            }

            if (isWeapon == true)
            {
                PercentLine("Damage", Sum("WeaponDamage"), "combined from parts");
                RateLine("Fire Rate", Sum("WeaponFireRate", "FireRate"), "faster", "slower");
                CountLine("Projectiles", Sum("WeaponProjectiles", "ProjectilesPerShot"), " per shot");
                CountLine("Burst", Sum("WeaponBurstCount"), " per burst");
                RateLine("Accuracy", Sum("MinAccuracy", "MaxAccuracy"), "tighter", "looser");
                RateLine("Spread", Sum("WeaponSpread", "Spread"), "tighter", "wider");
                RateLine(
                    "Spread per shot",
                    Sum("WeaponPerShotAccuracyImpulse", "PerShotAccuracyImpulse", "CardWeaponPerShotAccuracyImpulse"),
                    "tighter", "wider");
                RateLine("Zoom accuracy", Sum("ZoomMinAccuracy", "ZoomMaxAccuracy", "ZoomAccuracyImpuse"), "tighter", "looser");
                RateLine("Reload", Sum("WeaponReloadSpeed", "ReloadTime"), "faster", "slower");

                var clip = Sum("WeaponClipSize", "ClipSize");
                if (Math.Abs(clip) >= 1)
                {
                    CountLine("Magazine", clip, string.Empty);
                }
                else
                {
                    PercentLine("Magazine", clip, "combined from parts");
                }

                PercentLine("Crit bonus", Sum("WeaponCritBonus"), "combined from parts");

                var tech = 0.0;
                double techValue;
                handled.Add("TechLevelIncrease");
                if (totals.TryGetValue("TechLevelIncrease", out techValue) == true &&
                    Math.Abs(techValue) < 100)
                {
                    tech = techValue;
                }

                CountLine("Tech level", tech, string.Empty);
                CountLine("Ammo per shot", Sum("ShotCost"), string.Empty);

                var knockback = Sum("WeaponKnockback");
                if (knockback != 0)
                {
                    lines.Add(new Bl1StatLine
                    {
                        Label = "Knockback",
                        Value = knockback > 0 ? "more" : "less",
                        Detail = "combined from parts",
                    });
                }

                var regen = Sum("IdleAccuracyRegenRate");
                if (regen != 0)
                {
                    lines.Add(new Bl1StatLine
                    {
                        Label = "Accuracy recovery",
                        Value = regen > 0 ? "faster" : "slower",
                        Detail = "combined from parts",
                    });
                }
            }

            // Anything numeric the named lines did not cover
            // (elemental chances, regen rates, item modifiers)
            // still shows, under its own name — no modifier
            // hides just because the card has no special case
            // for it.
            var rest = new List<string>(totals.Keys);
            rest.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (var key in rest)
            {
                if (handled.Contains(key) == true)
                {
                    continue;
                }

                var value = totals[key];
                if (value == 0)
                {
                    continue;
                }

                lines.Add(new Bl1StatLine
                {
                    Label = PrettifyPath(key),
                    Value = Math.Abs(value) >= 1 && value == Math.Round(value)
                        ? (value > 0 ? "+" : string.Empty) +
                          ((int)Math.Round(value)).ToString(System.Globalization.CultureInfo.InvariantCulture)
                        : Percent(value),
                    Detail = "combined from parts",
                });
            }

            foreach (var description in descriptions)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Red text",
                    Value = description,
                    Detail = null,
                });
            }

            foreach (var skillText in skillTexts)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Skill boost",
                    Value = skillText,
                    Detail = null,
                });
            }

            if (lines.Count == 0)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Part modifiers",
                    Value = "none in tables",
                    Detail = "These parts carry no numeric modifiers the tables know.",
                });
            }

            if (unknown > 0)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Not in tables",
                    Value = unknown + (unknown == 1 ? " part" : " parts"),
                    Detail = "Custom or modded parts are kept as-is; their effects are not in the tables.",
                });
            }

            return lines;
        }

        // Prop values arrive as "0.110000" or
        // "1.000000,MT_PreAdd" (value + modifier type); only
        // the leading number matters here.
        private static bool TryProp(JObject props, string key, out double value)
        {
            value = 0;
            var token = props[key];
            if (token == null)
            {
                return false;
            }

            var text = (string)token;
            if (string.IsNullOrEmpty(text) == true)
            {
                return false;
            }

            var comma = text.IndexOf(',');
            if (comma >= 0)
            {
                text = text.Substring(0, comma);
            }

            return double.TryParse(
                text.Trim(),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out value);
        }

        private static string Percent(double value)
        {
            var pct = (int)Math.Round(value * 100);
            return (pct > 0 ? "+" : string.Empty) + pct + "%";
        }

        private static string Magnitude(double value, double slight, double much)
        {
            var abs = Math.Abs(value);
            if (abs < slight)
            {
                return "slightly ";
            }

            return abs >= much ? "much " : string.Empty;
        }

        // The package segment of a part path, readable:
        // "gd_weap_patrol_smg.acc.acc3" -> "patrol smg".
        private static string FamilyName(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return string.Empty;
            }

            var first = path.Split('.')[0];
            foreach (var prefix in new[] { "dlc3_gd_", "dlc2_gd_", "dlc1_gd_", "gd_" })
            {
                if (first.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true)
                {
                    first = first.Substring(prefix.Length);
                    break;
                }
            }

            foreach (var prefix in new[] { "weap_", "item_", "items_" })
            {
                if (first.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true)
                {
                    first = first.Substring(prefix.Length);
                    break;
                }
            }

            return first.Replace('_', ' ');
        }

        // The manifest's slot field is canonical for most
        // entries; unique parts are grouped by weapon family
        // instead (slot "combatrifle", "smg"...), so their real
        // slot is inferred from the part name.
        private static string CanonicalSlot(string slot, string path, string kind)
        {
            var lowerPath = (path ?? string.Empty).ToLowerInvariant();

            // Stock/custom definitions (CustomWeap_* weapons,
            // CustomItem_* items) are whole-object definitions
            // that real saves carry in the GRADE slot, whatever
            // grouping the manifest filed them under. The one
            // BSG prefix override stays a prefix, and genuine
            // WeaponType_*_stock entries stay types.
            if (kind == "stockWeapon")
            {
                if (slot == "prefix")
                {
                    return "prefix";
                }

                return lowerPath.Contains("weapontype") == true ? "type" : "grade";
            }

            if (lowerPath.Contains("customitems") == true)
            {
                return "grade";
            }

            if (slot == null)
            {
                return string.Empty;
            }

            switch (slot)
            {
                case "type":
                case "body":
                case "grip":
                case "magazine":
                case "barrel":
                case "sight":
                case "stock":
                case "action":
                case "accessory":
                case "material":
                case "prefix":
                case "title":
                case "leftSide":
                case "rightSide":
                case "deleted":
                    return slot == "leftSide" ? "leftside" : slot == "rightSide" ? "rightside" : slot;
                case "manufacturers":
                    return "manufacturer";
            }

            var lower = (path ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("material")) return "material";
            if (lower.Contains("sight")) return "sight";
            if (lower.Contains("barrel")) return "barrel";
            if (lower.Contains("grip")) return "grip";
            if (lower.Contains("stock")) return "stock";
            if (lower.Contains("mag")) return "magazine";
            if (lower.Contains("action")) return "action";
            // Unique accessories are named acc<digit>_... after
            // a dot ("...SMG.acc3_Maliwan_Tsunami"), which the
            // plain "acc_" check missed — seven pearlescent /
            // unique accessories fell out of every pool
            // (Terry, 2026-12-04).
            if (lower.Contains("accessory") || lower.Contains("acc_") ||
                lower.Contains(".acc")) return "accessory";
            if (lower.Contains("body")) return "body";
            if (lower.Contains("prefix")) return "prefix";
            if (lower.Contains("title")) return "title";
            if (lower.Contains("weapontype") || lower.Contains("supplydrop")) return "type";
            return slot;
        }
    }
}
