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

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using Caliburn.Micro;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class BackpackView
    {
        private bool _ShortcutsInstalled;
        private KeyBinding _PasteKeyBinding;
        private Window _PasteWindow;

        public BackpackView()
        {
            this.InitializeComponent();

            // Fixed 2026-12-01: the virtualization attach and the
            // keyboard shortcuts run on Loaded instead of in this
            // constructor and in XAML [Shortcut] attach parsing.
            // Both used to run while Caliburn was locating the view
            // inside a binding update, where a failure silently
            // left the previous section on screen (picking
            // Backpack moved the dropdown but never swapped the
            // page). Loaded runs after the view is safely hosted.
            this.Loaded += this.OnViewLoaded;
            this.Unloaded += this.OnViewUnloaded;

            // The Sync All cap menu lives outside the visual tree, so
            // hand it the view model explicitly; its bindings (cap
            // label, playthrough checks, OP slider) need it.
            this.DataContextChanged += (sender, e) =>
            {
                this.SyncAllMenu.DataContext = this.DataContext;
            };
        }

        private BackpackViewModel ViewModel
        {
            get { return this.DataContext as BackpackViewModel; }
        }

        private void OnViewLoaded(object sender, RoutedEventArgs e)
        {
            // The window-level paste binding comes and goes with
            // Loaded/Unloaded (the view is cached and re-hosted on
            // every section switch), so it is handled on every
            // load, outside the once-only setup below.
            this.InstallPasteBinding();

            if (this._ShortcutsInstalled == true)
            {
                return;
            }
            this._ShortcutsInstalled = true;

            GroupedListVirtualization.Attach(this.SlotList);

            // The slot-list shortcuts the XAML [Shortcut] attaches
            // used to provide (same keys, same actions). They live
            // on the list itself, so they only fire while the list
            // has focus, exactly as before.
            this.SlotList.InputBindings.Add(new KeyBinding(
                new ShortcutCommand(() => this.RunVoidAction(vm => vm.DeleteTickedSlots())),
                Key.Delete, ModifierKeys.None));
            this.SlotList.InputBindings.Add(new KeyBinding(
                new ShortcutCommand(() => this.RunResultAction(vm => vm.CopySelectedSlotCode())),
                Key.C, ModifierKeys.Control));
            this.SlotList.InputBindings.Add(new KeyBinding(
                new ShortcutCommand(() => this.RunVoidAction(vm => vm.DuplicateSelectedSlot())),
                Key.D, ModifierKeys.Control));
            this.SlotList.InputBindings.Add(new KeyBinding(
                new ShortcutCommand(() => this.RunVoidAction(vm => vm.BankSelectedSlot())),
                Key.B, ModifierKeys.Control));
            this.SlotList.InputBindings.Add(new KeyBinding(
                new ShortcutCommand(() => this.RunVoidAction(vm => vm.DeleteSelectedSlot())),
                Key.Delete, ModifierKeys.Control));

        }

        private void InstallPasteBinding()
        {
            // Ctrl+V paste: the old DockPanel [Shortcut] attach
            // landed on the window (the panel is not focusable), so
            // paste worked anywhere in the window while Backpack
            // was showing. Same here: window-level while loaded,
            // removed on unload.
            var window = Window.GetWindow(this);
            if (window == null)
            {
                return;
            }

            if (this._PasteKeyBinding == null)
            {
                this._PasteKeyBinding = new KeyBinding(
                    new ShortcutCommand(() => this.RunResultAction(vm => vm.PasteCode())),
                    Key.V, ModifierKeys.Control);
            }

            this._PasteWindow = window;
            if (window.InputBindings.Contains(this._PasteKeyBinding) == false)
            {
                window.InputBindings.Add(this._PasteKeyBinding);
            }
        }

        private void OnViewUnloaded(object sender, RoutedEventArgs e)
        {
            // Remove from the window captured on Loaded: by the
            // time Unloaded fires the view may already be detached,
            // so GetWindow could miss it and leak the binding.
            if (this._PasteWindow != null && this._PasteKeyBinding != null)
            {
                this._PasteWindow.InputBindings.Remove(this._PasteKeyBinding);
            }
        }

        private void RunVoidAction(Action<BackpackViewModel> action)
        {
            var viewModel = this.ViewModel;
            if (viewModel != null)
            {
                action(viewModel);
            }
        }

        private void RunResultAction(Func<BackpackViewModel, IEnumerable<IResult>> action)
        {
            var viewModel = this.ViewModel;
            if (viewModel == null)
            {
                return;
            }

            var results = action(viewModel);
            if (results != null)
            {
                var context = new ActionExecutionContext { Target = viewModel };
                Coroutine.BeginExecute(results.GetEnumerator(), context, null);
            }
        }

        private sealed class ShortcutCommand : ICommand
        {
            private readonly System.Action _Execute;

            public ShortcutCommand(System.Action execute)
            {
                this._Execute = execute;
            }

            public bool CanExecute(object parameter)
            {
                return true;
            }

            public void Execute(object parameter)
            {
                this._Execute();
            }

            public event EventHandler CanExecuteChanged
            {
                add { }
                remove { }
            }
        }

        // Sync All left-click, wired explicitly (the name-based
        // convention plus a bound ContextMenu.IsOpen left the
        // button dead in build #203). The view model syncs right
        // away when a cap is saved; on the first-ever click it
        // asks for the cap menu instead, opened here directly.
        // Right-click opens the same menu natively.
        private void SyncAll_Click(object sender, RoutedEventArgs e)
        {
            var viewModel = this.DataContext as BackpackViewModel;
            if (viewModel == null)
            {
                return;
            }

            if (viewModel.SyncAll() == true)
            {
                this.SyncAllMenu.PlacementTarget = this.SyncAllButton;
                this.SyncAllMenu.IsOpen = true;
            }
        }

        public static class Commands
        {
            public static readonly RoutedUICommand Duplicate;
            public static readonly RoutedUICommand Bank;
            public static readonly RoutedUICommand CopyCode;
            public static readonly RoutedUICommand Delete;

            static Commands()
            {
                Duplicate = new RoutedUICommand("Duplicate", "Duplicate", typeof(BackpackView));
                Bank = new RoutedUICommand("Bank", "Bank", typeof(BackpackView));
                CopyCode = new RoutedUICommand("Copy Code", "CopyCode", typeof(BackpackView));
                Delete = new RoutedUICommand("Delete", "Delete", typeof(BackpackView));
            }
        }
    }
}
