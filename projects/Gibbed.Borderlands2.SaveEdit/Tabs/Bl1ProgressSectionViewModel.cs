// Borderlands 1 Progress section (BL1 phase 1).

using TJ.Borderlands.SaveFormats.WillowOne;

namespace Gibbed.Borderlands2.SaveEdit
{
    [TjExport(typeof(Bl1ProgressSectionViewModel))]
    internal class Bl1ProgressSectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(Bl1ProgressViewModel))]
        public Bl1ProgressViewModel Progress { get; set; }

        public void ImportData(Bl1SaveGame save)
        {
            this.Progress.ImportData(save);
        }

        public void ExportData(Bl1SaveGame save)
        {
            this.Progress.ExportData(save);
        }

        public void ClearData()
        {
            this.Progress.ClearData();
        }
    }
}
