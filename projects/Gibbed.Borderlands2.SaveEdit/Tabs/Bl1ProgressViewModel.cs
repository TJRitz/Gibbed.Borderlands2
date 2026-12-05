// Borderlands 1 Progress panel (1.4.0 BL1 unification):
// missions with the full quest catalog (real names, givers,
// summaries, objective texts and targets, add-mission flow),
// skill trees in in-game layout with point editing, fast-
// travel locations, and named challenges with levels.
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
        private string _SkillsText = string.Empty;
        private string _SelectedSkillText = string.Empty;
        private int _UnspentPoints;
        private string _ChallengeFilter = string.Empty;
        private Bl1ChallengeInfo _SelectedChallengeGroup;
        private string _ChallengeStatusText = string.Empty;

        public ObservableCollection<Bl1QuestListRow> QuestLists { get; } =
            new ObservableCollection<Bl1QuestListRow>();

        public ObservableCollection<Bl1CatalogGroupRow> CatalogGroups { get; } =
            new ObservableCollection<Bl1CatalogGroupRow>();

        public ObservableCollection<Bl1SkillTreeRow> SkillTrees { get; } =
            new ObservableCollection<Bl1SkillTreeRow>();

        public ObservableCollection<Bl1SkillTileRow> ArtifactTiles { get; } =
            new ObservableCollection<Bl1SkillTileRow>();

        public ObservableCollection<Bl1OtherSkillRow> OtherSkills { get; } =
            new ObservableCollection<Bl1OtherSkillRow>();

        public ObservableCollection<string> Locations { get; } =
            new ObservableCollection<string>();

        public ObservableCollection<Bl1ChallengeRow> Challenges { get; } =
            new ObservableCollection<Bl1ChallengeRow>();

        public Bl1SkillTileRow ActionSkillTile { get; private set; }

        public string CharacterSkillsName { get; private set; } = string.Empty;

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

        public int UnspentPoints
        {
            get { return this._UnspentPoints; }
            set
            {
                if (this._UnspentPoints != value)
                {
                    this._UnspentPoints = value;
                    this.NotifyOfPropertyChange(nameof(UnspentPoints));
                    this.RefreshSkillsText();
                }
            }
        }

        public string SkillsText
        {
            get { return this._SkillsText; }
            private set { if (this._SkillsText != value) { this._SkillsText = value; this.NotifyOfPropertyChange(nameof(SkillsText)); } }
        }

        public string SelectedSkillText
        {
            get { return this._SelectedSkillText; }
            private set { if (this._SelectedSkillText != value) { this._SelectedSkillText = value; this.NotifyOfPropertyChange(nameof(SelectedSkillText)); } }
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

            this.BuildSkillTrees(save);
            this._UnspentPoints = save.SkillPoints;
            this.NotifyOfPropertyChange(nameof(UnspentPoints));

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
            this.RefreshSkillsText();
            this.NotifyOfPropertyChange(nameof(VisibleChallenges));
            this.NotifyOfPropertyChange(nameof(VisibleQuests));
        }

        public void ExportData(Bl1SaveGame save)
        {
            foreach (var list in this.QuestLists)
            {
                list.ExportData();
            }

            save.SkillPoints = this._UnspentPoints;
            this.ExportSkills(save);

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
            this.SkillTrees.Clear();
            this.ArtifactTiles.Clear();
            this.OtherSkills.Clear();
            this.ActionSkillTile = null;
            this.CharacterSkillsName = string.Empty;
            this.Locations.Clear();
            this.Challenges.Clear();
            this.SelectedQuestList = null;
            this.SelectedCatalogQuest = null;
            this.SkillsText = string.Empty;
            this.SelectedSkillText = string.Empty;
            this.MissionStatusText = string.Empty;
            this.ChallengeStatusText = string.Empty;
            this.NotifyOfPropertyChange(nameof(VisibleChallenges));
            this.NotifyOfPropertyChange(nameof(VisibleQuests));
            this.NotifyOfPropertyChange(nameof(ActionSkillTile));
            this.NotifyOfPropertyChange(nameof(CharacterSkillsName));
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

            foreach (var group in groups)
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

        // ---- Skills ----

        private void BuildSkillTrees(Bl1SaveGame save)
        {
            this.SkillTrees.Clear();
            this.ArtifactTiles.Clear();
            this.OtherSkills.Clear();
            this.ActionSkillTile = null;

            var character = Bl1Catalog.SkillsForClass(save.PlayerClass);
            this.CharacterSkillsName = character == null
                ? Bl1Data.ClassDisplayName(save.PlayerClass)
                : character.CharacterName + " Skill Trees";
            this.NotifyOfPropertyChange(nameof(CharacterSkillsName));

            var used = new HashSet<Bl1Skill>();
            if (character != null)
            {
                this.ActionSkillTile = this.MakeTile(save, character.ActionSkill, used, true);
                foreach (var tree in character.Trees)
                {
                    var treeRow = new Bl1SkillTreeRow(tree.Name);
                    foreach (var tier in tree.Tiers)
                    {
                        var tierRow = new Bl1SkillTierRow(tier.Tier, tier.RequiredPointsInTree);
                        foreach (var skill in tier.Skills)
                        {
                            tierRow.Skills.Add(this.MakeTile(save, skill, used, true));
                        }

                        treeRow.Tiers.Add(tierRow);
                    }

                    this.SkillTrees.Add(treeRow);
                }

                foreach (var artifact in character.ElementalArtifacts)
                {
                    this.ArtifactTiles.Add(this.MakeTile(save, artifact, used, false));
                }
            }

            foreach (var skill in save.Skills)
            {
                if (used.Contains(skill) == true)
                {
                    continue;
                }

                var row = new Bl1OtherSkillRow(skill);
                row.PropertyChanged += (s, e) => this.RefreshSkillsText();
                this.OtherSkills.Add(row);
            }

            this.NotifyOfPropertyChange(nameof(ActionSkillTile));
        }

        private Bl1SkillTileRow MakeTile(Bl1SaveGame save, Bl1SkillInfo info, HashSet<Bl1Skill> used, bool spendsPoints)
        {
            var entry = save.Skills.FirstOrDefault(s =>
                string.Equals(s.Name, info.Asset, StringComparison.OrdinalIgnoreCase) == true);
            if (entry != null)
            {
                used.Add(entry);
            }

            var tile = new Bl1SkillTileRow(info, entry, spendsPoints);
            tile.PropertyChanged += (s, e) =>
            {
                this.RefreshSkillsText();
                this.SelectedSkillText = tile.DetailText;
            };
            return tile;
        }

        private void ExportSkills(Bl1SaveGame save)
        {
            var tiles = new List<Bl1SkillTileRow>();
            if (this.ActionSkillTile != null)
            {
                tiles.Add(this.ActionSkillTile);
            }

            tiles.AddRange(this.SkillTrees.SelectMany(t => t.Tiers).SelectMany(t => t.Skills));
            tiles.AddRange(this.ArtifactTiles);
            foreach (var tile in tiles)
            {
                tile.ExportData(save);
            }

            foreach (var row in this.OtherSkills)
            {
                row.ExportData();
            }
        }

        public void AddSkillPoint(Bl1SkillTileRow tile)
        {
            if (tile == null)
            {
                return;
            }

            if (tile.AddPoint() == true && tile.SpendsPoints == true && this._UnspentPoints > 0)
            {
                this._UnspentPoints--;
                this.NotifyOfPropertyChange(nameof(UnspentPoints));
            }

            this.SelectedSkillText = tile.DetailText;
            this.RefreshSkillsText();
        }

        public void RemoveSkillPoint(Bl1SkillTileRow tile)
        {
            if (tile == null)
            {
                return;
            }

            if (tile.RemovePoint() == true && tile.SpendsPoints == true)
            {
                this._UnspentPoints++;
                this.NotifyOfPropertyChange(nameof(UnspentPoints));
            }

            this.SelectedSkillText = tile.DetailText;
            this.RefreshSkillsText();
        }

        public void ShowSkillDetail(Bl1SkillTileRow tile)
        {
            if (tile != null)
            {
                this.SelectedSkillText = tile.DetailText;
            }
        }

        public void RespecSkills()
        {
            var returned = 0;
            var tiles = new List<Bl1SkillTileRow>();
            if (this.ActionSkillTile != null)
            {
                tiles.Add(this.ActionSkillTile);
            }

            tiles.AddRange(this.SkillTrees.SelectMany(t => t.Tiers).SelectMany(t => t.Skills));
            foreach (var tile in tiles)
            {
                returned += tile.Points;
                tile.SetPoints(0);
            }

            this._UnspentPoints += returned;
            this.NotifyOfPropertyChange(nameof(UnspentPoints));
            this.RefreshSkillsText();
        }

        private void RefreshSkillsText()
        {
            if (this._Save == null)
            {
                this.SkillsText = string.Empty;
                return;
            }

            var spent = 0;
            if (this.ActionSkillTile != null)
            {
                spent += this.ActionSkillTile.Points;
            }

            spent += this.SkillTrees.SelectMany(t => t.Tiers).SelectMany(t => t.Skills).Sum(s => s.Points);
            var earnable = Math.Max(0, this._Save.Level - 4) + 4;
            var text = spent + " points spent · " + this._UnspentPoints + " unspent · " +
                       this.OtherSkills.Count(s => s.IsProficiency == true) + " proficiencies";
            if (spent > earnable)
            {
                text += " — more than level " + this._Save.Level + " can earn (" + earnable +
                        " with DLC points); the game tolerates it, WillowTree-style";
            }

            foreach (var tree in this.SkillTrees)
            {
                tree.RefreshTierWarnings();
            }

            this.SkillsText = text;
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
            set { if (this._CurrentQuest != value) { this._CurrentQuest = value; this.NotifyOfPropertyChange(nameof(CurrentQuest)); } }
        }

        public IEnumerable<string> QuestNames
        {
            get { return this.Quests.Select(q => q.Name); }
        }

        public void AddQuest(Bl1Quest quest)
        {
            this._List.Quests.Add(quest);
            this.Quests.Add(new Bl1QuestRow(quest));
            this.NotifyOfPropertyChange(nameof(QuestNames));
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

    internal class Bl1SkillTreeRow : PropertyChangedBase
    {
        public Bl1SkillTreeRow(string name)
        {
            this.Name = name;
        }

        public string Name { get; }

        public ObservableCollection<Bl1SkillTierRow> Tiers { get; } =
            new ObservableCollection<Bl1SkillTierRow>();

        public int PointsInTree
        {
            get { return this.Tiers.SelectMany(t => t.Skills).Sum(s => s.Points); }
        }

        public void RefreshTierWarnings()
        {
            var points = this.PointsInTree;
            foreach (var tier in this.Tiers)
            {
                tier.RefreshWarning(points);
            }
        }
    }

    internal class Bl1SkillTierRow : PropertyChangedBase
    {
        private string _WarningText = string.Empty;

        public Bl1SkillTierRow(int tier, int requiredPoints)
        {
            this.Tier = tier;
            this.RequiredPoints = requiredPoints;
        }

        public int Tier { get; }

        public int RequiredPoints { get; }

        public ObservableCollection<Bl1SkillTileRow> Skills { get; } =
            new ObservableCollection<Bl1SkillTileRow>();

        public string HeaderText
        {
            get
            {
                return this.RequiredPoints == 0
                    ? "Tier " + this.Tier
                    : "Tier " + this.Tier + " — needs " + this.RequiredPoints + " points in tree";
            }
        }

        public string WarningText
        {
            get { return this._WarningText; }
            private set { if (this._WarningText != value) { this._WarningText = value; this.NotifyOfPropertyChange(nameof(WarningText)); } }
        }

        public void RefreshWarning(int pointsInTree)
        {
            var tierPoints = this.Skills.Sum(s => s.Points);
            this.WarningText = tierPoints > 0 && pointsInTree < this.RequiredPoints
                ? "Points here before the tree requirement is met — the game may ignore them until it is."
                : string.Empty;
        }
    }

    internal class Bl1SkillTileRow : PropertyChangedBase
    {
        private readonly Bl1SkillInfo _Info;
        private Bl1Skill _Entry;
        private int _Points;

        public Bl1SkillTileRow(Bl1SkillInfo info, Bl1Skill entry, bool spendsPoints)
        {
            this._Info = info;
            this._Entry = entry;
            this.SpendsPoints = spendsPoints;
            this._Points = entry == null ? 0 : entry.Level;
        }

        public bool SpendsPoints { get; }

        public string DisplayName
        {
            get { return this._Info.Name; }
        }

        public System.Windows.Media.ImageSource Icon
        {
            get { return SkillIcons.GetIcon(this._Info.Asset); }
        }

        public int Points
        {
            get { return this._Points; }
        }

        public int MaxPoints
        {
            get { return this._Info.MaxPoints; }
        }

        public bool HasPoints
        {
            get { return this._Points > 0; }
        }

        public bool IsMaxed
        {
            get { return this._Points >= this._Info.MaxPoints; }
        }

        public bool IsOverMax
        {
            get { return this._Points > this._Info.MaxPoints; }
        }

        public string PipsText
        {
            get
            {
                var pips = string.Empty;
                for (var i = 0; i < this._Info.MaxPoints; i++)
                {
                    pips += i < this._Points ? "●" : "○";
                }

                return pips;
            }
        }

        public string GradeText
        {
            get { return this._Points + " / " + this._Info.MaxPoints; }
        }

        public string ToolTipText
        {
            get { return this.DetailText; }
        }

        public string DetailText
        {
            get
            {
                var text = this._Info.Name + " — " + this._Points + " / " + this._Info.MaxPoints +
                           ". " + (this._Info.Description ?? string.Empty);
                if (this.IsOverMax == true)
                {
                    text += " (Above the in-game maximum; kept as loaded.)";
                }

                return text;
            }
        }

        public bool AddPoint()
        {
            if (this._Points >= this._Info.MaxPoints)
            {
                return false;
            }

            this.SetPoints(this._Points + 1);
            return true;
        }

        public bool RemovePoint()
        {
            if (this._Points <= 0)
            {
                return false;
            }

            this.SetPoints(this._Points - 1);
            return true;
        }

        public void SetPoints(int points)
        {
            if (this._Points == points)
            {
                return;
            }

            this._Points = points;
            this.NotifyOfPropertyChange(nameof(Points));
            this.NotifyOfPropertyChange(nameof(PipsText));
            this.NotifyOfPropertyChange(nameof(GradeText));
            this.NotifyOfPropertyChange(nameof(HasPoints));
            this.NotifyOfPropertyChange(nameof(IsMaxed));
            this.NotifyOfPropertyChange(nameof(IsOverMax));
            this.NotifyOfPropertyChange(nameof(DetailText));
            this.NotifyOfPropertyChange(nameof(ToolTipText));
        }

        public void ExportData(Bl1SaveGame save)
        {
            if (this._Entry == null)
            {
                if (this._Points == 0)
                {
                    return;
                }

                this._Entry = new Bl1Skill
                {
                    Name = this._Info.Asset,
                    Level = this._Points,
                    Experience = 0,
                    InUse = -1,
                };
                save.Skills.Add(this._Entry);
                return;
            }

            this._Entry.Level = this._Points;
        }
    }

    internal class Bl1OtherSkillRow : PropertyChangedBase
    {
        private readonly Bl1Skill _Skill;
        private int _Level;
        private int _Experience;

        public Bl1OtherSkillRow(Bl1Skill skill)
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
            get { return this.IsProficiency == true ? "Proficiency" : "Internal Skill"; }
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
                    this.NotifyOfPropertyChange(nameof(LevelText));
                }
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
