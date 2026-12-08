// Save shortcuts for the editor's second windows (TJ Ritz's
// fork, 2026-12-08).
//
// The Parts Guide and the weapon/item browser are plain
// second windows sitting beside the main editor. The main
// window's Ctrl+S / Ctrl+Shift+S handling lives on ShellView,
// so while one of these windows holds keyboard focus (the
// natural state right after applying a part or adding gear)
// the save shortcuts did nothing at all — no save, no
// feedback. Field test Dec 8, 2026 proved it: apply a part,
// click into the Parts Guide search box, Ctrl+S, file hash
// unchanged.
//
// Attach() gives a second window the same save shortcuts,
// routed to the shell view model exactly the way ShellView
// runs them (same guards, same coroutine execution).

using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using Caliburn.Micro;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class ShellSaveShortcuts
    {
        public static void Attach(Window window)
        {
            window.PreviewKeyDown += OnPreviewKeyDown;
        }

        private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            var modifiers = Keyboard.Modifiers;
            if ((modifiers & ModifierKeys.Control) == 0)
            {
                return;
            }

            if (e.Key != Key.S)
            {
                return;
            }

            var mainWindow = Application.Current != null
                ? Application.Current.MainWindow
                : null;
            var shell = mainWindow != null
                ? mainWindow.DataContext as ShellViewModel
                : null;
            if (shell == null)
            {
                return;
            }

            var shift = (modifiers & ModifierKeys.Shift) != 0;
            IEnumerable<IResult> action = null;
            if (shift == false)
            {
                if (shell.CanWriteSave == true)
                {
                    action = shell.WriteSave();
                }
            }
            else
            {
                if (shell.CanWriteSaveAs == true)
                {
                    action = shell.WriteSaveAs();
                }
            }

            if (action == null)
            {
                return;
            }

            e.Handled = true;
            var context = new ActionExecutionContext { Target = shell };
            Coroutine.BeginExecute(action.GetEnumerator(), context, null);
        }
    }
}
