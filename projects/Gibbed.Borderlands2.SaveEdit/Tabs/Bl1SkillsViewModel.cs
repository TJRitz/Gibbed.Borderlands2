// Borderlands 1 Skills panel (moved 2026-12-06, 1.4.1):
// skill trees in in-game layout with point editing, elemental
// artifacts, proficiencies and internal skills. Lives in the
// Character section, matching where BL2/TPS put Skills —
// Terry's standing rule is BL1 follows the BL2 standard.
// Warn-only throughout: odd states are flagged in words,
// never blocked, and untouched skills export byte-identical.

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
    [Export(typeof(Bl1SkillsViewModel))]
    internal class Bl1SkillsViewModel : PropertyChangedBase
    {
        private Bl1SaveGame _Save;
        private string _SkillsText = string.Empty;
        private string _SelectedSkillText = string.Empty;
        private int _UnspentPoints;

        public ObservableCollection<Bl1SkillTreeRow> SkillTrees { get; } =
            new ObservableCollection<Bl1SkillTreeRow>();

        public ObservableCollection<Bl1SkillTileRow> ArtifactTiles { get; } =
            new ObservableCollection<Bl1SkillTileRow>();

        public ObservableCollection<Bl1OtherSkillRow> OtherSkills { get; } =
            new ObservableCollection<Bl1OtherSkillRow>();

        public Bl1SkillTileRow ActionSkillTile { get; private set; }

        public string CharacterSkillsName { get; private set; } = string.Empty;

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

        public void ImportData(Bl1SaveGame save)
        {
            this._Save = save;
            this.BuildSkillTrees(save);
            this._UnspentPoints = save.SkillPoints;
            this.NotifyOfPropertyChange(nameof(UnspentPoints));
            this.RefreshSkillsText();
        }

        public void ExportData(Bl1SaveGame save)
        {
            save.SkillPoints = this._UnspentPoints;
            this.ExportSkills(save);
        }

        public void ClearData()
        {
            this._Save = null;
            this.SkillTrees.Clear();
            this.ArtifactTiles.Clear();
            this.OtherSkills.Clear();
            this.ActionSkillTile = null;
            this.CharacterSkillsName = string.Empty;
            this.SkillsText = string.Empty;
            this.SelectedSkillText = string.Empty;
            this.NotifyOfPropertyChange(nameof(ActionSkillTile));
            this.NotifyOfPropertyChange(nameof(CharacterSkillsName));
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

            // 1.4.1: Respec clears the elemental artifacts too.
            // Artifacts never spend skill points (their tiles are
            // built with spendsPoints: false), so zeroing them
            // returns nothing to the pool. Only the level zeroes —
            // the game-marked equipped artifact (InUse) stays
            // marked, because export writes the level only.
            foreach (var tile in this.ArtifactTiles)
            {
                tile.SetPoints(0);
            }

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
            set
            {
                if (this._Level != value)
                {
                    this._Level = value;
                    this.NotifyOfPropertyChange(nameof(Level));
                    this.NotifyOfPropertyChange(nameof(LevelText));
                }
            }
        }

        public int Experience
        {
            get { return this._Experience; }
            set
            {
                if (this._Experience != value)
                {
                    this._Experience = value;
                    this.NotifyOfPropertyChange(nameof(Experience));
                    this.NotifyOfPropertyChange(nameof(ExperienceText));
                }
            }
        }

        // Grid cells bind to text (see GridNumberText): a
        // raw int binding throws on an over-long number and
        // traps focus in the cell.
        public string LevelText
        {
            get { return GridNumberText.FormatCount(this._Level); }
            set
            {
                int parsed;
                if (GridNumberText.TryParseCount(value, out parsed) == true)
                {
                    this._Level = parsed;
                }

                this.NotifyOfPropertyChange(nameof(LevelText));
                this.NotifyOfPropertyChange(nameof(Level));
            }
        }

        public string ExperienceText
        {
            get { return GridNumberText.FormatCount(this._Experience); }
            set
            {
                int parsed;
                if (GridNumberText.TryParseCount(value, out parsed) == true)
                {
                    this._Experience = parsed;
                }

                this.NotifyOfPropertyChange(nameof(ExperienceText));
                this.NotifyOfPropertyChange(nameof(Experience));
            }
        }

        public void ExportData()
        {
            this._Skill.Level = this._Level;
            this._Skill.Experience = this._Experience;
        }
    }

}
