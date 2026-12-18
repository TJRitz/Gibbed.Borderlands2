// Borderlands 1 Profile section (BL1 phase 1).

using TJ.Borderlands.SaveFormats.WillowOne;

namespace Gibbed.Borderlands2.SaveEdit
{
    [TjExport(typeof(Bl1ProfileSectionViewModel))]
    internal class Bl1ProfileSectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(Bl1ProfileViewModel))]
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
