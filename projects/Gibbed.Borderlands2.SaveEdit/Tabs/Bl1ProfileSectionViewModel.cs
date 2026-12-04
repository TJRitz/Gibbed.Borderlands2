// Borderlands 1 Profile section (BL1 phase 1).

using System.ComponentModel.Composition;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats.WillowOneSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(Bl1ProfileSectionViewModel))]
    internal class Bl1ProfileSectionViewModel : PropertyChangedBase
    {
        [Import(typeof(Bl1ProfileViewModel))]
        public Bl1ProfileViewModel Profile { get; set; }

        public void ImportData(Bl1SaveGame save)
        {
            this.Profile.ImportData(save);
        }

        public void ExportData(Bl1SaveGame save)
        {
            this.Profile.ExportData(save);
        }

        public void ClearData()
        {
            this.Profile.ClearData();
        }
    }
}
