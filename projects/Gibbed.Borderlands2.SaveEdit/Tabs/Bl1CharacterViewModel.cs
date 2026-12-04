// Borderlands 1 Character panel (BL1 phase 1): identity,
// level/XP, cash, skill points, pack sizes, head/colors,
// vehicle, ammo pools. Edits land in the Bl1SaveGame on save.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats.WillowOneSave;
using Gibbed.Borderlands2.GameInfo.Bl1;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(Bl1CharacterViewModel))]
    internal class Bl1CharacterViewModel : PropertyChangedBase
    {
        private string _CharacterName = string.Empty;
        private string _PlayerClass;
        private int _Level = 1;
        private int _Experience;
        private int _SkillPoints;
        private int _Cash;
        private bool _FinishedPlaythrough1;
        private int _BackpackSize = 12;
        private int _EquipSlots = 2;
        private int _Head;
        private int _Color1;
        private int _Color2;
        private int _Color3;
        private int _VehicleColor1;
        private int _VehicleColor2;
        private int _VehicleType1;
        private int _VehicleType2;
        private string _CurrentLocation = string.Empty;
        private string _EditionText = "No save open";
        private string _SaveIdentityText = string.Empty;

        public ObservableCollection<Bl1AmmoPoolRow> AmmoPools { get; } =
            new ObservableCollection<Bl1AmmoPoolRow>();

        public IEnumerable<KeyValuePair<string, string>> PlayerClasses
        {
            get { return Bl1Data.PlayerClasses; }
        }

        public string CharacterName
        {
            get { return this._CharacterName; }
            set { if (this._CharacterName != value) { this._CharacterName = value; this.NotifyOfPropertyChange(nameof(CharacterName)); } }
        }

        public string PlayerClass
        {
            get { return this._PlayerClass; }
            set { if (this._PlayerClass != value) { this._PlayerClass = value; this.NotifyOfPropertyChange(nameof(PlayerClass)); } }
        }

        public int Level
        {
            get { return this._Level; }
            set { if (this._Level != value) { this._Level = value; this.NotifyOfPropertyChange(nameof(Level)); } }
        }

        public int Experience
        {
            get { return this._Experience; }
            set { if (this._Experience != value) { this._Experience = value; this.NotifyOfPropertyChange(nameof(Experience)); } }
        }

        public int SkillPoints
        {
            get { return this._SkillPoints; }
            set { if (this._SkillPoints != value) { this._SkillPoints = value; this.NotifyOfPropertyChange(nameof(SkillPoints)); } }
        }

        public int Cash
        {
            get { return this._Cash; }
            set { if (this._Cash != value) { this._Cash = value; this.NotifyOfPropertyChange(nameof(Cash)); } }
        }

        public bool FinishedPlaythrough1
        {
            get { return this._FinishedPlaythrough1; }
            set { if (this._FinishedPlaythrough1 != value) { this._FinishedPlaythrough1 = value; this.NotifyOfPropertyChange(nameof(FinishedPlaythrough1)); } }
        }

        public int BackpackSize
        {
            get { return this._BackpackSize; }
            set { if (this._BackpackSize != value) { this._BackpackSize = value; this.NotifyOfPropertyChange(nameof(BackpackSize)); } }
        }

        public int EquipSlots
        {
            get { return this._EquipSlots; }
            set { if (this._EquipSlots != value) { this._EquipSlots = value; this.NotifyOfPropertyChange(nameof(EquipSlots)); } }
        }

        public int Head
        {
            get { return this._Head; }
            set { if (this._Head != value) { this._Head = value; this.NotifyOfPropertyChange(nameof(Head)); } }
        }

        public int Color1
        {
            get { return this._Color1; }
            set { if (this._Color1 != value) { this._Color1 = value; this.NotifyOfPropertyChange(nameof(Color1)); } }
        }

        public int Color2
        {
            get { return this._Color2; }
            set { if (this._Color2 != value) { this._Color2 = value; this.NotifyOfPropertyChange(nameof(Color2)); } }
        }

        public int Color3
        {
            get { return this._Color3; }
            set { if (this._Color3 != value) { this._Color3 = value; this.NotifyOfPropertyChange(nameof(Color3)); } }
        }

        public int VehicleColor1
        {
            get { return this._VehicleColor1; }
            set { if (this._VehicleColor1 != value) { this._VehicleColor1 = value; this.NotifyOfPropertyChange(nameof(VehicleColor1)); } }
        }

        public int VehicleColor2
        {
            get { return this._VehicleColor2; }
            set { if (this._VehicleColor2 != value) { this._VehicleColor2 = value; this.NotifyOfPropertyChange(nameof(VehicleColor2)); } }
        }

        public int VehicleType1
        {
            get { return this._VehicleType1; }
            set { if (this._VehicleType1 != value) { this._VehicleType1 = value; this.NotifyOfPropertyChange(nameof(VehicleType1)); } }
        }

        public int VehicleType2
        {
            get { return this._VehicleType2; }
            set { if (this._VehicleType2 != value) { this._VehicleType2 = value; this.NotifyOfPropertyChange(nameof(VehicleType2)); } }
        }

        public string CurrentLocation
        {
            get { return this._CurrentLocation; }
            set { if (this._CurrentLocation != value) { this._CurrentLocation = value; this.NotifyOfPropertyChange(nameof(CurrentLocation)); } }
        }

        public string EditionText
        {
            get { return this._EditionText; }
            private set { if (this._EditionText != value) { this._EditionText = value; this.NotifyOfPropertyChange(nameof(EditionText)); } }
        }

        public string SaveIdentityText
        {
            get { return this._SaveIdentityText; }
            private set { if (this._SaveIdentityText != value) { this._SaveIdentityText = value; this.NotifyOfPropertyChange(nameof(SaveIdentityText)); } }
        }

        public void ImportData(Bl1SaveGame save)
        {
            this.CharacterName = save.CharacterName ?? string.Empty;
            this.PlayerClass = save.PlayerClass;
            this.Level = save.Level;
            this.Experience = save.Experience;
            this.SkillPoints = save.SkillPoints;
            this.Cash = save.Cash;
            this.FinishedPlaythrough1 = save.FinishedPlaythrough1 != 0;
            this.BackpackSize = save.BackpackSize;
            this.EquipSlots = save.EquipSlots;
            this.Head = save.Head;
            this.Color1 = save.Colors[0];
            this.Color2 = save.Colors[1];
            this.Color3 = save.Colors[2];
            this.VehicleColor1 = save.Vehicle[0];
            this.VehicleColor2 = save.Vehicle[1];
            this.VehicleType1 = save.Vehicle[2];
            this.VehicleType2 = save.Vehicle[3];
            this.CurrentLocation = save.CurrentLocation ?? string.Empty;

            this.AmmoPools.Clear();
            foreach (var pool in save.AmmoPools)
            {
                this.AmmoPools.Add(new Bl1AmmoPoolRow(pool));
            }

            this.EditionText = save.IsEnhanced == true
                ? "GOTY Enhanced (revision " + save.Revision + ")"
                : "Original 2009 GOTY (revision " + save.Revision + ")";
            var hours = save.TotalPlayTime / 3600;
            var minutes = (save.TotalPlayTime % 3600) / 60;
            this.SaveIdentityText =
                "Save slot " + save.SaveNumber +
                " · playtime " + hours + "h " + minutes + "m" +
                " · last saved " + FormatSaveDate(save.LastPlayedDate) +
                " · " + Bl1Data.ClassDisplayName(save.PlayerClass);
        }

        public void ExportData(Bl1SaveGame save)
        {
            save.CharacterName = this.CharacterName ?? string.Empty;
            if (string.IsNullOrEmpty(this.PlayerClass) == false)
            {
                save.PlayerClass = this.PlayerClass;
            }

            save.Level = this.Level;
            save.Experience = this.Experience;
            save.SkillPoints = this.SkillPoints;
            save.Cash = this.Cash;
            save.FinishedPlaythrough1 = this.FinishedPlaythrough1 == true ? 1 : 0;
            save.BackpackSize = this.BackpackSize;
            save.EquipSlots = this.EquipSlots;
            save.Head = this.Head;
            save.Colors[0] = this.Color1;
            save.Colors[1] = this.Color2;
            save.Colors[2] = this.Color3;
            save.Vehicle[0] = this.VehicleColor1;
            save.Vehicle[1] = this.VehicleColor2;
            save.Vehicle[2] = this.VehicleType1;
            save.Vehicle[3] = this.VehicleType2;
            save.CurrentLocation = this.CurrentLocation ?? string.Empty;

            foreach (var row in this.AmmoPools)
            {
                row.ExportData();
            }
        }

        public void ClearData()
        {
            this.CharacterName = string.Empty;
            this.PlayerClass = null;
            this.Level = 1;
            this.Experience = 0;
            this.SkillPoints = 0;
            this.Cash = 0;
            this.FinishedPlaythrough1 = false;
            this.BackpackSize = 12;
            this.EquipSlots = 2;
            this.Head = 0;
            this.Color1 = 0;
            this.Color2 = 0;
            this.Color3 = 0;
            this.VehicleColor1 = 0;
            this.VehicleColor2 = 0;
            this.VehicleType1 = 0;
            this.VehicleType2 = 0;
            this.CurrentLocation = string.Empty;
            this.AmmoPools.Clear();
            this.EditionText = "No save open";
            this.SaveIdentityText = string.Empty;
        }

        private static string FormatSaveDate(string raw)
        {
            if (raw != null && raw.Length == 14)
            {
                return raw.Substring(0, 4) + "-" + raw.Substring(4, 2) + "-" + raw.Substring(6, 2) +
                       " " + raw.Substring(8, 2) + ":" + raw.Substring(10, 2) + ":" + raw.Substring(12, 2);
            }

            return raw ?? string.Empty;
        }
    }

    internal class Bl1AmmoPoolRow : PropertyChangedBase
    {
        private readonly Bl1AmmoPool _Pool;
        private float _Remaining;
        private int _SduLevel;

        public Bl1AmmoPoolRow(Bl1AmmoPool pool)
        {
            this._Pool = pool;
            this._Remaining = pool.Remaining;
            this._SduLevel = pool.SduLevel;
        }

        public string DisplayName
        {
            get { return Bl1Data.PrettifyPath(this._Pool.Pool); }
        }

        public string ResourcePath
        {
            get { return this._Pool.Resource; }
        }

        public float Remaining
        {
            get { return this._Remaining; }
            set { if (this._Remaining != value) { this._Remaining = value; this.NotifyOfPropertyChange(nameof(Remaining)); } }
        }

        public int SduLevel
        {
            get { return this._SduLevel; }
            set { if (this._SduLevel != value) { this._SduLevel = value; this.NotifyOfPropertyChange(nameof(SduLevel)); } }
        }

        public void ExportData()
        {
            this._Pool.Remaining = this._Remaining;
            this._Pool.SduLevel = this._SduLevel;
        }
    }
}
