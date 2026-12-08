// Added 2026-12-01: weapon/item browser window (TJ Ritz's fork,
// zlib). A plain second window (not a Caliburn screen) so it can
// sit beside the main editor while Terry compares gear.

using System.Windows;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class GearBrowserWindow : Window
    {
        internal GearBrowserWindow(GearBrowserViewModel viewModel)
        {
            this.InitializeComponent();
            this.DataContext = viewModel;

            // Themed title bar, same as the main window — without
            // this the OS paints its own accent-coloured caption
            // (bright red on Terry's machine, Dec 5 2026).
            ThemedWindowChrome.Apply(this, "Weapon / Item Browser");

            // Scroll from anywhere, same as the main window.
            WheelScrolling.Enable(this);
            // Save shortcuts (2026-12-08): same fix as the
            // Parts Guide - Ctrl+S from this window routes
            // to the shell save. See ShellSaveShortcuts.
            ShellSaveShortcuts.Attach(this);
        }
    }
}
