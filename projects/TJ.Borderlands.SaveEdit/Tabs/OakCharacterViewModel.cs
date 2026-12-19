// Borderlands 3 / Wonderlands Character panel (2026-12-18): name, class,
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
        private int _LostSouls;
        private bool _IsWonderlands;
        private readonly int[] _HeroStats = new int[6];
        private string _AspectText = string.Empty;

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
        public bool IsWonderlands
        {
            get { return this._IsWonderlands; }
        }

        public int Level
        {
            get
            {
                return this._IsWonderlands == true
                    ? OakData.WonderlandsLevelForExperience(this._Experience)
                    : OakData.Borderlands3LevelForExperience(this._Experience);
            }
        }

        public string LevelText
        {
            get
            {
                return "Level " + this.Level + " of " +
                       (this._IsWonderlands == true
                           ? OakData.WonderlandsLevelCap
                           : OakData.Borderlands3LevelCap);
            }
        }

        public string Currency2Label
        {
            get { return this._IsWonderlands == true ? "Moon Orbs" : "Eridium"; }
        }

        public string SkillPointsNoteText
        {
            get
            {
                return this._IsWonderlands == true
                    ? "Wonderlands does not grant skill points retroactively when experience raises your level. Set Unspent Skill Points yourself if you want the points a level-up would have given."
                    : string.Empty;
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


        public int LostSouls
        {
            get { return this._LostSouls; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._LostSouls != clamped)
                {
                    this._LostSouls = clamped;
                    this.NotifyOfPropertyChange(nameof(LostSouls));
                }
            }
        }

        public string AspectText
        {
            get { return this._AspectText; }
            private set
            {
                if (this._AspectText != value)
                {
                    this._AspectText = value;
                    this.NotifyOfPropertyChange(nameof(AspectText));
                }
            }
        }

        private int GetHeroStat(int index) { return this._HeroStats[index]; }

        private void SetHeroStat(int index, int value, string propertyName)
        {
            var clamped = Math.Max(0, value);
            if (this._HeroStats[index] != clamped)
            {
                this._HeroStats[index] = clamped;
                this.NotifyOfPropertyChange(propertyName);
            }
        }

        public int HeroStrength
        {
            get { return this.GetHeroStat(0); }
            set { this.SetHeroStat(0, value, nameof(HeroStrength)); }
        }

        public int HeroDexterity
        {
            get { return this.GetHeroStat(1); }
            set { this.SetHeroStat(1, value, nameof(HeroDexterity)); }
        }

        public int HeroIntelligence
        {
            get { return this.GetHeroStat(2); }
            set { this.SetHeroStat(2, value, nameof(HeroIntelligence)); }
        }

        public int HeroWisdom
        {
            get { return this.GetHeroStat(3); }
            set { this.SetHeroStat(3, value, nameof(HeroWisdom)); }
        }

        public int HeroConstitution
        {
            get { return this.GetHeroStat(4); }
            set { this.SetHeroStat(4, value, nameof(HeroConstitution)); }
        }

        public int HeroAttunement
        {
            get { return this.GetHeroStat(5); }
            set { this.SetHeroStat(5, value, nameof(HeroAttunement)); }
        }

        public void ImportData(OakSaveFile save)
        {
            this._IsWonderlands = save.Game == OakGame.Wonderlands;
            this.NotifyOfPropertyChange(nameof(IsWonderlands));
            this.NotifyOfPropertyChange(nameof(Currency2Label));
            this.NotifyOfPropertyChange(nameof(SkillPointsNoteText));
            this.CharacterName = save.CharacterName;
            if (this._IsWonderlands == true)
            {
                var primary = OakData.WonderlandsClassDisplayName(
                    save.WonderlandsPrimaryClassPath);
                var secondaryPath = save.WonderlandsSecondaryClassPath;
                this.ClassText = string.IsNullOrEmpty(secondaryPath) == true
                    ? primary
                    : primary + " / " + OakData.WonderlandsClassDisplayName(secondaryPath);
            }
            else
            {
                this.ClassText = OakData.Borderlands3ClassDisplayName(save.PlayerClassPath);
            }
            this.Experience = save.ExperiencePoints;
            this.AbilityPoints = save.AbilityPoints;
            this._SpentAbilityPoints = save.SpentAbilityPoints;
            this.NotifyOfPropertyChange(nameof(SpentAbilityPointsText));
            this.Money = save.GetCategoryQuantity(OakSaveFile.MoneyCategoryHash);
            this.Eridium = save.GetCategoryQuantity(OakSaveFile.EridiumCategoryHash);
            this.LostSouls = this._IsWonderlands == true
                ? save.GetCategoryQuantity(OakSaveFile.LostSoulCategoryHash)
                : 0;
            for (int i = 0; i < 6; i++)
            {
                this._HeroStats[i] = this._IsWonderlands == true
                    ? save.GetHeroStat(i)
                    : 0;
            }

            this.NotifyOfPropertyChange(nameof(HeroStrength));
            this.NotifyOfPropertyChange(nameof(HeroDexterity));
            this.NotifyOfPropertyChange(nameof(HeroIntelligence));
            this.NotifyOfPropertyChange(nameof(HeroWisdom));
            this.NotifyOfPropertyChange(nameof(HeroConstitution));
            this.NotifyOfPropertyChange(nameof(HeroAttunement));
            this.AspectText = this._IsWonderlands == true &&
                              string.IsNullOrEmpty(save.HeroAspectPath) == false
                ? "Aspect / Backstory: " + AspectDisplayName(save.HeroAspectPath)
                : string.Empty;

            var hours = save.TimePlayedSeconds / 3600;
            var minutes = (save.TimePlayedSeconds % 3600) / 60;
            this.SaveIdentityText =
                (this._IsWonderlands == true
                    ? "Tiny Tina's Wonderlands"
                    : "Borderlands 3") +
                " · Save Slot " + save.SaveGameId +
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
            if (save.Game == OakGame.Wonderlands)
            {
                save.SetCategoryQuantity(OakSaveFile.LostSoulCategoryHash, this._LostSouls);
                for (int i = 0; i < 6; i++)
                {
                    if (save.GetHeroStat(i) != this._HeroStats[i])
                    {
                        save.SetHeroStat(i, this._HeroStats[i]);
                    }
                }
            }
        }

        private static string AspectDisplayName(string path)
        {
            var segment = path;
            int slash = segment.LastIndexOf('/');
            if (slash >= 0) segment = segment.Substring(slash + 1);
            int dot = segment.IndexOf('.');
            if (dot >= 0) segment = segment.Substring(0, dot);
            return segment.Replace('_', ' ');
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
            this.LostSouls = 0;
            this.AspectText = string.Empty;
        }
    }
}
