// Borderlands 4 Inventory section (2026-12-19): same slot as every other game, hosting the Borderlands 4 inventory panel.

using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(Bl4InventorySectionViewModel))]
    internal class Bl4InventorySectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(Bl4InventoryViewModel))]
        public Bl4InventoryViewModel Inventory { get; set; }

        public void ImportData(Oak2SaveFile save)
        {
            this.Inventory.ImportData(save);
        }

        public void ExportData(Oak2SaveFile save)
        {
            this.Inventory.ExportData(save);
        }

        public void ClearData()
        {
            this.Inventory.ClearData();
        }
    }
}
