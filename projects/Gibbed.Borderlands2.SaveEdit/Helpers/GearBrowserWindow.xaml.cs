// Added 2026-12-01: weapon/item browser window (TJ Ritz's fork,
// zlib). A plain second window (not a Caliburn screen) so it can
// sit beside the main editor while Terry compares gear.

using System.Windows;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal partial class GearBrowserWindow : Window
    {
        public GearBrowserWindow(GearBrowserViewModel viewModel)
        {
            this.InitializeComponent();
            this.DataContext = viewModel;
        }
    }
}
