// Borderlands 1 Progress panel (BL1 phase 1): missions per
// playthrough, skills (tree + proficiencies), fast-travel
// locations, challenges. Warn-only: overspent skill points
// and odd quest states are flagged in words, never blocked.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Linq;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats.WillowOneSave;
using Gibbed.Borderlands2.GameInfo.Bl1;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(Bl1ProgressViewModel))]
    internal class Bl1ProgressViewModel : PropertyChangedBase
    {
        private Bl1SaveGame _Save;
        private Bl1QuestListRow _SelectedQuestList;
        private Bl1QuestRow _SelectedQuest;
        private string _NewLocation = string.Empty;
        private string _SkillsText = string.Empty;
        private string _ChallengeFilter = string.Empty;

        public ObservableCollection<Bl1QuestListRow> QuestLists { get; } =
            new ObservableCollection<Bl1QuestListRow>();

        public ObservableCollection<Bl1SkillRow> Skills { get; } =
            new ObservableCollection<Bl1SkillRow>();

        public ObservableCollection<string> Locations { get; } =
            new ObservableCollection<string>();

        public ObservableCollection<Bl1ChallengeRow> Challenges { get; } =
            new ObservableCollection<Bl1ChallengeRow>();

        public Bl1QuestListRow SelectedQuestList
        {
            get { return this._SelectedQuestList; }
            set
            {
                if (this._SelectedQuestList == value)
                {
                    return;
                }
                this._SelectedQuestList = value;
                this.NotifyOfPropertyChange(nameof(SelectedQuestList));
                this.SelectedQuest = value == null ? null : value.Quests.FirstOrDefault();
            }
        }

        public Bl1QuestRow SelectedQuest
        {
            get { return this._SelectedQuest; }
            set { if (this._SelectedQuest != value) { this._SelectedQuest = value; this.NotifyOfPropertyChange(nameof(SelectedQuest)); } }
        }

        public string NewLocation
        {
            get { return this._NewLocation; }
            set { if (this._NewLocation != value) { this._NewLocation = value; this.NotifyOfPropertyChange(nameof(NewLocation)); } }
        }

        public string SkillsText
        {
            get { return this._SkillsText; }
            private set { if (this._SkillsText != value) { this._SkillsText = value; this.NotifyOfPropertyChange(nameof(SkillsText)); } }
        }

        public string ChallengeFilter
        {
            get { return this._ChallengeFilter; }
            set
            {
                this._ChallengeFilter = value;
                this.NotifyOfPropertyChange(nameof(ChallengeFilter));
                this.NotifyOfPropertyChange(nameof(VisibleChallenges));
            }
        }

        public IEnumerable<Bl1ChallengeRow> VisibleChallenges
        {
            get
            {
                if (string.IsNullOrEmpty(this._ChallengeFilter) == true)
                {
                    return this.Challenges;
                }

                return this.Challenges.Where(c =>
                    c.Id.ToString().IndexOf(this._ChallengeFilter, StringComparison.Ordinal) >= 0);
            }
        }

        public void ImportData(Bl1SaveGame save)
        {
            this._Save = save;

            this.QuestLists.Clear();
            for (var i = 0; i < save.QuestLists.Count; i++)
            {
                this.QuestLists.Add(new Bl1QuestListRow(save.QuestLists[i], i));
            }

            this.SelectedQuestList = this.QuestLists.FirstOrDefault();

            this.Skills.Clear();
            foreach (var skill in save.Skills)
            {
                var row = new Bl1SkillRow(skill);
                row.PropertyChanged += (s, e) => this.RefreshSkillsText();
                this.Skills.Add(row);
            }

            this.Locations.Clear();
            foreach (var location in save.Locations)
            {
                this.Locations.Add(location);
            }

            this.Challenges.Clear();
            foreach (var challenge in save.Challenges)
            {
                this.Challenges.Add(new Bl1ChallengeRow(challenge));
            }

            this.RefreshSkillsText();
            this.NotifyOfPropertyChange(nameof(VisibleChallenges));
        }

        public void ExportData(Bl1SaveGame save)
        {
            foreach (var list in this.QuestLists)
            {
                list.ExportData();
            }

            foreach (var row in this.Skills)
            {
                row.ExportData();
            }

            save.Locations.Clear();
            foreach (var location in this.Locations)
            {
                save.Locations.Add(location);
            }

            foreach (var row in this.Challenges)
            {
                row.ExportData();
            }
        }

        public void ClearData()
        {
            this._Save = null;
            this.QuestLists.Clear();
            this.Skills.Clear();
            this.Locations.Clear();
            this.Challenges.Clear();
            this.SelectedQuestList = null;
            this.SkillsText = string.Empty;
            this.NotifyOfPropertyChange(nameof(VisibleChallenges));
        }

        public void CompleteSelectedQuest()
        {
            if (this._SelectedQuest != null)
            {
                this._SelectedQuest.Complete();
            }
        }

        public void CompleteAllQuests()
        {
            if (this._SelectedQuestList == null)
            {
                return;
            }

            foreach (var quest in this._SelectedQuestList.Quests)
            {
                quest.Complete();
            }
        }

        public void ResetSelectedQuest()
        {
            if (this._SelectedQuest != null)
            {
                this._SelectedQuest.Reset();
            }
        }

        public void AddLocation()
        {
            var name = (this._NewLocation ?? string.Empty).Trim();
            if (name.Length == 0 || this.Locations.Contains(name) == true)
            {
                return;
            }

            this.Locations.Add(name);
            this.NewLocation = string.Empty;
        }

        public void RemoveLocation(string location)
        {
            if (location != null)
            {
                this.Locations.Remove(location);
            }
        }

        private void RefreshSkillsText()
        {
            if (this._Save == null)
            {
                this.SkillsText = string.Empty;
                return;
            }

            var spent = this.Skills.Where(s => s.IsProficiency == false).Sum(s => s.Level);
            var text = spent + " points spent in tree skills · " +
                       this.Skills.Count(s => s.IsProficiency == true) + " proficiencies";
            var earnable = Math.Max(0, this._Save.Level - 4) + 4;
            if (spent > earnable)
            {
                text += " — more than level " + this._Save.Level + " can earn (" + earnable +
                        " with DLC points); the game tolerates it, WillowTree-style";
            }

            this.SkillsText = text;
        }
    }

    internal class Bl1QuestListRow : PropertyChangedBase
    {
        private readonly Bl1QuestList _List;
        private string _CurrentQuest;

        public Bl1QuestListRow(Bl1QuestList list, int position)
        {
            this._List = list;
            this.DisplayName = "Playthrough " + (position + 1) +
                               " (" + list.Quests.Count + " quests)";
            this._CurrentQuest = list.CurrentQuest;
            foreach (var quest in list.Quests)
            {
                this.Quests.Add(new Bl1QuestRow(quest));
            }
        }

        public string DisplayName { get; }

        public ObservableCollection<Bl1QuestRow> Quests { get; } =
            new ObservableCollection<Bl1QuestRow>();

        public string CurrentQuest
        {
            get { return this._CurrentQuest; }
            set { if (this._CurrentQuest != value) { this._CurrentQuest = value; this.NotifyOfPropertyChange(nameof(CurrentQuest)); } }
        }

        public IEnumerable<string> QuestNames
        {
            get { return this.Quests.Select(q => q.Name); }
        }

        public void ExportData()
        {
            this._List.CurrentQuest = this._CurrentQuest ?? string.Empty;
            foreach (var quest in this.Quests)
            {
                quest.ExportData();
            }
        }
    }

    internal class Bl1QuestRow : PropertyChangedBase
    {
        private readonly Bl1Quest _Quest;
        private int _Progress;

        public Bl1QuestRow(Bl1Quest quest)
        {
            this._Quest = quest;
            this._Progress = quest.Progress;
            foreach (var objective in quest.Objectives)
            {
                this.Objectives.Add(new Bl1ObjectiveRow(objective));
            }
        }

        public string Name
        {
            get { return this._Quest.Name; }
        }

        public string DisplayName
        {
            get { return Bl1Data.PrettifyPath(this._Quest.Name); }
        }

        public ObservableCollection<Bl1ObjectiveRow> Objectives { get; } =
            new ObservableCollection<Bl1ObjectiveRow>();

        public int Progress
        {
            get { return this._Progress; }
            set
            {
                this._Progress = value;
                this.NotifyOfPropertyChange(nameof(Progress));
                this.NotifyOfPropertyChange(nameof(ProgressText));
            }
        }

        public string ProgressText
        {
            get
            {
                switch (this._Progress)
                {
                    case 0: return "not started";
                    case 1: return "active";
                    case 4: return "complete";
                    default: return "progress " + this._Progress;
                }
            }
        }

        public void Complete()
        {
            this.Progress = 4;
            foreach (var objective in this.Objectives)
            {
                objective.Progress = Math.Max(objective.Progress, 1);
            }
        }

        public void Reset()
        {
            this.Progress = 0;
            foreach (var objective in this.Objectives)
            {
                objective.Progress = 0;
            }
        }

        public void ExportData()
        {
            this._Quest.Progress = this._Progress;
            foreach (var objective in this.Objectives)
            {
                objective.ExportData();
            }
        }
    }

    internal class Bl1ObjectiveRow : PropertyChangedBase
    {
        private readonly Bl1QuestObjective _Objective;
        private int _Progress;

        public Bl1ObjectiveRow(Bl1QuestObjective objective)
        {
            this._Objective = objective;
            this._Progress = objective.Progress;
        }

        public string Description
        {
            get
            {
                return string.IsNullOrEmpty(this._Objective.Description) == true ||
                       this._Objective.Description == "None"
                    ? "(objective text lives in game data)"
                    : this._Objective.Description;
            }
        }

        public int Progress
        {
            get { return this._Progress; }
            set { if (this._Progress != value) { this._Progress = value; this.NotifyOfPropertyChange(nameof(Progress)); } }
        }

        public void ExportData()
        {
            this._Objective.Progress = this._Progress;
        }
    }

    internal class Bl1SkillRow : PropertyChangedBase
    {
        private readonly Bl1Skill _Skill;
        private int _Level;
        private int _Experience;

        public Bl1SkillRow(Bl1Skill skill)
        {
            this._Skill = skill;
            this._Level = skill.Level;
            this._Experience = skill.Experience;
        }

        public string Name
        {
            get { return this._Skill.Name; }
        }

        public string DisplayName
        {
            get { return Bl1Data.PrettifyPath(this._Skill.Name); }
        }

        public bool IsProficiency
        {
            get
            {
                return this._Skill.Name != null &&
                       this._Skill.Name.IndexOf("WeaponProficiencySkills", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }

        public string KindText
        {
            get { return this.IsProficiency == true ? "proficiency" : "skill"; }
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

        public void ExportData()
        {
            this._Skill.Level = this._Level;
            this._Skill.Experience = this._Experience;
        }
    }

    internal class Bl1ChallengeRow : PropertyChangedBase
    {
        private readonly Bl1Challenge _Challenge;
        private int _Value;

        public Bl1ChallengeRow(Bl1Challenge challenge)
        {
            this._Challenge = challenge;
            this._Value = challenge.Value;
        }

        public short Id
        {
            get { return this._Challenge.Id; }
        }

        public int Value
        {
            get { return this._Value; }
            set { if (this._Value != value) { this._Value = value; this.NotifyOfPropertyChange(nameof(Value)); } }
        }

        public void ExportData()
        {
            this._Challenge.Value = this._Value;
        }
    }
}
