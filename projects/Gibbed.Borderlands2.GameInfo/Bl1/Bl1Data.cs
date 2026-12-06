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
    // One attribute effect from a part's props: the value
    // and its Willow modifier type (MT_PreAdd / MT_Scale /
    // MT_PostAdd). Props encode "value,MT_..." and may carry
    // several effects for one attribute separated by ';'.
    public sealed class Bl1Effect
    {
        public string Key;
        public double Value;
        public string Mt;
    }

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
        // Typed effects (value + modifier type) parsed from
        // the same props; the computed cards combine these
        // with the game's stacking rule. Null when none.
        public List<Bl1Effect> EffectList { get; set; }
        // Raw prop strings, kept for structured encodings
        // (command-deck slot effects, grenade damage scale).
        public Dictionary<string, string> RawProps { get; set; }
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

        // The eight BL1 ammo pools (Resource, Pool) exactly as
        // saves store them — verified against d_resources.upk
        // and full-pool saves from both editions (2026-12-06).
        // A save only carries the pools the character has
        // picked up ammo for (a fresh Fyrestone character has
        // five), so the Character panel shows all eight and
        // writes a record for a missing pool only when the
        // user actually edits it. Eridian guns have no pool
        // (their ammo regenerates); every grenade mod shares
        // the one Protean pool.
        public static readonly KeyValuePair<string, string>[] AmmoPools =
        {
            new KeyValuePair<string, string>("d_resources.AmmoResources.Ammo_Repeater_Pistol", "d_resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool"),
            new KeyValuePair<string, string>("d_resources.AmmoResources.Ammo_Revolver_Pistol", "d_resourcepools.AmmoPools.Ammo_Revolver_Pistol_Pool"),
            new KeyValuePair<string, string>("d_resources.AmmoResources.Ammo_Patrol_SMG", "d_resourcepools.AmmoPools.Ammo_Patrol_SMG_Pool"),
            new KeyValuePair<string, string>("d_resources.AmmoResources.Ammo_Combat_Shotgun", "d_resourcepools.AmmoPools.Ammo_Combat_Shotgun_Pool"),
            new KeyValuePair<string, string>("d_resources.AmmoResources.Ammo_Combat_Rifle", "d_resourcepools.AmmoPools.Ammo_Combat_Rifle_Pool"),
            new KeyValuePair<string, string>("d_resources.AmmoResources.Ammo_Sniper_Rifle", "d_resourcepools.AmmoPools.Ammo_Sniper_Rifle_Pool"),
            new KeyValuePair<string, string>("d_resources.AmmoResources.Ammo_Rocket_Launcher", "d_resourcepools.AmmoPools.Ammo_Rocket_Launcher_Pool"),
            new KeyValuePair<string, string>("d_resources.AmmoResources.Ammo_Grenade_Protean", "d_resourcepools.AmmoPools.Ammo_Grenade_Protean_Pool"),
        };

        // Capacity fields (BackpackSize, EquipSlots, Cash,
        // BankSize) are int32 in the save. A typed value past
        // int32 range must clamp, never wrap: Terry's field
        // test (2026-12-06) loaded backpack 1000 + $9,999,999
        // clean, and backpack 9,999,999,999 crashed the game
        // (the editor stored an int32-overflow value and the
        // game tried to allocate it). TestedMax is the
        // field-verified safe ceiling — past it the editor
        // cautions in plain words but still saves. HardMax is
        // the write clamp: int32 max for now (overflow guard
        // only); a binary-search field ladder (1000 loads,
        // 9,999,999,999 crashes) will set it just under the
        // game's true ceiling — a one-line change here.
        public const int BackpackTestedMax = 1000;
        public const int BackpackHardMax = int.MaxValue;
        public const int EquipSlotsTestedMax = 4;
        public const int CashTestedMax = 9999999;
        public const int BankTestedMax = 42;

        // Clamp a typed capacity into [0, hardMax] without
        // ever wrapping or throwing, whatever was typed.
        public static int ClampCapacity(long value, int hardMax)
        {
            if (value < 0)
            {
                return 0;
            }

            if (value > hardMax)
            {
                return hardMax;
            }

            return (int)value;
        }

        public static bool CapacityNeedsCaution(int value, int testedMax)
        {
            return value > testedMax;
        }

        // Ammo pool capacities, read from the game's own
        // ResourcePoolDefinition data (Startup_INT.upk,
        // verified 2026-12-06 against Terry's field test:
        // his SDU-0 pools held exactly the base values).
        // Each pool holds BaseMaxValue plus its per-SDU
        // upgrade amount times the SDU level, and the game
        // clamps the level to TotalUpgradeCount (6) when it
        // computes capacity — ResourcePool.GetUpgradeLevel
        // takes Min(level, TotalUpgradeCount), and
        // SetUpgradeLevel rejects anything past it — so an
        // SDU level above 6 buys nothing. The game also
        // clamps Remaining down to capacity when a save
        // loads: type 9999 at SDU 0 and the pool shows its
        // base (200, 60, ...), not 9999. The editor never
        // rewrites the typed number; it shows the capacity
        // and explains the clamp (warn-only).
        public const int AmmoSduMaxLevel = 6;

        // (base, per-SDU-level amount), aligned with
        // AmmoPools above: Repeater 200+100, Revolver
        // 60+20, Patrol SMG 360+180, Combat Shotgun 80+20,
        // Combat Rifle 280+140, Sniper Rifle 48+12, Rocket
        // Launcher 24+8, Grenade 3+1. SDU-6 ceilings: 800,
        // 180, 1440, 200, 1120, 120, 72, 9.
        private static readonly int[][] _AmmoPoolCapacities =
        {
            new[] { 200, 100 },
            new[] { 60, 20 },
            new[] { 360, 180 },
            new[] { 80, 20 },
            new[] { 280, 140 },
            new[] { 48, 12 },
            new[] { 24, 8 },
            new[] { 3, 1 },
        };

        // The Bottomless Ammo Pools Game Patch raises
        // ResourcePoolDefinition.TotalUpgradeCount from 6
        // to 1000, and both capacity clamps read that
        // count live — so with the patch on, SDU levels
        // hold capacity up to 1000 (SMG 180,360). The
        // preset writes SDU 1000 filled to the top.
        public const int BottomlessTotalUpgradeCount = 1000;

        public const int BottomlessPresetSduLevel = 1000;

        // Capacity of a canonical pool at an SDU level
        // (the level clamps to 0..6 the way the game
        // clamps it), plus the pool's SDU-6 ceiling.
        // False for a pool the game data does not name
        // (modded saves) — no capacity is invented for
        // those.
        public static bool TryGetAmmoCapacity(
            string poolPath, int sduLevel, out int capacity, out int maxCapacity)
        {
            return TryGetAmmoCapacity(
                poolPath, sduLevel, AmmoSduMaxLevel,
                out capacity, out maxCapacity);
        }

        // Capacity under a given TotalUpgradeCount: the
        // level clamps to 0..totalUpgradeCount (the
        // game's GetUpgradeLevel Min/Max), capacity is
        // BaseMaxValue + clamped level × per-level
        // amount, and maxCapacity is the ceiling at the
        // full count. Stock count is 6; the Bottomless
        // Ammo Pools patch raises it to 1000.
        public static bool TryGetAmmoCapacity(
            string poolPath, int sduLevel, int totalUpgradeCount,
            out int capacity, out int maxCapacity)
        {
            capacity = 0;
            maxCapacity = 0;
            if (poolPath == null)
            {
                return false;
            }

            for (var i = 0; i < AmmoPools.Length; i++)
            {
                if (string.Equals(poolPath, AmmoPools[i].Value, StringComparison.OrdinalIgnoreCase) == true)
                {
                    var level = ClampCapacity(sduLevel, totalUpgradeCount);
                    capacity = _AmmoPoolCapacities[i][0] + level * _AmmoPoolCapacities[i][1];
                    maxCapacity = _AmmoPoolCapacities[i][0] + totalUpgradeCount * _AmmoPoolCapacities[i][1];
                    return true;
                }
            }

            return false;
        }

        // The Bottomless preset's Remaining for a pool:
        // full capacity at SDU 1000 under the patched
        // TotalUpgradeCount 1000 (SMG 180,360, grenade
        // 1,003, rocket 8,024). -1 for a pool the game
        // data does not name.
        public static int BottomlessFillRemaining(string poolPath)
        {
            int capacity;
            int maxCapacity;
            return TryGetAmmoCapacity(
                poolPath, BottomlessPresetSduLevel,
                BottomlessTotalUpgradeCount,
                out capacity, out maxCapacity) == true
                ? capacity
                : -1;
        }

        // The SDU level a pool needs to hold an amount:
        // 0 when the base already covers it, otherwise
        // the level whose capacity reaches it (which may
        // be past 6 — the caller words that case with the
        // pool's ceiling). -1 for an unknown pool.
        public static int AmmoSduLevelNeeded(string poolPath, float remaining)
        {
            if (poolPath == null)
            {
                return -1;
            }

            for (var i = 0; i < AmmoPools.Length; i++)
            {
                if (string.Equals(poolPath, AmmoPools[i].Value, StringComparison.OrdinalIgnoreCase) == true)
                {
                    var over = (double)remaining - _AmmoPoolCapacities[i][0];
                    if (over <= 0.0)
                    {
                        return 0;
                    }

                    return (int)Math.Ceiling(over / _AmmoPoolCapacities[i][1]);
                }
            }

            return -1;
        }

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
                        entry.EffectList = ParseEffects(obj["props"] as JObject);
                        entry.RawProps = ParseRawProps(obj["props"] as JObject);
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
            // Cover every loaded entry, not just the _ByPath
            // winners: a path present in two tables keeps one
            // _ByPath slot, but both rows render in pickers.
            var all = new List<Bl1PartEntry>();
            var seen = new HashSet<Bl1PartEntry>();
            foreach (var list in new[] { _WeaponParts, _ItemParts, _Grades, _Manufacturers })
            {
                if (list == null)
                {
                    continue;
                }

                foreach (var entry in list)
                {
                    if (seen.Add(entry) == true)
                    {
                        all.Add(entry);
                    }
                }
            }

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in all)
            {
                int count;
                counts.TryGetValue(entry.PartName ?? string.Empty, out count);
                counts[entry.PartName ?? string.Empty] = count + 1;
            }

            foreach (var entry in all)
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

            if (TryProp(props, "PlayerCriticalHitBonus", out value) == true && value != 0)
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

        private static List<Bl1Effect> ParseEffects(JObject props)
        {
            if (props == null)
            {
                return null;
            }

            List<Bl1Effect> effects = null;
            foreach (var property in props.Properties())
            {
                var text = (string)property.Value;
                if (string.IsNullOrEmpty(text) == true)
                {
                    continue;
                }

                foreach (var piece in text.Split(';'))
                {
                    var trimmed = piece.Trim();
                    if (trimmed.Length == 0)
                    {
                        continue;
                    }

                    var comma = trimmed.IndexOf(',');
                    var numberText = comma >= 0 ? trimmed.Substring(0, comma) : trimmed;
                    double value;
                    if (double.TryParse(
                            numberText.Trim(),
                            System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture,
                            out value) == false)
                    {
                        continue;
                    }

                    if (effects == null)
                    {
                        effects = new List<Bl1Effect>();
                    }

                    effects.Add(new Bl1Effect
                    {
                        Key = property.Name,
                        Value = value,
                        Mt = comma >= 0 ? trimmed.Substring(comma + 1).Trim() : "MT_Scale",
                    });
                }
            }

            return effects;
        }

        private static Dictionary<string, string> ParseRawProps(JObject props)
        {
            if (props == null)
            {
                return null;
            }

            var raw = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var property in props.Properties())
            {
                var text = (string)property.Value;
                if (text != null)
                {
                    raw[property.Name] = text;
                }
            }

            return raw;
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
        // modifiers combined into one readout — what the
        // PARTS add, summed the same way DescribeEffects
        // reads them so a part row and the card never
        // disagree about direction. This totals card is the
        // fallback until the computed card below is
        // calibrated; it never invents final numbers.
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

            var critEffects = new List<Bl1Effect>();
            if (partPaths != null)
            {
                foreach (var path in partPaths)
                {
                    if (IsNone(path) == true)
                    {
                        continue;
                    }

                    var critEntry = Lookup(path);
                    if (critEntry != null && critEntry.EffectList != null)
                    {
                        foreach (var effect in critEntry.EffectList)
                        {
                            if (effect.Key == "PlayerCriticalHitBonus")
                            {
                                critEffects.Add(effect);
                            }
                        }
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

                // Crit: PlayerCriticalHitBonus combines over a
                // 1.0 base with the game's stacking rule; the
                // card shows the bonus over 100%.
                handled.Add("PlayerCriticalHitBonus");
                var critFinal = CombineEffects(1.0, critEffects);
                if (Math.Abs(critFinal - 1.0) > 0.001)
                {
                    lines.Add(new Bl1StatLine
                    {
                        Label = "Crit bonus",
                        Value = Percent(critFinal - 1.0),
                        Detail = "combined from parts",
                    });
                }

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

        // ---- Computed BL1 cards ----
        //
        // Game-verified 2026-12-06 from the extracted BL1
        // packages (original + Enhanced): weapon damage is a
        // power law, WeaponDamageFormula(L) = 0.8 x (L^1.3 + 9),
        // times the type multiplier; every attribute combines
        // as ((base + sum PreAdd) x product f(Scale) + sum
        // PostAdd) with f(s) = 1+s for s >= 0 and 1/(1-s) for
        // s < 0. Accuracy = 100 - (100/12) x Spread. Damage
        // rounds up, magazine/projectiles floor, shield values
        // IntRound. Zoom-only effects never enter the unzoomed
        // card. Level L = LevelIndex + WeaponLevel PreAdds.
        public static bool Bl1CardCalibrated
        {
            get { return true; }
        }

        // Kept for the calibration harness checks; the level
        // scale is now the extracted power-law formula, so
        // nothing needs solving from a card reading anymore.
        public static double SolveLevelScaleBase(
            double inGameDamage, double gradeValue, double typeMultiplier,
            double damageModSum, int level)
        {
            var factor = Math.Max(0.05, 1 + damageModSum);
            return Math.Pow(
                inGameDamage / (gradeValue * typeMultiplier * factor),
                1.0 / Math.Max(1, level));
        }

        private static double WeaponDamageFormula(int level)
        {
            return 0.8 * (Math.Pow(Math.Max(0, level), 1.3) + 9);
        }

        private static double ScaleFactor(double scale)
        {
            return scale >= 0 ? 1 + scale : 1 / (1 - scale);
        }

        private static double CombineEffects(double baseValue, IEnumerable<Bl1Effect> effects)
        {
            var preAdd = 0.0;
            var product = 1.0;
            var postAdd = 0.0;
            foreach (var effect in effects)
            {
                switch (effect.Mt)
                {
                    case "MT_PreAdd":
                        preAdd += effect.Value;
                        break;
                    case "MT_PostAdd":
                        postAdd += effect.Value;
                        break;
                    default:
                        product *= ScaleFactor(effect.Value);
                        break;
                }
            }

            return (baseValue + preAdd) * product + postAdd;
        }

        private static bool IsZoomKey(string key)
        {
            return key.IndexOf("Zoom", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private sealed class Bl1CardParts
        {
            public Bl1PartEntry Type;
            public List<Bl1PartEntry> Parts = new List<Bl1PartEntry>();
            public List<string> Descriptions = new List<string>();
            public List<string> SkillTexts = new List<string>();
            public int Unknown;
        }

        private static Bl1CardParts CollectCardParts(string[] partPaths)
        {
            EnsureLoaded();
            var collected = new Bl1CardParts();
            if (partPaths == null)
            {
                return collected;
            }

            foreach (var path in partPaths)
            {
                if (IsNone(path) == true)
                {
                    continue;
                }

                var entry = Lookup(path);
                if (entry == null)
                {
                    collected.Unknown++;
                    continue;
                }

                if (entry.Slot == "type" && collected.Type == null)
                {
                    collected.Type = entry;
                }

                collected.Parts.Add(entry);

                if (string.IsNullOrEmpty(entry.Description) == false &&
                    collected.Descriptions.Contains(entry.Description) == false)
                {
                    collected.Descriptions.Add(entry.Description);
                }

                if (string.IsNullOrEmpty(entry.SkillText) == false &&
                    collected.SkillTexts.Contains(entry.SkillText) == false)
                {
                    collected.SkillTexts.Add(entry.SkillText);
                }
            }

            return collected;
        }

        private static List<Bl1Effect> CardEffects(Bl1CardParts collected, bool includeType)
        {
            var effects = new List<Bl1Effect>();
            foreach (var entry in collected.Parts)
            {
                if (includeType == false && entry == collected.Type)
                {
                    continue;
                }

                if (entry.EffectList == null)
                {
                    continue;
                }

                foreach (var effect in entry.EffectList)
                {
                    if (IsBookkeepingKey(effect.Key) == true || IsZoomKey(effect.Key) == true)
                    {
                        continue;
                    }

                    effects.Add(effect);
                }
            }

            return effects;
        }

        private static List<Bl1Effect> EffectsFor(List<Bl1Effect> effects, params string[] keys)
        {
            var matched = new List<Bl1Effect>();
            foreach (var effect in effects)
            {
                foreach (var key in keys)
                {
                    if (effect.Key == key)
                    {
                        matched.Add(effect);
                        break;
                    }
                }
            }

            return matched;
        }

        private static double TypeBase(Bl1PartEntry type, string key, double fallback)
        {
            double value;
            return type != null && type.Modifiers != null &&
                   type.Modifiers.TryGetValue(key, out value) == true
                ? value
                : fallback;
        }

        private static int CardLevel(Bl1CardParts collected, int levelIndex)
        {
            var level = levelIndex;
            foreach (var entry in collected.Parts)
            {
                if (entry.EffectList == null)
                {
                    continue;
                }

                foreach (var effect in entry.EffectList)
                {
                    if (effect.Key == "WeaponLevel" &&
                        (effect.Mt == "MT_PreAdd" || effect.Mt == "MT_PostAdd"))
                    {
                        level += (int)Math.Round(effect.Value);
                    }
                }
            }

            return Math.Max(0, level);
        }

        private static void AddCardTail(List<Bl1StatLine> lines, Bl1CardParts collected)
        {
            foreach (var description in collected.Descriptions)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Red text",
                    Value = description,
                    Detail = null,
                });
            }

            foreach (var skillText in collected.SkillTexts)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Skill boost",
                    Value = skillText,
                    Detail = null,
                });
            }

            if (collected.Unknown > 0)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Not in tables",
                    Value = collected.Unknown + (collected.Unknown == 1 ? " part" : " parts"),
                    Detail = "Custom or modded parts are kept as-is; their effects are not in the tables.",
                });
            }
        }

        public static List<Bl1StatLine> ComputedWeaponCard(
            string[] partPaths, int quality, int levelIndex)
        {
            return ComputedWeaponCard(partPaths, quality, levelIndex, true);
        }

        public static List<Bl1StatLine> ComputedWeaponCard(
            string[] partPaths, int quality, int levelIndex, bool enhanced)
        {
            var collected = CollectCardParts(partPaths);
            var type = collected.Type;
            if (type == null)
            {
                return null;
            }

            // Some type definitions carry no base stats of
            // their own; they inherit the base type's.
            if (type.Modifiers == null ||
                type.Modifiers.ContainsKey("FireRate") == false)
            {
                var baseType = Lookup(type.Path.Replace("BSG_WeaponType", "WeaponType"));
                if (baseType == null || baseType.Modifiers == null ||
                    baseType.Modifiers.ContainsKey("FireRate") == false)
                {
                    var typeSuffix = type.Path.Substring(type.Path.LastIndexOf('.') + 1);
                    foreach (var candidate in _WeaponParts)
                    {
                        if (candidate.Slot == "type" &&
                            candidate.Path.EndsWith("." + typeSuffix, StringComparison.OrdinalIgnoreCase) == true &&
                            candidate.Modifiers != null &&
                            candidate.Modifiers.ContainsKey("FireRate") == true)
                        {
                            baseType = candidate;
                            break;
                        }
                    }
                }

                if (baseType != null && baseType.Modifiers != null &&
                    baseType.Modifiers.ContainsKey("FireRate") == true)
                {
                    type = baseType;
                }
            }

            if (type.Modifiers == null || type.Modifiers.ContainsKey("FireRate") == false)
            {
                return null;
            }

            var level = CardLevel(collected, levelIndex);
            var effects = CardEffects(collected, false);

            var typeMult = TypeBase(type, "WeaponDamageFormulaMultiplier", 1.0);
            var typeInterval = TypeBase(type, "FireRate", 0);
            var typeReload = TypeBase(type, "ReloadTime", 0);
            var typeImpulse = TypeBase(type, "PerShotAccuracyImpulse", 0);

            // Edition-keyed type stats (game-verified
            // 2026-12-06): the tables carry original values;
            // Enhanced repeater/rocket types differ.
            if (enhanced == true)
            {
                if (type.Path.IndexOf("repeater_pistol", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    typeMult = 1.0;
                    typeImpulse = 2.4;
                }
                else if (type.Path.IndexOf("rocket_launcher", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    typeInterval = 3.0;
                    typeReload = 3.65;
                    typeMult = 10.0;
                }
            }

            var damage = Math.Ceiling(CombineEffects(
                WeaponDamageFormula(level) * typeMult,
                EffectsFor(effects, "WeaponDamage")));
            var projectiles = Math.Max(1, (int)Math.Floor(CombineEffects(
                TypeBase(type, "ProjectilesPerShot", 1),
                EffectsFor(effects, "WeaponProjectilesPerShot", "WeaponProjectiles"))));
            var interval = CombineEffects(typeInterval, EffectsFor(effects, "WeaponFireRate"));
            var fireRate = interval > 0 ? 1 / interval : 0;
            var spread = CombineEffects(
                TypeBase(type, "Spread", 0), EffectsFor(effects, "WeaponSpread"));
            var accuracy = Math.Max(0, Math.Min(100, 100 - (100.0 / 12.0) * spread));
            var magazine = Math.Max(1, (int)Math.Floor(CombineEffects(
                TypeBase(type, "ClipSize", 0), EffectsFor(effects, "WeaponClipSize"))));
            var reload = CombineEffects(typeReload, EffectsFor(effects, "WeaponReloadSpeed"));
            var burst = (int)Math.Round(CombineEffects(
                TypeBase(type, "AutomaticBurstCount", TypeBase(type, "WeaponBurstCount", 0)),
                EffectsFor(effects, "WeaponAutomaticBurstCount", "WeaponBurstCount")));
            var shotCost = (int)Math.Round(CombineEffects(
                TypeBase(type, "ShotCost", 1), EffectsFor(effects, "WeaponShotCost")));
            // Crit base carries the type's own crit PreAdd
            // (revolver +1.0, snipers +2.0/+1.8 in game).
            var critFinal = CombineEffects(
                1.0 + TypeBase(type, "PlayerCriticalHitBonus", 0),
                EffectsFor(effects, "PlayerCriticalHitBonus"));

            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var lines = new List<Bl1StatLine>();
            lines.Add(new Bl1StatLine
            {
                Label = "Damage",
                Value = ((int)damage).ToString("N0", culture) +
                        (projectiles > 1 ? " x" + projectiles.ToString(culture) : string.Empty),
                Detail = "level " + level.ToString(culture) + " formula x" +
                         typeMult.ToString("0.00", culture) + " type",
            });
            if (fireRate > 0)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Fire Rate",
                    Value = fireRate.ToString("0.0", culture),
                    Detail = "interval " + interval.ToString("0.000", culture) + "s",
                });
            }

            lines.Add(new Bl1StatLine
            {
                Label = "Accuracy",
                Value = accuracy.ToString("0.0", culture),
                Detail = "from spread " + spread.ToString("0.00", culture),
            });
            lines.Add(new Bl1StatLine
            {
                Label = "Magazine",
                Value = magazine.ToString(culture),
                Detail = "type clip " + TypeBase(type, "ClipSize", 0).ToString("0", culture),
            });
            if (reload > 0)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Reload",
                    Value = reload.ToString("0.0", culture) + "s",
                    Detail = "type " + typeReload.ToString("0.0", culture) + "s",
                });
            }

            if (burst > 1)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Burst",
                    Value = burst.ToString(culture) + " per burst",
                    Detail = null,
                });
            }

            if (Math.Abs(critFinal - 1.0) > 0.001)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Crit bonus",
                    Value = Percent(critFinal - 1.0),
                    Detail = "critical hits deal " +
                             (critFinal * 100).ToString("0", culture) + "% damage",
                });
            }

            if (shotCost > 1)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Ammo per shot",
                    Value = shotCost.ToString(culture),
                    Detail = null,
                });
            }

            var regen = CombineEffects(0,
                EffectsFor(effects, "PlayerCurrentWeaponAmmoRegenerationMultiplier"));
            if (regen > 0)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Ammo regen",
                    Value = "+" + regen.ToString("0.0", culture) + "/s",
                    Detail = "regenerates ammo while equipped",
                });
            }

            var tech = 0.0;
            foreach (var effect in EffectsFor(effects, "TechLevelIncrease"))
            {
                tech += effect.Value;
            }

            if (tech != 0 && Math.Abs(tech) < 100)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Tech level",
                    Value = ((int)Math.Round(tech)).ToString(culture),
                    Detail = "element intensity from parts",
                });
            }

            AddCardTail(lines, collected);
            return lines;
        }

        // Item cards dispatch on the type part: shields,
        // grenade mods and command decks each compute from
        // their extracted formulas.
        public static List<Bl1StatLine> ComputedItemCard(
            string[] partPaths, int quality, int levelIndex, bool enhanced)
        {
            var collected = CollectCardParts(partPaths);
            if (collected.Type == null)
            {
                return null;
            }

            var typePath = collected.Type.Path;
            if (typePath.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ComputedShieldCard(collected, levelIndex);
            }

            if (typePath.IndexOf("Grenade", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ComputedGrenadeCard(collected, levelIndex);
            }

            if (typePath.IndexOf("CommandDeck", StringComparison.OrdinalIgnoreCase) >= 0 ||
                typePath.IndexOf("LoyaltyDeck", StringComparison.OrdinalIgnoreCase) >= 0 ||
                typePath.IndexOf("ClassDeck", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ComputedDeckCard(collected);
            }

            return null;
        }

        private static int IntRound(double value)
        {
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        private static List<Bl1StatLine> ComputedShieldCard(Bl1CardParts collected, int levelIndex)
        {
            var level = Math.Max(0, levelIndex);
            var formula = Math.Max(1, Math.Pow(level, 1.7) + 49);
            var effects = CardEffects(collected, false);

            double ShieldValue(string key, string formulaKey, double baseValue)
            {
                var preAdd = 0.0;
                var product = 1.0;
                var postAdd = 0.0;
                foreach (var effect in effects)
                {
                    if (effect.Key == formulaKey && effect.Mt == "MT_PreAdd")
                    {
                        preAdd += formula * effect.Value;
                    }
                    else if (effect.Key == key)
                    {
                        switch (effect.Mt)
                        {
                            case "MT_PreAdd":
                                preAdd += effect.Value;
                                break;
                            case "MT_PostAdd":
                                postAdd += effect.Value;
                                break;
                            default:
                                product *= ScaleFactor(effect.Value);
                                break;
                        }
                    }
                }

                return (baseValue + preAdd) * product + postAdd;
            }

            var capacity = ShieldValue("ShieldMaxValue", "ShieldMaxValueF", formula);
            var rate = ShieldValue(
                "ShieldOnIdleRegenerationRate", "ShieldRateF", formula * 0.15);
            var delay = ShieldValue("ShieldOnIdleRegenerationDelay", null, 7.0);

            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var lines = new List<Bl1StatLine>();
            lines.Add(new Bl1StatLine
            {
                Label = "Capacity",
                Value = IntRound(capacity).ToString("N0", culture),
                Detail = "level " + level.ToString(culture) + " shield formula",
            });
            lines.Add(new Bl1StatLine
            {
                Label = "Recharge Rate",
                Value = IntRound(rate).ToString("N0", culture) + "/s",
                Detail = null,
            });
            lines.Add(new Bl1StatLine
            {
                Label = "Recharge Delay",
                Value = IntRound(delay).ToString(culture) + "s",
                Detail = null,
            });

            var healthBonus = CombineEffects(1.0, EffectsFor(effects, "HealthMaxValue"));
            if (Math.Abs(healthBonus - 1.0) > 0.001)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Max Health",
                    Value = Percent(healthBonus - 1.0),
                    Detail = "from the material",
                });
            }

            var healthRegen = CombineEffects(0,
                EffectsFor(effects, "HealthOnIdleRegenerationRate"));
            if (healthRegen > 0)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Health regen",
                    Value = "+" + healthRegen.ToString("0.0", culture) + "/s",
                    Detail = "while the shield is equipped",
                });
            }

            foreach (var element in new[] { "Shock", "Corrosive", "Incendiary" })
            {
                var taken = CombineEffects(1.0, EffectsFor(effects,
                    element + "ImpactDamageModifier", element + "PassiveDamageModifier"));
                if (Math.Abs(taken - 1.0) > 0.001)
                {
                    lines.Add(new Bl1StatLine
                    {
                        Label = element + " damage taken",
                        Value = Percent(taken - 1.0),
                        Detail = "elemental resistance from the material",
                    });
                }
            }

            AddCardTail(lines, collected);
            return lines;
        }

        private static List<Bl1StatLine> ComputedGrenadeCard(Bl1CardParts collected, int levelIndex)
        {
            var level = Math.Max(0, levelIndex);
            var scale = 15.0;
            string element = null;
            foreach (var entry in collected.Parts)
            {
                double partScale;
                if (entry.RawProps != null &&
                    entry.RawProps.TryGetValue("DamageScale", out var scaleText) == true &&
                    double.TryParse(scaleText,
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out partScale) == true)
                {
                    scale = partScale;
                    break;
                }
            }

            foreach (var entry in collected.Parts)
            {
                var leaf = entry.Path.Substring(entry.Path.LastIndexOf('.') + 1);
                foreach (var name in new[] { "incendiary", "corrosive", "shock", "explosive" })
                {
                    if (leaf.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        element = char.ToUpperInvariant(name[0]) + name.Substring(1);
                        break;
                    }
                }

                if (element != null)
                {
                    break;
                }
            }

            var damage = Math.Ceiling(WeaponDamageFormula(level) * scale);
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var lines = new List<Bl1StatLine>();
            lines.Add(new Bl1StatLine
            {
                Label = "Damage",
                Value = ((int)damage).ToString("N0", culture),
                Detail = "level " + level.ToString(culture) + " formula x" +
                         scale.ToString("0", culture) + " projectile",
            });
            if (element != null)
            {
                lines.Add(new Bl1StatLine
                {
                    Label = "Element",
                    Value = element,
                    Detail = null,
                });
            }

            AddCardTail(lines, collected);
            return lines;
        }

        private static string DeckConstraintText(string constraint)
        {
            if (string.IsNullOrEmpty(constraint) == true)
            {
                return null;
            }

            foreach (var prefix in new[]
            {
                Tuple.Create("Weapon_Is_", " weapons"),
                Tuple.Create("Shield_Is_", " shields"),
                Tuple.Create("GrenadeMod_Is_", " grenades"),
            })
            {
                if (constraint.StartsWith(prefix.Item1, StringComparison.Ordinal) == true)
                {
                    return constraint.Substring(prefix.Item1.Length) + prefix.Item2;
                }
            }

            return constraint;
        }

        private static string DeckAttributeLabel(string attribute)
        {
            switch (attribute)
            {
                case "WeaponDamage":
                    return "Damage";
                case "ShieldMaxValue":
                    return "Shield capacity";
                case "InstigatedGrenadeDamageModifier":
                    return "Grenade damage";
                case "WeaponFireRate":
                    return "Fire rate";
                case "WeaponReloadSpeed":
                    return "Reload time";
                case "WeaponSpread":
                    return "Spread";
                case "WeaponClipSize":
                    return "Magazine size";
                case "PlayerCriticalHitBonus":
                    return "Crit bonus";
                default:
                    return PrettifyPath(attribute);
            }
        }

        private static List<Bl1StatLine> ComputedDeckCard(Bl1CardParts collected)
        {
            var slotGrades = new Dictionary<string, double>(StringComparer.Ordinal);
            var slotActive = new Dictionary<string, bool>(StringComparer.Ordinal);
            var slotEffects = new List<string[]>();

            foreach (var entry in collected.Parts)
            {
                if (entry.RawProps == null)
                {
                    continue;
                }

                foreach (var pair in entry.RawProps)
                {
                    var fields = pair.Value.Split('|');
                    if (pair.Key.StartsWith("SlotUpgrade_", StringComparison.Ordinal) == true &&
                        fields.Length >= 3)
                    {
                        double current;
                        slotGrades.TryGetValue(fields[0], out current);
                        double increase;
                        if (double.TryParse(fields[1],
                                System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture,
                                out increase) == true)
                        {
                            slotGrades[fields[0]] = current + increase;
                        }

                        if (fields[2] == "1")
                        {
                            slotActive[fields[0]] = true;
                        }
                    }
                    else if (pair.Key.StartsWith("SlotEffect_", StringComparison.Ordinal) == true &&
                             fields.Length >= 6)
                    {
                        slotEffects.Add(fields);
                    }
                }
            }

            if (slotEffects.Count == 0)
            {
                return null;
            }

            var order = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                { "Common", 0 }, { "Uncommon1", 1 }, { "Uncommon2", 2 },
                { "Aug1", 3 }, { "Aug2", 4 }, { "Aug3", 5 },
            };
            slotEffects.Sort((a, b) =>
            {
                int oa, ob;
                order.TryGetValue(a[0], out oa);
                order.TryGetValue(b[0], out ob);
                return oa.CompareTo(ob);
            });

            var culture = System.Globalization.CultureInfo.InvariantCulture;
            var lines = new List<Bl1StatLine>();
            foreach (var fields in slotEffects)
            {
                var slot = fields[0];
                var attribute = fields[1];
                var mt = fields[2];
                double baseValue, perGrade;
                double.TryParse(fields[3], System.Globalization.NumberStyles.Float,
                    culture, out baseValue);
                double.TryParse(fields[4], System.Globalization.NumberStyles.Float,
                    culture, out perGrade);
                var constraint = DeckConstraintText(fields[5]);

                double grade;
                slotGrades.TryGetValue(slot, out grade);
                var value = baseValue + perGrade * grade;
                bool active;
                slotActive.TryGetValue(slot, out active);

                string label;
                string display;
                if (attribute.StartsWith("SkillGradeModifier_", StringComparison.Ordinal) == true)
                {
                    var skill = attribute.Substring("SkillGradeModifier_".Length);
                    var underscore = skill.IndexOf('_');
                    if (underscore >= 0)
                    {
                        skill = skill.Substring(underscore + 1);
                    }

                    label = skill;
                    display = "+" + ((int)Math.Floor(value)).ToString(culture);
                }
                else if (mt == "MT_PostAdd")
                {
                    label = DeckAttributeLabel(attribute);
                    display = "+" + value.ToString("0.0", culture);
                }
                else if (attribute == "WeaponFireRate")
                {
                    label = DeckAttributeLabel(attribute);
                    display = Percent(1 / ScaleFactor(value) - 1);
                }
                else
                {
                    label = DeckAttributeLabel(attribute);
                    display = Percent(ScaleFactor(value) - 1);
                }

                if (constraint != null)
                {
                    label += " (" + constraint + ")";
                }

                lines.Add(new Bl1StatLine
                {
                    Label = label,
                    Value = display,
                    Detail = active == true
                        ? "slot " + slot + ", grade " + grade.ToString("0", culture)
                        : "slot " + slot + ", grade " + grade.ToString("0", culture) +
                          " — slot not activated by its parts (pending an in-game check)",
                });
            }

            AddCardTail(lines, collected);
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
