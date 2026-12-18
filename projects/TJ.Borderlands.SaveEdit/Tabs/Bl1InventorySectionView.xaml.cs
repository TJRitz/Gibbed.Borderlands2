using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class Bl1InventorySectionView : UserControl
    {
        public Bl1InventorySectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as Bl1InventorySectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.InventoryHost, model.Inventory);
            };
        }
    }
}
