// SDK Mods (2026-12-05, TJRitz fork): read and edit bl-sdk
// mod settings from inside the editor. Ground truth verified
// from bl-sdk source (~/workspace/borderlands-editor/
// sdk-mods-research.md):
//   - Settings live at <game>/sdk_mods/settings/<mod>.json
//     for every game; JSON {enabled?, options, keybinds},
//     indent 4; empty settings delete the file; corrupt
//     files fall back to defaults in game.
//   - Options are mods_base dataclasses (Bool/Slider/
//     Spinner/Dropdown/Keybind/Button/Grouped/Nested/Hidden)
//     declared in assignment, decorator, or grouped forms
//     across any .py file in the mod; some mods generate
//     options at runtime, so edits merge into the existing
//     JSON preserving unknown keys, with a raw-JSON fallback.
//   - Legacy ModMenu mods write the same JSON to the same
//     folder; only their option declarations differ.
//   - `enabled` only persists for auto_enable mods.
//   - The game rewrites settings while running, so writes
//     back up (.tjbak) and warn when the game is open.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal enum SdkOptionKind
    {
        Bool,
        Slider,
        Spinner,
        Dropdown,
        Keybind,
        Button,
        Grouped,
        Nested,
        Hidden,
        Unknown,
    }

    internal sealed class SdkOption
    {
        public string Identifier = "";
        public string DisplayName = "";
        public string Description = "";
        public SdkOptionKind Kind = SdkOptionKind.Unknown;
        public JsonValue DefaultValue;
        public double MinValue;
        public double MaxValue;
        public double Step = 1;
        public bool IsInteger = true;
        public string TrueText;
        public string FalseText;
        public readonly List<string> Choices = new List<string>();
        public readonly List<SdkOption> Children = new List<SdkOption>();
        // Identifier path from the options root (group ids
        // then this identifier) — the JSON nesting key.
        public readonly List<string> Path = new List<string>();
        public bool IsKeybind;
    }

    internal sealed class SdkModInfo
    {
        // Properties, not fields (1.4.3 fix8): the Mods card's
        // SDK list binds DisplayName/Author/Version, and WPF
        // binding reads CLR properties only — as fields these
        // rendered as blank rows while selection and the
        // detail header (plain C# reads) worked (Terry's
        // Dec 6, 2026 screenshot: 112 mods, empty bars).
        public string Name { get; set; }          // folder name / .sdkmod stem (module name)
        public string DisplayName { get; set; }
        public string Author { get; set; }
        public string Version { get; set; }
        public bool IsLegacy { get; set; }
        public bool IsSdkmod { get; set; }
        public bool IsInfrastructure { get; set; }
        public string SourcePath { get; set; }    // folder or .sdkmod file
        public string SettingsPath { get; set; }  // resolved; null when not statically known
        public bool SettingsPathKnown { get; set; }
        public bool? AutoEnable { get; set; }
        public readonly List<SdkOption> Options = new List<SdkOption>();
        public readonly List<SdkOption> Keybinds = new List<SdkOption>();
        public string ParseNote { get; set; }

        // Preformatted row segments: XAML StringFormat
        // formats even when empty, which dangled "v by" on
        // mods without a version or author (Terry's #611
        // screenshot: "ui_utils v by").
        public string VersionText
        {
            get { return this.Version.Length > 0 ? "  v" + this.Version : ""; }
        }

        public string AuthorText
        {
            get { return this.Author.Length > 0 ? "  by " + this.Author : ""; }
        }

        // Row tag matching the detail header's wording.
        public string LegacySuffix
        {
            get { return this.IsLegacy == true ? "  (legacy ModMenu mod)" : ""; }
        }

        public SdkModInfo()
        {
            this.Name = "";
            this.DisplayName = "";
            this.Author = "";
            this.Version = "";
            this.SourcePath = "";
            this.SettingsPathKnown = true;
            this.ParseNote = "";
        }
    }

    internal static class SdkMods
    {
        public const string BackupSuffix = ".tjbak";

        // ---- Game root / sdk_mods location ----

        // The game root is the parent of the Binaries folder
        // the exe lives under (Binaries/Win32, Binaries/Win64,
        // OakGame/Binaries/Win64, or plain Binaries for BL1
        // classic). Falls back to walking up looking for an
        // sdk_mods folder.
        public static string GameRootFromExe(string exePath)
        {
            if (string.IsNullOrEmpty(exePath) == true)
            {
                return null;
            }

            var dir = Path.GetDirectoryName(exePath);
            while (string.IsNullOrEmpty(dir) == false)
            {
                if (string.Equals(Path.GetFileName(dir), "Binaries", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return Path.GetDirectoryName(dir);
                }

                if (Directory.Exists(Path.Combine(dir, "sdk_mods")) == true)
                {
                    return dir;
                }

                dir = Path.GetDirectoryName(dir);
            }

            return null;
        }

        public static string SdkModsFolder(string gameRoot)
        {
            return string.IsNullOrEmpty(gameRoot) == true
                ? null
                : Path.Combine(gameRoot, "sdk_mods");
        }

        public static bool IsGameRunning(string exePath)
        {
            if (string.IsNullOrEmpty(exePath) == true)
            {
                return false;
            }

            try
            {
                var name = Path.GetFileNameWithoutExtension(exePath);
                return Process.GetProcessesByName(name).Length > 0;
            }
            catch
            {
                return false;
            }
        }

        // ---- Enumeration ----

        public static List<SdkModInfo> EnumerateMods(string gameRoot)
        {
            var mods = new List<SdkModInfo>();
            var folder = SdkModsFolder(gameRoot);
            if (folder == null || Directory.Exists(folder) == false)
            {
                return mods;
            }

            var seen = new Dictionary<string, SdkModInfo>(StringComparer.OrdinalIgnoreCase);
            try
            {
                // Loose folders first (they win over .sdkmod).
                foreach (var dir in Directory.GetDirectories(folder))
                {
                    var name = Path.GetFileName(dir);
                    if (name.StartsWith(".", StringComparison.Ordinal) == true ||
                        name.Contains(".") == true ||
                        string.Equals(name, "settings", StringComparison.OrdinalIgnoreCase) == true ||
                        string.Equals(name, "__pycache__", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        continue;
                    }

                    var info = ParseMod(name, dir, isSdkmod: false, gameRoot);
                    if (info != null)
                    {
                        seen[name] = info;
                        mods.Add(info);
                    }
                }

                foreach (var file in Directory.GetFiles(folder, "*.sdkmod"))
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (seen.ContainsKey(name) == true)
                    {
                        continue;
                    }

                    var info = ParseMod(name, file, isSdkmod: true, gameRoot);
                    if (info != null)
                    {
                        seen[name] = info;
                        mods.Add(info);
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("SDK Mods enumeration failed: " + folder, ex);
            }

            mods.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            return mods;
        }

        private static SdkModInfo ParseMod(string name, string sourcePath, bool isSdkmod, string gameRoot)
        {
            var info = new SdkModInfo
            {
                Name = name,
                DisplayName = name,
                SourcePath = sourcePath,
                IsSdkmod = isSdkmod,
                IsInfrastructure = IsInfrastructureMod(name),
                SettingsPath = Path.Combine(gameRoot, "sdk_mods", "settings", name + ".json"),
            };

            try
            {
                var sources = ReadPythonSources(sourcePath, isSdkmod);
                if (sources.Count == 0)
                {
                    info.ParseNote = "No Python sources found — settings can still be edited raw if the file exists.";
                    return info;
                }

                var allText = new StringBuilder();
                foreach (var pair in sources)
                {
                    allText.AppendLine(pair.Value);
                }

                var text = allText.ToString();

                // Legacy detection: the loader's own regex on
                // the first 1024 bytes of __init__.py.
                string initText;
                if (sources.TryGetValue("__init__.py", out initText) == true)
                {
                    var head = initText.Length > 1024 ? initText.Substring(0, 1024) : initText;
                    info.IsLegacy = Regex.IsMatch(head, @"from (\.\.ModMenu|Mods(\.\S+)?) import|BL2MOD\):");
                }

                // 1.4.1: legacy detection above reads only the
                // head of __init__.py. A legacy mod whose import
                // sits deeper (or is spelled differently) was
                // parsed as modern, yielded zero options, and
                // showed a blank settings body. Calling the
                // ModMenu option classes anywhere in the sources
                // is legacy enough.
                if (info.IsLegacy == false &&
                    Regex.IsMatch(text, @"Options\.(Boolean|Slider|Spinner|Keybind)\s*\(") == true)
                {
                    info.IsLegacy = true;
                }

                ParseMetadata(text, sources, info);
                ParseSettingsOverride(text, info, gameRoot);
                if (info.IsLegacy == true)
                {
                    ParseLegacyOptions(text, info);
                }
                else
                {
                    ParseOptions(text, info);
                }

                if (info.Options.Count == 0 && info.Keybinds.Count == 0)
                {
                    // Detection is a guess either way; try the
                    // other parser before giving up on controls.
                    if (info.IsLegacy == true)
                    {
                        ParseOptions(text, info);
                    }
                    else
                    {
                        ParseLegacyOptions(text, info);
                    }
                }

                if (info.Options.Count == 0 && info.Keybinds.Count == 0 && info.IsInfrastructure == false)
                {
                    if (SynthesizeOptionsFromSettings(info) == false)
                    {
                        info.ParseNote = "This mod declares no settings options in its code (some mods build theirs at runtime) — raw settings editing below still works.";
                    }
                }
            }
            catch (Exception ex)
            {
                info.ParseNote = "Could not read this mod's code: " + ex.Message;
                ErrorLog.Log("SDK Mods parse failed: " + sourcePath, ex);
            }

            return info;
        }

        // Mods that ship with the SDK itself (libraries and
        // the mod menu), across games: BL2/TPS carry mods_base
        // + legacy_compat; BL1 carries mods_base plus its menu
        // stack. They are listed like any mod (their settings
        // are editable) but flagged so the card can say what
        // they are.
        private static bool IsInfrastructureMod(string name)
        {
            return string.Equals(name, "mods_base", StringComparison.OrdinalIgnoreCase) == true ||
                string.Equals(name, "legacy_compat", StringComparison.OrdinalIgnoreCase) == true ||
                string.Equals(name, "console_mod_menu", StringComparison.OrdinalIgnoreCase) == true ||
                string.Equals(name, "keybinds", StringComparison.OrdinalIgnoreCase) == true ||
                string.Equals(name, "ui_utils", StringComparison.OrdinalIgnoreCase) == true ||
                string.Equals(name, "willow1_mod_menu", StringComparison.OrdinalIgnoreCase) == true ||
                string.Equals(name, "willow2_mod_menu", StringComparison.OrdinalIgnoreCase) == true;
        }

        private static Dictionary<string, string> ReadPythonSources(string sourcePath, bool isSdkmod)
        {
            var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (isSdkmod == false)
            {
                foreach (var file in Directory.GetFiles(sourcePath, "*.py", SearchOption.AllDirectories))
                {
                    if (sources.Count >= 64)
                    {
                        break;
                    }

                    var info = new FileInfo(file);
                    if (info.Length > 512 * 1024)
                    {
                        continue;
                    }

                    sources[Path.GetFileName(file)] = File.ReadAllText(file);
                }

                // BL1 mods (and newer BL2 ones) carry their
                // metadata in pyproject.toml; read it too.
                var pyproject = Path.Combine(sourcePath, "pyproject.toml");
                if (File.Exists(pyproject) == true &&
                    new FileInfo(pyproject).Length <= 512 * 1024)
                {
                    sources["pyproject.toml"] = File.ReadAllText(pyproject);
                }

                return sources;
            }

            // .sdkmod files are zip archives. ZipArchive needs
            // .NET 4.5+, and this editor targets .NET 4.0, so
            // read the archive with the small reader below
            // (DeflateStream ships in System.dll on 4.0).
            foreach (var entry in ReadZipEntries(sourcePath))
            {
                if (sources.Count >= 64)
                {
                    break;
                }

                var isPython = entry.Key.EndsWith(".py", StringComparison.OrdinalIgnoreCase) == true;
                var isPyproject = string.Equals(
                    Path.GetFileName(entry.Key), "pyproject.toml",
                    StringComparison.OrdinalIgnoreCase) == true;
                if ((isPython == false && isPyproject == false) ||
                    entry.Value.Length > 512 * 1024)
                {
                    continue;
                }

                sources[Path.GetFileName(entry.Key)] = entry.Value;
            }

            return sources;
        }

        // Minimal zip reader for .sdkmod archives: central
        // directory walk, stored + deflate entries, text out.
        // Zip64 and other compression methods throw, and the
        // caller reports the mod as unreadable.
        private static List<KeyValuePair<string, string>> ReadZipEntries(string path)
        {
            var data = File.ReadAllBytes(path);
            if (data.Length > 64 * 1024 * 1024)
            {
                throw new InvalidDataException("Archive is too large to read.");
            }

            var eocd = -1;
            var scanFloor = Math.Max(0, data.Length - 65557);
            for (var i = data.Length - 22; i >= scanFloor; i--)
            {
                if (data[i] == 0x50 && data[i + 1] == 0x4B && data[i + 2] == 0x05 && data[i + 3] == 0x06)
                {
                    eocd = i;
                    break;
                }
            }

            if (eocd < 0)
            {
                throw new InvalidDataException("Not a zip archive.");
            }

            var entryCount = ReadUInt16(data, eocd + 10);
            var directoryOffset = ReadUInt32(data, eocd + 16);
            if (entryCount == 0xFFFF || directoryOffset == 0xFFFFFFFF)
            {
                throw new InvalidDataException("Zip64 archives are not supported.");
            }

            var entries = new List<KeyValuePair<string, string>>();
            var cursor = (int)directoryOffset;
            for (var n = 0; n < entryCount; n++)
            {
                if (cursor + 46 > data.Length || ReadUInt32(data, cursor) != 0x02014B50)
                {
                    throw new InvalidDataException("Zip directory is damaged.");
                }

                var method = ReadUInt16(data, cursor + 10);
                var compressedSize = ReadUInt32(data, cursor + 20);
                var uncompressedSize = ReadUInt32(data, cursor + 24);
                var nameLength = ReadUInt16(data, cursor + 28);
                var extraLength = ReadUInt16(data, cursor + 30);
                var commentLength = ReadUInt16(data, cursor + 32);
                var localOffset = ReadUInt32(data, cursor + 42);
                var name = Encoding.UTF8.GetString(data, cursor + 46, nameLength);
                cursor += 46 + nameLength + extraLength + commentLength;

                if (name.EndsWith("/") || uncompressedSize > 4 * 1024 * 1024)
                {
                    continue;
                }

                var local = (int)localOffset;
                if (local + 30 > data.Length || ReadUInt32(data, local) != 0x04034B50)
                {
                    throw new InvalidDataException("Zip entry header is damaged.");
                }

                var dataStart = local + 30 + ReadUInt16(data, local + 26) + ReadUInt16(data, local + 28);
                if (dataStart + compressedSize > data.Length)
                {
                    throw new InvalidDataException("Zip entry runs past the archive.");
                }

                byte[] raw;
                if (method == 0)
                {
                    raw = new byte[compressedSize];
                    Array.Copy(data, dataStart, raw, 0, (int)compressedSize);
                }
                else if (method == 8)
                {
                    using (var input = new MemoryStream(data, dataStart, (int)compressedSize))
                    using (var deflate = new DeflateStream(input, CompressionMode.Decompress))
                    using (var output = new MemoryStream())
                    {
                        deflate.CopyTo(output);
                        raw = output.ToArray();
                    }
                }
                else
                {
                    throw new InvalidDataException("Zip compression method " + method + " is not supported.");
                }

                using (var reader = new StreamReader(new MemoryStream(raw), Encoding.UTF8, true))
                {
                    entries.Add(new KeyValuePair<string, string>(name, reader.ReadToEnd()));
                }
            }

            return entries;
        }

        private static int ReadUInt16(byte[] data, int offset)
        {
            return data[offset] | (data[offset + 1] << 8);
        }

        private static long ReadUInt32(byte[] data, int offset)
        {
            return (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));
        }

        private static void ParseMetadata(string text, Dictionary<string, string> sources, SdkModInfo info)
        {
            // pyproject.toml metadata (BL1 mods and newer BL2
            // ones): [tool.sdkmod] name/auto_enable win over
            // [project] name; version and authors come from
            // [project]. build_mod kwargs below still win over
            // both, matching mods_base's own priority.
            string pyproject;
            if (sources.TryGetValue("pyproject.toml", out pyproject) == true)
            {
                ParsePyprojectMetadata(pyproject, info);
            }

            var author = MatchString(text, @"__author__\s*=\s*""([^""]*)""|__author__\s*=\s*'([^']*)'");
            if (author != null)
            {
                info.Author = author;
            }

            var version = MatchString(text, @"__version__\s*=\s*""([^""]*)""|__version__\s*=\s*'([^']*)'");
            if (version != null)
            {
                info.Version = version;
            }

            var buildMod = ExtractCall(text, "build_mod");
            if (buildMod != null)
            {
                var name = MatchKwargString(buildMod, "name");
                if (name != null)
                {
                    info.DisplayName = name;
                }

                var modAuthor = MatchKwargString(buildMod, "author");
                if (modAuthor != null)
                {
                    info.Author = modAuthor;
                }

                var modVersion = MatchKwargString(buildMod, "version");
                if (modVersion != null)
                {
                    info.Version = modVersion;
                }

                if (Regex.IsMatch(buildMod, @"auto_enable\s*=\s*True") == true)
                {
                    info.AutoEnable = true;
                }
                else if (Regex.IsMatch(buildMod, @"auto_enable\s*=\s*False") == true)
                {
                    info.AutoEnable = false;
                }
            }
        }

        // Line-based TOML scan for the few keys the card
        // shows. Section headers switch context; only
        // [project] and [tool.sdkmod] are read.
        private static void ParsePyprojectMetadata(string pyproject, SdkModInfo info)
        {
            string section = null;
            string projectName = null;
            string sdkmodName = null;
            foreach (var rawLine in pyproject.Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.StartsWith("[") == true && line.EndsWith("]") == true)
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }

                if (section == "tool.sdkmod")
                {
                    var name = TomlStringValue(line, "name");
                    if (name != null)
                    {
                        sdkmodName = name;
                    }

                    if (Regex.IsMatch(line, @"^auto_enable\s*=\s*true\b") == true)
                    {
                        info.AutoEnable = true;
                    }
                    else if (Regex.IsMatch(line, @"^auto_enable\s*=\s*false\b") == true)
                    {
                        info.AutoEnable = false;
                    }
                }
                else if (section == "project")
                {
                    var name = TomlStringValue(line, "name");
                    if (name != null)
                    {
                        projectName = name;
                    }

                    var version = TomlStringValue(line, "version");
                    if (version != null)
                    {
                        info.Version = version;
                    }

                    if (line.StartsWith("authors", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        var authorName = MatchString(
                            line, @"name\s*=\s*""([^""]*)""|name\s*=\s*'([^']*)'");
                        if (authorName != null)
                        {
                            info.Author = authorName;
                        }
                    }
                }
            }

            var display = sdkmodName ?? projectName;
            if (display != null)
            {
                info.DisplayName = display;
            }
        }

        private static string TomlStringValue(string line, string key)
        {
            var match = Regex.Match(
                line,
                @"^" + Regex.Escape(key) + @"\s*=\s*""([^""]*)""|^" +
                Regex.Escape(key) + @"\s*=\s*'([^']*)'");
            if (match.Success == false)
            {
                return null;
            }

            return match.Groups[1].Success == true
                ? match.Groups[1].Value
                : match.Groups[2].Value;
        }

        private static void ParseSettingsOverride(string text, SdkModInfo info, string gameRoot)
        {
            var buildMod = ExtractCall(text, "build_mod");
            if (buildMod == null)
            {
                return;
            }

            var at = buildMod.IndexOf("settings_file", StringComparison.Ordinal);
            if (at < 0)
            {
                return;
            }

            var rest = buildMod.Substring(at);
            var eq = rest.IndexOf('=');
            if (eq < 0)
            {
                return;
            }

            rest = rest.Substring(eq + 1);
            // SETTINGS_DIR / "a" / "b.json" (the documented
            // custom-folder form). Anything else is not
            // statically known — say so instead of guessing.
            var parts = new List<string>();
            foreach (Match match in Regex.Matches(rest, @"""([^""]+)""|'([^']+)'"))
            {
                var value = match.Groups[1].Success == true ? match.Groups[1].Value : match.Groups[2].Value;
                parts.Add(value);
                if (value.EndsWith(".json", StringComparison.OrdinalIgnoreCase) == true)
                {
                    break;
                }
            }

            if (rest.Contains("SETTINGS_DIR") == true && parts.Count > 0 &&
                parts[parts.Count - 1].EndsWith(".json", StringComparison.OrdinalIgnoreCase) == true)
            {
                // f"{SETTINGS_DIR}/Mod.json" arrives as one
                // part carrying the placeholder literally —
                // substitute it (and split path segments)
                // instead of leaking "{SETTINGS_DIR}" into
                // the displayed path.
                var path = Path.Combine(gameRoot, "sdk_mods", "settings");
                foreach (var part in parts)
                {
                    foreach (var segment in part.Replace('\\', '/').Split('/'))
                    {
                        if (segment.Length == 0 || segment == "." ||
                            segment == "{SETTINGS_DIR}" || segment == "SETTINGS_DIR")
                        {
                            continue;
                        }

                        path = Path.Combine(path, segment);
                    }
                }

                info.SettingsPath = path;
            }
            else
            {
                info.SettingsPathKnown = false;
                info.ParseNote = "This mod sets a custom settings file the editor can't resolve from its code — raw editing uses the default path only if it exists.";
            }
        }

        // ---- Option parsing (mods_base) ----

        private static readonly string[] _OptionClasses = new[]
        {
            "BoolOption", "SliderOption", "SpinnerOption", "DropdownOption",
            "KeybindOption", "ButtonOption", "GroupedOption", "NestedOption",
            "HiddenOption",
        };

        private static void ParseOptions(string text, SdkModInfo info)
        {
            var enums = ParseEnumClasses(text);
            var byVar = new Dictionary<string, SdkOption>(StringComparer.Ordinal);
            var byIdentifier = new Dictionary<string, SdkOption>(StringComparer.Ordinal);
            var grouped = new List<SdkOption>();
            var groupedChildren = new HashSet<SdkOption>();

            // Assignment form: var = XOption(...) (possibly
            // annotated: var: HiddenOption[...] = ...)
            foreach (Match match in Regex.Matches(text, @"(?m)^[ \t]*([A-Za-z_][A-Za-z0-9_]*)\s*(?::[^=\n]+)?=\s*(" + string.Join("|", _OptionClasses) + @")\s*\("))
            {
                var call = ExtractCallAt(text, match.Index + match.Length - 1);
                if (call == null)
                {
                    continue;
                }

                var option = ParseOptionCall(match.Groups[2].Value, call, byVar, enums);
                if (option == null)
                {
                    continue;
                }

                byVar[match.Groups[1].Value] = option;
                if (byIdentifier.ContainsKey(option.Identifier) == false)
                {
                    byIdentifier[option.Identifier] = option;
                }

                if (option.Kind == SdkOptionKind.Grouped || option.Kind == SdkOptionKind.Nested)
                {
                    grouped.Add(option);
                }
            }

            // Decorator form: @BoolOption(...) above a def.
            foreach (Match match in Regex.Matches(text, @"@(" + string.Join("|", _OptionClasses) + @")\s*\("))
            {
                var call = ExtractCallAt(text, match.Index + match.Length - 1);
                if (call == null)
                {
                    continue;
                }

                var option = ParseOptionCall(match.Groups[1].Value, call, byVar, enums);
                if (option == null || byIdentifier.ContainsKey(option.Identifier) == true)
                {
                    continue;
                }

                byIdentifier[option.Identifier] = option;
                // The decorated function name is the var handle
                // grouped options reference.
                var defMatch = Regex.Match(text.Substring(match.Index + match.Length), @"def\s+([A-Za-z_][A-Za-z0-9_]*)");
                if (defMatch.Success == true)
                {
                    byVar[defMatch.Groups[1].Value] = option;
                }
            }

            // Grouped children resolve through the var map;
            // children named inline were parsed as their own
            // options already when assigned.
            foreach (var group in grouped)
            {
                ResolveGroupChildren(group, byVar);
                foreach (var child in group.Children)
                {
                    groupedChildren.Add(child);
                }
            }

            foreach (var pair in byIdentifier)
            {
                var option = pair.Value;
                if (groupedChildren.Contains(option) == true)
                {
                    continue;
                }

                if (option.Kind == SdkOptionKind.Keybind)
                {
                    option.IsKeybind = true;
                    info.Keybinds.Add(option);
                }
                else
                {
                    info.Options.Add(option);
                }
            }

            // @keybind("Name") / keybind("Name", ...) forms.
            foreach (Match match in Regex.Matches(text, @"@?keybind\s*\(\s*""([^""]+)""|@?keybind\s*\(\s*'([^']+)'"))
            {
                var name = match.Groups[1].Success == true ? match.Groups[1].Value : match.Groups[2].Value;
                var exists = false;
                foreach (var existing in info.Keybinds)
                {
                    if (existing.Identifier == name)
                    {
                        exists = true;
                        break;
                    }
                }

                if (exists == false)
                {
                    info.Keybinds.Add(new SdkOption
                    {
                        Identifier = name,
                        DisplayName = name,
                        Kind = SdkOptionKind.Keybind,
                        IsKeybind = true,
                    });
                }
            }

            foreach (var option in info.Options)
            {
                AssignOptionPaths(option, new List<string>());
            }

            foreach (var option in info.Keybinds)
            {
                option.Path.Add(option.Identifier);
            }
        }

        private static void ResolveGroupChildren(SdkOption group, Dictionary<string, SdkOption> byVar)
        {
            // Children were stashed as placeholder identifiers
            // (var names) during ParseOptionCall.
            var resolved = new List<SdkOption>();
            foreach (var child in group.Children)
            {
                SdkOption real;
                if (byVar.TryGetValue(child.Identifier, out real) == true)
                {
                    resolved.Add(real);
                }
                else if (child.Kind != SdkOptionKind.Unknown)
                {
                    resolved.Add(child);
                }
            }

            group.Children.Clear();
            group.Children.AddRange(resolved);
        }

        private static void AssignOptionPaths(SdkOption option, List<string> parentPath)
        {
            option.Path.Clear();
            option.Path.AddRange(parentPath);
            option.Path.Add(option.Identifier);
            foreach (var child in option.Children)
            {
                AssignOptionPaths(child, option.Path);
            }
        }

        // Enum classes declared in the mod file
        // (class SpawnLimitType(StrEnum): ...), name ->
        // (member, choice value). Choice value is the
        // string literal when the member carries one
        // (StrEnum), else the member name — matching what
        // the game writes into the settings JSON.
        private static Dictionary<string, List<KeyValuePair<string, string>>> ParseEnumClasses(string text)
        {
            var enums = new Dictionary<string, List<KeyValuePair<string, string>>>(StringComparer.Ordinal);
            foreach (Match match in Regex.Matches(text,
                @"(?m)^class\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(([^)]*)\)\s*:"))
            {
                var bases = match.Groups[2].Value;
                if (bases.Contains("Enum") == false)
                {
                    continue;
                }

                var members = new List<KeyValuePair<string, string>>();
                var bodyStart = match.Index + match.Length;
                // The class body ends at the first dedent
                // (a non-blank line starting at column 0) —
                // scanning to the next class would swallow
                // following function bodies and read their
                // "pass" lines as enum members.
                var bodyBuilder = new StringBuilder();
                foreach (var line in text.Substring(bodyStart).Split('\n'))
                {
                    if (line.Trim().Length > 0 && line[0] != ' ' && line[0] != '\t')
                    {
                        break;
                    }

                    bodyBuilder.AppendLine(line);
                }

                var body = bodyBuilder.ToString();
                foreach (Match member in Regex.Matches(body,
                    @"(?m)^[ \t]+([A-Za-z_][A-Za-z0-9_]*)\s*(?:=\s*""([^""]*)""|=\s*'([^']*)'|=\s*(-?\d+))?\s*(?:#.*)?$"))
                {
                    var name = member.Groups[1].Value;
                    if (name.StartsWith("_") == true || name == "pass" ||
                        name == "def" || name == "return" || name == "class")
                    {
                        continue;
                    }

                    var value = member.Groups[2].Success == true
                        ? member.Groups[2].Value
                        : member.Groups[3].Success == true
                            ? member.Groups[3].Value
                            : name;
                    members.Add(new KeyValuePair<string, string>(name, value));
                }

                if (members.Count > 0)
                {
                    enums[match.Groups[1].Value] = members;
                }
            }

            return enums;
        }

        private static string EnumChoiceValue(
            Dictionary<string, List<KeyValuePair<string, string>>> enums,
            string typeName, string memberName)
        {
            List<KeyValuePair<string, string>> members;
            if (enums != null && enums.TryGetValue(typeName, out members) == true)
            {
                foreach (var pair in members)
                {
                    if (pair.Key == memberName)
                    {
                        return pair.Value;
                    }
                }
            }

            return memberName;
        }

        // Choices from a raw choices expression: string
        // literals, list(EnumName), a bare EnumName, or a
        // list mixing strings and Enum.Member items.
        private static void ParseChoicesInto(
            SdkOption option, string raw,
            Dictionary<string, List<KeyValuePair<string, string>>> enums)
        {
            if (raw == null)
            {
                return;
            }

            var trimmed = raw.Trim();
            var listMatch = Regex.Match(trimmed, @"^list\s*\(\s*([A-Za-z_][A-Za-z0-9_]*)\s*\)$");
            var bareMatch = Regex.Match(trimmed, @"^([A-Za-z_][A-Za-z0-9_]*)$");
            var enumName = listMatch.Success == true
                ? listMatch.Groups[1].Value
                : bareMatch.Success == true ? bareMatch.Groups[1].Value : null;
            List<KeyValuePair<string, string>> members;
            if (enumName != null && enums != null &&
                enums.TryGetValue(enumName, out members) == true)
            {
                foreach (var pair in members)
                {
                    option.Choices.Add(pair.Value);
                }

                return;
            }

            foreach (var item in SplitArgs(trimmed.Trim('[', ']', '(', ')')))
            {
                var literal = ParseStringLiteral(item);
                if (literal != null)
                {
                    option.Choices.Add(literal);
                    continue;
                }

                var memberMatch = Regex.Match(item.Trim(),
                    @"^([A-Za-z_][A-Za-z0-9_]*)\.([A-Za-z_][A-Za-z0-9_]*)$");
                if (memberMatch.Success == true)
                {
                    option.Choices.Add(EnumChoiceValue(
                        enums, memberMatch.Groups[1].Value, memberMatch.Groups[2].Value));
                }
            }
        }

        // Description cleanup: f-string enum references
        // ("{SpawnLimitType.Standard}: ..." and the
        // parenthesized form) read as the plain member name.
        internal static string CleanOptionDescription(string description)
        {
            if (description == null)
            {
                return null;
            }

            var cleaned = Regex.Replace(description,
                @"\{\s*[A-Za-z_][A-Za-z0-9_]*\.([A-Za-z_][A-Za-z0-9_]*)[^}]*\}",
                "$1");
            cleaned = Regex.Replace(cleaned,
                @"\(\s*[A-Za-z_][A-Za-z0-9_]*\.([A-Za-z_][A-Za-z0-9_]*)\s*\)",
                "$1");
            cleaned = Regex.Replace(cleaned,
                @"\{\s*([A-Za-z_][A-Za-z0-9_]*)[^}]*\}",
                "$1");
            return cleaned;
        }

        private static SdkOption ParseOptionCall(string className, string callArgs, Dictionary<string, SdkOption> byVar,
            Dictionary<string, List<KeyValuePair<string, string>>> enums = null)
        {
            var args = SplitArgs(callArgs);
            if (args.Count == 0)
            {
                return null;
            }

            var identifier = ParseStringLiteral(args[0]);
            if (identifier == null)
            {
                return null;
            }

            var option = new SdkOption { Identifier = identifier, DisplayName = identifier };
            switch (className)
            {
                case "BoolOption": option.Kind = SdkOptionKind.Bool; break;
                case "SliderOption": option.Kind = SdkOptionKind.Slider; break;
                case "SpinnerOption": option.Kind = SdkOptionKind.Spinner; break;
                case "DropdownOption": option.Kind = SdkOptionKind.Dropdown; break;
                case "KeybindOption": option.Kind = SdkOptionKind.Keybind; break;
                case "ButtonOption": option.Kind = SdkOptionKind.Button; break;
                case "GroupedOption": option.Kind = SdkOptionKind.Grouped; break;
                case "NestedOption": option.Kind = SdkOptionKind.Nested; break;
                case "HiddenOption": option.Kind = SdkOptionKind.Hidden; break;
                default: option.Kind = SdkOptionKind.Unknown; break;
            }

            // Value: positional arg 1, or the value= kwarg
            // (decorator-style options pass everything by
            // keyword — Spawn Multiplier's sliders read 0
            // because only positionals were read).
            if (option.Kind != SdkOptionKind.Grouped && option.Kind != SdkOptionKind.Nested)
            {
                if (args.Count > 1 && args[1].IndexOf('=') < 0)
                {
                    option.DefaultValue = ParsePythonLiteral(args[1]);
                }

                var valueKwarg = MatchKwargRaw(callArgs, "value");
                if (valueKwarg != null)
                {
                    var memberMatch = Regex.Match(valueKwarg.Trim(),
                        @"^([A-Za-z_][A-Za-z0-9_]*)\.([A-Za-z_][A-Za-z0-9_]*)$");
                    option.DefaultValue = memberMatch.Success == true
                        ? (JsonValue)new JsonString(EnumChoiceValue(
                            enums, memberMatch.Groups[1].Value, memberMatch.Groups[2].Value))
                        : ParsePythonLiteral(valueKwarg);
                }
            }

            if (option.Kind == SdkOptionKind.Slider)
            {
                double min, max;
                if (args.Count > 2 && TryParseNumber(args[2], out min) == true)
                {
                    option.MinValue = min;
                }

                if (args.Count > 3 && TryParseNumber(args[3], out max) == true)
                {
                    option.MaxValue = max;
                }

                var minKwarg = MatchKwargNumber(callArgs, "min_value");
                if (minKwarg != null)
                {
                    option.MinValue = minKwarg.Value;
                }

                var maxKwarg = MatchKwargNumber(callArgs, "max_value");
                if (maxKwarg != null)
                {
                    option.MaxValue = maxKwarg.Value;
                }

                var step = MatchKwargNumber(callArgs, "step");
                if (step != null)
                {
                    option.Step = step.Value;
                }

                if (Regex.IsMatch(callArgs, @"is_integer\s*=\s*False") == true)
                {
                    option.IsInteger = false;
                }
            }

            if (option.Kind == SdkOptionKind.Spinner || option.Kind == SdkOptionKind.Dropdown)
            {
                if (args.Count > 2 && args[2].IndexOf('=') < 0)
                {
                    ParseChoicesInto(option, args[2], enums);
                }

                var choicesKwarg = MatchKwargRaw(callArgs, "choices");
                if (choicesKwarg != null && option.Choices.Count == 0)
                {
                    ParseChoicesInto(option, choicesKwarg, enums);
                }
            }

            if (option.Kind == SdkOptionKind.Grouped || option.Kind == SdkOptionKind.Nested)
            {
                if (args.Count > 1)
                {
                    foreach (var childName in ParseNameList(args[1]))
                    {
                        option.Children.Add(new SdkOption { Identifier = childName, Kind = SdkOptionKind.Unknown });
                    }
                }
            }

            var displayName = MatchKwargString(callArgs, "display_name");
            if (displayName != null)
            {
                option.DisplayName = displayName;
            }

            var description = MatchKwargString(callArgs, "description");
            if (description != null)
            {
                option.Description = CleanOptionDescription(description);
            }

            option.TrueText = MatchKwargString(callArgs, "true_text");
            option.FalseText = MatchKwargString(callArgs, "false_text");
            return option;
        }

        // ---- Legacy ModMenu options ----

        private static void ParseLegacyOptions(string text, SdkModInfo info)
        {
            // ModMenu.Options classes: Boolean, Slider, Spinner,
            // Hidden, Nested, Keybind (SettingsInputs). Caption
            // is the identifier.
            var legacyClasses = new[]
            {
                "Boolean", "Slider", "Spinner", "Hidden", "Nested", "Keybind",
            };

            foreach (Match match in Regex.Matches(text, @"Options\.(" + string.Join("|", legacyClasses) + @")\s*\("))
            {
                var call = ExtractCallAt(text, match.Index + match.Length - 1);
                if (call == null)
                {
                    continue;
                }

                var args = SplitArgs(call);
                if (args.Count == 0)
                {
                    continue;
                }

                var caption = ParseStringLiteral(args[0]);
                if (caption == null)
                {
                    continue;
                }

                var option = new SdkOption { Identifier = caption, DisplayName = caption };
                switch (match.Groups[1].Value)
                {
                    case "Boolean": option.Kind = SdkOptionKind.Bool; break;
                    case "Slider": option.Kind = SdkOptionKind.Slider; break;
                    case "Spinner": option.Kind = SdkOptionKind.Spinner; break;
                    case "Hidden": option.Kind = SdkOptionKind.Hidden; break;
                    case "Nested": option.Kind = SdkOptionKind.Nested; break;
                    case "Keybind": option.Kind = SdkOptionKind.Keybind; option.IsKeybind = true; break;
                }

                if (args.Count > 1)
                {
                    var description = ParseStringLiteral(args[1]);
                    if (description != null)
                    {
                        option.Description = CleanOptionDescription(description);
                    }
                }

                if (args.Count > 2)
                {
                    option.DefaultValue = ParsePythonLiteral(args[2]);
                }

                if (option.Kind == SdkOptionKind.Slider)
                {
                    double min, max, step;
                    if (args.Count > 3 && TryParseNumber(args[3], out min) == true)
                    {
                        option.MinValue = min;
                    }

                    if (args.Count > 4 && TryParseNumber(args[4], out max) == true)
                    {
                        option.MaxValue = max;
                    }

                    if (args.Count > 5 && TryParseNumber(args[5], out step) == true)
                    {
                        option.Step = step;
                    }
                }

                if (option.Kind == SdkOptionKind.Spinner && args.Count > 3)
                {
                    foreach (var choice in ParseStringList(args[3]))
                    {
                        option.Choices.Add(choice);
                    }
                }

                if (option.IsKeybind == true)
                {
                    info.Keybinds.Add(option);
                }
                else
                {
                    info.Options.Add(option);
                }
            }

            foreach (var option in info.Options)
            {
                AssignOptionPaths(option, new List<string>());
            }

            foreach (var option in info.Keybinds)
            {
                option.Path.Add(option.Identifier);
            }
        }

        // 1.4.1: last resort for mods whose options neither
        // parser could read (runtime-built options, unusual
        // code shapes): build editable controls from the
        // settings file itself. Kinds come from the JSON
        // values; saves merge by path exactly like parsed
        // options, so unknown keys still survive.
        private static bool SynthesizeOptionsFromSettings(SdkModInfo info)
        {
            string note;
            var settings = LoadSettings(info, out note);
            if (settings == null)
            {
                return false;
            }

            JsonValue section;
            if (settings.TryGetValue("options", out section) == true)
            {
                var optionsObject = section as JsonObject;
                if (optionsObject != null)
                {
                    foreach (var member in optionsObject.Members)
                    {
                        info.Options.Add(SynthesizeOption(member.Key, member.Value, false));
                    }
                }
            }

            if (settings.TryGetValue("keybinds", out section) == true)
            {
                var keybindsObject = section as JsonObject;
                if (keybindsObject != null)
                {
                    foreach (var member in keybindsObject.Members)
                    {
                        info.Keybinds.Add(SynthesizeOption(member.Key, member.Value, true));
                    }
                }
            }

            if (info.Options.Count == 0 && info.Keybinds.Count == 0)
            {
                return false;
            }

            foreach (var option in info.Options)
            {
                AssignOptionPaths(option, new List<string>());
            }

            foreach (var keybind in info.Keybinds)
            {
                keybind.Path.Add(keybind.Identifier);
            }

            info.ParseNote = "Options read from the mod's settings file (its code didn't declare options the editor could read). Slider ranges are guessed — the number box beside each slider takes exact values.";
            return true;
        }

        private static SdkOption SynthesizeOption(string key, JsonValue value, bool isKeybind)
        {
            var option = new SdkOption
            {
                Identifier = key,
                DisplayName = key.Replace('_', ' '),
                DefaultValue = value,
                IsKeybind = isKeybind,
            };

            if (isKeybind == true)
            {
                option.Kind = SdkOptionKind.Keybind;
                return option;
            }

            var boolean = value as JsonBool;
            if (boolean != null)
            {
                option.Kind = SdkOptionKind.Bool;
                return option;
            }

            var number = value as JsonNumber;
            if (number != null)
            {
                option.Kind = SdkOptionKind.Slider;
                option.IsInteger = number.Raw == null ||
                    (number.Raw.IndexOf('.') < 0 &&
                     number.Raw.IndexOf('e') < 0 &&
                     number.Raw.IndexOf('E') < 0);
                option.MinValue = number.Value < 0 ? number.Value * 2 : 0;
                option.MaxValue = number.Value > 0 ? Math.Max(number.Value * 2, number.Value + 1) : 100;
                option.Step = option.IsInteger == true ? 1 : 0.01;
                return option;
            }

            var group = value as JsonObject;
            if (group != null)
            {
                option.Kind = SdkOptionKind.Grouped;
                foreach (var member in group.Members)
                {
                    option.Children.Add(SynthesizeOption(member.Key, member.Value, false));
                }

                return option;
            }

            // Strings, arrays and anything else edit as raw
            // text; saving parses the text back to JSON, so
            // the value's shape survives.
            option.Kind = SdkOptionKind.Unknown;
            return option;
        }

        // ---- Python literal helpers ----

        private static string ExtractCall(string text, string functionName)
        {
            var at = text.IndexOf(functionName + "(", StringComparison.Ordinal);
            if (at < 0)
            {
                return null;
            }

            return ExtractCallAt(text, at + functionName.Length);
        }

        // Extracts the argument text of the call whose '(' is
        // at openParenIndex, balancing brackets and strings.
        private static string ExtractCallAt(string text, int openParenIndex)
        {
            if (openParenIndex < 0 || openParenIndex >= text.Length || text[openParenIndex] != '(')
            {
                return null;
            }

            var depth = 0;
            var inString = false;
            var quote = '\0';
            for (var i = openParenIndex; i < text.Length; i++)
            {
                var c = text[i];
                if (inString == true)
                {
                    if (c == '\\')
                    {
                        i++;
                        continue;
                    }

                    if (c == quote)
                    {
                        inString = false;
                    }

                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    // Triple-quoted strings: treat the first
                    // quote as the opener; contents rarely
                    // carry unbalanced brackets in practice.
                    inString = true;
                    quote = c;
                    continue;
                }

                if (c == '(' || c == '[' || c == '{')
                {
                    depth++;
                }
                else if (c == ')' || c == ']' || c == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return text.Substring(openParenIndex + 1, i - openParenIndex - 1);
                    }
                }
            }

            return null;
        }

        private static List<string> SplitArgs(string argsText)
        {
            var args = new List<string>();
            var depth = 0;
            var inString = false;
            var quote = '\0';
            var current = new StringBuilder();
            for (var i = 0; i < argsText.Length; i++)
            {
                var c = argsText[i];
                if (inString == true)
                {
                    current.Append(c);
                    if (c == '\\' && i + 1 < argsText.Length)
                    {
                        current.Append(argsText[++i]);
                        continue;
                    }

                    if (c == quote)
                    {
                        inString = false;
                    }

                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    inString = true;
                    quote = c;
                    current.Append(c);
                    continue;
                }

                if (c == '(' || c == '[' || c == '{')
                {
                    depth++;
                }
                else if (c == ')' || c == ']' || c == '}')
                {
                    depth--;
                }
                else if (c == ',' && depth == 0)
                {
                    args.Add(current.ToString().Trim());
                    current.Length = 0;
                    continue;
                }

                current.Append(c);
            }

            if (current.Length > 0)
            {
                args.Add(current.ToString().Trim());
            }

            return args;
        }

        private static string ParseStringLiteral(string text)
        {
            if (text == null)
            {
                return null;
            }

            var trimmed = text.Trim();
            // Concatenated literals ("a" "b" / ("a" "b")):
            // join every string literal found.
            var matches = Regex.Matches(trimmed, @"""((?:\\.|[^""\\])*)""|'((?:\\.|[^'\\])*)'");
            if (matches.Count == 0)
            {
                return null;
            }

            var builder = new StringBuilder();
            foreach (Match match in matches)
            {
                var raw = match.Groups[1].Success == true ? match.Groups[1].Value : match.Groups[2].Value;
                builder.Append(UnescapePythonString(raw));
            }

            return builder.ToString();
        }

        private static JsonValue ParsePythonLiteral(string text)
        {
            if (text == null)
            {
                return null;
            }

            var trimmed = text.Trim();
            if (trimmed == "True")
            {
                return new JsonBool(true);
            }

            if (trimmed == "False")
            {
                return new JsonBool(false);
            }

            if (trimmed == "None")
            {
                return JsonNull.Instance;
            }

            double number;
            if (TryParseNumber(trimmed, out number) == true)
            {
                return new JsonNumber(number, trimmed);
            }

            var str = ParseStringLiteral(trimmed);
            if (str != null)
            {
                return new JsonString(str);
            }

            if (trimmed.StartsWith("[", StringComparison.Ordinal) == true)
            {
                var array = new JsonArray();
                foreach (var item in SplitArgs(trimmed.Trim('[', ']')))
                {
                    var value = ParsePythonLiteral(item);
                    if (value != null)
                    {
                        array.Items.Add(value);
                    }
                }

                return array;
            }

            if (trimmed.StartsWith("{", StringComparison.Ordinal) == true)
            {
                return new JsonObject();
            }

            return null;
        }

        private static bool TryParseNumber(string text, out double value)
        {
            value = 0;
            if (text == null)
            {
                return false;
            }

            return double.TryParse(
                text.Trim().TrimEnd('f', 'F'),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value);
        }

        private static List<string> ParseStringList(string text)
        {
            var result = new List<string>();
            foreach (Match match in Regex.Matches(text ?? "", @"""((?:\\.|[^""\\])*)""|'((?:\\.|[^'\\])*)'"))
            {
                var raw = match.Groups[1].Success == true ? match.Groups[1].Value : match.Groups[2].Value;
                result.Add(UnescapePythonString(raw));
            }

            return result;
        }

        // Proper Python string unescape: the old three-Replace
        // chain left \n, \t and friends literal in setting
        // descriptions (Terry's Item Lights screenshot:
        // "lights.\nDefault Value: 5"). Unknown escapes stay
        // literal, like Python (\d stays \d).
        private static string UnescapePythonString(string raw)
        {
            var builder = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                var c = raw[i];
                if (c != '\\' || i + 1 >= raw.Length)
                {
                    builder.Append(c);
                    continue;
                }

                var next = raw[++i];
                switch (next)
                {
                    case 'n': builder.Append('\n'); break;
                    case 'r': builder.Append('\r'); break;
                    case 't': builder.Append('\t'); break;
                    case '0': builder.Append('\0'); break;
                    case '\\': builder.Append('\\'); break;
                    case '\'': builder.Append('\''); break;
                    case '"': builder.Append('"'); break;
                    case 'x':
                        if (i + 2 < raw.Length && IsHexDigit(raw[i + 1]) && IsHexDigit(raw[i + 2]))
                        {
                            builder.Append((char)Convert.ToInt32(raw.Substring(i + 1, 2), 16));
                            i += 2;
                        }
                        else { builder.Append("\\x"); }
                        break;
                    case 'u':
                        if (i + 4 < raw.Length &&
                            IsHexDigit(raw[i + 1]) && IsHexDigit(raw[i + 2]) &&
                            IsHexDigit(raw[i + 3]) && IsHexDigit(raw[i + 4]))
                        {
                            builder.Append((char)Convert.ToInt32(raw.Substring(i + 1, 4), 16));
                            i += 4;
                        }
                        else { builder.Append("\\u"); }
                        break;
                    default:
                        builder.Append('\\');
                        builder.Append(next);
                        break;
                }
            }

            return builder.ToString();
        }

        private static bool IsHexDigit(char c)
        {
            return (c >= '0' && c <= '9') ||
                (c >= 'a' && c <= 'f') ||
                (c >= 'A' && c <= 'F');
        }

        private static List<string> ParseNameList(string text)
        {
            var result = new List<string>();
            foreach (Match match in Regex.Matches(text ?? "", @"[A-Za-z_][A-Za-z0-9_]*"))
            {
                result.Add(match.Value);
            }

            return result;
        }

        private static string MatchString(string text, string pattern)
        {
            var match = Regex.Match(text, pattern);
            if (match.Success == false)
            {
                return null;
            }

            for (var i = 1; i < match.Groups.Count; i++)
            {
                if (match.Groups[i].Success == true)
                {
                    return match.Groups[i].Value;
                }
            }

            return null;
        }

        private static string MatchKwargString(string callArgs, string kwarg)
        {
            var raw = MatchKwargRaw(callArgs, kwarg);
            return raw == null ? null : ParseStringLiteral(raw);
        }

        private static double? MatchKwargNumber(string callArgs, string kwarg)
        {
            var raw = MatchKwargRaw(callArgs, kwarg);
            double value;
            return raw != null && TryParseNumber(raw, out value) == true ? value : (double?)null;
        }

        private static string MatchKwargRaw(string callArgs, string kwarg)
        {
            var match = Regex.Match(callArgs, @"\b" + kwarg + @"\s*=\s*");
            if (match.Success == false)
            {
                return null;
            }

            var rest = callArgs.Substring(match.Index + match.Length);
            // Take until the top-level comma.
            var args = SplitArgs(rest);
            return args.Count > 0 ? args[0] : null;
        }

        // ---- Settings IO ----

        public static JsonObject LoadSettings(SdkModInfo info, out string note)
        {
            note = null;
            if (info.SettingsPath == null || File.Exists(info.SettingsPath) == false)
            {
                return null;
            }

            try
            {
                var parsed = JsonParser.Parse(File.ReadAllText(info.SettingsPath));
                var obj = parsed as JsonObject;
                if (obj == null)
                {
                    note = "The settings file is not a JSON object — the game will use defaults. Saving here replaces it.";
                }

                return obj;
            }
            catch (Exception ex)
            {
                note = "The settings file could not be read (" + ex.Message + ") — the game will use defaults. Saving here replaces it.";
                return null;
            }
        }

        public static JsonValue GetOptionValue(JsonObject settings, SdkOption option)
        {
            if (settings == null)
            {
                return option.DefaultValue;
            }

            JsonValue section;
            var sectionName = option.IsKeybind == true ? "keybinds" : "options";
            if (settings.TryGetValue(sectionName, out section) == false)
            {
                return option.DefaultValue;
            }

            var current = section as JsonObject;
            if (current == null)
            {
                return option.DefaultValue;
            }

            for (var i = 0; i < option.Path.Count; i++)
            {
                JsonValue next;
                if (current.TryGetValue(option.Path[i], out next) == false)
                {
                    return option.DefaultValue;
                }

                if (i == option.Path.Count - 1)
                {
                    return next;
                }

                current = next as JsonObject;
                if (current == null)
                {
                    return option.DefaultValue;
                }
            }

            return option.DefaultValue;
        }

        public static bool? GetEnabled(JsonObject settings)
        {
            if (settings == null)
            {
                return null;
            }

            JsonValue value;
            if (settings.TryGetValue("enabled", out value) == false)
            {
                return null;
            }

            var boolean = value as JsonBool;
            return boolean == null ? (bool?)null : boolean.Value;
        }

        // Merges changed values into the existing settings
        // JSON (unknown keys survive — runtime-generated
        // options and HiddenOption data are never clobbered),
        // backs the file up first, and writes indent-4 JSON
        // like the game. A fully-empty result deletes the
        // file, matching the game's own behavior.
        public static bool SaveSettings(
            SdkModInfo info,
            List<KeyValuePair<SdkOption, JsonValue>> changes,
            bool? enabled,
            out string error)
        {
            error = null;
            if (info.SettingsPath == null)
            {
                error = "This mod's settings path is not known, so nothing was written.";
                return false;
            }

            try
            {
                string note;
                var settings = LoadSettings(info, out note) ?? new JsonObject();

                foreach (var change in changes)
                {
                    var option = change.Key;
                    if (option.Kind == SdkOptionKind.Button)
                    {
                        continue; // buttons never persist
                    }

                    var sectionName = option.IsKeybind == true ? "keybinds" : "options";
                    JsonValue sectionValue;
                    JsonObject section;
                    if (settings.TryGetValue(sectionName, out sectionValue) == true &&
                        (section = sectionValue as JsonObject) != null)
                    {
                    }
                    else
                    {
                        section = new JsonObject();
                        settings.Add(sectionName, section);
                    }

                    var current = section;
                    for (var i = 0; i < option.Path.Count - 1; i++)
                    {
                        JsonValue nextValue;
                        JsonObject next;
                        if (current.TryGetValue(option.Path[i], out nextValue) == true &&
                            (next = nextValue as JsonObject) != null)
                        {
                        }
                        else
                        {
                            next = new JsonObject();
                            current.Add(option.Path[i], next);
                        }

                        current = next;
                    }

                    if (change.Value == null)
                    {
                        // Reset to default: remove the key so the
                        // game's default applies.
                        RemoveMember(current, option.Path[option.Path.Count - 1]);
                    }
                    else
                    {
                        current.Add(option.Path[option.Path.Count - 1], change.Value);
                    }
                }

                if (enabled.HasValue == true)
                {
                    if (enabled.Value == true)
                    {
                        settings.Add("enabled", new JsonBool(true));
                    }
                    else
                    {
                        RemoveMember(settings, "enabled");
                    }
                }

                PruneEmpty(settings);

                var folder = Path.GetDirectoryName(info.SettingsPath);
                Directory.CreateDirectory(folder);
                if (File.Exists(info.SettingsPath) == true)
                {
                    File.Copy(info.SettingsPath, info.SettingsPath + BackupSuffix, true);
                }

                var empty = true;
                foreach (var member in settings.Members)
                {
                    empty = false;
                    break;
                }

                if (empty == true)
                {
                    if (File.Exists(info.SettingsPath) == true)
                    {
                        File.Delete(info.SettingsPath);
                    }
                }
                else
                {
                    File.WriteAllText(info.SettingsPath, JsonWriter.Write(settings) + "\n", new UTF8Encoding(false));
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("SDK Mods settings save failed: " + info.SettingsPath, ex);
                return false;
            }
        }

        // Raw settings save (fallback editing): validates the
        // JSON parses, backs up, writes verbatim.
        public static bool SaveRawSettings(SdkModInfo info, string text, out string error)
        {
            error = null;
            if (info.SettingsPath == null)
            {
                error = "This mod's settings path is not known, so nothing was written.";
                return false;
            }

            try
            {
                if (string.IsNullOrWhiteSpace(text) == false)
                {
                    var parsed = JsonParser.Parse(text);
                    if (parsed is JsonObject == false)
                    {
                        error = "Settings must be a JSON object ({ ... }). Nothing was written.";
                        return false;
                    }
                }

                var folder = Path.GetDirectoryName(info.SettingsPath);
                Directory.CreateDirectory(folder);
                if (File.Exists(info.SettingsPath) == true)
                {
                    File.Copy(info.SettingsPath, info.SettingsPath + BackupSuffix, true);
                }

                if (string.IsNullOrWhiteSpace(text) == true)
                {
                    if (File.Exists(info.SettingsPath) == true)
                    {
                        File.Delete(info.SettingsPath);
                    }
                }
                else
                {
                    File.WriteAllText(info.SettingsPath, text, new UTF8Encoding(false));
                }

                return true;
            }
            catch (Exception ex)
            {
                error = "That is not valid JSON: " + ex.Message;
                return false;
            }
        }

        private static void RemoveMember(JsonObject obj, string name)
        {
            obj.Remove(name);
        }

        // Drops empty option/keybind sections (and empty
        // nested groups) so a fully-default settings file
        // disappears like the game's own writer makes it.
        private static void PruneEmpty(JsonObject obj)
        {
            foreach (var member in new List<KeyValuePair<string, JsonValue>>(obj.Members))
            {
                var child = member.Value as JsonObject;
                if (child == null)
                {
                    continue;
                }

                PruneEmpty(child);
                if (child.IsEmpty == true)
                {
                    obj.Remove(member.Key);
                }
            }
        }
    }
}
