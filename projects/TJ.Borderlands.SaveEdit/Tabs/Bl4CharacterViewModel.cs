// Borderlands 4 Character panel (2026-12-19): name, class,
// level and experience, specialization, cash and eridium,
// and ammo. Same Character section slot as every other
// game. Edits are YAML text-splices: only changed fields
// rewrite, everything else in the payload stays exactly as
// stored. Level and experience are separate stored values
// and the experience curve is not proven yet, so editing
// one does not invent the other — the panel says so, and
// values past the known cap are kept as stored.

using System;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(Bl4CharacterViewModel))]
    internal class Bl4CharacterViewModel : TjPropertyChangedBase
    {
        private string _CharacterName = string.Empty;
        private string _ImportedName = string.Empty;
        private string _ClassText = "No Save Open";
        private string _SaveIdentityText = string.Empty;
        private string _CapWarningText = string.Empty;

        private int _Level;
        private long _ImportedLevel;
        private int _ExperiencePoints;
        private long _ImportedExperience;
        private int _SpecializationLevel;
        private long _ImportedSpecializationLevel;
        private int _SpecializationPoints;
        private long _ImportedSpecializationPoints;
        private int _Cash;
        private long _ImportedCash;
        private int _Eridium;
        private long _ImportedEridium;

        private readonly int[] _Ammo = new int[6];
        private readonly long[] _ImportedAmmo = new long[6];
        private static readonly string[] _AmmoKeys =
        {
            "assaultrifle", "pistol", "shotgun", "smg", "sniper", "repairkit",
        };

        public string CharacterName
        {
            get { return this._CharacterName; }
            set
            {
                if (this._CharacterName != value)
                {
                    this._CharacterName = value ?? string.Empty;
                    this.NotifyOfPropertyChange(nameof(CharacterName));
                }
            }
        }

        public string ClassText
        {
            get { return this._ClassText; }
            private set
            {
                if (this._ClassText != value)
                {
                    this._ClassText = value;
                    this.NotifyOfPropertyChange(nameof(ClassText));
                }
            }
        }

        public string SaveIdentityText
        {
            get { return this._SaveIdentityText; }
            private set
            {
                if (this._SaveIdentityText != value)
                {
                    this._SaveIdentityText = value;
                    this.NotifyOfPropertyChange(nameof(SaveIdentityText));
                }
            }
        }

        public string CapWarningText
        {
            get { return this._CapWarningText; }
            private set
            {
                if (this._CapWarningText != value)
                {
                    this._CapWarningText = value;
                    this.NotifyOfPropertyChange(nameof(CapWarningText));
                }
            }
        }

        private void SetBox(ref int field, int value, string propertyName)
        {
            var clamped = Math.Max(0, value);
            if (field != clamped)
            {
                field = clamped;
                this.NotifyOfPropertyChange(propertyName);
                this.RefreshCapWarning();
            }
        }

        public int Level
        {
            get { return this._Level; }
            set { this.SetBox(ref this._Level, value, nameof(Level)); }
        }

        public int ExperiencePoints
        {
            get { return this._ExperiencePoints; }
            set { this.SetBox(ref this._ExperiencePoints, value, nameof(ExperiencePoints)); }
        }

        public int SpecializationLevel
        {
            get { return this._SpecializationLevel; }
            set { this.SetBox(ref this._SpecializationLevel, value, nameof(SpecializationLevel)); }
        }

        public int SpecializationPoints
        {
            get { return this._SpecializationPoints; }
            set { this.SetBox(ref this._SpecializationPoints, value, nameof(SpecializationPoints)); }
        }

        public int Cash
        {
            get { return this._Cash; }
            set { this.SetBox(ref this._Cash, value, nameof(Cash)); }
        }

        public int Eridium
        {
            get { return this._Eridium; }
            set { this.SetBox(ref this._Eridium, value, nameof(Eridium)); }
        }

        private int GetAmmo(int index) { return this._Ammo[index]; }

        private void SetAmmo(int index, int value, string propertyName)
        {
            var clamped = Math.Max(0, value);
            if (this._Ammo[index] != clamped)
            {
                this._Ammo[index] = clamped;
                this.NotifyOfPropertyChange(propertyName);
            }
        }

        public int AmmoAssaultRifle
        {
            get { return this.GetAmmo(0); }
            set { this.SetAmmo(0, value, nameof(AmmoAssaultRifle)); }
        }

        public int AmmoPistol
        {
            get { return this.GetAmmo(1); }
            set { this.SetAmmo(1, value, nameof(AmmoPistol)); }
        }

        public int AmmoShotgun
        {
            get { return this.GetAmmo(2); }
            set { this.SetAmmo(2, value, nameof(AmmoShotgun)); }
        }

        public int AmmoSmg
        {
            get { return this.GetAmmo(3); }
            set { this.SetAmmo(3, value, nameof(AmmoSmg)); }
        }

        public int AmmoSniper
        {
            get { return this.GetAmmo(4); }
            set { this.SetAmmo(4, value, nameof(AmmoSniper)); }
        }

        public int AmmoRepairKit
        {
            get { return this.GetAmmo(5); }
            set { this.SetAmmo(5, value, nameof(AmmoRepairKit)); }
        }

        private void RefreshCapWarning()
        {
            int cap = Games.GameModules.For(
                TJ.Borderlands.GameInfo.GameKind.Borderlands4).LevelCap;
            this.CapWarningText = this._Level > cap
                ? "Level " + this._Level + " is past the Level " + cap +
                  " cap I know about. I keep it exactly as stored and save it " +
                  "back the same way — this is a warning, not a block."
                : string.Empty;
        }

        public void ImportData(Oak2SaveFile save)
        {
            var yaml = save.YamlText;
            this._ImportedName = Oak2Yaml.GetScalar(yaml, "state", "char_name") ?? string.Empty;
            this.CharacterName = this._ImportedName;
            this.ClassText = Bl4SaveFields.ClassDisplayName(
                Oak2Yaml.GetScalar(yaml, "state", "class"));

            this._ImportedLevel = Bl4SaveFields.GetListEntryLong(
                yaml, "Character", "level", 0, "state", "experience");
            this._Level = Bl4SaveFields.ClampToBox(this._ImportedLevel);
            this.NotifyOfPropertyChange(nameof(Level));
            this._ImportedExperience = Bl4SaveFields.GetListEntryLong(
                yaml, "Character", "points", 0, "state", "experience");
            this._ExperiencePoints = Bl4SaveFields.ClampToBox(this._ImportedExperience);
            this.NotifyOfPropertyChange(nameof(ExperiencePoints));
            this._ImportedSpecializationLevel = Bl4SaveFields.GetListEntryLong(
                yaml, "Specialization", "level", 0, "state", "experience");
            this._SpecializationLevel = Bl4SaveFields.ClampToBox(this._ImportedSpecializationLevel);
            this.NotifyOfPropertyChange(nameof(SpecializationLevel));
            this._ImportedSpecializationPoints = Bl4SaveFields.GetListEntryLong(
                yaml, "Specialization", "points", 0, "state", "experience");
            this._SpecializationPoints = Bl4SaveFields.ClampToBox(this._ImportedSpecializationPoints);
            this.NotifyOfPropertyChange(nameof(SpecializationPoints));

            this._ImportedCash = Bl4SaveFields.GetLong(yaml, 0, "state", "currencies", "cash");
            this._Cash = Bl4SaveFields.ClampToBox(this._ImportedCash);
            this.NotifyOfPropertyChange(nameof(Cash));
            this._ImportedEridium = Bl4SaveFields.GetLong(yaml, 0, "state", "currencies", "eridium");
            this._Eridium = Bl4SaveFields.ClampToBox(this._ImportedEridium);
            this.NotifyOfPropertyChange(nameof(Eridium));

            for (int i = 0; i < _AmmoKeys.Length; i++)
            {
                this._ImportedAmmo[i] = Bl4SaveFields.GetLong(yaml, 0, "state", "ammo", _AmmoKeys[i]);
                this._Ammo[i] = Bl4SaveFields.ClampToBox(this._ImportedAmmo[i]);
            }
            this.NotifyOfPropertyChange(nameof(AmmoAssaultRifle));
            this.NotifyOfPropertyChange(nameof(AmmoPistol));
            this.NotifyOfPropertyChange(nameof(AmmoShotgun));
            this.NotifyOfPropertyChange(nameof(AmmoSmg));
            this.NotifyOfPropertyChange(nameof(AmmoSniper));
            this.NotifyOfPropertyChange(nameof(AmmoRepairKit));

            double playtime;
            double.TryParse(
                Oak2Yaml.GetScalar(yaml, "state", "total_playtime"),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out playtime);
            var hours = (long)playtime / 3600;
            var minutes = ((long)playtime % 3600) / 60;
            this.SaveIdentityText =
                "Borderlands 4 · Played " + hours + " Hour(s), " + minutes +
                " Minute(s) · " +
                Bl4SaveFields.CountSerials(yaml, "Backpack") +
                " Item(s) In The Backpack";
            this.RefreshCapWarning();
        }

        public void ExportData(Oak2SaveFile save)
        {
            var yaml = save.YamlText;
            yaml = Bl4SaveFields.SetTextIfChanged(
                yaml, this._CharacterName, this._ImportedName, "state", "char_name");
            yaml = Bl4SaveFields.SetListEntryLongIfChanged(
                yaml, "Character", "level", this._Level, this._ImportedLevel,
                "state", "experience");
            yaml = Bl4SaveFields.SetListEntryLongIfChanged(
                yaml, "Character", "points", this._ExperiencePoints,
                this._ImportedExperience, "state", "experience");
            yaml = Bl4SaveFields.SetListEntryLongIfChanged(
                yaml, "Specialization", "level", this._SpecializationLevel,
                this._ImportedSpecializationLevel, "state", "experience");
            yaml = Bl4SaveFields.SetListEntryLongIfChanged(
                yaml, "Specialization", "points", this._SpecializationPoints,
                this._ImportedSpecializationPoints, "state", "experience");
            yaml = Bl4SaveFields.SetLongIfChanged(
                yaml, this._Cash, this._ImportedCash, "state", "currencies", "cash");
            yaml = Bl4SaveFields.SetLongIfChanged(
                yaml, this._Eridium, this._ImportedEridium,
                "state", "currencies", "eridium");
            for (int i = 0; i < _AmmoKeys.Length; i++)
            {
                yaml = Bl4SaveFields.SetLongIfChanged(
                    yaml, this._Ammo[i], this._ImportedAmmo[i],
                    "state", "ammo", _AmmoKeys[i]);
            }
            save.YamlText = yaml;
        }

        public void ClearData()
        {
            this.CharacterName = string.Empty;
            this._ImportedName = string.Empty;
            this.ClassText = "No Save Open";
            this.SaveIdentityText = string.Empty;
            this.CapWarningText = string.Empty;
            this._Level = 0;
            this._ExperiencePoints = 0;
            this._SpecializationLevel = 0;
            this._SpecializationPoints = 0;
            this._Cash = 0;
            this._Eridium = 0;
            for (int i = 0; i < this._Ammo.Length; i++)
            {
                this._Ammo[i] = 0;
            }
            this.NotifyOfPropertyChange(nameof(Level));
            this.NotifyOfPropertyChange(nameof(ExperiencePoints));
            this.NotifyOfPropertyChange(nameof(SpecializationLevel));
            this.NotifyOfPropertyChange(nameof(SpecializationPoints));
            this.NotifyOfPropertyChange(nameof(Cash));
            this.NotifyOfPropertyChange(nameof(Eridium));
            this.NotifyOfPropertyChange(nameof(AmmoAssaultRifle));
            this.NotifyOfPropertyChange(nameof(AmmoPistol));
            this.NotifyOfPropertyChange(nameof(AmmoShotgun));
            this.NotifyOfPropertyChange(nameof(AmmoSmg));
            this.NotifyOfPropertyChange(nameof(AmmoSniper));
            this.NotifyOfPropertyChange(nameof(AmmoRepairKit));
        }
    }
}
