// Borderlands 1 Character section (BL1 phase 1): same slot
// as the BL2 Character section, hosting the BL1 character
// panel.

using System.ComponentModel.Composition;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats.WillowOneSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(Bl1CharacterSectionViewModel))]
    internal class Bl1CharacterSectionViewModel : PropertyChangedBase
    {
        [Import(typeof(Bl1CharacterViewModel))]
        public Bl1CharacterViewModel Character { get; set; }

        public void ImportData(Bl1SaveGame save)
        {
            this.Character.ImportData(save);
        }

        public void ExportData(Bl1SaveGame save)
        {
            this.Character.ExportData(save);
        }

        public void ClearData()
        {
            this.Character.ClearData();
        }
    }
}
