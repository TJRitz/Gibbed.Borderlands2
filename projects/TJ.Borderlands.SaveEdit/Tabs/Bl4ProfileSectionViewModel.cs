// Borderlands 4 Profile section (2026-12-19): same slot as every other game, hosting the Borderlands 4 profile panel.

using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(Bl4ProfileSectionViewModel))]
    internal class Bl4ProfileSectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(Bl4ProfileViewModel))]
        public Bl4ProfileViewModel Profile { get; set; }

        public void ImportData(Oak2SaveFile save)
        {
            this.Profile.ImportData(save);
        }

        public void ExportData(Oak2SaveFile save)
        {
            this.Profile.ExportData(save);
        }

        public void ClearData()
        {
            this.Profile.ClearData();
        }
    }
}
