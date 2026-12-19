// Borderlands 3 Profile section (2026-12-18): keys, Guardian Rank, Vault Cards and bank summary.

using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(OakProfileSectionViewModel))]
    internal class OakProfileSectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(OakProfileViewModel))]
        public OakProfileViewModel Profile { get; set; }

        public void ImportData(OakSaveFile save)
        {
            this.Profile.ImportData(save);
        }

        public void ExportData(OakSaveFile save)
        {
            this.Profile.ExportData(save);
        }

        public void ClearData()
        {
            this.Profile.ClearData();
        }
    }
}
