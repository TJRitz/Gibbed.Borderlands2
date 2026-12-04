// Added 2026-12-01 (TJRitz fork, v1.1): settings, logs and backups
// live in %APPDATA%\TJ Ritzs Borderlands Save Editor\ so they
// survive updates. Before this they sat next to the exe, and
// deleting the extracted folder for a new version wiped all three.
//
// Migration is one-time and copy-only: when the new file/folder is
// missing and the old next-to-the-exe one exists, the old content is
// copied across. Nothing is overwritten and nothing is deleted, so a
// failed or partial migration can never lose the originals. If
// %APPDATA% is unavailable or unwritable, every path falls back to
// the old next-to-the-exe location and the editor behaves exactly
// like v1.0.

using System;
using System.IO;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class AppPaths
    {
        // Phase 1 rename: the data folder follows the new name.
        // The old folder (v1.0/v1.1) is migrated copy-if-absent
        // on first use — settings, logs, backups, the community
        // catalog cache and game backups all come across, and
        // nothing in the old folder is deleted.
        private const string _FolderName = "TJ Ritzs Borderlands Save Editor";
        private const string _LegacyFolderName = "TJ Ritzs Borderlands 2 Save Editor";

        private static bool _LegacyMigrated;

        private static void MigrateFromLegacyFolder(string newFolder)
        {
            if (_LegacyMigrated == true || newFolder == null)
            {
                return;
            }

            _LegacyMigrated = true;
            try
            {
                var appData = Environment.GetFolderPath(
                    Environment.SpecialFolder.ApplicationData);
                if (string.IsNullOrEmpty(appData) == true)
                {
                    return;
                }

                var legacyFolder = Path.Combine(appData, _LegacyFolderName);
                if (Directory.Exists(legacyFolder) == false)
                {
                    return;
                }

                CopyTreeIfAbsent(legacyFolder, newFolder);
            }
            catch
            {
                // A failed legacy migration must never break the
                // editor: the exe-folder fallbacks below still run.
            }
        }

        private static void CopyTreeIfAbsent(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source))
            {
                var target = Path.Combine(destination, Path.GetFileName(file));
                if (File.Exists(target) == false)
                {
                    File.Copy(file, target);
                }
            }

            foreach (var folder in Directory.GetDirectories(source))
            {
                CopyTreeIfAbsent(
                    folder,
                    Path.Combine(destination, Path.GetFileName(folder)));
            }
        }
        private const string _SettingsFileName = "SaveEdit.settings.json";

        private static bool _BackupsMigrated;

        private static string ExeFolder
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        // Public face of DataFolder for the Settings "your
        // files" card (2026-12-03): where settings, logs and
        // backups live, so the editor can say it out loud
        // instead of leaving it buried in old patch notes.
        public static string AppDataFolder
        {
            get { return DataFolder; }
        }

        public static string InstallFolder
        {
            get { return ExeFolder; }
        }

        // The %APPDATA% data folder, or null when it cannot be used
        // (no ApplicationData folder, or creating ours fails).
        private static string DataFolder
        {
            get
            {
                try
                {
                    var appData = Environment.GetFolderPath(
                        Environment.SpecialFolder.ApplicationData);
                    if (string.IsNullOrEmpty(appData) == true)
                    {
                        return null;
                    }

                    var folder = Path.Combine(appData, _FolderName);
                    Directory.CreateDirectory(folder);
                    MigrateFromLegacyFolder(folder);
                    return folder;
                }
                catch
                {
                    return null;
                }
            }
        }

        // SaveEdit.settings.json in the data folder. One-time
        // migration: an old next-to-the-exe settings file is copied
        // across only when the new one does not exist yet, so a
        // newer %APPDATA% file is never overwritten.
        public static string SettingsPath
        {
            get
            {
                var oldPath = Path.Combine(ExeFolder, _SettingsFileName);
                var folder = DataFolder;
                if (folder == null)
                {
                    return oldPath;
                }

                var newPath = Path.Combine(folder, _SettingsFileName);
                try
                {
                    if (File.Exists(newPath) == false &&
                        File.Exists(oldPath) == true)
                    {
                        File.Copy(oldPath, newPath);
                    }
                }
                catch
                {
                    // Migration failed: keep using the old file rather
                    // than starting from defaults.
                    return oldPath;
                }

                return newPath;
            }
        }

        // logs/error-log.txt in the data folder. Migrates the v1.0
        // locations (logs/error-log.txt next to the exe, and the
        // even older error-log.txt next to the exe) copy-if-absent.
        public static string LogFilePath
        {
            get
            {
                var folder = DataFolder;
                if (folder == null)
                {
                    return Path.Combine(ExeFolder, "logs", "error-log.txt");
                }

                var newPath = Path.Combine(folder, "logs", "error-log.txt");
                try
                {
                    if (File.Exists(newPath) == false)
                    {
                        var legacyPaths = new[]
                        {
                            Path.Combine(ExeFolder, "logs", "error-log.txt"),
                            Path.Combine(ExeFolder, "error-log.txt"),
                        };
                        foreach (var legacy in legacyPaths)
                        {
                            if (File.Exists(legacy) == true)
                            {
                                Directory.CreateDirectory(
                                    Path.GetDirectoryName(newPath));
                                File.Copy(legacy, newPath);
                                break;
                            }
                        }
                    }
                }
                catch
                {
                    // A failed log migration must never break logging:
                    // the new path is still returned and the next
                    // write creates the file.
                }

                return newPath;
            }
        }

        // The backups folder in the data folder. One-time migration
        // copies every old next-to-the-exe backup across, skipping
        // any name that already exists in the new folder.
        public static string BackupsFolder
        {
            get
            {
                var oldFolder = Path.Combine(ExeFolder, "backups");
                var folder = DataFolder;
                if (folder == null)
                {
                    return oldFolder;
                }

                var newFolder = Path.Combine(folder, "backups");
                try
                {
                    Directory.CreateDirectory(newFolder);
                    if (_BackupsMigrated == false)
                    {
                        _BackupsMigrated = true;
                        if (Directory.Exists(oldFolder) == true)
                        {
                            foreach (var oldFile in Directory.GetFiles(oldFolder))
                            {
                                var newFile = Path.Combine(
                                    newFolder,
                                    Path.GetFileName(oldFile));
                                if (File.Exists(newFile) == false)
                                {
                                    File.Copy(oldFile, newFile);
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // Migration trouble: fall back to the old folder
                    // so backups keep working like v1.0.
                    return oldFolder;
                }

                return newFolder;
            }
        }

        // Added 2026-12-01: the community Custom Items catalog
        // cache (items.json from the Borderlands2-Custom-Items
        // repo) and its screenshots, in the data folder. Null when
        // no folder can be used — the catalog then runs on the
        // built-in entries alone.
        public static string CommunityItemsCachePath
        {
            get
            {
                var folder = DataFolder;
                return folder == null
                    ? null
                    : Path.Combine(folder, "community-items.json");
            }
        }

        public static string CommunityScreenshotsFolder
        {
            get
            {
                var folder = DataFolder;
                if (folder == null)
                {
                    return null;
                }

                try
                {
                    var path = Path.Combine(folder, "community-screenshots");
                    Directory.CreateDirectory(path);
                    return path;
                }
                catch
                {
                    return null;
                }
            }
        }

        // Added 2026-12-01: second copies of the Borderlands2.exe
        // backups made by Game Patches (Settings), in the data
        // folder. The main backup sits next to the game exe; this
        // one survives even if the game folder is cleaned out.
        // Null when no folder can be used — Game Patches then
        // relies on the next-to-the-exe backup alone.
        public static string GameBackupsFolder
        {
            get
            {
                var folder = DataFolder;
                if (folder == null)
                {
                    return null;
                }

                try
                {
                    var path = Path.Combine(folder, "game-backups");
                    Directory.CreateDirectory(path);
                    return path;
                }
                catch
                {
                    return null;
                }
            }
        }
    }
}
