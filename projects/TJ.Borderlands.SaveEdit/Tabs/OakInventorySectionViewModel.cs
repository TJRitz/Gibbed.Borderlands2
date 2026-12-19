// Borderlands 3 Inventory section (2026-12-18): backpack summary, equipped slots and character SDUs.

using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(OakInventorySectionViewModel))]
    internal class OakInventorySectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(OakInventoryViewModel))]
        public OakInventoryViewModel Inventory { get; set; }

        public void ImportData(OakSaveFile save)
        {
            this.Inventory.ImportData(save);
        }

        public void ExportData(OakSaveFile save)
        {
            this.Inventory.ExportData(save);
        }

        public void ClearData()
        {
            this.Inventory.ClearData();
        }
    }
}
