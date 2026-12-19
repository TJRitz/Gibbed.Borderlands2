using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class Bl4InventorySectionView : UserControl
    {
        public Bl4InventorySectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                var model = this.DataContext as Bl4InventorySectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.InventoryHost, model.Inventory);
            };
        }
    }
}
