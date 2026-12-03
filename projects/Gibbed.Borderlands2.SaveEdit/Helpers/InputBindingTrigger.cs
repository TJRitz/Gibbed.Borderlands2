// Added 2026-12-03 (TJRitz fork): local replacement for the
// Gibbed.Gearbox.WPF InputBindingTrigger. The Gearbox copy lives
// in Rick's submodule, which this fork cannot patch, and its
// Unloaded handler dereferenced a window reference that is only
// set by the Loaded handler — a view that unloads before its
// Loaded ever ran (hosted section panels being swapped in and
// out do exactly that) crashed the editor with a
// NullReferenceException (Terry's 1.0.7 field report). Its
// GetWindow helper had the same hole, recursing up Parent links
// guarded only by a Debug.Assert.
//
// This copy keeps the same behaviour — register the key binding
// on the window while the element is loaded, remove it on
// unload — with the built-in null-safe Window.GetWindow lookup
// and every use guarded. AppBootstrapper wires Caliburn's
// Shortcut parsing to the local ShortcutParser below, so the
// Gearbox originals are no longer used.
//
// Original approach: http://www.siimviikman.com/2012/06/28/caliburn-adding-keyboard-shortcuts/

using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interactivity;

namespace Gibbed.Borderlands2.SaveEdit
{
    public class InputBindingTrigger : TriggerBase<FrameworkElement>, ICommand
    {
        public static readonly DependencyProperty InputBindingProperty =
            DependencyProperty.Register(
                nameof(InputBinding),
                typeof(InputBinding),
                typeof(InputBindingTrigger),
                new UIPropertyMetadata(null));

        private Window _Window;

        public InputBinding InputBinding
        {
            get { return (InputBinding)GetValue(InputBindingProperty); }
            set { SetValue(InputBindingProperty, value); }
        }

        public event EventHandler CanExecuteChanged = delegate { };

        public bool CanExecute(object parameter)
        {
            // action is anyway blocked by Caliburn at the invoke level
            return true;
        }

        public void Execute(object parameter)
        {
            this.InvokeActions(parameter);
        }

        protected override void OnAttached()
        {
            if (this.InputBinding != null)
            {
                this.InputBinding.Command = this;

                if (this.AssociatedObject.Focusable == true)
                {
                    this.AssociatedObject.InputBindings.Add(this.InputBinding);
                }
                else
                {
                    this.AssociatedObject.Loaded += this.OnAssociatedLoaded;
                    this.AssociatedObject.Unloaded += this.OnAssociatedUnloaded;
                }
            }

            base.OnAttached();
        }

        protected override void OnDetaching()
        {
            if (this.AssociatedObject != null)
            {
                this.AssociatedObject.Loaded -= this.OnAssociatedLoaded;
                this.AssociatedObject.Unloaded -= this.OnAssociatedUnloaded;
            }

            this.RemoveFromWindow();
            base.OnDetaching();
        }

        private void OnAssociatedLoaded(object sender, RoutedEventArgs e)
        {
            this._Window = Window.GetWindow(this.AssociatedObject);
            if (this._Window != null &&
                this._Window.InputBindings.Contains(this.InputBinding) == false)
            {
                this._Window.InputBindings.Add(this.InputBinding);
            }
        }

        private void OnAssociatedUnloaded(object sender, RoutedEventArgs e)
        {
            this.RemoveFromWindow();
        }

        private void RemoveFromWindow()
        {
            if (this._Window != null)
            {
                this._Window.InputBindings.Remove(this.InputBinding);
                this._Window = null;
            }
        }
    }
}
