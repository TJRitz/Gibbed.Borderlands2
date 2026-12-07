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
                                new List<KeyValuePair<SdkOption, JsonValue>>(),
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

        // The .sdkmod stem is the single root folder inside the zip
        // (it must hold __init__.py); falls back to the module name.
        private static string SdkmodStem(
            SdkCatalogEntry entry, List<Bl1SdkMods.ZipEntryData> entries)
        {
            var roots = new HashSet<string>();
            var hasInit = false;
            foreach (var zipEntry in entries)
            {
                var name = (zipEntry.Name ?? "").Replace('\\', '/');
                var slash = name.IndexOf('/');
                if (slash <= 0)
                {
                    continue;
                }

                roots.Add(name.Substring(0, slash));
                if (name.EndsWith("/__init__.py", StringComparison.OrdinalIgnoreCase) == true)
                {
                    hasInit = true;
                }
            }

            if (hasInit == false || roots.Count != 1)
            {
                return null;
            }

            foreach (var root in roots)
            {
                return root;
            }

            return null;
        }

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

            if (entries.Count == 0)
            {
                error = "the zip is empty — nothing was installed.";
                return null;
            }

            // Layout detection: hybrid zips carry game-root paths
            // (sdk_mods/, Binaries/, WillowGame/); mod-folder zips
            // carry one top folder (or loose files) for sdk_mods.
            var hybrid = false;
            var roots = new HashSet<string>();
            var hasInit = false;
            foreach (var zipEntry in entries)
            {
                var name = (zipEntry.Name ?? "").Replace('\\', '/');
                if (name.StartsWith("sdk_mods/", StringComparison.OrdinalIgnoreCase) == true ||
                    name.StartsWith("Binaries/", StringComparison.OrdinalIgnoreCase) == true ||
                    name.StartsWith("WillowGame/", StringComparison.OrdinalIgnoreCase) == true)
                {
                    hybrid = true;
                }

                var slash = name.IndexOf('/');
                if (slash > 0)
                {
                    roots.Add(name.Substring(0, slash));
                }

                if (name.EndsWith("__init__.py", StringComparison.OrdinalIgnoreCase) == true)
                {
                    hasInit = true;
                }
            }

            if (hasInit == false && hybrid == false)
            {
                error = "the zip does not hold an SDK mod (no __init__.py) — nothing was installed.";
                return null;
            }

            var backupFolder = NewBackupFolder("mod-install");
            List<string> written;
            if (hybrid == true)
            {
                if (Bl1SdkMods.ExtractWithBackup(entries, gameRoot, backupFolder, out written, out error) == false)
                {
                    return null;
                }

                return gameRoot;
            }

            // Mod-folder zip: normalize to one folder under sdk_mods.
            var folderName = roots.Count == 1 ? SingleRoot(roots) : SafeModuleFolder(entry);
            var normalized = new List<Bl1SdkMods.ZipEntryData>();
            foreach (var zipEntry in entries)
            {
                var name = (zipEntry.Name ?? "").Replace('\\', '/');
                string relative;
                if (roots.Count == 1 && name.StartsWith(folderName + "/", StringComparison.OrdinalIgnoreCase) == true)
                {
                    relative = name.Substring(folderName.Length + 1);
                }
                else
                {
                    relative = name;
                }

                if (relative.Length == 0 || relative.EndsWith("/") == true)
                {
                    continue;
                }

                normalized.Add(new Bl1SdkMods.ZipEntryData
                {
                    Name = folderName + "/" + relative,
                    Data = zipEntry.Data,
                });
            }

            Directory.CreateDirectory(sdkFolder);
            if (Bl1SdkMods.ExtractWithBackup(normalized, sdkFolder, backupFolder, out written, out error) == false)
            {
                return null;
            }

            return Path.Combine(sdkFolder, folderName);
        }

        private static string SingleRoot(HashSet<string> roots)
        {
            foreach (var root in roots)
            {
                return root;
            }

            return "";
        }

        private static string SafeModuleFolder(SdkCatalogEntry entry)
        {
            var name = (entry.ModuleName ?? "").Trim();
            if (name.Length == 0)
            {
                name = entry.EntryFile ?? "SdkMod";
            }

            foreach (var bad in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(bad, '_');
            }

            return name.Replace(' ', '_');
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
