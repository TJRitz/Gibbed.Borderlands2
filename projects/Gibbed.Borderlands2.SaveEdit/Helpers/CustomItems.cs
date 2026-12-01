// Added 2026-12-01 (TJRitz fork): Custom Items — community modded
// gear as its own category in New Weapon / New Item and the gear
// browser. Two sources, one list:
//
//   * The built-in catalog below: 41 verified entries (cut content
//     like the Wisp Jar, max-roll class mods, and the classic
//     hybrid/black-rarity set). Every entry is defined by balance +
//     part paths decoded from published codes and re-encoded
//     byte-identical against the editor's own codec rules, so each
//     one builds through the ordinary slot paths. Hybrids carry a
//     warning: the game's sanity check deletes them on load
//     unless it is disabled (Settings → Game Patches in this
//     editor, OpenBLCMM hex edit, or the Sanity Saver SDK
//     mod) — keep them in the Bank. When this PC's game
//     already has the check disabled, the notes say so.
//
//   * The community catalog: items.json from the public
//     TJRitz/Borderlands2-Custom-Items repo, fetched over HTTPS,
//     cached in %APPDATA%, and merged in with author credit and
//     screenshots. Offline (or any fetch failure) the editor
//     silently falls back to the cache, then to the built-in
//     catalog alone. Community entries build from their Gibbed
//     code through the same decode path as Paste Code.
//
// Research: custom-items-research.md in the project notes.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using Gibbed.Borderlands2.FileFormats.Items;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class CustomItems
    {
        // Sentinel "set id" the New Weapon / New Item dropdowns use
        // for the Custom Items entry (real DLC sets are >= 0).
        public const int CustomSetId = -1;

        public const string CommunityRepoUrl =
            "https://github.com/TJRitz/Borderlands2-Custom-Items";
        public const string CommunitySubmitUrl =
            "https://github.com/TJRitz/Borderlands2-Custom-Items/issues/new/choose";
        private const string _CommunityItemsUrl =
            "https://raw.githubusercontent.com/TJRitz/Borderlands2-Custom-Items/master/items.json";
        private const string _CommunityRawBase =
            "https://raw.githubusercontent.com/TJRitz/Borderlands2-Custom-Items/master/";

        internal sealed class CustomItemEntry
        {
            public string Name;
            public string Group;        // Cut Content / Max+ Class Mods / Community / Hybrids...
            public string Type;         // display type ("Pistol", "Class Mod (Maya)", ...)
            public string Description;
            public string Note;         // warning / requirement line, may be null
            public string Author;       // community entries only, else null
            public bool IsWeapon;
            public int SetId;

            // Phase 1: which game this entry belongs to. The
            // current catalog is Borderlands 2; a Pre-Sequel
            // catalog seeds in a follow-up batch.
            public GameKind Game;

            // Built-in definition (balance + parts). Parts order:
            // weapons Body, Grip, Barrel, Sight, Stock, Elemental,
            // Accessory1, Accessory2, Material, Prefix, Title;
            // items Alpha..Theta, Material, Prefix, Title.
            public string WeaponType;
            public string Item;
            public string Balance;
            public string Manufacturer;
            public string[] Parts;

            // Community definition: a BL2(...) code, decoded on build.
            public string Code;

            // Local screenshot file (community cache), or null.
            public string ScreenshotPath;

            public bool IsCommunity
            {
                get { return this.Code != null; }
            }
        }

        // The note as shown in the pickers and gear browser. When
        // this PC's Borderlands2.exe already has the sanity check
        // disabled (GamePatcher can see the patched bytes), hybrid
        // warnings say so instead of warning about a check that
        // is not there.
        public static string DisplayNote(CustomItemEntry entry)
        {
            var note = entry == null ? null : entry.Note;
            if (string.IsNullOrEmpty(note) == true)
            {
                return note;
            }

            if (note.IndexOf("sanity check is disabled", StringComparison.Ordinal) >= 0 &&
                GamePatcher.IsSanityCheckDisabledFor(entry.IsWeapon) == true)
            {
                return note + " Your game already has the sanity check disabled, so this one is safe to carry.";
            }

            return note;
        }

        public static int GroupOrder(string group)
        {
            switch (group)
            {
                case "Cut Content":
                    return 0;
                case "Max+ Class Mods":
                    return 1;
                case "Community":
                    return 2;
                default:
                    return 3; // Hybrids — Bank / sanity check off
            }
        }

        // Built-in + community (cache) entries. Community entries
        // whose name collides with a built-in are dropped (the
        // built-in definition is the verified one).
        public static List<CustomItemEntry> GetAllEntries()
        {
            // Phase 1: entries are per-game. The community fetch
            // serves the Borderlands 2 catalog; other games get
            // their catalogs in later batches.
            var game = GameModules.Current.Kind;
            var entries = new List<CustomItemEntry>();
            foreach (var entry in BuiltInEntries)
            {
                if (entry.Game == game)
                {
                    entries.Add(entry);
                }
            }

            if (game != GameKind.Borderlands2)
            {
                return entries;
            }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                seen.Add(entry.Name);
            }

            foreach (var entry in LoadCachedCommunityEntries())
            {
                if (seen.Contains(entry.Name) == false)
                {
                    entries.Add(entry);
                }
            }

            return entries;
        }

        public static BaseWeapon BuildWeapon(CustomItemEntry entry)
        {
            if (entry == null || entry.IsWeapon == false)
            {
                return null;
            }

            if (entry.Code != null)
            {
                var decoded = DecodeCode(entry.Code) as BackpackWeapon;
                if (decoded == null)
                {
                    return null;
                }

                decoded.UniqueId = 0;
                decoded.QuickSlot = QuickWeaponSlot.None;
                decoded.Mark = PlayerMark.Standard;
                return decoded;
            }

            var level = BuildLevel();
            return new BaseWeapon()
            {
                WeaponType = entry.WeaponType,
                Balance = entry.Balance,
                Manufacturer = entry.Manufacturer,
                ManufacturerGradeIndex = level,
                BodyPart = entry.Parts[0],
                GripPart = entry.Parts[1],
                BarrelPart = entry.Parts[2],
                SightPart = entry.Parts[3],
                StockPart = entry.Parts[4],
                ElementalPart = entry.Parts[5],
                Accessory1Part = entry.Parts[6],
                Accessory2Part = entry.Parts[7],
                MaterialPart = entry.Parts[8],
                PrefixPart = entry.Parts[9],
                TitlePart = entry.Parts[10],
                GameStage = level,
                UniqueId = 0,
                AssetLibrarySetId = entry.SetId,
            };
        }

        public static BaseItem BuildItem(CustomItemEntry entry)
        {
            if (entry == null || entry.IsWeapon == true)
            {
                return null;
            }

            if (entry.Code != null)
            {
                var decoded = DecodeCode(entry.Code) as BackpackItem;
                if (decoded == null)
                {
                    return null;
                }

                decoded.UniqueId = 0;
                decoded.Quantity = 1;
                decoded.Equipped = false;
                decoded.Mark = PlayerMark.Standard;
                return decoded;
            }

            var level = BuildLevel();
            return new BaseItem()
            {
                Item = entry.Item,
                Balance = entry.Balance,
                Manufacturer = entry.Manufacturer,
                ManufacturerGradeIndex = level,
                AlphaPart = entry.Parts[0],
                BetaPart = entry.Parts[1],
                GammaPart = entry.Parts[2],
                DeltaPart = entry.Parts[3],
                EpsilonPart = entry.Parts[4],
                ZetaPart = entry.Parts[5],
                EtaPart = entry.Parts[6],
                ThetaPart = entry.Parts[7],
                MaterialPart = entry.Parts[8],
                PrefixPart = entry.Parts[9],
                TitlePart = entry.Parts[10],
                GameStage = level,
                UniqueId = 0,
                AssetLibrarySetId = entry.SetId,
            };
        }

        // Built-in entries come out at the saved Sync All cap when
        // one is chosen, level 80 otherwise. Community entries keep
        // their author's level (same as Paste Code).
        private static int BuildLevel()
        {
            return SettingsViewModel.CurrentSyncAllCapChosen == true
                ? SettingsViewModel.CurrentSyncAllCapLevel
                : 80;
        }

        private static IPackableSlot DecodeCode(string code)
        {
            try
            {
                var start = code.IndexOf('(');
                var end = code.LastIndexOf(')');
                if (start < 0 || end <= start)
                {
                    return null;
                }

                var data = Convert.FromBase64String(
                    code.Substring(start + 1, end - start - 1));
                return BackpackDataHelper.Decode(data, Platform.PC);
            }
            catch (Exception)
            {
                return null;
            }
        }

        // -------------------------------------------------------
        // Community catalog fetch + cache. Failures are silent:
        // the caller keeps whatever GetAllEntries() already gave
        // it (cache or built-in only).
        // -------------------------------------------------------

        private static bool _RefreshStarted;

        // Kick off one background refresh per editor session.
        // onRefreshed runs on a background thread; callers marshal
        // to the UI thread themselves.
        public static void RefreshCommunityAsync(Action onRefreshed)
        {
            if (_RefreshStarted == true)
            {
                return;
            }
            _RefreshStarted = true;

            ThreadPool.QueueUserWorkItem(state =>
            {
                try
                {
                    var json = DownloadText(_CommunityItemsUrl);
                    if (json == null)
                    {
                        return;
                    }

                    // Validate before caching: a broken catalog must
                    // never replace a good cache.
                    var entries = ParseCommunityItems(json);
                    if (entries == null)
                    {
                        return;
                    }

                    var cachePath = AppPaths.CommunityItemsCachePath;
                    if (cachePath != null)
                    {
                        File.WriteAllText(cachePath, json, Encoding.UTF8);
                    }

                    DownloadScreenshots(entries);

                    if (onRefreshed != null)
                    {
                        onRefreshed();
                    }
                }
                catch (Exception)
                {
                    // Offline / blocked / malformed: keep the cache.
                }
            });
        }

        private static List<CustomItemEntry> LoadCachedCommunityEntries()
        {
            try
            {
                var cachePath = AppPaths.CommunityItemsCachePath;
                if (cachePath == null || File.Exists(cachePath) == false)
                {
                    return new List<CustomItemEntry>();
                }

                var entries = ParseCommunityItems(
                    File.ReadAllText(cachePath, Encoding.UTF8));
                return entries ?? new List<CustomItemEntry>();
            }
            catch (Exception)
            {
                return new List<CustomItemEntry>();
            }
        }

        // items.json schema (source of truth in the community repo):
        // { "items": [ { "name", "author", "type", "description",
        //   "code", "screenshot", "date_added", "note" } ] }
        // Entries without a decodable code are skipped, never fatal.
        private static List<CustomItemEntry> ParseCommunityItems(string json)
        {
            JsonValue root;
            try
            {
                root = JsonParser.Parse(json);
            }
            catch (Exception)
            {
                return null;
            }

            var rootObject = root as JsonObject;
            if (rootObject == null ||
                rootObject.TryGetValue("items", out var itemsValue) == false)
            {
                return null;
            }

            var items = itemsValue as JsonArray;
            if (items == null)
            {
                return null;
            }

            var entries = new List<CustomItemEntry>();
            foreach (var itemValue in items.Items)
            {
                var item = itemValue as JsonObject;
                if (item == null)
                {
                    continue;
                }

                var name = GetString(item, "name");
                var code = GetString(item, "code");
                if (string.IsNullOrEmpty(name) == true ||
                    string.IsNullOrEmpty(code) == true)
                {
                    continue;
                }

                var decoded = DecodeCode(code);
                if (decoded == null)
                {
                    continue;
                }

                var screenshot = GetString(item, "screenshot");
                if (string.IsNullOrEmpty(screenshot) == false)
                {
                    _ScreenshotRelativePaths[name] = screenshot;
                }

                entries.Add(new CustomItemEntry()
                {
                    Name = name,
                    Group = "Community",
                    Type = GetString(item, "type") ?? "Custom",
                    Description = GetString(item, "description") ?? string.Empty,
                    Note = GetString(item, "note"),
                    Author = GetString(item, "author"),
                    IsWeapon = decoded is BackpackWeapon,
                    SetId = decoded.AssetLibrarySetId,
                    Code = code,
                    ScreenshotPath = ScreenshotCachePath(screenshot),
                });
            }

            return entries;
        }

        private static string GetString(JsonObject obj, string name)
        {
            if (obj.TryGetValue(name, out var value) == false)
            {
                return null;
            }

            var str = value as JsonString;
            return str != null ? str.Value : null;
        }

        private static string ScreenshotCachePath(string screenshot)
        {
            if (string.IsNullOrEmpty(screenshot) == true)
            {
                return null;
            }

            var folder = AppPaths.CommunityScreenshotsFolder;
            if (folder == null)
            {
                return null;
            }

            var fileName = Path.GetFileName(screenshot.Replace('/', Path.DirectorySeparatorChar));
            if (string.IsNullOrEmpty(fileName) == true)
            {
                return null;
            }

            var path = Path.Combine(folder, fileName);
            return File.Exists(path) == true ? path : null;
        }

        private static void DownloadScreenshots(List<CustomItemEntry> entries)
        {
            var folder = AppPaths.CommunityScreenshotsFolder;
            if (folder == null)
            {
                return;
            }

            foreach (var entry in entries)
            {
                if (entry.ScreenshotPath != null)
                {
                    continue;
                }

                // The screenshot field is a repo-relative path; the
                // cache file name is its file name (see
                // ScreenshotCachePath). Re-derive the URL from the
                // cached items.json entry order is fragile, so the
                // path rides along on the entry via a lookup below.
                var relative = _ScreenshotRelativePaths.TryGetValue(entry.Name, out var rel)
                    ? rel
                    : null;
                if (string.IsNullOrEmpty(relative) == true)
                {
                    continue;
                }

                var fileName = Path.GetFileName(relative.Replace('/', Path.DirectorySeparatorChar));
                var target = Path.Combine(folder, fileName);
                if (File.Exists(target) == true)
                {
                    entry.ScreenshotPath = target;
                    continue;
                }

                try
                {
                    var data = DownloadBytes(_CommunityRawBase + relative);
                    if (data != null && data.Length > 0)
                    {
                        File.WriteAllBytes(target, data);
                        entry.ScreenshotPath = target;
                    }
                }
                catch (Exception)
                {
                    // A missing screenshot never blocks the catalog.
                }
            }
        }

        private static readonly Dictionary<string, string> _ScreenshotRelativePaths =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static string DownloadText(string url)
        {
            var data = DownloadBytes(url);
            return data == null ? null : Encoding.UTF8.GetString(data);
        }

        private static byte[] DownloadBytes(string url)
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Timeout = 8000;
                request.ReadWriteTimeout = 8000;
                request.UserAgent = "TJ Ritzs Borderlands Save Editor";
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    if (response.StatusCode != HttpStatusCode.OK)
                    {
                        return null;
                    }

                    using (var stream = response.GetResponseStream())
                    {
                        if (stream == null)
                        {
                            return null;
                        }

                        var buffer = new byte[8192];
                        using (var memory = new MemoryStream())
                        {
                            int read;
                            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                            {
                                memory.Write(buffer, 0, read);
                                if (memory.Length > 4 * 1024 * 1024)
                                {
                                    return null;
                                }
                            }
                            return memory.ToArray();
                        }
                    }
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        // -------------------------------------------------------
        // Built-in catalog (generated from verified part data;
        // see custom-items-research.md). Do not hand-edit part
        // paths — regenerate from the decoded catalog instead.
        // -------------------------------------------------------

        private static readonly CustomItemEntry[] BuiltInEntries = new[]
        {
            new CustomItemEntry()
            {
                Name = "Wisp Jar — Blue (Shock)",
                Group = "Cut Content",
                Type = "Usable Item",
                Description = "Cut Bloody Harvest companion jar: a shock wisp follows you and zaps enemies.",
                Note = "Needs the Bloody Harvest DLC. Wisps can be unstable — back up your save.",
                IsWeapon = false,
                SetId = 5,
                Item = "GD_Flax_Items.Item.Item_Wisp",
                Balance = "GD_Flax_Items.Item.BalDef_Wisp",
                Manufacturer = "GD_Manufacturers.Manufacturers.Stock",
                Parts = new[] { "GD_Flax_Items.WispParts.WispPart_Blue", "None", "None", "None", "None", "None", "None", "None", "None", "GD_Flax_Items.WispParts.Prefix_Blue", "GD_Flax_Items.WispParts.Title_Wisp" },
            },
            new CustomItemEntry()
            {
                Name = "Wisp Jar — Red (Fire)",
                Group = "Cut Content",
                Type = "Usable Item",
                Description = "Cut Bloody Harvest companion jar: a fire wisp follows you and burns enemies.",
                Note = "Needs the Bloody Harvest DLC. Wisps can be unstable — back up your save.",
                IsWeapon = false,
                SetId = 5,
                Item = "GD_Flax_Items.Item.Item_Wisp",
                Balance = "GD_Flax_Items.Item.BalDef_Wisp",
                Manufacturer = "GD_Manufacturers.Manufacturers.Stock",
                Parts = new[] { "GD_Flax_Items.WispParts.WispPart_Red", "None", "None", "None", "None", "None", "None", "None", "None", "GD_Flax_Items.WispParts.Prefix_Red", "GD_Flax_Items.WispParts.Title_Wisp" },
            },
            new CustomItemEntry()
            {
                Name = "Wisp Jar — Yellow (Explosive)",
                Group = "Cut Content",
                Type = "Usable Item",
                Description = "Cut Bloody Harvest companion jar: an explosive wisp follows you.",
                Note = "Needs the Bloody Harvest DLC. Wisps can be unstable — back up your save.",
                IsWeapon = false,
                SetId = 5,
                Item = "GD_Flax_Items.Item.Item_Wisp",
                Balance = "GD_Flax_Items.Item.BalDef_Wisp",
                Manufacturer = "GD_Manufacturers.Manufacturers.Stock",
                Parts = new[] { "GD_Flax_Items.WispParts.WispPart_Yellow", "None", "None", "None", "None", "None", "None", "None", "None", "GD_Flax_Items.WispParts.Prefix_Yellow", "GD_Flax_Items.WispParts.Title_Wisp" },
            },
            new CustomItemEntry()
            {
                Name = "Wisp Jar — Green (Corrosive)",
                Group = "Cut Content",
                Type = "Usable Item",
                Description = "Cut Bloody Harvest companion jar: a corrosive wisp follows you.",
                Note = "Needs the Bloody Harvest DLC. Wisps can be unstable — back up your save.",
                IsWeapon = false,
                SetId = 5,
                Item = "GD_Flax_Items.Item.Item_Wisp",
                Balance = "GD_Flax_Items.Item.BalDef_Wisp",
                Manufacturer = "GD_Manufacturers.Manufacturers.Stock",
                Parts = new[] { "GD_Flax_Items.WispParts.WispPart_Green", "None", "None", "None", "None", "None", "None", "None", "None", "GD_Flax_Items.WispParts.Prefix_Green", "GD_Flax_Items.WispParts.Title_Wisp" },
            },
            new CustomItemEntry()
            {
                Name = "Candy — Red (Cherry Power Bomb)",
                Group = "Cut Content",
                Type = "Usable Item",
                Description = "Bloody Harvest candy: +100% damage while active.",
                Note = "Needs the Bloody Harvest DLC.",
                IsWeapon = false,
                SetId = 5,
                Item = "GD_Flax_Items.Item.Item_Candy_Red",
                Balance = "GD_Flax_Items.Item.BalDef_Candy_Red",
                Manufacturer = "GD_Manufacturers.Manufacturers.Stock",
                Parts = new[] { "GD_Flax_Items.CandyParts.CandyPart_Damage", "None", "None", "None", "None", "None", "None", "None", "None", "GD_Flax_Items.CandyParts.Prefix_Damage", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Candy — Blue (Fruit Punch)",
                Group = "Cut Content",
                Type = "Usable Item",
                Description = "Bloody Harvest candy: ammo regeneration while active.",
                Note = "Needs the Bloody Harvest DLC.",
                IsWeapon = false,
                SetId = 5,
                Item = "GD_Flax_Items.Item.Item_Candy_Blue",
                Balance = "GD_Flax_Items.Item.BalDef_Candy_Blue",
                Manufacturer = "GD_Manufacturers.Manufacturers.Stock",
                Parts = new[] { "GD_Flax_Items.CandyParts.CandyPart_Melee", "None", "None", "None", "None", "None", "None", "None", "None", "GD_Flax_Items.CandyParts.Prefix_Melee", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Candy — Green (Rock Candy)",
                Group = "Cut Content",
                Type = "Usable Item",
                Description = "Bloody Harvest candy: health regeneration and damage reduction while active.",
                Note = "Needs the Bloody Harvest DLC.",
                IsWeapon = false,
                SetId = 5,
                Item = "GD_Flax_Items.Item.Item_Candy_Green",
                Balance = "GD_Flax_Items.Item.BalDef_Candy_Green",
                Manufacturer = "GD_Manufacturers.Manufacturers.Stock",
                Parts = new[] { "GD_Flax_Items.CandyParts.CandyPart_Rock", "None", "None", "None", "None", "None", "None", "None", "None", "GD_Flax_Items.CandyParts.Prefix_Rock", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Candy — Yellow (Lemon Fizz)",
                Group = "Cut Content",
                Type = "Usable Item",
                Description = "Bloody Harvest candy: movement speed while active.",
                Note = "Needs the Bloody Harvest DLC.",
                IsWeapon = false,
                SetId = 5,
                Item = "GD_Flax_Items.Item.Item_Candy_Yellow",
                Balance = "GD_Flax_Items.Item.BalDef_Candy_Yellow",
                Manufacturer = "GD_Manufacturers.Manufacturers.Stock",
                Parts = new[] { "GD_Flax_Items.CandyParts.CandyPart_Haste", "None", "None", "None", "None", "None", "None", "None", "None", "GD_Flax_Items.CandyParts.Prefix_Haste", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Breakneck Banshee +6 Fleet/+5 Backdraft",
                Group = "Max+ Class Mods",
                Type = "Class Mod (Maya)",
                Description = "The maximum legit Banshee roll: +6 Fleet, +5 Backdraft. The speed build's class mod.",
                Note = "A legal roll — passes the game's sanity check.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_ClassMods.A_Item_Siren.ClassMod_Siren_Banshee",
                Balance = "GD_ItemGrades.ClassMods.BalDef_ClassMod_Siren_03_Rare",
                Manufacturer = "GD_Manufacturers.Manufacturers.Bandit",
                Parts = new[] { "GD_ClassMods.Specialization.Spec_AS2_BS3", "GD_ClassMods.StatPrimary.PrimaryStat_A5_B0_C0", "GD_ClassMods.StatPrimary02.PrimaryStat02_A0_B5_C0", "None", "None", "None", "None", "None", "GD_ClassMods.StatPenalty.StatPenalty_A0_B0_C5", "GD_ClassMods.Prefix_Siren.Prefix_Banshee_02_BreakneckBanshee", "GD_ClassMods.Title.Title_ClassMod" },
            },
            new CustomItemEntry()
            {
                Name = "Breakneck Banshee +6 Fleet/+5 Immolate",
                Group = "Max+ Class Mods",
                Type = "Class Mod (Maya)",
                Description = "Maximum legit Banshee roll: +6 Fleet, +5 Immolate.",
                Note = "A legal roll — passes the game's sanity check.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_ClassMods.A_Item_Siren.ClassMod_Siren_Banshee",
                Balance = "GD_ItemGrades.ClassMods.BalDef_ClassMod_Siren_03_Rare",
                Manufacturer = "GD_Manufacturers.Manufacturers.Bandit",
                Parts = new[] { "GD_ClassMods.Specialization.Spec_AS2_BS1", "GD_ClassMods.StatPrimary.PrimaryStat_A5_B0_C0", "GD_ClassMods.StatPrimary02.PrimaryStat02_A0_B5_C0", "None", "None", "None", "None", "None", "GD_ClassMods.StatPenalty.StatPenalty_A0_B0_C5", "GD_ClassMods.Prefix_Siren.Prefix_Banshee_02_BreakneckBanshee", "GD_ClassMods.Title.Title_ClassMod" },
            },
            new CustomItemEntry()
            {
                Name = "Unyielding Banshee +6 Immolate",
                Group = "Max+ Class Mods",
                Type = "Class Mod (Maya)",
                Description = "Maximum legit Banshee roll: +6 Immolate.",
                Note = "A legal roll — passes the game's sanity check.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_ClassMods.A_Item_Siren.ClassMod_Siren_Banshee",
                Balance = "GD_ItemGrades.ClassMods.BalDef_ClassMod_Siren_03_Rare",
                Manufacturer = "GD_Manufacturers.Manufacturers.Bandit",
                Parts = new[] { "GD_ClassMods.Specialization.Spec_AS1_BS2", "GD_ClassMods.StatPrimary.PrimaryStat_A0_B0_C0", "GD_ClassMods.StatPrimary02.PrimaryStat02_A0_B5_C0", "None", "None", "None", "None", "None", "GD_ClassMods.StatPenalty.StatPenalty_A0_B0_C5", "GD_ClassMods.Prefix_Siren.Prefix_Banshee_01_UnyieldingBanshee", "GD_ClassMods.Title.Title_ClassMod" },
            },
            new CustomItemEntry()
            {
                Name = "Legendary Siren Antagonist",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Class Mod (Maya)",
                Description = "Legendary Siren built on Antagonist shield parts: cooldown and gun damage with the Antagonist's spike effect.",
                Note = "Hybrid — unverified. Treat as Bank only unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod).",
                IsWeapon = false,
                SetId = 9,
                Item = "GD_ClassMods.A_Item_Siren.ClassMod_Siren_Z_LegendarySiren",
                Balance = "GD_Aster_ItemGrades.Shields.Aster_Seraph_Antagonist_Shield_Balance",
                Manufacturer = "GD_Manufacturers.Manufacturers.Maliwan",
                Parts = new[] { "GD_Shields.Body.Body7_Hyperion", "GD_Shields.Battery.Battery7_Hyperion", "GD_Shields.Capacitor.Capacitor7_Hyperion", "GD_Aster_Shields.Accessory.Accessory_Antagonist", "None", "None", "None", "None", "GD_Aster_Shields.Material.Aster_Seraph_Antagonist_Shield_Material", "GD_ClassMods.Prefix_Siren.Prefix_LegendarySiren", "GD_Aster_Shields.Titles.Title_Antagonist" },
            },
            new CustomItemEntry()
            {
                Name = "Insta-kill Launcher 1",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Rocket Launcher",
                Description = "Norfleet hybrid with stacked damage parts from the 2013 black-rarity era.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Launchers.A_Weapons.WT_Maliwan_Launcher",
                Balance = "GD_Weap_Launchers.A_Weapons_Unique.RL_Maliwan_Alien_Norfleet",
                Manufacturer = "GD_Manufacturers.Manufacturers.Maliwan",
                Parts = new[] { "GD_Weap_Launchers.Body.L_Body_Maliwan_4", "GD_Weap_Launchers.Barrel.L_Barrel_Alien_Maliwan_Norfleet", "GD_Weap_Launchers.Barrel.L_Barrel_Alien_Maliwan_Norfleet", "GD_Weap_Launchers.Barrel.L_Barrel_Alien_Maliwan_Norfleet", "GD_Weap_Launchers.Barrel.L_Barrel_Alien_Maliwan_Norfleet", "GD_Weap_Launchers.Barrel.L_Barrel_Alien_Maliwan_Norfleet", "GD_Weap_Launchers.Barrel.L_Barrel_Alien_Maliwan_Norfleet", "GD_Weap_Launchers.Barrel.L_Barrel_Alien_Maliwan_Norfleet", "GD_Weap_Launchers.Barrel.L_Barrel_Alien_Maliwan_Norfleet", "GD_Weap_Launchers.Name.Prefix.Prefix__Rocket", "GD_Weap_Launchers.Name.Title_Maliwan.Title_Barrel_Maliwan_Norfleet" },
            },
            new CustomItemEntry()
            {
                Name = "Insta-kill Launcher 2",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Rocket Launcher",
                Description = "Ahab (Gee's no-drop balance) hybrid with Norfleet and Badaboom parts stacked in.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 1,
                WeaponType = "GD_Weap_Launchers.A_Weapons.WT_Torgue_Launcher",
                Balance = "GD_Orchid_BossWeapons.RPG.Ahab.Orchid_Boss_Ahab_Balance_NODROP",
                Manufacturer = "GD_Manufacturers.Manufacturers.Torgue",
                Parts = new[] { "GD_Orchid_BossWeapons.RPG.Ahab.Orchid_Boss_Ahab_Body", "GD_Weap_Launchers.Grip.L_Grip_Bandit", "GD_Orchid_BossWeapons.RPG.Ahab.Orchid_Boss_Ahab_Barrel", "None", "GD_Weap_Launchers.Exhaust.L_Exhaust_Torgue", "GD_Weap_Launchers.Barrel.L_Barrel_Alien_Maliwan_Norfleet", "GD_Weap_Shotgun.Barrel.SG_Barrel_Torgue", "GD_Weap_Launchers.Barrel.L_Barrel_Bandit_BadaBoom", "GD_Weap_Launchers.ManufacturerMaterials.Mat_Tediore_4", "GD_Weap_Launchers.Name.Prefix_Torgue.Prefix_Grip1_Blade", "GD_Weap_Launchers.Name.Title_Bandit.Title_Legendary_Badaboom" },
            },
            new CustomItemEntry()
            {
                Name = "Insta-kill Launcher 3",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Rocket Launcher",
                Description = "Nukem hybrid with stacked damage parts.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Launchers.A_Weapons.WT_Torgue_Launcher",
                Balance = "GD_Weap_Launchers.A_Weapons_Legendary.RL_Torgue_5_Nukem",
                Manufacturer = "GD_Manufacturers.Manufacturers.Torgue",
                Parts = new[] { "GD_Weap_Launchers.Body.L_Body_Torgue_4", "GD_Weap_Launchers.Grip.L_Grip_Torgue", "GD_Weap_Launchers.Barrel.L_Barrel_Torgue_Nukem", "GD_Weap_Shotgun.Barrel.SG_Barrel_Torgue", "GD_Weap_Launchers.Exhaust.L_Exhaust_Torgue", "GD_Weap_Shotgun.Barrel.SG_Barrel_Torgue", "GD_Weap_Shotgun.Barrel.SG_Barrel_Torgue", "GD_Weap_Shotgun.Barrel.SG_Barrel_Torgue", "GD_Weap_Shotgun.ManufacturerMaterials.Mat_Jakobs_5_Legendary", "None", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Unlimited-Ammo Conference Call",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Shotgun",
                Description = "Conference Call with Infinity infinite-ammo behaviour grafted on.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Shotgun.A_Weapons.WT_Hyperion_Shotgun",
                Balance = "GD_Weap_Shotgun.A_Weapons_Legendary.SG_Hyperion_5_ConferenceCall",
                Manufacturer = "GD_Manufacturers.Manufacturers.Hyperion",
                Parts = new[] { "GD_Weap_Shotgun.Body.SG_Body_Hyperion_4", "GD_Weap_Shotgun.Grip.SG_Grip_Jakobs", "GD_Weap_Shotgun.Barrel.SG_Barrel_Hyperion_ConferenceCall", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_Shotgun.Stock.SG_Stock_Jakobs", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_Shotgun.Name.Prefix_Hyperion.Prefix_Barrel_Hyperion_Accuracy", "GD_Weap_AssaultRifle.Name.Title_Vladof.Title_Legendary_Shredifier" },
            },
            new CustomItemEntry()
            {
                Name = "Rapid Conference Call",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Shotgun",
                Description = "Conference Call with stacked fire-rate parts.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Shotgun.A_Weapons.WT_Hyperion_Shotgun",
                Balance = "GD_Weap_Shotgun.A_Weapons_Legendary.SG_Hyperion_5_ConferenceCall",
                Manufacturer = "GD_Manufacturers.Manufacturers.Hyperion",
                Parts = new[] { "GD_Weap_Shotgun.Body.SG_Body_Hyperion_4", "GD_Weap_Shotgun.Grip.SG_Grip_Jakobs", "GD_Weap_Shotgun.Barrel.SG_Barrel_Hyperion_ConferenceCall", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_Shotgun.Stock.SG_Stock_Jakobs", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_Shotgun.Name.Prefix_Hyperion.Prefix_Barrel_Hyperion_Accuracy", "GD_Weap_AssaultRifle.Name.Title_Vladof.Title_Legendary_Shredifier" },
            },
            new CustomItemEntry()
            {
                Name = "Infinity 38.2 Fire Rate",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Pistol",
                Description = "Infinity with fire-rate parts stacked to 38.2 (legit max is 10.4).",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Pistol.A_Weapons.WeaponType_Vladof_Pistol",
                Balance = "GD_Weap_Pistol.A_Weapons_Legendary.Pistol_Vladof_5_Infinity",
                Manufacturer = "GD_Manufacturers.Manufacturers.Vladof",
                Parts = new[] { "GD_Weap_Pistol.Body.Pistol_Body_Vladof_4", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "None", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Rocket Assault Rifle",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Assault Rifle",
                Description = "Shredifier balance firing rockets.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_AssaultRifle.A_Weapons.WT_Vladof_AssaultRifle",
                Balance = "GD_Weap_AssaultRifle.A_Weapons_Legendary.AR_Vladof_5_Sherdifier",
                Manufacturer = "GD_Manufacturers.Manufacturers.Vladof",
                Parts = new[] { "GD_Weap_AssaultRifle.Body.AR_Body_Vladof_4", "GD_Weap_AssaultRifle.Grip.AR_Grip_Vladof", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_Launchers.Barrel.L_Barrel_Bandit_BadaBoom", "GD_Weap_AssaultRifle.Stock.AR_Stock_Vladof", "GD_Weap_Launchers.Barrel.L_Barrel_Bandit_BadaBoom", "GD_Weap_Launchers.Barrel.L_Barrel_Bandit_BadaBoom", "GD_Weap_Launchers.Barrel.L_Barrel_Bandit_BadaBoom", "GD_Weap_AssaultRifle.ManufacturerMaterials.Mat_Vladof_5_Legendary", "GD_Weap_Shared_Names.Name.Prefix_Vladof.Prefix_Grip_Vladof", "GD_Weap_Launchers.Name.Title_Bandit.Title_Legendary_Badaboom" },
            },
            new CustomItemEntry()
            {
                Name = "Nuke Assault Rifle",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Assault Rifle",
                Description = "Shredifier balance firing Nukem nukes.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_AssaultRifle.A_Weapons.WT_Vladof_AssaultRifle",
                Balance = "GD_Weap_AssaultRifle.A_Weapons_Legendary.AR_Vladof_5_Sherdifier",
                Manufacturer = "GD_Manufacturers.Manufacturers.Vladof",
                Parts = new[] { "GD_Weap_AssaultRifle.Body.AR_Body_Vladof_4", "GD_Weap_AssaultRifle.Grip.AR_Grip_Vladof", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_Launchers.Barrel.L_Barrel_Torgue_Nukem", "GD_Weap_AssaultRifle.Stock.AR_Stock_Vladof", "GD_Weap_Launchers.Barrel.L_Barrel_Torgue_Nukem", "GD_Weap_AssaultRifle.Accessory.AR_Accessory_Shroud1_MagSize", "GD_Weap_Launchers.Barrel.L_Barrel_Torgue_Nukem", "GD_Weap_AssaultRifle.ManufacturerMaterials.Mat_Vladof_5_Legendary", "GD_Weap_AssaultRifle.Name.Prefix_Vladof.Prefix_Shroud1_MagSize", "GD_Weap_Launchers.Name.Title_Torgue.Title_Legendary_Nukem" },
            },
            new CustomItemEntry()
            {
                Name = "Unlimited-Ammo Nuke Launcher",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Rocket Launcher",
                Description = "Nukem with Infinity infinite ammo.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Launchers.A_Weapons.WT_Torgue_Launcher",
                Balance = "GD_Weap_Launchers.A_Weapons_Legendary.RL_Torgue_5_Nukem",
                Manufacturer = "GD_Manufacturers.Manufacturers.Torgue",
                Parts = new[] { "GD_Weap_Launchers.Body.L_Body_Torgue_4", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Launchers.Barrel.L_Barrel_Torgue_Nukem", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "None", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Unlimited-Ammo Nuke Shotgun",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Shotgun",
                Description = "Shotgun 1340 balance firing infinite nukes.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Shotgun.A_Weapons.WT_Hyperion_Shotgun",
                Balance = "GD_Weap_Shotgun.A_Weapons_Unique.SG_Hyperion_3_Shotgun1340",
                Manufacturer = "GD_Manufacturers.Manufacturers.Hyperion",
                Parts = new[] { "GD_Weap_Shotgun.Body.SG_Body_Hyperion_3", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Launchers.Barrel.L_Barrel_Torgue_Nukem", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Launchers.Barrel.L_Barrel_Torgue_Nukem", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Launchers.Barrel.L_Barrel_Torgue_Nukem", "None", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Mini Gun",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Assault Rifle",
                Description = "Shredifier with stacked fire-rate parts — a minigun hose.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_AssaultRifle.A_Weapons.WT_Vladof_AssaultRifle",
                Balance = "GD_Weap_AssaultRifle.A_Weapons_Legendary.AR_Vladof_5_Sherdifier",
                Manufacturer = "GD_Manufacturers.Manufacturers.Vladof",
                Parts = new[] { "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Vladof_Shredifier", "GD_Weap_AssaultRifle.Name.Prefix_Vladof.Prefix_Assault", "GD_Weap_AssaultRifle.Name.Title_Vladof.Title_Legendary_Shredifier" },
            },
            new CustomItemEntry()
            {
                Name = "Rocket Jumper",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Rocket Launcher",
                Description = "Self-knockback build for rocket jumping. Bring a huge shield.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_AssaultRifle.A_Weapons.WT_Vladof_AssaultRifle",
                Balance = "GD_Weap_AssaultRifle.A_Weapons_Legendary.AR_Vladof_5_Sherdifier",
                Manufacturer = "GD_Manufacturers.Manufacturers.Vladof",
                Parts = new[] { "GD_Weap_AssaultRifle.Body.AR_Body_Vladof_4", "GD_Weap_AssaultRifle.Grip.AR_Grip_Vladof", "GD_Weap_Shotgun.Barrel.SG_Barrel_Jakobs", "GD_Weap_Launchers.Barrel.L_Barrel_Bandit_BadaBoom", "GD_Weap_AssaultRifle.Stock.AR_Stock_Vladof", "GD_Weap_Launchers.Barrel.L_Barrel_Bandit_BadaBoom", "GD_Weap_Launchers.Barrel.L_Barrel_Bandit_BadaBoom", "GD_Weap_Launchers.Barrel.L_Barrel_Bandit_BadaBoom", "GD_Weap_Shotgun.Barrel.SG_Barrel_Jakobs", "GD_Weap_Shared_Names.Name.Prefix_Vladof.Prefix_Grip_Vladof", "GD_Weap_Launchers.Name.Title_Bandit.Title_Legendary_Badaboom" },
            },
            new CustomItemEntry()
            {
                Name = "Nuke Pistol",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Pistol",
                Description = "Jakobs pistol firing Nukem nukes.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Pistol.A_Weapons.WeaponType_Jakobs_Pistol",
                Balance = "GD_Weap_Pistol.A_Weapons.Pistol_Jakobs_4_VeryRare",
                Manufacturer = "None",
                Parts = new[] { "GD_Weap_Pistol.Body.Pistol_Body_Jakobs_4", "GD_Weap_Pistol.Grip.Pistol_Grip_Jakobs", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Jakobs", "GD_Weap_Shotgun.Barrel.SG_Barrel_Torgue", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Jakobs", "GD_Weap_Launchers.Barrel.L_Barrel_Torgue_Nukem", "GD_Weap_Pistol.Accessory.Pistol_Accessory_Tech_2_Damage", "GD_Weap_Pistol.Accessory.Pistol_Accessory_Laser_Double", "GD_Weap_SniperRifles.ManufacturerMaterials.Material_Hyperion_4", "GD_Weap_Pistol.Name.Prefix.Prefix_Tech1_Mag", "GD_Weap_Launchers.Name.Title_Torgue.Title_Legendary_Nukem" },
            },
            new CustomItemEntry()
            {
                Name = "Madhous! Pistol",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Pistol",
                Description = "Infinity balance with Madhous! bouncing-bullet behaviour.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Pistol.A_Weapons.WeaponType_Vladof_Pistol",
                Balance = "GD_Weap_Pistol.A_Weapons_Legendary.Pistol_Vladof_5_Infinity",
                Manufacturer = "GD_Manufacturers.Manufacturers.Vladof",
                Parts = new[] { "GD_Weap_Pistol.Body.Pistol_Body_Vladof_4", "GD_Weap_SniperRifles.Barrel.SR_Barrel_Alien_Longbow", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Alien", "GD_Weap_Shotgun.Barrel.SG_Barrel_Tediore_Octo", "GD_Weap_Shotgun.Barrel.SG_Barrel_Torgue", "GD_Weap_Pistol.elemental.Pistol_Elemental_Fire", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Bandit_Madhouse", "GD_Weap_AssaultRifle.Barrel.AR_Barrel_Bandit_Madhouse", "GD_Weap_Shotgun.ManufacturerMaterials.Mat_Tediore_3_Octo", "GD_Weap_Pistol.Name.Prefix_Vladof.Prefix_Elemental_Incendiary", "GD_Weap_AssaultRifle.Name.Title_Bandit.Title_Legendary_Madhouse" },
            },
            new CustomItemEntry()
            {
                Name = "Norfleet Infinity",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Pistol",
                Description = "Infinity balance firing Norfleet orbs with infinite ammo.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Pistol.A_Weapons.WeaponType_Vladof_Pistol",
                Balance = "GD_Weap_Pistol.A_Weapons_Legendary.Pistol_Vladof_5_Infinity",
                Manufacturer = "GD_Manufacturers.Manufacturers.Vladof",
                Parts = new[] { "GD_Weap_Pistol.Body.Pistol_Body_Vladof_4", "GD_Weap_Pistol.Grip.Pistol_Grip_Jakobs", "GD_Weap_Launchers.Barrel.L_Barrel_Alien_Maliwan_Norfleet", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Launchers.elemental.RL_Elemental_Slag", "GD_Weap_SniperRifles.Barrel.SR_Barrel_Alien_Longbow", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Shotgun.ManufacturerMaterials.Mat_Hyperion_5_Legendary", "GD_Weap_Launchers.Name.Prefix_Vladof.Prefix_Elemental_Slag", "GD_Weap_Pistol.Name.Title_Vladof.Title_Legendary_Infinity" },
            },
            new CustomItemEntry()
            {
                Name = "Modded Rubi",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Pistol",
                Description = "Norfleet balance dressed as a Rubi — the old modded Rubi build.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 9,
                WeaponType = "GD_Weap_Launchers.A_Weapons.WT_Torgue_Launcher",
                Balance = "GD_Weap_Launchers.A_Weapons_Unique.RL_Maliwan_Alien_Norfleet",
                Manufacturer = "GD_Manufacturers.Manufacturers.Torgue",
                Parts = new[] { "GD_Weap_Shotgun.Body.SG_Body_Torgue_4", "GD_Weap_Shotgun.Grip.SG_Grip_Tediore", "GD_Aster_Weapons.Shotguns.SG_Barrel_Alien_Swordsplosion", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Maliwan_Rubi", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Shotgun.Accessory.SG_Accessory_VerticalGrip", "GD_Weap_Shotgun.Accessory.SG_Accessory_VerticalGrip", "GD_Weap_Shotgun.Accessory.SG_Accessory_VerticalGrip", "GD_Weap_Shotgun.Accessory.SG_Accessory_VerticalGrip", "GD_Weap_Shotgun.Name.Prefix_Torgue.Prefix_VerticalGrip_Stability", "GD_Aster_Weapons.Name.Title.Title__Unique_Swordsplosion" },
            },
            new CustomItemEntry()
            {
                Name = "Mega Jump Gun",
                Group = "Hybrids — Bank / sanity check off",
                Type = "SMG",
                Description = "Extreme self-knockback jump gun.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_SMG.A_Weapons.WT_SMG_Bandit",
                Balance = "GD_Weap_SMG.A_Weapons.SMG_Bandit_5_Alien",
                Manufacturer = "GD_Manufacturers.Manufacturers.Tediore",
                Parts = new[] { "GD_Weap_SMG.Body.SMG_Body_Bandit_VarC", "None", "GD_Weap_SMG.Barrel.SMG_Barrel_Alien_Bandit", "None", "None", "None", "GD_Weap_SMG.Accessory.SMG_Accessory_Body1_Accurate", "None", "GD_Weap_SMG.ManufacturerMaterials.Mat_Bandit_4", "GD_Weap_SMG.Name.Prefix_Tediore.Prefix_Body1_Accurate", "GD_Weap_SMG.Name.Title.Title_PlasmaCaster" },
            },
            new CustomItemEntry()
            {
                Name = "1M Shield",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Shield",
                Description = "Capacity parts stacked to roughly one million shield.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_Shields.A_Item.Shield_Chimera_05_Legendary",
                Balance = "GD_ItemGrades.Shields.ItemGrade_Gear_Shield_Chimera_05_Legendary",
                Manufacturer = "GD_Manufacturers.Manufacturers.Anshin",
                Parts = new[] { "GD_Shields.Material.Material5_Legendary_Juggernaut", "GD_Shields.Material.Material5_Legendary_Juggernaut", "GD_Shields.Material.Material5_Legendary_Juggernaut", "GD_Shields.Material.Material5_Legendary_Juggernaut", "GD_Shields.Material.Material5_Legendary_Juggernaut", "GD_Shields.Material.Material5_Legendary_Juggernaut", "GD_Shields.Material.Material5_Legendary_Juggernaut", "GD_Shields.Material.Material5_Legendary_Juggernaut", "GD_Shields.Material.Material5_Legendary_Juggernaut", "None", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Rainbow Bee",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Shield",
                Description = "Bee with multiple elemental capacitors stacked.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_Shields.A_Item.Shield_Impact_05_Legendary",
                Balance = "GD_ItemGrades.Shields.ItemGrade_Gear_Shield_Impact_05_Legendary",
                Manufacturer = "None",
                Parts = new[] { "GD_Shields.Material.Material5_Legendary_Impact", "GD_Shields.Material.Material5_Legendary_Impact", "GD_Shields.Material.Material5_Legendary_Impact", "GD_Shields.Accessory.Accessory7_Impact_Legendary", "GD_Shields.Capacitor.Capacitor5_Maliwan_CorrosiveRes", "GD_Shields.Capacitor.Capacitor5_Maliwan_FireRes", "GD_Shields.Capacitor.Capacitor5_Maliwan_ShockRes", "GD_Shields.Capacitor.Capacitor6_Torgue_ExplosiveRes", "GD_Shields.Material.Material5_Legendary_Impact", "None", "GD_Shields.Titles.Title_Impact05_Legendary" },
            },
            new CustomItemEntry()
            {
                Name = "Fire+Corrosive Bee",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Shield",
                Description = "Bee immune to both fire and corrosive (a legit Bee takes one immunity).",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_Shields.A_Item.Shield_Impact_05_Legendary",
                Balance = "GD_ItemGrades.Shields.ItemGrade_Gear_Shield_Impact_05_Legendary",
                Manufacturer = "GD_Manufacturers.Manufacturers.Hyperion",
                Parts = new[] { "GD_Shields.Body.Body6_Torgue", "GD_Shields.Battery.Battery8_Pangolin", "GD_Shields.Capacitor.Capacitor8_Pangolin", "GD_Shields.Accessory.Accessory7_Impact_Legendary", "GD_Shields.Capacitor.Capacitor5_Maliwan_FireRes", "GD_Shields.Capacitor.Capacitor5_Maliwan_CorrosiveRes", "None", "None", "GD_Shields.Material.Material5_Legendary_Impact", "None", "GD_Shields.Titles.Title_Impact05_Legendary" },
            },
            new CustomItemEntry()
            {
                Name = "Modded Magic Missile",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Grenade Mod",
                Description = "Magic Missile with stacked grenade parts.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = false,
                SetId = 9,
                Item = "GD_Aster_GrenadeMods.A_Item.GrenadeMod_MagicSpell",
                Balance = "GD_Aster_GrenadeMods.A_Item.GM_MagicMissileRare",
                Manufacturer = "GD_Manufacturers.Manufacturers.Maliwan",
                Parts = new[] { "None", "GD_Aster_GrenadeMods.Delivery.Delivery_MagicMissileRare", "GD_GrenadeMods.Trigger.Trigger_Grade0", "GD_GrenadeMods.Accessory.Accessory_Shock_Grade4", "GD_GrenadeMods.Damage.Damage_Grade5", "GD_GrenadeMods.DamageRadius.DamageRadius_Normal", "GD_GrenadeMods.ChildCount.ChildCount_Grade2", "GD_GrenadeMods.StatusDamage.StatusDamage_Grade4", "GD_GrenadeMods.Material.Material_Maliwan_4_VeryRare", "None", "GD_Aster_GrenadeMods.Title.Title_MagicMissile" },
            },
            new CustomItemEntry()
            {
                Name = "Modded Vitality Relic",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Relic",
                Description = "Vitality relic with its health bonus part repeated across slots.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_Artifacts.A_Item.Artifact_Vitality",
                Balance = "GD_Artifacts.A_Item.A_Vitality_Rare",
                Manufacturer = "GD_Manufacturers.Artifacts.Artifact_TypeA",
                Parts = new[] { "GD_Artifacts.Enable1st.EnableFirst_Effect1", "GD_Artifacts.Enable2nd.EnableSecond_Effect2", "GD_Shields.Capacitor.Capacitor6_Torgue_ExplosiveRes", "GD_Shields.Capacitor.Capacitor5_Maliwan_FireRes", "GD_Shields.Capacitor.Capacitor5_Maliwan_ShockRes", "GD_Shields.Capacitor.Capacitor5_Maliwan_CorrosiveRes", "GD_Artifacts.Upgrade.Upgrade_Grade15", "GD_Artifacts.Upgrade.Upgrade_Grade15", "GD_Artifacts.Upgrade.Upgrade_Grade15", "None", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Modded Strength Relic",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Relic",
                Description = "Strength relic with melee parts repeated across slots.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_Artifacts.A_Item.Artifact_Strength",
                Balance = "GD_Artifacts.A_Item.A_Strength_Rare",
                Manufacturer = "GD_Manufacturers.Artifacts.Artifact_TypeC",
                Parts = new[] { "GD_Artifacts.Enable1st.EnableFirst_Effect1", "GD_Artifacts.Enable2nd.EnableSecond_Effect2", "GD_Artifacts.Upgrade.Upgrade_Grade15", "GD_Artifacts.Upgrade.Upgrade_Grade15", "GD_Artifacts.Upgrade.Upgrade_Grade15", "GD_Artifacts.Upgrade.Upgrade_Grade15", "GD_Artifacts.Upgrade.Upgrade_Grade15", "GD_Artifacts.Upgrade.Upgrade_Grade15", "GD_Artifacts.Upgrade.Upgrade_Grade15", "None", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Modded XP Relic",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Relic",
                Description = "Moxxi's Endowment with XP-bonus parts stacked.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_Artifacts.A_Item_Unique.Artifact_Endowment",
                Balance = "GD_Artifacts.A_Item_Unique.A_Endowment",
                Manufacturer = "GD_Manufacturers.Artifacts.Artifact_TypeA",
                Parts = new[] { "GD_Artifacts.Enable1st.EnableFirst_Effect1", "GD_Artifacts.Upgrade.Upgrade_Grade11", "GD_Artifacts.Upgrade.Upgrade_Grade11", "GD_Artifacts.Upgrade.Upgrade_Grade11", "GD_Artifacts.Upgrade.Upgrade_Grade11", "GD_Artifacts.Upgrade.Upgrade_Grade11", "GD_Artifacts.Body.Body_Endowment", "GD_Artifacts.Upgrade.Upgrade_Grade11", "GD_Artifacts.Upgrade.Upgrade_Grade11", "None", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Unstoppable Pointman",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Class Mod (Axton)",
                Description = "Pointman with Grit parts repeated — near-invincible with 5 points in Grit.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_ClassMods.A_Item_Soldier.ClassMod_Soldier_Pointman",
                Balance = "GD_ItemGrades.ClassMods.BalDef_ClassMod_Soldier_04_VeryRare",
                Manufacturer = "GD_Manufacturers.Manufacturers.Anshin",
                Parts = new[] { "GD_ClassMods.Specialization.Spec_AS2_BS1", "GD_ClassMods.Specialization.Spec_AS2_BS1", "GD_ClassMods.Specialization.Spec_AS2_BS1", "GD_ClassMods.Specialization.Spec_AS2_BS1", "GD_ClassMods.Specialization.Spec_AS2_BS1", "GD_ClassMods.Specialization.Spec_AS2_BS1", "GD_ClassMods.Specialization.Spec_AS2_BS1", "GD_ClassMods.Specialization.Spec_AS2_BS1", "GD_ClassMods.Specialization.Spec_AS2_BS1", "GD_ClassMods.Prefix_Soldier.Prefix_Pointman_02_UnstoppablePointman", "GD_ClassMods.Title.Title_ClassMod" },
            },
            new CustomItemEntry()
            {
                Name = "Breakneck Banshee +22 Fleet",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Class Mod (Maya)",
                Description = "Banshee with the Fleet part repeated in eight slots: +22 Fleet.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = false,
                SetId = 0,
                Item = "GD_ClassMods.A_Item_Siren.ClassMod_Siren_Banshee",
                Balance = "GD_ItemGrades.ClassMods.BalDef_ClassMod_Siren_03_Rare",
                Manufacturer = "GD_Manufacturers.Manufacturers.Bandit",
                Parts = new[] { "GD_ClassMods.Specialization.Spec_AS2_BS3", "GD_ClassMods.Specialization.Spec_AS2_BS3", "GD_ClassMods.Specialization.Spec_AS2_BS3", "GD_ClassMods.Specialization.Spec_AS2_BS3", "GD_ClassMods.Specialization.Spec_AS2_BS3", "GD_ClassMods.Specialization.Spec_AS2_BS3", "GD_ClassMods.Specialization.Spec_AS2_BS3", "GD_ClassMods.Specialization.Spec_AS2_BS3", "GD_ClassMods.Specialization.Spec_AS2_BS3", "GD_ClassMods.Prefix_Siren.Prefix_Banshee_02_BreakneckBanshee", "GD_ClassMods.Title.Title_ClassMod" },
            },
            new CustomItemEntry()
            {
                Name = "Modded Rough Rider",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Shield",
                Description = "Rough Rider with capacity driven to zero for Fleet builds.",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = false,
                SetId = 4,
                Item = "GD_Sage_Shields.A_Item_Custom.Shield_Buckler",
                Balance = "GD_Sage_Shields.A_Item_Custom.S_BucklerShield",
                Manufacturer = "GD_Manufacturers.Manufacturers.Jakobs",
                Parts = new[] { "GD_Shields.Material.Material5_Legendary_Roid_ThresherRaid", "GD_Shields.Material.Material5_Legendary_Roid_ThresherRaid", "GD_Shields.Material.Material5_Legendary_Roid_ThresherRaid", "GD_Shields.Accessory.Accessory8_Juggernaut_Legendary", "GD_Shields.Material.Material5_Legendary_Roid_ThresherRaid", "GD_Shields.Material.Material5_Legendary_Roid_ThresherRaid", "GD_Shields.Material.Material5_Legendary_Roid_ThresherRaid", "GD_Shields.Material.Material5_Legendary_Roid_ThresherRaid", "GD_Shields.Material.Material5_Legendary_Roid_ThresherRaid", "None", "None" },
            },
            new CustomItemEntry()
            {
                Name = "Slag Infinity",
                Group = "Hybrids — Bank / sanity check off",
                Type = "Pistol",
                Description = "Infinity with a slag elemental part — a combo the game never rolls. Authored from parts (the circulating 'slag' codes decode to Shock).",
                Note = "Hybrid — the game deletes it on load unless the sanity check is disabled (Settings → Game Patches in this editor, OpenBLCMM hex edit, or the Sanity Saver SDK mod). Keep it in the Bank.",
                IsWeapon = true,
                SetId = 0,
                WeaponType = "GD_Weap_Pistol.A_Weapons.WeaponType_Vladof_Pistol",
                Balance = "GD_Weap_Pistol.A_Weapons_Legendary.Pistol_Vladof_5_Infinity",
                Manufacturer = "GD_Manufacturers.Manufacturers.Vladof",
                Parts = new[] { "GD_Weap_Pistol.Body.Pistol_Body_Vladof_4", "GD_Weap_Pistol.Grip.Pistol_Grip_Maliwan", "GD_Weap_Pistol.Barrel.Pistol_Barrel_Vladof_Infinity", "GD_Weap_Pistol.Sight.Pistol_Sight_Maliwan", "None", "GD_Weap_Pistol.elemental.Pistol_Elemental_Slag", "GD_Weap_Pistol.Accessory.Pistol_Accessory_Tech_1_Mag", "None", "GD_Weap_Pistol.ManufacturerMaterials.Mat_Vladof_5_Legendary", "None", "GD_Weap_Pistol.Name.Title_Vladof.Title_Legendary_Infinity" },
            },
            new CustomItemEntry()
            {
                Name = "ERROR MESSAGE ERROR MESSAGE",
                Group = "Cut Content",
                Type = "Rocket Launcher",
                Description = "Master Gee's behind-the-scenes Ahab launcher with its ERROR MESSAGE title. Unobtainable in normal play.",
                Note = "Built from the balance's own parts. Needs the Captain Scarlett DLC.",
                IsWeapon = true,
                SetId = 1,
                WeaponType = "GD_Weap_Launchers.A_Weapons.WT_Torgue_Launcher",
                Balance = "GD_Orchid_BossWeapons.RPG.Ahab.Orchid_Boss_Ahab_Balance_NODROP",
                Manufacturer = "GD_Manufacturers.Manufacturers.Torgue",
                Parts = new[] { "GD_Orchid_BossWeapons.RPG.Ahab.Orchid_Boss_Ahab_Body", "None", "GD_Orchid_BossWeapons.RPG.Ahab.Orchid_Boss_Ahab_Barrel", "None", "None", "None", "None", "None", "GD_Weap_Launchers.ManufacturerMaterials.Mat_Tediore_4", "None", "GD_Orchid_BossWeapons.Name.Title.Title__Unique_ERRORMESSAGE" },
            },        };
    }
}
