// Borderlands 4 Progress section (2026-12-19): same slot as every other game, hosting the Borderlands 4 progress panel.

using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(Bl4ProgressSectionViewModel))]
    internal class Bl4ProgressSectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(Bl4ProgressViewModel))]
        public Bl4ProgressViewModel Progress { get; set; }

        public void ImportData(Oak2SaveFile save)
        {
            this.Progress.ImportData(save);
        }

        public void ExportData(Oak2SaveFile save)
        {
            this.Progress.ExportData(save);
        }

        public void ClearData()
        {
            this.Progress.ClearData();
        }
    }
}
