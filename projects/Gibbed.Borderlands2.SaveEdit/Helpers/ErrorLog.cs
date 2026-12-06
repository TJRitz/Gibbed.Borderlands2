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
using System.Windows.Input;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Gibbed.Borderlands2.SaveEdit
{
    /// <summary>
    /// Writes crash and error entries to error-log.txt next to the exe.
    /// Logging can never crash the app: every write is wrapped in
    /// try/catch and fails silently if the file cannot be written.
    ///
    /// Since 2026-12-03 (Terry's ask, after the Missions buttons
    /// failed silently twice): every button click is written to the
    /// log as a one-line ACTION entry, and Caliburn.Micro's own
    /// warnings/errors are forwarded here with their reasons — so a
    /// button that does nothing leaves a trail saying what was
    /// clicked and why nothing happened, instead of failing in
    /// silence.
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

                // Fresh log every launch (Terry, Dec 4 2026): the
                // previous session's log is archived beside the new
                // one and kept for a week, so a log someone sends
                // for help holds only the session that broke.
                RotateLog();

                AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

                if (Application.Current != null)
                {
                    Application.Current.DispatcherUnhandledException += OnDispatcherUnhandledException;
                }

                // Every button click reports itself (2026-12-03): a
                // class handler sees clicks before any button's own
                // handler runs, so even a click whose action then
                // fails silently still leaves its ACTION line.
                EventManager.RegisterClassHandler(
                    typeof(ButtonBase),
                    ButtonBase.ClickEvent,
                    new RoutedEventHandler(OnButtonClicked));

                // Startup input diagnostics (2026-12-03): Terry's
                // 1.1.0 launches showed a live window whose content
                // buttons never fired Click, while keyboard
                // shortcuts and the caption buttons worked. Log the
                // first mouse-downs at the window (tunnel + bubble,
                // handledEventsToo so a handled mark is visible)
                // and the window's activation state, bounded so
                // the log stays readable.
                EventManager.RegisterClassHandler(
                    typeof(Window),
                    UIElement.PreviewMouseDownEvent,
                    new MouseButtonEventHandler(OnPreviewMouseDown),
                    true);
                EventManager.RegisterClassHandler(
                    typeof(Window),
                    UIElement.MouseDownEvent,
                    new MouseButtonEventHandler(OnMouseDown),
                    true);
                EventManager.RegisterClassHandler(
                    typeof(Window),
                    FrameworkElement.LoadedEvent,
                    new RoutedEventHandler(OnWindowLoaded));

                // Forward Caliburn.Micro's warnings and errors (the
                // framework reports action/binding failures through
                // its logger) so a swallowed failure lands in the log
                // with its reason. Info stays unforwarded — CM's info
                // stream is binding-convention chatter that would
                // bury the signal.
                Caliburn.Micro.LogManager.GetLog =
                    type => new CaliburnLogBridge(type);

            }
            catch
            {
                // Logging must never break startup.
            }
        }

        /// <summary>
        /// How long archived session logs are kept before they are
        /// pruned: one week.
        /// </summary>
        private static readonly TimeSpan ArchiveRetention = TimeSpan.FromDays(7);

        /// <summary>
        /// Archives the previous session's log (if it has anything
        /// in it) as error-log-yyyy-MM-dd_HHmmss.txt beside the
        /// live log, prunes archives older than a week, and
        /// starts the new log with a session header. Never throws.
        /// </summary>
        public static void RotateLog()
        {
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

                    if (File.Exists(logPath) == true &&
                        new FileInfo(logPath).Length > 0)
                    {
                        var archivePath = Path.Combine(
                            logDir,
                            string.Format(
                                "error-log-{0}.txt",
                                DateTime.Now.ToString("yyyy-MM-dd_HHmmss")));
                        if (File.Exists(archivePath) == false)
                        {
                            File.Move(logPath, archivePath);
                        }
                    }

                    PruneArchives(logDir);

                    File.AppendAllText(
                        logPath,
                        string.Format(
                            "[{0}] SESSION - TJ Ritz's Borderlands Save Editor v{1} started{2}",
                            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                            AppInfo.EffectiveVersion,
                            Environment.NewLine));
                }
                catch
                {
                    // Logging must never break startup.
                }
            }
        }

        private static void PruneArchives(string logDir)
        {
            try
            {
                if (string.IsNullOrEmpty(logDir) == true ||
                    Directory.Exists(logDir) == false)
                {
                    return;
                }

                var cutoff = DateTime.Now - ArchiveRetention;
                foreach (var file in Directory.GetFiles(logDir, "error-log-*.txt"))
                {
                    try
                    {
                        if (File.GetLastWriteTime(file) < cutoff)
                        {
                            File.Delete(file);
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Clears the live log mid-session (the Error Log tab's
        /// Clear button): the file restarts from a cleared marker
        /// so a bug can be reproduced into a clean log without
        /// relaunching. Archives are untouched. Never throws.
        /// </summary>
        public static void Clear()
        {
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

                    File.WriteAllText(
                        logPath,
                        string.Format(
                            "[{0}] SESSION - log cleared by hand; TJ Ritz's Borderlands Save Editor v{1}{2}",
                            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                            AppInfo.EffectiveVersion,
                            Environment.NewLine));
                }
                catch
                {
                }
            }
        }

        /// <summary>
        /// Writes a one-line ACTION entry: what was clicked, in
        /// which view-model context. Called by the button class
        /// handler; safe to call from anywhere.
        /// </summary>
        public static void LogAction(string message)
        {
            try
            {
                WriteActionLine(message);
            }
            catch
            {
                // Logging must never throw.
            }
        }

        private static int _MouseDownLogs;

        private static void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_MouseDownLogs >= 25)
            {
                return;
            }

            _MouseDownLogs++;
            try
            {
                var source = e.OriginalSource == null
                    ? "null"
                    : e.OriginalSource.GetType().Name;
                LogAction(string.Format(
                    "INPUT preview-mousedown #{0} source={1} handled={2} button={3} nearestControl={4} hits={5}",
                    _MouseDownLogs, source, e.Handled, e.ChangedButton,
                    DescribeNearestControl(e.OriginalSource as DependencyObject),
                    DescribeHitStack(sender as Window, e)));
            }
            catch
            {
            }
        }

        private static void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_MouseDownLogs > 25)
            {
                return;
            }

            try
            {
                var source = e.OriginalSource == null
                    ? "null"
                    : e.OriginalSource.GetType().Name;
                LogAction(string.Format(
                    "INPUT mousedown source={0} handled={1} button={2}",
                    source, e.Handled, e.ChangedButton));
            }
            catch
            {
            }
        }

        // Walks up from the hit element to the nearest control
        // that should have taken the click, reporting its type
        // and IsEnabled — distinguishes "button disabled, click
        // fell through" from "something covers the button".
        private static string DescribeNearestControl(DependencyObject start)
        {
            try
            {
                var current = start;
                while (current != null)
                {
                    var control = current as Control;
                    if (control != null)
                    {
                        return string.Format(
                            "{0}(IsEnabled={1})",
                            control.GetType().Name, control.IsEnabled);
                    }

                    current = VisualTreeHelper.GetParent(current);
                }
            }
            catch
            {
            }

            return "none";
        }

        // Enumerates every element under the click point,
        // topmost first — names whatever covers the content
        // when clicks fall through (2026-12-04 freeze hunt).
        private static string DescribeHitStack(Window window, MouseButtonEventArgs e)
        {
            try
            {
                if (window == null)
                {
                    return "n/a";
                }

                var hits = new System.Collections.Generic.List<string>();
                var point = e.GetPosition(window);
                VisualTreeHelper.HitTest(
                    window,
                    null,
                    result =>
                    {
                        var element = result.VisualHit as FrameworkElement;
                        if (element != null && hits.Count < 6)
                        {
                            hits.Add(string.Format(
                                "{0}(hit={1},en={2},vis={3})",
                                element.GetType().Name,
                                element.IsHitTestVisible,
                                element.IsEnabled,
                                element.Visibility));
                        }

                        return hits.Count >= 6
                            ? HitTestResultBehavior.Stop
                            : HitTestResultBehavior.Continue;
                    },
                    new PointHitTestParameters(point));
                return string.Join(" > ", hits.ToArray());
            }
            catch
            {
                return "error";
            }
        }

        private static void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var window = sender as Window;
                if (window == null)
                {
                    return;
                }

                LogAction(string.Format(
                    "INPUT window loaded: IsActive={0} IsEnabled={1} Content={2}",
                    window.IsActive,
                    window.IsEnabled,
                    window.Content == null ? "null" : window.Content.GetType().Name));
                window.Activated += (s, args) =>
                    LogAction("INPUT window activated");
                window.Deactivated += (s, args) =>
                    LogAction("INPUT window deactivated");
            }
            catch
            {
            }
        }

        private static void OnButtonClicked(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = sender as ButtonBase;
                if (button == null || IsReportableButton(button) == false)
                {
                    return;
                }

                var label = DescribeButton(button);
                var context = button.DataContext == null
                    ? "no view model"
                    : button.DataContext.GetType().Name;
                LogAction(string.Format(
                    "Button '{0}' clicked ({1})", label, context));
            }
            catch
            {
                // Logging must never throw into a click.
            }
        }

        // Buttons report; toggles (checkboxes, radio buttons, plain
        // toggle buttons) do not — ticking fifty mission checkboxes
        // would bury the log. Drop-down and split buttons are real
        // buttons and do report.
        private static bool IsReportableButton(ButtonBase button)
        {
            if (button is Button)
            {
                return true;
            }

            var typeName = button.GetType().Name;
            return typeName == "DropDownButton" || typeName == "SplitButton";
        }

        private static string DescribeButton(ButtonBase button)
        {
            var text = FindButtonText(button.Content, 0);
            if (string.IsNullOrEmpty(text) == false)
            {
                return text.Trim();
            }

            if (string.IsNullOrEmpty(button.Name) == false)
            {
                return button.Name;
            }

            var toolTip = button.ToolTip as string;
            if (string.IsNullOrEmpty(toolTip) == false)
            {
                return toolTip;
            }

            return button.GetType().Name;
        }

        private static string FindButtonText(object content, int depth)
        {
            if (content == null || depth > 4)
            {
                return null;
            }

            var text = content as string;
            if (text != null)
            {
                return text;
            }

            var textBlock = content as TextBlock;
            if (textBlock != null)
            {
                return textBlock.Text;
            }

            var label = content as Label;
            if (label != null)
            {
                return FindButtonText(label.Content, depth + 1);
            }

            var element = content as DependencyObject;
            if (element != null)
            {
                int count = VisualTreeHelper.GetChildrenCount(element);
                for (int i = 0; i < count; i++)
                {
                    var found = FindButtonText(
                        VisualTreeHelper.GetChild(element, i), depth + 1);
                    if (string.IsNullOrEmpty(found) == false)
                    {
                        return found;
                    }
                }
            }

            return null;
        }

        private static void WriteActionLine(string message)
        {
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

                    File.AppendAllText(
                        logPath,
                        string.Format(
                            "[{0}] ACTION - {1}{2}",
                            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                            message,
                            Environment.NewLine));
                }
                catch
                {
                    // If the log cannot be written, fail silently.
                }
            }
        }

        /// <summary>
        /// Caliburn.Micro logger bridge: forwards the framework's
        /// warnings and errors into the editor's error log with the
        /// reporting type named, so a silently-swallowed action
        /// failure explains itself. Info is dropped (binding
        /// convention chatter).
        /// </summary>
        private sealed class CaliburnLogBridge : Caliburn.Micro.ILog
        {
            private readonly string _Source;

            public CaliburnLogBridge(Type type)
            {
                this._Source = type == null ? "Caliburn.Micro" : type.Name;
            }

            public void Info(string format, params object[] args)
            {
            }

            public void Warn(string format, params object[] args)
            {
                try
                {
                    Log(
                        "Caliburn.Micro warning (" + this._Source + "): " +
                        SafeFormat(format, args),
                        null);
                }
                catch
                {
                    // Logging must never throw.
                }
            }

            public void Error(Exception exception)
            {
                try
                {
                    Log(
                        "Caliburn.Micro error (" + this._Source + ")",
                        exception);
                }
                catch
                {
                    // Logging must never throw.
                }
            }

            private static string SafeFormat(string format, object[] args)
            {
                try
                {
                    return args == null || args.Length == 0
                        ? format
                        : string.Format(format, args);
                }
                catch
                {
                    return format;
                }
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
            sb.AppendLine(string.Format("[{0}] {1} - TJ Ritz's Borderlands Save Editor v" + AppInfo.EffectiveVersion,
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
