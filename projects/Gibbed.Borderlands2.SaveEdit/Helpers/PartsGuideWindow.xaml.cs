// Parts Guide window code-behind (TJ Ritz's fork, 2026-12-06).
// A plain second window (not a Caliburn screen), same pattern as
// the weapon/item browser, so it can sit beside the editor
// while Terry compares parts.

using System.Windows;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class PartsGuideWindow : Window
    {
        internal PartsGuideWindow(PartsGuideViewModel viewModel)
        {
            this.InitializeComponent();
            this.DataContext = viewModel;
            ThemedWindowChrome.Apply(this, "Parts Guide");
            WheelScrolling.Enable(this);
            // Save shortcuts (2026-12-08): Ctrl+S must save
            // from here too - this window holds focus right
            // after Apply, and the shell's handler never sees
            // the keystroke. See ShellSaveShortcuts.
            ShellSaveShortcuts.Attach(this);
        }
    }
}
