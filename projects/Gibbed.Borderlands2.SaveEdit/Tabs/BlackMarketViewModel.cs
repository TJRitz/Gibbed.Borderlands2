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

// Black market tab — added 2026-11-29 for the TJRitz fork. Edits the
// Black Market upgrades (SDUs) bought from Crazy Earl: how many of each
// ammo-pool, grenade, backpack and bank upgrade the save owns. The order
// and the max counts come from the MentalMars SDU guide / Se7ensins and
// must not be reordered: assault rifle, pistol, rocket launcher,
// shotgun, smg, sniper, grenades, backpack, bank.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using Caliburn.Micro;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(BlackMarketViewModel))]
    internal class BlackMarketViewModel : PropertyChangedBase
    {
        // One SDU: its display name, the most times it can be bought,
        // and the capacity it grants (base + increase per purchase).
        // Ammo pools and grenades show a max capacity; backpack and bank
        // show max slots.
        internal sealed class SduDefinition
        {
            public SduDefinition(string name, int maxCount, int baseCapacity, int increasePerUpgrade, string capacityLabel)
                : this(name, maxCount, baseCapacity, increasePerUpgrade, capacityLabel, null, null)
            {
            }

            public SduDefinition(string name, int maxCount, int baseCapacity, int increasePerUpgrade, string capacityLabel, string ammoResource, string ammoPool)
            {
                this.Name = name;
                this.MaxCount = maxCount;
                this.BaseCapacity = baseCapacity;
                this.IncreasePerUpgrade = increasePerUpgrade;
                this.CapacityLabel = capacityLabel;
                this.AmmoResource = ammoResource;
                this.AmmoPool = ammoPool;
            }

            public string Name { get; private set; }
            public int MaxCount { get; private set; }
            public int BaseCapacity { get; private set; }
            public int IncreasePerUpgrade { get; private set; }
            public string CapacityLabel { get; private set; }

            // The save's ResourceData paths for this ammo
            // pool (null for backpack/bank, which hold no
            // ammo). Fill-all-ammo matches entries by
            // AmmoResource and writes AmmoPool when it has
            // to add a missing entry. Paths verified
            // against real Borderlands 2 and Pre-Sequel
            // saves.
            public string AmmoResource { get; private set; }
            public string AmmoPool { get; private set; }
        }

        // The SDUs, in the exact order the save stores them.
        // Borderlands 2 has nine; The Pre-Sequel adds laser ammo
        // as a tenth entry at the end. Both games' banks top
        // out at 24 slots (9 upgrades) — settled against the
        // real exes, whose bank capacity clamp reads 24 in
        // both games.
        internal static SduDefinition[] Definitions
        {
            get
            {
                return GameModules.Current.Kind == GameKind.PreSequel
                    ? TpsDefinitions
                    : Bl2Definitions;
            }
        }

        private static readonly SduDefinition[] Bl2Definitions = new[]
        {
            new SduDefinition("assault rifle ammo", 7, 280, 140, "max capacity",
                "D_Resources.AmmoResources.Ammo_Combat_Rifle",
                "D_Resourcepools.AmmoPools.Ammo_Combat_Rifle_Pool"),
            new SduDefinition("pistol ammo", 7, 200, 100, "max capacity",
                "D_Resources.AmmoResources.Ammo_Repeater_Pistol",
                "D_Resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool"),
            new SduDefinition("rocket launcher ammo", 7, 12, 3, "max capacity",
                "D_Resources.AmmoResources.Ammo_Rocket_Launcher",
                "D_Resourcepools.AmmoPools.Ammo_Rocket_Launcher_Pool"),
            new SduDefinition("shotgun ammo", 7, 80, 20, "max capacity",
                "D_Resources.AmmoResources.Ammo_Combat_Shotgun",
                "D_Resourcepools.AmmoPools.Ammo_Combat_Shotgun_Pool"),
            new SduDefinition("smg ammo", 7, 360, 180, "max capacity",
                "D_Resources.AmmoResources.Ammo_Patrol_SMG",
                "D_Resourcepools.AmmoPools.Ammo_Patrol_SMG_Pool"),
            new SduDefinition("sniper ammo", 7, 48, 12, "max capacity",
                "D_Resources.AmmoResources.Ammo_Sniper_Rifle",
                "D_Resourcepools.AmmoPools.Ammo_Sniper_Rifle_Pool"),
            new SduDefinition("grenades", 7, 3, 1, "max capacity",
                "D_Resources.AmmoResources.Ammo_Grenade_Protean",
                "D_Resourcepools.AmmoPools.Ammo_Grenade_Protean_Pool"),
            new SduDefinition("backpack", 9, 12, 3, "max slots"),
            new SduDefinition("bank", 9, 6, 2, "max slots"),
        };

        private static readonly SduDefinition[] TpsDefinitions = new[]
        {
            new SduDefinition("assault rifle ammo", 7, 280, 140, "max capacity",
                "D_Resources.AmmoResources.Ammo_Combat_Rifle",
                "D_Resourcepools.AmmoPools.Ammo_Combat_Rifle_Pool"),
            new SduDefinition("pistol ammo", 7, 200, 100, "max capacity",
                "D_Resources.AmmoResources.Ammo_Repeater_Pistol",
                "D_Resourcepools.AmmoPools.Ammo_Repeater_Pistol_Pool"),
            new SduDefinition("rocket launcher ammo", 7, 12, 3, "max capacity",
                "D_Resources.AmmoResources.Ammo_Rocket_Launcher",
                "D_Resourcepools.AmmoPools.Ammo_Rocket_Launcher_Pool"),
            new SduDefinition("shotgun ammo", 7, 80, 20, "max capacity",
                "D_Resources.AmmoResources.Ammo_Combat_Shotgun",
                "D_Resourcepools.AmmoPools.Ammo_Combat_Shotgun_Pool"),
            new SduDefinition("smg ammo", 7, 360, 180, "max capacity",
                "D_Resources.AmmoResources.Ammo_Patrol_SMG",
                "D_Resourcepools.AmmoPools.Ammo_Patrol_SMG_Pool"),
            new SduDefinition("sniper ammo", 7, 48, 12, "max capacity",
                "D_Resources.AmmoResources.Ammo_Sniper_Rifle",
                "D_Resourcepools.AmmoPools.Ammo_Sniper_Rifle_Pool"),
            new SduDefinition("grenades", 7, 3, 1, "max capacity",
                "D_Resources.AmmoResources.Ammo_Grenade_Protean",
                "D_Resourcepools.AmmoPools.Ammo_Grenade_Protean_Pool"),
            new SduDefinition("backpack", 9, 12, 3, "max slots"),
            new SduDefinition("bank", 9, 6, 2, "max slots"),
            new SduDefinition("laser ammo", 7, 500, 250, "max capacity",
                "D_Resources.AmmoResources.Ammo_Combat_Laser",
                "D_Resourcepools.AmmoPools.Ammo_Combat_Laser_Pool"),
        };

        private readonly ObservableCollection<BlackMarketRowViewModel> _Upgrades =
            new ObservableCollection<BlackMarketRowViewModel>();

        // The loaded save's ammo pool entries. Kept by
        // reference: fill-all-ammo edits them in place,
        // and the save writer serializes the same list,
        // so no export step is needed for ammo.
        private List<ResourceData> _ResourceData;
        private string _FillAmmoStatusText = "";

        public ObservableCollection<BlackMarketRowViewModel> Upgrades
        {
            get { return this._Upgrades; }
        }

        public string FillAmmoStatusText
        {
            get { return this._FillAmmoStatusText; }
        }

        public void DoMaxAll()
        {
            foreach (var row in this._Upgrades)
            {
                if (row.IsEditable == true)
                {
                    row.Count = row.MaxCount;
                }
            }
        }

        // Sets every ammo pool in the save to the max its
        // SDU upgrades allow (the capacity shown on each
        // row). Amounts already above that max — modded
        // saves carry those — are left alone, never
        // lowered. A pool the save has no entry for yet
        // (a fresh character can lack one) gets a full
        // entry added. The result is a normal save value:
        // the game spends it down like any other ammo.
        public void DoFillAmmo()
        {
            if (this._ResourceData == null)
            {
                this._FillAmmoStatusText = "open a save first.";
                this.NotifyOfPropertyChange(nameof(FillAmmoStatusText));
                return;
            }

            int filled = 0;
            int added = 0;
            int alreadyFull = 0;

            foreach (var row in this._Upgrades)
            {
                if (row.AmmoResource == null)
                {
                    continue;
                }

                ResourceData entry = null;
                foreach (var candidate in this._ResourceData)
                {
                    if (candidate != null &&
                        string.Equals(candidate.Resource, row.AmmoResource, StringComparison.Ordinal) == true)
                    {
                        entry = candidate;
                        break;
                    }
                }

                if (entry == null)
                {
                    entry = new ResourceData()
                    {
                        Resource = row.AmmoResource,
                        Pool = row.AmmoPool,
                        Amount = row.MaxCapacity,
                        UpgradeLevel = row.Count,
                    };
                    this._ResourceData.Add(entry);
                    added++;
                }
                else if (entry.Amount < row.MaxCapacity)
                {
                    entry.Amount = row.MaxCapacity;
                    filled++;
                }
                else
                {
                    alreadyFull++;
                }
            }

            this._FillAmmoStatusText = string.Format(
                "ammo filled: {0} pool(s) topped up, {1} added, {2} already full. save to keep it.",
                filled, added, alreadyFull);
            this.NotifyOfPropertyChange(nameof(FillAmmoStatusText));
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame)
        {
            this._Upgrades.Clear();
            this._ResourceData = saveGame == null ? null : saveGame.ResourceData;
            this._FillAmmoStatusText = "";
            this.NotifyOfPropertyChange(nameof(FillAmmoStatusText));

            var upgrades = saveGame == null ? null : saveGame.BlackMarketUpgrades;

            for (var i = 0; i < Definitions.Length; i++)
            {
                var count = 0;
                if (upgrades != null && i < upgrades.Count)
                {
                    count = upgrades[i];
                }

                this._Upgrades.Add(new BlackMarketRowViewModel(Definitions[i], count));
            }

            // A save with more than nine entries: keep the extras as
            // read-only rows (named by their 1-based list position) so
            // ExportData can write them back and no data is lost.
            if (upgrades != null)
            {
                for (var i = Definitions.Length; i < upgrades.Count; i++)
                {
                    this._Upgrades.Add(new BlackMarketRowViewModel(i + 1, upgrades[i]));
                }
            }
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame)
        {
            if (saveGame == null)
            {
                return;
            }

            if (saveGame.BlackMarketUpgrades == null)
            {
                saveGame.BlackMarketUpgrades = new List<int>();
            }

            var upgrades = saveGame.BlackMarketUpgrades;

            // Pad the list out to nine entries, then write every row
            // back at its own list position (known rows first, then any
            // unknown extras, in the order they were read).
            while (upgrades.Count < Definitions.Length)
            {
                upgrades.Add(0);
            }

            for (var i = 0; i < this._Upgrades.Count; i++)
            {
                var row = this._Upgrades[i];
                if (row.IsUnknown == true)
                {
                    // Unknown extras live past the nine known slots; grow
                    // the list if a row sits past its end.
                    while (upgrades.Count < row.ListPosition)
                    {
                        upgrades.Add(0);
                    }

                    upgrades[row.ListPosition - 1] = row.Count;
                }
                else
                {
                    upgrades[i] = row.Count;
                }
            }
        }
    }

    // One black market upgrade row. Known rows edit the number of times
    // the upgrade was bought (clamped to its max); unknown rows (a save
    // with extra entries past the nine known ones) are read-only and only
    // exist so the value survives a save.
    internal class BlackMarketRowViewModel : PropertyChangedBase
    {
        private readonly BlackMarketViewModel.SduDefinition _Definition;
        private readonly bool _IsUnknown;
        private readonly int _ListPosition;
        private readonly int _MaxCount;
        private int _Count;

        public BlackMarketRowViewModel(BlackMarketViewModel.SduDefinition definition, int count)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            this._Definition = definition;
            this._IsUnknown = false;
            this._ListPosition = Array.IndexOf(BlackMarketViewModel.Definitions, definition) + 1;
            // A modded save can carry counts past the purchasable
            // max (the infinite-ammo trick does exactly that).
            // Keep the loaded value: the cap only stops raising a
            // normal count past the max, never lowers a modded one.
            this._MaxCount = Math.Max(definition.MaxCount, count);
            this._Count = Math.Max(0, count);
        }

        public BlackMarketRowViewModel(int listPosition, int value)
        {
            this._Definition = null;
            this._IsUnknown = true;
            this._ListPosition = listPosition;
            this._Count = value;
        }

        public string Name
        {
            get
            {
                if (this._IsUnknown == true)
                {
                    return string.Format("unknown upgrade {0}", this._ListPosition);
                }

                return this._Definition.Name;
            }
        }

        internal string AmmoResource
        {
            get { return this._Definition == null ? null : this._Definition.AmmoResource; }
        }

        internal string AmmoPool
        {
            get { return this._Definition == null ? null : this._Definition.AmmoPool; }
        }

        // 1-based position in the save's BlackMarketUpgrades list.
        public int ListPosition
        {
            get { return this._ListPosition; }
        }

        public bool IsUnknown
        {
            get { return this._IsUnknown; }
        }

        public bool IsEditable
        {
            get { return this._IsUnknown == false; }
        }

        public int MaxCount
        {
            get
            {
                if (this._IsUnknown == true)
                {
                    return this._Count;
                }

                return this._MaxCount;
            }
        }

        public int Count
        {
            get { return this._Count; }
            set
            {
                if (this._IsUnknown == true)
                {
                    return;
                }

                var clamped = Math.Max(0, Math.Min(this._MaxCount, value));
                if (this._Count != clamped)
                {
                    this._Count = clamped;
                    this.NotifyOfPropertyChange(nameof(Count));
                    this.NotifyOfPropertyChange(nameof(MaxCapacity));
                    this.NotifyOfPropertyChange(nameof(CapacityText));
                }
            }
        }

        // Current max for this pool: base + increase per upgrade bought.
        public int MaxCapacity
        {
            get
            {
                if (this._IsUnknown == true)
                {
                    return 0;
                }

                return this._Definition.BaseCapacity +
                       this._Definition.IncreasePerUpgrade * this._Count;
            }
        }

        public string CapacityText
        {
            get
            {
                if (this._IsUnknown == true)
                {
                    return "unknown upgrade -- value kept as-is";
                }

                return string.Format(
                    "{0}: {1}",
                    this._Definition.CapacityLabel,
                    this.MaxCapacity);
            }
        }
    }
}
