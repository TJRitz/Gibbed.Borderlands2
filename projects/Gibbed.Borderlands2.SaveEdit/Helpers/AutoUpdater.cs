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

// Added 2026-11-29 (TJRitz fork): the auto updater. It asks the GitHub
// Releases API for the latest release, compares its tag (v1.0, v1.1, ...)
// against AppInfo.EffectiveVersion (the bumped constant, or the version
// in the exe's own file name when that is higher — see AppInfo), and if
// a newer release exists it
// downloads the release exe and swaps it in with a small batch file — a
// running exe cannot replace itself, so the batch file does the swap
// after the app exits, then restarts the new exe. Only the exe is ever
// replaced; saves and settings are never touched. Every method here
// swallows its failures and reports null/false instead of throwing, so a
// missing network or a bad download can never crash the editor.

using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;

namespace Gibbed.Borderlands2.SaveEdit
{
    public static class AutoUpdater
    {
        public const string LatestReleaseUrl =
            "https://api.github.com/repos/TJRitz/Gibbed.Borderlands2/releases/latest";

        // The exe attached to every release by .github/workflows/build.yml.
        // From v1.1 on the release asset carries the hyphenated name, so
        // GitHub never mangles it; the exe file itself keeps its spaced
        // name (the updater downloads to a temp file and swaps it in).
        public const string ExeAssetNameHyphenated = "TJ-Ritzs-Borderlands-2-Save-Editor.exe";
        public const string ExeAssetName = "TJ Ritzs Borderlands 2 Save Editor.exe";
        // GitHub replaces spaces with dots in release asset names on every
        // upload path (web UI, API, gh CLI), so older releases (v1.0)
        // carry this dotted name instead.
        public const string ExeAssetNameDotted = "TJ.Ritzs.Borderlands.2.Save.Editor.exe";

        // Phase 1 rename bridge: the editor is now "TJ Ritz's
        // Borderlands Save Editor" (no "2" — it edits more than
        // one game). Releases ship the exe under BOTH names: the
        // old-name asset is what updaters in already-shipped
        // builds look for, the new-name asset is the going-
        // forward name. This build accepts all six spellings so
        // it can update from any release, and the old names stay
        // accepted forever so no install is ever stranded.
        public const string ExeAssetNameHyphenatedNew = "TJ-Ritzs-Borderlands-Save-Editor.exe";
        public const string ExeAssetNameNew = "TJ Ritzs Borderlands Save Editor.exe";
        public const string ExeAssetNameDottedNew = "TJ.Ritzs.Borderlands.Save.Editor.exe";

        public sealed class UpdateInfo
        {
            // The release tag as GitHub reports it, e.g. "v1.1".
            public string Tag { get; set; }

            // Direct download link for the exe asset of that release.
            public string DownloadUrl { get; set; }
        }

        // Asks GitHub for the latest release. Returns its tag and the exe
        // download link, or null when there is no release yet, no network,
        // or anything else goes wrong. Never throws.
        public static UpdateInfo CheckForUpdate()
        {
            try
            {
                EnableTls12();

                var request = (HttpWebRequest)WebRequest.Create(LatestReleaseUrl);
                request.UserAgent = "TJRitz-Borderlands2-SaveEdit";
                request.Accept = "application/vnd.github.v3+json";
                request.Timeout = 10000;

                string json;
                using (var response = (HttpWebResponse)request.GetResponse())
                using (var stream = response.GetResponseStream())
                using (var reader = new StreamReader(stream))
                {
                    json = reader.ReadToEnd();
                }

                var root = JsonParser.Parse(json) as JsonObject;
                if (root == null)
                {
                    return null;
                }

                string tag = GetString(root, "tag_name");
                if (string.IsNullOrEmpty(tag) == true)
                {
                    return null;
                }

                JsonValue assetsValue;
                if (root.TryGetValue("assets", out assetsValue) == false)
                {
                    return null;
                }

                var assets = assetsValue as JsonArray;
                if (assets == null)
                {
                    return null;
                }

                foreach (var assetValue in assets.Items)
                {
                    var asset = assetValue as JsonObject;
                    if (asset == null)
                    {
                        continue;
                    }

                    string name = GetString(asset, "name");
                    if (name != ExeAssetNameHyphenated &&
                        name != ExeAssetName &&
                        name != ExeAssetNameDotted &&
                        name != ExeAssetNameHyphenatedNew &&
                        name != ExeAssetNameNew &&
                        name != ExeAssetNameDottedNew)
                    {
                        continue;
                    }

                    string downloadUrl = GetString(asset, "browser_download_url");
                    if (string.IsNullOrEmpty(downloadUrl) == true)
                    {
                        return null;
                    }

                    return new UpdateInfo
                    {
                        Tag = tag,
                        DownloadUrl = downloadUrl,
                    };
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        // True when the tag names a version newer than the running build.
        // "1.0.0" against tag "v1.0" is NOT newer; "v1.0.1" and "v2.0"
        // are. A longer version only counts as newer when its extra parts
        // are non-zero ("v1.0.0.1" is newer, "v1.0.0.0" is not).
        public static bool IsNewer(string latestTag)
        {
            int[] latest = ParseVersionParts(latestTag);
            int[] current = ParseVersionParts(AppInfo.EffectiveVersion);
            if (latest == null || current == null)
            {
                return false;
            }

            int count = Math.Max(latest.Length, current.Length);
            for (int i = 0; i < count; i++)
            {
                int latestPart = i < latest.Length ? latest[i] : 0;
                int currentPart = i < current.Length ? current[i] : 0;
                if (latestPart > currentPart)
                {
                    return true;
                }
                if (latestPart < currentPart)
                {
                    return false;
                }
            }

            return false;
        }

        // The tag without its leading "v", for display: "v1.1" -> "1.1".
        public static string DisplayVersion(string tag)
        {
            if (string.IsNullOrEmpty(tag) == true)
            {
                return string.Empty;
            }

            return tag.StartsWith("v") == true ? tag.Substring(1) : tag;
        }

        // Downloads the new exe next to the running one, writes a small
        // batch file that swaps it in after the app exits and restarts it,
        // then starts that batch file. Returns true when the download and
        // the batch file are ready; the caller must exit the app right
        // after a true result so the swap can happen. Returns false (and
        // never throws) when the download or the file work fails.
        public static bool DownloadAndInstall(string downloadUrl, string newVersion)
        {
            try
            {
                EnableTls12();

                if (string.IsNullOrEmpty(downloadUrl) == true ||
                    downloadUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == false)
                {
                    return false;
                }

                var entryAssembly = Assembly.GetEntryAssembly();
                string exePath = entryAssembly != null
                    ? entryAssembly.Location
                    : Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(exePath) == true)
                {
                    return false;
                }

                string folder = Path.GetDirectoryName(exePath);
                if (string.IsNullOrEmpty(folder) == true)
                {
                    return false;
                }

                string newExePath = Path.Combine(folder, "SaveEdit.new.exe");

                // The batch file lives in %TEMP%, not the app
                // folder (2026-12-03): after the swap it renames
                // the app folder to the new version when the
                // folder follows our release naming
                // (TJ-Ritzs-Borderlands-Save-Editor-vX.Y.Z), so
                // the folder stops claiming an old version
                // forever (Terry's 1.0.9 sat in a v1.0.4 folder).
                // A batch file cannot reliably keep running
                // from inside a folder being renamed, hence TEMP.
                string batPath = Path.Combine(
                    Path.GetTempPath(), "tj-saveedit-update.bat");

                if (File.Exists(newExePath) == true)
                {
                    File.Delete(newExePath);
                }
                if (File.Exists(batPath) == true)
                {
                    File.Delete(batPath);
                }

                using (var client = new WebClient())
                {
                    client.DownloadFile(downloadUrl, newExePath);
                }

                var downloaded = new FileInfo(newExePath);
                if (downloaded.Exists == false || downloaded.Length == 0)
                {
                    return false;
                }

                // Rename the install folder and the exe file to
                // the new version (2026-12-03): the folder only
                // when it follows our release naming, the exe
                // only when it carries our name — folders and
                // files the user named themselves are never
                // touched, and existing targets are never
                // clobbered. Any rename that fails falls back
                // to launching the old path.
                string renameLines = BuildRenameLines(exePath, folder, newVersion);

                // The app is still running, so it cannot overwrite its own
                // exe. The batch file waits a couple of seconds for the app
                // to exit, retries the move until it works, renames the
                // folder and exe to the new version, starts the new exe,
                // then deletes itself.
                // Step out of the install folder first: the batch
                // inherits the editor's working directory, and
                // Windows will not rename the folder a process
                // is standing in (the exe rename worked, the
                // folder rename silently failed — Terry's
                // 1.0.12 test, 2026-12-03).
                string bat = "@echo off\r\n" +
                    "cd /d \"%TEMP%\"\r\n" +
                    "set tries=0\r\n" +
                    ":wait\r\n" +
                    "ping -n 3 127.0.0.1 >nul\r\n" +
                    string.Format("move /Y \"{0}\" \"{1}\" >nul\r\n", newExePath, exePath) +
                    string.Format("if not exist \"{0}\" goto swapped\r\n", newExePath) +
                    "set /a tries=tries+1\r\n" +
                    "if %tries% lss 10 goto wait\r\n" +
                    ":swapped\r\n" +
                    renameLines +
                    "start \"\" \"%launch%\"\r\n" +
                    "(goto) 2>nul & del \"%~f0\"\r\n";
                File.WriteAllText(batPath, bat, Encoding.Default);

                var start = new ProcessStartInfo(batPath);
                start.WorkingDirectory = Path.GetTempPath();
                start.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(start);
                return true;
            }
            catch
            {
                return false;
            }
        }

        // The exe file name for a version (2026-12-03, Terry's
        // ask): the exe carries its version like the folder
        // does, so what you are running is obvious from the
        // file name alone.
        private static string CanonicalExeName(string version)
        {
            return "TJ Ritzs Borderlands Save Editor v" + version + ".exe";
        }

        private static bool IsVersionText(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return false;
            }

            foreach (char ch in text)
            {
                if (char.IsDigit(ch) == false && ch != '.')
                {
                    return false;
                }
            }

            return true;
        }

        // Batch lines that rename the exe file and the install
        // folder to the given version, then set %launch% to the
        // best path that exists afterwards. Candidates are
        // tested least-preferred first so the last match wins:
        // old exe path, renamed exe, renamed folder with old
        // exe name, renamed folder with renamed exe. Renames
        // only happen when the current names follow our
        // patterns and the targets are free.
        // Installed copies (2026-12-03): the Inno Setup
        // installer drops unins000.exe beside the editor.
        // Installed copies must never rename their folder or
        // exe — shortcuts and the uninstall entry point at
        // those exact paths. The update swap itself (same
        // file name, per-user folder) keeps working.
        private static bool IsInstalledCopy(string folder)
        {
            try
            {
                return string.IsNullOrEmpty(folder) == false &&
                       File.Exists(Path.Combine(folder, "unins000.exe")) == true;
            }
            catch
            {
                return false;
            }
        }

        private static string BuildRenameLines(
            string exePath, string folder, string version)
        {
            var lines = new System.Text.StringBuilder();
            lines.Append(string.Format("set \"launch={0}\"\r\n", exePath));

            if (IsInstalledCopy(folder) == true)
            {
                return lines.ToString();
            }

            if (IsVersionText(version) == false)
            {
                return lines.ToString();
            }

            string exeName = Path.GetFileName(exePath);
            string canonicalName = CanonicalExeName(version);
            string canonicalPath = Path.Combine(folder, canonicalName);
            bool renameExe =
                exeName != null &&
                exeName.StartsWith(
                    "TJ Ritzs Borderlands Save Editor",
                    StringComparison.OrdinalIgnoreCase) == true &&
                string.Equals(exeName, canonicalName, StringComparison.OrdinalIgnoreCase) == false &&
                File.Exists(canonicalPath) == false;

            string folderName = Path.GetFileName(folder);
            string parentFolder = Path.GetDirectoryName(folder);
            const string folderPrefix = "TJ-Ritzs-Borderlands-Save-Editor-v";
            const string spacedBase = "TJ Ritzs Borderlands Save Editor";
            string newFolderName = null;
            string newFolderPath = null;
            if (string.IsNullOrEmpty(parentFolder) == false && folderName != null)
            {
                string candidate = null;
                if (folderName.StartsWith(folderPrefix, StringComparison.OrdinalIgnoreCase) == true &&
                    IsVersionText(folderName.Substring(folderPrefix.Length)) == true)
                {
                    candidate = folderPrefix + version;
                }
                else if (string.Equals(folderName, spacedBase, StringComparison.OrdinalIgnoreCase) == true ||
                         (folderName.StartsWith(spacedBase + " v", StringComparison.OrdinalIgnoreCase) == true &&
                          IsVersionText(folderName.Substring(spacedBase.Length + 2)) == true))
                {
                    // Terry's own install folder (2026-12-03):
                    // spaced name, no version at all — the
                    // hyphenated-only pattern never matched it,
                    // so the folder rename silently skipped.
                    candidate = spacedBase + " v" + version;
                }

                if (candidate != null &&
                    string.Equals(candidate, folderName, StringComparison.OrdinalIgnoreCase) == false &&
                    Directory.Exists(Path.Combine(parentFolder, candidate)) == false)
                {
                    newFolderName = candidate;
                    newFolderPath = Path.Combine(parentFolder, candidate);
                }
            }

            if (renameExe == true)
            {
                lines.Append(string.Format(
                    "ren \"{0}\" \"{1}\" 2>nul\r\n", exePath, canonicalName));
                lines.Append(string.Format(
                    "if exist \"{0}\" set \"launch={0}\"\r\n", canonicalPath));
            }

            if (newFolderName != null)
            {
                lines.Append(string.Format(
                    "ren \"{0}\" \"{1}\" 2>nul\r\n", folder, newFolderName));
                lines.Append(string.Format(
                    "if exist \"{0}\" set \"launch={0}\"\r\n",
                    Path.Combine(newFolderPath, exeName)));
                lines.Append(string.Format(
                    "if exist \"{0}\" set \"launch={0}\"\r\n",
                    Path.Combine(newFolderPath, canonicalName)));
            }

            return lines.ToString();
        }

        // Startup self-heal (2026-12-03): the folder/exe rename
        // only fires when the version performing an update
        // already carries the rename code, so installs updated
        // by older builds keep stale names forever (Terry's
        // v1.0.4 folder survived two updates). On launch, if
        // the folder or exe name does not match the running
        // version, a temp batch file renames them and
        // relaunches; the caller then exits. A per-version
        // marker in %TEMP% keeps a persistently failing rename
        // from relaunching on every start. Returns true when
        // the heal batch was started (caller must exit).
        public static bool TrySelfHealInstallNames()
        {
            try
            {
                var entryAssembly = Assembly.GetEntryAssembly();
                string exePath = entryAssembly != null
                    ? entryAssembly.Location
                    : Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(exePath) == true)
                {
                    return false;
                }

                string folder = Path.GetDirectoryName(exePath);
                if (string.IsNullOrEmpty(folder) == true)
                {
                    return false;
                }

                string version = AppInfo.EffectiveVersion;
                string renameLines = BuildRenameLines(exePath, folder, version);
                if (renameLines.Contains("ren \"") == false)
                {
                    return false;
                }

                string marker = Path.Combine(
                    Path.GetTempPath(), "tj-saveedit-heal-" + version + ".done");
                if (File.Exists(marker) == true)
                {
                    return false;
                }

                File.WriteAllText(marker, "1");

                string batPath = Path.Combine(
                    Path.GetTempPath(), "tj-saveedit-heal.bat");
                // The rename lines run inside the retry loop:
                // the first pass may race the app's exit (a
                // running exe cannot be renamed), and re-running
                // them is harmless once a rename has landed.
                // Step out of the install folder first: the batch
                // inherits the editor's working directory, and
                // Windows will not rename the folder a process
                // is standing in (the exe rename worked, the
                // folder rename silently failed — Terry's
                // 1.0.12 test, 2026-12-03).
                string bat = "@echo off\r\n" +
                    "cd /d \"%TEMP%\"\r\n" +
                    "set tries=0\r\n" +
                    ":wait\r\n" +
                    "ping -n 3 127.0.0.1 >nul\r\n" +
                    renameLines +
                    "if exist \"%launch%\" goto launchit\r\n" +
                    "set /a tries=tries+1\r\n" +
                    "if %tries% lss 10 goto wait\r\n" +
                    ":launchit\r\n" +
                    "start \"\" \"%launch%\"\r\n" +
                    "(goto) 2>nul & del \"%~f0\"\r\n";
                File.WriteAllText(batPath, bat, Encoding.Default);

                var start = new ProcessStartInfo(batPath);
                start.WorkingDirectory = Path.GetTempPath();
                start.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(start);
                return true;
            }
            catch
            {
                return false;
            }
        }

        // GitHub requires TLS 1.2 or newer, but this app targets
        // .NET Framework 4.0, whose default protocols stop at TLS 1.1 —
        // every update check died in the handshake ("Could not check
        // for updates", caught by TJ's own 1.0.2 test, 2026-12-03).
        // Tls12 has no enum member on net40, so it goes in by its
        // numeric value (3072). The runtime on modern Windows is
        // 4.8, which honors it.
        private static void EnableTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol =
                    ServicePointManager.SecurityProtocol | (SecurityProtocolType)3072;
            }
            catch
            {
                // Never let protocol setup break the update check.
            }
        }

        private static string GetString(JsonObject obj, string name)
        {
            JsonValue value;
            if (obj.TryGetValue(name, out value) == false)
            {
                return null;
            }

            var str = value as JsonString;
            return str != null ? str.Value : null;
        }

        // "v1.2.3" -> { 1, 2, 3 }. Returns null when the text is not a
        // plain dotted version number.
        private static int[] ParseVersionParts(string version)
        {
            if (string.IsNullOrEmpty(version) == true)
            {
                return null;
            }

            if (version.StartsWith("v") == true)
            {
                version = version.Substring(1);
            }

            string[] pieces = version.Split('.');
            var parts = new int[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                int part;
                if (int.TryParse(pieces[i], out part) == false)
                {
                    return null;
                }
                parts[i] = part;
            }

            return parts;
        }
    }
}
