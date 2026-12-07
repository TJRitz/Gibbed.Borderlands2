// Borderlands 1 Text Mods (added 2026-12-05, TJRitz fork):
// BL1 text mods are console exec files — plain text files of
// `set` commands the game runs with `exec patch.txt`. BL1
// has no hotfixes and no BLCMM categories (that machinery is
// BL2/TPS-only), so a BL1 mod is simply its set/exec/say
// lines. The community model (BCMM) merges every enabled
// mod into ONE exec file named patch.txt in the game's
// Binaries folder; where two mods set the same property,
// the later line wins, so list order is deploy order.
//
// Deploy follows the editor's standing discipline: refuse
// while the game runs, back up a foreign patch.txt before
// replacing it (an editor-merged one keeps the original
// backup), write, re-read and verify the command count.
// Lines that are not set/set_cmp/exec/say/comment/blank are
// counted as warnings and left out of the merged file —
// BL1's console only does useful work with set commands,
// and anything else is noise at best. Warnings never block
// a deploy; the card reports them.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Caliburn.Micro;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal enum Bl1TextLineKind
    {
        Blank,
        Comment,
        Set,
        ExecSay,
        Warning,
    }

    internal sealed class Bl1TextModEntry : PropertyChangedBase
    {
        // Properties, not fields — the Mods card binds these,
        // and WPF bindings ignore fields.
        public string FileName { get; set; }
        public string FilePath { get; set; }
        public string DisplayName { get; set; }
        public int SetCount { get; set; }
        public int ExecSayCount { get; set; }
        public int WarningCount { get; set; }
        public string FirstWarning { get; set; }

        // Deployable lines (set/set_cmp/exec/say), trimmed,
        // in file order. Comments, blanks, and warning lines
        // never deploy.
        public readonly List<string> DeployableLines = new List<string>();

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
                }
            }
        }

        public string CountsText
        {
            get
            {
                var text = this.SetCount + " set commands";
                if (this.ExecSayCount > 0)
                {
                    text += ", " + this.ExecSayCount + " exec/say";
                }

                if (this.WarningCount > 0)
                {
                    text += ", " + this.WarningCount +
                        " line(s) the console can't use (left out)";
                }

                return text;
            }
        }
    }

    internal static class Bl1TextMods
    {
        public const string DeployedFileName = GamePatcher.Bl1ExecFileName;

        private const string _StateFileName = "textmods-state.json";
        private const string _BackupSuffix = ".tjbak";
        private const string _MergedMarker =
            "### patch.txt — merged by TJ Ritz's Borderlands Save Editor";

        // One library for both editions: the same set-command
        // mods run on the original and GOTY Enhanced; only
        // the deploy target (each edition's Binaries folder)
        // differs.
        public static string LibraryFolder()
        {
            return Path.Combine(
                AppPaths.AppDataFolder, "TextMods", "Borderlands1");
        }

        // ---- Parsing ----

        internal static Bl1TextLineKind ClassifyLine(string trimmedLine)
        {
            if (string.IsNullOrEmpty(trimmedLine) == true)
            {
                return Bl1TextLineKind.Blank;
            }

            if (trimmedLine.StartsWith("#") == true ||
                trimmedLine.StartsWith("//") == true)
            {
                return Bl1TextLineKind.Comment;
            }

            if (StartsWithCommand(trimmedLine, "set") == true ||
                StartsWithCommand(trimmedLine, "set_cmp") == true)
            {
                return Bl1TextLineKind.Set;
            }

            if (StartsWithCommand(trimmedLine, "exec") == true ||
                StartsWithCommand(trimmedLine, "say") == true)
            {
                return Bl1TextLineKind.ExecSay;
            }

            return Bl1TextLineKind.Warning;
        }

        private static bool StartsWithCommand(string trimmedLine, string command)
        {
            if (trimmedLine.StartsWith(
                    command, StringComparison.OrdinalIgnoreCase) == false)
            {
                return false;
            }

            if (trimmedLine.Length == command.Length)
            {
                return true;
            }

            var next = trimmedLine[command.Length];
            return next == ' ' || next == '\t';
        }

        public static Bl1TextModEntry ParseModFile(string path)
        {
            try
            {
                var bytes = File.ReadAllBytes(path);
                var text = new UTF8Encoding(false, false).GetString(bytes)
                    .Replace("\0", "").Replace("�", "");
                return ParseModText(path, text);
            }
            catch (Exception ex)
            {
                ErrorLog.Log("BL1 Text Mods parse failed: " + path, ex);
                return null;
            }
        }

        internal static Bl1TextModEntry ParseModText(string path, string text)
        {
            var entry = new Bl1TextModEntry()
            {
                FileName = Path.GetFileName(path),
                FilePath = path,
                DisplayName = Path.GetFileNameWithoutExtension(path),
            };

            foreach (var rawLine in SplitLines(text))
            {
                var line = rawLine.Trim();
                switch (ClassifyLine(line))
                {
                    case Bl1TextLineKind.Set:
                        entry.SetCount++;
                        entry.DeployableLines.Add(line);
                        break;
                    case Bl1TextLineKind.ExecSay:
                        entry.ExecSayCount++;
                        entry.DeployableLines.Add(line);
                        break;
                    case Bl1TextLineKind.Warning:
                        entry.WarningCount++;
                        if (entry.FirstWarning == null)
                        {
                            entry.FirstWarning = line;
                        }

                        break;
                }
            }

            return entry;
        }

        private static string[] SplitLines(string text)
        {
            return text.Split(
                new[] { "\r\n", "\n" }, StringSplitOptions.None);
        }

        // ---- Library ----

        // Every .txt in the library folder, in saved order
        // first (enabled mods in deploy order), then any
        // newcomers by name — the BL2 card's model.
        public static List<Bl1TextModEntry> LoadLibrary()
        {
            var folder = LibraryFolder();
            var entries = new List<Bl1TextModEntry>();
            try
            {
                Directory.CreateDirectory(folder);
            }
            catch (Exception ex)
            {
                ErrorLog.Log("BL1 Text Mods library folder failed: " + folder, ex);
                return entries;
            }

            var byName = new Dictionary<string, Bl1TextModEntry>(
                StringComparer.OrdinalIgnoreCase);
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
                ErrorLog.Log("BL1 Text Mods library scan failed: " + folder, ex);
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in LoadEnabledOrder())
            {
                Bl1TextModEntry entry;
                if (byName.TryGetValue(name, out entry) == true &&
                    seen.Add(name) == true)
                {
                    entry.Enabled = true;
                    entries.Add(entry);
                }
            }

            var rest = new List<Bl1TextModEntry>();
            foreach (var pair in byName)
            {
                if (seen.Contains(pair.Key) == false)
                {
                    rest.Add(pair.Value);
                }
            }

            rest.Sort((a, b) => string.Compare(
                a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase));
            entries.AddRange(rest);
            return entries;
        }

        // State file: enabled filenames, one per line, in
        // deploy order (the BL2 card's line format).
        public static void SaveState(IEnumerable<Bl1TextModEntry> entries)
        {
            try
            {
                var folder = LibraryFolder();
                Directory.CreateDirectory(folder);
                var lines = new List<string>();
                foreach (var entry in entries)
                {
                    if (entry.Enabled == true)
                    {
                        lines.Add(entry.FileName);
                    }
                }

                File.WriteAllLines(
                    Path.Combine(folder, _StateFileName), lines.ToArray());
            }
            catch (Exception ex)
            {
                ErrorLog.Log("BL1 Text Mods state save failed", ex);
            }
        }

        private static List<string> LoadEnabledOrder()
        {
            var order = new List<string>();
            try
            {
                var path = Path.Combine(LibraryFolder(), _StateFileName);
                if (File.Exists(path) == true)
                {
                    foreach (var line in File.ReadAllLines(path))
                    {
                        var trimmed = line.Trim();
                        if (string.IsNullOrEmpty(trimmed) == false &&
                            trimmed.StartsWith("off ", StringComparison.OrdinalIgnoreCase) == false)
                        {
                            order.Add(trimmed);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("BL1 Text Mods state load failed", ex);
            }

            return order;
        }

        // Copies a picked mod file into the library. Name
        // collisions get a numeric suffix — a mod file is
        // never overwritten.
        public static string AddModFile(string sourcePath, out string error)
        {
            error = null;
            try
            {
                var folder = LibraryFolder();
                Directory.CreateDirectory(folder);
                var name = Path.GetFileName(sourcePath);
                var target = Path.Combine(folder, name);
                var stem = Path.GetFileNameWithoutExtension(name);
                var extension = Path.GetExtension(name);
                var counter = 2;
                while (File.Exists(target) == true)
                {
                    target = Path.Combine(
                        folder, stem + " (" + counter + ")" + extension);
                    counter++;
                }

                File.Copy(sourcePath, target);
                return target;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("BL1 Text Mods add failed: " + sourcePath, ex);
                return null;
            }
        }

        // ---- Deploy ----

        // patch.txt lands beside the exe: Binaries on the
        // original, Binaries\Win64 on Enhanced — the folder
        // the console's exec command reads from.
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

        // True when the patch.txt beside the exe is one this
        // editor merged (carries the marker header).
        public static bool IsOursDeployed(string exePath)
        {
            var path = DeployedPath(exePath);
            if (path == null || File.Exists(path) == false)
            {
                return false;
            }

            try
            {
                // The marker carries an em dash. Deploy writes
                // UTF-8, but the Game Patches switches write
                // through the INI codec (ISO-8859-1), which
                // cannot hold the dash and stores "?" — a
                // switch-written file then read as foreign
                // forever, and deploy skipped switch
                // carry-over (found by the adoption harness
                // test, Dec 6, 2026). Accept the marker in
                // either byte form, BOM or not.
                var bytes = File.ReadAllBytes(path);
                var utf8 = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
                if (utf8.StartsWith(_MergedMarker, StringComparison.Ordinal) == true)
                {
                    return true;
                }

                var latin1 = Encoding.GetEncoding(28591);
                var latinText = latin1.GetString(bytes);
                var latinMarker = latin1.GetString(latin1.GetBytes(_MergedMarker));
                return latinText.StartsWith(latinMarker, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        public static bool HasForeignPatch(string exePath)
        {
            var path = DeployedPath(exePath);
            return path != null && File.Exists(path) == true &&
                IsOursDeployed(exePath) == false;
        }

        // Header of the section that keeps a foreign
        // patch.txt's own lines after adoption (Terry,
        // Dec 6, 2026: switches refused on a foreign
        // patch.txt with the reason buried at the card
        // bottom; now the switch asks, backs the file up,
        // and adopts it with every line kept).
        internal const string AdoptedLinesHeader =
            "### Your existing lines (kept):";

        // Builds the adopted form of a foreign patch.txt:
        // the merged marker, an adoption note, then the
        // foreign text verbatim under the kept-lines
        // header. Nothing is reordered or dropped, so the
        // game runs exactly what it ran before, plus
        // whatever switch blocks land after it.
        internal static string AdoptForeignText(string foreignText, string stamp)
        {
            var builder = new StringBuilder();
            builder.AppendLine(_MergedMarker);
            builder.AppendLine(
                "### Adopted " + stamp + ": the patch.txt that was already here is kept below, exactly as it was. A backup of it sits beside this file as " +
                DeployedFileName + _BackupSuffix + ".");
            builder.AppendLine(AdoptedLinesHeader);
            builder.Append(foreignText ?? "");
            if (foreignText == null ||
                foreignText.EndsWith("\n", StringComparison.Ordinal) == false)
            {
                builder.AppendLine();
            }

            return builder.ToString();
        }

        // The adopted section of an editor-merged
        // patch.txt (kept-lines header through the end of
        // the foreign text, stopping at the first switch
        // block or mod section), or null when there is
        // none. Deploy carries it over so a text-mod
        // redeploy never drops the lines adoption kept.
        internal static string ExtractAdoptedSection(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return null;
            }

            var lines = SplitLines(text);
            int start = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                if (string.Equals(
                        lines[i].Trim(), AdoptedLinesHeader,
                        StringComparison.Ordinal) == true)
                {
                    start = i;
                    break;
                }
            }

            if (start < 0)
            {
                return null;
            }

            var builder = new StringBuilder();
            for (int i = start; i < lines.Length; i++)
            {
                var trimmed = lines[i].Trim();
                if (i > start &&
                    trimmed.StartsWith("### TJ ", StringComparison.Ordinal) == true)
                {
                    break;
                }

                builder.AppendLine(lines[i]);
            }

            return builder.ToString();
        }

        // Writes the adoption backup (patch.txt.tjbak,
        // the same slot Deploy uses) when none exists
        // yet, verifying the bytes. An existing backup is
        // the older original and is kept untouched.
        internal static bool WriteAdoptionBackup(string exePath, out string error)
        {
            error = null;
            var target = DeployedPath(exePath);
            if (target == null || File.Exists(target) == false)
            {
                error = "there is no patch.txt beside the exe to back up";
                return false;
            }

            var backup = target + _BackupSuffix;
            try
            {
                if (File.Exists(backup) == true)
                {
                    return true;
                }

                File.Copy(target, backup, false);
                if (BytesEqual(
                        File.ReadAllBytes(backup),
                        File.ReadAllBytes(target)) == false)
                {
                    error = "the backup of patch.txt did not verify";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool HasDeployBackup(string exePath)
        {
            var path = DeployedPath(exePath);
            return path != null && File.Exists(path + _BackupSuffix) == true;
        }

        // Builds the merged exec file: marker header, then
        // each enabled mod's deployable lines in list order
        // under a ### header (the comment style BLCMM/BCMM
        // files use and the engine tolerates). Later mods
        // win where two set the same property, because the
        // game runs the lines top to bottom.
        internal static string BuildMergedText(
            IEnumerable<Bl1TextModEntry> enabled, out int expectedLines)
        {
            var list = new List<Bl1TextModEntry>(enabled);
            var builder = new StringBuilder();
            builder.AppendLine(_MergedMarker);
            builder.AppendLine(
                "### " + list.Count + " mod(s), in order. Run with: exec " +
                DeployedFileName);
            builder.AppendLine();

            expectedLines = 0;
            foreach (var entry in list)
            {
                builder.AppendLine(
                    "### " + entry.DisplayName + " (" + entry.FileName + ")");
                foreach (var line in entry.DeployableLines)
                {
                    builder.AppendLine(line);
                    expectedLines++;
                }

                builder.AppendLine();
            }

            return builder.ToString();
        }

        // Puts a carried adopted section right under the
        // merged header (marker + mod-count line + blank),
        // ahead of the mod sections, so the kept lines run
        // first and deployed mods can still override them.
        internal static string InsertAdoptedSection(
            string merged, string adoptedSection)
        {
            var marker = "mod(s), in order.";
            var index = merged.IndexOf(marker, StringComparison.Ordinal);
            if (index < 0)
            {
                return adoptedSection + merged;
            }

            var lineEnd = merged.IndexOf('\n', index);
            if (lineEnd < 0)
            {
                return merged + adoptedSection;
            }

            var insertAt = lineEnd + 1;
            // Skip the blank line after the header.
            if (insertAt < merged.Length && merged[insertAt] == '\r')
            {
                insertAt++;
            }

            if (insertAt < merged.Length && merged[insertAt] == '\n')
            {
                insertAt++;
            }

            return merged.Substring(0, insertAt) +
                adoptedSection +
                Environment.NewLine +
                merged.Substring(insertAt);
        }

        internal static int CountDeployableLines(string text)
        {
            var count = 0;
            foreach (var rawLine in SplitLines(text))
            {
                var kind = ClassifyLine(rawLine.Trim());
                if (kind == Bl1TextLineKind.Set ||
                    kind == Bl1TextLineKind.ExecSay)
                {
                    count++;
                }
            }

            return count;
        }

        public static string Deploy(
            string exePath, IEnumerable<Bl1TextModEntry> entries,
            out string error)
        {
            error = null;
            var target = DeployedPath(exePath);
            if (target == null)
            {
                error = GamePatcher.Bl1EditionName(
                    GamePatcher.Bl1EditionFromExePath(exePath)) +
                    " was not found on this PC — install it (Steam), then deploy.";
                return null;
            }

            if (SdkMods.IsGameRunning(exePath) == true)
            {
                error = "Borderlands 1 is running. Quit the game first, then deploy — nothing was changed.";
                return null;
            }

            var enabled = new List<Bl1TextModEntry>();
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
                int expectedLines;
                var merged = BuildMergedText(enabled, out expectedLines);

                // The Game Patches switches (fall damage,
                // infinite ammo, bottomless ammo pools,
                // calm inventory flourish) live
                // in this same file as marked blocks. A
                // redeploy carries every block over with its
                // current value, so deploying text mods
                // never silently undoes a switch. Lines kept
                // by a foreign-patch.txt adoption carry over
                // the same way, right under the header.
                if (File.Exists(target) == true &&
                    IsOursDeployed(exePath) == true)
                {
                    var currentText = File.ReadAllText(target);
                    var adopted = ExtractAdoptedSection(currentText);
                    if (adopted != null)
                    {
                        merged = InsertAdoptedSection(merged, adopted);
                        expectedLines += CountDeployableLines(adopted);
                    }

                    expectedLines += GamePatcher.CarryBl1PatchSwitches(
                        currentText, ref merged);
                }

                // Back up a foreign patch.txt (someone else's
                // merge) before replacing it. An editor-merged
                // file keeps the original backup untouched.
                if (File.Exists(target) == true &&
                    IsOursDeployed(exePath) == false)
                {
                    File.Copy(target, target + _BackupSuffix, true);
                    if (BytesEqual(
                            File.ReadAllBytes(target + _BackupSuffix),
                            File.ReadAllBytes(target)) == false)
                    {
                        error = "The backup of the existing patch.txt did not verify, so nothing was changed.";
                        return null;
                    }
                }

                File.WriteAllText(target, merged, new UTF8Encoding(false));

                var written = File.ReadAllText(target);
                var writtenLines = CountDeployableLines(written);
                if (writtenLines != expectedLines)
                {
                    error = "Deploy verification failed: wrote " + writtenLines +
                            " command lines, expected " + expectedLines + ".";
                    return null;
                }

                return target;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("BL1 Text Mods deploy failed: " + target, ex);
                return null;
            }
        }

        // Removes the editor-merged patch.txt and puts the
        // backed-up foreign one back, when there is one. A
        // foreign patch.txt is never deleted by Remove.
        public static bool RemoveDeployed(string exePath, out string error)
        {
            error = null;
            var target = DeployedPath(exePath);
            if (target == null || File.Exists(target) == false)
            {
                error = "No patch.txt to remove.";
                return false;
            }

            if (IsOursDeployed(exePath) == false)
            {
                error = "The patch.txt beside the exe was not merged by this editor, so it was left alone.";
                return false;
            }

            if (SdkMods.IsGameRunning(exePath) == true)
            {
                error = "Borderlands 1 is running. Quit the game first, then remove — nothing was changed.";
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
                ErrorLog.Log("BL1 Text Mods remove failed: " + target, ex);
                return false;
            }
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        // ---- Built-in editor support ----

        // Save with an auto-backup (<file>.tjbak) taken
        // first, then re-parse so the card shows the new
        // counts immediately — the BL2 editor's discipline.
        public static Bl1TextModEntry SaveEditedMod(
            Bl1TextModEntry entry, string newText, out string error)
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
                return reparsed;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("BL1 Text Mods editor save failed: " + entry.FilePath, ex);
                return null;
            }
        }

        public static bool HasEditorBackup(Bl1TextModEntry entry)
        {
            return entry != null &&
                File.Exists(entry.FilePath + _BackupSuffix) == true;
        }

        public static Bl1TextModEntry RevertEditedMod(
            Bl1TextModEntry entry, out string error)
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
                }

                return reparsed;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("BL1 Text Mods editor revert failed: " + entry.FilePath, ex);
                return null;
            }
        }
    }
}
