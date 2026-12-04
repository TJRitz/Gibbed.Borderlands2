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

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Linq;
using System.Text;
using Caliburn.Micro;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(CharacterViewModel))]
    internal class CharacterViewModel : PropertyChangedBase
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
        private string _PlayerClassDefinition = "GD_Assassin.Character.CharClass_Assassin";
        private int _ExpLevel = 1;
        private int _ExpPoints;
        private int _OverpowerLevel;
        private string _CharacterName = "Zer0";
        private string _SelectedHead;
        private string _SelectedSkin;
        private bool _IsModdedClass;
        private string _ModdedClassNote;
        #endregion

        #region Properties
        public string PlayerClass
        {
            get { return this._PlayerClassDefinition; }
            set
            {
                if (this._PlayerClassDefinition != value)
                {
                    this._PlayerClassDefinition = value;
                    this.NotifyOfPropertyChange(nameof(PlayerClass));
                    this.NotifyOfPropertyChange(nameof(OverpowerVisibility));
                    this.BuildCustomizationAssets();
                }
            }
        }

        public int ExpLevel
        {
            get { return this._ExpLevel; }
            set
            {
                // Per-game level cap (BL2 80, TPS 70; Overpower
                // levels are separate and BL2-only).
                value = Math.Min(Math.Max(1, value), GameModules.Current.LevelCap);
                this._ExpLevel = value;
                this.NotifyOfPropertyChange(nameof(ExpLevel));
            }
        }

        public int ExpPoints
        {
            get { return this._ExpPoints; }
            set
            {
                this._ExpPoints = value;
                this.NotifyOfPropertyChange(nameof(ExpPoints));
            }
        }

        public int OverpowerLevel
        {
            get { return this._OverpowerLevel; }
            set
            {
                // Overpower max is OP10, and Overpower exists only
                // in Borderlands 2: for The Pre-Sequel the value is
                // pinned to 0 so it can never be written into a TPS
                // save.
                value = GameModules.Current.SupportsOverpower == true
                    ? Math.Min(Math.Max(0, value), 10)
                    : 0;
                this._OverpowerLevel = value;
                this.NotifyOfPropertyChange(nameof(OverpowerLevel));
            }
        }

        // Overpower row visibility (hidden for The Pre-Sequel).
        public System.Windows.Visibility OverpowerVisibility
        {
            get
            {
                return GameModules.Current.SupportsOverpower == true
                    ? System.Windows.Visibility.Visible
                    : System.Windows.Visibility.Collapsed;
            }
        }

        public string CharacterName
        {
            get { return this._CharacterName; }
            set
            {
                this._CharacterName = value;
                this.NotifyOfPropertyChange(nameof(CharacterName));
            }
        }

        public string SelectedHead
        {
            get { return this._SelectedHead; }
            set
            {
                this._SelectedHead = value;
                this.NotifyOfPropertyChange(nameof(SelectedHead));
            }
        }

        public string SelectedSkin
        {
            get { return this._SelectedSkin; }
            set
            {
                this._SelectedSkin = value;
                this.NotifyOfPropertyChange(nameof(SelectedSkin));
            }
        }

        public ObservableCollection<AssetDisplay> PlayerClasses { get; private set; }
        public ObservableCollection<AssetDisplay> HeadAssets { get; private set; }
        public ObservableCollection<AssetDisplay> SkinAssets { get; private set; }

        // Safe Load (2026-12-02): true when the open save uses a
        // modded/custom class or carries unknown mod skills.
        public bool IsModdedClass
        {
            get { return this._IsModdedClass; }
            private set
            {
                if (this._IsModdedClass != value)
                {
                    this._IsModdedClass = value;
                    this.NotifyOfPropertyChange(nameof(IsModdedClass));
                    this.NotifyOfPropertyChange(nameof(ModdedClassVisibility));
                }
            }
        }

        public string ModdedClassNote
        {
            get { return this._ModdedClassNote; }
            private set
            {
                if (this._ModdedClassNote != value)
                {
                    this._ModdedClassNote = value;
                    this.NotifyOfPropertyChange(nameof(ModdedClassNote));
                }
            }
        }

        public System.Windows.Visibility ModdedClassVisibility
        {
            get
            {
                return this._IsModdedClass == true
                    ? System.Windows.Visibility.Visible
                    : System.Windows.Visibility.Collapsed;
            }
        }
        #endregion

        private static string GetDLCName(DownloadableContentDefinition dlc, out int priority)
        {
            if (dlc == null)
            {
                priority = int.MinValue;
                return "Base Game";
            }

            if (dlc.Package != null)
            {
                priority = dlc.Package.Id;
                return dlc.Package.DisplayName;
            }

            priority = int.MaxValue;
            return $"??? {dlc.ResourcePath} ???";
        }

        private void BuildPlayerClasses()
        {
            var playerClasses = new List<KeyValuePair<AssetDisplay, int>>();
            foreach (var kv in InfoManager.PlayerClasses.Items.OrderBy(kv => kv.Value.SortOrder))
            {
                var group = GetDLCName(kv.Value.DLC, out var priority);
                playerClasses.Add(
                    new KeyValuePair<AssetDisplay, int>(
                        new AssetDisplay($"{kv.Value.Name} ({kv.Value.Class})", kv.Key, group),
                        priority));
            }

            this.PlayerClasses.Clear();
            playerClasses.OrderBy(kv => kv.Value).Apply(kv => this.PlayerClasses.Add(kv.Key));
            this.EnsureCurrentClassListed();
        }

        // Safe Load: a modded/custom class is not in the game's
        // class list, so add the save's own class as an entry.
        // Without this the picker shows blank for the class and a
        // two-way SelectedValue binding can push null back and
        // wipe it.
        private void EnsureCurrentClassListed()
        {
            if (string.IsNullOrEmpty(this._PlayerClassDefinition) == false &&
                this.PlayerClasses.Any(c => c.Path == this._PlayerClassDefinition) == false)
            {
                this.PlayerClasses.Add(new AssetDisplay(
                    "Custom class: " + ModdedClassCheck.FriendlyClassName(this._PlayerClassDefinition),
                    this._PlayerClassDefinition,
                    "Modded / custom"));
            }
        }

        [ImportingConstructor]
        public CharacterViewModel()
        {
            this.PlayerClasses = new ObservableCollection<AssetDisplay>();
            this.HeadAssets = new ObservableCollection<AssetDisplay>();
            this.SkinAssets = new ObservableCollection<AssetDisplay>();

            this.BuildPlayerClasses();
            this.BuildCustomizationAssets();

            var firstHead = this.HeadAssets.FirstOrDefault();
            if (firstHead != null)
            {
                this.SelectedHead = firstHead.Path;
            }

            var firstSkin = this.SkinAssets.FirstOrDefault();
            if (firstSkin != null)
            {
                this.SelectedSkin = firstSkin.Path;
            }
        }

        public static CustomizationUsage GetCustomizationUsage(string playerClass)
        {
            switch (playerClass)
            {
                case "GD_Soldier.Character.CharClass_Soldier":
                {
                    return CustomizationUsage.Soldier;
                }

                case "GD_Assassin.Character.CharClass_Assassin":
                {
                    return CustomizationUsage.Assassin;
                }

                case "GD_Siren.Character.CharClass_Siren":
                {
                    return CustomizationUsage.Siren;
                }

                case "GD_Mercenary.Character.CharClass_Mercenary":
                {
                    return CustomizationUsage.Mercenary;
                }

                case "GD_Tulip_Mechromancer.Character.CharClass_Mechromancer":
                {
                    return CustomizationUsage.Mechromancer;
                }

                case "GD_Lilac_PlayerClass.Character.CharClass_LilacPlayerClass":
                {
                    return CustomizationUsage.Psycho;
                }

                // The Pre-Sequel classes (mapping per
                // Gibbed.BorderlandsOz, zlib; added 2026-12-02 —
                // without these the TPS head/skin pickers showed
                // only "None" and a TPS save's head/skin could be
                // blanked on save).
                case "GD_Gladiator.Character.CharClass_Gladiator":
                {
                    return CustomizationUsage.Gladiator;
                }

                case "GD_Enforcer.Character.CharClass_Enforcer":
                {
                    return CustomizationUsage.Enforcer;
                }

                case "GD_Lawbringer.Character.CharClass_Lawbringer":
                {
                    return CustomizationUsage.Lawbringer;
                }

                case "GD_Prototype.Character.CharClass_Prototype":
                {
                    return CustomizationUsage.Prototype;
                }

                case "Quince_Doppel.Character.charclass_doppelganger":
                {
                    return CustomizationUsage.Doppel;
                }

                case "Crocus_Baroness.Character.CharClass_Baroness":
                {
                    return CustomizationUsage.Baroness;
                }
            }

            return CustomizationUsage.Unknown;
        }

        private CustomizationUsage GetCustomizationUsage()
        {
            return GetCustomizationUsage(this.PlayerClass);
        }

        private void BuildCustomizationAssets()
        {
            var usage = this.GetCustomizationUsage();

            var headAssets = new List<KeyValuePair<AssetDisplay, int>>();
            foreach (var kv in InfoManager.Customizations.Items
                                          .Where(kv => kv.Value.Type == CustomizationType.Head &&
                                                       kv.Value.Usage.Contains(usage) == true)
                                          .OrderBy(cd => cd.Value.Name))
            {
                var group = GetDLCName(kv.Value.DLC, out var priority);
                headAssets.Add(new KeyValuePair<AssetDisplay, int>(
                    new AssetDisplay(kv.Value.Name, kv.Key, group),
                    priority));
            }

            var skinAssets = new List<KeyValuePair<AssetDisplay, int>>();
            foreach (var kv in InfoManager.Customizations.Items
                                          .Where(kv => kv.Value.Type == CustomizationType.Skin &&
                                                       kv.Value.Usage.Contains(usage) == true)
                                          .OrderBy(cd => cd.Value.Name))
            {
                var group = GetDLCName(kv.Value.DLC, out var priority);
                skinAssets.Add(new KeyValuePair<AssetDisplay, int>(
                    new AssetDisplay(kv.Value.Name, kv.Key, group),
                    priority));
            }

            var selectedHead = this.SelectedHead;
            this.HeadAssets.Clear();
            this.HeadAssets.Add(new AssetDisplay("None", "None", "Base Game"));
            headAssets.OrderBy(kv => kv.Value).Apply(kv => this.HeadAssets.Add(kv.Key));
            // Safe Load: keep a custom/modded head listed so the
            // picker shows it instead of blanking it.
            EnsureCurrentCustomizationListed(this.HeadAssets, selectedHead, "head");
            this.SelectedHead = selectedHead;

            var selectedSkin = this.SelectedSkin;
            this.SkinAssets.Clear();
            this.SkinAssets.Add(new AssetDisplay("None", "None", "Base Game"));
            skinAssets.OrderBy(kv => kv.Value).Apply(kv => this.SkinAssets.Add(kv.Key));
            EnsureCurrentCustomizationListed(this.SkinAssets, selectedSkin, "skin");
            this.SelectedSkin = selectedSkin;
        }

        private static void EnsureCurrentCustomizationListed(
            ObservableCollection<AssetDisplay> assets, string currentPath, string kind)
        {
            if (string.IsNullOrEmpty(currentPath) == true || currentPath == "None")
            {
                return;
            }

            if (assets.Any(c => c.Path == currentPath) == true)
            {
                return;
            }

            var lastDot = currentPath.LastIndexOf('.');
            var tail = lastDot >= 0 ? currentPath.Substring(lastDot + 1) : currentPath;
            assets.Add(new AssetDisplay(
                "Current " + kind + " (custom): " + tail,
                currentPath,
                "Modded / custom"));
        }


        public void DoSynchronizeExpLevel()
        {
            this.ExpLevel = Experience.GetLevelForPoints(this.ExpPoints);
        }

        public void DoSynchronizeExpPoints()
        {
            var minimum = Experience.GetPointsForLevel(this.ExpLevel + 0);
            var maximum = Experience.GetPointsForLevel(this.ExpLevel + 1) - 1;

            if (this.ExpPoints < minimum)
            {
                this.ExpPoints = minimum;
            }
            else if (this.ExpPoints > maximum)
            {
                this.ExpPoints = maximum;
            }
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame)
        {
            // Phase 1: class/customization lists are per-game;
            // rebuild them for the game this save belongs to.
            this.BuildPlayerClasses();
            this.BuildCustomizationAssets();
            this.NotifyOfPropertyChange(nameof(OverpowerVisibility));

            this.PlayerClass = saveGame.PlayerClass;
            this.EnsureCurrentClassListed();

            // Safe Load: flag modded/custom classes and unknown
            // mod skills so the tab can say what is being
            // preserved instead of silently showing blanks.
            var modded = ModdedClassCheck.Check(saveGame);
            this.IsModdedClass = modded.IsModded;
            this.ModdedClassNote = modded.IsModded == true
                ? "Modded/custom class detected (" + modded.ClassDisplayName + "). " +
                  "Safe Load is on: the class, its DLC flags and any custom head/skin are kept exactly as stored, " +
                  "and unknown skills are left untouched by respec and add-all-skills."
                : null;

            var expLevel = saveGame.ExpLevel;
            var expPoints = saveGame.ExpPoints;

            if (expPoints < 0)
            {
                expPoints = 0;
            }

            if (expLevel <= 0)
            {
                expLevel = Math.Max(1, Experience.GetLevelForPoints(expPoints));
            }

            this.ExpLevel = expLevel;
            this.ExpPoints = expPoints;
            this.OverpowerLevel = saveGame.NumOverpowerLevelsUnlocked.HasValue == false
                                      ? 0
                                      : saveGame.NumOverpowerLevelsUnlocked.Value;
            this.CharacterName = Encoding.UTF8.GetString(saveGame.UIPreferences.CharacterName);
            this.SelectedHead = saveGame.AppliedCustomizations.Count > 0 ? saveGame.AppliedCustomizations[0] : "None";
            this.SelectedSkin = saveGame.AppliedCustomizations.Count > 4 ? saveGame.AppliedCustomizations[4] : "None";
            this.BuildCustomizationAssets();
        }

        public void ClearData()
        {
            this.IsModdedClass = false;
            this.ModdedClassNote = null;
            this.CharacterName = string.Empty;
            this.ExpLevel = 1;
            this.ExpPoints = 0;
            this.OverpowerLevel = 0;
            this.SelectedHead = "None";
            this.SelectedSkin = "None";
            this.PlayerClass = null;
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame)
        {
            saveGame.PlayerClass = this.PlayerClass;

            // Safe Load: the DLC-class flag/package are only
            // recomputed for classes the game data knows. For a
            // modded/custom class the save's stored flag and
            // package id are preserved exactly — recomputing
            // them from a failed lookup used to stomp them to
            // false/0 on an untouched open -> save.
            var playerClass = InfoManager.PlayerClasses.Items.FirstOrDefault(p => p.Key == this.PlayerClass).Value;
            if (playerClass != null)
            {
                if (playerClass.DLC != null)
                {
                    saveGame.IsDLCPlayerClass = true;
                    saveGame.DLCPlayerClassPackageId = playerClass.DLC.Package.Id;
                }
                else
                {
                    saveGame.IsDLCPlayerClass = false;
                    saveGame.DLCPlayerClassPackageId = 0;
                }
            }

            saveGame.ExpLevel = this.ExpLevel;
            saveGame.ExpPoints = this.ExpPoints;
            saveGame.NumOverpowerLevelsUnlocked =
                GameModules.Current.SupportsOverpower == true && this.OverpowerLevel > 0
                    ? (int?)this.OverpowerLevel
                    : (int?)null;
            saveGame.UIPreferences.CharacterName = Encoding.UTF8.GetBytes(this.CharacterName);

            while (saveGame.AppliedCustomizations.Count < 5)
            {
                saveGame.AppliedCustomizations.Add("");
            }

            saveGame.AppliedCustomizations[0] = this.SelectedHead;
            saveGame.AppliedCustomizations[4] = this.SelectedSkin;
        }
    }
}
