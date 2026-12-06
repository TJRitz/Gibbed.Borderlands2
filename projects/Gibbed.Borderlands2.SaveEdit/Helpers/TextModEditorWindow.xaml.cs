using System.IO;
using System.Windows;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class TextModEditorWindow : Window
    {
        private readonly TextModEntry _Entry;
        private readonly Bl1TextModEntry _Bl1Entry;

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

        // BL1 exec mods use the same window; saves and
        // reverts route through Bl1TextMods instead of the
        // BL2 engine, and UpdatedBl1Entry carries the
        // re-parsed entry back to the card.
        internal TextModEditorWindow(Bl1TextModEntry entry)
        {
            this.InitializeComponent();
            this._Bl1Entry = entry;
            this.Title = "Edit Text Mod — " + entry.FileName;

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

        internal Bl1TextModEntry UpdatedBl1Entry { get; private set; }

        private void RefreshRevertVisibility()
        {
            var hasBackup = this._Bl1Entry != null
                ? Bl1TextMods.HasEditorBackup(this._Bl1Entry)
                : TextMods.HasEditorBackup(this._Entry);
            this.RevertButton.Visibility = hasBackup == true
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            string error;
            if (this._Bl1Entry != null)
            {
                var updated = Bl1TextMods.SaveEditedMod(this._Bl1Entry, this.EditorBox.Text, out error);
                if (updated == null)
                {
                    this.StatusText.Text = "Save failed: " + error;
                    return;
                }

                this.UpdatedBl1Entry = updated;
                this.DialogResult = true;
                this.Close();
                return;
            }

            var updatedEntry = TextMods.SaveEditedMod(this._Entry, this.EditorBox.Text, out error);
            if (updatedEntry == null)
            {
                this.StatusText.Text = "Save failed: " + error;
                return;
            }

            this.UpdatedEntry = updatedEntry;
            this.DialogResult = true;
            this.Close();
        }

        private void Revert_Click(object sender, RoutedEventArgs e)
        {
            string error;
            if (this._Bl1Entry != null)
            {
                var updated = Bl1TextMods.RevertEditedMod(this._Bl1Entry, out error);
                if (updated == null)
                {
                    this.StatusText.Text = "Revert failed: " + error;
                    return;
                }

                this.UpdatedBl1Entry = updated;
                this.DialogResult = true;
                this.Close();
                return;
            }

            var updatedEntry = TextMods.RevertEditedMod(this._Entry, out error);
            if (updatedEntry == null)
            {
                this.StatusText.Text = "Revert failed: " + error;
                return;
            }

            this.UpdatedEntry = updatedEntry;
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
