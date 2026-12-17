// TJ Ritz's Borderlands Save Editor
// Copyright (C) 2026 TJ Ritz
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.
//
// SDK mod browser installs (1.4.3, 2026-12-06). Follows the BL1
// install discipline in Bl1SdkMods: refuse while the game runs,
// download with a cap, verify structure before touching the game
// folder, extract with backup + rollback through SafeTargetPath,
// byte-verify after writing, plain-words status. Downloaded code
// is never executed by the editor.
//
// BL2/TPS SDK manager pinned 2026-12-06:
//   bl-sdk/willow2-mod-manager v3.8 "Slammer", willow2-sdk.zip
//   https://github.com/bl-sdk/willow2-mod-manager/releases/download/v3.8/willow2-sdk.zip
//   SHA-256 e1862ddb282cf845369c9ca1ca70ac180d6104cce25d8a133557fc74e157b4c7
//   (12,812,753 bytes; layout Binaries/Win32 + sdk_mods base stack)

using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.IO;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal enum SdkManagerState
    {
        GameNotFound,
        NotInstalled,
        Partial,
        Installed,
    }

    internal static class SdkCatalogInstall
    {
        internal const string Willow2SdkUrl =
            "https://github.com/bl-sdk/willow2-mod-manager/releases/download/v3.8/willow2-sdk.zip";
        internal const string Willow2SdkSha256 =
            "e1862ddb282cf845369c9ca1ca70ac180d6104cce25d8a133557fc74e157b4c7";
        internal const string Willow2SdkVersion = "3.8";

        private static string NewBackupFolder(string label)
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            return Path.Combine(
                AppPaths.AppDataFolder, "SdkModBackups", label + "-" + stamp);
        }

        // ------------------------------------------------------------
        // Installed matching / update detection
        // ------------------------------------------------------------

        internal sealed class SdkInstallState
        {
            public SdkModInfo Installed;
            public bool UpdateAvailable;
            public string StateText = "Not installed";
        }

        internal static Dictionary<string, SdkInstallState> MatchInstalled(
            List<SdkCatalogEntry> catalog, List<SdkModInfo> installed)
        {
            var result = new Dictionary<string, SdkInstallState>();
            var byName = new Dictionary<string, SdkModInfo>();
            if (installed != null)
            {
                foreach (var info in installed)
                {
                    var key = SdkCatalog.NormalizeName(info.Name);
                    if (key.Length > 0 && byName.ContainsKey(key) == false)
                    {
                        byName.Add(key, info);
                    }

                    var displayKey = SdkCatalog.NormalizeName(info.DisplayName);
                    if (displayKey.Length > 0 && byName.ContainsKey(displayKey) == false)
                    {
                        byName.Add(displayKey, info);
                    }
                }
            }

            if (catalog == null)
            {
                return result;
            }

            foreach (var entry in catalog)
            {
                var state = new SdkInstallState();
                SdkModInfo info;
                if (byName.TryGetValue(SdkCatalog.NormalizeName(entry.ModuleName), out info) == true ||
                    byName.TryGetValue(SdkCatalog.NormalizeName(entry.DisplayName), out info) == true ||
                    byName.TryGetValue(SdkCatalog.NormalizeName(entry.EntryFile), out info) == true)
                {
                    state.Installed = info;
                    state.UpdateAvailable =
                        entry.Version.Length > 0 && info.Version.Length > 0 &&
                        SdkCatalog.CompareVersions(entry.Version, info.Version) > 0;
                    state.StateText = state.UpdateAvailable == true
                        ? "Update available (v" + entry.Version + ")"
                        : "Installed";
                }
                else if (SdkCatalog.ClassifyDownload(entry.DownloadUrl) == SdkDownloadKind.ManualPage)
                {
                    state.StateText = "Manual download";
                }

                result[entry.Db + "/" + entry.EntryFile] = state;
            }

            return result;
        }

        internal static HashSet<string> InstalledNameSet(List<SdkModInfo> installed)
        {
            var set = new HashSet<string>();
            if (installed != null)
            {
                foreach (var info in installed)
                {
                    var key = SdkCatalog.NormalizeName(info.Name);
                    if (key.Length > 0)
                    {
                        set.Add(key);
                    }
                }
            }

            return set;
        }

        // ------------------------------------------------------------
        // Mod install (bytes core; harness drives this)
        // ------------------------------------------------------------

        // Installs one catalog mod from downloaded bytes. Returns a
        // plain-words success line, or null + error. The game folder
        // is untouched on any failure before the write step, and
        // extraction failures roll back through ExtractWithBackup.
        internal static string InstallModFromBytes(
            string gameRoot, SdkCatalogEntry entry, byte[] bytes, out string error)
        {
            error = null;
            if (gameRoot == null || Directory.Exists(gameRoot) == false)
            {
                error = "the game folder was not found — nothing was installed.";
                return null;
            }

            if (entry == null || bytes == null || bytes.Length == 0)
            {
                error = "the download was empty — nothing was installed.";
                return null;
            }

            var sdkFolder = SdkMods.SdkModsFolder(gameRoot);
            var sha = Bl1SdkMods.Sha256Hex(bytes);
            var kind = SdkCatalog.ClassifyDownload(entry.DownloadUrl);
            string installedPath;
            switch (kind)
            {
                case SdkDownloadKind.Sdkmod:
                    installedPath = InstallSdkmod(gameRoot, sdkFolder, entry, bytes, out error);
                    break;
                case SdkDownloadKind.Zip:
                    installedPath = InstallZip(gameRoot, sdkFolder, entry, bytes, out error);
                    break;
                case SdkDownloadKind.RawPython:
                    installedPath = InstallRawPython(sdkFolder, entry, bytes, out error);
                    break;
                default:
                    error = entry.DisplayName + " is a manual download — open its download page instead.";
                    return null;
            }

            if (installedPath == null)
            {
                return null;
            }

            var enableNote = EnableIfAutoEnable(gameRoot, entry);
            return "Installed: " + entry.DisplayName +
                (entry.Version.Length > 0 ? " v" + entry.Version : "") +
                " (SHA-256 " + sha.Substring(0, 12) + "…). " + enableNote +
                " Restart the game to load it.";
        }

        private static string EnableIfAutoEnable(string gameRoot, SdkCatalogEntry entry)
        {
            if (entry.AutoEnable == false)
            {
                return "Switch it on in the game's mod menu.";
            }

            try
            {
                foreach (var info in SdkMods.EnumerateMods(gameRoot))
                {
                    if (SdkCatalog.NormalizeName(info.Name) ==
                        SdkCatalog.NormalizeName(entry.ModuleName) &&
                        info.SettingsPathKnown == true)
                    {
                        string settingsError;
                        if (SdkMods.SaveSettings(
                                info,
                                new List<KeyValuePair<SdkOption, JToken>>(),
                                true,
                                out settingsError) == true)
                        {
                            return "It is switched on.";
                        }

                        break;
                    }
                }
            }
            catch
            {
                // Installed but not enabled: the status line says so.
            }

            return "Switch it on in the game's mod menu.";
        }

        private static string InstallSdkmod(
            string gameRoot, string sdkFolder, SdkCatalogEntry entry, byte[] bytes, out string error)
        {
            error = null;
            List<Bl1SdkMods.ZipEntryData> entries;
            try
            {
                entries = Bl1SdkMods.ReadZip(bytes);
            }
            catch (Exception ex)
            {
                error = "the download is not a readable .sdkmod (" + ex.Message + ") — nothing was installed.";
                return null;
            }

            var stem = SdkmodStem(entry, entries);
            if (stem == null)
            {
                error = "the .sdkmod does not hold a mod folder with __init__.py — nothing was installed.";
                return null;
            }

            Directory.CreateDirectory(sdkFolder);
            var target = Path.Combine(sdkFolder, stem + ".sdkmod");
            var backupFolder = NewBackupFolder("mod-install");
            if (File.Exists(target) == true)
            {
                Directory.CreateDirectory(backupFolder);
                File.Copy(target, Path.Combine(backupFolder, stem + ".sdkmod"), true);
            }

            File.WriteAllBytes(target, bytes);
            var written = File.ReadAllBytes(target);
            if (written.Length != bytes.Length ||
                Bl1SdkMods.Sha256Hex(written) != Bl1SdkMods.Sha256Hex(bytes))
            {
                try { File.Delete(target); } catch { }
                error = "the written file did not verify, so it was removed — nothing was installed.";
                return null;
            }

            return target;
        }

        // The .sdkmod stem is the basename of the single mod
        // root (the minimal directory holding __init__.py)
        // at any depth; a loose-root __init__.py falls back
        // to the entry's module folder. Multiple roots are
        // not a valid single .sdkmod.
        private static string SdkmodStem(
            SdkCatalogEntry entry, List<Bl1SdkMods.ZipEntryData> entries)
        {
            var roots = MinimalModRoots(entries);
            if (roots.Count != 1)
            {
                return null;
            }

            var root = roots[0];
            if (root.Length == 0)
            {
                return SafeModuleFolder(entry);
            }

            var slash = root.LastIndexOf('/');
            return slash < 0 ? root : root.Substring(slash + 1);
        }

        private static string NormalizeZipName(string name)
        {
            var normalized = (name ?? "").Replace('\\', '/');
            while (normalized.StartsWith("./", StringComparison.Ordinal) == true)
            {
                normalized = normalized.Substring(2);
            }

            return normalized;
        }

        private static bool IsDirectoryEntry(string normalizedName)
        {
            return normalizedName.Length == 0 ||
                normalizedName.EndsWith("/", StringComparison.Ordinal) == true;
        }

        private static string EntryDirectory(string normalizedName)
        {
            var slash = normalizedName.LastIndexOf('/');
            return slash < 0 ? "" : normalizedName.Substring(0, slash);
        }

        private static string EntryBaseName(string normalizedName)
        {
            var slash = normalizedName.LastIndexOf('/');
            return slash < 0 ? normalizedName : normalizedName.Substring(slash + 1);
        }

        // Minimal directories holding __init__.py: an
        // __init__ directory nested inside another root is a
        // subpackage of that mod (blimgui's backends/, nocap's
        // mod/), not a separate mod.
        private static List<string> MinimalModRoots(
            List<Bl1SdkMods.ZipEntryData> entries)
        {
            var initDirs = new List<string>();
            foreach (var zipEntry in entries)
            {
                var name = NormalizeZipName(zipEntry.Name);
                if (IsDirectoryEntry(name) == true)
                {
                    continue;
                }

                if (string.Equals(EntryBaseName(name), "__init__.py",
                        StringComparison.OrdinalIgnoreCase) == true)
                {
                    var dir = EntryDirectory(name);
                    if (initDirs.Contains(dir) == false)
                    {
                        initDirs.Add(dir);
                    }
                }
            }

            var roots = new List<string>();
            foreach (var dir in initDirs)
            {
                var nested = false;
                foreach (var other in initDirs)
                {
                    if (other != dir &&
                        (other.Length == 0 ||
                         dir.StartsWith(other + "/", StringComparison.OrdinalIgnoreCase) == true))
                    {
                        nested = true;
                        break;
                    }
                }

                if (nested == false)
                {
                    roots.Add(dir);
                }
            }

            return roots;
        }

        private static bool IsDocEntry(string normalizedName)
        {
            var baseName = EntryBaseName(normalizedName).ToLowerInvariant();
            return baseName.Contains("readme") == true ||
                baseName.Contains("license") == true ||
                baseName.Contains("licence") == true ||
                baseName.Contains("changelog") == true ||
                baseName.Contains("copying") == true ||
                baseName.Contains("notice") == true ||
                baseName.EndsWith(".md") == true ||
                baseName.EndsWith(".rst") == true;
        }

        // The [project] name of a pyproject.toml that carries
        // [tool.sdkmod], or "" when the text is not one.
        private static string SdkmodPyprojectName(byte[] data)
        {
            string text;
            try
            {
                text = global::System.Text.Encoding.UTF8.GetString(data);
            }
            catch
            {
                return "";
            }

            if (text.IndexOf("[tool.sdkmod]", StringComparison.Ordinal) < 0)
            {
                return "";
            }

            var projectAt = text.IndexOf("[project]", StringComparison.Ordinal);
            if (projectAt < 0)
            {
                return "";
            }

            var section = text.Substring(projectAt);
            var next = section.IndexOf("\n[", StringComparison.Ordinal);
            if (next > 0)
            {
                section = section.Substring(0, next);
            }

            var match = global::System.Text.RegularExpressions.Regex.Match(
                section, "(?m)^name\\s*=\\s*\"([^\"]*)\"");
            return match.Success == true ? match.Groups[1].Value : "";
        }

        private static string SafeFolderName(string name)
        {
            var cleaned = (name ?? "").Trim();
            foreach (var bad in Path.GetInvalidFileNameChars())
            {
                cleaned = cleaned.Replace(bad, '_');
            }

            return cleaned.Replace(' ', '_');
        }

        // Layout detection (fix11 census of 139 real database
        // downloads): mods are found by their markers at any
        // depth, not by one expected shape.
        //  1. Game-tree hybrids: sdk_mods / WillowGame /
        //     Binaries anchors at any depth under one shared
        //     prefix (Dedicated Drops nests its game tree two
        //     folders deep, .sdkmod included).
        //  2. .sdkmod entries anywhere: validated, dropped
        //     into sdk_mods; bundles roll back together.
        //  3. Mod roots by __init__.py markers: the minimal
        //     root's subtree lands in sdk_mods/<folder>, the
        //     folder named by [project] name when a
        //     [tool.sdkmod] pyproject sits in or above the
        //     root; bundles install per root.
        //  4. No markers: the honest failure, nothing written.
        // Every write goes through ExtractWithBackup /
        // SafeTargetPath with one shared backup folder;
        // downloaded code is never executed.
        private static string InstallZip(
            string gameRoot, string sdkFolder, SdkCatalogEntry entry, byte[] bytes, out string error)
        {
            error = null;
            List<Bl1SdkMods.ZipEntryData> entries;
            try
            {
                entries = Bl1SdkMods.ReadZip(bytes);
            }
            catch (Exception ex)
            {
                error = "the download is not a readable zip (" + ex.Message + ") — nothing was installed.";
                return null;
            }

            var files = new List<Bl1SdkMods.ZipEntryData>();
            foreach (var zipEntry in entries)
            {
                var name = NormalizeZipName(zipEntry.Name);
                if (IsDirectoryEntry(name) == true)
                {
                    continue;
                }

                files.Add(new Bl1SdkMods.ZipEntryData
                {
                    Name = name,
                    Data = zipEntry.Data,
                });
            }

            if (files.Count == 0)
            {
                error = "the zip is empty — nothing was installed.";
                return null;
            }

            // A traversal entry anywhere refuses the whole
            // install, even one the layout detection would
            // otherwise skip.
            foreach (var file in files)
            {
                foreach (var segment in file.Name.Split('/'))
                {
                    if (segment == "..")
                    {
                        error = "the archive contains an unsafe path (" +
                            file.Name + "), so nothing was extracted.";
                        return null;
                    }
                }
            }

            // Game-tree anchors at any depth.
            string sharedPrefix = null;
            var anchored = new List<Bl1SdkMods.ZipEntryData>();
            var unanchored = new List<Bl1SdkMods.ZipEntryData>();
            foreach (var file in files)
            {
                var segments = file.Name.Split('/');
                var anchorAt = -1;
                for (var i = 0; i < segments.Length - 1; i++)
                {
                    if (string.Equals(segments[i], "sdk_mods", StringComparison.OrdinalIgnoreCase) == true ||
                        string.Equals(segments[i], "WillowGame", StringComparison.OrdinalIgnoreCase) == true ||
                        string.Equals(segments[i], "Binaries", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        anchorAt = i;
                        break;
                    }
                }

                if (anchorAt < 0)
                {
                    unanchored.Add(file);
                    continue;
                }

                var prefix = string.Join("/", segments, 0, anchorAt);
                if (sharedPrefix == null)
                {
                    sharedPrefix = prefix;
                }
                else if (string.Equals(sharedPrefix, prefix,
                             StringComparison.OrdinalIgnoreCase) == false)
                {
                    error = "the zip mixes two game folders — nothing was installed.";
                    return null;
                }

                anchored.Add(new Bl1SdkMods.ZipEntryData
                {
                    Name = string.Join("/", segments, anchorAt, segments.Length - anchorAt),
                    Data = file.Data,
                });
            }

            var backupFolder = NewBackupFolder("mod-install");
            var writtenAll = new List<KeyValuePair<string, string>>();

            if (anchored.Count > 0)
            {
                List<string> written;
                if (Bl1SdkMods.ExtractWithBackup(anchored, gameRoot, backupFolder, out written, out error) == false)
                {
                    return null;
                }

                foreach (var relative in written)
                {
                    writtenAll.Add(new KeyValuePair<string, string>(gameRoot, relative));
                }

                // Extras outside the game tree: docs are
                // ignored; anything with mod markers is
                // installed as a bundle companion.
                var extras = new List<Bl1SdkMods.ZipEntryData>();
                foreach (var file in unanchored)
                {
                    if (IsDocEntry(file.Name) == false)
                    {
                        extras.Add(file);
                    }
                }

                if (extras.Count > 0 &&
                    InstallModPayload(gameRoot, sdkFolder, entry, extras,
                        backupFolder, writtenAll, out error) == null)
                {
                    RollBackAll(backupFolder, writtenAll);
                    return null;
                }

                return gameRoot;
            }

            var installed = InstallModPayload(
                gameRoot, sdkFolder, entry, files, backupFolder, writtenAll, out error);
            if (installed == null)
            {
                RollBackAll(backupFolder, writtenAll);
                return null;
            }

            return installed;
        }

        // Installs .sdkmod entries and/or mod roots from a
        // payload set into sdkFolder. Returns the first
        // installed path, or null with error set (callers
        // roll back everything in writtenAll).
        private static string InstallModPayload(
            string gameRoot, string sdkFolder, SdkCatalogEntry entry,
            List<Bl1SdkMods.ZipEntryData> files, string backupFolder,
            List<KeyValuePair<string, string>> writtenAll, out string error)
        {
            error = null;
            string firstInstalled = null;

            // .sdkmod entries anywhere in the payload.
            foreach (var file in files)
            {
                if (EntryBaseName(file.Name).EndsWith(".sdkmod",
                        StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                var target = InstallSdkmodBytes(
                    entry, file.Data, sdkFolder, backupFolder, writtenAll, out error);
                if (target == null)
                {
                    return null;
                }

                if (firstInstalled == null)
                {
                    firstInstalled = target;
                }
            }

            var roots = MinimalModRoots(files);
            if (roots.Count == 0)
            {
                if (firstInstalled != null)
                {
                    return firstInstalled;
                }

                error = "the zip does not hold an SDK mod (no __init__.py) — nothing was installed.";
                return null;
            }

            // [tool.sdkmod] pyprojects by directory.
            var pyprojects = new Dictionary<string, string>();
            var pyprojectData = new Dictionary<string, byte[]>();
            foreach (var file in files)
            {
                if (string.Equals(EntryBaseName(file.Name), "pyproject.toml",
                        StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                var projectName = SdkmodPyprojectName(file.Data);
                if (projectName.Length > 0)
                {
                    pyprojects[EntryDirectory(file.Name)] = projectName;
                    pyprojectData[EntryDirectory(file.Name)] = file.Data;
                }
            }

            Directory.CreateDirectory(sdkFolder);
            var usedFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var root in roots)
            {
                string folderName;
                string pyprojectDir = null;
                foreach (var pair in pyprojects)
                {
                    if (pair.Key == root ||
                        (pair.Key.Length == 0 && root.Length > 0) ||
                        root.StartsWith(pair.Key + "/", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        if (pyprojectDir == null || pair.Key.Length > pyprojectDir.Length)
                        {
                            pyprojectDir = pair.Key;
                        }
                    }
                }

                if (pyprojectDir != null)
                {
                    folderName = SafeFolderName(pyprojects[pyprojectDir]);
                }
                else if (root.Length == 0)
                {
                    folderName = SafeModuleFolder(entry);
                }
                else
                {
                    folderName = SafeFolderName(EntryBaseName(root));
                }

                if (folderName.Length == 0)
                {
                    folderName = SafeModuleFolder(entry);
                }

                var unique = folderName;
                var suffix = 2;
                while (usedFolders.Contains(unique) == true)
                {
                    unique = folderName + " (" + suffix + ")";
                    suffix++;
                }

                usedFolders.Add(unique);
                folderName = unique;

                var normalized = new List<Bl1SdkMods.ZipEntryData>();
                foreach (var file in files)
                {
                    string relative;
                    if (root.Length == 0)
                    {
                        relative = file.Name;
                    }
                    else if (file.Name.StartsWith(root + "/",
                                 StringComparison.OrdinalIgnoreCase) == true)
                    {
                        relative = file.Name.Substring(root.Length + 1);
                    }
                    else
                    {
                        continue;
                    }

                    if (relative.Length == 0 ||
                        EntryBaseName(relative).EndsWith(".sdkmod",
                            StringComparison.OrdinalIgnoreCase) == true)
                    {
                        continue;
                    }

                    normalized.Add(new Bl1SdkMods.ZipEntryData
                    {
                        Name = folderName + "/" + relative,
                        Data = file.Data,
                    });
                }

                // A pyproject above the root rides along at
                // the mod folder root.
                if (pyprojectDir != null && pyprojectDir != root)
                {
                    normalized.Add(new Bl1SdkMods.ZipEntryData
                    {
                        Name = folderName + "/pyproject.toml",
                        Data = pyprojectData[pyprojectDir],
                    });
                }

                List<string> written;
                if (Bl1SdkMods.ExtractWithBackup(normalized, sdkFolder, backupFolder, out written, out error) == false)
                {
                    return null;
                }

                foreach (var relative in written)
                {
                    writtenAll.Add(new KeyValuePair<string, string>(sdkFolder, relative));
                }

                if (firstInstalled == null)
                {
                    firstInstalled = Path.Combine(sdkFolder, folderName);
                }
            }

            return firstInstalled;
        }

        // Validates and writes one .sdkmod payload into
        // sdkFolder (backup + byte-verify), tracking the
        // write for bundle rollback.
        private static string InstallSdkmodBytes(
            SdkCatalogEntry entry, byte[] bytes, string sdkFolder,
            string backupFolder,
            List<KeyValuePair<string, string>> writtenAll, out string error)
        {
            error = null;
            List<Bl1SdkMods.ZipEntryData> entries;
            try
            {
                entries = Bl1SdkMods.ReadZip(bytes);
            }
            catch (Exception ex)
            {
                error = "a .sdkmod inside the zip is not readable (" + ex.Message + ") — nothing was installed.";
                return null;
            }

            var stem = SdkmodStem(entry, entries);
            if (stem == null)
            {
                error = "a .sdkmod inside the zip does not hold a mod folder with __init__.py — nothing was installed.";
                return null;
            }

            Directory.CreateDirectory(sdkFolder);
            var fileName = SafeFolderName(stem) + ".sdkmod";
            var target = Path.Combine(sdkFolder, fileName);
            if (File.Exists(target) == true)
            {
                var backupPath = Path.Combine(backupFolder, "sdk_mods", fileName);
                Directory.CreateDirectory(Path.GetDirectoryName(backupPath));
                File.Copy(target, backupPath, true);
            }

            File.WriteAllBytes(target, bytes);
            var writtenBytes = File.ReadAllBytes(target);
            if (writtenBytes.Length != bytes.Length ||
                Bl1SdkMods.Sha256Hex(writtenBytes) != Bl1SdkMods.Sha256Hex(bytes))
            {
                try { File.Delete(target); } catch { }
                error = "the written file did not verify, so it was removed — nothing was installed.";
                return null;
            }

            writtenAll.Add(new KeyValuePair<string, string>(sdkFolder, fileName));
            return target;
        }

        // Restores every tracked write from the shared
        // backup folder (sdk_mods writes back up under
        // backupFolder/sdk_mods, game-root writes mirror
        // their relative paths).
        private static void RollBackAll(
            string backupFolder, List<KeyValuePair<string, string>> writtenAll)
        {
            foreach (var pair in writtenAll)
            {
                try
                {
                    var target = Path.Combine(pair.Key, pair.Value);
                    var backupPath = Path.Combine(backupFolder, pair.Value);
                    if (File.Exists(backupPath) == false)
                    {
                        backupPath = Path.Combine(backupFolder, "sdk_mods", pair.Value);
                    }

                    if (File.Exists(backupPath) == true)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        File.Copy(backupPath, target, true);
                    }
                    else if (File.Exists(target) == true)
                    {
                        File.Delete(target);
                    }
                }
                catch
                {
                }
            }
        }

        private static string SafeModuleFolder(SdkCatalogEntry entry)
        {
            var name = (entry.ModuleName ?? "").Trim();
            if (name.Length == 0)
            {
                name = entry.EntryFile ?? "SdkMod";
            }

            return SafeFolderName(name);
        }

        private static string InstallRawPython(
            string sdkFolder, SdkCatalogEntry entry, byte[] bytes, out string error)
        {
            error = null;
            var folderName = SafeModuleFolder(entry);
            var folder = Path.Combine(sdkFolder, folderName);
            var target = Path.Combine(folder, "__init__.py");
            var backupFolder = NewBackupFolder("mod-install");
            if (File.Exists(target) == true)
            {
                var backupPath = Path.Combine(backupFolder, folderName, "__init__.py");
                Directory.CreateDirectory(Path.GetDirectoryName(backupPath));
                File.Copy(target, backupPath, true);
            }

            Directory.CreateDirectory(folder);
            File.WriteAllBytes(target, bytes);
            var written = File.ReadAllBytes(target);
            if (written.Length != bytes.Length ||
                Bl1SdkMods.Sha256Hex(written) != Bl1SdkMods.Sha256Hex(bytes))
            {
                error = "the written file did not verify — check the mod folder before playing.";
                return null;
            }

            return folder;
        }

        // Removes an installed mod to a backup folder (never a hard
        // delete). Settings stay in place, like the BL1 remove flow.
        internal static string UninstallMod(
            string gameRoot, SdkModInfo info, out string error)
        {
            error = null;
            if (gameRoot == null || info == null || info.SourcePath == null)
            {
                error = "pick an installed mod first — nothing was removed.";
                return null;
            }

            var sdkFolder = Path.GetFullPath(SdkMods.SdkModsFolder(gameRoot));
            var source = Path.GetFullPath(info.SourcePath);
            if (source.StartsWith(sdkFolder + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase) == false)
            {
                error = "that mod does not live in this game's sdk_mods folder — nothing was removed.";
                return null;
            }

            var backupFolder = NewBackupFolder("mod-removed");
            Directory.CreateDirectory(backupFolder);
            var destination = Path.Combine(backupFolder, Path.GetFileName(source));
            try
            {
                if (Directory.Exists(source) == true)
                {
                    Directory.Move(source, destination);
                }
                else if (File.Exists(source) == true)
                {
                    File.Move(source, destination);
                }
                else
                {
                    error = "the mod files were not found — nothing was removed.";
                    return null;
                }
            }
            catch (Exception ex)
            {
                error = "the mod could not be moved (" + ex.Message + ") — nothing was removed.";
                return null;
            }

            return "Removed: " + info.DisplayName + ". Its files are backed up at " +
                backupFolder + " — copy them back to undo. Its settings were kept.";
        }

        // ------------------------------------------------------------
        // BL2/TPS SDK manager (willow2), mirroring the BL1 flow
        // ------------------------------------------------------------

        internal static SdkManagerState DetectWillow2(string gameRoot, out string detail)
        {
            detail = "";
            if (gameRoot == null || Directory.Exists(gameRoot) == false)
            {
                detail = "the game was not found on this PC — install it (Steam) first.";
                return SdkManagerState.GameNotFound;
            }

            var missing = new List<string>();
            if (File.Exists(Path.Combine(gameRoot, "Binaries", "Win32", "ddraw.dll")) == false)
            {
                missing.Add("the loader (Binaries\\Win32\\ddraw.dll)");
            }

            if (File.Exists(Path.Combine(gameRoot, "Binaries", "Win32", "Plugins", "unrealsdk.dll")) == false)
            {
                missing.Add("the SDK engine (Plugins\\unrealsdk.dll)");
            }

            if (File.Exists(Path.Combine(gameRoot, "sdk_mods", "mods_base.sdkmod")) == false)
            {
                missing.Add("the base mods (sdk_mods\\mods_base.sdkmod)");
            }

            if (File.Exists(Path.Combine(gameRoot, "sdk_mods", "__main__.py")) == false)
            {
                missing.Add("the mod loader (sdk_mods\\__main__.py)");
            }

            if (missing.Count == 0)
            {
                detail = "the SDK is installed — mods load from sdk_mods.";
                return SdkManagerState.Installed;
            }

            var anyPresent = missing.Count < 4;
            detail = anyPresent == true
                ? "the SDK is partly installed — missing " + string.Join(", ", missing.ToArray()) + "."
                : "the SDK is not installed yet.";
            return anyPresent == true ? SdkManagerState.Partial : SdkManagerState.NotInstalled;
        }

        internal static string InstallWillow2SdkFromBytes(
            string gameRoot, byte[] bytes, out string error)
        {
            error = null;
            if (gameRoot == null || Directory.Exists(gameRoot) == false)
            {
                error = "the game folder was not found — nothing was installed.";
                return null;
            }

            var sha = Bl1SdkMods.Sha256Hex(bytes ?? new byte[0]);
            if (sha != Willow2SdkSha256)
            {
                error = "the SDK download did not match its pinned fingerprint (SHA-256 " +
                    sha.Substring(0, 12) + "…) — nothing was installed.";
                return null;
            }

            List<Bl1SdkMods.ZipEntryData> entries;
            try
            {
                entries = Bl1SdkMods.ReadZip(bytes);
            }
            catch (Exception ex)
            {
                error = "the SDK download is not a readable zip (" + ex.Message + ") — nothing was installed.";
                return null;
            }

            var backupFolder = NewBackupFolder("willow2-sdk");
            List<string> written;
            if (Bl1SdkMods.ExtractWithBackup(entries, gameRoot, backupFolder, out written, out error) == false)
            {
                return null;
            }

            string detail;
            if (DetectWillow2(gameRoot, out detail) != SdkManagerState.Installed)
            {
                error = "the SDK files landed but the check still fails (" + detail +
                    ") — replaced files are backed up at " + backupFolder + ".";
                return null;
            }

            return "SDK installed (bl-sdk v" + Willow2SdkVersion + "). Replaced files are backed up at " +
                backupFolder + ". Launch the game — the mod menu appears in game. " +
                "The SDK also needs the Microsoft Visual C++ Redistributable (x86) — if mods do not load, that is the first thing to check.";
        }
    }
}
