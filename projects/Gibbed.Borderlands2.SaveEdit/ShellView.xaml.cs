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
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class ShellView
    {
        // Section transitions (Terry, 2026-12-03): switching sections
        // used to be a hard instant cut — the new section snapped in
        // with no motion at all. The incoming section now fades in
        // with a short 10px rise (180 ms, ease-out), so switches feel
        // fluid without bounce or layout shift. Only Opacity and
        // RenderTransform animate (GPU-friendly, no layout cost), and
        // the whole thing stands down when Windows' "animate controls"
        // setting is off. The Save Library panel keeps its own width
        // slide in ShellView.xaml, now with a matching fade.
        private static readonly Duration TransitionDuration =
            new Duration(TimeSpan.FromMilliseconds(180));

        private object _LastSectionContent;
        private bool _CloseGuardHooked;

        public ShellView()
        {
            this.InitializeComponent();

            // Scroll from anywhere (2026-12-03): the wheel scrolls
            // the first scrollable area under the pointer that can
            // still move, instead of dying on controls that swallow
            // it. See Helpers/WheelScrolling.cs.
            WheelScrolling.Enable(this);

            var descriptor = DependencyPropertyDescriptor.FromProperty(
                ContentControl.ContentProperty,
                typeof(ContentControl));
            descriptor.AddValueChanged(
                this.SectionHost,
                this.OnSectionContentChanged);

            this.SaveEmptyState.IsVisibleChanged += this.OnOverlayVisibleChanged;
            this.ProfileEmptyState.IsVisibleChanged += this.OnOverlayVisibleChanged;
            this.Loaded += this.OnShellLoaded;
            this.PreviewKeyDown += this.OnShellPreviewKeyDown;

            // Unsaved-changes guard (Terry, 2026-12-04): the
            // X button asks before throwing edits away. The
            // view model decides (save / discard / cancel);
            // cancel keeps the window open. The shell is a
            // UserControl inside the host window, so the hook
            // goes on the window once the shell is loaded.
            this.Loaded += (sender, e) =>
            {
                var window = Window.GetWindow(this);
                if (window == null || this._CloseGuardHooked == true)
                {
                    return;
                }

                this._CloseGuardHooked = true;
                window.Closing += (windowSender, args) =>
                {
                    if (this.DataContext is ShellViewModel shell &&
                        shell.ConfirmDiscardChanges("closing") == false)
                    {
                        args.Cancel = true;
                    }
                };
            };

            // Keep a one-line record if the section host ever
            // flips enablement unexpectedly (the 2026-12-04
            // launch freeze hunt left this behind on purpose:
            // cheap, and it names the section state at flip
            // time in any log a user sends in).
            this.SectionHost.IsEnabledChanged += (s, args) =>
            {
                var model = this.DataContext as ShellViewModel;
                ErrorLog.LogAction(string.Format(
                    "INPUT SectionHost.IsEnabled -> {0} (index={1} activeEnabled={2})",
                    args.NewValue,
                    model == null ? -1 : model.SelectedSectionIndex,
                    model == null ? "?" : model.IsActiveSectionEnabled.ToString()));
            };
        }

        // Startup input diagnostics (2026-12-03): dump the
        // enablement state the 1.1.0 launch freeze hunt needs —
        // which toolbar buttons are enabled, picker/section host
        // state, and the shell's own IsEnabled/DataContext.
        private void OnShellLoaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendFormat(
                    "INPUT shell loaded: IsEnabled={0} DataContext={1} SectionHost.IsEnabled={2} GamePicker.IsEnabled={3}",
                    this.IsEnabled,
                    this.DataContext == null ? "null" : this.DataContext.GetType().Name,
                    this.SectionHost.IsEnabled,
                    this.GamePicker.IsEnabled);
                foreach (var item in this.ButtonBar.Items)
                {
                    var button = item as System.Windows.Controls.Primitives.ButtonBase;
                    if (button != null)
                    {
                        sb.AppendFormat(
                            " [{0} IsEnabled={1}]",
                            button.GetType().Name, button.IsEnabled);
                    }
                }

                sb.AppendFormat(
                    " SaveEmptyState.Visibility={0} ProfileEmptyState.Visibility={1} SectionHost.IsHitTestVisible={2} SectionHost.Content={3}",
                    this.SaveEmptyState.Visibility,
                    this.ProfileEmptyState.Visibility,
                    this.SectionHost.IsHitTestVisible,
                    this.SectionHost.Content == null
                        ? "null"
                        : this.SectionHost.Content.GetType().Name);
                ErrorLog.LogAction(sb.ToString());

                var model = this.DataContext as ShellViewModel;
                if (model != null)
                {
                    model.NotifyShellLoaded();
                    ErrorLog.LogAction(string.Format(
                        "INPUT section bindings refreshed: index={0} activeEnabled={1} showSaveEmpty={2} showProfileEmpty={3}",
                        model.SelectedSectionIndex,
                        model.IsActiveSectionEnabled,
                        model.ShowSaveEmptyState,
                        model.ShowProfileEmptyState));
                }
            }
            catch
            {
            }
        }

        // Section selector coercion fix (2026-12-04): the two
        // section selectors used to bind SelectedIndex TwoWay.
        // When a selector's items materialize or an item's
        // visibility flips (settings load), WPF re-coerces the
        // selection to the first visible item and the TwoWay
        // binding pushed Character (index 0) into the view
        // model seconds after launch — a save-gated section
        // with nothing open, so the whole content area sat
        // disabled and clicks fell through (the 1.1.0 launch
        // freeze; hit-stack logs show en=False content).
        // The selectors now bind OneWay (view model -> view)
        // and only a user-driven selection change writes back:
        // a pick made with the dropdown open / mouse over /
        // keyboard focus inside the selector. Coercion changes
        // arrive with none of those, so they snap back to the
        // view model's index instead of switching sections.
        private bool _SectionSelectionSyncing;

        private void OnSectionPickerSelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            var picker = sender as ComboBox;
            var model = this.DataContext as ShellViewModel;
            if (picker == null || model == null || this._SectionSelectionSyncing == true)
            {
                return;
            }

            var userDriven = picker.IsDropDownOpen == true ||
                             picker.IsMouseOver == true ||
                             picker.IsKeyboardFocusWithin == true;
            this.ApplySectionSelection(picker, model, userDriven, "picker");
        }

        private void OnSectionTabStripSelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            var strip = sender as ListBox;
            var model = this.DataContext as ShellViewModel;
            if (strip == null || model == null || this._SectionSelectionSyncing == true)
            {
                return;
            }

            var userDriven = strip.IsMouseOver == true ||
                             strip.IsKeyboardFocusWithin == true;
            this.ApplySectionSelection(strip, model, userDriven, "tabstrip");
        }

        private void ApplySectionSelection(
            Selector selector,
            ShellViewModel model,
            bool userDriven,
            string source)
        {
            var picked = selector.SelectedIndex;
            if (picked < 0 || picked == model.SelectedSectionIndex)
            {
                return;
            }

            if (userDriven == true)
            {
                ErrorLog.LogAction(string.Format(
                    "INPUT section pick accepted ({0}): {1} -> {2}",
                    source, model.SelectedSectionIndex, picked));
                model.SelectedSectionIndex = picked;
                return;
            }

            ErrorLog.LogAction(string.Format(
                "INPUT section coercion refused ({0}): selector wanted {1}, keeping {2}",
                source, picked, model.SelectedSectionIndex));
            this._SectionSelectionSyncing = true;
            try
            {
                selector.SelectedIndex = model.SelectedSectionIndex;
            }
            finally
            {
                this._SectionSelectionSyncing = false;
            }
        }

        // Keyboard shortcuts (2026-12-04): handled here instead
        // of c:Message.Attach on the root DockPanel — CM binds
        // action guards to the hosting element, and
        // CanWriteSave=false at startup disabled the entire
        // editor until a save opened (the launch freeze).
        private void OnShellPreviewKeyDown(
            object sender,
            System.Windows.Input.KeyEventArgs e)
        {
            var model = this.DataContext as ShellViewModel;
            if (model == null)
            {
                return;
            }

            var modifiers = System.Windows.Input.Keyboard.Modifiers;
            var control = (modifiers & System.Windows.Input.ModifierKeys.Control) != 0;
            if (control == false)
            {
                return;
            }

            var shift = (modifiers & System.Windows.Input.ModifierKeys.Shift) != 0;
            System.Collections.Generic.IEnumerable<Caliburn.Micro.IResult> action = null;
            if (e.Key == System.Windows.Input.Key.N && shift == false)
            {
                // New-menu cleanup (2026-12-05): Ctrl+N opens the
                // class list — there is no random-class New save
                // anymore, so the shortcut lands on the same pick
                // the New button shows.
                this.NewDropDownButton.IsOpen = true;
                e.Handled = true;
                return;
            }
            else if (e.Key == System.Windows.Input.Key.O && shift == false)
            {
                action = model.ReadSave();
            }
            else if (e.Key == System.Windows.Input.Key.S && shift == false)
            {
                if (model.CanWriteSave == true)
                {
                    action = model.WriteSave();
                }
            }
            else if (e.Key == System.Windows.Input.Key.S && shift == true)
            {
                if (model.CanWriteSaveAs == true)
                {
                    action = model.WriteSaveAs();
                }
            }

            if (action == null)
            {
                return;
            }

            e.Handled = true;
            var context = new Caliburn.Micro.ActionExecutionContext { Target = model };
            Caliburn.Micro.Coroutine.BeginExecute(action.GetEnumerator(), context, null);
        }

        private void OnSectionContentChanged(object sender, EventArgs e)
        {
            var content = this.SectionHost.Content;
            if (object.ReferenceEquals(content, this._LastSectionContent) == true)
            {
                return;
            }

            this._LastSectionContent = content;
            AnimateIn(this.SectionHost);
        }

        private void OnOverlayVisibleChanged(
            object sender,
            DependencyPropertyChangedEventArgs e)
        {
            var element = sender as FrameworkElement;
            if (element != null && element.IsVisible == true)
            {
                AnimateIn(element);
            }
        }

        private static void AnimateIn(FrameworkElement element)
        {
            if (SystemParameters.ClientAreaAnimation == false)
            {
                element.Opacity = 1;
                element.RenderTransform = null;
                return;
            }

            var translate = new TranslateTransform(0, 10);
            element.RenderTransform = translate;

            var ease = new CubicEase() { EasingMode = EasingMode.EaseOut };

            var fade = new DoubleAnimation(0, 1, TransitionDuration)
            {
                EasingFunction = ease,
            };
            var rise = new DoubleAnimation(10, 0, TransitionDuration)
            {
                EasingFunction = ease,
            };

            element.BeginAnimation(UIElement.OpacityProperty, fade);
            translate.BeginAnimation(TranslateTransform.YProperty, rise);
        }
    }
}
