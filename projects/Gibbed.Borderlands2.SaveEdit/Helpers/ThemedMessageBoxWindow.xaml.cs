// Added 2026-12-06 (1.4.1): the window behind
// ThemedMessageBox. Same button sets, default button and
// keyboard behaviour as the stock MessageBox it replaces:
// Enter takes the default button, Esc takes Cancel where
// the set has one (No for Yes/No, OK for OK-only), and
// closing the window answers the same way Esc does.

using System.Windows;
using System.Windows.Controls;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class ThemedMessageBoxWindow : Window
    {
        private readonly MessageBoxButton _Buttons;
        private bool _Answered;

        internal ThemedMessageBoxWindow(
            string text,
            string caption,
            MessageBoxButton buttons,
            MessageBoxImage icon,
            MessageBoxResult defaultResult)
        {
            this.InitializeComponent();
            this._Buttons = buttons;
            this.Result = MessageBoxResult.None;

            this.Title = string.IsNullOrEmpty(caption) == true
                ? "TJ Ritz's Borderlands Save Editor"
                : caption;
            ThemedWindowChrome.ApplyDialog(this, this.Title);

            this.MessageText.Text = text ?? string.Empty;
            this.ApplyIcon(icon);
            this.BuildButtons(defaultResult);
        }

        internal MessageBoxResult Result { get; private set; }

        private void ApplyIcon(MessageBoxImage icon)
        {
            string glyph;
            switch (icon)
            {
                case MessageBoxImage.Question:
                    glyph = "?";
                    break;
                case MessageBoxImage.Warning:
                    glyph = "!";
                    break;
                case MessageBoxImage.Error:
                    glyph = "✕";
                    break;
                case MessageBoxImage.Information:
                    glyph = "i";
                    break;
                default:
                    this.IconBadge.Visibility = Visibility.Collapsed;
                    return;
            }

            this.IconGlyph.Text = glyph;
        }

        private void BuildButtons(MessageBoxResult defaultResult)
        {
            switch (this._Buttons)
            {
                case MessageBoxButton.OKCancel:
                    this.AddButton("OK", MessageBoxResult.OK, defaultResult, false);
                    this.AddButton("Cancel", MessageBoxResult.Cancel, defaultResult, true);
                    break;
                case MessageBoxButton.YesNo:
                    this.AddButton("Yes", MessageBoxResult.Yes, defaultResult, false);
                    this.AddButton("No", MessageBoxResult.No, defaultResult, true);
                    break;
                case MessageBoxButton.YesNoCancel:
                    this.AddButton("Yes", MessageBoxResult.Yes, defaultResult, false);
                    this.AddButton("No", MessageBoxResult.No, defaultResult, false);
                    this.AddButton("Cancel", MessageBoxResult.Cancel, defaultResult, true);
                    break;
                default:
                    this.AddButton("OK", MessageBoxResult.OK, defaultResult, true);
                    break;
            }
        }

        private void AddButton(
            string label,
            MessageBoxResult result,
            MessageBoxResult defaultResult,
            bool isCancel)
        {
            var button = new Button
            {
                Content = label,
                MinWidth = 90,
                Height = 32,
                Margin = new Thickness(6, 0, 0, 0),
                IsCancel = isCancel,
            };

            // Stock MessageBox defaults: OK for OK sets, Yes
            // for Yes/No sets, unless the caller named one.
            var effectiveDefault = defaultResult == MessageBoxResult.None
                ? (this._Buttons == MessageBoxButton.YesNo ||
                   this._Buttons == MessageBoxButton.YesNoCancel
                    ? MessageBoxResult.Yes
                    : MessageBoxResult.OK)
                : defaultResult;
            if (result == effectiveDefault)
            {
                button.IsDefault = true;
                this.Loaded += (s, e) => button.Focus();
            }

            button.Click += (s, e) =>
            {
                this._Answered = true;
                this.Result = result;
                this.Close();
            };
            this.ButtonsPanel.Children.Add(button);
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (this._Answered == false)
            {
                // Window closed without a button (title-bar X):
                // answer the way Esc would.
                switch (this._Buttons)
                {
                    case MessageBoxButton.YesNo:
                        this.Result = MessageBoxResult.No;
                        break;
                    case MessageBoxButton.OK:
                        this.Result = MessageBoxResult.OK;
                        break;
                    default:
                        this.Result = MessageBoxResult.Cancel;
                        break;
                }
            }

            base.OnClosing(e);
        }
    }
}
