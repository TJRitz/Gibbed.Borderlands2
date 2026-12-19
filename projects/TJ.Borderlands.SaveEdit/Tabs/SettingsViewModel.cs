/* Copyright (c) 2019 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

// Settings tab — added 2026-11-29 for the TJRitz fork. App-level settings
// (not per-save): a named theme (ninety-one themes: five presets, twelve
// Weeknd album themes, six Vault Hunters, seven manufacturers, thirty-four
// locations, ten rarities, sixteen characters, or Custom with the user's
// own colours picked in the Settings tab), which
// sections are hidden from the section dropdown, and auto-maximize. Added 2026-11-30:
// update check on startup, backups on open, last folder, overwrite prompt, text size,
// Custom title font, and dropdown/tabs navigation. Settings persist to
// SaveEdit.settings.json next to the exe, using Newtonsoft.Json (the
// hand-rolled Helpers/Json.cs retired 2026-12-17). A missing or corrupt file
// falls back to defaults. The shell reads the static accessors
// (CurrentTheme, CurrentAutoMaximize, IsSectionHidden) to apply the theme
// and filter the dropdown; the Settings tab itself just edits the values.
// The custom colours live under "customTheme" in the same file, one
// "#RRGGBB" string per Tj* brush; the Custom theme defaults to the
// Borderlands Orange colours until the user changes them.

using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveEdit.Games;
using Microsoft.Win32;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(SettingsViewModel))]
    internal class SettingsViewModel : TjPropertyChangedBase
    {
        // Every section the dropdown can show, in dropdown order. The
        // Settings tab offers one hide checkbox per name, and the shell
        // filters the dropdown with IsSectionHidden.
        public static readonly string[] SectionNames = new[]
        {
            // Grouped sections (2026-12-03): six sections, each
            // hosting the panels that share its job. Saved hide
            // lists from the old 18-tab layout simply stop matching.
            "Character",
            "Inventory",
            "Progress",
            "Profile",
            "Mods",
            "Updates",
        };

        private static readonly string[] _ThemeOptionValues = new[]
        {
            "Borderlands Orange",
            "Vault Yellow",
            "Eridium Purple",
            "Crimson Raider",
            "Light",
            // Added 2026-11-29: Weeknd album themes, in album order
            // (oldest first). Each maps to a Themes/Weeknd/*.xaml
            // dictionary via ThemeManager.FileNameForTheme.
            "House of Balloons",
            "Thursday",
            "Echoes of Silence",
            "Trilogy",
            "Kiss Land",
            "Beauty Behind the Madness",
            "Starboy",
            "My Dear Melancholy,",
            "After Hours",
            "Dawn FM",
            "Dawn FM (Collector's)",
            "Hurry Up Tomorrow",
            // Added 2026-11-30: Vault Hunter themes, one per playable
            // character. Each maps to a Themes/VaultHunters/*.xaml
            // dictionary via ThemeManager.FileNameForTheme.
            // Order (Terry, 2026-11-30): release date + trailer — the
            // four launch hunters in the order the intro shows them
            // (Axton first), then the DLC hunters in release order.
            "Axton",
            "Maya",
            "Salvador",
            "Zer0",
            "Gaige",
            "Krieg",
            // Added 2026-11-30: Manufacturer themes, one per gun maker.
            // Each maps to a Themes/Manufacturers/*.xaml dictionary
            // via ThemeManager.FileNameForTheme.
            // Order (Terry, 2026-11-30): alphabetical, which is also
            // the official listing order on the Borderlands wiki.
            "Dahl",
            "Hyperion",
            "Jakobs",
            "Maliwan",
            "Tediore",
            "Torgue",
            "Vladof",
            // Added 2026-12-01: Location themes, one per place, in
            // game-progression order (Southern Shelf first, Helios
            // Fallen last). Each maps to a Themes/Locations/*.xaml
            // dictionary via ThemeManager.FileNameForTheme. The
            // Bunker folds into Thousand Cuts and Friendship Gulag
            // into The Dust, so neither has its own entry.
            "Southern Shelf",
            "Three Horns Divide",
            "Three Horns Valley",
            "Sanctuary",
            "Frostburn Canyon",
            "The Fridge",
            "The Dust",
            "Bloodshot Stronghold",
            "Tundra Express",
            "The Highlands",
            "Wildlife Exploitation Preserve",
            "Caustic Caverns",
            "Opportunity",
            "Lynchwood",
            "Thousand Cuts",
            "Sawtooth Cauldron",
            "Arid Nexus Badlands",
            "Arid Nexus Boneyard",
            "Eridium Blight",
            "Hero's Pass",
            "Vault of the Warrior",
            "Terramorphous Peak",
            "Fink's Slaughterhouse",
            "Southpaw Steam & Power",
            "Control Core Angel",
            "Oasis",
            "Wurmwater",
            "Hayter's Folly",
            "Badass Crater",
            "Hunter's Grotto",
            "Flamerock Refuge",
            "Dragon Keep",
            "Digistruct Peak",
            "Helios Fallen",
            // Added 2026-12-01: Rarity themes, one per loot rarity,
            // in rarity order (Common first, Effervescent last).
            // Each maps to a Themes/Rarities/*.xaml dictionary via
            // ThemeManager.FileNameForTheme.
            "Common",
            "Uncommon",
            "Rare",
            "Epic",
            "Legendary",
            "E-Tech",
            "Pearlescent",
            "Seraph",
            "Gemstone",
            "Effervescent",
            // Added 2026-12-01: Character themes, 16 named
            // characters. Each maps to a Themes/Characters/*.xaml
            // dictionary via ThemeManager.FileNameForTheme.
            "Roland",
            "Brick",
            "Tiny Tina",
            "Lilith",
            "Mordecai",
            "Handsome Jack",
            "Angel",
            "Mad Moxxi",
            "Marcus",
            "Scooter",
            "Ellie",
            "Claptrap",
            "Mr. Torgue",
            "Sir Hammerlock",
            "Captain Scarlett",
            "Professor Nakayama",
            // Added 2026-12-01: Community fan-tribute themes, one
            // per creator, in Themes/Community/ via
            // ThemeManager.FileNameForTheme. Ki11er Six ships with
            // the creator's OK (Dec 1, 2026) — a tribute theme, not
            // an endorsement. Other creators' themes stay out until
            // they say yes.
            "Ki11er Six",
            // Added 2026-12-04: the full Pre-Sequel pack — 39
            // themes in Themes/PreSequel/ (the Dec 1 starter four
            // join the picker here too; they were mapped in
            // ThemeManager but never listed). Locations in game
            // order, then the six hunters, Scav, Glitch, and the
            // TPS cast.
            "Elpis",
            "Helios",
            "Concordia",
            "Veins of Helios",
            "Serenity's Waste",
            "Regolith Range",
            "Triton Flats",
            "Stanton's Liver",
            "Outlands Canyon",
            "Outlands Spur",
            "Crisis Scar",
            "Pity's Fall",
            "Vorago Solitude",
            "Lunar Launching Station",
            "Eye of Helios",
            "Research & Development",
            "Hub of Heroism",
            "Tycho's Ribs",
            "Eleseer",
            "Jackpot",
            "Deck 13½",
            "Motherlessboard",
            "The Nexus",
            "Holodome",
            "Athena",
            "Wilhelm",
            "Nisha",
            "Fragtrap",
            "Doppelganger",
            "Aurelia",
            "Scav",
            "Glitch",
            "Janey Springs",
            "Nurse Nina",
            "Pickle",
            "Zarpedon",
            "Felicity",
            "RedBelly",
            "Gladstone",
            "Custom",
        };

        // Added 2026-11-30 (TJRitz fork): the option lists for the new
        // settings. Declared up here with _ThemeOptionValues so
        // EnsureLoaded can validate saved values against them.
        private static readonly string[] _UiSizeOptions = new[]
        {
            "Small",
            "Medium",
            "Large",
        };

        private static readonly string[] _NavigationStyleOptions = new[]
        {
            "Dropdown",
            "Tabs",
        };

        // The 15 brushes every theme defines, in the order the Settings
        // tab lists them. The Custom theme is these brushes with the
        // user's colours; its defaults are the Borderlands Orange values.
        public static readonly string[] CustomThemeBrushKeys = new[]
        {
            "TjBackground",
            "TjSurface",
            "TjSurfaceMuted",
            "TjText",
            "TjTextMuted",
            "TjDisabledText",
            "TjAccent",
            "TjAccentText",
            "TjAccentDark",
            "TjBorder",
            "TjSelection",
            "TjSelectionText",
            "TjButtonBackground",
            "TjButtonHover",
            "TjControlBackground",
        };

        // DarkOrange values, in the same order as CustomThemeBrushKeys.
        private static readonly string[] _DefaultCustomColors = new[]
        {
            "#121212",
            "#1E1E1E",
            "#252526",
            "#F0F0F0",
            "#A8A8A8",
            "#6D6D6D",
            "#E87722",
            "#FFFFFF",
            "#B85C14",
            "#3E3E42",
            "#E87722",
            "#FFFFFF",
            "#2D2D30",
            "#3E3E42",
            "#252526",
        };

        private const string _SettingsFileName = "SaveEdit.settings.json";

        private static bool _Loaded;
        private static string _Theme = "Borderlands Orange";
        private static Dictionary<string, Color> _CustomColors;
        private static HashSet<string> _HiddenSections = new HashSet<string>();
        private static bool _AutoMaximize = true;

        // Added 2026-11-30 (TJRitz fork): the new settings. Defaults are
        // the least surprising ones: update check and backups on, folder
        // remembered, overwrite prompt off (nobody asked for a new popup).
        private static bool _CheckForUpdatesOnStartup = true;
        private static bool _AutoInstallUpdates = false;
        private static int _InventoryLayout = 0;
        private static bool _AutoBackupOnOpen = true;
        private static bool _RememberLastFolder = true;
        private static bool _ConfirmBeforeOverwrite = false;

        // Added 2026-12-01 (TJRitz fork): highlight black-rarity gear
        // (fails the sanity check) in the Backpack and Bank lists.
        // On by default — the whole point is spotting hybrids at a
        // glance; turning it off restores the plain list.
        private static bool _HighlightBlackRarityItems = true;
        private static string _UiSize = "Medium";
        private static string _CustomTitleFont = "Segoe UI";
        private static string _LastFolder = "";
        private static string _NavigationStyle = "Dropdown";

        // Added 2026-12-01 (v1.1): the Sync All cap. Chosen=false
        // means Sync All has never been set up, so its first click
        // opens the cap menu instead of syncing. The cap level is
        // Normal 30, TVHM 50, UVHM 80 + OP level (0-10) — OP10 is
        // the max, never higher.
        private static bool _SyncAllCapChosen = false;
        private static string _SyncAllPlaythrough = "UVHM";
        private static int _SyncAllCustomLevel = 50; // Terry, Dec 5 2026: any level is a choice
        private static int _SyncAllOpLevel = 0;

        // Added 2026-12-01 (Game Patches): where Borderlands2.exe
        // lives, for the sanity-check patch. Empty means "not set
        // yet" — the Settings tab auto-detects it (Steam/Epic) and
        // stores what it finds, and Browse overrides it.
        private static string _Borderlands2ExePath = "";
        private static string _PreSequelExePath = "";

        // Added 2026-12-06 (v1.4.3): the Borderlands 1
        // edition the toolbar dropdown picked —
        // "Enhanced" or "Original". Empty means never
        // picked: the default resolves from whichever
        // edition detection finds installed (Enhanced
        // first) and is then remembered here.
        private static string _Bl1Edition = "";

        // Added 2026-12-02 (Save Library): whether the save
        // library sidebar starts open, and the extra folders the
        // user pointed it at (saves that live outside the usual
        // places). The open/closed choice is the one the user
        // makes with the sidebar's arrow; picking a save closes
        // the panel for that session only and does not overwrite
        // this.
        private static bool _SaveLibraryOpen = true;
        private static List<string> _SaveLibraryFolders = new List<string>();

        private static readonly string[] _SyncAllPlaythroughOptions = new[]
        {
            "Normal",
            "TVHM",
            "UVHM",
            "UVHM72",
            "Custom",
        };

        public static SettingsViewModel Current { get; private set; }

        public SettingsViewModel()
        {
            EnsureLoaded();
            Current = this;
            // Game Patches + Text Mods moved to the Mods section
            // (2026-12-05); ModsViewModel runs InitializeGamePatch.
        }

        // v1.1: the settings file lives in %APPDATA% so it survives
        // updates; AppPaths migrates the old next-to-the-exe file
        // across on first run and falls back to it if %APPDATA% is
        // unusable.
        private static string SettingsPath
        {
            get { return AppPaths.SettingsPath; }
        }

        // Loads the settings file once. Defaults are applied first, so a
        // missing or corrupt file (or a single bad value) just means that
        // setting stays at its default instead of breaking the editor.
        private static void EnsureLoaded()
        {
            if (_Loaded == true)
            {
                return;
            }
            _Loaded = true;

            _Theme = "Borderlands Orange";
            _CustomColors = DefaultCustomColors();
            _HiddenSections = new HashSet<string>();
            _AutoMaximize = true;
            _CheckForUpdatesOnStartup = true;
            _AutoBackupOnOpen = true;
            _RememberLastFolder = true;
            _ConfirmBeforeOverwrite = false;
            _HighlightBlackRarityItems = true;
            _UiSize = "Medium";
            _CustomTitleFont = "Segoe UI";
            _LastFolder = "";
            _NavigationStyle = "Dropdown";
            _SyncAllCapChosen = false;
            _SyncAllPlaythrough = "UVHM";
            _SyncAllCustomLevel = 50;
            _SyncAllOpLevel = 0;
            _Borderlands2ExePath = "";
            _Bl1Edition = "";

            try
            {
                string path = SettingsPath;
                if (File.Exists(path) == false)
                {
                    return;
                }

                string text = File.ReadAllText(path, new UTF8Encoding(false));
                var root = TjJson.Parse(text) as JObject;
                if (root == null)
                {
                    // Corrupt settings: keep the defaults, keep
                    // the corrupt file as evidence, and say so
                    // in the log instead of failing silently.
                    PreserveCorruptSettings(path, null);
                    return;
                }

                JToken value;
                if (root.TryGetValue("theme", out value) == true &&
                    value.Type == JTokenType.String)
                {
                    string theme = value.Value<string>();
                    // The album is "My Dear Melancholy," with a trailing
                    // comma (Terry, 2026-11-30 — it's on the cover). The
                    // theme was renamed to match on Nov 30; a save from
                    // before the rename still says it without the comma,
                    // so migrate it instead of dropping to the default.
                    if (theme == "My Dear Melancholy")
                    {
                        theme = "My Dear Melancholy,";
                    }
                    if (Array.IndexOf(_ThemeOptionValues, theme) >= 0)
                    {
                        _Theme = theme;
                    }
                }

                // One bad colour just keeps that brush at its default; the
                // rest of the custom theme still loads.
                if (root.TryGetValue("customTheme", out value) == true &&
                    value is JObject)
                {
                    var custom = (JObject)value;
                    foreach (var key in CustomThemeBrushKeys)
                    {
                        JToken colorValue;
                        if (custom.TryGetValue(key, out colorValue) == false ||
                            colorValue.Type == JTokenType.String == false)
                        {
                            continue;
                        }

                        Color color;
                        if (TryParseHexColor(colorValue.Value<string>(), out color) == true)
                        {
                            _CustomColors[key] = color;
                        }
                    }
                }

                if (root.TryGetValue("hiddenSections", out value) == true &&
                    value is JArray)
                {
                    foreach (var item in ((JArray)value))
                    {
                        var str = item.JsonStringOrNull();
                        if (str != null &&
                            Array.IndexOf(SectionNames, str) >= 0)
                        {
                            _HiddenSections.Add(str);
                        }
                    }
                }

                if (root.TryGetValue("autoMaximize", out value) == true &&
                    value.Type == JTokenType.Boolean)
                {
                    _AutoMaximize = value.Value<bool>();
                }

                if (root.TryGetValue("checkForUpdatesOnStartup", out value) == true &&
                    value.Type == JTokenType.Boolean)
                {
                    _CheckForUpdatesOnStartup = value.Value<bool>();
                }

                if (root.TryGetValue("autoInstallUpdates", out value) == true &&
                    value.Type == JTokenType.Boolean)
                {
                    _AutoInstallUpdates = value.Value<bool>();
                }

                if (root.TryGetValue("inventoryLayout", out value) == true &&
                    (value.Type == JTokenType.Integer || value.Type == JTokenType.Float))
                {
                    int layout = (int)value.Value<double>();
                    _InventoryLayout = Math.Max(0, Math.Min(2, layout));
                }

                if (root.TryGetValue("autoBackupOnOpen", out value) == true &&
                    value.Type == JTokenType.Boolean)
                {
                    _AutoBackupOnOpen = value.Value<bool>();
                }

                if (root.TryGetValue("rememberLastFolder", out value) == true &&
                    value.Type == JTokenType.Boolean)
                {
                    _RememberLastFolder = value.Value<bool>();
                }

                if (root.TryGetValue("confirmBeforeOverwrite", out value) == true &&
                    value.Type == JTokenType.Boolean)
                {
                    _ConfirmBeforeOverwrite = value.Value<bool>();
                }

                if (root.TryGetValue("highlightBlackRarityItems", out value) == true &&
                    value.Type == JTokenType.Boolean)
                {
                    _HighlightBlackRarityItems = value.Value<bool>();
                }

                if (root.TryGetValue("uiSize", out value) == true &&
                    value.Type == JTokenType.String)
                {
                    string size = value.Value<string>();
                    if (Array.IndexOf(_UiSizeOptions, size) >= 0)
                    {
                        _UiSize = size;
                    }
                }

                if (root.TryGetValue("customTitleFont", out value) == true &&
                    value.Type == JTokenType.String)
                {
                    string font = value.Value<string>();
                    if (string.IsNullOrEmpty(font) == false)
                    {
                        _CustomTitleFont = font;
                    }
                }

                if (root.TryGetValue("lastFolder", out value) == true &&
                    value.Type == JTokenType.String)
                {
                    _LastFolder = value.Value<string>();
                }

                if (root.TryGetValue("navigationStyle", out value) == true &&
                    value.Type == JTokenType.String)
                {
                    string style = value.Value<string>();
                    if (Array.IndexOf(_NavigationStyleOptions, style) >= 0)
                    {
                        _NavigationStyle = style;
                    }
                }

                if (root.TryGetValue("syncAllCapChosen", out value) == true &&
                    value.Type == JTokenType.Boolean)
                {
                    _SyncAllCapChosen = value.Value<bool>();
                }

                if (root.TryGetValue("syncAllPlaythrough", out value) == true &&
                    value.Type == JTokenType.String)
                {
                    string playthrough = value.Value<string>();
                    if (Array.IndexOf(_SyncAllPlaythroughOptions, playthrough) >= 0)
                    {
                        _SyncAllPlaythrough = playthrough;
                    }
                }

                if (root.TryGetValue("syncAllOpLevel", out value) == true &&
                    (value.Type == JTokenType.Integer || value.Type == JTokenType.Float))
                {
                    int opLevel = (int)value.Value<double>();
                    _SyncAllOpLevel = Math.Max(0, Math.Min(10, opLevel));
                }

                if (root.TryGetValue("syncAllCustomLevel", out value) == true &&
                    (value.Type == JTokenType.Integer || value.Type == JTokenType.Float))
                {
                    int customLevel = (int)value.Value<double>();
                    _SyncAllCustomLevel = Math.Max(1, Math.Min(90, customLevel));
                }

                if (root.TryGetValue("borderlands2ExePath", out value) == true &&
                    value.Type == JTokenType.String)
                {
                    _Borderlands2ExePath = value.Value<string>();
                }

                if (root.TryGetValue("bl1Edition", out value) == true &&
                    value.Type == JTokenType.String)
                {
                    _Bl1Edition = value.Value<string>();
                }

                if (root.TryGetValue("preSequelExePath", out value) == true &&
                    value.Type == JTokenType.String)
                {
                    _PreSequelExePath = value.Value<string>();
                }

                if (root.TryGetValue("saveLibraryOpen", out value) == true &&
                    value.Type == JTokenType.Boolean)
                {
                    _SaveLibraryOpen = value.Value<bool>();
                }

                if (root.TryGetValue("saveLibraryFolders", out value) == true &&
                    value is JArray)
                {
                    foreach (var item in ((JArray)value))
                    {
                        var str = item.JsonStringOrNull();
                        if (str != null &&
                            string.IsNullOrEmpty(str) == false &&
                            _SaveLibraryFolders.Contains(str) == false)
                        {
                            _SaveLibraryFolders.Add(str);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // Corrupt or unreadable file: keep the defaults
                // (and whatever already loaded cleanly), preserve
                // the corrupt copy, and log the real reason. A
                // settings failure must never crash the editor
                // or vanish without a trace.
                string settingsPath = null;
                try
                {
                    settingsPath = SettingsPath;
                }
                catch
                {
                }
                PreserveCorruptSettings(settingsPath, ex);
            }

        }

        private static void Save()
        {
            if (_Loaded == false)
            {
                return;
            }

            try
            {
                var root = new JObject();
                root.Add("theme", new JValue(_Theme));

                var custom = new JObject();
                foreach (var key in CustomThemeBrushKeys)
                {
                    custom.Add(key, new JValue(ToHexString(_CustomColors[key])));
                }
                root.Add("customTheme", custom);

                var hidden = new JArray();
                foreach (var section in _HiddenSections)
                {
                    hidden.Add(new JValue(section));
                }
                root.Add("hiddenSections", hidden);

                root.Add("autoMaximize", new JValue(_AutoMaximize));
                root.Add("checkForUpdatesOnStartup", new JValue(_CheckForUpdatesOnStartup));
                root.Add("autoInstallUpdates", new JValue(_AutoInstallUpdates));
                root.Add("inventoryLayout", new JValue(_InventoryLayout));
                root.Add("autoBackupOnOpen", new JValue(_AutoBackupOnOpen));
                root.Add("rememberLastFolder", new JValue(_RememberLastFolder));
                root.Add("confirmBeforeOverwrite", new JValue(_ConfirmBeforeOverwrite));
                root.Add("highlightBlackRarityItems", new JValue(_HighlightBlackRarityItems));
                root.Add("uiSize", new JValue(_UiSize));
                root.Add("customTitleFont", new JValue(_CustomTitleFont));
                root.Add("lastFolder", new JValue(_LastFolder));
                root.Add("navigationStyle", new JValue(_NavigationStyle));
                root.Add("syncAllCapChosen", new JValue(_SyncAllCapChosen));
                root.Add("syncAllPlaythrough", new JValue(_SyncAllPlaythrough));
                root.Add("syncAllOpLevel", new JValue(_SyncAllOpLevel));
                root.Add("syncAllCustomLevel", new JValue(_SyncAllCustomLevel));
                root.Add("borderlands2ExePath", new JValue(_Borderlands2ExePath));
                root.Add("preSequelExePath", new JValue(_PreSequelExePath));
                root.Add("bl1Edition", new JValue(_Bl1Edition));
                root.Add("saveLibraryOpen", new JValue(_SaveLibraryOpen));

                var libraryFolders = new JArray();
                foreach (var folder in _SaveLibraryFolders)
                {
                    libraryFolders.Add(new JValue(folder));
                }
                root.Add("saveLibraryFolders", libraryFolders);

                // Atomic: temp file beside the settings, then
                // swap, keeping the previous copy as .bak. A
                // crash mid-write can no longer leave a
                // half-written settings file behind.
                TjAsyncIO.WriteAllTextAtomicWithBackup(
                    SettingsPath,
                    TjJson.Write(root),
                    new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                // A failed save means the setting won't persist;
                // never break the editor over it, but never
                // swallow it silently either.
                ErrorLog.Log(
                    "Settings could not be saved; the change will not persist.",
                    ex);
            }
        }

        // A corrupt settings file is preserved beside the
        // original (SaveEdit.settings.json.corrupt-<stamp>) and
        // the failure logged with its real reason, so the next
        // settings save cannot silently write over the evidence
        // and a sent-in log names what actually broke.
        private static void PreserveCorruptSettings(string path, Exception ex)
        {
            string preserved = null;
            if (string.IsNullOrEmpty(path) == false)
            {
                try
                {
                    if (File.Exists(path) == true)
                    {
                        preserved = TjAsyncIO.PreserveCorruptCopy(path);
                    }
                }
                catch (Exception preserveEx)
                {
                    ErrorLog.Log(
                        "Corrupt settings file could not be preserved: " + path,
                        preserveEx);
                }
            }
            ErrorLog.Log(
                "Settings file could not be loaded; defaults are in use." +
                (preserved == null
                    ? string.Empty
                    : " The corrupt copy was kept at: " + preserved),
                ex);
        }

        // Static accessors for the shell / window manager, which read the
        // settings without needing the Settings tab to be open.

        public static string CurrentTheme
        {
            get
            {
                EnsureLoaded();
                return _Theme;
            }
        }

        // The user's custom colours, as a full copy — ThemeManager builds
        // the Custom dictionary from these.
        public static IDictionary<string, Color> CurrentCustomColors
        {
            get
            {
                EnsureLoaded();
                return new Dictionary<string, Color>(_CustomColors);
            }
        }

        public static Color DefaultCustomColor(string key)
        {
            int index = Array.IndexOf(CustomThemeBrushKeys, key);
            if (index < 0)
            {
                return Colors.Black;
            }

            Color color;
            if (TryParseHexColor(_DefaultCustomColors[index], out color) == false)
            {
                return Colors.Black;
            }

            return color;
        }

        private static Dictionary<string, Color> DefaultCustomColors()
        {
            var colors = new Dictionary<string, Color>();
            for (int i = 0; i < CustomThemeBrushKeys.Length; i++)
            {
                Color color;
                if (TryParseHexColor(_DefaultCustomColors[i], out color) == false)
                {
                    color = Colors.Black;
                }
                colors.Add(CustomThemeBrushKeys[i], color);
            }
            return colors;
        }

        // "#RRGGBB" (or "#AARRGGBB"); anything else is rejected so a bad
        // value in the settings file can never break the theme.
        private static bool TryParseHexColor(string text, out Color color)
        {
            color = Colors.Black;
            if (text == null)
            {
                return false;
            }

            string hex = text.Trim();
            if (hex.StartsWith("#") == true)
            {
                hex = hex.Substring(1);
            }

            if (hex.Length != 6 && hex.Length != 8)
            {
                return false;
            }

            foreach (var c in hex)
            {
                bool digit = (c >= '0' && c <= '9') ||
                    (c >= 'a' && c <= 'f') ||
                    (c >= 'A' && c <= 'F');
                if (digit == false)
                {
                    return false;
                }
            }

            try
            {
                int offset = 0;
                byte a = 0xFF;
                if (hex.Length == 8)
                {
                    a = byte.Parse(
                        hex.Substring(0, 2),
                        System.Globalization.NumberStyles.HexNumber);
                    offset = 2;
                }
                byte r = byte.Parse(
                    hex.Substring(offset, 2),
                    System.Globalization.NumberStyles.HexNumber);
                byte g = byte.Parse(
                    hex.Substring(offset + 2, 2),
                    System.Globalization.NumberStyles.HexNumber);
                byte b = byte.Parse(
                    hex.Substring(offset + 4, 2),
                    System.Globalization.NumberStyles.HexNumber);
                color = Color.FromArgb(a, r, g, b);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string ToHexString(Color color)
        {
            return "#" +
                color.R.ToString("X2") +
                color.G.ToString("X2") +
                color.B.ToString("X2");
        }

        public static bool CurrentAutoMaximize
        {
            get
            {
                EnsureLoaded();
                return _AutoMaximize;
            }
        }

        public static bool CurrentAutoInstallUpdates
        {
            get
            {
                EnsureLoaded();
                return _AutoInstallUpdates;
            }
        }

        // Inventory layout (2026-12-03): 0 = view picker,
        // 1 = collapsible panels, 2 = workspace. Terry liked
        // all three prototypes, so all three ship as a choice.
        public static int CurrentInventoryLayout
        {
            get
            {
                EnsureLoaded();
                return _InventoryLayout;
            }
        }

        public static bool CurrentCheckForUpdatesOnStartup
        {
            get
            {
                EnsureLoaded();
                return _CheckForUpdatesOnStartup;
            }
        }

        public static bool CurrentAutoBackupOnOpen
        {
            get
            {
                EnsureLoaded();
                return _AutoBackupOnOpen;
            }
        }

        public static bool CurrentRememberLastFolder
        {
            get
            {
                EnsureLoaded();
                return _RememberLastFolder;
            }
        }

        public static bool CurrentConfirmBeforeOverwrite
        {
            get
            {
                EnsureLoaded();
                return _ConfirmBeforeOverwrite;
            }
        }

        public static bool CurrentHighlightBlackRarityItems
        {
            get
            {
                EnsureLoaded();
                return _HighlightBlackRarityItems;
            }
        }

        public static string CurrentUiSize
        {
            get
            {
                EnsureLoaded();
                return _UiSize;
            }
        }

        // Base font size for the whole editor: Small 11, Medium 12 (the
        // WPF default), Large 14. The shell root binds its FontSize to
        // this, so it inherits everywhere.
        public static double CurrentUiFontSize
        {
            get
            {
                EnsureLoaded();
                switch (_UiSize)
                {
                    case "Small":
                        return 11;
                    case "Large":
                        return 14;
                    default:
                        return 12;
                }
            }
        }

        public static string CurrentCustomTitleFont
        {
            get
            {
                EnsureLoaded();
                return _CustomTitleFont;
            }
        }

        public static string CurrentLastFolder
        {
            get
            {
                EnsureLoaded();
                return _LastFolder;
            }
        }

        // Remembers the folder a save was opened from or saved to, so the
        // next Open/Save dialog can start there. Called by SaveLoad; it
        // records the folder whether or not remembering is turned on, so
        // turning it back on later picks up where you left off.
        public static void SetLastFolder(string folder)
        {
            EnsureLoaded();
            if (folder == null)
            {
                folder = "";
            }

            if (_LastFolder == folder)
            {
                return;
            }

            _LastFolder = folder;
            Save();
        }

        // Save Library accessors (2026-12-02). The sidebar reads
        // these at startup; its arrow toggle and folder picker
        // write through them.

        public static bool CurrentSaveLibraryOpen
        {
            get
            {
                EnsureLoaded();
                return _SaveLibraryOpen;
            }
        }

        public static void SetSaveLibraryOpen(bool open)
        {
            EnsureLoaded();
            if (_SaveLibraryOpen == open)
            {
                return;
            }

            _SaveLibraryOpen = open;
            Save();
        }

        // A copy, so callers can edit freely and write back
        // through SetSaveLibraryFolders.
        public static List<string> CurrentSaveLibraryFolders
        {
            get
            {
                EnsureLoaded();
                return new List<string>(_SaveLibraryFolders);
            }
        }

        public static void SetSaveLibraryFolders(IEnumerable<string> folders)
        {
            EnsureLoaded();

            var cleaned = new List<string>();
            if (folders != null)
            {
                foreach (var folder in folders)
                {
                    if (string.IsNullOrEmpty(folder) == true)
                    {
                        continue;
                    }

                    var trimmed = folder.Trim();
                    if (trimmed.Length == 0 ||
                        cleaned.Contains(trimmed) == true)
                    {
                        continue;
                    }

                    cleaned.Add(trimmed);
                }
            }

            var same = cleaned.Count == _SaveLibraryFolders.Count;
            if (same == true)
            {
                for (int i = 0; i < cleaned.Count; i++)
                {
                    if (cleaned[i] != _SaveLibraryFolders[i])
                    {
                        same = false;
                        break;
                    }
                }
            }
            if (same == true)
            {
                return;
            }

            _SaveLibraryFolders = cleaned;
            Save();
        }

        // Sync All cap accessors (v1.1). The Backpack/Bank Sync All
        // buttons read these; the cap menu writes through
        // SetSyncAllCap, which marks the cap chosen and saves.

        public static bool CurrentSyncAllCapChosen
        {
            get
            {
                EnsureLoaded();
                return _SyncAllCapChosen;
            }
        }

        public static string CurrentSyncAllPlaythrough
        {
            get
            {
                EnsureLoaded();
                return _SyncAllPlaythrough;
            }
        }

        public static int CurrentSyncAllOpLevel
        {
            get
            {
                EnsureLoaded();
                return _SyncAllOpLevel;
            }
        }

        public static int CurrentSyncAllCustomLevel
        {
            get
            {
                EnsureLoaded();
                return _SyncAllCustomLevel;
            }
        }

        // The gear level Sync All raises gear to: Normal 30, TVHM
        // 50, UVHM 80 + OP level. OP10 (90) is the ceiling.
        public static int CurrentSyncAllCapLevel
        {
            get
            {
                EnsureLoaded();
                switch (_SyncAllPlaythrough)
                {
                    case "Normal":
                        return 30;
                    case "TVHM":
                        return 50;
                    case "Custom":
                        return Math.Max(1, Math.Min(90, _SyncAllCustomLevel));
                    case "UVHM72":
                        // Pre-Lilith-DLC cap: level 72 + OP8 = 80.
                        return 80;
                    default:
                        return 80 + Math.Max(0, Math.Min(10, _SyncAllOpLevel));
                }
            }
        }

        // Human label for the cap, e.g. "UVHM OP8 (level 88)".
        public static string CurrentSyncAllCapLabel
        {
            get
            {
                EnsureLoaded();
                if (_SyncAllPlaythrough == "UVHM72")
                {
                    return "UVHM 72 OP8 (level 80)";
                }

                if (_SyncAllPlaythrough == "UVHM")
                {
                    return _SyncAllOpLevel > 0
                        ? string.Format("UVHM OP{0} (level {1})", _SyncAllOpLevel, 80 + _SyncAllOpLevel)
                        : "UVHM (level 80)";
                }

                return string.Format(
                    "{0} (level {1})",
                    _SyncAllPlaythrough,
                    CurrentSyncAllCapLevel);
            }
        }

        public static void SetSyncAllCap(string playthrough, int opLevel, int customLevel = 50)
        {
            EnsureLoaded();
            if (Array.IndexOf(_SyncAllPlaythroughOptions, playthrough) < 0)
            {
                playthrough = "UVHM";
            }

            opLevel = Math.Max(0, Math.Min(10, opLevel));
            customLevel = Math.Max(1, Math.Min(90, customLevel));
            if (_SyncAllCapChosen == true &&
                _SyncAllPlaythrough == playthrough &&
                _SyncAllOpLevel == opLevel &&
                _SyncAllCustomLevel == customLevel)
            {
                return;
            }

            _SyncAllCapChosen = true;
            _SyncAllPlaythrough = playthrough;
            _SyncAllOpLevel = opLevel;
            _SyncAllCustomLevel = customLevel;
            Save();
        }

        public static string CurrentNavigationStyle
        {
            get
            {
                EnsureLoaded();
                return _NavigationStyle;
            }
        }

        // Game Patches: the remembered Borderlands2.exe path.
        // GamePatcher reads this for the Custom Items hybrid notes
        // (is the sanity check already off on this PC?).
        public static string CurrentBorderlands2ExePath
        {
            get
            {
                EnsureLoaded();
                return _Borderlands2ExePath;
            }
        }

        public static void SetBorderlands2ExePath(string path)
        {
            SetGameExePath(GameKind.Borderlands2, path);
        }

        // Phase 1: remembered game exe path per game.
        public static string CurrentGameExePath(GameKind game)
        {
            EnsureLoaded();
            // Only Borderlands 2 and The Pre-Sequel remember an
            // exe path for Game Patches. Borderlands 1 and
            // Borderlands 3 must never read the Borderlands 2
            // path back as if it were theirs.
            if (game == GameKind.PreSequel)
            {
                return _PreSequelExePath;
            }

            return game == GameKind.Borderlands2
                ? _Borderlands2ExePath
                : "";
        }

        public static void SetGameExePath(GameKind game, string path)
        {
            EnsureLoaded();
            if (path == null)
            {
                path = "";
            }

            if (game != GameKind.Borderlands2 &&
                game != GameKind.PreSequel)
            {
                return;
            }

            if (game == GameKind.PreSequel)
            {
                if (_PreSequelExePath == path)
                {
                    return;
                }

                _PreSequelExePath = path;
            }
            else
            {
                if (_Borderlands2ExePath == path)
                {
                    return;
                }

                _Borderlands2ExePath = path;
            }

            Save();
        }

        // The Borderlands 1 edition every BL1 surface
        // acts on — the toolbar dropdown's choice,
        // remembered across sessions. Unset resolves
        // from detection (the installed edition,
        // Enhanced first) and persists the answer.
        public static GamePatcher.Bl1Edition CurrentBl1Edition
        {
            get
            {
                EnsureLoaded();
                if (string.Equals(_Bl1Edition, "Original",
                        StringComparison.OrdinalIgnoreCase) == true)
                {
                    return GamePatcher.Bl1Edition.Original;
                }

                if (string.Equals(_Bl1Edition, "Enhanced",
                        StringComparison.OrdinalIgnoreCase) == true)
                {
                    return GamePatcher.Bl1Edition.Enhanced;
                }

                var resolved = GamePatcher.ResolveBl1EditionDefault();
                SetBl1Edition(resolved);
                return resolved;
            }
        }

        public static void SetBl1Edition(GamePatcher.Bl1Edition edition)
        {
            EnsureLoaded();
            var value = edition == GamePatcher.Bl1Edition.Original
                ? "Original"
                : "Enhanced";
            if (_Bl1Edition == value)
            {
                return;
            }

            _Bl1Edition = value;
            Save();
        }

        public static bool IsSectionHidden(string section)
        {
            if (section == null)
            {
                return false;
            }

            EnsureLoaded();
            return _HiddenSections.Contains(section);
        }

        public static IEnumerable<string> HiddenSections
        {
            get
            {
                EnsureLoaded();
                return _HiddenSections;
            }
        }

        // Bindable properties for the Settings tab.

        // Instance accessors for the option lists, so the ComboBoxes can
        // bind ItemsSource to them (XAML binding needs instance members).
        public string[] ThemeOptions
        {
            get { return _ThemeOptionValues; }
        }

        // Theme categories (2026-11-30): with ninety-one themes, the
        // picker is split into a category dropdown + a theme dropdown.
        // Each theme belongs to exactly one category. (Locations,
        // Rarities and Characters added 2026-12-01.)
        private static readonly string[] _ThemeCategories = new[]
        {
            "Presets",
            "Weeknd Albums",
            "Vault Hunters",
            "Manufacturers",
            "Locations",
            "Rarities",
            "Characters",
            // Added 2026-12-01: the Community fan-tribute themes
            // get their own category.
            "Community",
            // Added 2026-12-04: the Pre-Sequel pack gets its own
            // category (per-game packs).
            "Pre-Sequel",
            "Custom",
        };

        private static string CategoryForTheme(string theme)
        {
            switch (theme)
            {
                case "Borderlands Orange":
                case "Vault Yellow":
                case "Eridium Purple":
                case "Crimson Raider":
                case "Light":
                    return "Presets";
                case "House of Balloons":
                case "Thursday":
                case "Echoes of Silence":
                case "Trilogy":
                case "Kiss Land":
                case "Beauty Behind the Madness":
                case "Starboy":
                case "My Dear Melancholy,":
                case "After Hours":
                case "Dawn FM":
                case "Dawn FM (Collector's)":
                case "Hurry Up Tomorrow":
                    return "Weeknd Albums";
                case "Axton":
                case "Maya":
                case "Salvador":
                case "Zer0":
                case "Gaige":
                case "Krieg":
                    return "Vault Hunters";
                case "Dahl":
                case "Hyperion":
                case "Jakobs":
                case "Maliwan":
                case "Tediore":
                case "Torgue":
                case "Vladof":
                    return "Manufacturers";
                case "Southern Shelf":
                case "Three Horns Divide":
                case "Three Horns Valley":
                case "Sanctuary":
                case "Frostburn Canyon":
                case "The Fridge":
                case "The Dust":
                case "Bloodshot Stronghold":
                case "Tundra Express":
                case "The Highlands":
                case "Wildlife Exploitation Preserve":
                case "Caustic Caverns":
                case "Opportunity":
                case "Lynchwood":
                case "Thousand Cuts":
                case "Sawtooth Cauldron":
                case "Arid Nexus Badlands":
                case "Arid Nexus Boneyard":
                case "Eridium Blight":
                case "Hero's Pass":
                case "Vault of the Warrior":
                case "Terramorphous Peak":
                case "Fink's Slaughterhouse":
                case "Southpaw Steam & Power":
                case "Control Core Angel":
                case "Oasis":
                case "Wurmwater":
                case "Hayter's Folly":
                case "Badass Crater":
                case "Hunter's Grotto":
                case "Flamerock Refuge":
                case "Dragon Keep":
                case "Digistruct Peak":
                case "Helios Fallen":
                    return "Locations";
                case "Common":
                case "Uncommon":
                case "Rare":
                case "Epic":
                case "Legendary":
                case "E-Tech":
                case "Pearlescent":
                case "Seraph":
                case "Gemstone":
                case "Effervescent":
                    return "Rarities";
                case "Roland":
                case "Brick":
                case "Tiny Tina":
                case "Lilith":
                case "Mordecai":
                case "Handsome Jack":
                case "Angel":
                case "Mad Moxxi":
                case "Marcus":
                case "Scooter":
                case "Ellie":
                case "Claptrap":
                case "Mr. Torgue":
                case "Sir Hammerlock":
                case "Captain Scarlett":
                case "Professor Nakayama":
                    return "Characters";
                case "Ki11er Six":
                    return "Community";
                case "Elpis":
                case "Helios":
                case "Concordia":
                case "Veins of Helios":
                case "Serenity's Waste":
                case "Regolith Range":
                case "Triton Flats":
                case "Stanton's Liver":
                case "Outlands Canyon":
                case "Outlands Spur":
                case "Crisis Scar":
                case "Pity's Fall":
                case "Vorago Solitude":
                case "Lunar Launching Station":
                case "Eye of Helios":
                case "Research & Development":
                case "Hub of Heroism":
                case "Tycho's Ribs":
                case "Eleseer":
                case "Jackpot":
                case "Deck 13½":
                case "Motherlessboard":
                case "The Nexus":
                case "Holodome":
                case "Athena":
                case "Wilhelm":
                case "Nisha":
                case "Fragtrap":
                case "Doppelganger":
                case "Aurelia":
                case "Scav":
                case "Glitch":
                case "Janey Springs":
                case "Nurse Nina":
                case "Pickle":
                case "Zarpedon":
                case "Felicity":
                case "RedBelly":
                case "Gladstone":
                    return "Pre-Sequel";
                case "Custom":
                    return "Custom";
                default:
                    return "Presets";
            }
        }

        private string _ThemeCategory;

        public string[] ThemeCategories
        {
            get { return _ThemeCategories; }
        }

        public string ThemeCategory
        {
            get
            {
                EnsureLoaded();
                if (this._ThemeCategory == null)
                {
                    this._ThemeCategory = CategoryForTheme(_Theme);
                }
                return this._ThemeCategory;
            }

            set
            {
                EnsureLoaded();
                if (value == null ||
                    Array.IndexOf(_ThemeCategories, value) < 0 ||
                    this.ThemeCategory == value)
                {
                    return;
                }

                this._ThemeCategory = value;
                this.NotifyOfPropertyChange(nameof(ThemeCategory));
                this.NotifyOfPropertyChange(nameof(ThemesInCategory));
                // If the current theme is not in the new category, jump
                // to the first theme in that category.
                var inCategory = this.ThemesInCategory;
                if (Array.IndexOf(inCategory, _Theme) < 0 && inCategory.Length > 0)
                {
                    this.Theme = inCategory[0];
                }
            }
        }

        public string[] ThemesInCategory
        {
            get
            {
                EnsureLoaded();
                var category = this.ThemeCategory;
                var list = new System.Collections.Generic.List<string>();
                foreach (var theme in _ThemeOptionValues)
                {
                    if (CategoryForTheme(theme) == category)
                    {
                        list.Add(theme);
                    }
                }
                return list.ToArray();
            }
        }

        public string Theme
        {
            get
            {
                EnsureLoaded();
                return _Theme;
            }

            set
            {
                EnsureLoaded();
                if (value == null ||
                    Array.IndexOf(_ThemeOptionValues, value) < 0 ||
                    _Theme == value)
                {
                    return;
                }

                _Theme = value;
                var category = CategoryForTheme(value);
                if (this._ThemeCategory != category)
                {
                    this._ThemeCategory = category;
                    this.NotifyOfPropertyChange(nameof(ThemeCategory));
                    this.NotifyOfPropertyChange(nameof(ThemesInCategory));
                }
                this.NotifyOfPropertyChange(nameof(Theme));
                this.NotifyOfPropertyChange(nameof(IsCustomTheme));
                Save();
                ThemeManager.ApplyTheme(value);
            }
        }

        // True when the Custom theme is picked, so the Settings tab can
        // show the colour pickers only then.
        public bool IsCustomTheme
        {
            get
            {
                EnsureLoaded();
                return _Theme == "Custom";
            }
        }

        // One colour picker per Tj* brush. Changing one saves it and, if
        // the Custom theme is active, re-skins the editor live.

        private Color GetCustomColor(string key)
        {
            EnsureLoaded();
            return _CustomColors[key];
        }

        private void SetCustomColor(string key, Color value)
        {
            EnsureLoaded();
            if (_CustomColors[key] == value)
            {
                return;
            }

            _CustomColors[key] = value;
            Save();
            if (_Theme == "Custom")
            {
                ThemeManager.ApplyTheme("Custom");
            }
        }

        public Color CustomBackground
        {
            get { return this.GetCustomColor("TjBackground"); }
            set
            {
                this.SetCustomColor("TjBackground", value);
                this.NotifyOfPropertyChange(nameof(CustomBackground));
            }
        }

        public Color CustomSurface
        {
            get { return this.GetCustomColor("TjSurface"); }
            set
            {
                this.SetCustomColor("TjSurface", value);
                this.NotifyOfPropertyChange(nameof(CustomSurface));
            }
        }

        public Color CustomSurfaceMuted
        {
            get { return this.GetCustomColor("TjSurfaceMuted"); }
            set
            {
                this.SetCustomColor("TjSurfaceMuted", value);
                this.NotifyOfPropertyChange(nameof(CustomSurfaceMuted));
            }
        }

        public Color CustomText
        {
            get { return this.GetCustomColor("TjText"); }
            set
            {
                this.SetCustomColor("TjText", value);
                this.NotifyOfPropertyChange(nameof(CustomText));
            }
        }

        public Color CustomTextMuted
        {
            get { return this.GetCustomColor("TjTextMuted"); }
            set
            {
                this.SetCustomColor("TjTextMuted", value);
                this.NotifyOfPropertyChange(nameof(CustomTextMuted));
            }
        }

        public Color CustomDisabledText
        {
            get { return this.GetCustomColor("TjDisabledText"); }
            set
            {
                this.SetCustomColor("TjDisabledText", value);
                this.NotifyOfPropertyChange(nameof(CustomDisabledText));
            }
        }

        public Color CustomAccent
        {
            get { return this.GetCustomColor("TjAccent"); }
            set
            {
                this.SetCustomColor("TjAccent", value);
                this.NotifyOfPropertyChange(nameof(CustomAccent));
            }
        }

        public Color CustomAccentText
        {
            get { return this.GetCustomColor("TjAccentText"); }
            set
            {
                this.SetCustomColor("TjAccentText", value);
                this.NotifyOfPropertyChange(nameof(CustomAccentText));
            }
        }

        public Color CustomAccentDark
        {
            get { return this.GetCustomColor("TjAccentDark"); }
            set
            {
                this.SetCustomColor("TjAccentDark", value);
                this.NotifyOfPropertyChange(nameof(CustomAccentDark));
            }
        }

        public Color CustomBorder
        {
            get { return this.GetCustomColor("TjBorder"); }
            set
            {
                this.SetCustomColor("TjBorder", value);
                this.NotifyOfPropertyChange(nameof(CustomBorder));
            }
        }

        public Color CustomSelection
        {
            get { return this.GetCustomColor("TjSelection"); }
            set
            {
                this.SetCustomColor("TjSelection", value);
                this.NotifyOfPropertyChange(nameof(CustomSelection));
            }
        }

        public Color CustomSelectionText
        {
            get { return this.GetCustomColor("TjSelectionText"); }
            set
            {
                this.SetCustomColor("TjSelectionText", value);
                this.NotifyOfPropertyChange(nameof(CustomSelectionText));
            }
        }

        public Color CustomButtonBackground
        {
            get { return this.GetCustomColor("TjButtonBackground"); }
            set
            {
                this.SetCustomColor("TjButtonBackground", value);
                this.NotifyOfPropertyChange(nameof(CustomButtonBackground));
            }
        }

        public Color CustomButtonHover
        {
            get { return this.GetCustomColor("TjButtonHover"); }
            set
            {
                this.SetCustomColor("TjButtonHover", value);
                this.NotifyOfPropertyChange(nameof(CustomButtonHover));
            }
        }

        public Color CustomControlBackground
        {
            get { return this.GetCustomColor("TjControlBackground"); }
            set
            {
                this.SetCustomColor("TjControlBackground", value);
                this.NotifyOfPropertyChange(nameof(CustomControlBackground));
            }
        }

        // Puts the Borderlands Orange colours back into the custom slots.
        // The Custom theme itself stays selected, so the editor re-skins
        // to Orange straight away.
        public void ResetCustomTheme()
        {
            EnsureLoaded();
            _CustomColors = DefaultCustomColors();
            this.NotifyOfPropertyChange(nameof(CustomBackground));
            this.NotifyOfPropertyChange(nameof(CustomSurface));
            this.NotifyOfPropertyChange(nameof(CustomSurfaceMuted));
            this.NotifyOfPropertyChange(nameof(CustomText));
            this.NotifyOfPropertyChange(nameof(CustomTextMuted));
            this.NotifyOfPropertyChange(nameof(CustomDisabledText));
            this.NotifyOfPropertyChange(nameof(CustomAccent));
            this.NotifyOfPropertyChange(nameof(CustomAccentText));
            this.NotifyOfPropertyChange(nameof(CustomAccentDark));
            this.NotifyOfPropertyChange(nameof(CustomBorder));
            this.NotifyOfPropertyChange(nameof(CustomSelection));
            this.NotifyOfPropertyChange(nameof(CustomSelectionText));
            this.NotifyOfPropertyChange(nameof(CustomButtonBackground));
            this.NotifyOfPropertyChange(nameof(CustomButtonHover));
            this.NotifyOfPropertyChange(nameof(CustomControlBackground));
            Save();
            if (_Theme == "Custom")
            {
                ThemeManager.ApplyTheme("Custom");
            }
        }

        public bool AutoMaximize
        {
            get
            {
                EnsureLoaded();
                return _AutoMaximize;
            }

            set
            {
                EnsureLoaded();
                if (_AutoMaximize == value)
                {
                    return;
                }

                _AutoMaximize = value;
                this.NotifyOfPropertyChange(nameof(AutoMaximize));
                Save();
            }
        }

        // Added 2026-11-30 (TJRitz fork): the new settings. Each one
        // saves itself as soon as it changes, like AutoMaximize above.

        public bool CheckForUpdatesOnStartup
        {
            get
            {
                EnsureLoaded();
                return _CheckForUpdatesOnStartup;
            }

            set
            {
                EnsureLoaded();
                if (_CheckForUpdatesOnStartup == value)
                {
                    return;
                }

                _CheckForUpdatesOnStartup = value;
                this.NotifyOfPropertyChange(nameof(CheckForUpdatesOnStartup));
                Save();
            }
        }

        // Added 2026-12-03 (TJRitz fork): when on, an update found
        // by the startup check installs itself without waiting for
        // the Update now click. Off by default.
        public bool AutoInstallUpdates
        {
            get
            {
                EnsureLoaded();
                return _AutoInstallUpdates;
            }

            set
            {
                EnsureLoaded();
                if (_AutoInstallUpdates == value)
                {
                    return;
                }

                _AutoInstallUpdates = value;
                this.NotifyOfPropertyChange(nameof(AutoInstallUpdates));
                Save();
            }
        }

        public int InventoryLayout
        {
            get
            {
                EnsureLoaded();
                return _InventoryLayout;
            }

            set
            {
                EnsureLoaded();
                int clamped = Math.Max(0, Math.Min(2, value));
                if (_InventoryLayout == clamped)
                {
                    return;
                }

                _InventoryLayout = clamped;
                this.NotifyOfPropertyChange(nameof(InventoryLayout));
                Save();
            }
        }

        public bool AutoBackupOnOpen
        {
            get
            {
                EnsureLoaded();
                return _AutoBackupOnOpen;
            }

            set
            {
                EnsureLoaded();
                if (_AutoBackupOnOpen == value)
                {
                    return;
                }

                _AutoBackupOnOpen = value;
                this.NotifyOfPropertyChange(nameof(AutoBackupOnOpen));
                Save();
            }
        }

        public bool RememberLastFolder
        {
            get
            {
                EnsureLoaded();
                return _RememberLastFolder;
            }

            set
            {
                EnsureLoaded();
                if (_RememberLastFolder == value)
                {
                    return;
                }

                _RememberLastFolder = value;
                this.NotifyOfPropertyChange(nameof(RememberLastFolder));
                Save();
            }
        }

        public bool ConfirmBeforeOverwrite
        {
            get
            {
                EnsureLoaded();
                return _ConfirmBeforeOverwrite;
            }

            set
            {
                EnsureLoaded();
                if (_ConfirmBeforeOverwrite == value)
                {
                    return;
                }

                _ConfirmBeforeOverwrite = value;
                this.NotifyOfPropertyChange(nameof(ConfirmBeforeOverwrite));
                Save();
            }
        }

        // Added 2026-12-01 (TJRitz fork): the Backpack/Bank list rows
        // bind to this through SettingsViewModel.Current (the same
        // x:Static pattern ShellView uses for the hide-section
        // toggles), so flipping it restyles the lists live.
        public bool HighlightBlackRarityItems
        {
            get
            {
                EnsureLoaded();
                return _HighlightBlackRarityItems;
            }

            set
            {
                EnsureLoaded();
                if (_HighlightBlackRarityItems == value)
                {
                    return;
                }

                _HighlightBlackRarityItems = value;
                this.NotifyOfPropertyChange(nameof(HighlightBlackRarityItems));
                Save();
            }
        }

        public string[] UiSizeOptions
        {
            get { return _UiSizeOptions; }
        }

        public string UiSize
        {
            get
            {
                EnsureLoaded();
                return _UiSize;
            }

            set
            {
                EnsureLoaded();
                if (value == null ||
                    Array.IndexOf(_UiSizeOptions, value) < 0 ||
                    _UiSize == value)
                {
                    return;
                }

                _UiSize = value;
                this.NotifyOfPropertyChange(nameof(UiSize));
                this.NotifyOfPropertyChange(nameof(UiFontSize));
                Save();
            }
        }

        // The shell root binds its FontSize to this, so changing the size
        // re-scales the whole editor live. Small 11, Medium 12 (the WPF
        // default), Large 14.
        public double UiFontSize
        {
            get { return CurrentUiFontSize; }
        }

        // Every font family installed on this PC, for the Custom theme
        // title font picker. Sorted, so Segoe UI is easy to find again.
        public string[] AvailableFonts
        {
            get
            {
                return Fonts.SystemFontFamilies
                    .Select(f => f.Source)
                    .OrderBy(name => name)
                    .ToArray();
            }
        }

        public string CustomTitleFont
        {
            get
            {
                EnsureLoaded();
                return _CustomTitleFont;
            }

            set
            {
                EnsureLoaded();
                if (string.IsNullOrEmpty(value) == true ||
                    _CustomTitleFont == value)
                {
                    return;
                }

                _CustomTitleFont = value;
                this.NotifyOfPropertyChange(nameof(CustomTitleFont));
                Save();
                if (_Theme == "Custom")
                {
                    ThemeManager.ApplyTheme("Custom");
                }
            }
        }

        public string[] NavigationStyleOptions
        {
            get { return _NavigationStyleOptions; }
        }

        public string NavigationStyle
        {
            get
            {
                EnsureLoaded();
                return _NavigationStyle;
            }

            set
            {
                EnsureLoaded();
                if (value == null ||
                    Array.IndexOf(_NavigationStyleOptions, value) < 0 ||
                    _NavigationStyle == value)
                {
                    return;
                }

                _NavigationStyle = value;
                this.NotifyOfPropertyChange(nameof(NavigationStyle));
                this.NotifyOfPropertyChange(nameof(IsNavigationTabs));
                this.NotifyOfPropertyChange(nameof(IsNavigationDropdown));
                Save();
            }
        }

        // True when the tab strip replaces the section dropdown, so the
        // shell can show one navigation and hide the other.
        public bool IsNavigationTabs
        {
            get
            {
                EnsureLoaded();
                return _NavigationStyle == "Tabs";
            }
        }

        public bool IsNavigationDropdown
        {
            get
            {
                EnsureLoaded();
                return _NavigationStyle != "Tabs";
            }
        }

        // One hide checkbox per section. Each just flips that section's
        // membership in the hidden set and saves.

        private bool GetHidden(string section)
        {
            EnsureLoaded();
            return _HiddenSections.Contains(section);
        }

        private void SetHidden(string section, bool hidden)
        {
            EnsureLoaded();
            bool changed;
            if (hidden == true)
            {
                changed = _HiddenSections.Add(section);
            }
            else
            {
                changed = _HiddenSections.Remove(section);
            }

            if (changed == true)
            {
                Save();
            }
        }

        public bool HideCharacter
        {
            get { return this.GetHidden("Character"); }
            set
            {
                this.SetHidden("Character", value);
                this.NotifyOfPropertyChange(nameof(HideCharacter));
            }
        }

        public bool HideInventory
        {
            get { return this.GetHidden("Inventory"); }
            set
            {
                this.SetHidden("Inventory", value);
                this.NotifyOfPropertyChange(nameof(HideInventory));
            }
        }

        public bool HideProgress
        {
            get { return this.GetHidden("Progress"); }
            set
            {
                this.SetHidden("Progress", value);
                this.NotifyOfPropertyChange(nameof(HideProgress));
            }
        }

        public bool HideProfile
        {
            get { return this.GetHidden("Profile"); }
            set
            {
                this.SetHidden("Profile", value);
                this.NotifyOfPropertyChange(nameof(HideProfile));
            }
        }

        public bool HideMods
        {
            get { return GetHidden("Mods"); }
            set
            {
                SetHidden("Mods", value);
                this.NotifyOfPropertyChange(nameof(HideMods));
            }
        }

        public bool HideUpdates
        {
            get { return this.GetHidden("Updates"); }
            set
            {
                this.SetHidden("Updates", value);
                this.NotifyOfPropertyChange(nameof(HideUpdates));
            }
        }

        public bool HideErrorLog
        {
            get { return this.GetHidden("ErrorLog"); }
            set
            {
                this.SetHidden("ErrorLog", value);
                this.NotifyOfPropertyChange(nameof(HideErrorLog));
            }
        }


        // "Your files" card (2026-12-03, Terry): where the
        // editor keeps settings, logs and save backups. It was
        // only ever said in old patch notes; preservation info
        // belongs front and center.
        public string AppDataFolderPath
        {
            get
            {
                var folder = AppPaths.AppDataFolder;
                return string.IsNullOrEmpty(folder) == true
                    ? "(AppData folder unavailable)"
                    : folder;
            }
        }

        public string BackupsFolderPath
        {
            get { return AppPaths.BackupsFolder; }
        }

        // Every folder the editor uses, each openable from
        // inside the app (Terry, 2026-12-03): nobody should
        // have to hunt through Explorer for their own saves
        // and backups.
        private static string PathOrNotFound(string path)
        {
            return string.IsNullOrEmpty(path) == true
                ? "(not found on this PC)"
                : path;
        }

        public string SaveBackupsPath
        {
            get { return PathOrNotFound(AppPaths.BackupsFolder); }
        }

        public string GameBackupsPath
        {
            get { return PathOrNotFound(AppPaths.GameBackupsFolder); }
        }

        public string ErrorLogFolderPath
        {
            get
            {
                var logPath = AppPaths.LogFilePath;
                return PathOrNotFound(string.IsNullOrEmpty(logPath) == true
                    ? null
                    : System.IO.Path.GetDirectoryName(logPath));
            }
        }

        public string CommunityScreenshotsPath
        {
            get { return PathOrNotFound(AppPaths.CommunityScreenshotsFolder); }
        }

        public string InstallFolderPath
        {
            get { return PathOrNotFound(AppPaths.InstallFolder); }
        }

        // BL1's two editions keep separate save homes, so the
        // files card lists both (2026-12-04).
        public string Bl1OriginalSaveFolderPath
        {
            get { return PathOrNotFound(SaveLibraryScanner.Bl1EditionSaveFolder(false)); }
        }

        public string Bl1EnhancedSaveFolderPath
        {
            get { return PathOrNotFound(SaveLibraryScanner.Bl1EditionSaveFolder(true)); }
        }

        public string Bl2SaveFolderPath
        {
            get { return PathOrNotFound(SaveLibraryScanner.GameSaveFolder(GameKind.Borderlands2)); }
        }

        public string TpsSaveFolderPath
        {
            get { return PathOrNotFound(SaveLibraryScanner.GameSaveFolder(GameKind.PreSequel)); }
        }

        private void OpenFolder(string folder, bool createIfMissing)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) == true)
                {
                    return;
                }

                if (createIfMissing == true)
                {
                    System.IO.Directory.CreateDirectory(folder);
                }
                else if (System.IO.Directory.Exists(folder) == false)
                {
                    return;
                }

                // Explorer handoff, same elevation-safe route
                // the Updates links use.
                System.Diagnostics.Process.Start("explorer.exe", "\"" + folder + "\"");
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Open folder failed: " + folder, ex);
            }
        }

        public void OpenAppDataFolder()
        {
            this.OpenFolder(AppPaths.AppDataFolder, true);
        }

        public void OpenSaveBackups()
        {
            this.OpenFolder(AppPaths.BackupsFolder, true);
        }

        public void OpenGameBackups()
        {
            this.OpenFolder(AppPaths.GameBackupsFolder, true);
        }

        public void OpenErrorLogFolder()
        {
            var logPath = AppPaths.LogFilePath;
            this.OpenFolder(string.IsNullOrEmpty(logPath) == true
                ? null
                : System.IO.Path.GetDirectoryName(logPath), true);
        }

        public void OpenCommunityScreenshots()
        {
            this.OpenFolder(AppPaths.CommunityScreenshotsFolder, true);
        }

        public void OpenInstallFolder()
        {
            this.OpenFolder(AppPaths.InstallFolder, false);
        }

        public void OpenBl1OriginalSaveFolder()
        {
            this.OpenFolder(SaveLibraryScanner.Bl1EditionSaveFolder(false), false);
        }

        public void OpenBl1EnhancedSaveFolder()
        {
            this.OpenFolder(SaveLibraryScanner.Bl1EditionSaveFolder(true), false);
        }

        public void OpenBl2SaveFolder()
        {
            this.OpenFolder(SaveLibraryScanner.GameSaveFolder(GameKind.Borderlands2), false);
        }

        public void OpenTpsSaveFolder()
        {
            this.OpenFolder(SaveLibraryScanner.GameSaveFolder(GameKind.PreSequel), false);
        }

    }
}
