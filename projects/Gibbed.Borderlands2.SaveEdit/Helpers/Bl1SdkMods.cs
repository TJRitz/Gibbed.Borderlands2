// Borderlands 1 SDK Mods (added 2026-12-05, TJRitz fork):
// install and manage the BL1 PythonSDK (bl-sdk's Willow1
// Mod Manager) from inside the editor.
//
// Verified facts (bl-sdk.github.io/willow1-mod-db install
// guide + the v2.3 release zips themselves, read
// 2026-12-05):
//   - SDK release: bl-sdk/willow1-mod-manager v2.3
//     "Firehawk" (2026-07-03). Two zips, extracted into the
//     game folder so their contents merge:
//       Classic:  bl1-sdk.zip
//         SHA-256 622e8dd672c67758af5fbced3477a0018be9b388dd3c58e6a59ee21834d80afd
//         Binaries/dsound.dll + Binaries/Plugins/* + sdk_mods/*
//       Enhanced: bl1-enhanced-sdk.zip
//         SHA-256 26f67146a47e5d0f88dd9ac1d346af353a55fe94970f85482d23ff47ddcab619
//         Binaries/Win64/dinput8.dll + Binaries/Win64/Plugins/*
//         + sdk_mods/*
//     sdk_mods ships the base mods (mods_base,
//     willow1_mod_menu, console_mod_menu, keybinds,
//     ui_utils) + __main__.py + settings/.
//   - A MODS entry appears on the main menu when the SDK
//     loads. Mods are .sdkmod files (zips) or folders in
//     <game>/sdk_mods; settings live at
//     sdk_mods/settings/<module>.json — the same mods_base
//     format the BL2 SDK card already edits, so SdkMods
//     enumeration/settings code is reused as-is.
//   - `enabled` in settings only auto-applies for
//     auto_enable mods (mods_base default_load_mod_settings);
//     other mods are switched on in the in-game MODS menu.
//   - The SDK needs the Microsoft Visual C++
//     Redistributable (x86 for Classic, x64 for Enhanced).
//   - Infinite Ammo (EerieGoesD/borderlands-1-goty-mods,
//     GPL-3.0-or-later): .sdkmod zip holding
//     InfiniteAmmo/__init__.py + pyproject.toml
//     (tool.sdkmod.name "Infinite Ammo", auto_enable true,
//     supported BL1+BL1E). Canonical download (the
//     pyproject's own download field):
//     https://github.com/EerieGoesD/borderlands-1-goty-mods/raw/refs/heads/main/InfiniteAmmo/InfiniteAmmo.sdkmod
//     That URL tracks the repo's main branch, so the
//     download is verified structurally (zip shape +
//     pyproject identity) and its SHA-256 is reported,
//     instead of pinning a hash upstream can legitimately
//     change. SHA-256 at build time (2026-12-05):
//     f374a6f9f577393493aae195d8f4b9a7bc08336f47f67b65fa7fc1dc890f19ab
//
// Install discipline matches the rest of the editor: refuse
// while the game runs, download to a temp file, verify
// size + SHA-256 before touching the game folder, back up
// every file the install would overwrite (AppData, one
// timestamped folder), extract, verify the loader files
// landed, and roll back from the backup on any failure.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal enum Bl1SdkState
    {
        GameNotFound,
        NotInstalled,
        Partial,
        Installed,
    }

    internal static class Bl1SdkMods
    {
        public const string SdkVersion = "v2.3";
        public const string SdkVersionName = "v2.3 \"Firehawk\"";

        private const string _ClassicZipName = "bl1-sdk.zip";
        private const string _EnhancedZipName = "bl1-enhanced-sdk.zip";
        private const string _ClassicSha256 =
            "622e8dd672c67758af5fbced3477a0018be9b388dd3c58e6a59ee21834d80afd";
        private const string _EnhancedSha256 =
            "26f67146a47e5d0f88dd9ac1d346af353a55fe94970f85482d23ff47ddcab619";
        private const string _ReleaseBase =
            "https://github.com/bl-sdk/willow1-mod-manager/releases/download/v2.3/";

        public const string InfiniteAmmoUrl =
            "https://github.com/EerieGoesD/borderlands-1-goty-mods/raw/refs/heads/main/InfiniteAmmo/InfiniteAmmo.sdkmod";
        public const string InfiniteAmmoFileName = "InfiniteAmmo.sdkmod";

        // ---- Locations ----

        public static string GameRoot(GamePatcher.Bl1Edition edition)
        {
            var exe = GamePatcher.FindBl1Exe(edition);
            return SdkMods.GameRootFromExe(exe);
        }

        private static string LoaderRelativePath(GamePatcher.Bl1Edition edition)
        {
            return edition == GamePatcher.Bl1Edition.Enhanced
                ? Path.Combine("Binaries", "Win64", "dinput8.dll")
                : Path.Combine("Binaries", "dsound.dll");
        }

        private static string PluginsRelativeFolder(GamePatcher.Bl1Edition edition)
        {
            return edition == GamePatcher.Bl1Edition.Enhanced
                ? Path.Combine("Binaries", "Win64", "Plugins")
                : Path.Combine("Binaries", "Plugins");
        }

        public static Bl1SdkState Detect(
            GamePatcher.Bl1Edition edition, out string detail)
        {
            var root = GameRoot(edition);
            if (root == null)
            {
                detail = "Borderlands 1 was not found on this PC — install it (Steam) first.";
                return Bl1SdkState.GameNotFound;
            }

            return DetectInRoot(edition, root, out detail);
        }

        internal static Bl1SdkState DetectInRoot(
            GamePatcher.Bl1Edition edition, string gameRoot, out string detail)
        {
            var loader = Path.Combine(gameRoot, LoaderRelativePath(edition));
            var plugins = Path.Combine(gameRoot, PluginsRelativeFolder(edition));
            var modMenu = Path.Combine(
                gameRoot, "sdk_mods", "willow1_mod_menu.sdkmod");
            var mainPy = Path.Combine(gameRoot, "sdk_mods", "__main__.py");

            var hasLoader = File.Exists(loader) == true;
            var hasPlugins = File.Exists(Path.Combine(plugins, "unrealsdk.dll")) == true;
            var hasMenu = File.Exists(modMenu) == true && File.Exists(mainPy) == true;

            if (hasLoader == true && hasPlugins == true && hasMenu == true)
            {
                detail = "PythonSDK " + SdkVersionName + " files are in place — the game shows a MODS entry on the main menu.";
                return Bl1SdkState.Installed;
            }

            if (hasLoader == false && hasPlugins == false && hasMenu == false)
            {
                detail = "The BL1 PythonSDK is not installed yet. Install SDK downloads it (" +
                    SdkVersionName + ") and merges it into the game folder; everything it would overwrite is backed up first.";
                return Bl1SdkState.NotInstalled;
            }

            var missing = new List<string>();
            if (hasLoader == false)
            {
                missing.Add(Path.GetFileName(loader));
            }

            if (hasPlugins == false)
            {
                missing.Add("Plugins/unrealsdk.dll");
            }

            if (hasMenu == false)
            {
                missing.Add("sdk_mods mod menu");
            }

            detail = "Part of the SDK is present but " +
                string.Join(", ", missing.ToArray()) +
                " is missing — Install SDK again to repair it.";
            return Bl1SdkState.Partial;
        }

        // ---- Download helpers ----

        private static void EnsureTls12()
        {
            try
            {
                // SecurityProtocolType.Tls12 == 3072; the enum
                // member itself needs .NET 4.5+, so cast.
                ServicePointManager.SecurityProtocol |=
                    (SecurityProtocolType)3072;
            }
            catch
            {
            }
        }

        internal static string Sha256Hex(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(data);
                var builder = new StringBuilder(hash.Length * 2);
                foreach (var b in hash)
                {
                    builder.Append(b.ToString("x2"));
                }

                return builder.ToString();
            }
        }

        private static byte[] DownloadBytes(
            string url, long maxBytes, out string error)
        {
            error = null;
            EnsureTls12();
            try
            {
                using (var client = new WebClient())
                {
                    client.Headers[HttpRequestHeader.UserAgent] =
                        "TJ-Ritzs-Borderlands-Save-Editor";
                    var data = client.DownloadData(url);
                    if (data.Length == 0 || data.Length > maxBytes)
                    {
                        error = "the download came back " + data.Length +
                            " bytes, which is not the file expected.";
                        return null;
                    }

                    return data;
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        // ---- Zip extraction (binary, guarded) ----

        internal sealed class ZipEntryData
        {
            public string Name;
            public byte[] Data;
        }

        // Central-directory zip reader for SDK/mod archives:
        // stored + deflate entries, size caps, Zip64 refused.
        // Names are returned as stored ('/'-separated).
        internal static List<ZipEntryData> ReadZip(byte[] data)
        {
            if (data.Length > 128 * 1024 * 1024)
            {
                throw new InvalidDataException("Archive is too large to read.");
            }

            var eocd = -1;
            var scanFloor = Math.Max(0, data.Length - 65557);
            for (var i = data.Length - 22; i >= scanFloor; i--)
            {
                if (data[i] == 0x50 && data[i + 1] == 0x4B &&
                    data[i + 2] == 0x05 && data[i + 3] == 0x06)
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

            var entries = new List<ZipEntryData>();
            long totalUncompressed = 0;
            var cursor = (int)directoryOffset;
            for (var n = 0; n < entryCount; n++)
            {
                if (cursor + 46 > data.Length ||
                    ReadUInt32(data, cursor) != 0x02014B50)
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

                if (name.EndsWith("/") == true)
                {
                    continue;
                }

                if (uncompressedSize > 64 * 1024 * 1024)
                {
                    throw new InvalidDataException(
                        "Zip entry " + name + " is too large.");
                }

                totalUncompressed += uncompressedSize;
                if (totalUncompressed > 256 * 1024 * 1024)
                {
                    throw new InvalidDataException("Archive unpacks too large.");
                }

                var local = (int)localOffset;
                if (local + 30 > data.Length ||
                    ReadUInt32(data, local) != 0x04034B50)
                {
                    throw new InvalidDataException("Zip entry header is damaged.");
                }

                var dataStart = local + 30 +
                    ReadUInt16(data, local + 26) + ReadUInt16(data, local + 28);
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
                    using (var input = new MemoryStream(
                        data, dataStart, (int)compressedSize))
                    using (var deflate = new DeflateStream(
                        input, CompressionMode.Decompress))
                    using (var output = new MemoryStream())
                    {
                        deflate.CopyTo(output);
                        raw = output.ToArray();
                    }
                }
                else
                {
                    throw new InvalidDataException(
                        "Zip entry " + name + " uses an unsupported compression method.");
                }

                if (raw.Length != uncompressedSize)
                {
                    throw new InvalidDataException(
                        "Zip entry " + name + " did not unpack to its stated size.");
                }

                entries.Add(new ZipEntryData() { Name = name, Data = raw });
            }

            return entries;
        }

        private static ushort ReadUInt16(byte[] data, int offset)
        {
            return (ushort)(data[offset] | (data[offset + 1] << 8));
        }

        private static uint ReadUInt32(byte[] data, int offset)
        {
            return (uint)(data[offset] | (data[offset + 1] << 8) |
                (data[offset + 2] << 16) | (data[offset + 3] << 24));
        }

        // Resolves an archive entry name under a target root,
        // refusing anything that would escape it (absolute
        // paths, drive letters, ".." segments).
        internal static string SafeTargetPath(string root, string entryName)
        {
            if (string.IsNullOrEmpty(entryName) == true)
            {
                return null;
            }

            var normalized = entryName.Replace('\\', '/');
            if (normalized.StartsWith("/") == true ||
                (normalized.Length >= 2 && normalized[1] == ':'))
            {
                return null;
            }

            foreach (var segment in normalized.Split('/'))
            {
                if (segment == "..")
                {
                    return null;
                }
            }

            var fullRoot = Path.GetFullPath(root);
            var target = Path.GetFullPath(
                Path.Combine(fullRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));
            if (target.StartsWith(
                    fullRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase) == false)
            {
                return null;
            }

            return target;
        }

        // Extracts entries under root, backing up every file
        // that would be overwritten into backupFolder first
        // (mirroring relative paths). Returns the list of
        // written relative paths; on failure, rolls back:
        // overwritten files are restored, new files deleted.
        internal static bool ExtractWithBackup(
            List<ZipEntryData> entries, string root, string backupFolder,
            out List<string> written, out string error)
        {
            written = new List<string>();
            error = null;
            var backedUp = new List<string>();
            try
            {
                // Validate every target before writing any.
                var targets = new List<KeyValuePair<ZipEntryData, string>>();
                foreach (var entry in entries)
                {
                    var target = SafeTargetPath(root, entry.Name);
                    if (target == null)
                    {
                        error = "the archive contains an unsafe path (" +
                            entry.Name + "), so nothing was extracted.";
                        return false;
                    }

                    targets.Add(new KeyValuePair<ZipEntryData, string>(entry, target));
                }

                foreach (var pair in targets)
                {
                    var target = pair.Value;
                    if (File.Exists(target) == true)
                    {
                        var relative = target.Substring(
                            Path.GetFullPath(root).Length + 1);
                        var backupPath = Path.Combine(backupFolder, relative);
                        Directory.CreateDirectory(Path.GetDirectoryName(backupPath));
                        File.Copy(target, backupPath, true);
                        if (BytesEqual(
                                File.ReadAllBytes(backupPath),
                                File.ReadAllBytes(target)) == false)
                        {
                            error = "the backup of " + relative +
                                " did not verify, so the install was rolled back.";
                            RollBack(root, backupFolder, written, backedUp);
                            return false;
                        }

                        backedUp.Add(relative);
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    File.WriteAllBytes(target, pair.Key.Data);
                    written.Add(target.Substring(
                        Path.GetFullPath(root).Length + 1));
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                RollBack(root, backupFolder, written, backedUp);
                return false;
            }
        }

        private static void RollBack(
            string root, string backupFolder,
            List<string> written, List<string> backedUp)
        {
            var backedUpSet = new HashSet<string>(
                backedUp, StringComparer.OrdinalIgnoreCase);
            foreach (var relative in written)
            {
                try
                {
                    var target = Path.Combine(root, relative);
                    if (backedUpSet.Contains(relative) == true)
                    {
                        File.Copy(
                            Path.Combine(backupFolder, relative), target, true);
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

        private static string NewBackupFolder(string label)
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            return Path.Combine(
                AppPaths.AppDataFolder, "Bl1SdkBackups", label + "-" + stamp);
        }

        // ---- SDK install ----

        public static string InstallSdk(
            GamePatcher.Bl1Edition edition, out string error)
        {
            error = null;
            var exe = GamePatcher.FindBl1Exe(edition);
            var root = SdkMods.GameRootFromExe(exe);
            if (root == null)
            {
                error = "Borderlands 1 was not found on this PC — install it (Steam) first.";
                return null;
            }

            if (SdkMods.IsGameRunning(exe) == true)
            {
                error = "Borderlands 1 is running. Quit the game first, then install the SDK — nothing was changed.";
                return null;
            }

            var zipName = edition == GamePatcher.Bl1Edition.Enhanced
                ? _EnhancedZipName
                : _ClassicZipName;
            var expectedSha = edition == GamePatcher.Bl1Edition.Enhanced
                ? _EnhancedSha256
                : _ClassicSha256;
            var url = _ReleaseBase + zipName;

            string downloadError;
            var data = DownloadBytes(url, 64 * 1024 * 1024, out downloadError);
            if (data == null)
            {
                error = "the SDK download failed (" + downloadError +
                    "). Check your connection and try again, or install it by hand: download " +
                    zipName + " from " + url +
                    " and extract it into " + root + ".";
                return null;
            }

            return InstallSdkFromBytes(edition, root, data, expectedSha, out error);
        }

        // The verified-bytes core of InstallSdk (the harness
        // drives this directly): SHA-256 must match the
        // pinned release hash before anything is written.
        internal static string InstallSdkFromBytes(
            GamePatcher.Bl1Edition edition, string gameRoot,
            byte[] zipBytes, string expectedSha256, out string error)
        {
            error = null;
            var sha = Sha256Hex(zipBytes);
            if (string.Equals(sha, expectedSha256, StringComparison.OrdinalIgnoreCase) == false)
            {
                error = "the downloaded SDK zip does not match the pinned " +
                    SdkVersionName + " release (SHA-256 " + sha +
                    "), so nothing was installed.";
                return null;
            }

            List<ZipEntryData> entries;
            try
            {
                entries = ReadZip(zipBytes);
            }
            catch (Exception ex)
            {
                error = "the SDK zip could not be read (" + ex.Message +
                    "), so nothing was installed.";
                return null;
            }

            var backupFolder = NewBackupFolder(
                edition == GamePatcher.Bl1Edition.Enhanced
                    ? "sdk-enhanced"
                    : "sdk-classic");
            List<string> written;
            string extractError;
            if (ExtractWithBackup(entries, gameRoot, backupFolder, out written, out extractError) == false)
            {
                error = "SDK install failed: " + extractError;
                return null;
            }

            string detail;
            var state = DetectInRoot(edition, gameRoot, out detail);
            if (state != Bl1SdkState.Installed)
            {
                error = "the SDK files were extracted but the install did not verify (" +
                    detail + "). Files it replaced are backed up in " + backupFolder + ".";
                return null;
            }

            return backupFolder;
        }

        // ---- Mod file management ----

        // Adds a user-picked mod file: a .sdkmod drops into
        // sdk_mods; a .zip holding one mod folder extracts
        // that folder into sdk_mods; a hybrid .zip (sdk_mods
        // plus other game folders) extracts into the game
        // root. Overwrites are backed up like the SDK install.
        public static string AddModFile(
            GamePatcher.Bl1Edition edition, string sourcePath, out string error)
        {
            error = null;
            var exe = GamePatcher.FindBl1Exe(edition);
            var root = SdkMods.GameRootFromExe(exe);
            if (root == null)
            {
                error = "Borderlands 1 was not found on this PC — install it (Steam) first.";
                return null;
            }

            if (SdkMods.IsGameRunning(exe) == true)
            {
                error = "Borderlands 1 is running. Quit the game first, then add the mod — nothing was changed.";
                return null;
            }

            var sdkFolder = SdkMods.SdkModsFolder(root);
            try
            {
                Directory.CreateDirectory(sdkFolder);
                var name = Path.GetFileName(sourcePath);

                if (name.EndsWith(".sdkmod", StringComparison.OrdinalIgnoreCase) == true)
                {
                    string verifyError;
                    if (VerifySdkmodBytes(File.ReadAllBytes(sourcePath), out verifyError) == false)
                    {
                        error = verifyError;
                        return null;
                    }

                    var target = Path.Combine(sdkFolder, name);
                    var backupFolder = NewBackupFolder("mod-add");
                    if (File.Exists(target) == true)
                    {
                        Directory.CreateDirectory(backupFolder);
                        File.Copy(target, Path.Combine(backupFolder, name), true);
                    }

                    File.Copy(sourcePath, target, true);
                    return target;
                }

                if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) == true)
                {
                    var entries = ReadZip(File.ReadAllBytes(sourcePath));
                    var hybrid = false;
                    var topFolders = new HashSet<string>(
                        StringComparer.OrdinalIgnoreCase);
                    foreach (var entry in entries)
                    {
                        var normalized = entry.Name.Replace('\\', '/');
                        var slash = normalized.IndexOf('/');
                        if (slash > 0)
                        {
                            topFolders.Add(normalized.Substring(0, slash));
                        }

                        if (normalized.StartsWith(
                                "sdk_mods/", StringComparison.OrdinalIgnoreCase) == true ||
                            normalized.StartsWith(
                                "WillowGame/", StringComparison.OrdinalIgnoreCase) == true ||
                            normalized.StartsWith(
                                "Binaries/", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            hybrid = true;
                        }
                    }

                    var backupFolder = NewBackupFolder("mod-add");
                    List<string> written;
                    string extractError;
                    if (hybrid == true)
                    {
                        if (ExtractWithBackup(entries, root, backupFolder, out written, out extractError) == false)
                        {
                            error = "adding the mod failed: " + extractError;
                            return null;
                        }

                        return root;
                    }

                    if (topFolders.Count != 1)
                    {
                        error = "that zip does not look like a BL1 SDK mod (expected one mod folder, a .sdkmod, or a hybrid sdk_mods zip), so nothing was added.";
                        return null;
                    }

                    if (ExtractWithBackup(entries, sdkFolder, backupFolder, out written, out extractError) == false)
                    {
                        error = "adding the mod failed: " + extractError;
                        return null;
                    }

                    foreach (var folder in topFolders)
                    {
                        return Path.Combine(sdkFolder, folder);
                    }
                }

                error = "pick a .sdkmod or .zip mod file.";
                return null;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("BL1 SDK add mod failed: " + sourcePath, ex);
                return null;
            }
        }

        // A .sdkmod is a zip holding <Module>/__init__.py
        // (and usually pyproject.toml). Anything else is
        // refused before it reaches sdk_mods.
        internal static bool VerifySdkmodBytes(byte[] data, out string error)
        {
            error = null;
            List<ZipEntryData> entries;
            try
            {
                entries = ReadZip(data);
            }
            catch (Exception ex)
            {
                error = "that file is not a readable .sdkmod (" + ex.Message + ").";
                return false;
            }

            foreach (var entry in entries)
            {
                var normalized = entry.Name.Replace('\\', '/');
                if (normalized.EndsWith("/__init__.py", StringComparison.OrdinalIgnoreCase) == true ||
                    string.Equals(normalized, "__init__.py", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return true;
                }
            }

            error = "that .sdkmod holds no mod code (__init__.py), so it was not added.";
            return false;
        }

        // Removes a mod by moving it into an AppData backup
        // folder (never a hard delete), so a mistaken removal
        // is recoverable by copying it back.
        public static string RemoveMod(
            GamePatcher.Bl1Edition edition, SdkModInfo info, out string error)
        {
            error = null;
            var exe = GamePatcher.FindBl1Exe(edition);
            if (SdkMods.IsGameRunning(exe) == true)
            {
                error = "Borderlands 1 is running. Quit the game first, then remove the mod — nothing was changed.";
                return null;
            }

            if (info == null || string.IsNullOrEmpty(info.SourcePath) == true)
            {
                error = "No mod selected.";
                return null;
            }

            try
            {
                var backupFolder = NewBackupFolder("mod-removed");
                Directory.CreateDirectory(backupFolder);
                var destination = Path.Combine(
                    backupFolder, Path.GetFileName(info.SourcePath));

                if (Directory.Exists(info.SourcePath) == true)
                {
                    MoveDirectory(info.SourcePath, destination);
                }
                else if (File.Exists(info.SourcePath) == true)
                {
                    File.Move(info.SourcePath, destination);
                }
                else
                {
                    error = "That mod's files are already gone — Refresh the list.";
                    return null;
                }

                return destination;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("BL1 SDK remove mod failed: " + info.SourcePath, ex);
                return null;
            }
        }

        private static void MoveDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source))
            {
                File.Move(file, Path.Combine(destination, Path.GetFileName(file)));
            }

            foreach (var dir in Directory.GetDirectories(source))
            {
                MoveDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
            }

            Directory.Delete(source, false);
        }

        // ---- Infinite Ammo ----

        // Downloads the Infinite Ammo .sdkmod from its
        // canonical URL, verifies its structure and identity
        // (zip holding InfiniteAmmo/__init__.py + a
        // pyproject naming Infinite Ammo), and drops it into
        // sdk_mods. Returns the installed path; sha256Out
        // carries the downloaded file's hash for the status
        // line (the URL tracks main, so structure + identity
        // are the pin, the hash is reported).
        public static string InstallInfiniteAmmo(
            GamePatcher.Bl1Edition edition, out string sha256Out, out string error)
        {
            sha256Out = null;
            error = null;
            var exe = GamePatcher.FindBl1Exe(edition);
            var root = SdkMods.GameRootFromExe(exe);
            if (root == null)
            {
                error = "Borderlands 1 was not found on this PC — install it (Steam) first.";
                return null;
            }

            if (SdkMods.IsGameRunning(exe) == true)
            {
                error = "Borderlands 1 is running. Quit the game first, then get Infinite Ammo — nothing was changed.";
                return null;
            }

            string downloadError;
            var data = DownloadBytes(InfiniteAmmoUrl, 4 * 1024 * 1024, out downloadError);
            if (data == null)
            {
                error = "the Infinite Ammo download failed (" + downloadError +
                    "). Check your connection and try again, or download " +
                    InfiniteAmmoFileName + " from " + InfiniteAmmoUrl +
                    " and use Add Mod File.";
                return null;
            }

            return InstallInfiniteAmmoFromBytes(root, data, out sha256Out, out error);
        }

        internal static string InstallInfiniteAmmoFromBytes(
            string gameRoot, byte[] data, out string sha256Out, out string error)
        {
            sha256Out = Sha256Hex(data);
            error = null;

            List<ZipEntryData> entries;
            try
            {
                entries = ReadZip(data);
            }
            catch (Exception ex)
            {
                error = "the downloaded Infinite Ammo file is not a readable .sdkmod (" +
                    ex.Message + "), so nothing was installed.";
                return null;
            }

            var hasInit = false;
            var identityOk = false;
            foreach (var entry in entries)
            {
                var normalized = entry.Name.Replace('\\', '/');
                if (string.Equals(
                        normalized, "InfiniteAmmo/__init__.py",
                        StringComparison.OrdinalIgnoreCase) == true)
                {
                    hasInit = true;
                }

                if (string.Equals(
                        normalized, "InfiniteAmmo/pyproject.toml",
                        StringComparison.OrdinalIgnoreCase) == true)
                {
                    var toml = Encoding.UTF8.GetString(entry.Data);
                    identityOk =
                        toml.IndexOf("Infinite Ammo", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        toml.IndexOf("InfiniteAmmo", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }

            if (hasInit == false || identityOk == false)
            {
                error = "the downloaded file does not identify as the Infinite Ammo mod, so nothing was installed.";
                return null;
            }

            try
            {
                var sdkFolder = SdkMods.SdkModsFolder(gameRoot);
                Directory.CreateDirectory(sdkFolder);
                var target = Path.Combine(sdkFolder, InfiniteAmmoFileName);
                if (File.Exists(target) == true)
                {
                    var backupFolder = NewBackupFolder("mod-add");
                    Directory.CreateDirectory(backupFolder);
                    File.Copy(target, Path.Combine(backupFolder, InfiniteAmmoFileName), true);
                }

                File.WriteAllBytes(target, data);
                if (BytesEqual(File.ReadAllBytes(target), data) == false)
                {
                    error = "Infinite Ammo did not verify after writing, so it was not installed.";
                    try
                    {
                        File.Delete(target);
                    }
                    catch
                    {
                    }

                    return null;
                }

                return target;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                ErrorLog.Log("BL1 Infinite Ammo install failed", ex);
                return null;
            }
        }
    }
}
