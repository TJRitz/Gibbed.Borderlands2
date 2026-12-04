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
using Caliburn.Micro;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(VehicleViewModel))]
    internal class VehicleViewModel : PropertyChangedBase
    {
        #region Fields
        private string _SelectedRunner1 = "None";
        private string _SelectedRunner2 = "None";
        private readonly List<string> _ExtraRunner = new List<string>();

        private string _SelectedBanditTech1 = "None";
        private string _SelectedBanditTech2 = "None";
        private readonly List<string> _ExtraBanditTech = new List<string>();

        private string _SelectedHovercraft1 = "None";
        private string _SelectedHovercraft2 = "None";
        private readonly List<string> _ExtraHovercraft = new List<string>();

        private string _SelectedFanBoat1 = "None";
        private string _SelectedFanBoat2 = "None";
        private readonly List<string> _ExtraFanBoat = new List<string>();

        // The Pre-Sequel vehicles (added 2026-12-02; families and
        // slot counts per Gibbed.BorderlandsOz VehicleViewModel,
        // zlib): Moon Buggy has 2 skin slots, StingRay has 4.
        private string _SelectedMoonBuggy1 = "None";
        private string _SelectedMoonBuggy2 = "None";
        private readonly List<string> _ExtraMoonBuggy = new List<string>();

        private string _SelectedStingRay1 = "None";
        private string _SelectedStingRay2 = "None";
        private string _SelectedStingRay3 = "None";
        private string _SelectedStingRay4 = "None";
        private readonly List<string> _ExtraStingRay = new List<string>();
        #endregion

        #region Properties
        public string SelectedRunner1
        {
            get { return this._SelectedRunner1; }
            set
            {
                this._SelectedRunner1 = value;
                this.NotifyOfPropertyChange(nameof(SelectedRunner1));
            }
        }

        public string SelectedRunner2
        {
            get { return this._SelectedRunner2; }
            set
            {
                this._SelectedRunner2 = value;
                this.NotifyOfPropertyChange(nameof(SelectedRunner2));
            }
        }

        public List<string> ExtraRunner
        {
            get { return this._ExtraRunner; }
        }

        public string SelectedBanditTech1
        {
            get { return this._SelectedBanditTech1; }
            set
            {
                this._SelectedBanditTech1 = value;
                this.NotifyOfPropertyChange(nameof(SelectedBanditTech1));
            }
        }

        public string SelectedBanditTech2
        {
            get { return this._SelectedBanditTech2; }
            set
            {
                this._SelectedBanditTech2 = value;
                this.NotifyOfPropertyChange(nameof(SelectedBanditTech2));
            }
        }

        public List<string> ExtraBanditTech
        {
            get { return this._ExtraBanditTech; }
        }

        public string SelectedHovercraft1
        {
            get { return this._SelectedHovercraft1; }
            set
            {
                this._SelectedHovercraft1 = value;
                this.NotifyOfPropertyChange(nameof(SelectedHovercraft1));
            }
        }

        public string SelectedHovercraft2
        {
            get { return this._SelectedHovercraft2; }
            set
            {
                this._SelectedHovercraft2 = value;
                this.NotifyOfPropertyChange(nameof(SelectedHovercraft2));
            }
        }

        public List<string> ExtraHovercraft
        {
            get { return this._ExtraHovercraft; }
        }

        public string SelectedFanBoat1
        {
            get { return this._SelectedFanBoat1; }
            set
            {
                this._SelectedFanBoat1 = value;
                this.NotifyOfPropertyChange(nameof(SelectedFanBoat1));
            }
        }

        public string SelectedFanBoat2
        {
            get { return this._SelectedFanBoat2; }
            set
            {
                this._SelectedFanBoat2 = value;
                this.NotifyOfPropertyChange(nameof(SelectedFanBoat2));
            }
        }

        public List<string> ExtraFanBoat
        {
            get { return this._ExtraFanBoat; }
        }

        public string SelectedMoonBuggy1
        {
            get { return this._SelectedMoonBuggy1; }
            set
            {
                this._SelectedMoonBuggy1 = value;
                this.NotifyOfPropertyChange(nameof(SelectedMoonBuggy1));
            }
        }

        public string SelectedMoonBuggy2
        {
            get { return this._SelectedMoonBuggy2; }
            set
            {
                this._SelectedMoonBuggy2 = value;
                this.NotifyOfPropertyChange(nameof(SelectedMoonBuggy2));
            }
        }

        public List<string> ExtraMoonBuggy
        {
            get { return this._ExtraMoonBuggy; }
        }

        public string SelectedStingRay1
        {
            get { return this._SelectedStingRay1; }
            set
            {
                this._SelectedStingRay1 = value;
                this.NotifyOfPropertyChange(nameof(SelectedStingRay1));
            }
        }

        public string SelectedStingRay2
        {
            get { return this._SelectedStingRay2; }
            set
            {
                this._SelectedStingRay2 = value;
                this.NotifyOfPropertyChange(nameof(SelectedStingRay2));
            }
        }

        public string SelectedStingRay3
        {
            get { return this._SelectedStingRay3; }
            set
            {
                this._SelectedStingRay3 = value;
                this.NotifyOfPropertyChange(nameof(SelectedStingRay3));
            }
        }

        public string SelectedStingRay4
        {
            get { return this._SelectedStingRay4; }
            set
            {
                this._SelectedStingRay4 = value;
                this.NotifyOfPropertyChange(nameof(SelectedStingRay4));
            }
        }

        public List<string> ExtraStingRay
        {
            get { return this._ExtraStingRay; }
        }

        // Each game shows only its own vehicles.
        public System.Windows.Visibility Bl2VehicleVisibility
        {
            get
            {
                return InfoManager.CurrentGame == GameKind.Borderlands2
                    ? System.Windows.Visibility.Visible
                    : System.Windows.Visibility.Collapsed;
            }
        }

        public System.Windows.Visibility TpsVehicleVisibility
        {
            get
            {
                return InfoManager.CurrentGame == GameKind.PreSequel
                    ? System.Windows.Visibility.Visible
                    : System.Windows.Visibility.Collapsed;
            }
        }

        public ObservableCollection<AssetDisplay> RunnerAssets { get; private set; }
        public ObservableCollection<AssetDisplay> BanditTechAssets { get; private set; }
        public ObservableCollection<AssetDisplay> HovercraftAssets { get; private set; }
        public ObservableCollection<AssetDisplay> FanBoatAssets { get; private set; }
        public ObservableCollection<AssetDisplay> MoonBuggyAssets { get; private set; }
        public ObservableCollection<AssetDisplay> StingRayAssets { get; private set; }
        #endregion

        [ImportingConstructor]
        public VehicleViewModel()
        {
            this.RunnerAssets = new ObservableCollection<AssetDisplay>();
            this.BanditTechAssets = new ObservableCollection<AssetDisplay>();
            this.HovercraftAssets = new ObservableCollection<AssetDisplay>();
            this.FanBoatAssets = new ObservableCollection<AssetDisplay>();
            this.MoonBuggyAssets = new ObservableCollection<AssetDisplay>();
            this.StingRayAssets = new ObservableCollection<AssetDisplay>();

            this.RebuildAllAssets();
        }

        private static void BuildCustomizationAssets(CustomizationUsage usage, ObservableCollection<AssetDisplay> target)
        {
            target.Clear();
            target.Add(new AssetDisplay("None", "None", "Base Game"));
            var assets = new List<KeyValuePair<AssetDisplay, int>>();
            foreach (var kv in
                InfoManager.Customizations.Items.Where(
                    kv => kv.Value.Type == CustomizationType.Skin && kv.Value.Usage.Contains(usage) == true).OrderBy
                    (cd => cd.Value.Name))
            {
                string group;
                int priority;

                if (kv.Value.DLC != null)
                {
                    if (kv.Value.DLC.Package != null)
                    {
                        group = kv.Value.DLC.Package.DisplayName;
                        priority = kv.Value.DLC.Package.Id;
                    }
                    else
                    {
                        group = $"??? {kv.Value.DLC.ResourcePath} ???";
                        priority = int.MaxValue;
                    }
                }
                else
                {
                    group = "Base Game";
                    priority = int.MinValue;
                }

                assets.Add(new KeyValuePair<AssetDisplay, int>(new AssetDisplay(kv.Value.Name, kv.Key, group),
                                                               priority));
            }
            assets.OrderBy(kv => kv.Value).Apply(kv => target.Add(kv.Key));
        }

        // Asset lists are per-game data; rebuild on import so a
        // game switch never leaves the other game's skins behind
        // (they were constructor-only before 2026-12-02).
        private void RebuildAllAssets()
        {
            BuildCustomizationAssets(CustomizationUsage.Runner, this.RunnerAssets);
            BuildCustomizationAssets(CustomizationUsage.BanditTech, this.BanditTechAssets);
            BuildCustomizationAssets(CustomizationUsage.Hovercraft, this.HovercraftAssets);
            BuildCustomizationAssets(CustomizationUsage.FanBoat, this.FanBoatAssets);
            BuildCustomizationAssets(CustomizationUsage.MoonBuggy, this.MoonBuggyAssets);
            BuildCustomizationAssets(CustomizationUsage.StingRay, this.StingRayAssets);
        }

        // Generalized 2026-12-02 from the 2-slot form: StingRay
        // has 4 skin slots. Slots beyond the named ones are
        // preserved as extras, exactly as before.
        private static void ImportTarget(
            string name,
            IEnumerable<ChosenVehicleCustomization> customizations,
            Action<string>[] skins,
            Action<string> extra)
        {
            foreach (var skin in skins)
            {
                skin("None");
            }

            var customization = customizations.FirstOrDefault(c => c.Family == name);
            if (customization != null &&
                customization.Customizations != null)
            {
                for (var i = 0; i < skins.Length; i++)
                {
                    if (customization.Customizations.Count > i)
                    {
                        skins[i](customization.Customizations[i]);
                    }
                }

                if (customization.Customizations.Count > skins.Length)
                {
                    customization.Customizations.Skip(skins.Length).Apply(extra);
                }
            }
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame)
        {
            this.RebuildAllAssets();
            this.NotifyOfPropertyChange(nameof(Bl2VehicleVisibility));
            this.NotifyOfPropertyChange(nameof(TpsVehicleVisibility));

            this.ExtraRunner.Clear();
            ImportTarget(
                "GD_Globals.VehicleSpawnStation.VehicleFamily_Runner",
                saveGame.ChosenVehicleCustomizations,
                new Action<string>[] { s => this.SelectedRunner1 = s, s => this.SelectedRunner2 = s },
                s => this.ExtraRunner.Add(s));

            this.ExtraBanditTech.Clear();
            ImportTarget(
                "GD_Globals.VehicleSpawnStation.VehicleFamily_BanditTechnical",
                saveGame.ChosenVehicleCustomizations,
                new Action<string>[] { s => this.SelectedBanditTech1 = s, s => this.SelectedBanditTech2 = s },
                s => this.ExtraBanditTech.Add(s));

            this.ExtraHovercraft.Clear();
            ImportTarget(
                "GD_OrchidPackageDef.Vehicles.VehicleFamily_Hovercraft",
                saveGame.ChosenVehicleCustomizations,
                new Action<string>[] { s => this.SelectedHovercraft1 = s, s => this.SelectedHovercraft2 = s },
                s => this.ExtraHovercraft.Add(s));

            this.ExtraFanBoat.Clear();
            ImportTarget(
                "GD_SagePackageDef.Vehicles.VehicleFamily_FanBoat",
                saveGame.ChosenVehicleCustomizations,
                new Action<string>[] { s => this.SelectedFanBoat1 = s, s => this.SelectedFanBoat2 = s },
                s => this.ExtraFanBoat.Add(s));

            this.ExtraMoonBuggy.Clear();
            ImportTarget(
                "GD_Globals.VehicleSpawnStation.VehicleFamily_MoonBuggy",
                saveGame.ChosenVehicleCustomizations,
                new Action<string>[] { s => this.SelectedMoonBuggy1 = s, s => this.SelectedMoonBuggy2 = s },
                s => this.ExtraMoonBuggy.Add(s));

            this.ExtraStingRay.Clear();
            ImportTarget(
                "GD_Globals.VehicleSpawnStation.VehicleFamily_StingRay",
                saveGame.ChosenVehicleCustomizations,
                new Action<string>[]
                {
                    s => this.SelectedStingRay1 = s,
                    s => this.SelectedStingRay2 = s,
                    s => this.SelectedStingRay3 = s,
                    s => this.SelectedStingRay4 = s,
                },
                s => this.ExtraStingRay.Add(s));
        }

        private static void ExportTarget(
            string name,
            List<ChosenVehicleCustomization> customizations,
            string[] skins,
            IEnumerable<string> extras)
        {
            customizations.RemoveAll(c => c.Family == name);

            var extraSkins = extras.ToArray();
            if (skins.Any(s => s != "None") == true ||
                extraSkins.Length > 0)
            {
                var customization = new ChosenVehicleCustomization()
                {
                    Family = name,
                };
                customization.Customizations.AddRange(skins);
                customization.Customizations.AddRange(extraSkins);
                customizations.Add(customization);
            }
        }

        public void ClearData()
        {
            this.ExtraRunner.Clear();
            this.ExtraBanditTech.Clear();
            this.ExtraHovercraft.Clear();
            this.ExtraFanBoat.Clear();
            this._ExtraMoonBuggy.Clear();
            this._ExtraStingRay.Clear();
            this.SelectedRunner1 = "None";
            this.SelectedRunner2 = "None";
            this.SelectedBanditTech1 = "None";
            this.SelectedBanditTech2 = "None";
            this.SelectedHovercraft1 = "None";
            this.SelectedHovercraft2 = "None";
            this.SelectedFanBoat1 = "None";
            this.SelectedFanBoat2 = "None";
            this.SelectedMoonBuggy1 = "None";
            this.SelectedMoonBuggy2 = "None";
            this.SelectedStingRay1 = "None";
            this.SelectedStingRay2 = "None";
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame)
        {
            ExportTarget(
                "GD_Globals.VehicleSpawnStation.VehicleFamily_Runner",
                saveGame.ChosenVehicleCustomizations,
                new[] { this.SelectedRunner1, this.SelectedRunner2 },
                this.ExtraRunner);
            ExportTarget(
                "GD_Globals.VehicleSpawnStation.VehicleFamily_BanditTechnical",
                saveGame.ChosenVehicleCustomizations,
                new[] { this.SelectedBanditTech1, this.SelectedBanditTech2 },
                this.ExtraBanditTech);

            ExportTarget(
                "GD_OrchidPackageDef.Vehicles.VehicleFamily_Hovercraft",
                saveGame.ChosenVehicleCustomizations,
                new[] { this.SelectedHovercraft1, this.SelectedHovercraft2 },
                this.ExtraHovercraft);

            ExportTarget(
                "GD_SagePackageDef.Vehicles.VehicleFamily_FanBoat",
                saveGame.ChosenVehicleCustomizations,
                new[] { this.SelectedFanBoat1, this.SelectedFanBoat2 },
                this.ExtraFanBoat);

            ExportTarget(
                "GD_Globals.VehicleSpawnStation.VehicleFamily_MoonBuggy",
                saveGame.ChosenVehicleCustomizations,
                new[] { this.SelectedMoonBuggy1, this.SelectedMoonBuggy2 },
                this.ExtraMoonBuggy);

            ExportTarget(
                "GD_Globals.VehicleSpawnStation.VehicleFamily_StingRay",
                saveGame.ChosenVehicleCustomizations,
                new[]
                {
                    this.SelectedStingRay1,
                    this.SelectedStingRay2,
                    this.SelectedStingRay3,
                    this.SelectedStingRay4,
                },
                this.ExtraStingRay);
        }
    }
}
