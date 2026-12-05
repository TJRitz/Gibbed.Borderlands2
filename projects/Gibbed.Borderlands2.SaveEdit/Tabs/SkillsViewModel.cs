/* Copyright (c) 2019 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

// New file added 2026-11-29 (TJRitz fork): Skills tab. Shows the three skill
// trees for the character's class, laid out like the game, with click to add
// a point, right-click (or the minus button) to remove one, and an
// "add all skills" button. A fresh character whose SkillData list is empty
// gets all of its class's skills added at grade 0 on load (the game always
// stores every skill for the class, even at grade 0); otherwise only Grade
// values change, and GradePoints / EquippedSlotIndex are never touched.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Linq;
using System.Text;
using System.Windows;
using Caliburn.Micro;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(SkillsViewModel))]
    internal class SkillsViewModel : PropertyChangedBase
    {
        #region Imports
        private ShellViewModel _Shell;

        [Import(typeof(ShellViewModel))]
        public ShellViewModel Shell
        {
            get { return this._Shell; }
            set
            {
                this._Shell = value;
                this.NotifyOfPropertyChange(nameof(Shell));
            }
        }
        #endregion

        #region Fields
        private string _PlayerClass;
        private string _ClassDisplayName = "No save open";
        private int _UnspentPoints;
        private int _TotalPointsSpent;
        private SkillEntryViewModel _ActionSkill;
        #endregion

        #region Properties
        public string PlayerClass
        {
            get { return this._PlayerClass; }
            private set
            {
                if (this._PlayerClass != value)
                {
                    this._PlayerClass = value;
                    this.NotifyOfPropertyChange(nameof(PlayerClass));
                }
            }
        }

        // Skill detail readout (2026-12-04): the hovered/clicked
        // skill's name, what it does, and its per-rank effect —
        // the game's skill-screen text, inside the editor.
        private string _SelectedSkillDetail =
            "Hover a skill to see what it does.";

        public string SelectedSkillDetail
        {
            get { return this._SelectedSkillDetail; }
        }

        public void ShowSkillDetail(SkillEntryViewModel skill)
        {
            if (skill == null)
            {
                return;
            }

            var text = skill.DisplayName + " — " + skill.GradeText;
            var description = skill.DescriptionText;
            text += description != null
                ? "\n" + description
                : "\nNo description for this skill yet.";
            if (this._SelectedSkillDetail != text)
            {
                this._SelectedSkillDetail = text;
                this.NotifyOfPropertyChange(nameof(SelectedSkillDetail));
            }
        }

        public string ClassDisplayName
        {
            get { return this._ClassDisplayName; }
            private set
            {
                if (this._ClassDisplayName != value)
                {
                    this._ClassDisplayName = value;
                    this.NotifyOfPropertyChange(nameof(ClassDisplayName));
                }
            }
        }

        // Unspent points (GeneralSkillPoints). Loaded from the save
        // and written back on export; spending points here does not
        // spend it either, so modded saves whose grade sums already
        // exceed the level budget keep working. The one action that
        // moves it is respec, which refunds every spent point into
        // the pool (see DoRespecSkills). _Imported guards the
        // export write: until ImportData has loaded a save, the
        // pool value here is a default and must never be written.
        private bool _Imported;

        public int UnspentPoints
        {
            get { return this._UnspentPoints; }
            private set
            {
                if (this._UnspentPoints != value)
                {
                    this._UnspentPoints = value;
                    this.NotifyOfPropertyChange(nameof(UnspentPoints));
                }
            }
        }

        public int TotalPointsSpent
        {
            get { return this._TotalPointsSpent; }
            private set
            {
                if (this._TotalPointsSpent != value)
                {
                    this._TotalPointsSpent = value;
                    this.NotifyOfPropertyChange(nameof(TotalPointsSpent));
                }
            }
        }

        public bool HasSkills
        {
            get { return this.Trees.Count > 0 || this.ActionSkill != null; }
        }

        public Visibility NoSkillsVisibility
        {
            get { return this.HasSkills == true ? Visibility.Collapsed : Visibility.Visible; }
        }

        public Visibility ContentVisibility
        {
            get { return this.HasSkills == true ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility ActionSkillVisibility
        {
            get { return this.ActionSkill != null ? Visibility.Visible : Visibility.Collapsed; }
        }

        // Safe Load (2026-12-02): modded/custom class or unknown
        // mod skills in the open save. Unknown skills are shown
        // as stored; respec and add-all leave them untouched.
        private bool _IsModdedClass;
        private string _ModdedNote;

        public bool IsModdedClass
        {
            get { return this._IsModdedClass; }
            private set
            {
                if (this._IsModdedClass != value)
                {
                    this._IsModdedClass = value;
                    this.NotifyOfPropertyChange(nameof(IsModdedClass));
                    this.NotifyOfPropertyChange(nameof(ModdedVisibility));
                }
            }
        }

        public string ModdedNote
        {
            get { return this._ModdedNote; }
            private set
            {
                if (this._ModdedNote != value)
                {
                    this._ModdedNote = value;
                    this.NotifyOfPropertyChange(nameof(ModdedNote));
                }
            }
        }

        public Visibility ModdedVisibility
        {
            get { return this._IsModdedClass == true ? Visibility.Visible : Visibility.Collapsed; }
        }

        public SkillEntryViewModel ActionSkill
        {
            get { return this._ActionSkill; }
            private set
            {
                if (this._ActionSkill != value)
                {
                    this._ActionSkill = value;
                    this.NotifyOfPropertyChange(nameof(ActionSkill));
                    this.NotifyOfPropertyChange(nameof(ActionSkillVisibility));
                }
            }
        }

        public ObservableCollection<SkillTreeViewModel> Trees { get; private set; }

        // Every entry in the open save, action skill included. Kept so
        // ExportData and DoAddAllSkills can reach entries that do not belong
        // to any of the three trees.
        private List<SkillEntryViewModel> _AllEntries = new List<SkillEntryViewModel>();
        #endregion

        [ImportingConstructor]
        public SkillsViewModel()
        {
            this.Trees = new ObservableCollection<SkillTreeViewModel>();
        }

        private void OnSkillEntryPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "Grade")
            {
                this.RefreshTotals();
            }
        }

        private void RefreshTotals()
        {
            var total = 0;
            foreach (var entry in this._AllEntries)
            {
                total += entry.Grade;
            }

            this.TotalPointsSpent = total;

            foreach (var tree in this.Trees)
            {
                tree.RefreshPoints();
            }

            this.NotifyOfPropertyChange(nameof(HasSkills));
            this.NotifyOfPropertyChange(nameof(NoSkillsVisibility));
            this.NotifyOfPropertyChange(nameof(ContentVisibility));
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame)
        {
            this.Trees.Clear();
            this._AllEntries.Clear();
            this.ActionSkill = null;
            this.TotalPointsSpent = 0;

            if (saveGame == null)
            {
                this.PlayerClass = null;
                this.ClassDisplayName = "No save open";
                this.UnspentPoints = 0;
                this._Imported = false;
                this.IsModdedClass = false;
                this.ModdedNote = null;
                return;
            }

            this.PlayerClass = saveGame.PlayerClass;
            this.ClassDisplayName = GetClassDisplayName(saveGame.PlayerClass);
            this.UnspentPoints = saveGame.GeneralSkillPoints;
            this._Imported = true;

            var modded = ModdedClassCheck.Check(saveGame);
            this.IsModdedClass = modded.IsModded;
            this.ModdedNote = modded.IsModded == true
                ? (modded.ClassKnown == false
                    ? "Modded/custom class (" + modded.ClassDisplayName + ") — Safe Load is on. "
                    : "Custom skills detected — Safe Load is on. ") +
                  "Skills the editor does not know are labeled (custom) and shown exactly as stored; respec and add-all-skills leave them untouched. " +
                  "You can still adjust individual skill grades by hand."
                : null;

            var skillData = saveGame.SkillData;
            if (skillData == null || skillData.Count == 0)
            {
                // Fresh character with no SkillData at all, or an empty list:
                // the game always stores ALL skills for the class (even at
                // grade 0), so populate the list from the class's skill
                // table. That way the trees show up right away and "add all
                // skills" can max them, instead of the tab showing nothing.
                // GradePoints and EquippedSlotIndex stay 0 (both unused).
                var newClassInfo = GetClassInfo(saveGame.PlayerClass);
                if (newClassInfo == null)
                {
                    // Unknown class: nothing to populate from.
                    this.RefreshTotals();
                    return;
                }
                if (skillData == null)
                {
                    skillData = new List<SkillData>();
                    saveGame.SkillData = skillData;
                }
                skillData.Add(new SkillData()
                {
                    Skill = newClassInfo.ActionSkillCode,
                    Grade = 0,
                    GradePoints = 0,
                    EquippedSlotIndex = 0,
                });
                foreach (var tree in newClassInfo.TreeOrder)
                {
                    foreach (var def in SkillTable.Values
                        .Where(d => d.IsActionSkill == false && d.Tree == tree)
                        .OrderBy(d => d.Tier)
                        .ThenBy(d => d.Code))
                    {
                        skillData.Add(new SkillData()
                        {
                            Skill = def.Code,
                            Grade = 0,
                            GradePoints = 0,
                            EquippedSlotIndex = 0,
                        });
                    }
                }
            }

            var classInfo = GetClassInfo(saveGame.PlayerClass);

            // Build one entry view model per SkillData entry. Every entry
            // below maps 1:1 to an entry in the save (a fresh character's
            // entries were populated just above, so they are in the save
            // too).
            var entries = new List<SkillEntryViewModel>();
            foreach (var data in skillData)
            {
                if (data == null || string.IsNullOrEmpty(data.Skill) == true)
                {
                    continue;
                }

                var entry = new SkillEntryViewModel(data);
                entry.PropertyChanged += this.OnSkillEntryPropertyChanged;
                entries.Add(entry);
            }

            this._AllEntries = entries;

            // The action skill lives above the three trees, like in the game.
            SkillEntryViewModel actionSkill = null;
            foreach (var entry in entries)
            {
                if (entry.IsActionSkill == true)
                {
                    actionSkill = entry;
                    break;
                }
            }

            if (actionSkill != null)
            {
                this.ActionSkill = actionSkill;
            }

            // Group the rest by tree, in the class's tree order. Trees the
            // class does not know about (modded saves) are appended after, in
            // first-seen order.
            var treeOrder = new List<string>();
            if (classInfo != null)
            {
                treeOrder.AddRange(classInfo.TreeOrder);
            }

            var byTree = new Dictionary<string, List<SkillEntryViewModel>>(StringComparer.Ordinal);
            var seenTrees = new List<string>();
            foreach (var entry in entries)
            {
                if (entry == actionSkill)
                {
                    continue;
                }

                List<SkillEntryViewModel> list;
                if (byTree.TryGetValue(entry.TreeCode, out list) == false)
                {
                    list = new List<SkillEntryViewModel>();
                    byTree.Add(entry.TreeCode, list);
                    seenTrees.Add(entry.TreeCode);
                }

                list.Add(entry);
            }

            var orderedTrees = new List<string>();
            foreach (var tree in treeOrder)
            {
                if (byTree.ContainsKey(tree) == true)
                {
                    orderedTrees.Add(tree);
                }
            }

            foreach (var tree in seenTrees)
            {
                if (orderedTrees.Contains(tree) == false)
                {
                    orderedTrees.Add(tree);
                }
            }

            foreach (var treeCode in orderedTrees)
            {
                var tree = new SkillTreeViewModel(treeCode, GetTreeDisplayName(treeCode));
                foreach (var entry in byTree[treeCode])
                {
                    tree.AddSkill(entry);
                }

                tree.FinishBuild();
                this.Trees.Add(tree);
            }

            this.RefreshTotals();
        }

        public void ClearData()
        {
            // ImportData(null) is the designed empty state.
            this.ImportData(null);
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame)
        {
            if (saveGame == null || saveGame.SkillData == null)
            {
                return;
            }

            // Only ever writes Grade back into the entries that were already
            // in the save. Never adds or removes entries, and never touches
            // GradePoints or EquippedSlotIndex.
            foreach (var entry in this._AllEntries)
            {
                if (entry.Data == null)
                {
                    continue;
                }

                if (saveGame.SkillData.Contains(entry.Data) == false)
                {
                    continue;
                }

                entry.Data.Grade = entry.Grade;
            }

            // Unspent points ride along so a respec refund actually
            // lands in the save. The value is loaded from the save on
            // import and only moves when a respec refunds points, so
            // an untouched save writes back the number it already had.
            // The guard keeps a view model that never imported (no
            // save opened through it) from zeroing the pool.
            if (this._Imported == true)
            {
                saveGame.GeneralSkillPoints = this.UnspentPoints;
            }
        }

        public void DoRespecSkills()
        {
            // Zero every spendable skill and refund its points to the
            // unspent pool, like the game's Quick Change respec but
            // free. Internal entries (Krieg's _Bloodlust, the
            // fire/status detectors and listeners, Maya's
            // Skill_Sphere) are not real skills: they keep their
            // grades and contribute nothing to the refund. Modded
            // point totals survive — the refund adds to whatever
            // unspent pool the save already had.
            int refund = 0;
            foreach (var entry in this._AllEntries)
            {
                if (entry.IsInternal == true)
                {
                    continue;
                }

                // Safe Load: a skill the editor does not know
                // (modded/custom class) is never zeroed or
                // refunded — its grade may not be spendable
                // points at all, and zeroing it would strip mod
                // data the user did not ask to touch.
                if (entry.IsKnown == false)
                {
                    continue;
                }

                refund += entry.Grade;
                entry.Grade = 0;
            }

            if (refund != 0)
            {
                this.UnspentPoints = this.UnspentPoints + refund;
            }

            this.RefreshTotals();
        }

        public void DoAddAllSkills()
        {
            // Grade 5 for regular skills, grade 1 for the action skill and
            // for 1-point skills (capstones and the other 1-point skills).
            // A skill whose own maximum is lower than 5 (Smaller, Lighter,
            // Faster tops out at 4) gets its own maximum instead of 5.
            // Internal entries (Krieg's _Bloodlust, the fire/status
            // detectors and listeners, Maya's Skill_Sphere) are not real
            // skills and are left exactly as they are.
            foreach (var entry in this._AllEntries)
            {
                if (entry.IsInternal == true)
                {
                    continue;
                }

                // Safe Load: unknown (modded) skills keep their
                // stored grade — their real maximum is unknown,
                // so raising them to a guessed cap could break
                // the mod's own rules.
                if (entry.IsKnown == false)
                {
                    continue;
                }

                entry.Grade = entry.MaxGrade <= 1 ? 1 : entry.MaxGrade;
            }

            this.RefreshTotals();
        }

        #region Skill data
        // Static skill table, verified against the Borderlands wiki skill
        // trees (tiers and maximum ranks) and against Terry's own saves
        // (every skill code below for Gaige, Maya, Krieg and Salvador was
        // confirmed present in his saves). Axton and Zer0 codes follow the
        // same package naming as the other classes; if a code ever fails to
        // match, the skill still shows up (see SkillEntryViewModel) in its
        // tree's "Other skills" row, so a wrong code can never hide a skill.
        internal sealed class SkillDefinition
        {
            public string Code;
            public string DisplayName;
            public string Tree;
            public int Tier;
            public int MaxGrade;
            public bool IsActionSkill;
        }

        internal sealed class ClassInfo
        {
            public string Name;
            public string Class;
            public string ActionSkillCode;
            public string[] TreeOrder;
        }

        private static readonly Dictionary<string, SkillDefinition> SkillTable =
            new Dictionary<string, SkillDefinition>(StringComparer.Ordinal);

        private static readonly Dictionary<string, ClassInfo> ClassTable =
            new Dictionary<string, ClassInfo>(StringComparer.Ordinal);

        private static readonly Dictionary<string, string> TreeDisplayNames =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static void AddSkill(string code, string displayName, string tree, int tier, int maxGrade)
        {
            SkillTable.Add(code, new SkillDefinition()
            {
                Code = code,
                DisplayName = displayName,
                Tree = tree,
                Tier = tier,
                MaxGrade = maxGrade,
                IsActionSkill = false,
            });
        }

        private static void AddActionSkill(string code, string displayName)
        {
            SkillTable.Add(code, new SkillDefinition()
            {
                Code = code,
                DisplayName = displayName,
                Tree = "Action",
                Tier = 0,
                MaxGrade = 1,
                IsActionSkill = true,
            });
        }

        static SkillsViewModel()
        {
            TreeDisplayNames.Add("Gun_Lust", "Gun Lust");
            TreeDisplayNames.Add("BestFriendsForever", "Best Friends Forever");
            TreeDisplayNames.Add("LittleBigTrouble", "Little Big Trouble");
            TreeDisplayNames.Add("EmbraceChaos", "Ordered Chaos");

            ClassTable.Add("GD_Soldier.Character.CharClass_Soldier", new ClassInfo()
            {
                Name = "Axton",
                Class = "Commando",
                ActionSkillCode = "GD_Soldier_Skills.ActionSkill.Skill_SabreTurret",
                TreeOrder = new[] { "Guerrilla", "Gunpowder", "Survival" },
            });
            ClassTable.Add("GD_Assassin.Character.CharClass_Assassin", new ClassInfo()
            {
                Name = "Zer0",
                Class = "Assassin",
                ActionSkillCode = "GD_Assassin_Skills.ActionSkill.Skill_Deception",
                TreeOrder = new[] { "Sniping", "Cunning", "Bloodshed" },
            });
            ClassTable.Add("GD_Siren.Character.CharClass_Siren", new ClassInfo()
            {
                Name = "Maya",
                Class = "Siren",
                ActionSkillCode = "GD_Siren_Skills.Phaselock.Skill_Phaselock",
                TreeOrder = new[] { "Motion", "Harmony", "Cataclysm" },
            });
            ClassTable.Add("GD_Mercenary.Character.CharClass_Mercenary", new ClassInfo()
            {
                Name = "Salvador",
                Class = "Gunzerker",
                ActionSkillCode = "GD_Mercenary_Skills.ActionSkill.Skill_Gunzerking",
                TreeOrder = new[] { "Gun_Lust", "Rampage", "Brawn" },
            });
            ClassTable.Add("GD_Tulip_Mechromancer.Character.CharClass_Mechromancer", new ClassInfo()
            {
                Name = "Gaige",
                Class = "Mechromancer",
                ActionSkillCode = "GD_Tulip_Mechromancer_Skills.Action.Skill_DeathTrap",
                TreeOrder = new[] { "BestFriendsForever", "LittleBigTrouble", "EmbraceChaos" },
            });
            ClassTable.Add("GD_Lilac_PlayerClass.Character.CharClass_LilacPlayerClass", new ClassInfo()
            {
                Name = "Krieg",
                Class = "Psycho",
                ActionSkillCode = "GD_Lilac_SkillsBase.ActionSkill.Skill_Psycho",
                TreeOrder = new[] { "Bloodlust", "Hellborn", "Mania" },
            });

            // Action skills.
            AddActionSkill("GD_Soldier_Skills.ActionSkill.Skill_SabreTurret", "Sabre Turret");
            AddActionSkill("GD_Assassin_Skills.ActionSkill.Skill_Deception", "Decepti0n");
            AddActionSkill("GD_Siren_Skills.Phaselock.Skill_Phaselock", "Phaselock");
            AddActionSkill("GD_Mercenary_Skills.ActionSkill.Skill_Gunzerking", "Gunzerking");
            AddActionSkill("GD_Tulip_Mechromancer_Skills.Action.Skill_DeathTrap", "Deathtrap");
            AddActionSkill("GD_Lilac_SkillsBase.ActionSkill.Skill_Psycho", "Buzz Axe Rampage");

            // Axton, Commando.
            const string soldier = "GD_Soldier_Skills.";
            AddSkill(soldier + "Guerrilla.Sentry", "Sentry", "Guerrilla", 1, 5);
            AddSkill(soldier + "Guerrilla.Ready", "Ready", "Guerrilla", 1, 5);
            AddSkill(soldier + "Guerrilla.LaserSight", "Laser Sight", "Guerrilla", 2, 5);
            AddSkill(soldier + "Guerrilla.Willing", "Willing", "Guerrilla", 2, 5);
            AddSkill(soldier + "Guerrilla.Onslaught", "Onslaught", "Guerrilla", 3, 5);
            AddSkill(soldier + "Guerrilla.ScorchedEarth", "Scorched Earth", "Guerrilla", 3, 1);
            AddSkill(soldier + "Guerrilla.Able", "Able", "Guerrilla", 3, 5);
            AddSkill(soldier + "Guerrilla.Grenadier", "Grenadier", "Guerrilla", 4, 5);
            AddSkill(soldier + "Guerrilla.CrisisManagement", "Crisis Management", "Guerrilla", 5, 5);
            AddSkill(soldier + "Guerrilla.DoubleUp", "Double Up", "Guerrilla", 6, 1);
            AddSkill(soldier + "Gunpowder.Impact", "Impact", "Gunpowder", 1, 5);
            AddSkill(soldier + "Gunpowder.Expertise", "Expertise", "Gunpowder", 1, 5);
            AddSkill(soldier + "Gunpowder.Overload", "Overload", "Gunpowder", 2, 5);
            AddSkill(soldier + "Gunpowder.MetalStorm", "Metal Storm", "Gunpowder", 2, 5);
            AddSkill(soldier + "Gunpowder.Steady", "Steady", "Gunpowder", 3, 5);
            AddSkill(soldier + "Gunpowder.LongbowTurret", "Longbow Turret", "Gunpowder", 3, 1);
            AddSkill(soldier + "Gunpowder.Battlefront", "Battlefront", "Gunpowder", 4, 5);
            AddSkill(soldier + "Gunpowder.DutyCalls", "Duty Calls", "Gunpowder", 4, 5);
            AddSkill(soldier + "Gunpowder.DoOrDie", "Do or Die", "Gunpowder", 4, 1);
            AddSkill(soldier + "Gunpowder.Ranger", "Ranger", "Gunpowder", 5, 5);
            AddSkill(soldier + "Gunpowder.Nuke", "Nuke", "Gunpowder", 6, 1);
            AddSkill(soldier + "Survival.Healthy", "Healthy", "Survival", 1, 5);
            AddSkill(soldier + "Survival.Preparation", "Preparation", "Survival", 1, 5);
            AddSkill(soldier + "Survival.LastDitchEffort", "Last Ditch Effort", "Survival", 2, 5);
            AddSkill(soldier + "Survival.Pressure", "Pressure", "Survival", 2, 5);
            AddSkill(soldier + "Survival.Forbearance", "Forbearance", "Survival", 3, 5);
            AddSkill(soldier + "Survival.QuickCharge", "Quick Charge", "Survival", 3, 5);
            AddSkill(soldier + "Survival.PhalanxShield", "Phalanx Shield", "Survival", 4, 1);
            AddSkill(soldier + "Survival.Resourceful", "Resourceful", "Survival", 4, 5);
            AddSkill(soldier + "Survival.MagLock", "Mag-Lock", "Survival", 5, 1);
            AddSkill(soldier + "Survival.Grit", "Grit", "Survival", 5, 5);
            AddSkill(soldier + "Survival.Gemini", "Gemini", "Survival", 6, 1);

            // Zer0, Assassin.
            const string assassin = "GD_Assassin_Skills.";
            AddSkill(assassin + "Sniping.Headsh0t", "Headsh0t", "Sniping", 1, 5);
            AddSkill(assassin + "Sniping.0ptics", "0ptics", "Sniping", 1, 5);
            AddSkill(assassin + "Sniping.Killer", "Killer", "Sniping", 2, 5);
            AddSkill(assassin + "Sniping.Precisi0n", "Precisi0n", "Sniping", 2, 5);
            AddSkill(assassin + "Sniping.0neSh0t0neKill", "0ne Sh0t 0ne Kill", "Sniping", 3, 5);
            AddSkill(assassin + "Sniping.Vel0city", "Vel0city", "Sniping", 3, 5);
            AddSkill(assassin + "Sniping.B0re", "B0re", "Sniping", 3, 1);
            AddSkill(assassin + "Sniping.KillC0nfirmed", "Kill C0nfirmed", "Sniping", 4, 5);
            AddSkill(assassin + "Sniping.At0neWithTheGun", "At 0ne with the Gun", "Sniping", 5, 5);
            AddSkill(assassin + "Sniping.CriticalAscensi0n", "Critical Ascensi0n", "Sniping", 6, 1);
            AddSkill(assassin + "Cunning.FastHands", "Fast Hands", "Cunning", 1, 5);
            AddSkill(assassin + "Cunning.C0unterStrike", "C0unter Strike", "Cunning", 1, 5);
            AddSkill(assassin + "Cunning.Fearless", "Fearless", "Cunning", 2, 5);
            AddSkill(assassin + "Cunning.Ambush", "Ambush", "Cunning", 2, 5);
            AddSkill(assassin + "Cunning.RisingSh0t", "Rising Sh0t", "Cunning", 3, 5);
            AddSkill(assassin + "Cunning.Unf0rseen", "Unf0rseen", "Cunning", 3, 5);
            AddSkill(assassin + "Cunning.Deathmark", "Death Mark", "Cunning", 3, 1);
            AddSkill(assassin + "Cunning.Innervate", "Innervate", "Cunning", 4, 5);
            AddSkill(assassin + "Cunning.Tw0Fang", "Tw0 Fang", "Cunning", 5, 5);
            AddSkill(assassin + "Cunning.DeathBl0ss0m", "Death Bl0ss0m", "Cunning", 6, 1);
            AddSkill(assassin + "Bloodshed.KillingBl0w", "Killing Bl0w", "Bloodshed", 1, 5);
            AddSkill(assassin + "Bloodshed.Ir0nHand", "Ir0n Hand", "Bloodshed", 1, 5);
            AddSkill(assassin + "Bloodshed.Grim", "Grim", "Bloodshed", 2, 5);
            AddSkill(assassin + "Bloodshed.BeLikeWater", "Be Like Water", "Bloodshed", 2, 5);
            AddSkill(assassin + "Bloodshed.F0ll0wthr0ugh", "F0ll0wthr0ugh", "Bloodshed", 3, 5);
            AddSkill(assassin + "Bloodshed.Backstab", "Backstab", "Bloodshed", 3, 5);
            AddSkill(assassin + "Bloodshed.Execute", "Execute", "Bloodshed", 3, 1);
            AddSkill(assassin + "Bloodshed.Resurgence", "Resurgence", "Bloodshed", 4, 5);
            AddSkill(assassin + "Bloodshed.LikeTheWind", "Like the Wind", "Bloodshed", 5, 5);
            AddSkill(assassin + "Bloodshed.ManyMustFall", "Many Must Fall", "Bloodshed", 6, 1);

            // Maya, Siren.
            const string siren = "GD_Siren_Skills.";
            AddSkill(siren + "Motion.Ward", "Ward", "Motion", 1, 5);
            AddSkill(siren + "Motion.Accelerate", "Accelerate", "Motion", 1, 5);
            AddSkill(siren + "Motion.Suspension", "Suspension", "Motion", 2, 5);
            AddSkill(siren + "Motion.KineticReflection", "Kinetic Reflection", "Motion", 2, 5);
            AddSkill(siren + "Motion.Fleet", "Fleet", "Motion", 3, 5);
            AddSkill(siren + "Motion.Inertia", "Inertia", "Motion", 3, 5);
            AddSkill(siren + "Motion.Converge", "Converge", "Motion", 3, 1);
            AddSkill(siren + "Motion.Quicken", "Quicken", "Motion", 4, 5);
            AddSkill(siren + "Motion.SubSequence", "Sub-Sequence", "Motion", 5, 5);
            AddSkill(siren + "Motion.ThoughtLock", "Thoughtlock", "Motion", 6, 1);
            AddSkill(siren + "Harmony.MindsEye", "Mind's Eye", "Harmony", 1, 5);
            AddSkill(siren + "Harmony.SweetRelease", "Sweet Release", "Harmony", 1, 5);
            AddSkill(siren + "Harmony.Restoration", "Restoration", "Harmony", 2, 5);
            AddSkill(siren + "Harmony.Wreck", "Wreck", "Harmony", 2, 5);
            AddSkill(siren + "Harmony.Elated", "Elated", "Harmony", 3, 5);
            AddSkill(siren + "Harmony.Recompense", "Recompense", "Harmony", 3, 5);
            AddSkill(siren + "Harmony.Res", "Res", "Harmony", 3, 1);
            AddSkill(siren + "Harmony.Sustenance", "Sustenance", "Harmony", 4, 5);
            AddSkill(siren + "Harmony.LifeTap", "Life Tap", "Harmony", 5, 5);
            AddSkill(siren + "Harmony.Scorn", "Scorn", "Harmony", 6, 1);
            AddSkill(siren + "Cataclysm.Flicker", "Flicker", "Cataclysm", 1, 5);
            AddSkill(siren + "Cataclysm.Foresight", "Foresight", "Cataclysm", 1, 5);
            AddSkill(siren + "Cataclysm.Immolate", "Immolate", "Cataclysm", 2, 5);
            AddSkill(siren + "Cataclysm.Helios", "Helios", "Cataclysm", 2, 5);
            AddSkill(siren + "Cataclysm.ChainReaction", "Chain Reaction", "Cataclysm", 3, 5);
            AddSkill(siren + "Cataclysm.Backdraft", "Backdraft", "Cataclysm", 3, 5);
            AddSkill(siren + "Cataclysm.CloudKill", "Cloud Kill", "Cataclysm", 3, 1);
            AddSkill(siren + "Cataclysm.Reaper", "Reaper", "Cataclysm", 4, 5);
            AddSkill(siren + "Cataclysm.BlightPhoenix", "Blight Phoenix", "Cataclysm", 5, 5);
            AddSkill(siren + "Cataclysm.Ruin", "Ruin", "Cataclysm", 6, 1);

            // Salvador, Gunzerker.
            const string mercenary = "GD_Mercenary_Skills.";
            AddSkill(mercenary + "Gun_Lust.LockedandLoaded", "Locked and Loaded", "Gun_Lust", 1, 5);
            AddSkill(mercenary + "Gun_Lust.QuickDraw", "Quick Draw", "Gun_Lust", 1, 5);
            AddSkill(mercenary + "Gun_Lust.ImYourHuckleberry", "I'm Your Huckleberry", "Gun_Lust", 2, 5);
            AddSkill(mercenary + "Gun_Lust.AllIneedIsOne", "All I Need is One", "Gun_Lust", 2, 5);
            AddSkill(mercenary + "Gun_Lust.DivergentLikness", "Divergent Likeness", "Gun_Lust", 3, 5);
            AddSkill(mercenary + "Gun_Lust.MoneyShot", "Money Shot", "Gun_Lust", 3, 5);
            AddSkill(mercenary + "Gun_Lust.AutoLoader", "Auto-Loader", "Gun_Lust", 3, 1);
            AddSkill(mercenary + "Gun_Lust.LayWaste", "Lay Waste", "Gun_Lust", 4, 5);
            AddSkill(mercenary + "Gun_Lust.DownNotOut", "Down Not Out", "Gun_Lust", 4, 1);
            AddSkill(mercenary + "Gun_Lust.KeepItPipingHot", "Keep It Piping Hot", "Gun_Lust", 5, 5);
            AddSkill(mercenary + "Gun_Lust.NoKillLikeOverkill", "No Kill Like Overkill", "Gun_Lust", 6, 1);
            AddSkill(mercenary + "Rampage.Inconceivable", "Inconceivable", "Rampage", 1, 5);
            AddSkill(mercenary + "Rampage.FilledtotheBrim", "Filled to the Brim", "Rampage", 1, 5);
            AddSkill(mercenary + "Rampage.AllInTheReflexes", "All in the Reflexes", "Rampage", 2, 5);
            AddSkill(mercenary + "Rampage.LastLonger", "Last Longer", "Rampage", 2, 5);
            AddSkill(mercenary + "Rampage.ImReadyAlready", "I'm Ready Already", "Rampage", 3, 5);
            AddSkill(mercenary + "Rampage.5Shotsor6", "5 Shots or 6", "Rampage", 3, 5);
            AddSkill(mercenary + "Rampage.SteadyAsSheGoes", "Steady as She Goes", "Rampage", 3, 1);
            AddSkill(mercenary + "Rampage.YippeeKiYay", "Yippee Ki Yay", "Rampage", 4, 5);
            AddSkill(mercenary + "Rampage.DoubleYourFun", "Double Your Fun", "Rampage", 4, 1);
            AddSkill(mercenary + "Rampage.GetSome", "Get Some", "Rampage", 5, 5);
            AddSkill(mercenary + "Rampage.KeepFiring", "Keep Firing...", "Rampage", 6, 1);
            AddSkill(mercenary + "Brawn.Diehard", "Hard to Kill", "Brawn", 1, 5);
            AddSkill(mercenary + "Brawn.Incite", "Incite", "Brawn", 1, 5);
            AddSkill(mercenary + "Brawn.Asbestos", "Asbestos", "Brawn", 2, 5);
            AddSkill(mercenary + "Brawn.ImTheJuggernaut", "I'm the Juggernaut", "Brawn", 2, 5);
            AddSkill(mercenary + "Brawn.AintGotTimeToBleed", "Ain't Got Time to Bleed", "Brawn", 3, 5);
            AddSkill(mercenary + "Brawn.OutOfBubblegum", "Out of Bubblegum", "Brawn", 3, 5);
            AddSkill(mercenary + "Brawn.FistfulOfHurt", "Fistful of Hurt", "Brawn", 3, 1);
            AddSkill(mercenary + "Brawn.BusThatCantSlowDown", "Bus That Can't Slow Down", "Brawn", 4, 5);
            AddSkill(mercenary + "Brawn.JustGotReal", "Just Got Real", "Brawn", 4, 5);
            AddSkill(mercenary + "Brawn.SexualTyrannosaurus", "Sexual Tyrannosaurus", "Brawn", 5, 5);
            AddSkill(mercenary + "Brawn.ComeAtMeBro", "Come At Me Bro", "Brawn", 6, 1);

            // Gaige, Mechromancer.
            const string tulip = "GD_Tulip_Mechromancer_Skills.";
            AddSkill(tulip + "BestFriendsForever.CloseEnough", "Close Enough", "BestFriendsForever", 1, 5);
            AddSkill(tulip + "BestFriendsForever.CookingUpTrouble", "Cooking Up Trouble", "BestFriendsForever", 1, 5);
            AddSkill(tulip + "BestFriendsForever.FancyMathematics", "Fancy Mathematics", "BestFriendsForever", 2, 5);
            AddSkill(tulip + "BestFriendsForever.BuckUp", "Buck Up", "BestFriendsForever", 2, 1);
            AddSkill(tulip + "BestFriendsForever.TheBetterHalf", "The Better Half", "BestFriendsForever", 2, 5);
            AddSkill(tulip + "BestFriendsForever.PotentAsAPony", "Potent as a Pony", "BestFriendsForever", 3, 5);
            AddSkill(tulip + "BestFriendsForever.UpshotRobot", "Upshot Robot", "BestFriendsForever", 3, 1);
            AddSkill(tulip + "BestFriendsForever.UnstoppableForce", "Unstoppable Force", "BestFriendsForever", 3, 5);
            AddSkill(tulip + "BestFriendsForever.ExplosiveClap", "Explosive Clap", "BestFriendsForever", 4, 1);
            AddSkill(tulip + "BestFriendsForever.MadeOfSternerStuff", "Made of Sterner Stuff", "BestFriendsForever", 4, 5);
            AddSkill(tulip + "BestFriendsForever.20PercentCooler", "20% Cooler", "BestFriendsForever", 5, 5);
            AddSkill(tulip + "BestFriendsForever.SharingIsCaring", "Sharing is Caring", "BestFriendsForever", 6, 1);
            AddSkill(tulip + "LittleBigTrouble.MorePep", "More Pep", "LittleBigTrouble", 1, 5);
            AddSkill(tulip + "LittleBigTrouble.Myelin", "Myelin", "LittleBigTrouble", 1, 5);
            AddSkill(tulip + "LittleBigTrouble.ShockStorm", "Shock Storm", "LittleBigTrouble", 2, 5);
            AddSkill(tulip + "LittleBigTrouble.TheStare", "The Stare", "LittleBigTrouble", 2, 1);
            AddSkill(tulip + "LittleBigTrouble.StrengthOfFiveGorillas", "Strength of Five Gorillas", "LittleBigTrouble", 2, 5);
            AddSkill(tulip + "LittleBigTrouble.ElectricalBurn", "Electrical Burn", "LittleBigTrouble", 3, 5);
            AddSkill(tulip + "LittleBigTrouble.ShockAndAAAGGGHHH", "Shock and \"AAAGGGGHHH!\"", "LittleBigTrouble", 3, 1);
            AddSkill(tulip + "LittleBigTrouble.EvilEnchantress", "Evil Enchantress", "LittleBigTrouble", 3, 5);
            AddSkill(tulip + "LittleBigTrouble.OneTwoBoom", "One Two Boom", "LittleBigTrouble", 4, 1);
            AddSkill(tulip + "LittleBigTrouble.WiresDontTalk", "Wires Don't Talk", "LittleBigTrouble", 4, 5);
            AddSkill(tulip + "LittleBigTrouble.InterspersedOutburst", "Interspersed Outburst", "LittleBigTrouble", 5, 5);
            AddSkill(tulip + "LittleBigTrouble.MakeItSparkle", "Make it Sparkle", "LittleBigTrouble", 6, 1);
            AddSkill(tulip + "EmbraceChaos.SmallerLighterFaster", "Smaller, Lighter, Faster", "EmbraceChaos", 1, 4);
            AddSkill(tulip + "EmbraceChaos.Anarchy", "Anarchy", "EmbraceChaos", 1, 1);
            AddSkill(tulip + "EmbraceChaos.PreshrunkCyberpunk", "Preshrunk Cyberpunk", "EmbraceChaos", 2, 5);
            AddSkill(tulip + "EmbraceChaos.RobotRampage", "Robot Rampage", "EmbraceChaos", 2, 1);
            AddSkill(tulip + "EmbraceChaos.BloodSoakedShields", "Blood Soaked Shields", "EmbraceChaos", 2, 5);
            AddSkill(tulip + "EmbraceChaos.AnnoyedAndroid", "Annoyed Android", "EmbraceChaos", 3, 5);
            AddSkill(tulip + "EmbraceChaos.Discord", "Discord", "EmbraceChaos", 3, 1);
            AddSkill(tulip + "EmbraceChaos.TypecastIconoclast", "Typecast Iconoclast", "EmbraceChaos", 3, 5);
            AddSkill(tulip + "EmbraceChaos.RationalAnarchist", "Rational Anarchist", "EmbraceChaos", 4, 1);
            AddSkill(tulip + "EmbraceChaos.DeathFromAbove", "Death From Above", "EmbraceChaos", 4, 5);
            AddSkill(tulip + "EmbraceChaos.TheNthDegree", "The Nth Degree", "EmbraceChaos", 5, 5);
            AddSkill(tulip + "EmbraceChaos.WithClaws", "With Claws", "EmbraceChaos", 6, 1);

            // Krieg, Psycho. Krieg is the tree-naming exception: his skill
            // codes read GD_Lilac_Skills_<Tree>.Skills.<Skill>, so the middle
            // segment is literally "Skills" and the tree is the package.
            const string bloodlust = "GD_Lilac_Skills_Bloodlust.Skills.";
            AddSkill(bloodlust + "BloodyTwitch", "Blood Twitch", "Bloodlust", 1, 5);
            AddSkill(bloodlust + "BloodfilledGuns", "Blood-Filled Guns", "Bloodlust", 1, 5);
            AddSkill(bloodlust + "BloodOverdrive", "Blood Overdrive", "Bloodlust", 2, 5);
            AddSkill(bloodlust + "BloodEuphoria", "Bloody Revival", "Bloodlust", 2, 5);
            AddSkill(bloodlust + "TasteOfBlood", "Taste of Blood", "Bloodlust", 2, 5);
            AddSkill(bloodlust + "BloodBath", "Blood Bath", "Bloodlust", 3, 5);
            AddSkill(bloodlust + "BuzzAxeBombadier", "Buzz Axe Bombardier", "Bloodlust", 3, 1);
            AddSkill(bloodlust + "FuelTheBlood", "Fuel the Blood", "Bloodlust", 3, 5);
            AddSkill(bloodlust + "BoilingBlood", "Boiling Blood", "Bloodlust", 4, 5);
            AddSkill(bloodlust + "BloodTrance", "Blood Trance", "Bloodlust", 4, 5);
            AddSkill(bloodlust + "NervousBlood", "Nervous Blood", "Bloodlust", 5, 5);
            AddSkill(bloodlust + "Bloodsplosion", "Bloodsplosion", "Bloodlust", 6, 1);
            const string mania = "GD_Lilac_Skills_Mania.Skills.";
            AddSkill(mania + "EmptyRage", "Empty the Rage", "Mania", 1, 5);
            AddSkill(mania + "PullThePin", "Pull the Pin", "Mania", 1, 1);
            AddSkill(mania + "FeedTheMeat", "Feed the Meat", "Mania", 1, 5);
            AddSkill(mania + "FuelTheRampage", "Fuel the Rampage", "Mania", 2, 5);
            AddSkill(mania + "EmbraceThePain", "Embrace the Pain", "Mania", 2, 5);
            AddSkill(mania + "ThrillOfTheKill", "Thrill of the Kill", "Mania", 3, 5);
            AddSkill(mania + "LightTheFuse", "Light the Fuse", "Mania", 3, 1);
            AddSkill(mania + "StripTheFlesh", "Strip the Flesh", "Mania", 3, 5);
            AddSkill(mania + "RedeemTheSoul", "Redeem the Soul", "Mania", 4, 1);
            AddSkill(mania + "SaltTheWound", "Salt the Wound", "Mania", 4, 5);
            AddSkill(mania + "SilenceTheVoices", "Silence the Voices", "Mania", 5, 5);
            AddSkill(mania + "ReleaseTheBeast", "Release the Beast", "Mania", 6, 1);
            const string hellborn = "GD_Lilac_Skills_Hellborn.Skills.";
            AddSkill(hellborn + "BurnBabyBurn", "Burn, Baby, Burn", "Hellborn", 1, 5);
            AddSkill(hellborn + "FuelTheFire", "Fuel the Fire", "Hellborn", 1, 5);
            AddSkill(hellborn + "PainIsPower", "Pain is Power", "Hellborn", 2, 5);
            AddSkill(hellborn + "NumbedNerves", "Numbed Nerves", "Hellborn", 2, 5);
            AddSkill(hellborn + "ElementalElation", "Elemental Elation", "Hellborn", 3, 5);
            AddSkill(hellborn + "DelusionalDamage", "Delusional Damage", "Hellborn", 3, 1);
            AddSkill(hellborn + "FireFiend", "Fire Fiend", "Hellborn", 3, 5);
            AddSkill(hellborn + "HellfireHalitosis", "Hellfire Halitosis", "Hellborn", 4, 1);
            AddSkill(hellborn + "FlameFlare", "Flame Flare", "Hellborn", 4, 5);
            AddSkill(hellborn + "ElementalEmpathy", "Elemental Empathy", "Hellborn", 5, 5);
            AddSkill(hellborn + "RavingRetribution", "Raving Retribution", "Hellborn", 6, 1);

            // ---- The Pre-Sequel (added 2026-12-02) ----
            // Skill table verified three ways: Borderlands wiki
            // (names/tiers/max grades), Koby's BL2-Style Skill
            // Trees mod data (internal SkillDefinition paths,
            // all 18 trees), and a real level-70 Aurelia save
            // (her 38 codes match SkillData exactly). Gibbed's
            // Oz dumps carry no player skill trees, so this
            // table is ours. Path families: GD_<Class>_Skills
            // .<Tree>.<Skill> for the base four + Claptrap;
            // Quince_Doppel_<Tree>.Skills.<Skill> (Timothy) and
            // Crocus_Baroness_<Tree>.Skills.<Skill> (Aurelia)
            // are package-per-tree like Krieg — DeriveTreeCode
            // already handles the "Skills" middle segment.

            TreeDisplayNames.Add("Phalanx", "Phalanx");
            TreeDisplayNames.Add("Xiphos", "Xiphos");
            TreeDisplayNames.Add("CeraunicStorm", "Ceraunic Storm");
            TreeDisplayNames.Add("CyberCommando", "Cyber Commando");
            TreeDisplayNames.Add("Dreadnought", "Dreadnought");
            TreeDisplayNames.Add("HunterKiller", "Hunter-Killer");
            TreeDisplayNames.Add("Order", "Law & Order");
            TreeDisplayNames.Add("FanTheHammer", "Fan the Hammer");
            TreeDisplayNames.Add("Riflewoman", "The Riflewoman");
            TreeDisplayNames.Add("Boomtrap", "Boomtrap");
            TreeDisplayNames.Add("ILoveYouGuys", "I Love You Guys!");
            TreeDisplayNames.Add("Fragmented", "Fragmented Fragtrap");
            TreeDisplayNames.Add("Hero", "The Hero of This Story");
            TreeDisplayNames.Add("GreaterGood", "Greater Good");
            TreeDisplayNames.Add("FreeEnterprise", "Free Enterprise");
            TreeDisplayNames.Add("Huntress", "The Huntress");
            TreeDisplayNames.Add("ColdMoney", "Cold Money");
            TreeDisplayNames.Add("Servant", "Contractual Aristocracy");

            ClassTable.Add("GD_Gladiator.Character.CharClass_Gladiator", new ClassInfo()
            {
                Name = "Athena",
                Class = "Gladiator",
                ActionSkillCode = "GD_Gladiator_Skills.ActionSkill.Skill_Gladiator",
                TreeOrder = new[] { "Phalanx", "Xiphos", "CeraunicStorm" },
            });
            ClassTable.Add("GD_Enforcer.Character.CharClass_Enforcer", new ClassInfo()
            {
                Name = "Wilhelm",
                Class = "Enforcer",
                ActionSkillCode = "GD_Enforcer_Skills.ActionSkill.Skill_AirPower",
                TreeOrder = new[] { "CyberCommando", "Dreadnought", "HunterKiller" },
            });
            ClassTable.Add("GD_Lawbringer.Character.CharClass_Lawbringer", new ClassInfo()
            {
                Name = "Nisha",
                Class = "Lawbringer",
                ActionSkillCode = "GD_Lawbringer_Skills.ActionSkill.Skill_Showdown",
                TreeOrder = new[] { "Order", "FanTheHammer", "Riflewoman" },
            });
            ClassTable.Add("GD_Prototype.Character.CharClass_Prototype", new ClassInfo()
            {
                Name = "Claptrap",
                Class = "Fragtrap",
                ActionSkillCode = "GD_Prototype_Skills_GBX.ActionSkill.Skill_VaultHunterEXE",
                TreeOrder = new[] { "Boomtrap", "ILoveYouGuys", "Fragmented" },
            });
            ClassTable.Add("Quince_Doppel.Character.charclass_doppelganger", new ClassInfo()
            {
                Name = "Timothy",
                Class = "Doppelganger",
                ActionSkillCode = "Quince_Doppel_Skills.ActionSkill.Skill_SummonDigiJack",
                TreeOrder = new[] { "Hero", "GreaterGood", "FreeEnterprise" },
            });
            ClassTable.Add("Crocus_Baroness.Character.CharClass_Baroness", new ClassInfo()
            {
                Name = "Aurelia",
                Class = "Baroness",
                ActionSkillCode = "Crocus_Baroness_ActionSkill.ActionSkill.Skill_ColdAsIce",
                TreeOrder = new[] { "Huntress", "ColdMoney", "Servant" },
            });

            AddActionSkill("GD_Gladiator_Skills.ActionSkill.Skill_Gladiator", "Kinetic Aspis");
            AddActionSkill("GD_Enforcer_Skills.ActionSkill.Skill_AirPower", "Wolf and Saint");
            AddActionSkill("GD_Lawbringer_Skills.ActionSkill.Skill_Showdown", "Showdown");
            AddActionSkill("GD_Prototype_Skills_GBX.ActionSkill.Skill_VaultHunterEXE", "VaultHunter.EXE");
            AddActionSkill("Crocus_Baroness_ActionSkill.ActionSkill.Skill_ColdAsIce", "Cold as Ice");
            AddActionSkill("Quince_Doppel_Skills.ActionSkill.Skill_SummonDigiJack", "Expendable Assets");
            // Timothy alternate action-skill definition; accepted
            // until a Timothy save confirms which code SkillData stores.
            AddActionSkill("Quince_Doppel_Streaming.ActionSkill.Skill_Doppelganging", "Expendable Assets");

            // Athena, Gladiator.
            AddSkill("GD_Gladiator_Skills.Phalanx.Ephodos", "Ephodos", "Phalanx", 1, 5);
            AddSkill("GD_Gladiator_Skills.Phalanx.Invictus", "Invictus", "Phalanx", 1, 5);
            AddSkill("GD_Gladiator_Skills.Phalanx.HoldTheLine", "Hold the Line", "Phalanx", 2, 5);
            AddSkill("GD_Gladiator_Skills.Phalanx.Vanguard", "Vanguard", "Phalanx", 2, 5);
            AddSkill("GD_Gladiator_Skills.Phalanx.PrismaticAegis", "Prismatic Aegis", "Phalanx", 3, 1);
            AddSkill("GD_Gladiator_Skills.Phalanx.Clear", "Clear!", "Phalanx", 4, 1);
            AddSkill("GD_Gladiator_Skills.Phalanx.Stalwart", "Stalwart", "Phalanx", 4, 5);
            AddSkill("GD_Gladiator_Skills.Phalanx.UnitedFront", "United Front", "Phalanx", 4, 5);
            AddSkill("GD_Gladiator_Skills.Phalanx.PrepareForGlory", "Prepare for Glory", "Phalanx", 5, 5);
            AddSkill("GD_Gladiator_Skills.Phalanx.ReturningFire", "Return Fire", "Phalanx", 5, 5);
            AddSkill("GD_Gladiator_Skills.Phalanx.User", "Wrath of the Goddess", "Phalanx", 6, 1);
            AddSkill("GD_Gladiator_Skills.Xiphos.ClarityOfPurpose", "Clarity of Purpose", "Xiphos", 1, 5);
            AddSkill("GD_Gladiator_Skills.Xiphos.Gun-kata", "Gun Kata", "Xiphos", 1, 5);
            AddSkill("GD_Gladiator_Skills.Xiphos.FinalVictory", "Omega-Senshu", "Xiphos", 2, 5);
            AddSkill("GD_Gladiator_Skills.Xiphos.Mercurial", "Mercurial", "Xiphos", 2, 5);
            AddSkill("GD_Gladiator_Skills.Xiphos.Rend", "Rend", "Xiphos", 3, 1);
            AddSkill("GD_Gladiator_Skills.Xiphos.Bloodlust", "Bloodlust", "Xiphos", 4, 5);
            AddSkill("GD_Gladiator_Skills.Xiphos.Epicenter", "Epicenter", "Xiphos", 4, 1);
            AddSkill("GD_Gladiator_Skills.Xiphos.Tear", "Tear", "Xiphos", 4, 5);
            AddSkill("GD_Gladiator_Skills.Xiphos.FuryOfTheArena", "Fury of the Arena", "Xiphos", 5, 5);
            AddSkill("GD_Gladiator_Skills.Xiphos.YouveGotRedonYou", "You've Got Red on You", "Xiphos", 5, 5);
            AddSkill("GD_Gladiator_Skills.Xiphos.BladeSurge", "Blood Rush", "Xiphos", 6, 1);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.Maelstrom", "Maelstrom", "CeraunicStorm", 1, 1);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.StormWeaving", "Storm Weaving", "CeraunicStorm", 1, 4);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.Conduit_V2", "Conduit", "CeraunicStorm", 2, 5);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.GatheringTempest", "Gathering Tempest", "CeraunicStorm", 2, 5);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.Smite_V2", "Smite", "CeraunicStorm", 3, 1);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.Unrelenting", "Unrelenting", "CeraunicStorm", 3, 5);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.ElementalBarrage", "Elemental Barrage", "CeraunicStorm", 4, 5);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.Superconductor", "Superconductor", "CeraunicStorm", 4, 5);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.ZeusRage", "Zeus' Rage", "CeraunicStorm", 4, 1);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.FlashFreeze", "Flash Freeze", "CeraunicStorm", 5, 5);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.Overload", "Overload", "CeraunicStorm", 5, 5);
            AddSkill("GD_Gladiator_Skills.CeraunicStorm.HadesShackles", "Hades' Shackles", "CeraunicStorm", 6, 1);
            // Aurelia, Baroness.
            AddSkill("Crocus_Baroness_Huntress.Skills.Markswoman", "Markswoman", "Huntress", 1, 5);
            AddSkill("Crocus_Baroness_Huntress.Skills.OnlyTheBest", "Only the Best", "Huntress", 1, 5);
            AddSkill("Crocus_Baroness_Huntress.Skills.CullingTheHerd", "Culling the Herd", "Huntress", 2, 5);
            AddSkill("Crocus_Baroness_Huntress.Skills.LongRangeKiller", "Long-Range Killer", "Huntress", 2, 1);
            AddSkill("Crocus_Baroness_Huntress.Skills.WarningShot", "Warning Shot", "Huntress", 2, 5);
            AddSkill("Crocus_Baroness_Huntress.Skills.SilverLining", "Silver Lining", "Huntress", 3, 1);
            AddSkill("Crocus_Baroness_Huntress.Skills.INeverMiss", "I Never Miss", "Huntress", 4, 5);
            AddSkill("Crocus_Baroness_Huntress.Skills.MagicBullet", "Magic Bullet", "Huntress", 4, 1);
            AddSkill("Crocus_Baroness_Huntress.Skills.WaitForIt", "Wait for It...", "Huntress", 4, 5);
            AddSkill("Crocus_Baroness_Huntress.Skills.LargeCalibur", "Large Caliber", "Huntress", 5, 5);
            AddSkill("Crocus_Baroness_Huntress.Skills.PrudentPrudence", "Prudent Prudence", "Huntress", 5, 5);
            AddSkill("Crocus_Baroness_Huntress.Skills.CustomLoads", "Custom Loads", "Huntress", 6, 1);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.Avalanche", "Avalanche", "ColdMoney", 1, 5);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.BitterRiposte", "Bitter Riposte", "ColdMoney", 1, 5);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.FrigidTouch", "Frigid Touch", "ColdMoney", 2, 5);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.ShortSummer", "Short Summer", "ColdMoney", 2, 5);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.WintersFury", "Winter's Fury", "ColdMoney", 2, 1);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.FragmentRain", "Fragment Rain", "ColdMoney", 3, 1);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.ColdAdvance", "Cold Advance", "ColdMoney", 4, 5);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.Frostbite", "Frostbite", "ColdMoney", 4, 5);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.PolarVortex", "Polar Vortex", "ColdMoney", 4, 1);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.Whiteout", "Whiteout", "ColdMoney", 5, 5);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.WintersVeil", "Winter's Veil", "ColdMoney", 5, 5);
            AddSkill("Crocus_Baroness_ColdMoney.Skills.Wintertide", "Wintertide", "ColdMoney", 6, 1);
            AddSkill("Crocus_Baroness_Servant.Skills.ContractualObligations", "Contractual Obligations", "Servant", 1, 1);
            AddSkill("Crocus_Baroness_Servant.Skills.Duchess", "Duchess", "Servant", 1, 2);
            AddSkill("Crocus_Baroness_Servant.Skills.Valet", "Valet", "Servant", 1, 2);
            AddSkill("Crocus_Baroness_Servant.Skills.ProtectYourAssets", "Protect Your Assets", "Servant", 2, 5);
            AddSkill("Crocus_Baroness_Servant.Skills.QualityNotQuantity", "Quality Not Quantity", "Servant", 2, 5);
            AddSkill("Crocus_Baroness_Servant.Skills.YouFirst", "You First", "Servant", 2, 1);
            AddSkill("Crocus_Baroness_Servant.Skills.ExcellentShotMadam", "Excellent Shot, Madam", "Servant", 3, 1);
            AddSkill("Crocus_Baroness_Servant.Skills.AllGloryToTheMaster", "All Glory to the Master", "Servant", 4, 1);
            AddSkill("Crocus_Baroness_Servant.Skills.KeepYourChinUp", "Keep Your Chin Up", "Servant", 4, 5);
            AddSkill("Crocus_Baroness_Servant.Skills.NextToCleanliness", "Next to Cleanliness", "Servant", 4, 5);
            AddSkill("Crocus_Baroness_Servant.Skills.Podsnappery", "Podsnappery", "Servant", 5, 5);
            AddSkill("Crocus_Baroness_Servant.Skills.SaveTheQueen", "Save the Queen", "Servant", 5, 5);
            AddSkill("Crocus_Baroness_Servant.Skills.ABackhandToRemember", "A Backhand to Remember", "Servant", 6, 1);
            // Claptrap, Fragtrap.
            AddSkill("GD_Prototype_Skills.Boomtrap.DropTheHammer", "Drop the Hammer", "Boomtrap", 1, 5);
            AddSkill("GD_Prototype_Skills.Boomtrap.KillBot", "Killbot", "Boomtrap", 1, 5);
            AddSkill("GD_Prototype_Skills.Boomtrap.CoincidentalCombustion", "Coincidental Combustion", "Boomtrap", 2, 5);
            AddSkill("GD_Prototype_Skills.Boomtrap.Repulsive", "Repulsive", "Boomtrap", 2, 5);
            AddSkill("GD_Prototype_Skills.Boomtrap.SecondWindByTediore", "Second Wind (by Tediore)", "Boomtrap", 3, 1);
            AddSkill("GD_Prototype_Skills.Boomtrap.IAmRubberYouAreGlue", "I Am Rubber, You Are Glue", "Boomtrap", 4, 1);
            AddSkill("GD_Prototype_Skills.Boomtrap.LoadNSplode", "Load 'n' Splode", "Boomtrap", 4, 5);
            AddSkill("GD_Prototype_Skills.Boomtrap.StartWithABang", "Start With a Bang", "Boomtrap", 4, 5);
            AddSkill("GD_Prototype_Skills.Boomtrap.HyperionPunch", "Hyperion Punch", "Boomtrap", 5, 5);
            AddSkill("GD_Prototype_Skills.Boomtrap.OneLastThing", "One Last Thing", "Boomtrap", 5, 5);
            AddSkill("GD_Prototype_Skills.Boomtrap.LivinNearTheEdge", "Livin' Near the Edge", "Boomtrap", 6, 1);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.BestBuds4Life", "Best Buds 4 Life", "ILoveYouGuys", 1, 5);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.ManiacalLaughter", "Maniacal Laughter", "ILoveYouGuys", 1, 5);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.AllTheThingsAreAwesome", "All the Things are Awesome!", "ILoveYouGuys", 2, 5);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.KickHimWhileHesDown", "Kick Him While He's Down", "ILoveYouGuys", 2, 1);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.ThroughThickAndThin", "Through Thick and Thin", "ILoveYouGuys", 2, 5);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.YoureGOINGTOLOVEME", "You're... GOING TO LOVE ME!!", "ILoveYouGuys", 3, 1);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.ItsATrapCard", "It's a Trap... Card", "ILoveYouGuys", 4, 1);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.PainSimulatorIsPainful", "Pain Simulator is Painful", "ILoveYouGuys", 4, 5);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.WaxOffWaxOn", "Wax Off, Wax On", "ILoveYouGuys", 4, 5);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.KickHimWhileHesUp", "Kick Him While He's Up", "ILoveYouGuys", 5, 5);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.OrganizedGunsAreHappyGuns", "Organized Guns are Happy Guns", "ILoveYouGuys", 5, 5);
            AddSkill("GD_Prototype_Skills.ILoveYouGuys.HighFivesGuys", "HIGH FIVES GUYS", "ILoveYouGuys", 6, 1);
            AddSkill("GD_Prototype_Skills.Fragmented.AllTheGuns", "All the Guns", "Fragmented", 1, 1);
            AddSkill("GD_Prototype_Skills.Fragmented.FuzzyLogic", "Fuzzy Logic", "Fragmented", 1, 3);
            AddSkill("GD_Prototype_Skills.Fragmented.SafetyFirst", "Safety First", "Fragmented", 1, 1);
            AddSkill("GD_Prototype_Skills.Fragmented.BlueShell", "Blue Shell", "Fragmented", 2, 5);
            AddSkill("GD_Prototype_Skills.Fragmented.RopeADerp", "Rope-a-Derp", "Fragmented", 2, 1);
            AddSkill("GD_Prototype_Skills.Fragmented.SurprisedStabalize", "Surprised? Stabilize!", "Fragmented", 2, 5);
            AddSkill("GD_Prototype_Skills.Fragmented.Tripleclocked", "Tripleclocked", "Fragmented", 3, 1);
            AddSkill("GD_Prototype_Skills.Fragmented.DeathMachine", "Death Machine", "Fragmented", 4, 5);
            AddSkill("GD_Prototype_Skills.Fragmented.ElementOfSurprise", "Element of Surprise", "Fragmented", 4, 1);
            AddSkill("GD_Prototype_Skills.Fragmented.GrenadeVent", "Grenade Vent", "Fragmented", 4, 5);
            AddSkill("GD_Prototype_Skills.Fragmented.CryogenicExhaustManifold", "Cryogenic Exhaust Manifold", "Fragmented", 5, 5);
            AddSkill("GD_Prototype_Skills.Fragmented.FloatLikeABee", "Float like a Bee", "Fragmented", 5, 5);
            AddSkill("GD_Prototype_Skills.Fragmented.RainbowCoolant", "Rainbow Coolant", "Fragmented", 6, 1);
            // Nisha, Lawbringer.
            AddSkill("GD_Lawbringer_Skills.Order.LAW", "Law", "Order", 1, 4);
            AddSkill("GD_Lawbringer_Skills.Order.Order", "Order", "Order", 1, 1);
            AddSkill("GD_Lawbringer_Skills.Order.RoughRider", "Rough Rider", "Order", 2, 1);
            AddSkill("GD_Lawbringer_Skills.Order.TheThirdDegree", "The Third Degree", "Order", 2, 5);
            AddSkill("GD_Lawbringer_Skills.Order.Wanted", "Wanted", "Order", 2, 5);
            AddSkill("GD_Lawbringer_Skills.Order.Discipline", "Discipline", "Order", 3, 1);
            AddSkill("GD_Lawbringer_Skills.Order.BloodOfTheGuilty", "Blood of the Guilty", "Order", 4, 1);
            AddSkill("GD_Lawbringer_Skills.Order.DueProcess", "Due Process", "Order", 4, 5);
            AddSkill("GD_Lawbringer_Skills.Order.Jurisdiction", "Jurisdiction", "Order", 4, 5);
            AddSkill("GD_Lawbringer_Skills.Order.NoPainNoGain", "No Pain, No Gain", "Order", 5, 5);
            AddSkill("GD_Lawbringer_Skills.Order.RarinToGo", "Rarin' to Go", "Order", 5, 5);
            AddSkill("GD_Lawbringer_Skills.Order.ThunderCrackdown", "Thunder Crackdown", "Order", 6, 1);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.Ruthless", "Ruthless", "FanTheHammer", 1, 5);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.SaddleUp", "Saddle Up", "FanTheHammer", 1, 5);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.BottledCourage", "Bottled Courage", "FanTheHammer", 2, 5);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.MagnificentSix", "Magnificent Six", "FanTheHammer", 2, 5);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.ShortFused", "Short Fused", "FanTheHammer", 3, 1);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.FasterNYou", "Faster 'n You", "FanTheHammer", 4, 5);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.Gunslinger", "Gunslinger", "FanTheHammer", 4, 5);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.Pickpocket", "Pickpocket", "FanTheHammer", 4, 1);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.HellsCominWithMe", "Hell's Comin' With Me!", "FanTheHammer", 5, 5);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.HighNoon", "High Noon", "FanTheHammer", 5, 5);
            AddSkill("GD_Lawbringer_Skills.FanTheHammer.OneForEachOfYa", "One for Each of Ya", "FanTheHammer", 6, 1);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.BonaFideGrit", "Bona Fide Grit", "Riflewoman", 1, 5);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.SnapShot", "Snap Shot", "Riflewoman", 1, 5);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.QuickShot", "Quick Shot", "Riflewoman", 2, 5);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.Unchained", "Unchained", "Riflewoman", 2, 5);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.FistfulOfBullets", "Fistful of Bullets", "Riflewoman", 3, 1);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.CrackShot", "Crack Shot", "Riflewoman", 4, 5);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.HotLead", "Hot Lead", "Riflewoman", 4, 5);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.Impatience", "Impatience", "Riflewoman", 4, 1);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.Tombstone", "Tombstone", "Riflewoman", 5, 5);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.TrickShot", "Trick Shot", "Riflewoman", 5, 5);
            AddSkill("GD_Lawbringer_Skills.Riflewoman.TheUnforgiven", "The Unforgiven", "Riflewoman", 6, 1);
            // Timothy, Doppelganger.
            AddSkill("Quince_Doppel_Hero.Skills.BestFootForward", "Best Foot Forward", "Hero", 1, 5);
            AddSkill("Quince_Doppel_Hero.Skills.Bolster", "Bolster", "Hero", 1, 5);
            AddSkill("Quince_Doppel_Hero.Skills.JustCompensation", "Just Compensation", "Hero", 2, 5);
            AddSkill("Quince_Doppel_Hero.Skills.TakeTheirFreedom", "Take Their Freedom", "Hero", 2, 5);
            AddSkill("Quince_Doppel_Hero.Skills.YouHaveMyShield", "You Have My Shield", "Hero", 2, 1);
            AddSkill("Quince_Doppel_Hero.Skills.Inspire", "Inspire", "Hero", 3, 1);
            AddSkill("Quince_Doppel_Hero.Skills.JacksCache", "Jack's Cache", "Hero", 3, 1);
            AddSkill("Quince_Doppel_Hero.Skills.HeroPose", "Hero Pose", "Hero", 4, 5);
            AddSkill("Quince_Doppel_Hero.Skills.LeanOnMe", "Lean on Me", "Hero", 4, 5);
            AddSkill("Quince_Doppel_Hero.Skills.OnMyMark", "On My Mark", "Hero", 4, 1);
            AddSkill("Quince_Doppel_Hero.Skills.Persistence", "Persistence", "Hero", 5, 5);
            AddSkill("Quince_Doppel_Hero.Skills.Resolute", "Resolute", "Hero", 5, 5);
            AddSkill("Quince_Doppel_Hero.Skills.PromotetheRanks", "Promote the Ranks", "Hero", 6, 1);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Collaborate", "Collaborate", "GreaterGood", 1, 5);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Integrity", "Integrity", "GreaterGood", 1, 5);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Diversify", "Diversify", "GreaterGood", 2, 1);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Synergy", "Synergy", "GreaterGood", 2, 5);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Teamwork", "Teamwork", "GreaterGood", 2, 5);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Commitment", "Commitment", "GreaterGood", 3, 1);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Accountability", "Accountability", "GreaterGood", 4, 1);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Optimism", "Optimism", "GreaterGood", 4, 5);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Winning", "Winning", "GreaterGood", 4, 5);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Believe", "Believe", "GreaterGood", 5, 5);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Delegation", "Delegation", "GreaterGood", 5, 5);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Potential", "Potential", "GreaterGood", 5, 1);
            AddSkill("Quince_Doppel_GreaterGood.Skills.Leadership", "Leadership", "GreaterGood", 6, 1);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.HighFrequencyTrading", "High Frequency Trading", "FreeEnterprise", 1, 5);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.Incentives", "Incentives", "FreeEnterprise", 1, 5);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.CompoundInterest", "Compound Interest", "FreeEnterprise", 2, 5);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.MarginalBenefit", "Marginal Benefits", "FreeEnterprise", 2, 5);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.MoneyIsPower", "Money Is Power", "FreeEnterprise", 3, 1);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.CompanyMan", "Company Man", "FreeEnterprise", 4, 5);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.Merger", "Merger", "FreeEnterprise", 4, 1);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.TaxationofTradeRoutes", "Taxation of Trade Routes", "FreeEnterprise", 4, 5);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.AbsoluteAdvantage", "Absolute Advantage", "FreeEnterprise", 5, 5);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.LaserSurplus", "Laser Surplus", "FreeEnterprise", 5, 1);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.SupplyAndDemand", "Supply and Demand", "FreeEnterprise", 5, 5);
            AddSkill("Quince_Doppel_FreeEnterprise.Skills.SponsoredBy", "Sponsored By...", "FreeEnterprise", 6, 1);
            // Wilhelm, Enforcer.
            AddSkill("GD_Enforcer_Skills.CyberCommando.LezerFighter", "Laser Focus", "CyberCommando", 1, 5);
            AddSkill("GD_Enforcer_Skills.CyberCommando.ManandMachine", "Man and Machine", "CyberCommando", 1, 5);
            AddSkill("GD_Enforcer_Skills.CyberCommando.FirsttoFight", "First to Fight", "CyberCommando", 2, 5);
            AddSkill("GD_Enforcer_Skills.CyberCommando.HyZ33TargetingScope", "Targeting Scope", "CyberCommando", 2, 5);
            AddSkill("GD_Enforcer_Skills.CyberCommando.PowerFist", "Power Fist", "CyberCommando", 3, 1);
            AddSkill("GD_Enforcer_Skills.CyberCommando.DivertPower", "Divert Power", "CyberCommando", 4, 5);
            AddSkill("GD_Enforcer_Skills.CyberCommando.EmergencyResponse", "Emergency Response", "CyberCommando", 4, 5);
            AddSkill("GD_Enforcer_Skills.CyberCommando.ShockAbsorbers", "Shock Absorbers", "CyberCommando", 4, 1);
            AddSkill("GD_Enforcer_Skills.CyberCommando.DeathFromAbove", "Meteor Slam", "CyberCommando", 5, 5);
            AddSkill("GD_Enforcer_Skills.CyberCommando.WelcomeToTheGunShow", "Welcome to the Gun Show", "CyberCommando", 5, 5);
            AddSkill("GD_Enforcer_Skills.CyberCommando.VengeanceCannon", "Vengeance Cannon", "CyberCommando", 6, 1);
            AddSkill("GD_Enforcer_Skills.Dreadnought.AuxillaryTanks", "Auxiliary Tanks", "Dreadnought", 1, 5);
            AddSkill("GD_Enforcer_Skills.Dreadnought.Fortify", "Fortify", "Dreadnought", 1, 5);
            AddSkill("GD_Enforcer_Skills.Dreadnought.Energize", "Energize", "Dreadnought", 2, 5);
            AddSkill("GD_Enforcer_Skills.Dreadnought.Heatsinks", "Heatsinks", "Dreadnought", 2, 5);
            AddSkill("GD_Enforcer_Skills.Dreadnought.TerminationProtocols", "Termination Protocols", "Dreadnought", 3, 1);
            AddSkill("GD_Enforcer_Skills.Dreadnought.HazmatContainmentSystems", "Hazmat Containment System", "Dreadnought", 4, 5);
            AddSkill("GD_Enforcer_Skills.Dreadnought.RapidReinforcement", "Rapid Reinforcement", "Dreadnought", 4, 5);
            AddSkill("GD_Enforcer_Skills.Dreadnought.ZeroHour", "Zero Hour", "Dreadnought", 4, 1);
            AddSkill("GD_Enforcer_Skills.Dreadnought.HardToKill", "Hard to Kill", "Dreadnought", 5, 5);
            AddSkill("GD_Enforcer_Skills.Dreadnought.KineticArmor", "Kinetic Armor", "Dreadnought", 5, 5);
            AddSkill("GD_Enforcer_Skills.Dreadnought.Overcharge", "Overcharge", "Dreadnought", 6, 1);
            AddSkill("GD_Enforcer_Skills.HunterKiller.Afterburner", "Afterburner", "HunterKiller", 1, 5);
            AddSkill("GD_Enforcer_Skills.HunterKiller.FireSupport", "Fire Support", "HunterKiller", 1, 5);
            AddSkill("GD_Enforcer_Skills.HunterKiller.Suppression", "Suppression", "HunterKiller", 2, 5);
            AddSkill("GD_Enforcer_Skills.HunterKiller.VenomBolts", "Venom Bolts", "HunterKiller", 2, 5);
            AddSkill("GD_Enforcer_Skills.HunterKiller.LaserGuided", "Laser Guided", "HunterKiller", 3, 1);
            AddSkill("GD_Enforcer_Skills.HunterKiller.KillSwitch", "Kill Switch", "HunterKiller", 4, 1);
            AddSkill("GD_Enforcer_Skills.HunterKiller.RollingThunder", "Rolling Thunder", "HunterKiller", 4, 5);
            AddSkill("GD_Enforcer_Skills.HunterKiller.Scramble", "Scramble", "HunterKiller", 4, 5);
            AddSkill("GD_Enforcer_Skills.HunterKiller.ColdWar", "Cold War", "HunterKiller", 5, 5);
            AddSkill("GD_Enforcer_Skills.HunterKiller.Escalation", "Escalation", "HunterKiller", 5, 5);
            AddSkill("GD_Enforcer_Skills.HunterKiller.OmegaStrike", "Omega Strike", "HunterKiller", 6, 1);
        }

        internal static SkillDefinition GetSkillDefinition(string code)
        {
            if (string.IsNullOrEmpty(code) == true)
            {
                return null;
            }

            SkillDefinition definition;
            if (SkillTable.TryGetValue(code, out definition) == true)
            {
                return definition;
            }

            // UE object paths are case-insensitive and saves do
            // not always spell them the way the table does
            // (e.g. TPS "Bladesurge" vs "BladeSurge"), so fall
            // back to a case-insensitive match before giving up.
            foreach (var candidate in SkillTable.Values)
            {
                if (string.Equals(candidate.Code, code, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return candidate;
                }
            }

            return null;
        }

        // Lookup by bare skill name (last path segment), for
        // callers whose paths use a different middle segment --
        // class-mod data names skills as
        // GD_Siren_Skills.SkillGradeModifiers.Ward while the
        // table keys them by tree (GD_Siren_Skills.Motion.Ward).
        internal static SkillDefinition GetSkillDefinitionByName(string skillName)
        {
            if (string.IsNullOrEmpty(skillName) == true)
            {
                return null;
            }

            // Two bare names exist in both games (DeathFromAbove:
            // Gaige's skill vs Wilhelm's Meteor Slam; Overload:
            // Axton's vs Athena's), so when several definitions
            // share the bare name, prefer the active game's.
            SkillDefinition firstMatch = null;
            var wantPreSequel = InfoManager.CurrentGame == GameKind.PreSequel;
            foreach (var definition in SkillTable.Values)
            {
                if (GetSkillName(definition.Code) == skillName)
                {
                    if (IsPreSequelSkillCode(definition.Code) == wantPreSequel)
                    {
                        return definition;
                    }

                    if (firstMatch == null)
                    {
                        firstMatch = definition;
                    }
                }
            }

            return firstMatch;
        }

        private static bool IsPreSequelSkillCode(string code)
        {
            return code.StartsWith("GD_Gladiator_", StringComparison.Ordinal) == true ||
                   code.StartsWith("GD_Enforcer_", StringComparison.Ordinal) == true ||
                   code.StartsWith("GD_Lawbringer_", StringComparison.Ordinal) == true ||
                   code.StartsWith("GD_Prototype_", StringComparison.Ordinal) == true ||
                   code.StartsWith("Quince_Doppel", StringComparison.Ordinal) == true ||
                   code.StartsWith("Crocus_Baroness", StringComparison.Ordinal) == true;
        }

        internal static ClassInfo GetClassInfo(string playerClass)
        {
            if (string.IsNullOrEmpty(playerClass) == true)
            {
                return null;
            }

            ClassInfo info;
            if (ClassTable.TryGetValue(playerClass, out info) == true)
            {
                return info;
            }

            foreach (var kv in ClassTable)
            {
                if (string.Equals(kv.Key, playerClass, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return kv.Value;
                }
            }

            return null;
        }

        internal static string GetClassDisplayName(string playerClass)
        {
            if (string.IsNullOrEmpty(playerClass) == true)
            {
                return "Unknown class";
            }

            var info = GetClassInfo(playerClass);
            if (info != null)
            {
                return $"{info.Name} ({info.Class})";
            }

            // Unknown class code: fall back to the game's own player-class
            // list, then to the raw code.
            var playerClassDefinition = InfoManager.PlayerClasses.Items
                .FirstOrDefault(p => p.Key == playerClass).Value;
            if (playerClassDefinition != null)
            {
                return $"{playerClassDefinition.Name} ({playerClassDefinition.Class})";
            }

            return playerClass;
        }

        internal static string GetTreeDisplayName(string treeCode)
        {
            if (string.IsNullOrEmpty(treeCode) == true)
            {
                return "Other";
            }

            string displayName;
            if (TreeDisplayNames.TryGetValue(treeCode, out displayName) == true)
            {
                return displayName;
            }

            return SplitSkillName(treeCode);
        }

        // The tree a skill code belongs to. Normal classes carry the tree in
        // the segment after the _Skills package:
        //   GD_Tulip_Mechromancer_Skills.BestFriendsForever.CloseEnough
        //     -> BestFriendsForever
        // Krieg is the exception: the middle segment is literally "Skills",
        // so the tree is the package:
        //   GD_Lilac_Skills_Bloodlust.Skills.BloodfilledGuns -> Bloodlust
        internal static string DeriveTreeCode(string skillCode)
        {
            if (string.IsNullOrEmpty(skillCode) == true)
            {
                return "Other";
            }

            var parts = skillCode.Split('.');
            if (parts.Length < 2)
            {
                return "Other";
            }

            var segment = parts[1];
            if (segment == "Skills")
            {
                var package = parts[0];
                const string lilacPrefix = "GD_Lilac_Skills_";
                if (package.StartsWith(lilacPrefix, StringComparison.Ordinal) == true)
                {
                    return package.Substring(lilacPrefix.Length);
                }

                var lastUnderscore = package.LastIndexOf('_');
                if (lastUnderscore >= 0 && lastUnderscore + 1 < package.Length)
                {
                    return package.Substring(lastUnderscore + 1);
                }

                return package;
            }

            return segment;
        }

        internal static string GetSkillName(string skillCode)
        {
            if (string.IsNullOrEmpty(skillCode) == true)
            {
                return string.Empty;
            }

            var parts = skillCode.Split('.');
            return parts[parts.Length - 1];
        }

        internal static bool IsActionSkillCode(string skillCode)
        {
            if (string.IsNullOrEmpty(skillCode) == true)
            {
                return false;
            }

            var definition = GetSkillDefinition(skillCode);
            if (definition != null)
            {
                return definition.IsActionSkill;
            }

            // Unknown code: the action skill lives in an Action, ActionSkill
            // or Phaselock segment (Maya's action skill segment is Phaselock).
            var parts = skillCode.Split('.');
            if (parts.Length < 2)
            {
                return false;
            }

            var segment = parts[1];
            return segment == "Action" ||
                   segment == "ActionSkill" ||
                   segment == "Phaselock";
        }

        // Best-effort readable name for a skill code the table does not know.
        // "CloseEnough" -> "Close Enough", "20PercentCooler" ->
        // "20 Percent Cooler". Known skills never go through here; they use
        // their table display name.
        internal static string SplitSkillName(string name)
        {
            if (string.IsNullOrEmpty(name) == true)
            {
                return name;
            }

            var cleaned = name.Replace('_', ' ').Trim();
            var builder = new StringBuilder();
            for (var i = 0; i < cleaned.Length; i++)
            {
                var c = cleaned[i];
                if (i > 0 && char.IsUpper(c) == true &&
                    (char.IsLower(cleaned[i - 1]) == true || char.IsDigit(cleaned[i - 1]) == true))
                {
                    builder.Append(' ');
                }
                else if (i > 0 && char.IsDigit(c) == true &&
                         char.IsLetter(cleaned[i - 1]) == true && cleaned[i - 1] != ' ')
                {
                    builder.Append(' ');
                }

                builder.Append(c);
            }

            return builder.ToString();
        }
        #endregion
    }

    // One skill in the open save. Wraps a live SkillData entry: the grade
    // shown here is written back into that entry by ExportData, and nothing
    // else about the entry is ever touched.
    internal class SkillEntryViewModel : PropertyChangedBase
    {
        private int _Grade;

        public SkillEntryViewModel(SkillData data)
        {
            this.Data = data;
            // Kept exactly as the save has it, even when it is out of range
            // (modded saves hold grade sums of 127-145, and one Gaige save
            // has its Deathtrap action skill at grade 5). Never "fixed".
            this._Grade = data.Grade;

            var definition = SkillsViewModel.GetSkillDefinition(data.Skill);
            this.IsKnown = definition != null;

            // Safe Load (2026-12-02): a skill the editor's table
            // does not know (e.g. from a modded skill tree) is
            // labeled custom in the tree, shown with its stored
            // grade, and kept exactly as stored.
            this.DisplayName = definition != null
                ? definition.DisplayName
                : SkillsViewModel.SplitSkillName(SkillsViewModel.GetSkillName(data.Skill)) + " (custom)";
            this.TreeCode = definition != null
                ? definition.Tree
                : SkillsViewModel.DeriveTreeCode(data.Skill);
            this.Tier = definition != null ? definition.Tier : 0;
            this.MaxGrade = definition != null ? definition.MaxGrade : 5;
            this.IsActionSkill = SkillsViewModel.IsActionSkillCode(data.Skill);
            this.IsCapstone = this.Tier == 6;
            this.IsInternal = IsInternalSkill(data.Skill);
        }

        public SkillData Data { get; private set; }

        public string Code
        {
            get { return this.Data.Skill; }
        }

        // Real in-game skill icon (Dec 5 2026); null for
        // modded skills the icon set does not know.
        public System.Windows.Media.ImageSource Icon
        {
            get { return SkillIcons.GetIcon(this.Code); }
        }

        public string DisplayName { get; private set; }

        public string TreeCode { get; private set; }

        public int Tier { get; private set; }

        public int MaxGrade { get; private set; }

        public bool IsKnown { get; private set; }

        public bool IsActionSkill { get; private set; }

        public bool IsCapstone { get; private set; }

        // Entries that are engine hooks rather than spendable skills:
        // Krieg's _Bloodlust, the fire/status detectors and listeners,
        // Maya's Skill_Sphere, Gaige's LightningStrike. Shown, never hidden,
        // but "add all skills" leaves them alone.
        public bool IsInternal { get; private set; }

        public int Grade
        {
            get { return this._Grade; }
            set
            {
                if (this._Grade != value)
                {
                    this._Grade = value;
                    this.NotifyOfPropertyChange(nameof(Grade));
                    this.NotifyOfPropertyChange(nameof(GradeText));
                    this.NotifyOfPropertyChange(nameof(PipsText));
                    this.NotifyOfPropertyChange(nameof(HasPoints));
                    this.NotifyOfPropertyChange(nameof(IsMaxed));
                    this.NotifyOfPropertyChange(nameof(CanAddPoint));
                    this.NotifyOfPropertyChange(nameof(CanRemovePoint));
                }
            }
        }

        public string GradeText
        {
            get { return $"{this.Grade}/{this.MaxGrade}"; }
        }

        // Rank pips for the tile (2026-12-04 redesign): filled
        // dots for spent ranks, hollow for the rest, like the
        // game's skill icons. Over-max modded grades show every
        // pip filled plus the real number in GradeText.
        public string PipsText
        {
            get
            {
                if (this.MaxGrade <= 0 || this.MaxGrade > 10)
                {
                    return "";
                }

                var filled = Math.Min(this.Grade, this.MaxGrade);
                var pips = "";
                for (var i = 0; i < this.MaxGrade; i++)
                {
                    pips += i < filled ? "●" : "○";
                }

                return pips;
            }
        }

        // One-line effect summary for the tile face: the first
        // clause of the per-rank text, so the tree reads at a
        // glance and the full text waits in the detail readout.
        public string ShortEffectText
        {
            get
            {
                var description = SkillDescriptions.For(this.Code);
                if (description == null)
                {
                    return "";
                }

                var text = description.PerRank;
                if (string.IsNullOrEmpty(text) == true)
                {
                    text = description.Description;
                }

                if (string.IsNullOrEmpty(text) == true)
                {
                    return "";
                }

                var cut = text.IndexOfAny(new[] { ';', '.' });
                if (cut > 0)
                {
                    text = text.Substring(0, cut);
                }

                return text.Trim();
            }
        }

        public bool HasPoints
        {
            get { return this.Grade > 0; }
        }

        public bool IsMaxed
        {
            get { return this.MaxGrade > 0 && this.Grade >= this.MaxGrade; }
        }

        public bool CanAddPoint
        {
            get { return this.Grade < this.MaxGrade; }
        }

        public bool CanRemovePoint
        {
            get { return this.Grade > 0; }
        }

        // What the skill does (2026-12-04): description + per-rank
        // effect from SkillDescriptions.json, shown in the tile
        // tooltip and the detail readout, like the game's skill
        // screen. Null for skills the dataset doesn't cover.
        public string DescriptionText
        {
            get
            {
                var description = SkillDescriptions.For(this.Code);
                if (description == null)
                {
                    return null;
                }

                var text = description.Description ?? "";
                if (string.IsNullOrEmpty(description.PerRank) == false)
                {
                    text += (text.Length > 0 ? "\n" : "") + description.PerRank;
                }

                return text.Length > 0 ? text : null;
            }
        }

        public string ToolTipText
        {
            get
            {
                var text = this.DisplayName;
                var description = this.DescriptionText;
                if (description != null)
                {
                    text += "\n" + description;
                }

                text += "\nLeft-click: add a point. Right-click: remove a point.";
                return text;
            }
        }

        public void AddPoint()
        {
            // Caps at the skill's own maximum; a grade that is already above
            // it (modded save) is left alone rather than clamped down.
            if (this.Grade < this.MaxGrade)
            {
                this.Grade = this.Grade + 1;
            }
        }

        public void RemovePoint()
        {
            if (this.Grade > 0)
            {
                this.Grade = this.Grade - 1;
            }
        }

        private static bool IsInternalSkill(string skillCode)
        {
            var name = SkillsViewModel.GetSkillName(skillCode);
            if (string.IsNullOrEmpty(name) == true)
            {
                return false;
            }

            if (name.StartsWith("_", StringComparison.Ordinal) == true)
            {
                return true;
            }

            if (name.EndsWith("Detector", StringComparison.Ordinal) == true ||
                name.EndsWith("Listener", StringComparison.Ordinal) == true)
            {
                return true;
            }

            // "Skill_" names that are not a known action skill (Maya's
            // Skill_Sphere) are engine entries, not spendable skills.
            if (name.StartsWith("Skill_", StringComparison.Ordinal) == true)
            {
                var definition = SkillsViewModel.GetSkillDefinition(skillCode);
                if (definition == null || definition.IsActionSkill == false)
                {
                    return true;
                }
            }

            // Gaige's LightningStrike is not one of the twelve Little Big
            // Trouble skills; it is an engine entry for the Shock Storm
            // lightning effect.
            if (name == "LightningStrike")
            {
                return true;
            }

            return false;
        }
    }

    // One tier row inside a tree: Tier 1 at the top, Tier 6 (capstone) at
    // the bottom, exactly like the game. Tier 0 is the "Other skills" row
    // for entries the table does not know.
    internal class SkillTierViewModel : PropertyChangedBase
    {
        private int _PointsSpent;

        public SkillTierViewModel(int tier)
        {
            this.Tier = tier;
            this.Header = tier == 0 ? "Other skills" : $"Tier {tier}";
            this.Skills = new ObservableCollection<SkillEntryViewModel>();
        }

        public int Tier { get; private set; }

        public string Header { get; private set; }

        public ObservableCollection<SkillEntryViewModel> Skills { get; private set; }

        public int PointsSpent
        {
            get { return this._PointsSpent; }
            private set
            {
                if (this._PointsSpent != value)
                {
                    this._PointsSpent = value;
                    this.NotifyOfPropertyChange(nameof(PointsSpent));
                }
            }
        }

        public void RefreshPoints()
        {
            var total = 0;
            foreach (var skill in this.Skills)
            {
                total += skill.Grade;
            }

            this.PointsSpent = total;
        }
    }

    // One of the character's three skill trees.
    internal class SkillTreeViewModel : PropertyChangedBase
    {
        private int _PointsSpent;
        private readonly Dictionary<int, SkillTierViewModel> _TiersByNumber =
            new Dictionary<int, SkillTierViewModel>();

        public SkillTreeViewModel(string treeCode, string displayName)
        {
            this.TreeCode = treeCode;
            this.DisplayName = displayName;
            this.Tiers = new ObservableCollection<SkillTierViewModel>();
        }

        public string TreeCode { get; private set; }

        public string DisplayName { get; private set; }

        public ObservableCollection<SkillTierViewModel> Tiers { get; private set; }

        public int PointsSpent
        {
            get { return this._PointsSpent; }
            private set
            {
                if (this._PointsSpent != value)
                {
                    this._PointsSpent = value;
                    this.NotifyOfPropertyChange(nameof(PointsSpent));
                }
            }
        }

        public void AddSkill(SkillEntryViewModel skill)
        {
            SkillTierViewModel tier;
            if (this._TiersByNumber.TryGetValue(skill.Tier, out tier) == false)
            {
                tier = new SkillTierViewModel(skill.Tier);
                this._TiersByNumber.Add(skill.Tier, tier);
            }

            tier.Skills.Add(skill);
        }

        // Call once after all skills are added: orders the tier rows
        // Tier 1..6, with "Other skills" last.
        public void FinishBuild()
        {
            var ordered = this._TiersByNumber.Values
                .OrderBy(t => t.Tier == 0 ? int.MaxValue : t.Tier)
                .ToList();
            this.Tiers.Clear();
            foreach (var tier in ordered)
            {
                tier.RefreshPoints();
                this.Tiers.Add(tier);
            }

            this.RefreshPoints();
        }

        public void RefreshPoints()
        {
            var total = 0;
            foreach (var tier in this.Tiers)
            {
                tier.RefreshPoints();
                total += tier.PointsSpent;
            }

            this.PointsSpent = total;
        }
    }
}
