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
// SaveEdit.settings.json next to the exe, using the hand-rolled
// Helpers/Json.cs (net40, no JSON library). A missing or corrupt file
// falls back to defaults. The shell reads the static accessors
// (CurrentTheme, CurrentAutoMaximize, IsSectionHidden) to apply the theme
// and filter the dropdown; the Settings tab itself just edits the values.
// The custom colours live under "customTheme" in the same file, one
// "#RRGGBB" string per Tj* brush; the Custom theme defaults to the
// Borderlands Orange colours until the user changes them.

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using Caliburn.Micro;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;
using Microsoft.Win32;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(SettingsViewModel))]
    internal class SettingsViewModel : PropertyChangedBase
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

        private static readonly string[] _ActionLayoutOptions = new[]
        {
            "Buttons",
            "Menus",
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
        private static string _ActionLayout = "Buttons";

        // Added 2026-12-01 (v1.1): the Sync All cap. Chosen=false
        // means Sync All has never been set up, so its first click
        // opens the cap menu instead of syncing. The cap level is
        // Normal 30, TVHM 50, UVHM 80 + OP level (0-10) — OP10 is
        // the max, never higher.
        private static bool _SyncAllCapChosen = false;
        private static string _SyncAllPlaythrough = "UVHM";
        private static int _SyncAllOpLevel = 0;

        // Added 2026-12-01 (Game Patches): where Borderlands2.exe
        // lives, for the sanity-check patch. Empty means "not set
        // yet" — the Settings tab auto-detects it (Steam/Epic) and
        // stores what it finds, and Browse overrides it.
        private static string _Borderlands2ExePath = "";
        private static string _PreSequelExePath = "";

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
        };

        public static SettingsViewModel Current { get; private set; }

        public SettingsViewModel()
        {
            EnsureLoaded();
            Current = this;
            this.InitializeGamePatch();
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
            _ActionLayout = "Buttons";
            _SyncAllCapChosen = false;
            _SyncAllPlaythrough = "UVHM";
            _SyncAllOpLevel = 0;
            _Borderlands2ExePath = "";

            try
            {
                string path = SettingsPath;
                if (File.Exists(path) == false)
                {
                    return;
                }

                string text = File.ReadAllText(path, new UTF8Encoding(false));
                var root = JsonParser.Parse(text) as JsonObject;
                if (root == null)
                {
                    return;
                }

                JsonValue value;
                if (root.TryGetValue("theme", out value) == true &&
                    value is JsonString)
                {
                    string theme = ((JsonString)value).Value;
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
                    value is JsonObject)
                {
                    var custom = (JsonObject)value;
                    foreach (var key in CustomThemeBrushKeys)
                    {
                        JsonValue colorValue;
                        if (custom.TryGetValue(key, out colorValue) == false ||
                            colorValue is JsonString == false)
                        {
                            continue;
                        }

                        Color color;
                        if (TryParseHexColor(((JsonString)colorValue).Value, out color) == true)
                        {
                            _CustomColors[key] = color;
                        }
                    }
                }

                if (root.TryGetValue("hiddenSections", out value) == true &&
                    value is JsonArray)
                {
                    foreach (var item in ((JsonArray)value).Items)
                    {
                        var str = item as JsonString;
                        if (str != null &&
                            Array.IndexOf(SectionNames, str.Value) >= 0)
                        {
                            _HiddenSections.Add(str.Value);
                        }
                    }
                }

                if (root.TryGetValue("autoMaximize", out value) == true &&
                    value is JsonBool)
                {
                    _AutoMaximize = ((JsonBool)value).Value;
                }

                if (root.TryGetValue("checkForUpdatesOnStartup", out value) == true &&
                    value is JsonBool)
                {
                    _CheckForUpdatesOnStartup = ((JsonBool)value).Value;
                }

                if (root.TryGetValue("autoInstallUpdates", out value) == true &&
                    value is JsonBool)
                {
                    _AutoInstallUpdates = ((JsonBool)value).Value;
                }

                if (root.TryGetValue("inventoryLayout", out value) == true &&
                    value is JsonNumber)
                {
                    int layout = (int)((JsonNumber)value).Value;
                    _InventoryLayout = Math.Max(0, Math.Min(2, layout));
                }

                if (root.TryGetValue("autoBackupOnOpen", out value) == true &&
                    value is JsonBool)
                {
                    _AutoBackupOnOpen = ((JsonBool)value).Value;
                }

                if (root.TryGetValue("rememberLastFolder", out value) == true &&
                    value is JsonBool)
                {
                    _RememberLastFolder = ((JsonBool)value).Value;
                }

                if (root.TryGetValue("confirmBeforeOverwrite", out value) == true &&
                    value is JsonBool)
                {
                    _ConfirmBeforeOverwrite = ((JsonBool)value).Value;
                }

                if (root.TryGetValue("highlightBlackRarityItems", out value) == true &&
                    value is JsonBool)
                {
                    _HighlightBlackRarityItems = ((JsonBool)value).Value;
                }

                if (root.TryGetValue("uiSize", out value) == true &&
                    value is JsonString)
                {
                    string size = ((JsonString)value).Value;
                    if (Array.IndexOf(_UiSizeOptions, size) >= 0)
                    {
                        _UiSize = size;
                    }
                }

                if (root.TryGetValue("customTitleFont", out value) == true &&
                    value is JsonString)
                {
                    string font = ((JsonString)value).Value;
                    if (string.IsNullOrEmpty(font) == false)
                    {
                        _CustomTitleFont = font;
                    }
                }

                if (root.TryGetValue("lastFolder", out value) == true &&
                    value is JsonString)
                {
                    _LastFolder = ((JsonString)value).Value;
                }

                if (root.TryGetValue("navigationStyle", out value) == true &&
                    value is JsonString)
                {
                    string style = ((JsonString)value).Value;
                    if (Array.IndexOf(_NavigationStyleOptions, style) >= 0)
                    {
                        _NavigationStyle = style;
                    }
                }

                if (root.TryGetValue("actionLayout", out value) == true &&
                    value is JsonString)
                {
                    string layout = ((JsonString)value).Value;
                    if (Array.IndexOf(_ActionLayoutOptions, layout) >= 0)
                    {
                        _ActionLayout = layout;
                    }
                }

                if (root.TryGetValue("syncAllCapChosen", out value) == true &&
                    value is JsonBool)
                {
                    _SyncAllCapChosen = ((JsonBool)value).Value;
                }

                if (root.TryGetValue("syncAllPlaythrough", out value) == true &&
                    value is JsonString)
                {
                    string playthrough = ((JsonString)value).Value;
                    if (Array.IndexOf(_SyncAllPlaythroughOptions, playthrough) >= 0)
                    {
                        _SyncAllPlaythrough = playthrough;
                    }
                }

                if (root.TryGetValue("syncAllOpLevel", out value) == true &&
                    value is JsonNumber)
                {
                    int opLevel = (int)((JsonNumber)value).Value;
                    _SyncAllOpLevel = Math.Max(0, Math.Min(10, opLevel));
                }

                if (root.TryGetValue("borderlands2ExePath", out value) == true &&
                    value is JsonString)
                {
                    _Borderlands2ExePath = ((JsonString)value).Value;
                }

                if (root.TryGetValue("preSequelExePath", out value) == true &&
                    value is JsonString)
                {
                    _PreSequelExePath = ((JsonString)value).Value;
                }

                if (root.TryGetValue("saveLibraryOpen", out value) == true &&
                    value is JsonBool)
                {
                    _SaveLibraryOpen = ((JsonBool)value).Value;
                }

                if (root.TryGetValue("saveLibraryFolders", out value) == true &&
                    value is JsonArray)
                {
                    foreach (var item in ((JsonArray)value).Items)
                    {
                        var str = item as JsonString;
                        if (str != null &&
                            string.IsNullOrEmpty(str.Value) == false &&
                            _SaveLibraryFolders.Contains(str.Value) == false)
                        {
                            _SaveLibraryFolders.Add(str.Value);
                        }
                    }
                }
            }
            catch
            {
                // Corrupt or unreadable file: keep the defaults.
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
                var root = new JsonObject();
                root.Add("theme", new JsonString(_Theme));

                var custom = new JsonObject();
                foreach (var key in CustomThemeBrushKeys)
                {
                    custom.Add(key, new JsonString(ToHexString(_CustomColors[key])));
                }
                root.Add("customTheme", custom);

                var hidden = new JsonArray();
                foreach (var section in _HiddenSections)
                {
                    hidden.Add(new JsonString(section));
                }
                root.Add("hiddenSections", hidden);

                root.Add("autoMaximize", new JsonBool(_AutoMaximize));
                root.Add("checkForUpdatesOnStartup", new JsonBool(_CheckForUpdatesOnStartup));
                root.Add("autoInstallUpdates", new JsonBool(_AutoInstallUpdates));
                root.Add("inventoryLayout", new JsonNumber(_InventoryLayout));
                root.Add("autoBackupOnOpen", new JsonBool(_AutoBackupOnOpen));
                root.Add("rememberLastFolder", new JsonBool(_RememberLastFolder));
                root.Add("confirmBeforeOverwrite", new JsonBool(_ConfirmBeforeOverwrite));
                root.Add("highlightBlackRarityItems", new JsonBool(_HighlightBlackRarityItems));
                root.Add("uiSize", new JsonString(_UiSize));
                root.Add("customTitleFont", new JsonString(_CustomTitleFont));
                root.Add("lastFolder", new JsonString(_LastFolder));
                root.Add("navigationStyle", new JsonString(_NavigationStyle));
                root.Add("actionLayout", new JsonString(_ActionLayout));
                root.Add("syncAllCapChosen", new JsonBool(_SyncAllCapChosen));
                root.Add("syncAllPlaythrough", new JsonString(_SyncAllPlaythrough));
                root.Add("syncAllOpLevel", new JsonNumber(_SyncAllOpLevel));
                root.Add("borderlands2ExePath", new JsonString(_Borderlands2ExePath));
                root.Add("preSequelExePath", new JsonString(_PreSequelExePath));
                root.Add("saveLibraryOpen", new JsonBool(_SaveLibraryOpen));

                var libraryFolders = new JsonArray();
                foreach (var folder in _SaveLibraryFolders)
                {
                    libraryFolders.Add(new JsonString(folder));
                }
                root.Add("saveLibraryFolders", libraryFolders);

                File.WriteAllText(
                    SettingsPath,
                    JsonWriter.Write(root),
                    new UTF8Encoding(false));
            }
            catch
            {
                // A failed save just means the setting won't persist;
                // never break the editor over it.
            }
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

        public static void SetSyncAllCap(string playthrough, int opLevel)
        {
            EnsureLoaded();
            if (Array.IndexOf(_SyncAllPlaythroughOptions, playthrough) < 0)
            {
                playthrough = "UVHM";
            }

            opLevel = Math.Max(0, Math.Min(10, opLevel));
            if (_SyncAllCapChosen == true &&
                _SyncAllPlaythrough == playthrough &&
                _SyncAllOpLevel == opLevel)
            {
                return;
            }

            _SyncAllCapChosen = true;
            _SyncAllPlaythrough = playthrough;
            _SyncAllOpLevel = opLevel;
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
            return game == GameKind.PreSequel
                ? _PreSequelExePath
                : _Borderlands2ExePath;
        }

        public static void SetGameExePath(GameKind game, string path)
        {
            EnsureLoaded();
            if (path == null)
            {
                path = "";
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

        public string[] ActionLayoutOptions
        {
            get { return _ActionLayoutOptions; }
        }

        // How the Backpack/Bank action buttons are laid out
        // (Terry, 2026-12-04): every action as its own button, or
        // grouped into two dropdown menus so the toolbar stays
        // short. The New/Add All dropdowns are menus either way.
        public string ActionLayout
        {
            get
            {
                EnsureLoaded();
                return _ActionLayout;
            }

            set
            {
                EnsureLoaded();
                if (value == null ||
                    Array.IndexOf(_ActionLayoutOptions, value) < 0 ||
                    _ActionLayout == value)
                {
                    return;
                }

                _ActionLayout = value;
                this.NotifyOfPropertyChange(nameof(ActionLayout));
                this.NotifyOfPropertyChange(nameof(IsActionMenus));
                Save();
            }
        }

        public bool IsActionMenus
        {
            get
            {
                EnsureLoaded();
                return _ActionLayout == "Menus";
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


        // Added 2026-12-01 (TJRitz fork): Game Patches. The editor
        // can disable the game's item sanity check itself (the
        // same hex edit OpenBLCMM / the Hex Multitool do), so
        // hybrid and modded gear from Custom Items survives
        // loading without a separate tool. GamePatcher does the
        // work; this is just the Settings card around it. The
        // backup/restore path is spelled out in the card so it is
        // obvious where the original exe went.

        // Phase 1: which game's exe this card is showing
        // (0 = Borderlands 2, 1 = The Pre-Sequel). Defaults to
        // the game of the open save.
        private int _GamePatchGameIndex = -1;

        public int GamePatchGameIndex
        {
            get
            {
                if (this._GamePatchGameIndex < 0)
                {
                    this._GamePatchGameIndex =
                        GameModules.Current.Kind == GameKind.PreSequel ? 1 : 0;
                }

                return this._GamePatchGameIndex;
            }

            set
            {
                if (value < 0 || value > 1 || this._GamePatchGameIndex == value)
                {
                    return;
                }

                this._GamePatchGameIndex = value;
                this.NotifyOfPropertyChange(nameof(GamePatchGameIndex));
                this.NotifyOfPropertyChange(nameof(GameExePath));
                this.NotifyOfPropertyChange(nameof(GamePatchExeName));
                this.InitializeGamePatch();
                this.RefreshTextMods();
            }
        }

        private GameKind GamePatchGame
        {
            get
            {
                return this.GamePatchGameIndex == 1
                    ? GameKind.PreSequel
                    : GameKind.Borderlands2;
            }
        }

        public string GamePatchExeName
        {
            get
            {
                return this.GamePatchGame == GameKind.PreSequel
                    ? "BorderlandsPreSequel.exe"
                    : "Borderlands2.exe";
            }
        }

        private GamePatcher.PatchState _WeaponPatchState = GamePatcher.PatchState.ExeMissing;
        private GamePatcher.PatchState _ItemPatchState = GamePatcher.PatchState.NotCovered;
        private bool _GameBackupExists;
        private string _GamePatchStatusText = "";
        private string _GamePatchBackupText = "";
        private string _ItemDiagnosticKey = "";

        // Console card state (the `set` command, the auto-`say`
        // prefix, and the WillowInput.ini console key),
        // refreshed together with the sanity state.
        private GamePatcher.PatchState _ConsoleSetState = GamePatcher.PatchState.ExeMissing;
        private GamePatcher.PatchState _ConsoleSayState = GamePatcher.PatchState.ExeMissing;
        private bool _ConsoleSayStringPatched;
        private bool _ConsoleSayCodeForm;
        private string _ConsoleCurrentKey;
        private bool _ConsoleIniFound;
        private bool _ConsoleIniBackupExists;
        private bool _DragonKeepStandalone;
        private string _ConsoleStatusText = "";
        private List<string> _ConsoleKeyOptions =
            new List<string>(GamePatcher.ConsoleKeyNames);
        private int _SelectedConsoleKeyIndex;
        private bool _ConsoleKeySelectionInitialized;

        // Array-limit card state (the 100-entry cap and its
        // truncation warning), refreshed together with the
        // sanity state. The Legacy flags mean an older tool's
        // bytes removed the cap; Remove upgrades them.
        private GamePatcher.PatchState _ArrayLimitState = GamePatcher.PatchState.ExeMissing;
        private GamePatcher.PatchState _ArrayMessageState = GamePatcher.PatchState.ExeMissing;
        private bool _ArrayLimitLegacy;
        private bool _ArrayMessageLegacy;
        private string _ArrayLimitStatusText = "";

        // Infinite-ammo card state (the pool clamp site
        // and its routine site), refreshed together with
        // the sanity state.
        private GamePatcher.PatchState _InfiniteAmmoClampState = GamePatcher.PatchState.ExeMissing;
        private GamePatcher.PatchState _InfiniteAmmoCaveState = GamePatcher.PatchState.ExeMissing;
        private string _InfiniteAmmoStatusText = "";

        // Currency-cap card state (the per-currency caps in
        // the exe's constant table), refreshed together with
        // the sanity state. Values align with
        // GamePatcher.CurrencySlotNames for the shown game;
        // the input fields reset to the exe's current caps
        // on every refresh.
        private GamePatcher.PatchState _CurrencyState = GamePatcher.PatchState.ExeMissing;
        private int[] _CurrencyValues;
        private bool _CurrencyHasRecord;
        private string _CurrencyStatusText = "";
        private string _CashCapInput = "";
        private string _EridiumCapInput = "";
        private string _MoonstoneCapInput = "";
        private string _TorgueCapInput = "";
        private string _SeraphCapInput = "";

        // Backpack/bank space card state, same refresh. The
        // space takes over in game once the matching SDUs
        // are bought.
        private GamePatcher.PatchState _BackpackState = GamePatcher.PatchState.ExeMissing;
        private int _BackpackSpaceValue;
        private int _VaultSpaceValue;
        private bool _BackpackHasRecord;
        private string _BackpackStatusText = "";
        private string _BackpackSpaceInput = "";
        private string _VaultSpaceInput = "";

        // Max-level card state, same refresh. StockMax is
        // version-exact once an exe resolves (72 on
        // pre-Lilith Borderlands 2 builds, else 80 / 70).
        private GamePatcher.PatchState _MaxLevelState = GamePatcher.PatchState.ExeMissing;
        private int _MaxLevelCurrent;
        private int _MaxLevelStock;
        private bool _MaxLevelCanRestore;
        private bool _MaxLevelHasRecord;
        private string _MaxLevelStatusText = "";
        private string _MaxLevelInput = "";

        // Runs once when the Settings tab is built: resolve the
        // exe path (remembered, else auto-detect) and read the
        // current patch state.
        private void InitializeGamePatch()
        {
            try
            {
                EnsureLoaded();
                var game = this.GamePatchGame;
                var remembered = CurrentGameExePath(game);
                if (string.IsNullOrEmpty(remembered) == true ||
                    File.Exists(remembered) == false)
                {
                    var detected = GamePatcher.FindGameExe(game);
                    if (string.IsNullOrEmpty(detected) == false)
                    {
                        SetGameExePath(game, detected);
                    }
                }
            }
            catch
            {
                // Detection trouble just means Browse is needed.
            }

            this.RefreshGamePatchStateInternal();
        }

        public string GameExePath
        {
            get
            {
                return CurrentGameExePath(this.GamePatchGame);
            }

            set
            {
                if (value == null)
                {
                    value = "";
                }

                if (CurrentGameExePath(this.GamePatchGame) == value)
                {
                    return;
                }

                SetGameExePath(this.GamePatchGame, value);
                this.NotifyOfPropertyChange(nameof(GameExePath));
                this.RefreshGamePatchStateInternal();
            }
        }

        public string GamePatchStatusText
        {
            get { return this._GamePatchStatusText; }
        }

        public string GamePatchBackupText
        {
            get { return this._GamePatchBackupText; }
        }

        public bool CanDisableSanityCheck
        {
            get
            {
                bool anyEnabled =
                    this._WeaponPatchState == GamePatcher.PatchState.Enabled ||
                    this._ItemPatchState == GamePatcher.PatchState.Enabled;
                bool anyBlocked =
                    this._WeaponPatchState == GamePatcher.PatchState.UnknownBuild ||
                    this._WeaponPatchState == GamePatcher.PatchState.Ambiguous ||
                    this._WeaponPatchState == GamePatcher.PatchState.Unreadable ||
                    this._ItemPatchState == GamePatcher.PatchState.UnknownBuild ||
                    this._ItemPatchState == GamePatcher.PatchState.Ambiguous ||
                    this._ItemPatchState == GamePatcher.PatchState.Unreadable;
                return anyEnabled == true && anyBlocked == false;
            }
        }

        public bool CanRestoreGameExe
        {
            get
            {
                return this._WeaponPatchState == GamePatcher.PatchState.Disabled ||
                    this._ItemPatchState == GamePatcher.PatchState.Disabled ||
                    this._WeaponPatchState == GamePatcher.PatchState.Ambiguous ||
                    this._ItemPatchState == GamePatcher.PatchState.Ambiguous ||
                    this._GameBackupExists == true;
            }
        }

        public string ConsoleStatusText
        {
            get { return this._ConsoleStatusText; }
        }

        // ---- Text Mods (2026-12-04) ----
        // The card shares the Game Patches game selector: mods
        // are per-game, and TJMods.txt lands beside that game's
        // exe. Enabled state + order persist in the library
        // folder (TextMods.SaveState).

        private readonly System.Collections.ObjectModel.ObservableCollection<TextModEntry> _TextModEntries =
            new System.Collections.ObjectModel.ObservableCollection<TextModEntry>();
        private string _TextModsStatusText = "";
        private bool _TextModsLoaded;

        public System.Collections.ObjectModel.ObservableCollection<TextModEntry> TextModEntries
        {
            get
            {
                if (this._TextModsLoaded == false)
                {
                    this.RefreshTextMods();
                }

                return this._TextModEntries;
            }
        }

        public string TextModsStatusText
        {
            get { return this._TextModsStatusText; }
        }

        public string TextModsLibraryPath
        {
            get { return TextMods.LibraryFolder(this.GamePatchGame); }
        }

        public string TextModsDeployedText
        {
            get
            {
                var exePath = CurrentGameExePath(this.GamePatchGame);
                var deployed = TextMods.DeployedPath(exePath);
                if (deployed == null)
                {
                    return "TJMods.txt lands beside the game exe once the Game Patches card above knows where it is.";
                }

                return TextMods.IsDeployed(exePath) == true
                    ? "Deployed: " + deployed + " — at the title screen, open the console and run: exec " + TextMods.DeployedFileName
                    : "Not deployed yet. Deploy writes " + deployed + "; in game, run: exec " + TextMods.DeployedFileName;
            }
        }

        public string TextModsConsoleText
        {
            get
            {
                var exePath = CurrentGameExePath(this.GamePatchGame);
                if (string.IsNullOrEmpty(exePath) == true)
                {
                    return "Text mods run through the in-game console — point the Game Patches card at the exe, then enable the console there.";
                }

                var state = GamePatcher.GetConsoleState(exePath, this.GamePatchGame);
                // SetState.Disabled is the patched state: the
                // console's `set` command works (PatchState names
                // the stock guard, not the feature).
                return state.SetState == GamePatcher.PatchState.Disabled
                    ? "Console is on for this game — exec will work."
                    : "Console is not on yet for this game — enable it on the Game Patches card above, or exec does nothing.";
            }
        }

        public void RefreshTextMods()
        {
            this._TextModsLoaded = true;
            this._TextModEntries.Clear();
            foreach (var entry in TextMods.LoadLibrary(this.GamePatchGame))
            {
                this._TextModEntries.Add(entry);
            }

            this.NotifyOfPropertyChange(nameof(TextModsLibraryPath));
            this.NotifyOfPropertyChange(nameof(TextModsDeployedText));
            this.NotifyOfPropertyChange(nameof(TextModsConsoleText));
        }

        public void TextModToggled()
        {
            TextMods.SaveState(this.GamePatchGame, this._TextModEntries);
            var enabled = 0;
            foreach (var entry in this._TextModEntries)
            {
                if (entry.Enabled == true)
                {
                    enabled++;
                }
            }

            this._TextModsStatusText = enabled == 0
                ? "Nothing ticked — deploy stays off until a mod is ticked."
                : enabled + " mod(s) ticked. Deploy to write them into TJMods.txt.";
            this.NotifyOfPropertyChange(nameof(TextModsStatusText));
        }

        public void MoveTextModUp(TextModEntry entry)
        {
            var index = this._TextModEntries.IndexOf(entry);
            if (index > 0)
            {
                this._TextModEntries.Move(index, index - 1);
                TextMods.SaveState(this.GamePatchGame, this._TextModEntries);
            }
        }

        public void MoveTextModDown(TextModEntry entry)
        {
            var index = this._TextModEntries.IndexOf(entry);
            if (index >= 0 && index < this._TextModEntries.Count - 1)
            {
                this._TextModEntries.Move(index, index + 1);
                TextMods.SaveState(this.GamePatchGame, this._TextModEntries);
            }
        }

        public void AddTextMod()
        {
            var dialog = new OpenFileDialog();
            dialog.Title = "pick a text mod (.txt)";
            dialog.Filter = "Text mods (*.txt)|*.txt|All files (*.*)|*.*";
            dialog.Multiselect = true;
            if (dialog.ShowDialog() != true)
            {
                return;
            }

            var added = 0;
            string error = null;
            foreach (var file in dialog.FileNames)
            {
                if (TextMods.AddModFile(this.GamePatchGame, file, out error) != null)
                {
                    added++;
                }
            }

            this.RefreshTextMods();
            this._TextModsStatusText = added > 0
                ? "Added " + added + " mod(s) to the library. Tick the ones you want, then deploy."
                : "Could not add that file: " + error;
            this.NotifyOfPropertyChange(nameof(TextModsStatusText));
        }

        public void DeployTextMods()
        {
            string error;
            var target = TextMods.Deploy(
                this.GamePatchGame,
                CurrentGameExePath(this.GamePatchGame),
                this._TextModEntries,
                out error);
            this._TextModsStatusText = target != null
                ? "Deployed to " + target + ". In game: console → exec " + TextMods.DeployedFileName + " (re-run it each session — text mods don't persist)."
                : error;
            this.NotifyOfPropertyChange(nameof(TextModsStatusText));
            this.NotifyOfPropertyChange(nameof(TextModsDeployedText));
        }

        public void RemoveDeployedTextMods()
        {
            string error;
            var removed = TextMods.RemoveDeployed(
                CurrentGameExePath(this.GamePatchGame), out error);
            this._TextModsStatusText = removed == true
                ? "TJMods.txt removed (any pre-deploy file was restored from its backup)."
                : error;
            this.NotifyOfPropertyChange(nameof(TextModsStatusText));
            this.NotifyOfPropertyChange(nameof(TextModsDeployedText));
        }

        public void OpenTextModsFolder()
        {
            this.OpenFolder(TextMods.LibraryFolder(this.GamePatchGame), true);
        }

        public List<string> ConsoleKeyOptions
        {
            get { return this._ConsoleKeyOptions; }
        }

        public int SelectedConsoleKeyIndex
        {
            get { return this._SelectedConsoleKeyIndex; }

            set
            {
                if (value < 0 || value >= this._ConsoleKeyOptions.Count ||
                    this._SelectedConsoleKeyIndex == value)
                {
                    return;
                }

                this._SelectedConsoleKeyIndex = value;
                this.NotifyOfPropertyChange(nameof(SelectedConsoleKeyIndex));
                this.NotifyOfPropertyChange(nameof(CanEnableConsole));
            }
        }

        private string SelectedConsoleKey
        {
            get
            {
                return this._SelectedConsoleKeyIndex >= 0 &&
                    this._SelectedConsoleKeyIndex < this._ConsoleKeyOptions.Count
                    ? this._ConsoleKeyOptions[this._SelectedConsoleKeyIndex]
                    : "Tilde";
            }
        }

        private static bool PatchStateBlocked(GamePatcher.PatchState state)
        {
            return state == GamePatcher.PatchState.UnknownBuild ||
                state == GamePatcher.PatchState.Ambiguous ||
                state == GamePatcher.PatchState.Unreadable ||
                state == GamePatcher.PatchState.ExeMissing ||
                state == GamePatcher.PatchState.NotCovered;
        }

        public bool CanEnableConsole
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    PatchStateBlocked(this._ConsoleSetState) == true ||
                    PatchStateBlocked(this._ConsoleSayState) == true)
                {
                    return false;
                }

                bool needsPatch =
                    this._ConsoleSetState == GamePatcher.PatchState.Enabled ||
                    this._ConsoleSayState == GamePatcher.PatchState.Enabled;
                bool keyDiffers = this._ConsoleIniFound == false ||
                    string.Equals(
                        this._ConsoleCurrentKey, this.SelectedConsoleKey,
                        StringComparison.OrdinalIgnoreCase) == false;
                return needsPatch == true || keyDiffers == true;
            }
        }

        public bool CanRestoreConsole
        {
            get
            {
                if (this._DragonKeepStandalone == true)
                {
                    return false;
                }

                return this._ConsoleSetState == GamePatcher.PatchState.Disabled ||
                    this._ConsoleSayState == GamePatcher.PatchState.Disabled ||
                    this._ConsoleIniBackupExists == true;
            }
        }

        public string ArrayLimitStatusText
        {
            get { return this._ArrayLimitStatusText; }
        }

        public bool CanRemoveArrayLimit
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    PatchStateBlocked(this._ArrayLimitState) == true ||
                    PatchStateBlocked(this._ArrayMessageState) == true)
                {
                    return false;
                }

                // Something to do when a site is still stock or
                // carries an older tool's bytes to upgrade.
                return this._ArrayLimitState == GamePatcher.PatchState.Enabled ||
                    this._ArrayMessageState == GamePatcher.PatchState.Enabled ||
                    this._ArrayLimitLegacy == true ||
                    this._ArrayMessageLegacy == true;
            }
        }

        public bool CanRestoreArrayLimit
        {
            get
            {
                if (this._DragonKeepStandalone == true)
                {
                    return false;
                }

                return this._ArrayLimitState == GamePatcher.PatchState.Disabled ||
                    this._ArrayMessageState == GamePatcher.PatchState.Disabled;
            }
        }

        public string InfiniteAmmoStatusText
        {
            get { return this._InfiniteAmmoStatusText; }
        }

        public bool CanEnableInfiniteAmmo
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    PatchStateBlocked(this._InfiniteAmmoClampState) == true ||
                    PatchStateBlocked(this._InfiniteAmmoCaveState) == true)
                {
                    return false;
                }

                return this._InfiniteAmmoClampState == GamePatcher.PatchState.Enabled ||
                    this._InfiniteAmmoCaveState == GamePatcher.PatchState.Enabled;
            }
        }

        public bool CanRestoreInfiniteAmmo
        {
            get
            {
                if (this._DragonKeepStandalone == true)
                {
                    return false;
                }

                return this._InfiniteAmmoClampState == GamePatcher.PatchState.Disabled ||
                    this._InfiniteAmmoCaveState == GamePatcher.PatchState.Disabled;
            }
        }

        public string CurrencyStatusText
        {
            get { return this._CurrencyStatusText; }
        }

        public string CashCapInput
        {
            get { return this._CashCapInput; }

            set
            {
                if (this._CashCapInput == value)
                {
                    return;
                }

                this._CashCapInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(CashCapInput));
                this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            }
        }

        public string EridiumCapInput
        {
            get { return this._EridiumCapInput; }

            set
            {
                if (this._EridiumCapInput == value)
                {
                    return;
                }

                this._EridiumCapInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(EridiumCapInput));
                this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            }
        }

        public string MoonstoneCapInput
        {
            get { return this._MoonstoneCapInput; }

            set
            {
                if (this._MoonstoneCapInput == value)
                {
                    return;
                }

                this._MoonstoneCapInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(MoonstoneCapInput));
                this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            }
        }

        public string TorgueCapInput
        {
            get { return this._TorgueCapInput; }

            set
            {
                if (this._TorgueCapInput == value)
                {
                    return;
                }

                this._TorgueCapInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(TorgueCapInput));
                this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            }
        }

        public string SeraphCapInput
        {
            get { return this._SeraphCapInput; }

            set
            {
                if (this._SeraphCapInput == value)
                {
                    return;
                }

                this._SeraphCapInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(SeraphCapInput));
                this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            }
        }

        // Which cap rows the shown game has: Borderlands 2
        // carries eridium, Torgue tokens and Seraph
        // crystals; The Pre-Sequel carries Moonstone. Cash
        // is always shown.
        public Visibility EridiumCapVisibility
        {
            get
            {
                return this.GamePatchGame == GameKind.PreSequel
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        public Visibility MoonstoneCapVisibility
        {
            get
            {
                return this.GamePatchGame == GameKind.PreSequel
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Visibility TorgueCapVisibility
        {
            get { return this.EridiumCapVisibility; }
        }

        public Visibility SeraphCapVisibility
        {
            get { return this.EridiumCapVisibility; }
        }

        private string CurrencyInputFor(string slotName)
        {
            switch (slotName)
            {
                case "Cash cap":
                    return this._CashCapInput;
                case "Eridium cap":
                    return this._EridiumCapInput;
                case "Moonstone cap":
                    return this._MoonstoneCapInput;
                case "Torgue token cap":
                    return this._TorgueCapInput;
                case "Seraph crystal cap":
                    return this._SeraphCapInput;
                default:
                    return "";
            }
        }

        private void SetCurrencyInputFor(string slotName, string value)
        {
            switch (slotName)
            {
                case "Cash cap":
                    this._CashCapInput = value;
                    break;
                case "Eridium cap":
                    this._EridiumCapInput = value;
                    break;
                case "Moonstone cap":
                    this._MoonstoneCapInput = value;
                    break;
                case "Torgue token cap":
                    this._TorgueCapInput = value;
                    break;
                case "Seraph crystal cap":
                    this._SeraphCapInput = value;
                    break;
            }
        }

        // Parses a cap/space field: plain digits or
        // comma-grouped, inside the allowed range. Out of
        // range is refused, never silently clamped.
        private static bool TryParseValueInput(
            string text, int min, int max, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text) == true)
            {
                return false;
            }

            if (int.TryParse(
                    text.Trim(),
                    NumberStyles.Integer | NumberStyles.AllowThousands,
                    CultureInfo.InvariantCulture,
                    out value) == false)
            {
                return false;
            }

            return value >= min && value <= max;
        }

        private static string FormatCapValue(int value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        public bool CanApplyCurrencyCaps
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    this._CurrencyValues == null ||
                    (this._CurrencyState != GamePatcher.PatchState.Enabled &&
                        this._CurrencyState != GamePatcher.PatchState.Disabled))
                {
                    return false;
                }

                var names = GamePatcher.CurrencySlotNames(this.GamePatchGame);
                var stocks = GamePatcher.CurrencyStockValues(this.GamePatchGame);
                var maxes = GamePatcher.CurrencyMaxValues(this.GamePatchGame);
                bool differs = false;
                for (int i = 0; i < names.Length; i++)
                {
                    int value;
                    if (TryParseValueInput(
                            this.CurrencyInputFor(names[i]),
                            stocks[i], maxes[i], out value) == false)
                    {
                        return false;
                    }

                    if (value != this._CurrencyValues[i])
                    {
                        differs = true;
                    }
                }

                return differs;
            }
        }

        public bool CanRestoreCurrencyCaps
        {
            get
            {
                return this._DragonKeepStandalone == false &&
                    this._CurrencyState == GamePatcher.PatchState.Disabled;
            }
        }

        public string BackpackStatusText
        {
            get { return this._BackpackStatusText; }
        }

        public string BackpackSpaceInput
        {
            get { return this._BackpackSpaceInput; }

            set
            {
                if (this._BackpackSpaceInput == value)
                {
                    return;
                }

                this._BackpackSpaceInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(BackpackSpaceInput));
                this.NotifyOfPropertyChange(nameof(CanApplyBackpackSpace));
            }
        }

        public string VaultSpaceInput
        {
            get { return this._VaultSpaceInput; }

            set
            {
                if (this._VaultSpaceInput == value)
                {
                    return;
                }

                this._VaultSpaceInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(VaultSpaceInput));
                this.NotifyOfPropertyChange(nameof(CanApplyBackpackSpace));
            }
        }

        public bool CanApplyBackpackSpace
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    (this._BackpackState != GamePatcher.PatchState.Enabled &&
                        this._BackpackState != GamePatcher.PatchState.Disabled))
                {
                    return false;
                }

                int backpack;
                int vault;
                if (TryParseValueInput(
                        this._BackpackSpaceInput,
                        GamePatcher.BackpackStockSpace(this.GamePatchGame),
                        GamePatcher.MaxSpaceValue,
                        out backpack) == false ||
                    TryParseValueInput(
                        this._VaultSpaceInput,
                        GamePatcher.VaultStockSpace(this.GamePatchGame),
                        GamePatcher.MaxSpaceValue,
                        out vault) == false)
                {
                    return false;
                }

                return backpack != this._BackpackSpaceValue ||
                    vault != this._VaultSpaceValue;
            }
        }

        public bool CanRestoreBackpackSpace
        {
            get
            {
                return this._DragonKeepStandalone == false &&
                    this._BackpackState == GamePatcher.PatchState.Disabled;
            }
        }

        public string MaxLevelStatusText
        {
            get { return this._MaxLevelStatusText; }
        }

        public string MaxLevelInput
        {
            get { return this._MaxLevelInput; }

            set
            {
                if (this._MaxLevelInput == value)
                {
                    return;
                }

                this._MaxLevelInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(MaxLevelInput));
                this.NotifyOfPropertyChange(nameof(CanApplyMaxLevel));
                this.NotifyOfPropertyChange(nameof(MaxLevelOpWarningText));
                this.NotifyOfPropertyChange(nameof(MaxLevelOpWarningVisibility));
            }
        }

        // Borderlands 2 only: OP levels add on top of the
        // cap, and past a combined 100 loot and ammo stop
        // spawning correctly and saves can break. Warns
        // (never blocks) when the typed max crosses the
        // OP-safe line.
        public string MaxLevelOpWarningText
        {
            get
            {
                int value;
                if (this.GamePatchGame != GameKind.Borderlands2 ||
                    TryParseValueInput(
                        this._MaxLevelInput,
                        this._MaxLevelStock,
                        GamePatcher.MaxLevelMaxValue,
                        out value) == false ||
                    value <= GamePatcher.MaxLevelOpSafeMax)
                {
                    return "";
                }

                return "OP warning: OP levels add on top of this cap (OP10 = +10), so at OP10 the effective level is " +
                    (value + 10) +
                    ". Keep max level + OP at 100 or below — past that, loot and ammo stop spawning correctly and saves can break.";
            }
        }

        public Visibility MaxLevelOpWarningVisibility
        {
            get
            {
                return string.IsNullOrEmpty(this.MaxLevelOpWarningText) == true
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        public bool CanApplyMaxLevel
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    (this._MaxLevelState != GamePatcher.PatchState.Enabled &&
                        this._MaxLevelState != GamePatcher.PatchState.Disabled))
                {
                    return false;
                }

                int value;
                if (TryParseValueInput(
                        this._MaxLevelInput,
                        this._MaxLevelStock,
                        GamePatcher.MaxLevelMaxValue,
                        out value) == false)
                {
                    return false;
                }

                // The stock cap itself goes through Restore,
                // not Apply.
                return value > this._MaxLevelStock &&
                    value != this._MaxLevelCurrent;
            }
        }

        public bool CanRestoreMaxLevel
        {
            get
            {
                return this._DragonKeepStandalone == false &&
                    this._MaxLevelCanRestore == true;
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

        public void BrowseForGameExe()
        {
            var exeName = this.GamePatchExeName;
            var dialog = new OpenFileDialog();
            dialog.Title = "find " + exeName;
            dialog.Filter = exeName + "|" + exeName + "|Programs (*.exe)|*.exe";
            dialog.FileName = exeName;

            try
            {
                var current = this.GameExePath;
                if (string.IsNullOrEmpty(current) == false)
                {
                    var folder = Path.GetDirectoryName(current);
                    if (string.IsNullOrEmpty(folder) == false &&
                        Directory.Exists(folder) == true)
                    {
                        dialog.InitialDirectory = folder;
                    }
                }
            }
            catch
            {
            }

            if (dialog.ShowDialog() == true)
            {
                this.GameExePath = dialog.FileName;
            }
        }

        public void RefreshGamePatchState()
        {
            // Re-detect when the remembered path is gone (game
            // moved, new Steam library, ...).
            try
            {
                if (string.IsNullOrEmpty(this.GameExePath) == true ||
                    File.Exists(this.GameExePath) == false)
                {
                    var detected = GamePatcher.FindGameExe(this.GamePatchGame);
                    if (string.IsNullOrEmpty(detected) == false)
                    {
                        SetGameExePath(this.GamePatchGame, detected);
                        this.NotifyOfPropertyChange(nameof(GameExePath));
                    }
                }
            }
            catch
            {
            }

            this.RefreshGamePatchStateInternal();
        }

        private void RefreshGamePatchStateInternal()
        {
            try
            {
                this._WeaponPatchState = GamePatcher.GetWeaponPatchState(this.GameExePath, this.GamePatchGame);
                this._ItemPatchState = GamePatcher.GetItemPatchState(this.GameExePath, this.GamePatchGame);
            }
            catch
            {
                this._WeaponPatchState = GamePatcher.PatchState.Unreadable;
                this._ItemPatchState = GamePatcher.PatchState.Unreadable;
            }

            if (this._WeaponPatchState == GamePatcher.PatchState.ExeMissing)
            {
                this._GamePatchStatusText =
                    this.GamePatchExeName + " not found yet. Use Browse to point at it — it usually lives in Binaries\\Win32 inside the game folder.";
            }
            else if (this._WeaponPatchState == GamePatcher.PatchState.Unreadable)
            {
                this._GamePatchStatusText =
                    this.GamePatchExeName + " could not be read. Check the path above.";
            }
            else
            {
                this._GamePatchStatusText =
                    "weapons sanity check: " + DescribePatchState(this._WeaponPatchState, "weapon") +
                    "\nitems sanity check: " + DescribePatchState(this._ItemPatchState, "item");
            }

            try
            {
                var backup = GamePatcher.FindNewestBackup(this.GameExePath);
                this._GameBackupExists = backup != null;
                this._GamePatchBackupText = backup != null
                    ? "newest backup of the game exe: " + backup
                    : "no backup yet — one is made automatically before patching, next to the game exe and in your AppData folder, so Restore can always put the original back.";
            }
            catch
            {
                this._GameBackupExists = false;
                this._GamePatchBackupText = "";
            }

            this.RunItemDiagnosticIfNeeded();
            this.RefreshConsoleStateInternal();
            this.RefreshArrayLimitStateInternal();
            this.RefreshInfiniteAmmoStateInternal();
            this.RefreshCurrencyStateInternal();
            this.RefreshBackpackStateInternal();
            this.RefreshMaxLevelStateInternal();

            this.NotifyOfPropertyChange(nameof(GamePatchStatusText));
            this.NotifyOfPropertyChange(nameof(GamePatchBackupText));
            this.NotifyOfPropertyChange(nameof(CanDisableSanityCheck));
            this.NotifyOfPropertyChange(nameof(CanRestoreGameExe));
            this.NotifyOfPropertyChange(nameof(ConsoleStatusText));
            this.NotifyOfPropertyChange(nameof(ConsoleKeyOptions));
            this.NotifyOfPropertyChange(nameof(SelectedConsoleKeyIndex));
            this.NotifyOfPropertyChange(nameof(CanEnableConsole));
            this.NotifyOfPropertyChange(nameof(CanRestoreConsole));
            this.NotifyOfPropertyChange(nameof(ArrayLimitStatusText));
            this.NotifyOfPropertyChange(nameof(CanRemoveArrayLimit));
            this.NotifyOfPropertyChange(nameof(CanRestoreArrayLimit));
            this.NotifyOfPropertyChange(nameof(InfiniteAmmoStatusText));
            this.NotifyOfPropertyChange(nameof(CanEnableInfiniteAmmo));
            this.NotifyOfPropertyChange(nameof(CanRestoreInfiniteAmmo));
            this.NotifyOfPropertyChange(nameof(CurrencyStatusText));
            this.NotifyOfPropertyChange(nameof(CashCapInput));
            this.NotifyOfPropertyChange(nameof(EridiumCapInput));
            this.NotifyOfPropertyChange(nameof(MoonstoneCapInput));
            this.NotifyOfPropertyChange(nameof(TorgueCapInput));
            this.NotifyOfPropertyChange(nameof(SeraphCapInput));
            this.NotifyOfPropertyChange(nameof(EridiumCapVisibility));
            this.NotifyOfPropertyChange(nameof(MoonstoneCapVisibility));
            this.NotifyOfPropertyChange(nameof(TorgueCapVisibility));
            this.NotifyOfPropertyChange(nameof(SeraphCapVisibility));
            this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            this.NotifyOfPropertyChange(nameof(CanRestoreCurrencyCaps));
            this.NotifyOfPropertyChange(nameof(BackpackStatusText));
            this.NotifyOfPropertyChange(nameof(BackpackSpaceInput));
            this.NotifyOfPropertyChange(nameof(VaultSpaceInput));
            this.NotifyOfPropertyChange(nameof(CanApplyBackpackSpace));
            this.NotifyOfPropertyChange(nameof(CanRestoreBackpackSpace));
            this.NotifyOfPropertyChange(nameof(MaxLevelStatusText));
            this.NotifyOfPropertyChange(nameof(MaxLevelInput));
            this.NotifyOfPropertyChange(nameof(MaxLevelOpWarningText));
            this.NotifyOfPropertyChange(nameof(MaxLevelOpWarningVisibility));
            this.NotifyOfPropertyChange(nameof(CanApplyMaxLevel));
            this.NotifyOfPropertyChange(nameof(CanRestoreMaxLevel));
        }

        // Reads the console state (exe sites + WillowInput.ini
        // key) and rebuilds the console rows and the key picker.
        // The picker keeps the user's chosen key across
        // refreshes; the first refresh selects the key already
        // in the INI when there is one.
        private void RefreshConsoleStateInternal()
        {
            var previousKey = this.SelectedConsoleKey;

            try
            {
                var state = GamePatcher.GetConsoleState(
                    this.GameExePath, this.GamePatchGame);
                this._ConsoleSetState = state.SetState;
                this._ConsoleSayState = state.SayState;
                this._ConsoleSayStringPatched = state.SayStringPatched;
                this._ConsoleSayCodeForm = state.SayCodeFormPatched;
                this._ConsoleCurrentKey = state.ConsoleKey;
                this._ConsoleIniFound = state.IniFound;
                this._ConsoleIniBackupExists = state.IniBackupExists;
                this._DragonKeepStandalone = state.DragonKeepStandalone;
            }
            catch
            {
                this._ConsoleSetState = GamePatcher.PatchState.Unreadable;
                this._ConsoleSayState = GamePatcher.PatchState.Unreadable;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._ConsoleStatusText =
                    "console: not available — this exe looks like the standalone Assault on Dragon Keep game, and the `set` edit breaks it. Point the card at Borderlands 2 or The Pre-Sequel.";
            }
            else if (this._ConsoleSetState == GamePatcher.PatchState.ExeMissing)
            {
                this._ConsoleStatusText =
                    "console: game exe not found yet.";
            }
            else if (this._ConsoleSetState == GamePatcher.PatchState.Unreadable)
            {
                this._ConsoleStatusText =
                    "console: the game exe could not be read. Check the path above.";
            }
            else
            {
                this._ConsoleStatusText =
                    "console `set` command: " + DescribeConsoleSetState(this._ConsoleSetState) +
                    "\nauto-`say`: " + DescribeConsoleSayState() +
                    "\nconsole key: " + DescribeConsoleKey();
            }

            // Rebuild the key picker: the standard list, with
            // the INI's current key first when it is not one of
            // the standard names.
            var options = new List<string>(GamePatcher.ConsoleKeyNames);
            if (this._ConsoleCurrentKey != null &&
                options.Exists(name => string.Equals(
                    name, this._ConsoleCurrentKey,
                    StringComparison.OrdinalIgnoreCase)) == false)
            {
                options.Insert(0, this._ConsoleCurrentKey);
            }

            this._ConsoleKeyOptions = options;

            var selectKey = this._ConsoleKeySelectionInitialized == false &&
                this._ConsoleCurrentKey != null
                ? this._ConsoleCurrentKey
                : previousKey;
            int index = options.FindIndex(name => string.Equals(
                name, selectKey, StringComparison.OrdinalIgnoreCase));
            if (index < 0 && this._ConsoleCurrentKey != null)
            {
                index = options.FindIndex(name => string.Equals(
                    name, this._ConsoleCurrentKey,
                    StringComparison.OrdinalIgnoreCase));
            }

            this._SelectedConsoleKeyIndex = index >= 0 ? index : 0;
            this._ConsoleKeySelectionInitialized = true;
        }

        private static string DescribeConsoleSetState(GamePatcher.PatchState state)
        {
            switch (state)
            {
                case GamePatcher.PatchState.Enabled:
                    return "OFF — `set` commands (and text mods) will not run.";
                case GamePatcher.PatchState.Disabled:
                    return "ON — `set` commands and text mods run.";
                case GamePatcher.PatchState.UnknownBuild:
                    return "unknown — this game exe does not match a build the editor knows how to patch, so console patching is off for safety; nothing will be written.";
                case GamePatcher.PatchState.Ambiguous:
                    return "unknown — the patch pattern matched more than once in this exe, so console patching is off for safety.";
                default:
                    return "unknown.";
            }
        }

        private string DescribeConsoleSayState()
        {
            switch (this._ConsoleSayState)
            {
                case GamePatcher.PatchState.Enabled:
                    return "present — console commands the game doesn't recognize get sent as chat text.";
                case GamePatcher.PatchState.Disabled:
                    if (this._ConsoleSayCodeForm == true &&
                        this._ConsoleSayStringPatched == false)
                    {
                        return "removed (by another tool — Restore console leaves that part to an exe backup or Steam verify).";
                    }

                    return "removed — commands stay commands.";
                case GamePatcher.PatchState.UnknownBuild:
                    return "unknown — this game exe does not match a build the editor knows how to patch, so console patching is off for safety; nothing will be written.";
                case GamePatcher.PatchState.Ambiguous:
                    return "unknown — the patch pattern matched more than once in this exe, so console patching is off for safety.";
                default:
                    return "unknown.";
            }
        }

        // Reads the array-limit state (cap site + warning
        // site) and rebuilds the array-limit rows.
        private void RefreshArrayLimitStateInternal()
        {
            try
            {
                var state = GamePatcher.GetArrayLimitState(
                    this.GameExePath, this.GamePatchGame);
                this._ArrayLimitState = state.LimitState;
                this._ArrayMessageState = state.MessageState;
                this._ArrayLimitLegacy = state.LimitLegacy;
                this._ArrayMessageLegacy = state.MessageLegacy;
            }
            catch
            {
                this._ArrayLimitState = GamePatcher.PatchState.Unreadable;
                this._ArrayMessageState = GamePatcher.PatchState.Unreadable;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._ArrayLimitStatusText =
                    "array limit: not available — this exe looks like the standalone Assault on Dragon Keep game. Point the card at Borderlands 2 or The Pre-Sequel.";
            }
            else if (this._ArrayLimitState == GamePatcher.PatchState.ExeMissing)
            {
                this._ArrayLimitStatusText =
                    "array limit: game exe not found yet.";
            }
            else if (this._ArrayLimitState == GamePatcher.PatchState.Unreadable)
            {
                this._ArrayLimitStatusText =
                    "array limit: the game exe could not be read. Check the path above.";
            }
            else
            {
                this._ArrayLimitStatusText =
                    "array limit: " + DescribeArrayLimitState() +
                    "\ntruncation warning: " + DescribeArrayMessageState();
            }
        }

        private string DescribeArrayLimitState()
        {
            switch (this._ArrayLimitState)
            {
                case GamePatcher.PatchState.Enabled:
                    return "capped at 100 entries — big text mods get cut off.";
                case GamePatcher.PatchState.Disabled:
                    return this._ArrayLimitLegacy == true
                        ? "removed (old-style patch) — an older tool's bytes; Remove upgrades them to the modern form."
                        : "removed — big text mods load past the 100-entry cap.";
                case GamePatcher.PatchState.UnknownBuild:
                    return "unknown — this game exe does not match a build the editor knows how to patch, so array-limit patching is off for safety; nothing will be written.";
                case GamePatcher.PatchState.Ambiguous:
                    return "unknown — the patch pattern matched more than once in this exe, so array-limit patching is off for safety.";
                default:
                    return "unknown.";
            }
        }

        private string DescribeArrayMessageState()
        {
            switch (this._ArrayMessageState)
            {
                case GamePatcher.PatchState.Enabled:
                    return "present — the game prints its array-too-large warning when a dump is cut off.";
                case GamePatcher.PatchState.Disabled:
                    return this._ArrayMessageLegacy == true
                        ? "removed (old-style patch) — the old bytes still print the warning at exactly 100 entries; Remove upgrades them."
                        : "removed — no warning printed.";
                case GamePatcher.PatchState.UnknownBuild:
                    return "unknown — this game exe does not match a build the editor knows how to patch, so array-limit patching is off for safety; nothing will be written.";
                case GamePatcher.PatchState.Ambiguous:
                    return "unknown — the patch pattern matched more than once in this exe, so array-limit patching is off for safety.";
                default:
                    return "unknown.";
            }
        }

        // Reads the infinite-ammo state (clamp site +
        // routine site) and rebuilds the status row.
        private void RefreshInfiniteAmmoStateInternal()
        {
            try
            {
                var state = GamePatcher.GetInfiniteAmmoState(
                    this.GameExePath, this.GamePatchGame);
                this._InfiniteAmmoClampState = state.ClampState;
                this._InfiniteAmmoCaveState = state.CaveState;
            }
            catch
            {
                this._InfiniteAmmoClampState = GamePatcher.PatchState.Unreadable;
                this._InfiniteAmmoCaveState = GamePatcher.PatchState.Unreadable;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._InfiniteAmmoStatusText =
                    "infinite ammo: not available — this exe looks like the standalone Assault on Dragon Keep game. Point the card at Borderlands 2 or The Pre-Sequel.";
            }
            else if (this._InfiniteAmmoClampState == GamePatcher.PatchState.ExeMissing)
            {
                this._InfiniteAmmoStatusText =
                    "infinite ammo: game exe not found yet.";
            }
            else if (this._InfiniteAmmoClampState == GamePatcher.PatchState.Unreadable)
            {
                this._InfiniteAmmoStatusText =
                    "infinite ammo: the game exe could not be read. Check the path above.";
            }
            else
            {
                this._InfiniteAmmoStatusText =
                    "infinite ammo: " + DescribeInfiniteAmmoState();
            }
        }

        private string DescribeInfiniteAmmoState()
        {
            if (this._InfiniteAmmoClampState == GamePatcher.PatchState.Disabled &&
                this._InfiniteAmmoCaveState == GamePatcher.PatchState.Disabled)
            {
                return "on — ammo pools (grenades included) never go down, so your reserve never empties. The clip still counts down and reloads like normal.";
            }

            if (this._InfiniteAmmoClampState == GamePatcher.PatchState.Enabled &&
                this._InfiniteAmmoCaveState == GamePatcher.PatchState.Enabled)
            {
                return "off — ammo runs out like stock.";
            }

            if (this._InfiniteAmmoClampState == GamePatcher.PatchState.UnknownBuild ||
                this._InfiniteAmmoCaveState == GamePatcher.PatchState.UnknownBuild)
            {
                return "unknown — this game exe does not match a build the editor knows how to patch, so infinite-ammo patching is off for safety; nothing will be written.";
            }

            if (this._InfiniteAmmoClampState == GamePatcher.PatchState.Ambiguous ||
                this._InfiniteAmmoCaveState == GamePatcher.PatchState.Ambiguous)
            {
                return "unknown — a patch pattern matched more than once in this exe, so infinite-ammo patching is off for safety.";
            }

            return "partly patched — one site is patched and the other is stock. Enable finishes the patch; Restore puts both back.";
        }

        // Reads the currency-cap state and rebuilds the cap
        // rows; the input fields reset to the exe's current
        // caps.
        private void RefreshCurrencyStateInternal()
        {
            try
            {
                var state = GamePatcher.GetCurrencyState(
                    this.GameExePath, this.GamePatchGame);
                this._CurrencyState = state.State;
                this._CurrencyValues = state.Values;
                this._CurrencyHasRecord = state.HasRecord;
            }
            catch
            {
                this._CurrencyState = GamePatcher.PatchState.Unreadable;
                this._CurrencyValues = null;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._CurrencyStatusText =
                    "currency caps: not available — this exe looks like the standalone Assault on Dragon Keep game. Point the card at Borderlands 2 or The Pre-Sequel.";
                return;
            }

            switch (this._CurrencyState)
            {
                case GamePatcher.PatchState.ExeMissing:
                    this._CurrencyStatusText =
                        "currency caps: game exe not found yet.";
                    return;
                case GamePatcher.PatchState.Unreadable:
                    this._CurrencyStatusText =
                        "currency caps: the game exe could not be read. Check the path above.";
                    return;
                case GamePatcher.PatchState.NotCovered:
                    this._CurrencyStatusText =
                        "currency caps: not covered for this build — this Pre-Sequel exe is the pre-UHD build, whose currency table layout couldn't be verified (the Hex Multitool reads its caps at one pair of offsets and writes at another), so the editor won't guess at it. The current UHD/2022 builds are covered.";
                    return;
                case GamePatcher.PatchState.UnknownBuild:
                    this._CurrencyStatusText =
                        "currency caps: unknown — this game exe does not match a build the editor knows how to patch, so currency patching is off for safety; nothing will be written.";
                    return;
                case GamePatcher.PatchState.Ambiguous:
                    this._CurrencyStatusText =
                        "currency caps: unknown — the cap table matched more than once in this exe, so currency patching is off for safety.";
                    return;
            }

            var names = GamePatcher.CurrencySlotNames(this.GamePatchGame);
            var stocks = GamePatcher.CurrencyStockValues(this.GamePatchGame);
            var lines = new List<string>();
            for (int i = 0; i < names.Length; i++)
            {
                int value = this._CurrencyValues[i];
                lines.Add(names[i].ToLowerInvariant() + ": " +
                    FormatCapValue(value) +
                    (value == stocks[i]
                        ? " (stock)"
                        : " (stock is " + FormatCapValue(stocks[i]) + ")"));
                this.SetCurrencyInputFor(names[i], FormatCapValue(value));
            }

            this._CurrencyStatusText = string.Join("\n", lines.ToArray());
        }

        // Reads the backpack/bank space state and rebuilds
        // the space rows; the input fields reset to the
        // exe's current space.
        private void RefreshBackpackStateInternal()
        {
            try
            {
                var state = GamePatcher.GetBackpackState(
                    this.GameExePath, this.GamePatchGame);
                this._BackpackState = state.State;
                this._BackpackSpaceValue = state.BackpackSpace;
                this._VaultSpaceValue = state.VaultSpace;
                this._BackpackHasRecord = state.HasRecord;
            }
            catch
            {
                this._BackpackState = GamePatcher.PatchState.Unreadable;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._BackpackStatusText =
                    "backpack & bank space: not available — this exe looks like the standalone Assault on Dragon Keep game. Point the card at Borderlands 2 or The Pre-Sequel.";
                return;
            }

            switch (this._BackpackState)
            {
                case GamePatcher.PatchState.ExeMissing:
                    this._BackpackStatusText =
                        "backpack & bank space: game exe not found yet.";
                    return;
                case GamePatcher.PatchState.Unreadable:
                    this._BackpackStatusText =
                        "backpack & bank space: the game exe could not be read. Check the path above.";
                    return;
                case GamePatcher.PatchState.UnknownBuild:
                    this._BackpackStatusText =
                        "backpack & bank space: unknown — this game exe does not match a build the editor knows how to patch, so space patching is off for safety; nothing will be written.";
                    return;
                case GamePatcher.PatchState.Ambiguous:
                    this._BackpackStatusText =
                        "backpack & bank space: unknown — the space table matched more than once in this exe, so space patching is off for safety.";
                    return;
            }

            int backpackStock = GamePatcher.BackpackStockSpace(this.GamePatchGame);
            int vaultStock = GamePatcher.VaultStockSpace(this.GamePatchGame);
            this._BackpackStatusText =
                "backpack space: " + FormatCapValue(this._BackpackSpaceValue) + " slots" +
                    (this._BackpackSpaceValue == backpackStock
                        ? " (stock)"
                        : " (stock is " + FormatCapValue(backpackStock) + ")") +
                "\nbank space: " + FormatCapValue(this._VaultSpaceValue) + " slots" +
                    (this._VaultSpaceValue == vaultStock
                        ? " (stock)"
                        : " (stock is " + FormatCapValue(vaultStock) + ")");
            this._BackpackSpaceInput = FormatCapValue(this._BackpackSpaceValue);
            this._VaultSpaceInput = FormatCapValue(this._VaultSpaceValue);
        }

        private void RefreshMaxLevelStateInternal()
        {
            try
            {
                var state = GamePatcher.GetMaxLevelState(
                    this.GameExePath, this.GamePatchGame);
                this._MaxLevelState = state.State;
                this._MaxLevelCurrent = state.CurrentMax;
                this._MaxLevelStock = state.StockMax;
                this._MaxLevelCanRestore = state.CanRestore;
                this._MaxLevelHasRecord = state.HasRecord;
            }
            catch
            {
                this._MaxLevelState = GamePatcher.PatchState.Unreadable;
                this._MaxLevelCanRestore = false;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._MaxLevelStatusText =
                    "max level: not available — this exe looks like the standalone Assault on Dragon Keep game. Point the card at Borderlands 2 or The Pre-Sequel.";
                return;
            }

            switch (this._MaxLevelState)
            {
                case GamePatcher.PatchState.ExeMissing:
                    this._MaxLevelStatusText =
                        "max level: game exe not found yet.";
                    return;
                case GamePatcher.PatchState.Unreadable:
                    this._MaxLevelStatusText =
                        "max level: the game exe could not be read. Check the path above.";
                    return;
                case GamePatcher.PatchState.UnknownBuild:
                    this._MaxLevelStatusText =
                        "max level: unknown — this game exe does not match a build the editor knows how to patch, so max-level patching is off for safety; nothing will be written.";
                    return;
                case GamePatcher.PatchState.Ambiguous:
                    this._MaxLevelStatusText = this._MaxLevelCanRestore == true
                        ? "max level: mixed — the max-level sites are in mixed states (some stock, some raised), likely from another tool. Restore max level puts the stock cap back."
                        : "max level: unknown — a max-level pattern matched more than once in this exe, so max-level patching is off for safety.";
                    return;
            }

            this._MaxLevelStatusText =
                "max level: " + FormatCapValue(this._MaxLevelCurrent) +
                    (this._MaxLevelCurrent == this._MaxLevelStock
                        ? " (stock)"
                        : " (stock is " + FormatCapValue(this._MaxLevelStock) + ")");
            this._MaxLevelInput = FormatCapValue(this._MaxLevelCurrent);
        }

        private string DescribeConsoleKey()
        {
            if (this._ConsoleIniFound == false)
            {
                return "WillowInput.ini not found — launch the game once so it creates its config files, then set the key here.";
            }

            if (this._ConsoleCurrentKey == null)
            {
                return "not set in WillowInput.ini yet — pick a key below and enable the console.";
            }

            return this._ConsoleCurrentKey + " (in WillowInput.ini).";
        }

        private static string DescribePatchState(GamePatcher.PatchState state, string kind)
        {
            switch (state)
            {
                case GamePatcher.PatchState.Enabled:
                    return "ON — the game will delete hybrid " + kind + "s when it loads.";
                case GamePatcher.PatchState.Disabled:
                    return "OFF — hybrid " + kind + "s will survive loading. (Steam's \"verify integrity of game files\" turns it back on; just disable it again here.)";
                case GamePatcher.PatchState.UnknownBuild:
                    return "unknown — this game exe does not match a build the editor knows how to patch (a game update can cause this). Patching is off for safety; nothing will be written.";
                case GamePatcher.PatchState.Ambiguous:
                    return "unknown — the patch pattern matched more than once in this exe, so patching is off for safety. Restore can still put a backup back.";
                case GamePatcher.PatchState.NotCovered:
                    return "not covered yet — no verified " + kind + " patterns for this game, so hybrid " + kind + "s still need the Sanity Saver SDK mod. A read-only diagnostic scan runs below and its results go to the error log, so the patterns can be verified and added.";
                case GamePatcher.PatchState.Unreadable:
                    return "could not be read.";
                default:
                    return "unknown.";
            }
        }

        // When the item call site does not resolve cleanly on
        // this exe (unknown build or ambiguous), scan it
        // (read-only) for locator candidates and put the report
        // in the error log, once per exe version. The status
        // line shows the candidate count.
        private void RunItemDiagnosticIfNeeded()
        {
            try
            {
                if ((this._ItemPatchState != GamePatcher.PatchState.UnknownBuild &&
                        this._ItemPatchState != GamePatcher.PatchState.Ambiguous &&
                        this._ItemPatchState != GamePatcher.PatchState.NotCovered) ||
                    this._WeaponPatchState == GamePatcher.PatchState.ExeMissing ||
                    this._WeaponPatchState == GamePatcher.PatchState.Unreadable)
                {
                    return;
                }

                var exePath = this.GameExePath;
                var info = new FileInfo(exePath);
                var key = exePath + "|" + info.Length + "|" +
                    info.LastWriteTimeUtc.Ticks;
                if (this._ItemDiagnosticKey == key)
                {
                    return;
                }

                this._ItemDiagnosticKey = key;
                int candidateCount;
                var report = GamePatcher.RunItemDiagnostic(exePath, this.GamePatchGame, out candidateCount);
                ErrorLog.Log(report, null);
                this._GamePatchStatusText +=
                    "\nitem diagnostic: " + candidateCount +
                    " call-site candidate(s) found — full report is in the error log (Error Log tab). Send it to Aurora so the item pattern can be checked for this build.";
            }
            catch
            {
                // The diagnostic must never break Settings.
            }
        }

        public void DisableSanityCheck()
        {
            var exeName = this.GamePatchExeName;
            var gameName = this.GamePatchGame == GameKind.PreSequel
                ? "Borderlands: The Pre-Sequel"
                : "Borderlands 2";
            var confirm = MessageBox.Show(
                "Disable the sanity check in " + exeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + exeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• a few bytes in the exe are changed — the same edit OpenBLCMM and the Hex Multitool make\n" +
                "• hybrid and modded gear will then survive loading in game\n" +
                "• \"Restore original\" puts the backup back at any time\n\n" +
                "Quit " + gameName + " first if it is running. Steam's \"verify integrity of game files\" will undo this — just disable it again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.DisableSanityCheck(this.GameExePath, this.GamePatchGame);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreGameExe()
        {
            var confirm = MessageBox.Show(
                "Restore the original " + this.GamePatchExeName + "?\n\n" +
                "The newest backup is copied back over the game exe and checked byte-for-byte. The sanity check will be back on, so the game will delete hybrid and modded gear on load again.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreOriginal(this.GameExePath, this.GamePatchGame);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void EnableConsole()
        {
            var confirm = MessageBox.Show(
                "Enable the in-game console in " + this.GamePatchExeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• the `set` command is enabled and the auto-`say` prefix is removed — the same edits the Hex Multitool makes\n" +
                "• the console key (" + this.SelectedConsoleKey + ") is written to WillowInput.ini, after backing that file up too\n" +
                "• \"Restore console\" puts both back at any time\n\n" +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo the exe edits — just enable the console again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.EnableConsole(
                this.GameExePath, this.GamePatchGame, this.SelectedConsoleKey);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreConsole()
        {
            var confirm = MessageBox.Show(
                "Restore the console patches in " + this.GamePatchExeName + "?\n\n" +
                "The `set` command and the auto-`say` prefix go back to stock, and WillowInput.ini is restored from its backup (the console key goes back to what it was). The sanity check patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreConsole(this.GameExePath, this.GamePatchGame);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RemoveArrayLimit()
        {
            var confirm = MessageBox.Show(
                "Remove the 100-entry array limit in " + this.GamePatchExeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• the cap and its truncation warning are patched out — the modern form of the edit OpenBLCMM makes (an older tool's patch bytes are upgraded to match)\n" +
                "• big text mods then load past the game's 100-entry array cap instead of being cut off\n" +
                "• \"Restore array limit\" puts the cap back at any time\n\n" +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo this — just remove the limit again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.EnableArrayLimit(this.GameExePath, this.GamePatchGame);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreArrayLimit()
        {
            var confirm = MessageBox.Show(
                "Restore the 100-entry array limit in " + this.GamePatchExeName + "?\n\n" +
                "The cap and its truncation warning go back to stock, so big text mods get cut off at 100 entries again. The sanity check and console patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreArrayLimit(this.GameExePath, this.GamePatchGame);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void EnableInfiniteAmmo()
        {
            var confirm = MessageBox.Show(
                "Turn on infinite ammo in " + this.GamePatchExeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• ammo pools (grenades included) stop going down when you fire, so your reserve never empties — the clip still counts down and reloads like normal, the reload just always refills\n" +
                "• health, shields" + (this.GamePatchGame == GameKind.PreSequel ? ", oxygen" : "") + " and experience are untouched\n" +
                "• if a pool is empty, pick up that ammo once and it never runs out from there\n" +
                "• \"Restore infinite ammo\" puts stock ammo behaviour back at any time\n\n" +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo this — just turn it on again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.EnableInfiniteAmmo(this.GameExePath, this.GamePatchGame);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreInfiniteAmmo()
        {
            var confirm = MessageBox.Show(
                "Restore stock ammo behaviour in " + this.GamePatchExeName + "?\n\n" +
                "Ammo pools go down when you fire again, exactly like stock. The sanity check, console and array-limit patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreInfiniteAmmo(this.GameExePath, this.GamePatchGame);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void ApplyCurrencyCaps()
        {
            var names = GamePatcher.CurrencySlotNames(this.GamePatchGame);
            var stocks = GamePatcher.CurrencyStockValues(this.GamePatchGame);
            var maxes = GamePatcher.CurrencyMaxValues(this.GamePatchGame);
            var values = new int[names.Length];
            var lines = new List<string>();
            for (int i = 0; i < names.Length; i++)
            {
                int value;
                if (TryParseValueInput(
                        this.CurrencyInputFor(names[i]),
                        stocks[i], maxes[i], out value) == false)
                {
                    MessageBox.Show(
                        "The " + names[i].ToLowerInvariant() +
                        " must be a whole number between " +
                        FormatCapValue(stocks[i]) + " and " +
                        FormatCapValue(maxes[i]) +
                        ". Nothing was changed.",
                        "game patches",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                values[i] = value;
                lines.Add(names[i].ToLowerInvariant() + ": " +
                    FormatCapValue(value));
            }

            var confirm = MessageBox.Show(
                "Change the currency caps in " + this.GamePatchExeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• the cap numbers in the exe's constant table are changed — the same edit the Hex Multitool makes\n" +
                "• characters can then hold that much before the game stops counting\n" +
                "• \"Restore currency caps\" puts the original numbers back at any time\n\n" +
                "New caps:\n" + string.Join("\n", lines.ToArray()) + "\n\n" +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo this — just apply the caps again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.ApplyCurrencyCaps(
                this.GameExePath, this.GamePatchGame, values);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreCurrencyCaps()
        {
            var confirm = MessageBox.Show(
                "Restore the currency caps in " + this.GamePatchExeName + "?\n\n" +
                "The caps go back to the numbers that were in the exe before this editor first changed them (or the stock caps, if those weren't recorded). Anything a character is holding above the restored cap stays in the save — the game just stops adding more until it drops below the cap. The sanity check, console and array-limit patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreCurrencyCaps(this.GameExePath, this.GamePatchGame);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void ApplyBackpackSpace()
        {
            int backpack;
            int vault;
            if (TryParseValueInput(
                    this._BackpackSpaceInput,
                    GamePatcher.BackpackStockSpace(this.GamePatchGame),
                    GamePatcher.MaxSpaceValue,
                    out backpack) == false ||
                TryParseValueInput(
                    this._VaultSpaceInput,
                    GamePatcher.VaultStockSpace(this.GamePatchGame),
                    GamePatcher.MaxSpaceValue,
                    out vault) == false)
            {
                MessageBox.Show(
                    "Backpack space must be a whole number between " +
                    FormatCapValue(GamePatcher.BackpackStockSpace(this.GamePatchGame)) +
                    " and " + FormatCapValue(GamePatcher.MaxSpaceValue) +
                    ", and bank space between " +
                    FormatCapValue(GamePatcher.VaultStockSpace(this.GamePatchGame)) +
                    " and " + FormatCapValue(GamePatcher.MaxSpaceValue) +
                    ". Nothing was changed.",
                    "game patches",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                "Change the backpack and bank space in " + this.GamePatchExeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• the space numbers in the exe are changed — the same edit the Hex Multitool makes\n" +
                "• the bigger space applies once the matching SDUs are bought in game: backpack " +
                FormatCapValue(backpack) + " slots, bank " + FormatCapValue(vault) + " slots\n" +
                "• \"Restore space\" puts the original numbers back at any time\n\n" +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo this — just apply the space again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.ApplyBackpackSpace(
                this.GameExePath, this.GamePatchGame, backpack, vault);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreBackpackSpace()
        {
            var confirm = MessageBox.Show(
                "Restore the backpack and bank space in " + this.GamePatchExeName + "?\n\n" +
                "The space goes back to the numbers that were in the exe before this editor first changed them (or the stock space, if those weren't recorded). Gear already in an oversized backpack or bank stays there — you just can't add more until it's under the restored space. The sanity check, console and array-limit patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreBackpackSpace(this.GameExePath, this.GamePatchGame);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void ApplyMaxLevel()
        {
            int maxLevel;
            if (TryParseValueInput(
                    this._MaxLevelInput,
                    this._MaxLevelStock,
                    GamePatcher.MaxLevelMaxValue,
                    out maxLevel) == false)
            {
                MessageBox.Show(
                    "Max level must be a whole number between " +
                    FormatCapValue(this._MaxLevelStock) +
                    " (stock) and " +
                    FormatCapValue(GamePatcher.MaxLevelMaxValue) +
                    ". Nothing was changed.",
                    "game patches",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var opWarning = this.MaxLevelOpWarningText;
            var confirm = MessageBox.Show(
                "Raise the max level in " + this.GamePatchExeName + " to " + maxLevel + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• the level-cap sites in the exe are changed — the same edit the Hex Multitool makes\n" +
                "• characters can level past " + FormatCapValue(this._MaxLevelStock) + " and enemies scale with them\n" +
                "• \"Restore max level\" puts the stock cap back at any time\n\n" +
                (string.IsNullOrEmpty(opWarning) == true
                    ? ""
                    : opWarning + "\n\n") +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo this — just apply the max level again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.ApplyMaxLevel(
                this.GameExePath, this.GamePatchGame, maxLevel);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreMaxLevel()
        {
            var confirm = MessageBox.Show(
                "Restore the max level in " + this.GamePatchExeName + "?\n\n" +
                "The cap goes back to the stock " + FormatCapValue(this._MaxLevelStock) + ". Characters already above it keep their level and gear — they just stop gaining levels until the cap is raised again. The sanity check, console, array-limit, currency and space patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "game patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreMaxLevel(this.GameExePath, this.GamePatchGame);
            MessageBox.Show(
                result.Message,
                "game patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }
    }
}
