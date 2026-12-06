// Added 2026-12-06 (1.4.3): the window behind the BL1
// Add Weapon / Add Item picker dialog. Plain window (not a
// Caliburn screen) over the Bl1InventoryViewModel, like
// GearBrowserWindow: the toolbar buttons open it, Add To
// Backpack (or a double-click on a type) adds the gear and
// closes, Close just dismisses.

using System.Windows;
using System.Windows.Input;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class Bl1PickerWindow : Window
    {
        private readonly Bl1InventoryViewModel _ViewModel;

        internal Bl1PickerWindow(Bl1InventoryViewModel viewModel)
        {
            this.InitializeComponent();
            this._ViewModel = viewModel;
            this.DataContext = viewModel;

            ThemedWindowChrome.ApplyDialog(this, "Add Weapon / Item");
            WheelScrolling.Enable(this);

            this.WeaponsButton.Click += (s, e) => this._ViewModel.PickerIsWeapon = true;
            this.ItemsButton.Click += (s, e) => this._ViewModel.PickerIsWeapon = false;
            this.AddButton.Click += (s, e) => this.AddAndClose();
            this.CloseButton.Click += (s, e) => this.Close();
            this.PreviewMouseDoubleClick += (s, e) =>
            {
                // Double-click adds only from a picker row, not
                // from expander headers or buttons.
                var current = e.OriginalSource as System.Windows.DependencyObject;
                while (current != null)
                {
                    if (current is System.Windows.Controls.ListBoxItem)
                    {
                        this.AddAndClose();
                        return;
                    }

                    current = System.Windows.Media.VisualTreeHelper.GetParent(current);
                }
            };
        }

        private void AddAndClose()
        {
            if (this._ViewModel.AddFromPicker() == true)
            {
                this.Close();
            }
        }
    }
}
