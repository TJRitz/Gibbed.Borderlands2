using System.Windows.Controls;

namespace TJ.Borderlands.SaveEdit
{
    public partial class OakInventorySectionView : UserControl
    {
        public OakInventorySectionView()
        {
            this.InitializeComponent();
            this.Loaded += (s, e) =>
            {
                ErrorLog.LogAction("SECTION loaded OakInventorySectionView");
                var model = this.DataContext as OakInventorySectionViewModel;
                if (model == null)
                {
                    return;
                }

                SectionHost.Host(this.InventoryHost, model.Inventory);
            };
        }
    }
}
