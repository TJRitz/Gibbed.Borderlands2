// Text Mods (added 2026-12-04, TJRitz fork): manage BLCMM-style
// text mods for Borderlands 2 and the Pre-Sequel from inside the
// editor. A text mod is a plain .txt file of console commands
// (mostly `set <object> <property> <value>` lines, grouped under
// `###` category headers) that the game runs with `exec <file>`
// in its console. The editor keeps a per-game library of mod
// files, merges the enabled ones in list order into a single
// TJMods.txt in the game's Binaries folder, and backs up any
// file it replaces. Running the mods still takes the in-game
// console (the Game Patches console card turns it on) and one
// `exec TJMods.txt` at the title screen — the editor never
// touches the game process itself.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Gibbed.Borderlands2.GameInfo;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal sealed class TextModEntry
    {
        // Properties, not fields — the Settings card binds
        // these, and WPF bindings ignore fields.
        public string FileName { get; set; }
        public string FilePath { get; set; }
        public string DisplayName { get; set; }
        public int CommandCount { get; set; }
        public int CategoryCount { get; set; }
        public bool Enabled { get; set; }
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

        // Every .txt in the library folder, in saved order first
        // (enabled state rides along), then any newcomers by name.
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
                foreach (var file in Directory.GetFiles(folder, "*.txt"))
                {
                    var entry = ParseModFile(file);
                    if (entry != null)
                    {
                        byName[entry.FileName] = entry;
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Text Mods library scan failed: " + folder, ex);
            }

            var order = LoadState(game);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in order)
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
            return entries;
        }

        // Enabled file names, in deploy order. The state file is a
        // plain line list (one file name per line) so it stays
        // hand-editable; a missing file means nothing enabled.
        public static void SaveState(GameKind game, IEnumerable<TextModEntry> entries)
        {
            var folder = LibraryFolder(game);
            try
            {
                Directory.CreateDirectory(folder);
                var lines = new List<string>();
                foreach (var entry in entries)
                {
                    if (entry.Enabled == true)
                    {
                        lines.Add(entry.FileName);
                    }
                }

                File.WriteAllLines(Path.Combine(folder, _StateFileName), lines.ToArray());
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Text Mods state save failed", ex);
            }
        }

        private static List<string> LoadState(GameKind game)
        {
            var names = new List<string>();
            try
            {
                var path = Path.Combine(LibraryFolder(game), _StateFileName);
                if (File.Exists(path) == true)
                {
                    foreach (var line in File.ReadAllLines(path))
                    {
                        var name = line.Trim();
                        if (string.IsNullOrEmpty(name) == false)
                        {
                            names.Add(name);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Text Mods state load failed", ex);
            }

            return names;
        }

        // Copies a picked .txt into the library. Name collisions
        // get a numeric suffix — a mod file is never overwritten.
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

        // Reads a mod file's shape: display name (first `###`
        // header, else the file name), `set` command count, and
        // category count. Content stays verbatim for merging.
        public static TextModEntry ParseModFile(string path)
        {
            try
            {
                var entry = new TextModEntry()
                {
                    FileName = Path.GetFileName(path),
                    FilePath = path,
                    DisplayName = Path.GetFileNameWithoutExtension(path),
                };

                foreach (var rawLine in File.ReadLines(path))
                {
                    var line = rawLine.Trim();
                    if (line.StartsWith("###", StringComparison.Ordinal) == true)
                    {
                        entry.CategoryCount++;
                        if (entry.CategoryCount == 1)
                        {
                            var title = line.TrimStart('#').Trim();
                            if (string.IsNullOrEmpty(title) == false)
                            {
                                entry.DisplayName = title;
                            }
                        }
                    }
                    else if (line.StartsWith("set ", StringComparison.OrdinalIgnoreCase) == true ||
                             line.StartsWith("set\t", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        entry.CommandCount++;
                    }
                }

                return entry;
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Text Mods parse failed: " + path, ex);
                return null;
            }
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

        // Merges the enabled mods (in list order — later mods win
        // where two set the same property, exactly like running
        // them one after another) into TJMods.txt beside the game
        // exe. Any existing TJMods.txt is backed up first; the
        // merged file is verified by re-reading it before success
        // is reported.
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
                builder.AppendLine();

                var totalCommands = 0;
                foreach (var entry in enabled)
                {
                    builder.AppendLine("### " + entry.DisplayName + " (" + entry.FileName + ")");
                    var text = File.ReadAllText(entry.FilePath);
                    builder.AppendLine(text.TrimEnd());
                    builder.AppendLine();
                    totalCommands += entry.CommandCount;
                }

                var merged = builder.ToString();
                if (File.Exists(target) == true)
                {
                    File.Copy(target, target + _BackupSuffix, true);
                }

                File.WriteAllText(target, merged, new UTF8Encoding(false));

                // Verify by re-reading: the file on disk must hold
                // every enabled mod's commands.
                var written = File.ReadAllText(target);
                var writtenCommands = 0;
                foreach (var rawLine in written.Split('\n'))
                {
                    var line = rawLine.Trim();
                    if (line.StartsWith("set ", StringComparison.OrdinalIgnoreCase) == true ||
                        line.StartsWith("set\t", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        writtenCommands++;
                    }
                }

                if (writtenCommands != totalCommands)
                {
                    error = "Deploy verification failed: wrote " + writtenCommands +
                            " commands, expected " + totalCommands + ".";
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
    }
}
