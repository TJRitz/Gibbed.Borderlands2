// Added 2026-12-06 (1.4.1): themed replacement for
// MessageBox.Show. Terry's standing rule: every box matches
// the theme background with accent-coloured text, never
// stock Windows white. Signatures mirror MessageBox.Show so
// call sites swap mechanically; semantics (button sets,
// default button, Esc, result values) match the stock box.

using System;
using System.Windows;

namespace TJ.Borderlands.SaveEdit
{
    internal static class ThemedMessageBox
    {
        public static MessageBoxResult Show(string text)
        {
            return Show(text, null, MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.None);
        }

        public static MessageBoxResult Show(string text, string caption)
        {
            return Show(text, caption, MessageBoxButton.OK, MessageBoxImage.None, MessageBoxResult.None);
        }

        public static MessageBoxResult Show(string text, string caption, MessageBoxButton button)
        {
            return Show(text, caption, button, MessageBoxImage.None, MessageBoxResult.None);
        }

        public static MessageBoxResult Show(
            string text,
            string caption,
            MessageBoxButton button,
            MessageBoxImage icon)
        {
            return Show(text, caption, button, icon, MessageBoxResult.None);
        }

        public static MessageBoxResult Show(
            string text,
            string caption,
            MessageBoxButton button,
            MessageBoxImage icon,
            MessageBoxResult defaultResult)
        {
            var dispatcher = Application.Current == null ? null : Application.Current.Dispatcher;
            if (dispatcher != null && dispatcher.CheckAccess() == false)
            {
                return (MessageBoxResult)dispatcher.Invoke(
                    new Func<MessageBoxResult>(() => Show(text, caption, button, icon, defaultResult)));
            }

            ErrorLog.LogAction("MSGBOX " + (caption ?? string.Empty) + ": " + (text == null ? string.Empty : text.Substring(0, Math.Min(80, text.Length))));
            var window = new ThemedMessageBoxWindow(text, caption, button, icon, defaultResult);
            var owner = Application.Current == null ? null : Application.Current.MainWindow;
            if (owner != null && owner.IsLoaded == true && owner != window)
            {
                window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            // Guard ShowDialog itself: if the themed window's layout throws
            // (the same class of failure that reaches the unhandled-exception
            // handler), fall back to the stock box so no themed-box call site
            // can ever take the process down with it.
            try
            {
                window.ShowDialog();
                return window.Result;
            }
            catch
            {
                return System.Windows.MessageBox.Show(text, caption, button, icon, defaultResult);
            }
        }

        public static MessageBoxResult Show(
            string text,
            string caption,
            MessageBoxButton button,
            MessageBoxImage icon,
            MessageBoxResult defaultResult,
            MessageBoxOptions options)
        {
            return Show(text, caption, button, icon, defaultResult);
        }

        // Custom-labelled choice box (Terry, Dec 6, 2026:
        // the foreign-patch.txt adoption dialog needs
        // "Back Up And Enable" / "Cancel", not Yes/No).
        // Returns the picked label's index; closing the
        // window or pressing Esc returns -1. The first
        // label is the default (Enter), the last is the
        // cancel button (Esc).
        public static int ShowChoice(
            string text, string caption, params string[] labels)
        {
            var dispatcher = Application.Current == null ? null : Application.Current.Dispatcher;
            if (dispatcher != null && dispatcher.CheckAccess() == false)
            {
                return (int)dispatcher.Invoke(
                    new Func<int>(() => ShowChoice(text, caption, labels)));
            }

            var window = new ThemedMessageBoxWindow(text, caption, labels);
            var owner = Application.Current == null ? null : Application.Current.MainWindow;
            if (owner != null && owner.IsLoaded == true && owner != window)
            {
                window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            window.ShowDialog();
            return window.ChoiceIndex;
        }
    }

    // Coroutine twin of the inherited message box (the
    // submodule's version shows the stock box; this one shows
    // the themed window). Same fluent API, so yield sites swap
    // mechanically.
    internal sealed class ThemedMessageBoxResult : TjResult
    {
        private readonly string _Text;
        private readonly string _Caption;
        private MessageBoxButton _Button = MessageBoxButton.OK;
        private MessageBoxImage _Icon = MessageBoxImage.None;
        private MessageBoxResult _DefaultResult = MessageBoxResult.OK;
        private MessageBoxOptions _Options = MessageBoxOptions.None;
        private EventHandler<TjResultCompletionEventArgs> _Completed = delegate { };
        private Action<MessageBoxResult> _ResultAction;

        public ThemedMessageBoxResult(string text = null, string caption = null)
        {
            this._Text = text;
            this._Caption = caption;
        }

        public MessageBoxResult Result { get; private set; }

        void TjResult.Execute(TjActionExecutionContext context)
        {
            var result = ThemedMessageBox.Show(
                this._Text, this._Caption, this._Button, this._Icon, this._DefaultResult, this._Options);

            var resultArgs = new TjResultCompletionEventArgs();
            this.Result = result;
            if (this._ResultAction != null)
            {
                try
                {
                    this._ResultAction(result);
                }
                catch (Exception e)
                {
                    resultArgs.Error = e;
                }
            }

            this.OnCompleted(resultArgs);
        }

        event EventHandler<TjResultCompletionEventArgs> TjResult.Completed
        {
            add { this._Completed += value; }
            remove { this._Completed -= value; }
        }

        private void OnCompleted(TjResultCompletionEventArgs args)
        {
            this._Completed(this, args);
        }

        public ThemedMessageBoxResult WithButton(MessageBoxButton button)
        {
            this._Button = button;
            return this;
        }

        public ThemedMessageBoxResult WithIcon(MessageBoxImage icon)
        {
            this._Icon = icon;
            return this;
        }

        public ThemedMessageBoxResult WithDefaultResult(MessageBoxResult defaultResult)
        {
            this._DefaultResult = defaultResult;
            return this;
        }

        public ThemedMessageBoxResult WithOptions(MessageBoxOptions options)
        {
            this._Options = options;
            return this;
        }

        public ThemedMessageBoxResult WithResultDo(Action<MessageBoxResult> action)
        {
            this._ResultAction = action;
            return this;
        }
    }
}
