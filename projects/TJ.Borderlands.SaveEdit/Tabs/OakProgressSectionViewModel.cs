// Borderlands 3 Progress section (2026-12-18): playthroughs, missions, challenges and Mayhem.

using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(OakProgressSectionViewModel))]
    internal class OakProgressSectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(OakProgressViewModel))]
        public OakProgressViewModel Progress { get; set; }

        public void ImportData(OakSaveFile save)
        {
            this.Progress.ImportData(save);
        }

        public void ExportData(OakSaveFile save)
        {
            this.Progress.ExportData(save);
        }

        public void ClearData()
        {
            this.Progress.ClearData();
        }
    }
}
