// Borderlands 1 Character section (BL1 phase 1): same slot
// as the BL2 Character section, hosting the BL1 character
// panel. Skills joined it in 1.4.1 (2026-12-06), matching
// where BL2/TPS put Skills — BL1 follows the BL2 standard.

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

        [Import(typeof(Bl1SkillsViewModel))]
        public Bl1SkillsViewModel Skills { get; set; }

        public void ImportData(Bl1SaveGame save)
        {
            this.Character.ImportData(save);
            this.Skills.ImportData(save);
        }

        public void ExportData(Bl1SaveGame save)
        {
            this.Character.ExportData(save);
            this.Skills.ExportData(save);
        }

        public void ClearData()
        {
            this.Character.ClearData();
            this.Skills.ClearData();
        }
    }
}
