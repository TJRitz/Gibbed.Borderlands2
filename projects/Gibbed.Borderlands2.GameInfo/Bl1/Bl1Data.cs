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
        public string Manufacturer { get; set; }
        public bool SampleVerified { get; set; }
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
            var source = canonical == "grade" ? _Grades
                : canonical == "manufacturer" ? _Manufacturers
                : isWeapon == true ? _WeaponParts
                : _ItemParts;
            foreach (var entry in source)
            {
                // The grades table's slot field is a category
                // (weapons/gear/startergear/...), not the grade
                // slot — filtering on it hid 83 of 89 grades
                // (Terry, 2026-12-04). The whole table is the
                // grade pool.
                if (canonical == "grade" || entry.Slot == canonical)
                {
                    pool.Add(entry);
                }
            }

            pool.Sort((a, b) => string.Compare(
                a.PartName ?? a.Path, b.PartName ?? b.Path, StringComparison.OrdinalIgnoreCase));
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
                LoadTable("stock-and-custom-weapons");
                LoadTable("other-parts");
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
                        entry.Slot = CanonicalSlot((string)obj["slot"], entry.Path);

                        // Picker rows bind PartName directly; a
                        // table entry without one rendered as a
                        // blank row (Terry, 2026-12-04: Type /
                        // Barrel / Sight / Stock / Accessory /
                        // Material looked missing). Fall back to
                        // the prettified path so every row shows
                        // text.
                        if (string.IsNullOrEmpty(entry.PartName) == true)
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

        // The manifest's slot field is canonical for most
        // entries; unique parts are grouped by weapon family
        // instead (slot "combatrifle", "smg"...), so their real
        // slot is inferred from the part name.
        private static string CanonicalSlot(string slot, string path)
        {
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
            if (lower.Contains("accessory") || lower.Contains("acc_")) return "accessory";
            if (lower.Contains("body")) return "body";
            if (lower.Contains("prefix")) return "prefix";
            if (lower.Contains("title")) return "title";
            return slot;
        }
    }
}
