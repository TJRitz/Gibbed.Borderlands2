// Borderlands 1 Inventory section (BL1 phase 1).

using System.ComponentModel.Composition;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats.WillowOneSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(Bl1InventorySectionViewModel))]
    internal class Bl1InventorySectionViewModel : PropertyChangedBase
    {
        [Import(typeof(Bl1InventoryViewModel))]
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
