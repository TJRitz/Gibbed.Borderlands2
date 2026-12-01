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
        /// The full path of the log file: logs/error-log.txt in the
        /// %APPDATA% data folder (v1.1; AppPaths migrates the old
        /// next-to-the-exe log across and falls back to it when
        /// %APPDATA% is unusable).
        /// </summary>
        public static string LogPath
        {
            get { return AppPaths.LogFilePath; }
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
            sb.AppendLine(string.Format("[{0}] {1} - TJ Ritz's Borderlands Save Editor v" + AppInfo.CurrentVersion,
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), kind));

            if (string.IsNullOrEmpty(message) == false)
            {
                sb.AppendLine("Message: " + message);
            }

            if (ex != null)
            {
                // Walk the whole chain: reflection-created views
                // surface as TargetInvocationException wrapping the
                // real failure, and logging only the outer layer
                // hides the cause (the Backpack/Bank load failure
                // logged nothing but the wrapper).
                var current = ex;
                var level = 0;
                while (current != null)
                {
                    sb.AppendLine((level == 0 ? "Exception: " : "Caused by: ") +
                                  current.GetType().FullName);
                    sb.AppendLine("Details: " + current.Message);
                    if (string.IsNullOrEmpty(current.StackTrace) == false)
                    {
                        sb.AppendLine("Stack trace:");
                        sb.AppendLine(current.StackTrace);
                    }

                    current = current.InnerException;
                    level++;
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

                    // Legacy logs next to the exe are migrated by
                    // AppPaths.LogFilePath (copy-if-absent).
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
