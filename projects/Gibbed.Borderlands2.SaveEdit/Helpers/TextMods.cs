// Text Mods (added 2026-12-04, TJRitz fork; category engine
// 2026-12-05): manage BLCMM-style text mods for Borderlands 2
// and the Pre-Sequel from inside the editor.
//
// Category formats (verified against OpenBLCMM source,
// ~/workspace/borderlands-editor/blcmm-category-format.md):
//   - BLCMM native (.blcm XML): <category name="..."> trees,
//     <code profiles="..."> commands, <hotfix> blocks. Enabled
//     state lives on commands (the profiles list); a category's
//     tick is derived from its descendants.
//   - FilterTool legacy: #<Name> ... #</Name> markers around
//     inline commands; #set ... <off> is a disabled command;
//     #<hotfix><key>..</key><value>..</value><on> definitions.
//   - Plain files with ### comment headers (how hand-written
//     mods are usually organized): ### is just a comment in
//     both real formats, so when neither marker style is
//     present the parser falls back to treating ### headers
//     as categories — that is the shape Terry's own mod file
//     uses, and why it used to report "0 categories".
//
// Deploy merges the ticked categories of the ticked mods (in
// list order — later mods win) into TJMods.txt beside the
// game exe, with the same backup + verify discipline as
// before. exec/say lines always deploy, matching BLCMM:
// unticking their category does not disable them, and the
// card says so. Hotfix commands deploy as a Spark
// Keys/Values stanza, the way BLCMM writes them.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Caliburn.Micro;
using Gibbed.Borderlands2.GameInfo;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal enum TextModCommandKind
    {
        Set,
        SetCmp,
        ExecSay,
        Comment,
        Hotfix,
        SparkRaw,
    }

    internal sealed class TextModCommand
    {
        public TextModCommandKind Kind;
        public string Text = "";
        // Enabled in the file itself (FT: not <off>; BLCMM:
        // current profile listed). Category ticks gate on top.
        public bool EnabledInFile = true;
        // Hotfix payload (Kind == Hotfix): for BLCMM blocks the
        // key is synthesized at deploy; FT definitions carry
        // their key/value verbatim.
        public string HotfixName;
        public string HotfixFlavor; // Level, Package, Patch
        public string HotfixKey;
        public string HotfixValue;
        public string CategoryPath = "";
    }

    internal sealed class TextModCategory
    {
        public string Name = "";
        public string Path = ""; // "Parent/Child" (root = "")
        public bool IsMut;
        public bool IsLocked;
        public bool IsRoot;
        public TextModCategory Parent;
        public readonly List<TextModCategory> Children = new List<TextModCategory>();
        public readonly List<TextModCommand> Commands = new List<TextModCommand>();

        public IEnumerable<TextModCategory> SelfAndDescendants()
        {
            yield return this;
            foreach (var child in this.Children)
            {
                foreach (var node in child.SelfAndDescendants())
                {
                    yield return node;
                }
            }
        }

        // Set/set_cmp/hotfix commands in this subtree (the
        // number the category row shows).
        public int CommandCount
        {
            get
            {
                var count = 0;
                foreach (var node in this.SelfAndDescendants())
                {
                    foreach (var command in node.Commands)
                    {
                        if (command.Kind == TextModCommandKind.Set ||
                            command.Kind == TextModCommandKind.SetCmp ||
                            command.Kind == TextModCommandKind.Hotfix)
                        {
                            count++;
                        }
                    }
                }

                return count;
            }
        }
    }

    internal sealed class TextModEntry : PropertyChangedBase
    {
        // Properties, not fields — the Mods card binds these,
        // and WPF bindings ignore fields.
        public string FileName { get; set; }
        public string FilePath { get; set; }
        public string DisplayName { get; set; }
        public int CommandCount { get; set; }
        public int CategoryCount { get; set; }
        public int ExecCount { get; set; }
        public string Format { get; set; }
        public TextModCategory Root { get; set; }
        public readonly HashSet<string> DisabledCategories =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private bool _Enabled;

        public bool Enabled
        {
            get { return this._Enabled; }
            set
            {
                if (this._Enabled != value)
                {
                    this._Enabled = value;
                    this.NotifyOfPropertyChange(nameof(Enabled));
                    this.NotifyOfPropertyChange(nameof(TickedSummary));
                }
            }
        }

        // 1.4.3 (Terry's ask): "Also deploy commands the
        // file switched off." Off (the default) keeps
        // BLCMM's behavior — commands the mod file itself
        // muted (BLCMM profiles, FT <off>) stay off. On
        // deploys them too, still gated by the category
        // ticks. One value per game, persisted in the
        // state file; the view model mirrors it onto every
        // entry of the current game.
        private bool _IncludeFileOffCommands;

        public bool IncludeFileOffCommands
        {
            get { return this._IncludeFileOffCommands; }
            set
            {
                if (this._IncludeFileOffCommands != value)
                {
                    this._IncludeFileOffCommands = value;
                    this.InvalidateCategoryStates();
                    this.NotifyOfPropertyChange(nameof(IncludeFileOffCommands));
                    this.NotifyOfPropertyChange(nameof(TickedSummary));
                }
            }
        }

        // Commands in this category's subtree that count
        // toward deploy under the current file-off toggle
        // (the number the category row shows, so it never
        // contradicts the deploy line).
        public int CategoryCommandCount(TextModCategory category)
        {
            var count = 0;
            foreach (var node in category.SelfAndDescendants())
            {
                foreach (var command in node.Commands)
                {
                    if ((command.Kind == TextModCommandKind.Set ||
                         command.Kind == TextModCommandKind.SetCmp ||
                         command.Kind == TextModCommandKind.Hotfix) &&
                        (command.EnabledInFile == true ||
                         this._IncludeFileOffCommands == true))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        public string CountsText
        {
            get
            {
                var text = this.CommandCount + " commands, " +
                           this.CategoryCount + " categories";
                if (this.ExecCount > 0)
                {
                    text += ", " + this.ExecCount + " exec/say (always on)";
                }

                return text;
            }
        }

        // What will actually deploy from this file right now.
        public string TickedSummary
        {
            get
            {
                if (this.Root == null)
                {
                    return "";
                }

                var total = 0;
                var on = 0;
                foreach (var category in this.Root.SelfAndDescendants())
                {
                    if (category.IsRoot == true)
                    {
                        continue;
                    }

                    total++;
                    if (this.CategoryState(category) != 0)
                    {
                        on++;
                    }
                }

                var commands = 0;
                var fileOff = 0;
                foreach (var command in TextMods.DeployableCommands(this))
                {
                    if (command.Kind == TextModCommandKind.Set ||
                        command.Kind == TextModCommandKind.SetCmp ||
                        command.Kind == TextModCommandKind.Hotfix)
                    {
                        commands++;
                        if (command.EnabledInFile == false)
                        {
                            fileOff++;
                        }
                    }
                }

                var deployText = commands + " commands will deploy";
                if (this._IncludeFileOffCommands == true && fileOff > 0)
                {
                    deployText += " (including " + fileOff + " the file switched off)";
                }

                return total == 0
                    ? deployText
                    : on + " of " + total + " categories on · " + deployText;
            }
        }

        // 0 = off, 1 = partial, 2 = on (derived from the
        // disabled set, BLCMM-style).
        //
        // 1.4.1: states are computed once per tick change in a
        // single bottom-up pass and cached by path. The old
        // per-call subtree walk made every row bind (and every
        // toggle refresh) O(categories x commands) — the lag
        // Terry felt on UCP's 3,055 categories. Semantics are
        // identical: off when the category or an ancestor is
        // disabled; on when nothing in the subtree is disabled;
        // partial when something deploys but part is off.
        private Dictionary<string, int> _CategoryStateCache;

        public int CategoryState(TextModCategory category)
        {
            if (this._CategoryStateCache == null)
            {
                this._CategoryStateCache = new Dictionary<string, int>();
                if (this.Root != null)
                {
                    bool anyDisabled, anyDeployable;
                    this.ComputeCategoryStates(this.Root, false, out anyDisabled, out anyDeployable);
                }
            }

            int state;
            return this._CategoryStateCache.TryGetValue(category.Path ?? string.Empty, out state) == true
                ? state
                : 0;
        }

        private void ComputeCategoryStates(
            TextModCategory node,
            bool ancestorDisabled,
            out bool anyDisabled,
            out bool anyDeployable)
        {
            var disabledHere = ancestorDisabled ||
                this.DisabledCategories.Contains(node.Path);
            anyDisabled = this.DisabledCategories.Contains(node.Path);
            anyDeployable = false;
            if (disabledHere == false)
            {
                foreach (var command in node.Commands)
                {
                    if ((command.EnabledInFile == true ||
                         this._IncludeFileOffCommands == true) &&
                        (command.Kind == TextModCommandKind.Set ||
                         command.Kind == TextModCommandKind.SetCmp ||
                         command.Kind == TextModCommandKind.Hotfix))
                    {
                        anyDeployable = true;
                        break;
                    }
                }
            }

            foreach (var child in node.Children)
            {
                bool childDisabled, childDeployable;
                this.ComputeCategoryStates(child, disabledHere, out childDisabled, out childDeployable);
                anyDisabled = anyDisabled || childDisabled;
                anyDeployable = anyDeployable || childDeployable;
            }

            this._CategoryStateCache[node.Path ?? string.Empty] =
                disabledHere == true ? 0 :
                anyDisabled == false ? 2 :
                anyDeployable == true ? 1 : 0;
        }

        private void InvalidateCategoryStates()
        {
            this._CategoryStateCache = null;
        }

        public bool IsCategoryDisabled(string path)
        {
            // A category is off when it or any ancestor is in
            // the disabled set.
            var current = path;
            while (string.IsNullOrEmpty(current) == false)
            {
                if (this.DisabledCategories.Contains(current) == true)
                {
                    return true;
                }

                var slash = current.LastIndexOf('/');
                current = slash < 0 ? "" : current.Substring(0, slash);
            }

            return false;
        }

        // Tick/untick one category. Turning on clears the
        // category and its descendants from the disabled set;
        // under a MUT (mutually exclusive) parent it also
        // turns the sibling subtrees off, the way BLCMM's GUI
        // enforces one-child-at-a-time.
        public void SetCategoryOn(TextModCategory category, bool on)
        {
            if (on == true)
            {
                foreach (var node in category.SelfAndDescendants())
                {
                    this.DisabledCategories.Remove(node.Path);
                }

                // Ancestors must be on for this to show.
                var parent = category.Parent;
                while (parent != null && parent.IsRoot == false)
                {
                    this.DisabledCategories.Remove(parent.Path);
                    parent = parent.Parent;
                }

                if (category.Parent != null && category.Parent.IsMut == true)
                {
                    foreach (var sibling in category.Parent.Children)
                    {
                        if (sibling != category)
                        {
                            this.DisabledCategories.Add(sibling.Path);
                        }
                    }
                }
            }
            else
            {
                this.DisabledCategories.Add(category.Path);
            }

            this.InvalidateCategoryStates();
            this.NotifyOfPropertyChange(nameof(TickedSummary));
        }
    }

    internal static class TextMods
    {
        public const string DeployedFileName = "TJMods.txt";

        private const string _StateFileName = "textmods-state.json";
        private const string _BackupSuffix = ".tjbak";

        public static string LibraryFolder(GameKind game)
        {
            var name = game == GameKind.PreSequel ? "PreSequel" : "Borderlands2";
            return Path.Combine(AppPaths.AppDataFolder, "TextMods", name);
        }

        // Every .txt/.blcm in the library folder, in saved
        // order first (enabled state + category ticks ride
        // along), then any newcomers by name.
        public static List<TextModEntry> LoadLibrary(GameKind game)
        {
            var folder = LibraryFolder(game);
            var entries = new List<TextModEntry>();
            try
            {
                Directory.CreateDirectory(folder);
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Text Mods library folder failed: " + folder, ex);
                return entries;
            }

            var byName = new Dictionary<string, TextModEntry>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var pattern in new[] { "*.txt", "*.blcm" })
                {
                    foreach (var file in Directory.GetFiles(folder, pattern))
                    {
                        var entry = ParseModFile(file);
                        if (entry != null)
                        {
                            byName[entry.FileName] = entry;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Text Mods library scan failed: " + folder, ex);
            }

            var state = LoadState(game);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in state.EnabledOrder)
            {
                TextModEntry entry;
                if (byName.TryGetValue(name, out entry) == true &&
                    seen.Add(name) == true)
                {
                    entry.Enabled = true;
                    entries.Add(entry);
                }
            }

            var rest = new List<TextModEntry>();
            foreach (var pair in byName)
            {
                if (seen.Contains(pair.Key) == false)
                {
                    rest.Add(pair.Value);
                }
            }

            rest.Sort((a, b) => string.Compare(a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase));
            entries.AddRange(rest);

            foreach (var entry in entries)
            {
                entry.IncludeFileOffCommands = state.IncludeFileOff;
                List<string> off;
                if (state.DisabledByFile.TryGetValue(entry.FileName, out off) == true)
                {
                    foreach (var path in off)
                    {
                        entry.DisabledCategories.Add(path);
                    }
                }
            }

            return entries;
        }

        // The per-game "deploy file-switched-off commands"
        // toggle as saved (false when never saved).
        public static bool LoadIncludeFileOff(GameKind game)
        {
            return LoadState(game).IncludeFileOff;
        }

        // State file: line-based so it stays hand-editable.
        //   <filename>            (enabled, in deploy order)
        //   off <filename>|<category path>
        //   fileoff               (deploy file-muted commands)
        // The pre-category format was bare filenames only, so
        // old state files keep working.
        public static void SaveState(GameKind game, IEnumerable<TextModEntry> entries)
        {
            var folder = LibraryFolder(game);
            try
            {
                Directory.CreateDirectory(folder);
                var lines = new List<string>();
                var list = new List<TextModEntry>(entries);
                foreach (var entry in list)
                {
                    if (entry.IncludeFileOffCommands == true)
                    {
                        lines.Add("fileoff");
                        break;
                    }
                }
                foreach (var entry in list)
                {
                    if (entry.Enabled == true)
                    {
                        lines.Add(entry.FileName);
                    }
                }

                foreach (var entry in list)
                {
                    foreach (var path in entry.DisabledCategories)
                    {
                        lines.Add("off " + entry.FileName + "|" + path);
                    }
                }

                File.WriteAllLines(Path.Combine(folder, _StateFileName), lines.ToArray());
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Text Mods state save failed", ex);
            }
        }

        private sealed class StateData
        {
            public readonly List<string> EnabledOrder = new List<string>();
            public readonly Dictionary<string, List<string>> DisabledByFile =
                new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            public bool IncludeFileOff;
        }

        private static StateData LoadState(GameKind game)
        {
            var state = new StateData();
            try
            {
                var path = Path.Combine(LibraryFolder(game), _StateFileName);
                if (File.Exists(path) == true)
                {
                    foreach (var line in File.ReadAllLines(path))
                    {
                        var trimmed = line.Trim();
                        if (string.IsNullOrEmpty(trimmed) == true)
                        {
                            continue;
                        }

                        if (string.Equals(trimmed, "fileoff", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            state.IncludeFileOff = true;
                        }
                        else if (trimmed.StartsWith("off ", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            var rest = trimmed.Substring(4);
                            var bar = rest.IndexOf('|');
                            if (bar > 0)
                            {
                                var file = rest.Substring(0, bar).Trim();
                                var category = rest.Substring(bar + 1).Trim();
                                List<string> list;
                                if (state.DisabledByFile.TryGetValue(file, out list) == false)
                                {
                                    list = new List<string>();
                                    state.DisabledByFile[file] = list;
                                }

                                list.Add(category);
                            }
                        }
                        else
                        {
                            state.EnabledOrder.Add(trimmed);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Text Mods state load failed", ex);
            }

            return state;
        }

        // Copies a picked mod file into the library. Name
        // collisions get a numeric suffix — a mod file is
        // never overwritten.
        public static string AddModFile(GameKind game, string sourcePath, out string error)
        {
            error = null;
            try
            {
                var folder = LibraryFolder(game);
                Directory.CreateDirectory(folder);
                var name = Path.GetFileName(sourcePath);
                var target = Path.Combine(folder, name);
                var stem = Path.GetFileNameWithoutExtension(name);
                var extension = Path.GetExtension(name);
                var counter = 2;
                while (File.Exists(target) == true)
                {
                    target = Path.Combine(folder, stem + " (" + counter + ")" + extension);
                    counter++;
                }

                File.Copy(sourcePath, target);
                return target;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("Text Mods add failed: " + sourcePath, ex);
                return null;
            }
        }

        // ---------------- Parsing ----------------

        public static TextModEntry ParseModFile(string path)
        {
            try
            {
                var text = ReadModText(path);
                return ParseModText(path, text);
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Text Mods parse failed: " + path, ex);
                return null;
            }
        }

        // Mod files are system-charset on Windows (cp1252 in
        // practice); read bytes and decode leniently so a
        // stray byte never kills the parse.
        private static string ReadModText(string path)
        {
            var bytes = File.ReadAllBytes(path);
            var text = new UTF8Encoding(false, false).GetString(bytes);
            return text.Replace("\0", "").Replace("�", "");
        }

        public static TextModEntry ParseModText(string path, string text)
        {
            var entry = new TextModEntry()
            {
                FileName = Path.GetFileName(path),
                FilePath = path,
                DisplayName = Path.GetFileNameWithoutExtension(path),
            };

            var lines = SplitLines(text);
            var first = "";
            foreach (var line in lines)
            {
                if (line.Trim().Length > 0)
                {
                    first = line.Trim();
                    break;
                }
            }

            // BLCMM native files are XML: an <?xml?> declaration
            // usually precedes <BLCMM>. The .blcm extension is
            // BLCMM's own.
            var looksBlcmm = first.StartsWith("<BLCMM", StringComparison.OrdinalIgnoreCase) == true ||
                first.StartsWith("<category", StringComparison.OrdinalIgnoreCase) == true ||
                first.StartsWith("<code", StringComparison.OrdinalIgnoreCase) == true ||
                (first.StartsWith("<?xml", StringComparison.OrdinalIgnoreCase) == true &&
                 text.IndexOf("<BLCMM", StringComparison.OrdinalIgnoreCase) >= 0) ||
                string.Equals(Path.GetExtension(path), ".blcm", StringComparison.OrdinalIgnoreCase) == true;

            TextModCategory root;
            if (looksBlcmm == true)
            {
                entry.Format = "BLCMM";
                root = ParseBlcmm(lines, entry);
            }
            else
            {
                root = ParseFilterTool(lines, entry);
            }

            entry.Root = root;
            AssignPaths(root, "");

            var commands = 0;
            var categories = 0;
            var execs = 0;
            foreach (var node in root.SelfAndDescendants())
            {
                if (node.IsRoot == false)
                {
                    categories++;
                }

                foreach (var command in node.Commands)
                {
                    if (command.Kind == TextModCommandKind.Set ||
                        command.Kind == TextModCommandKind.SetCmp ||
                        command.Kind == TextModCommandKind.Hotfix)
                    {
                        commands++;
                    }
                    else if (command.Kind == TextModCommandKind.ExecSay)
                    {
                        execs++;
                    }
                }
            }

            entry.CommandCount = commands;
            entry.CategoryCount = categories;
            entry.ExecCount = execs;
            return entry;
        }

        private static string[] SplitLines(string text)
        {
            return text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        }

        private static void AssignPaths(TextModCategory node, string parentPath)
        {
            node.Path = node.IsRoot == true
                ? ""
                : (parentPath.Length == 0 ? node.Name : parentPath + "/" + node.Name);
            foreach (var command in node.Commands)
            {
                command.CategoryPath = node.Path;
            }

            foreach (var child in node.Children)
            {
                child.Parent = node;
                AssignPaths(child, node.Path);
            }
        }

        private static bool IsValidSetCommand(string line, out bool isSetCmp)
        {
            isSetCmp = false;
            var trimmed = line.Trim();
            var tokens = SplitTokens(trimmed);
            if (tokens.Count == 0)
            {
                return false;
            }

            if (string.Equals(tokens[0], "set", StringComparison.OrdinalIgnoreCase) == true)
            {
                return tokens.Count >= 4;
            }

            if (string.Equals(tokens[0], "set_cmp", StringComparison.OrdinalIgnoreCase) == true)
            {
                isSetCmp = true;
                return tokens.Count >= 5;
            }

            return false;
        }

        private static List<string> SplitTokens(string line)
        {
            var tokens = new List<string>();
            var current = new StringBuilder();
            var inQuotes = false;
            foreach (var c in line)
            {
                if (c == '"')
                {
                    inQuotes = inQuotes == false;
                    current.Append(c);
                }
                else if ((c == ' ' || c == '\t') && inQuotes == false)
                {
                    if (current.Length > 0)
                    {
                        tokens.Add(current.ToString());
                        current.Length = 0;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }

            if (current.Length > 0)
            {
                tokens.Add(current.ToString());
            }

            return tokens;
        }

        private static bool IsExecSay(string line)
        {
            var trimmed = line.TrimStart('#', ' ', '\t');
            return trimmed.StartsWith("exec ", StringComparison.OrdinalIgnoreCase) == true ||
                   trimmed.StartsWith("exec\t", StringComparison.OrdinalIgnoreCase) == true ||
                   trimmed.StartsWith("say ", StringComparison.OrdinalIgnoreCase) == true ||
                   trimmed.StartsWith("say\t", StringComparison.OrdinalIgnoreCase) == true;
        }

        private static bool IsSparkRaw(string line)
        {
            return line.Trim().StartsWith(
                "set Transient.SparkServiceConfiguration",
                StringComparison.OrdinalIgnoreCase) == true;
        }

        // ---- FilterTool / plain / ### fallback ----

        private static readonly string[] _ForbiddenCategoryNames = new[]
        {
            "code", "key", "value", "profile = ", "on", "off",
            "hotfix", "MUT", "inProfile", "comment",
        };

        private static TextModCategory ParseFilterTool(string[] lines, TextModEntry entry)
        {
            var root = new TextModCategory { Name = entry.DisplayName, IsRoot = true };
            var stack = new List<TextModCategory> { root };
            var sawMarkers = false;
            var sawHeaders = false;

            // First pass decides the dialect: real #<Name>
            // markers win; ### headers are the fallback.
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                string ignored;
                bool ignoredMut;
                if (TryParseCategoryOpen(line, out ignored, out ignoredMut) == true)
                {
                    sawMarkers = true;
                    break;
                }

                if (IsHeaderLine(line) == true)
                {
                    sawHeaders = true;
                }
            }

            entry.Format = sawMarkers == true ? "FilterTool" : (sawHeaders == true ? "Headers" : "Plain");

            var ftProfile = "default";
            foreach (var raw in lines)
            {
                var trimmed = raw.Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                var profileAt = trimmed.IndexOf("<CurrentProfile =", StringComparison.OrdinalIgnoreCase);
                if (profileAt >= 0)
                {
                    var end = trimmed.IndexOf('>', profileAt);
                    if (end > profileAt)
                    {
                        ftProfile = trimmed.Substring(profileAt + 17, end - profileAt - 17).Trim();
                    }
                }

                break;
            }

            TextModCategory current = root;
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                if (sawMarkers == true)
                {
                    string name;
                    bool isMut;
                    if (TryParseCategoryOpen(line, out name, out isMut) == true)
                    {
                        var category = new TextModCategory { Name = name, IsMut = isMut };
                        current.Children.Add(category);
                        stack.Add(category);
                        current = category;
                        continue;
                    }

                    if (TryParseCategoryClose(line, current) == true)
                    {
                        stack.RemoveAt(stack.Count - 1);
                        current = stack[stack.Count - 1];
                        continue;
                    }

                    if (line.Contains("<hotfix>") == true)
                    {
                        var hotfix = ParseFtHotfix(line);
                        if (hotfix != null)
                        {
                            current.Commands.Add(hotfix);
                            continue;
                        }
                    }
                }
                else if (sawHeaders == true && IsHeaderLine(line) == true)
                {
                    var name = HeaderName(line);
                    if (name.Length > 0)
                    {
                        var category = new TextModCategory { Name = name };
                        root.Children.Add(category);
                        current = category;
                        if (root.Children.Count == 1)
                        {
                            entry.DisplayName = name;
                        }

                        continue;
                    }
                }

                current.Commands.Add(ParseFtLine(line, ftProfile));
            }

            return root;
        }

        private static bool IsHeaderLine(string line)
        {
            // ### Title (3+ hashes). The deploy header this
            // editor writes ("### TJMods.txt — ...") never
            // lands in a library file, so no special-casing.
            if (line.StartsWith("###", StringComparison.Ordinal) == false)
            {
                return false;
            }

            return HeaderName(line).Length > 0;
        }

        private static string HeaderName(string line)
        {
            var name = line.TrimStart('#').Trim().TrimEnd('#').Trim();
            return name;
        }

        private static bool TryParseCategoryOpen(string line, out string name, out bool isMut)
        {
            name = null;
            isMut = false;
            if (line.StartsWith("#<", StringComparison.Ordinal) == false)
            {
                return false;
            }

            var open = line.IndexOf('<');
            var close = line.IndexOf('>');
            if (open < 0 || close <= open)
            {
                return false;
            }

            var candidate = line.Substring(open + 1, close - open - 1).Trim();
            if (candidate.Length < 1 ||
                candidate.StartsWith("/", StringComparison.Ordinal) == true ||
                candidate.EndsWith("/", StringComparison.Ordinal) == true)
            {
                return false;
            }

            foreach (var forbidden in _ForbiddenCategoryNames)
            {
                if (string.Equals(candidate, forbidden, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return false;
                }
            }

            if (candidate.StartsWith("profile =", StringComparison.OrdinalIgnoreCase) == true ||
                candidate.StartsWith("CurrentProfile =", StringComparison.OrdinalIgnoreCase) == true)
            {
                return false;
            }

            name = candidate;
            isMut = line.Contains("<MUT>");
            return true;
        }

        private static bool TryParseCategoryClose(string line, TextModCategory current)
        {
            if (line.StartsWith("#</", StringComparison.Ordinal) == false ||
                line.Contains("<hotfix>") == true ||
                current.IsRoot == true)
            {
                return false;
            }

            var start = line.IndexOf("</", StringComparison.Ordinal);
            var end = line.IndexOf('>', start);
            if (start < 0 || end <= start)
            {
                return false;
            }

            var name = line.Substring(start + 2, end - start - 2).Trim();
            return string.Equals(name, current.Name, StringComparison.Ordinal) == true;
        }

        private static TextModCommand ParseFtHotfix(string line)
        {
            var key = ExtractTagText(line, "key");
            var value = ExtractTagText(line, "value");
            if (key == null || value == null)
            {
                return null;
            }

            return new TextModCommand
            {
                Kind = TextModCommandKind.Hotfix,
                Text = line,
                EnabledInFile = line.Contains("<off>") == false,
                HotfixKey = UnescapeBlcmm(key),
                HotfixValue = UnescapeBlcmm(value),
            };
        }

        private static string ExtractTagText(string line, string tag)
        {
            var open = "<" + tag + ">";
            var close = "</" + tag + ">";
            var start = line.IndexOf(open, StringComparison.OrdinalIgnoreCase);
            if (start < 0)
            {
                return null;
            }

            start += open.Length;
            var end = line.IndexOf(close, start, StringComparison.OrdinalIgnoreCase);
            if (end < 0)
            {
                return null;
            }

            return line.Substring(start, end - start);
        }

        private static TextModCommand ParseFtLine(string line, string ftProfile)
        {
            // Profile-aware FT files wrap commands in <code>
            // with <inProfile = X> markers for enabled state.
            var codeText = ExtractTagText(line, "code");
            if (codeText != null)
            {
                var enabled = true;
                var inProfileAt = line.IndexOf("<inProfile =", StringComparison.OrdinalIgnoreCase);
                if (inProfileAt >= 0)
                {
                    var end = line.IndexOf('>', inProfileAt);
                    var profileName = end > inProfileAt
                        ? line.Substring(inProfileAt + 12, end - inProfileAt - 12).Trim()
                        : "";
                    enabled = string.Equals(profileName, ftProfile, StringComparison.OrdinalIgnoreCase) == true;
                }

                bool codeCmp;
                var inner = codeText.Trim();
                if (IsValidSetCommand(inner, out codeCmp) == true)
                {
                    return new TextModCommand
                    {
                        Kind = codeCmp == true ? TextModCommandKind.SetCmp : TextModCommandKind.Set,
                        Text = inner,
                        EnabledInFile = enabled,
                    };
                }

                return new TextModCommand { Kind = TextModCommandKind.Comment, Text = inner, EnabledInFile = enabled };
            }

            if (IsSparkRaw(line) == true)
            {
                return new TextModCommand { Kind = TextModCommandKind.SparkRaw, Text = line };
            }

            bool isSetCmp;
            if (IsValidSetCommand(line, out isSetCmp) == true)
            {
                return new TextModCommand
                {
                    Kind = isSetCmp == true ? TextModCommandKind.SetCmp : TextModCommandKind.Set,
                    Text = line,
                };
            }

            if (line.StartsWith("#", StringComparison.Ordinal) == true &&
                line.Contains("<off>") == true)
            {
                var commandText = line.Substring(1, line.IndexOf("<off>", StringComparison.Ordinal) - 1).Trim();
                bool offCmp;
                if (IsValidSetCommand(commandText, out offCmp) == true)
                {
                    return new TextModCommand
                    {
                        Kind = offCmp == true ? TextModCommandKind.SetCmp : TextModCommandKind.Set,
                        Text = commandText,
                        EnabledInFile = false,
                    };
                }
            }

            if (IsExecSay(line) == true)
            {
                return new TextModCommand
                {
                    Kind = TextModCommandKind.ExecSay,
                    Text = line.TrimStart('#', ' ', '\t'),
                };
            }

            return new TextModCommand { Kind = TextModCommandKind.Comment, Text = line };
        }

        // ---- BLCMM native ----

        private sealed class TagToken
        {
            public bool IsTag;
            public string Name = "";
            public bool IsClose;
            public bool IsSelfClose;
            public string Text = "";
            public readonly Dictionary<string, string> Attrs =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> AttrPresent =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        private static TextModCategory ParseBlcmm(string[] lines, TextModEntry entry)
        {
            var root = new TextModCategory { Name = entry.DisplayName, IsRoot = true };
            var stack = new List<TextModCategory> { root };
            var currentProfile = "default";
            var profiles = new List<string>();
            var inHead = false;
            var inBody = false;
            string hotfixName = null;
            string hotfixFlavor = null;
            var sawRootCategory = false;

            foreach (var rawLine in lines)
            {
                var line = rawLine;
                var tokens = TokenizeBlcmmLine(line);
                foreach (var token in tokens)
                {
                    if (token.IsTag == false)
                    {
                        continue;
                    }

                    var name = token.Name.ToLowerInvariant();
                    if (name == "head")
                    {
                        inHead = token.IsClose == false;
                        continue;
                    }

                    if (name == "body")
                    {
                        inBody = token.IsClose == false;
                        continue;
                    }

                    if (name == "blcmm" && token.IsClose == true)
                    {
                        // Functional tail (#Commands: etc.) is
                        // generated output, not input.
                        return root;
                    }

                    if (inHead == true && name == "profile")
                    {
                        string profileName;
                        if (token.Attrs.TryGetValue("name", out profileName) == true)
                        {
                            profiles.Add(profileName);
                            if (token.AttrPresent.Contains("current") == true)
                            {
                                currentProfile = profileName;
                            }
                        }

                        continue;
                    }

                    if (inBody == false && sawRootCategory == false && name != "category" && name != "code" && name != "comment" && name != "hotfix")
                    {
                        continue;
                    }

                    var current = stack[stack.Count - 1];
                    if (name == "category")
                    {
                        if (token.IsClose == true)
                        {
                            if (stack.Count > 1)
                            {
                                stack.RemoveAt(stack.Count - 1);
                            }
                        }
                        else
                        {
                            string categoryName;
                            token.Attrs.TryGetValue("name", out categoryName);
                            var category = new TextModCategory
                            {
                                Name = UnescapeBlcmm(categoryName ?? "Category"),
                                IsMut = token.AttrPresent.Contains("MUT"),
                                IsLocked = token.AttrPresent.Contains("locked"),
                            };
                            current.Children.Add(category);
                            stack.Add(category);
                            if (sawRootCategory == false)
                            {
                                sawRootCategory = true;
                                entry.DisplayName = category.Name;
                            }
                        }

                        continue;
                    }

                    if (name == "hotfix")
                    {
                        if (token.IsClose == true)
                        {
                            hotfixName = null;
                            hotfixFlavor = null;
                        }
                        else
                        {
                            token.Attrs.TryGetValue("name", out hotfixName);
                            hotfixFlavor = token.AttrPresent.Contains("level") == true
                                ? "Level"
                                : (token.AttrPresent.Contains("package") == true ? "Package" : "Patch");
                        }

                        continue;
                    }

                    if (name == "code" || name == "comment")
                    {
                        if (token.IsClose == true)
                        {
                            continue;
                        }

                        // The text token follows on the same
                        // line (the writer's shape); multi-line
                        // code accumulates in the tokenizer.
                        continue;
                    }
                }

                // Code/comment text rides as the line's text
                // token; pair it with the tag seen on the line.
                HandleBlcmmTextLine(line, stack, currentProfile, hotfixName, hotfixFlavor);
            }

            return root;
        }

        // Simpler, robust BLCMM line handling: the writer puts
        // <code ...>text</code> and <comment>text</comment> on
        // single lines, so extract them directly per line
        // while the tag pass above maintains the category
        // stack. (The tag pass skips code/comment tags.)
        private static void HandleBlcmmTextLine(
            string line,
            List<TextModCategory> stack,
            string currentProfile,
            string hotfixName,
            string hotfixFlavor)
        {
            var current = stack[stack.Count - 1];
            var codeStart = line.IndexOf("<code", StringComparison.OrdinalIgnoreCase);
            if (codeStart >= 0)
            {
                var tagEnd = line.IndexOf('>', codeStart);
                var codeEnd = line.IndexOf("</code>", StringComparison.OrdinalIgnoreCase);
                if (tagEnd >= 0 && codeEnd > tagEnd)
                {
                    var tagText = line.Substring(codeStart, tagEnd - codeStart);
                    var text = line.Substring(tagEnd + 1, codeEnd - tagEnd - 1).Trim();
                    var enabled = BlcmmCodeEnabled(tagText, currentProfile);
                    if (hotfixName != null)
                    {
                        current.Commands.Add(MakeHotfixCommand(text, hotfixName, hotfixFlavor, enabled));
                        return;
                    }

                    bool isSetCmp;
                    if (IsValidSetCommand(text, out isSetCmp) == true)
                    {
                        current.Commands.Add(new TextModCommand
                        {
                            Kind = isSetCmp == true ? TextModCommandKind.SetCmp : TextModCommandKind.Set,
                            Text = text,
                            EnabledInFile = enabled,
                        });
                    }
                    else if (IsExecSay(text) == true)
                    {
                        current.Commands.Add(new TextModCommand
                        {
                            Kind = TextModCommandKind.ExecSay,
                            Text = text,
                            EnabledInFile = enabled,
                        });
                    }
                    else
                    {
                        current.Commands.Add(new TextModCommand
                        {
                            Kind = TextModCommandKind.Comment,
                            Text = text,
                            EnabledInFile = enabled,
                        });
                    }

                    return;
                }
            }

            var commentStart = line.IndexOf("<comment>", StringComparison.OrdinalIgnoreCase);
            if (commentStart >= 0)
            {
                var commentEnd = line.IndexOf("</comment>", StringComparison.OrdinalIgnoreCase);
                if (commentEnd > commentStart)
                {
                    var text = line.Substring(commentStart + 9, commentEnd - commentStart - 9).Trim();
                    current.Commands.Add(new TextModCommand
                    {
                        Kind = IsExecSay(text) == true ? TextModCommandKind.ExecSay : TextModCommandKind.Comment,
                        Text = text,
                    });
                }
            }
        }

        private static TextModCommand MakeHotfixCommand(string text, string name, string flavor, bool enabled)
        {
            // Convert set/set_cmp to the Spark key/value form
            // at deploy; store the raw text + flavor here.
            return new TextModCommand
            {
                Kind = TextModCommandKind.Hotfix,
                Text = text,
                EnabledInFile = enabled,
                HotfixName = name,
                HotfixFlavor = flavor ?? "Patch",
            };
        }

        private static bool BlcmmCodeEnabled(string tagText, string currentProfile)
        {
            var profilesAt = tagText.IndexOf("profiles=\"", StringComparison.OrdinalIgnoreCase);
            if (profilesAt >= 0)
            {
                var start = profilesAt + 10;
                var end = tagText.IndexOf('"', start);
                if (end >= start)
                {
                    // A present profiles attribute decides by
                    // membership; an empty list means the code
                    // is in no profile (disabled).
                    var list = tagText.Substring(start, end - start);
                    foreach (var part in list.Split(','))
                    {
                        if (string.Equals(part, currentProfile, StringComparison.Ordinal) == true)
                        {
                            return true;
                        }
                    }

                    return false;
                }
            }

            // Legacy form: a present `selected` attribute means
            // NOT selected (inverted legacy semantics).
            return tagText.IndexOf("selected", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static List<TagToken> TokenizeBlcmmLine(string line)
        {
            var tokens = new List<TagToken>();
            var i = 0;
            while (i < line.Length)
            {
                var lt = line.IndexOf('<', i);
                if (lt < 0)
                {
                    break;
                }

                // Tag name: optional '/', then letters.
                var j = lt + 1;
                var isClose = false;
                if (j < line.Length && line[j] == '/')
                {
                    isClose = true;
                    j++;
                }

                var nameStart = j;
                while (j < line.Length && char.IsLetter(line[j]) == true)
                {
                    j++;
                }

                if (j == nameStart)
                {
                    i = lt + 1;
                    continue;
                }

                var token = new TagToken
                {
                    IsTag = true,
                    IsClose = isClose,
                    Name = line.Substring(nameStart, j - nameStart),
                };

                // Attributes until '>' (quote-aware).
                var inQuotes = false;
                var k = j;
                var tagEnd = -1;
                while (k < line.Length)
                {
                    var c = line[k];
                    if (c == '"' && (k == 0 || line[k - 1] != '\\'))
                    {
                        inQuotes = inQuotes == false;
                    }
                    else if (c == '>' && inQuotes == false)
                    {
                        tagEnd = k;
                        break;
                    }

                    k++;
                }

                if (tagEnd < 0)
                {
                    break;
                }

                var attrText = line.Substring(j, tagEnd - j);
                token.IsSelfClose = attrText.TrimEnd().EndsWith("/", StringComparison.Ordinal);
                ParseAttrs(attrText, token);
                tokens.Add(token);
                i = tagEnd + 1;
            }

            return tokens;
        }

        private static void ParseAttrs(string attrText, TagToken token)
        {
            var i = 0;
            while (i < attrText.Length)
            {
                while (i < attrText.Length && (char.IsWhiteSpace(attrText[i]) == true || attrText[i] == '/'))
                {
                    i++;
                }

                if (i >= attrText.Length)
                {
                    break;
                }

                var start = i;
                while (i < attrText.Length &&
                       (char.IsLetterOrDigit(attrText[i]) == true || attrText[i] == '_' || attrText[i] == '-'))
                {
                    i++;
                }

                if (i == start)
                {
                    i++;
                    continue;
                }

                var attrName = attrText.Substring(start, i - start);
                token.AttrPresent.Add(attrName);
                while (i < attrText.Length && char.IsWhiteSpace(attrText[i]) == true)
                {
                    i++;
                }

                if (i < attrText.Length && attrText[i] == '=')
                {
                    i++;
                    while (i < attrText.Length && char.IsWhiteSpace(attrText[i]) == true)
                    {
                        i++;
                    }

                    if (i < attrText.Length && attrText[i] == '"')
                    {
                        i++;
                        var value = new StringBuilder();
                        while (i < attrText.Length)
                        {
                            if (attrText[i] == '\\' && i + 1 < attrText.Length && attrText[i + 1] == '"')
                            {
                                value.Append("\\\"");
                                i += 2;
                                continue;
                            }

                            if (attrText[i] == '"')
                            {
                                i++;
                                break;
                            }

                            value.Append(attrText[i]);
                            i++;
                        }

                        token.Attrs[attrName] = value.ToString();
                    }
                }
            }
        }

        private static string UnescapeBlcmm(string value)
        {
            if (value == null)
            {
                return null;
            }

            var unquoted = value.Trim();
            if (unquoted.Length >= 2 && unquoted.StartsWith("\"", StringComparison.Ordinal) == true &&
                unquoted.EndsWith("\"", StringComparison.Ordinal) == true)
            {
                unquoted = unquoted.Substring(1, unquoted.Length - 2);
            }

            return unquoted.Replace("\\\"", "\"").Replace("\\\\", "\\");
        }

        // ---------------- Deploy ----------------

        public static IEnumerable<TextModCommand> DeployableCommands(TextModEntry entry)
        {
            var result = new List<TextModCommand>();
            if (entry.Root == null)
            {
                return result;
            }

            foreach (var node in entry.Root.SelfAndDescendants())
            {
                var categoryOn = entry.IsCategoryDisabled(node.Path) == false;
                foreach (var command in node.Commands)
                {
                    if (command.Kind == TextModCommandKind.ExecSay ||
                        command.Kind == TextModCommandKind.SparkRaw)
                    {
                        // BLCMM always emits these, tick or no tick.
                        result.Add(command);
                    }
                    else if (categoryOn == true &&
                             (command.EnabledInFile == true ||
                              entry.IncludeFileOffCommands == true))
                    {
                        // Category ticks still gate; the file-off
                        // toggle only lifts the file's own mute.
                        result.Add(command);
                    }
                }
            }

            return result;
        }

        public static string DeployedPath(string exePath)
        {
            if (string.IsNullOrEmpty(exePath) == true)
            {
                return null;
            }

            var folder = Path.GetDirectoryName(exePath);
            return string.IsNullOrEmpty(folder) == true
                ? null
                : Path.Combine(folder, DeployedFileName);
        }

        public static bool IsDeployed(string exePath)
        {
            var path = DeployedPath(exePath);
            return path != null && File.Exists(path) == true;
        }

        // Merges the ticked categories of the ticked mods (in
        // list order — later mods win where two set the same
        // property) into TJMods.txt beside the game exe. Any
        // existing TJMods.txt is backed up first; the merged
        // file is verified by re-reading it before success is
        // reported.
        public static string Deploy(GameKind game, string exePath, IEnumerable<TextModEntry> entries, out string error)
        {
            error = null;
            var target = DeployedPath(exePath);
            if (target == null)
            {
                error = "Point the Game Patches card at the game exe first — TJMods.txt lands beside it.";
                return null;
            }

            var enabled = new List<TextModEntry>();
            foreach (var entry in entries)
            {
                if (entry.Enabled == true)
                {
                    enabled.Add(entry);
                }
            }

            if (enabled.Count == 0)
            {
                error = "No mods are ticked — tick at least one, then deploy.";
                return null;
            }

            try
            {
                var builder = new StringBuilder();
                builder.AppendLine("### TJMods.txt — merged by TJ Ritz's Borderlands Save Editor");
                builder.AppendLine("### " + enabled.Count + " mod(s), in order. Run with: exec " + DeployedFileName);
                foreach (var entry in enabled)
                {
                    if (entry.IncludeFileOffCommands == true)
                    {
                        builder.AppendLine("### Includes commands the mod files switched off (editor toggle on).");
                        break;
                    }
                }

                builder.AppendLine();

                var expectedSetLines = 0;
                foreach (var entry in enabled)
                {
                    builder.AppendLine("### " + entry.DisplayName + " (" + entry.FileName + ")");
                    var hotfixes = new List<TextModCommand>();
                    foreach (var command in DeployableCommands(entry))
                    {
                        if (command.Kind == TextModCommandKind.Hotfix)
                        {
                            hotfixes.Add(command);
                            continue;
                        }

                        builder.AppendLine(command.Text);
                        bool emittedCmp;
                        if (IsSparkRaw(command.Text) == true ||
                            IsValidSetCommand(command.Text, out emittedCmp) == true)
                        {
                            expectedSetLines++;
                        }
                    }

                    if (hotfixes.Count > 0)
                    {
                        builder.AppendLine("#Hotfixes:");
                        builder.AppendLine(BuildSparkStanza(hotfixes));
                        expectedSetLines += 2; // Keys + Values
                    }

                    builder.AppendLine();
                }

                var merged = builder.ToString();
                if (File.Exists(target) == true)
                {
                    File.Copy(target, target + _BackupSuffix, true);
                }

                File.WriteAllText(target, merged, new UTF8Encoding(false));

                // Verify by re-reading: the file on disk must
                // hold every deployed command (hotfixes ride
                // in the two Spark stanza lines).
                var written = File.ReadAllText(target);
                var writtenCommands = 0;
                foreach (var rawLine in written.Split('\n'))
                {
                    var line = rawLine.Trim();
                    bool isSetCmp;
                    if (IsSparkRaw(line) == true)
                    {
                        writtenCommands++;
                    }
                    else if (IsValidSetCommand(line, out isSetCmp) == true)
                    {
                        writtenCommands++;
                    }
                }

                if (writtenCommands != expectedSetLines)
                {
                    error = "Deploy verification failed: wrote " + writtenCommands +
                            " command lines, expected " + expectedSetLines + ".";
                    return null;
                }

                return target;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("Text Mods deploy failed: " + target, ex);
                return null;
            }
        }

        // BLCMM's functional hotfix output: one Keys/Values
        // pair. Keys: SparkLevelPatchEntry-<name><n> for level
        // hotfixes, SparkOnDemandPatchEntry- for package,
        // SparkPatchEntry- for patch. Values:
        // ",<object>,<field>,<old>,<new>" (old empty for set).
        private static string BuildSparkStanza(List<TextModCommand> hotfixes)
        {
            var keys = new List<string>();
            var values = new List<string>();
            var counters = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var hotfix in hotfixes)
            {
                if (hotfix.HotfixKey != null)
                {
                    keys.Add(hotfix.HotfixKey);
                    values.Add(hotfix.HotfixValue ?? "");
                    continue;
                }

                var prefix = hotfix.HotfixFlavor == "Level"
                    ? "SparkLevelPatchEntry-"
                    : (hotfix.HotfixFlavor == "Package" ? "SparkOnDemandPatchEntry-" : "SparkPatchEntry-");
                var name = hotfix.HotfixName ?? "Hotfix";
                int n;
                counters.TryGetValue(name, out n);
                n++;
                counters[name] = n;
                keys.Add(prefix + name + n);

                var tokens = SplitTokens(hotfix.Text);
                var value = "";
                if (tokens.Count >= 5 &&
                    string.Equals(tokens[0], "set_cmp", StringComparison.OrdinalIgnoreCase) == true)
                {
                    value = "," + tokens[1] + "," + tokens[2] + "," + tokens[3] + "," +
                            string.Join(" ", tokens.GetRange(4, tokens.Count - 4).ToArray());
                }
                else if (tokens.Count >= 4)
                {
                    value = "," + tokens[1] + "," + tokens[2] + ",," +
                            string.Join(" ", tokens.GetRange(3, tokens.Count - 3).ToArray());
                }

                values.Add(value);
            }

            var builder = new StringBuilder();
            builder.Append("set Transient.SparkServiceConfiguration_6 Keys (");
            for (var i = 0; i < keys.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(",");
                }

                builder.Append("\"").Append(EscapeSpark(keys[i])).Append("\"");
            }

            builder.AppendLine(")");
            builder.Append("set Transient.SparkServiceConfiguration_6 Values (");
            for (var i = 0; i < values.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(",");
                }

                builder.Append("\"").Append(EscapeSpark(values[i])).Append("\"");
            }

            builder.Append(")");
            return builder.ToString();
        }

        private static string EscapeSpark(string value)
        {
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        // Removes TJMods.txt and restores the backup taken at
        // deploy time, if one exists.
        public static bool RemoveDeployed(string exePath, out string error)
        {
            error = null;
            var target = DeployedPath(exePath);
            if (target == null || File.Exists(target) == false)
            {
                error = "No deployed TJMods.txt to remove.";
                return false;
            }

            try
            {
                File.Delete(target);
                var backup = target + _BackupSuffix;
                if (File.Exists(backup) == true)
                {
                    File.Move(backup, target);
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("Text Mods remove failed: " + target, ex);
                return false;
            }
        }

        // Built-in editor support: save with an auto-backup
        // (<file>.tjbak) taken first, then re-parse so the
        // card shows the new shape immediately.
        public static TextModEntry SaveEditedMod(TextModEntry entry, string newText, out string error)
        {
            error = null;
            try
            {
                if (File.Exists(entry.FilePath) == true)
                {
                    File.Copy(entry.FilePath, entry.FilePath + _BackupSuffix, true);
                }

                File.WriteAllText(entry.FilePath, newText, new UTF8Encoding(false));
                var reparsed = ParseModFile(entry.FilePath);
                if (reparsed == null)
                {
                    error = "Saved, but the file could not be re-read — check it and try again.";
                    return entry;
                }

                reparsed.Enabled = entry.Enabled;
                foreach (var path in entry.DisabledCategories)
                {
                    reparsed.DisabledCategories.Add(path);
                }

                return reparsed;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("Text Mods editor save failed: " + entry.FilePath, ex);
                return null;
            }
        }

        public static bool HasEditorBackup(TextModEntry entry)
        {
            return entry != null && File.Exists(entry.FilePath + _BackupSuffix) == true;
        }

        public static TextModEntry RevertEditedMod(TextModEntry entry, out string error)
        {
            error = null;
            try
            {
                var backup = entry.FilePath + _BackupSuffix;
                if (File.Exists(backup) == false)
                {
                    error = "No editor backup to revert to.";
                    return null;
                }

                File.Copy(backup, entry.FilePath, true);
                var reparsed = ParseModFile(entry.FilePath);
                if (reparsed != null)
                {
                    reparsed.Enabled = entry.Enabled;
                    foreach (var path in entry.DisabledCategories)
                    {
                        reparsed.DisabledCategories.Add(path);
                    }
                }

                return reparsed;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("Text Mods editor revert failed: " + entry.FilePath, ex);
                return null;
            }
        }
    }
}
