using System.Windows.Controls;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class Bl1InventoryView : UserControl
    {
        public Bl1InventoryView()
        {
            this.InitializeComponent();
            // 1.4.3: the wheel scrolls the page, not the inner lists.
            WheelScrolling.SetPageFirst(this, true);
        }
    }
}
