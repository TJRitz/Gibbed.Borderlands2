// Borderlands 1 Inventory section (BL1 phase 1).

using TJ.Borderlands.SaveFormats.WillowOne;

namespace Gibbed.Borderlands2.SaveEdit
{
    [TjExport(typeof(Bl1InventorySectionViewModel))]
    internal class Bl1InventorySectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(Bl1InventoryViewModel))]
        public Bl1InventoryViewModel Inventory { get; set; }

        public void ImportData(Bl1SaveGame save)
        {
            this.Inventory.ImportData(save);
        }

        public void ExportData(Bl1SaveGame save)
        {
            this.Inventory.ExportData(save);
        }

        public void ClearData()
        {
            this.Inventory.ClearData();
        }
    }
}
