using System.IO;
using System.Windows;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class TextModEditorWindow : Window
    {
        private readonly TextModEntry _Entry;

        internal TextModEditorWindow(TextModEntry entry)
        {
            this.InitializeComponent();
            this._Entry = entry;
            this.Title = "Edit Text Mod — " + entry.FileName;

            // Themed title bar, same as the main window.
            ThemedWindowChrome.Apply(this, "Edit Text Mod");
            this.HeaderText.Text = entry.DisplayName + "  (" + entry.FileName + ") — " + entry.CountsText;
            try
            {
                this.EditorBox.Text = File.ReadAllText(entry.FilePath);
            }
            catch (System.Exception ex)
            {
                this.StatusText.Text = "Could not read the file: " + ex.Message;
            }

            this.RefreshRevertVisibility();
        }

        // The re-parsed entry after a successful save/revert.
        internal TextModEntry UpdatedEntry { get; private set; }

        private void RefreshRevertVisibility()
        {
            this.RevertButton.Visibility = TextMods.HasEditorBackup(this._Entry) == true
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            string error;
            var updated = TextMods.SaveEditedMod(this._Entry, this.EditorBox.Text, out error);
            if (updated == null)
            {
                this.StatusText.Text = "Save failed: " + error;
                return;
            }

            this.UpdatedEntry = updated;
            this.DialogResult = true;
            this.Close();
        }

        private void Revert_Click(object sender, RoutedEventArgs e)
        {
            string error;
            var updated = TextMods.RevertEditedMod(this._Entry, out error);
            if (updated == null)
            {
                this.StatusText.Text = "Revert failed: " + error;
                return;
            }

            this.UpdatedEntry = updated;
            this.DialogResult = true;
            this.Close();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}
