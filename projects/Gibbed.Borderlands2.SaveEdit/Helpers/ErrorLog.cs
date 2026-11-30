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

// Added 2026-11-29 (TJRitz fork): crash/error logging. If the app
// crashes or anything errors out, an entry is written to error-log.txt
// next to the exe, so the user can send that file to Aurora and she can
// read it and fix the problem.

using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace Gibbed.Borderlands2.SaveEdit
{
    /// <summary>
    /// Writes crash and error entries to error-log.txt next to the exe.
    /// Logging can never crash the app: every write is wrapped in
    /// try/catch and fails silently if the file cannot be written.
    /// </summary>
    public static class ErrorLog
    {
        private static readonly object _Lock = new object();
        private static bool _Setup;

        /// <summary>
        /// The full path of the log file: logs/error-log.txt next to the exe.
        /// </summary>
        public static string LogPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs", "error-log.txt"); }
        }

        /// <summary>
        /// Hooks the unhandled-exception events so crashes are logged.
        /// Call once at startup, before anything else runs.
        /// </summary>
        public static void Setup()
        {
            try
            {
                if (_Setup == true)
                {
                    return;
                }
                _Setup = true;

                AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

                if (Application.Current != null)
                {
                    Application.Current.DispatcherUnhandledException += OnDispatcherUnhandledException;
                }
            }
            catch
            {
                // Logging must never break startup.
            }
        }

        /// <summary>
        /// Logs a non-fatal error. Call from anywhere; a null exception
        /// just logs the message on its own.
        /// </summary>
        public static void Log(string message, Exception ex)
        {
            try
            {
                WriteEntry("ERROR", message, ex);
            }
            catch
            {
                // Logging must never throw.
            }
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            try
            {
                WriteEntry("FATAL", "Unhandled exception (non-UI thread)", e.ExceptionObject as Exception);
            }
            catch
            {
                // Logging must never throw.
            }

            // Do not swallow it: after this event the runtime exits.
        }

        private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            try
            {
                WriteEntry("FATAL", "Unhandled exception (UI thread)", e.Exception);
            }
            catch
            {
                // Logging must never throw.
            }

            // Do NOT set e.Handled = true: the app is in a broken state
            // and should exit. Caliburn's bootstrapper shows the error
            // dialog and shuts the app down.
        }

        private static void WriteEntry(string kind, string message, Exception ex)
        {
            var sb = new StringBuilder();
            sb.AppendLine("------------------------------------------------------------");
            sb.AppendLine(string.Format("[{0}] {1} - Borderlands 2 Save Editor v1.0",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), kind));

            if (string.IsNullOrEmpty(message) == false)
            {
                sb.AppendLine("Message: " + message);
            }

            if (ex != null)
            {
                sb.AppendLine("Exception: " + ex.GetType().FullName);
                sb.AppendLine("Details: " + ex.Message);
                if (string.IsNullOrEmpty(ex.StackTrace) == false)
                {
                    sb.AppendLine("Stack trace:");
                    sb.AppendLine(ex.StackTrace);
                }
            }

            sb.AppendLine();

            lock (_Lock)
            {
                try
                {
                    var logPath = LogPath;
                    var logDir = Path.GetDirectoryName(logPath);
                    if (string.IsNullOrEmpty(logDir) == false)
                    {
                        Directory.CreateDirectory(logDir);
                    }

                    // One-time move: an error-log.txt left next to the exe by
                    // an older version joins the new logs folder instead of
                    // being orphaned.
                    var oldPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error-log.txt");
                    if (File.Exists(oldPath) == true && File.Exists(logPath) == false)
                    {
                        File.Move(oldPath, logPath);
                    }

                    File.AppendAllText(logPath, sb.ToString());
                }
                catch
                {
                    // If the log cannot be written, fail silently.
                }
            }
        }
    }
}
