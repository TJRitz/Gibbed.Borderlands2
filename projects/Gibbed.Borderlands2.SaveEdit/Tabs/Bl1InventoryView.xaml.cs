using System.Windows.Controls;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class Bl1InventoryView : UserControl
    {
        public Bl1InventoryView()
        {
            this.InitializeComponent();
            // 1.4.3 fix8: no page-first wheel capture — the
            // area under the pointer scrolls first (see
            // WheelScrolling); the page takes the wheel only
            // when inner areas are at their limit.
        }
    }
}
