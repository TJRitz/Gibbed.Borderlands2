// Borderlands 3 Character section (2026-12-18): same slot as every other game, hosting the Borderlands 3 character and currency panel.

using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(OakCharacterSectionViewModel))]
    internal class OakCharacterSectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(OakCharacterViewModel))]
        public OakCharacterViewModel Character { get; set; }

        public void ImportData(OakSaveFile save)
        {
            this.Character.ImportData(save);
        }

        public void ExportData(OakSaveFile save)
        {
            this.Character.ExportData(save);
        }

        public void ClearData()
        {
            this.Character.ClearData();
        }
    }
}
