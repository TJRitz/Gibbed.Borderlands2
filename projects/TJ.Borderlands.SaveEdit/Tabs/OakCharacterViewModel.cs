// Borderlands 3 Character panel (2026-12-18): name, class,
// level and experience, skill points, and the Currency card
// (Money and Eridium). Same Character section slot as every
// other game. Edits land in the OakSaveFile on save; the raw
// field tree carries everything this panel does not touch
// exactly as stored.

using System;
using TJ.Borderlands.GameInfo.Oak;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(OakCharacterViewModel))]
    internal class OakCharacterViewModel : TjPropertyChangedBase
    {
        private string _CharacterName = string.Empty;
        private string _ClassText = "No Save Open";
        private string _SaveIdentityText = string.Empty;
        private int _Experience;
        private int _AbilityPoints;
        private int _SpentAbilityPoints;
        private int _Money;
        private int _Eridium;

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

        // Level is derived from experience; editing experience
        // moves the level the same way earning it in game does.
        public int Level
        {
            get { return OakData.Borderlands3LevelForExperience(this._Experience); }
        }

        public string LevelText
        {
            get
            {
                return "Level " + this.Level + " of " +
                       OakData.Borderlands3LevelCap;
            }
        }

        public int Experience
        {
            get { return this._Experience; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._Experience != clamped)
                {
                    this._Experience = clamped;
                    this.NotifyOfPropertyChange(nameof(Experience));
                    this.NotifyOfPropertyChange(nameof(Level));
                    this.NotifyOfPropertyChange(nameof(LevelText));
                }
            }
        }

        public int AbilityPoints
        {
            get { return this._AbilityPoints; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._AbilityPoints != clamped)
                {
                    this._AbilityPoints = clamped;
                    this.NotifyOfPropertyChange(nameof(AbilityPoints));
                }
            }
        }

        public string SpentAbilityPointsText
        {
            get
            {
                return this._SpentAbilityPoints +
                       " Skill Point(s) Spent In The Trees";
            }
        }

        public int Money
        {
            get { return this._Money; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._Money != clamped)
                {
                    this._Money = clamped;
                    this.NotifyOfPropertyChange(nameof(Money));
                }
            }
        }

        public int Eridium
        {
            get { return this._Eridium; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._Eridium != clamped)
                {
                    this._Eridium = clamped;
                    this.NotifyOfPropertyChange(nameof(Eridium));
                }
            }
        }

        public void ImportData(OakSaveFile save)
        {
            this.CharacterName = save.CharacterName;
            this.ClassText = OakData.Borderlands3ClassDisplayName(save.PlayerClassPath);
            this.Experience = save.ExperiencePoints;
            this.AbilityPoints = save.AbilityPoints;
            this._SpentAbilityPoints = save.SpentAbilityPoints;
            this.NotifyOfPropertyChange(nameof(SpentAbilityPointsText));
            this.Money = save.GetCategoryQuantity(OakSaveFile.MoneyCategoryHash);
            this.Eridium = save.GetCategoryQuantity(OakSaveFile.EridiumCategoryHash);

            var hours = save.TimePlayedSeconds / 3600;
            var minutes = (save.TimePlayedSeconds % 3600) / 60;
            this.SaveIdentityText =
                "Borderlands 3 · Save Slot " + save.SaveGameId +
                " · Played " + hours + " Hour(s), " + minutes + " Minute(s)" +
                " · " + save.ItemCount + " Item(s) Carried";
        }

        public void ExportData(OakSaveFile save)
        {
            save.CharacterName = this._CharacterName;
            save.ExperiencePoints = this._Experience;
            save.AbilityPoints = this._AbilityPoints;
            save.SetCategoryQuantity(OakSaveFile.MoneyCategoryHash, this._Money);
            save.SetCategoryQuantity(OakSaveFile.EridiumCategoryHash, this._Eridium);
        }

        public void ClearData()
        {
            this.CharacterName = string.Empty;
            this.ClassText = "No Save Open";
            this.SaveIdentityText = string.Empty;
            this.Experience = 0;
            this.AbilityPoints = 0;
            this._SpentAbilityPoints = 0;
            this.NotifyOfPropertyChange(nameof(SpentAbilityPointsText));
            this.Money = 0;
            this.Eridium = 0;
        }
    }
}
