// Borderlands 1 Progress section (BL1 phase 1).

using System.ComponentModel.Composition;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats.WillowOneSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(Bl1ProgressSectionViewModel))]
    internal class Bl1ProgressSectionViewModel : PropertyChangedBase
    {
        [Import(typeof(Bl1ProgressViewModel))]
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
