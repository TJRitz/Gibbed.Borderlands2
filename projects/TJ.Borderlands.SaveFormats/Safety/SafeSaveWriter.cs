/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.IO;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>
    /// The "never corrupt a save" write path:
    /// 1. serialize to a temp file beside the original;
    /// 2. re-read and re-parse the temp file, comparing it
    ///    against the intended bytes (round-trip identity);
    /// 3. verify checksums/blocks via the caller's verifier;
    /// 4. copy the current original to a timestamped backup;
    /// 5. atomically replace the original (same-volume rename).
    /// Any failure before step 5 leaves the original untouched
    /// and removes the temp file.
    /// </summary>
    public static class SafeSaveWriter
    {
        public const int DefaultBackupsToKeep = 10;

        /// <summary>
        /// Test-only fault injection: when set, invoked with the
        /// temp path after the temp file is written and before it
        /// is verified, letting the harness simulate corruption
        /// and crashes. Never set in production paths.
        /// </summary>
        public static Action<string> FaultHookForTests;

        public static void WriteSave(
            string path, byte[] newBytes,
            Action<byte[]> verifySerialized,
            int backupsToKeep = DefaultBackupsToKeep)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                throw new ArgumentException("path is empty", nameof(path));
            }
            if (newBytes == null)
            {
                throw new ArgumentNullException(nameof(newBytes));
            }
            if (verifySerialized == null)
            {
                throw new ArgumentNullException(nameof(verifySerialized));
            }

            string directory = Path.GetDirectoryName(Path.GetFullPath(path));
            string tempPath = Path.Combine(
                directory,
                Path.GetFileName(path) + ".tjtmp-" + Guid.NewGuid().ToString("N"));

            try
            {
                File.WriteAllBytes(tempPath, newBytes);

                if (FaultHookForTests != null)
                {
                    FaultHookForTests(tempPath);
                }

                // Re-read what actually landed on disk and prove it
                // is the intended save before touching the original.
                var landed = File.ReadAllBytes(tempPath);
                if (ByteArrayExtensions.BytesEqual(landed, newBytes) == false)
                {
                    throw new SaveCorruptionException(
                        "the written temp file does not match the intended save; " +
                        "the original was left untouched");
                }
                verifySerialized(landed);

                if (File.Exists(path) == true)
                {
                    string backupPath = MakeBackupPath(path);
                    File.Copy(path, backupPath, false);
                    PruneBackups(path, backupsToKeep);
                    File.Replace(tempPath, path, null);
                }
                else
                {
                    File.Move(tempPath, path);
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath) == true)
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // A leftover temp file is harmless; the original
                    // is what matters.
                }
            }
        }

        private static string MakeBackupPath(string path)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string candidate = path + ".tjbackup-" + stamp;
            int counter = 1;
            while (File.Exists(candidate) == true)
            {
                candidate = path + ".tjbackup-" + stamp + "-" + counter;
                counter++;
            }
            return candidate;
        }

        private static void PruneBackups(string path, int backupsToKeep)
        {
            if (backupsToKeep < 0)
            {
                return;
            }
            string directory = Path.GetDirectoryName(Path.GetFullPath(path));
            string pattern = Path.GetFileName(path) + ".tjbackup-*";
            var backups = Directory.GetFiles(directory, pattern);
            if (backups.Length <= backupsToKeep)
            {
                return;
            }
            Array.Sort(backups, StringComparer.Ordinal);
            int remove = backups.Length - backupsToKeep;
            for (int i = 0; i < remove; i++)
            {
                try
                {
                    File.Delete(backups[i]);
                }
                catch
                {
                    // Pruning is housekeeping; never fail a save over it.
                }
            }
        }
    }
}
