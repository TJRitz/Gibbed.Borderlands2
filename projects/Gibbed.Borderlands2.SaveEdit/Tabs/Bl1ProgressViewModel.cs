// Borderlands 1 Progress panel (1.4.0 BL1 unification):
// missions with the full quest catalog (real names, givers,
// summaries, objective texts and targets, add-mission flow),
// fast-travel locations, and named challenges with levels.
// Skills live with Character now (1.4.1, matching BL2/TPS) —
// see Bl1SkillsViewModel.
// Warn-only throughout: odd states are flagged in words,
// never blocked, and untouched quests/skills/challenges
// export byte-identical (objective entries are only written
// into the save when an objective is actually edited).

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
        private string _QuestFilter = string.Empty;
        private string _CatalogFilter = string.Empty;
        private Bl1CatalogQuestRow _SelectedCatalogQuest;
        private string _MissionStatusText = string.Empty;
        private string _NewLocation = string.Empty;
        private string _ChallengeFilter = string.Empty;
        private Bl1ChallengeInfo _SelectedChallengeGroup;
        private string _ChallengeStatusText = string.Empty;

        public ObservableCollection<Bl1QuestListRow> QuestLists { get; } =
            new ObservableCollection<Bl1QuestListRow>();

        public ObservableCollection<Bl1CatalogGroupRow> CatalogGroups { get; } =
            new ObservableCollection<Bl1CatalogGroupRow>();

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
                this.NotifyOfPropertyChange(nameof(VisibleQuests));
                this.SelectedQuest = value == null ? null : value.Quests.FirstOrDefault();
            }
        }

        public Bl1QuestRow SelectedQuest
        {
            get { return this._SelectedQuest; }
            set { if (this._SelectedQuest != value) { this._SelectedQuest = value; this.NotifyOfPropertyChange(nameof(SelectedQuest)); } }
        }

        public string QuestFilter
        {
            get { return this._QuestFilter; }
            set
            {
                this._QuestFilter = value;
                this.NotifyOfPropertyChange(nameof(QuestFilter));
                this.NotifyOfPropertyChange(nameof(VisibleQuests));
            }
        }

        public IEnumerable<Bl1QuestRow> VisibleQuests
        {
            get
            {
                if (this._SelectedQuestList == null)
                {
                    return Enumerable.Empty<Bl1QuestRow>();
                }

                if (string.IsNullOrEmpty(this._QuestFilter) == true)
                {
                    return this._SelectedQuestList.Quests;
                }

                return this._SelectedQuestList.Quests.Where(q =>
                    q.DisplayName.IndexOf(this._QuestFilter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    q.Name.IndexOf(this._QuestFilter, StringComparison.OrdinalIgnoreCase) >= 0);
            }
        }

        public string CatalogFilter
        {
            get { return this._CatalogFilter; }
            set
            {
                this._CatalogFilter = value;
                this.NotifyOfPropertyChange(nameof(CatalogFilter));
                this.RefreshCatalog();
            }
        }

        public Bl1CatalogQuestRow SelectedCatalogQuest
        {
            get { return this._SelectedCatalogQuest; }
            set
            {
                if (this._SelectedCatalogQuest != value)
                {
                    this._SelectedCatalogQuest = value;
                    this.NotifyOfPropertyChange(nameof(SelectedCatalogQuest));
                }
            }
        }

        public string MissionStatusText
        {
            get { return this._MissionStatusText; }
            private set { if (this._MissionStatusText != value) { this._MissionStatusText = value; this.NotifyOfPropertyChange(nameof(MissionStatusText)); } }
        }

        public string NewLocation
        {
            get { return this._NewLocation; }
            set { if (this._NewLocation != value) { this._NewLocation = value; this.NotifyOfPropertyChange(nameof(NewLocation)); } }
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
                    c.DisplayName.IndexOf(this._ChallengeFilter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    c.Id.ToString().IndexOf(this._ChallengeFilter, StringComparison.Ordinal) >= 0);
            }
        }

        // Challenge groups the Add Challenge picker offers (the
        // 29 with record ids; 12 Days of Pandora is a composite
        // with no record of its own).
        public List<Bl1ChallengeInfo> ChallengeGroups
        {
            get { return Bl1Catalog.Challenges.Where(c => c.Id >= 0).OrderBy(c => c.Name).ToList(); }
        }

        public Bl1ChallengeInfo SelectedChallengeGroup
        {
            get { return this._SelectedChallengeGroup; }
            set { if (this._SelectedChallengeGroup != value) { this._SelectedChallengeGroup = value; this.NotifyOfPropertyChange(nameof(SelectedChallengeGroup)); } }
        }

        public string ChallengeStatusText
        {
            get { return this._ChallengeStatusText; }
            private set { if (this._ChallengeStatusText != value) { this._ChallengeStatusText = value; this.NotifyOfPropertyChange(nameof(ChallengeStatusText)); } }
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
            this.RefreshCatalog();

            this.Locations.Clear();
            foreach (var location in save.Locations)
            {
                this.Locations.Add(location);
            }

            this.Challenges.Clear();
            foreach (var challenge in save.Challenges.OrderBy(c => ChallengeSortName(c)).ThenBy(c => c.Id))
            {
                this.Challenges.Add(new Bl1ChallengeRow(challenge));
            }

            this.SelectedChallengeGroup = this.ChallengeGroups.FirstOrDefault();
            this.NotifyOfPropertyChange(nameof(VisibleChallenges));
            this.NotifyOfPropertyChange(nameof(VisibleQuests));
        }

        public void ExportData(Bl1SaveGame save)
        {
            foreach (var list in this.QuestLists)
            {
                list.ExportData();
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
            this.CatalogGroups.Clear();
            this.Locations.Clear();
            this.Challenges.Clear();
            this.SelectedQuestList = null;
            this.SelectedCatalogQuest = null;
            this.MissionStatusText = string.Empty;
            this.ChallengeStatusText = string.Empty;
            this.NotifyOfPropertyChange(nameof(VisibleChallenges));
            this.NotifyOfPropertyChange(nameof(VisibleQuests));
        }

        // ---- Missions ----

        public void CompleteSelectedQuest()
        {
            if (this._SelectedQuest != null)
            {
                this._SelectedQuest.Complete();
            }
        }

        public void ActivateSelectedQuest()
        {
            if (this._SelectedQuest != null)
            {
                this._SelectedQuest.Activate();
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

        public void AddSelectedMission()
        {
            if (this._SelectedQuestList == null || this._SelectedCatalogQuest == null)
            {
                return;
            }

            var info = this._SelectedCatalogQuest.Info;
            var existing = this._SelectedQuestList.Quests.FirstOrDefault(q =>
                string.Equals(q.Name, info.Asset, StringComparison.OrdinalIgnoreCase) == true);
            if (existing != null)
            {
                this.SelectedQuest = existing;
                this.MissionStatusText = info.Name + " is already in this playthrough — jumped to it instead of adding a duplicate.";
                return;
            }

            var quest = new Bl1Quest
            {
                Name = info.Asset,
                Progress = 1,
                Dlc1 = DlcValue1ForGroup(info.Group),
                Dlc2 = DlcValue2ForGroup(info.Group),
            };
            this._SelectedQuestList.AddQuest(quest);
            this.SelectedQuest = this._SelectedQuestList.Quests.FirstOrDefault(q => q.Name == info.Asset);
            this.NotifyOfPropertyChange(nameof(VisibleQuests));
            this.MissionStatusText = info.Cut == true
                ? info.Name + " added as active. Heads up: this mission was cut before release, so the game may never show it."
                : info.Name + " added as active. Its objectives start at zero; edit them below or complete the quest.";
        }

        // The save's DLC markers, as real saves write them:
        // base game 0/0, Zombie Island 1/1, Underdome 1/2,
        // Knoxx 1/4, Claptrap 1/8.
        private static int DlcValue1ForGroup(string group)
        {
            return group == "Borderlands" ? 0 : 1;
        }

        private static int DlcValue2ForGroup(string group)
        {
            switch (group)
            {
                case "The Zombie Island of Dr. Ned": return 1;
                case "Mad Moxxi's Underdome Riot": return 2;
                case "The Secret Armory of General Knoxx": return 4;
                case "Claptrap's New Robot Revolution": return 8;
                default: return 0;
            }
        }

        private void RefreshCatalog()
        {
            this.CatalogGroups.Clear();
            var groups = new List<string>();
            foreach (var quest in Bl1Catalog.Quests)
            {
                if (groups.Contains(quest.Group) == false)
                {
                    groups.Add(quest.Group);
                }
            }

            foreach (var group in groups.OrderBy(g => Bl1QuestRow.GroupOrderFor(g)))
            {
                var rows = Bl1Catalog.Quests
                    .Where(q => q.Group == group)
                    .Where(q => string.IsNullOrEmpty(this._CatalogFilter) == true ||
                                q.Name.IndexOf(this._CatalogFilter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                (q.Giver ?? string.Empty).IndexOf(this._CatalogFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(q => q.Name)
                    .Select(q => new Bl1CatalogQuestRow(q))
                    .ToList();
                if (rows.Count > 0)
                {
                    this.CatalogGroups.Add(new Bl1CatalogGroupRow(group, rows));
                }
            }

            if (this._SelectedCatalogQuest == null ||
                this.CatalogGroups.SelectMany(g => g.Quests).Contains(this._SelectedCatalogQuest) == false)
            {
                this.SelectedCatalogQuest = this.CatalogGroups
                    .SelectMany(g => g.Quests)
                    .FirstOrDefault();
            }
        }

        // ---- Locations ----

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

        // ---- Challenges ----

        private static string ChallengeSortName(Bl1Challenge challenge)
        {
            var info = Bl1Catalog.ChallengeById(challenge.Id);
            return info == null ? "~" + challenge.Id.ToString("D3") : info.Name;
        }

        public void AddChallenge()
        {
            if (this._Save == null || this._SelectedChallengeGroup == null)
            {
                return;
            }

            var group = this._SelectedChallengeGroup;
            var existing = this.Challenges.FirstOrDefault(c => c.Id == group.Id);
            if (existing != null)
            {
                this.ChallengeStatusText = group.Name + " already has a record in this save (value " +
                                           existing.Value + ") — edit it in the list instead of adding a duplicate.";
                return;
            }

            var challenge = new Bl1Challenge
            {
                Id = (byte)group.Id,
                Static = Bl1NewSave.FreshChallengeStatic(group.Id),
                Value = 0,
            };
            this._Save.Challenges.Add(challenge);
            var row = new Bl1ChallengeRow(challenge);
            var index = 0;
            while (index < this.Challenges.Count &&
                   string.Compare(this.Challenges[index].DisplayName, row.DisplayName, StringComparison.OrdinalIgnoreCase) < 0)
            {
                index++;
            }

            this.Challenges.Insert(index, row);
            this.NotifyOfPropertyChange(nameof(VisibleChallenges));
            this.ChallengeStatusText = group.Name + " added at value 0. Set its value, or use Complete to max it.";
        }

        public void CompleteChallenge(Bl1ChallengeRow row)
        {
            if (row != null)
            {
                row.Complete();
            }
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
            set
            {
                if (this._CurrentQuest != value)
                {
                    this._CurrentQuest = value;
                    this.NotifyOfPropertyChange(nameof(CurrentQuest));
                    this.NotifyOfPropertyChange(nameof(CurrentQuestRow));
                }
            }
        }

        // 1.4.1: the Current Quest picker binds quest rows (so
        // it can show friendly names, grouped by DLC) instead of
        // raw asset strings. The save still stores the asset
        // name; this row is just its friendly face. A current
        // quest naming a quest outside this list shows blank
        // here and still exports untouched.
        public Bl1QuestRow CurrentQuestRow
        {
            get
            {
                return this.Quests.FirstOrDefault(q =>
                    string.Equals(q.Name, this._CurrentQuest, StringComparison.OrdinalIgnoreCase) == true);
            }

            set
            {
                if (value != null)
                {
                    this.CurrentQuest = value.Name;
                }
            }
        }

        public void AddQuest(Bl1Quest quest)
        {
            this._List.Quests.Add(quest);
            this.Quests.Add(new Bl1QuestRow(quest));
            this.NotifyOfPropertyChange(nameof(CurrentQuestRow));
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
        private readonly Bl1QuestInfo _Info;
        private int _Progress;
        private bool _ObjectivesDirty;

        public Bl1QuestRow(Bl1Quest quest)
        {
            this._Quest = quest;
            this._Info = Bl1Catalog.QuestByAsset(quest.Name);
            this._Progress = quest.Progress;
            if (this._Info != null)
            {
                for (var i = 0; i < this._Info.Objectives.Count; i++)
                {
                    var objective = this._Info.Objectives[i];
                    var progress = i < quest.Objectives.Count ? quest.Objectives[i].Progress : 0;
                    var row = new Bl1ObjectiveRow(objective.Text, objective.Target, progress);
                    row.PropertyChanged += (s, e) => { this._ObjectivesDirty = true; };
                    this.Objectives.Add(row);
                }
            }
            else
            {
                foreach (var objective in quest.Objectives)
                {
                    var row = new Bl1ObjectiveRow(objective.Description, 1, objective.Progress);
                    row.PropertyChanged += (s, e) => { this._ObjectivesDirty = true; };
                    this.Objectives.Add(row);
                }
            }
        }

        public string Name
        {
            get { return this._Quest.Name; }
        }

        public string DisplayName
        {
            get
            {
                return this._Info != null ? this._Info.Name : Bl1Data.PrettifyPath(this._Quest.Name);
            }
        }

        // 1.4.1: mission lists group by DLC (Terry: "these
        // should be grouped drop down menus"), mirroring the
        // BL2 mission picker's grouped dropdown. GroupName is
        // the header text; GroupOrder keeps DLCs in release
        // order instead of alphabetical.
        public string GroupName
        {
            get { return DisplayGroupFor(this._Info == null ? null : this._Info.Group); }
        }

        public int GroupOrder
        {
            get { return GroupOrderFor(this._Info == null ? null : this._Info.Group); }
        }

        internal static string DisplayGroupFor(string catalogGroup)
        {
            switch (catalogGroup)
            {
                case "Borderlands": return "Base Game";
                case "The Zombie Island of Dr. Ned": return "The Zombie Island of Dr. Ned";
                case "Mad Moxxi's Underdome Riot": return "Mad Moxxi's Underdome Riot";
                case "The Secret Armory of General Knoxx": return "The Secret Armory of General Knoxx";
                case "Claptrap's New Robot Revolution": return "Claptrap's New Robot Revolution";
                default: return string.IsNullOrEmpty(catalogGroup) == true ? "Other Missions" : catalogGroup;
            }
        }

        internal static int GroupOrderFor(string catalogGroup)
        {
            switch (catalogGroup)
            {
                case "Borderlands": return 0;
                case "The Zombie Island of Dr. Ned": return 1;
                case "Mad Moxxi's Underdome Riot": return 2;
                case "The Secret Armory of General Knoxx": return 3;
                case "Claptrap's New Robot Revolution": return 4;
                default: return 5;
            }
        }

        public string DetailText
        {
            get
            {
                if (this._Info == null)
                {
                    return "Not in the quest catalog — showing the save's own objective entries.";
                }

                var parts = new List<string>();
                if (string.IsNullOrEmpty(this._Info.Giver) == false)
                {
                    parts.Add("Given by " + this._Info.Giver);
                }

                parts.Add(this._Info.Group);
                if (this._Info.Cut == true)
                {
                    parts.Add("cut before release");
                }

                return string.Join(" · ", parts);
            }
        }

        public string SummaryText
        {
            get { return this._Info == null ? string.Empty : this._Info.Summary ?? string.Empty; }
        }

        public string DescriptionText
        {
            get { return this._Info == null ? string.Empty : this._Info.Description ?? string.Empty; }
        }

        public bool HasObjectives
        {
            get { return this.Objectives.Count > 0; }
        }

        public string ObjectivesEmptyText
        {
            get
            {
                return this._Info != null && this._Info.Objectives.Count == 0
                    ? "This quest has no objectives in the game data — it completes by reaching its trigger."
                    : "No objectives recorded for this quest.";
            }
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
                    case 0: return "Not Started";
                    case 1: return "Active";
                    case 4: return "Complete";
                    default: return "Progress " + this._Progress;
                }
            }
        }

        public void Complete()
        {
            this.Progress = 4;
            foreach (var objective in this.Objectives)
            {
                objective.Progress = Math.Max(objective.Progress, objective.Target);
            }
        }

        public void Activate()
        {
            this.Progress = 1;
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
            if (this._ObjectivesDirty == false)
            {
                return;
            }

            // Objectives were edited: write the catalog-shaped
            // entries (description = the objective text, exactly
            // as the game stores it). Save entries past the
            // catalog's count ride along untouched.
            var extras = this._Quest.Objectives.Skip(this.Objectives.Count).ToList();
            this._Quest.Objectives.Clear();
            foreach (var objective in this.Objectives)
            {
                this._Quest.Objectives.Add(new Bl1QuestObjective
                {
                    Description = objective.RawDescription,
                    Progress = objective.Progress,
                });
            }

            foreach (var extra in extras)
            {
                this._Quest.Objectives.Add(extra);
            }
        }
    }

    internal class Bl1ObjectiveRow : PropertyChangedBase
    {
        private int _Progress;

        public Bl1ObjectiveRow(string description, int target, int progress)
        {
            this.Description = string.IsNullOrEmpty(description) == true || description == "None"
                ? "(objective text lives in game data)"
                : description.TrimEnd(':');
            this.RawDescription = description;
            this.Target = Math.Max(1, target);
            this._Progress = progress;
        }

        // Display text without the trailing colon the game data
        // carries ("Skags killed:" -> "Skags killed").
        public string Description { get; }

        // The exact text written back to the save.
        public string RawDescription { get; }

        public int Target { get; }

        public int Progress
        {
            get { return this._Progress; }
            set
            {
                if (this._Progress != value)
                {
                    this._Progress = value;
                    this.NotifyOfPropertyChange(nameof(Progress));
                    this.NotifyOfPropertyChange(nameof(ProgressText));
                    this.NotifyOfPropertyChange(nameof(IsComplete));
                }
            }
        }

        public string ProgressText
        {
            get { return this._Progress + " / " + this.Target; }
        }

        public bool IsComplete
        {
            get { return this._Progress >= this.Target; }
        }

        public void Increment()
        {
            this.Progress = this._Progress + 1;
        }

        public void Decrement()
        {
            this.Progress = Math.Max(0, this._Progress - 1);
        }

        public void CompleteObjective()
        {
            this.Progress = Math.Max(this._Progress, this.Target);
        }
    }

    internal class Bl1CatalogGroupRow : PropertyChangedBase
    {
        public Bl1CatalogGroupRow(string name, List<Bl1CatalogQuestRow> quests)
        {
            this.Name = name;
            this.Quests = new ObservableCollection<Bl1CatalogQuestRow>(quests);
        }

        public string Name { get; }

        // 1.4.1: group headers carry their quest count, same
        // as the grouped mission list and Current Quest picker.
        public string HeaderText
        {
            get { return Bl1QuestRow.DisplayGroupFor(this.Name) + " (" + this.Quests.Count + ")"; }
        }

        public ObservableCollection<Bl1CatalogQuestRow> Quests { get; }
    }

    internal class Bl1CatalogQuestRow : PropertyChangedBase
    {
        public Bl1CatalogQuestRow(Bl1QuestInfo info)
        {
            this.Info = info;
        }

        public Bl1QuestInfo Info { get; }

        public string DisplayName
        {
            get { return this.Info.Cut == true ? this.Info.Name + " (Cut Content)" : this.Info.Name; }
        }

        public string DetailText
        {
            get
            {
                var parts = new List<string>();
                if (string.IsNullOrEmpty(this.Info.Giver) == false)
                {
                    parts.Add("Given by " + this.Info.Giver);
                }

                parts.Add(this.Info.Group);
                if (this.Info.Cut == true)
                {
                    parts.Add("cut before release — the game may never show it");
                }

                return string.Join(" · ", parts);
            }
        }

        public string SummaryText
        {
            get { return this.Info.Summary ?? string.Empty; }
        }

        public string DescriptionText
        {
            get { return this.Info.Description ?? string.Empty; }
        }

        public string ObjectivesText
        {
            get
            {
                if (this.Info.Objectives.Count == 0)
                {
                    return "No objectives in the game data.";
                }

                return string.Join("\n", this.Info.Objectives.Select(o =>
                    o.Text.TrimEnd(':') + (o.Target > 1 ? " (0 / " + o.Target + ")" : string.Empty)));
            }
        }
    }

    internal class Bl1ChallengeRow : PropertyChangedBase
    {
        private readonly Bl1Challenge _Challenge;
        private readonly Bl1ChallengeInfo _Info;
        private int _Value;

        public Bl1ChallengeRow(Bl1Challenge challenge)
        {
            this._Challenge = challenge;
            this._Info = Bl1Catalog.ChallengeById(challenge.Id);
            this._Value = challenge.Value;
        }

        public int Id
        {
            get { return this._Challenge.Id; }
        }

        public int Static
        {
            get { return this._Challenge.Static; }
        }

        public string DisplayName
        {
            get { return this._Info == null ? "Challenge " + this._Challenge.Id : this._Info.Name; }
        }

        public string DescriptionText
        {
            get { return this._Info == null ? "No name in the game data for this counter." : this._Info.Description ?? string.Empty; }
        }

        public string LevelText
        {
            get
            {
                if (this._Info == null)
                {
                    return "—";
                }

                var reached = this._Info.LevelReached(this._Value);
                var next = this._Info.NextLevel(this._Value);
                if (reached == null)
                {
                    return next == null ? "—" : "No level yet (next: " + next.Label + " at " + next.Threshold + ")";
                }

                return next == null
                    ? reached.Label + " (maxed)"
                    : reached.Label + " (next: " + next.Label + " at " + next.Threshold + ")";
            }
        }

        public int Value
        {
            get { return this._Value; }
            set
            {
                if (this._Value != value)
                {
                    this._Value = value;
                    this.NotifyOfPropertyChange(nameof(Value));
                    this.NotifyOfPropertyChange(nameof(ValueText));
                    this.NotifyOfPropertyChange(nameof(LevelText));
                }
            }
        }

        // Grid cells bind to text (see GridNumberText): a
        // raw int binding throws on an over-long number and
        // traps focus in the cell.
        public string ValueText
        {
            get { return GridNumberText.FormatCount(this._Value); }
            set
            {
                int parsed;
                if (GridNumberText.TryParseCount(value, out parsed) == true)
                {
                    this._Value = parsed;
                }

                this.NotifyOfPropertyChange(nameof(ValueText));
                this.NotifyOfPropertyChange(nameof(Value));
                this.NotifyOfPropertyChange(nameof(LevelText));
            }
        }

        public void Complete()
        {
            if (this._Info != null && this._Info.Levels.Count > 0)
            {
                this.Value = Math.Max(this._Value, this._Info.Levels.Max(l => l.Threshold));
            }
        }

        public void ExportData()
        {
            this._Challenge.Value = this._Value;
        }
    }
}
