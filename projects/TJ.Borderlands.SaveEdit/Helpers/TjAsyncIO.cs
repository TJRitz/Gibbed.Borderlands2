/* Copyright (c) 2026 TJ Ritz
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

// TJ async file IO: the responsiveness layer for work that can
// stall the UI thread (folder discovery, cache reads/writes).
// Save describing stays on the UI thread in small chunks because
// it consults the active game's data set; only pure file-system
// work moves to background tasks here.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TJ.Borderlands.SaveEdit
{
    internal static class TjAsyncIO
    {
        internal static async Task<byte[]> ReadAllBytesAsync(
            string path, CancellationToken cancellationToken)
        {
            using (var stream = new FileStream(
                path, FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var bytes = new byte[stream.Length];
                var offset = 0;
                while (offset < bytes.Length)
                {
                    var read = await stream.ReadAsync(
                        bytes, offset, bytes.Length - offset, cancellationToken)
                        .ConfigureAwait(false);
                    if (read == 0)
                    {
                        break;
                    }
                    offset += read;
                }
                if (offset != bytes.Length)
                {
                    Array.Resize(ref bytes, offset);
                }
                return bytes;
            }
        }

        // Writes beside the target first, then swaps, so a crash
        // or cancel never leaves a half-written file at the real
        // path. Used for caches and settings-shaped files; save
        // writes keep their own backup-first serialized path.
        internal static async Task WriteAllBytesAtomicAsync(
            string path, byte[] bytes, CancellationToken cancellationToken)
        {
            var directory = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(directory) == false)
            {
                Directory.CreateDirectory(directory);
            }
            var tempPath = path + ".tjtmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var stream = new FileStream(
                    tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    81920, FileOptions.Asynchronous | FileOptions.WriteThrough))
                {
                    await stream.WriteAsync(bytes, 0, bytes.Length, cancellationToken)
                        .ConfigureAwait(false);
                    await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                }
                cancellationToken.ThrowIfCancellationRequested();
                if (File.Exists(path) == true)
                {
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
                    // A stranded temp file is litter, never fatal.
                }
            }
        }

        // The synchronous twin for settings-shaped files: write
        // a temp file beside the target, flush it, then swap
        // it in with File.Replace, keeping the replaced bytes
        // as path + ".bak". A crash or failure mid-write can
        // never leave a half-written settings file at the real
        // path, and the previous good copy survives as the
        // backup. Throws on failure — the caller logs it; a
        // settings write must never fail silently again.
        internal static void WriteAllTextAtomicWithBackup(
            string path, string text, System.Text.Encoding encoding)
        {
            var directory = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(directory) == false)
            {
                Directory.CreateDirectory(directory);
            }
            var tempPath = path + ".tjtmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var stream = new FileStream(
                    tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    81920, FileOptions.WriteThrough))
                using (var writer = new StreamWriter(stream, encoding))
                {
                    writer.Write(text);
                    writer.Flush();
                    stream.Flush();
                }

                if (File.Exists(path) == true)
                {
                    var backupPath = path + ".bak";
                    try
                    {
                        if (File.Exists(backupPath) == true)
                        {
                            File.Delete(backupPath);
                        }
                    }
                    catch
                    {
                        // A stuck old backup must not block the
                        // write; the swap below picks a fresh
                        // backup name instead.
                    }
                    if (File.Exists(backupPath) == true)
                    {
                        backupPath = path + ".bak-" + Guid.NewGuid().ToString("N");
                    }
                    File.Replace(tempPath, path, backupPath);
                }
                else
                {
                    File.Move(tempPath, path);
                }
                tempPath = null;
            }
            finally
            {
                try
                {
                    if (tempPath != null && File.Exists(tempPath) == true)
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // A stranded temp file is litter, never fatal.
                }
            }
        }

        // Keeps a copy of a file that failed to load, beside
        // the original, so a corrupt settings file is evidence
        // instead of something the next save silently writes
        // over. Returns the preserved copy's path. Throws on
        // failure — the caller logs it.
        internal static string PreserveCorruptCopy(string path)
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var copyPath = path + ".corrupt-" + stamp;
            for (int i = 1; File.Exists(copyPath) == true; i++)
            {
                copyPath = path + ".corrupt-" + stamp + "-" + i;
            }
            File.Copy(path, copyPath);
            return copyPath;
        }

        internal static Task<T> RunBackgroundAsync<T>(
            Func<T> work, CancellationToken cancellationToken)
        {
            return Task.Run(
                () =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return work();
                },
                cancellationToken);
        }
    }
}
