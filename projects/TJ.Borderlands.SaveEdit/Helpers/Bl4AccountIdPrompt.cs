// Borderlands 4 account-id prompt (2026-12-19): a save
// sitting in its SaveGames\<account id>\Profiles tree
// names its own encryption key, so this dialog only
// appears for a save copied out of that tree. The id is
// used locally to decrypt and re-encrypt that one file;
// it is never logged, saved in settings or sent anywhere.

using System.Windows;
using System.Windows.Controls;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    internal static class Bl4AccountIdPrompt
    {
        // Returns the account, or null when the player
        // cancels or the id is not a SteamID64 / Epic hex32.
        public static Oak2Account Ask(string fileName)
        {
            var box = new TextBox { Margin = new Thickness(0, 8, 0, 8) };
            var message = new TextBlock
            {
                Text = "This Borderlands 4 save (" + fileName + ") is not sitting in its " +
                       "SaveGames account folder, so I cannot read its account id from " +
                       "the path. Paste the SteamID64 (17 digits) or Epic account id " +
                       "(32 hex characters) of the account that made the save. I use it " +
                       "only to decrypt and re-encrypt this file on this PC — it is " +
                       "never logged or sent anywhere.",
                TextWrapping = TextWrapping.Wrap,
            };
            var ok = new Button
            {
                Content = "Open Save",
                Padding = new Thickness(12, 4, 12, 4),
                IsDefault = true,
            };
            var cancel = new Button
            {
                Content = "Cancel",
                Padding = new Thickness(12, 4, 12, 4),
                Margin = new Thickness(8, 0, 0, 0),
                IsCancel = true,
            };
            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            var panel = new StackPanel { Margin = new Thickness(16) };
            panel.Children.Add(message);
            panel.Children.Add(box);
            panel.Children.Add(buttons);

            var window = new Window
            {
                Title = "Borderlands 4 Account Id",
                Content = panel,
                Width = 520,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = Application.Current == null
                    ? null
                    : Application.Current.MainWindow,
            };
            window.SetResourceReference(Window.BackgroundProperty, "TjBackground");
            message.SetResourceReference(TextBlock.ForegroundProperty, "TjText");

            Oak2Account account = null;
            ok.Click += (sender, args) =>
            {
                if (Oak2Account.TryParse(box.Text, out account) == false)
                {
                    ThemedMessageBox.Show(
                        "That is not a SteamID64 (17 digits starting 7656) or an Epic " +
                        "account id (32 hex characters), so it cannot open a Borderlands 4 save.",
                        "Borderlands 4 Account Id",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    account = null;
                    return;
                }
                window.DialogResult = true;
            };
            box.Focus();
            return window.ShowDialog() == true ? account : null;
        }
    }
}
