// Borderlands 4 Character section (2026-12-19): same slot as every other game, hosting the Borderlands 4 character panel.

using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(Bl4CharacterSectionViewModel))]
    internal class Bl4CharacterSectionViewModel : TjPropertyChangedBase
    {
        [TjImport(typeof(Bl4CharacterViewModel))]
        public Bl4CharacterViewModel Character { get; set; }

        public void ImportData(Oak2SaveFile save)
        {
            this.Character.ImportData(save);
        }

        public void ExportData(Oak2SaveFile save)
        {
            this.Character.ExportData(save);
        }

        public void ClearData()
        {
            this.Character.ClearData();
        }
    }
}
