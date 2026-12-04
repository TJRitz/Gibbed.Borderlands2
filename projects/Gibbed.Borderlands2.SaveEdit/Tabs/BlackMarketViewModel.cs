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
//
// Ammo amounts (added 2026-12-02): each ammo row also edits how much
// ammo the save holds in that pool (the ResourceData amount -- what
// Gibbed's resources list showed, folded into this tab since the
// pools and their upgrades belong together). Amounts may exceed the
// pool's normal max; each pool shows a safe max (the most it can
// hold without the game zeroing it -- see SduDefinition.SafeSduCount)
// and warns in plain words past it, but never blocks.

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

            // The most upgrades this pool can carry without
            // breaking the game, and the ammo amount that
            // goes with it. The game works a pool's max out
            // as base + upgrades x increase, and that max
            // has to fit in a signed 32-bit integer: past
            // 2,147,483,647 the max wraps negative and the
            // pool drops to 0 (you lose the ammo and can't
            // pick more up). So the safe upgrade count is
            // the largest one whose max still fits, and
            // the safe amount is that max. This matches
            // the community math (Se7enSins "How to
            // Increase Ammo Capacity"): their PC-safe
            // values (999999 upgrades, 99,999,999 ammo)
            // sit far under this ceiling and work, their
            // console "unlimited" values (999999999
            // upgrades, max ~1.4e11) zero the pools on
            // PC, and reported working PS4 amounts around
            // 1.4e9 sit under the ceiling too.
            public int SafeSduCount
            {
                get
                {
                    if (this.AmmoResource == null)
                    {
                        return this.MaxCount;
                    }

                    return (int)((2147483647L - this.BaseCapacity) / this.IncreasePerUpgrade);
                }
            }

            public long SafeMaxAmount
            {
                get
                {
                    return (long)this.BaseCapacity +
                           (long)this.IncreasePerUpgrade * this.SafeSduCount;
                }
            }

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
                if (row.IsEditable == true && row.Count < row.LegitMaxCount)
                {
                    row.Count = row.LegitMaxCount;
                }
            }
        }

        // Puts every ammo pool at its safe max: the most
        // upgrades the game can hold without zeroing the
        // pool, filled to that max. Backpack and bank are
        // left alone (the game sanity-checks those).
        public void DoSafeMaxAll()
        {
            if (this._ResourceData == null)
            {
                this._FillAmmoStatusText = "open a save first.";
                this.NotifyOfPropertyChange(nameof(FillAmmoStatusText));
                return;
            }

            int done = 0;
            foreach (var row in this._Upgrades)
            {
                if (row.HasAmountField == true && row.IsUnknownResource == false)
                {
                    row.DoSafeMax();
                    done++;
                }
            }

            this._FillAmmoStatusText = string.Format(
                "{0} ammo pool(s) set to their safe max — the most they can hold without the game zeroing them. save to keep it.",
                done);
            this.NotifyOfPropertyChange(nameof(FillAmmoStatusText));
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
                        Amount = (float)row.MaxCapacity,
                        UpgradeLevel = Math.Min(row.Count, 6),
                    };
                    this._ResourceData.Add(entry);
                    row.AttachEntry(entry);
                    added++;
                }
                else if (entry.Amount < row.MaxCapacity)
                {
                    entry.Amount = (float)row.MaxCapacity;
                    filled++;
                }
                else
                {
                    alreadyFull++;
                }

                row.RefreshAmount();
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
            if (saveGame != null && this._ResourceData == null)
            {
                this._ResourceData = new List<ResourceData>();
                saveGame.ResourceData = this._ResourceData;
            }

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

                var row = new BlackMarketRowViewModel(Definitions[i], count, this._ResourceData);
                row.AttachEntry(FindEntry(Definitions[i].AmmoResource));
                this._Upgrades.Add(row);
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

            // Resource entries the definitions don't know (modded
            // saves can carry extra pools): show them with an
            // editable amount so nothing in the save is hidden
            // or lost, the way Gibbed's resources list indexed
            // whatever the save carried.
            if (this._ResourceData != null)
            {
                foreach (var entry in this._ResourceData)
                {
                    if (entry == null || IsKnownResource(entry.Resource) == true)
                    {
                        continue;
                    }

                    this._Upgrades.Add(new BlackMarketRowViewModel(entry, this._ResourceData));
                }
            }
        }

        private ResourceData FindEntry(string resource)
        {
            if (resource == null || this._ResourceData == null)
            {
                return null;
            }

            foreach (var candidate in this._ResourceData)
            {
                if (candidate != null &&
                    string.Equals(candidate.Resource, resource, StringComparison.Ordinal) == true)
                {
                    return candidate;
                }
            }

            return null;
        }

        private static bool IsKnownResource(string resource)
        {
            if (resource == null)
            {
                return false;
            }

            foreach (var definition in Definitions)
            {
                if (string.Equals(definition.AmmoResource, resource, StringComparison.Ordinal) == true)
                {
                    return true;
                }
            }

            return false;
        }

        public void ClearData()
        {
            // ImportData(null) is the designed empty state.
            this.ImportData(null);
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
                if (row.IsUnknownResource == true)
                {
                    // Resource-only rows hold no upgrade slot;
                    // their amounts already live on the save's
                    // ResourceData entries.
                    continue;
                }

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
                    upgrades[row.ListPosition - 1] = row.Count;
                }
            }
        }
        // Currency (folded in 2026-12-03, Terry's consolidation: one
        // Black Market tab carries SDUs, ammo, and currencies — the
        // separate Currency and Resources tabs are gone). These
        // forward to the Currency On Hand view model, which owns
        // the save fields; this tab owns no currency data itself.
        public const int StockMaxCredits = 99999999;
        public const int StockMaxEridium = 500;
        public const int StockMaxTokens = 999;

        private CurrencyOnHandViewModel _Currency;

        [Import(typeof(CurrencyOnHandViewModel))]
        public CurrencyOnHandViewModel Currency
        {
            get { return this._Currency; }
            set
            {
                if (this._Currency != value)
                {
                    if (this._Currency != null)
                    {
                        ((PropertyChangedBase)this._Currency).PropertyChanged -=
                            this.OnCurrencyPropertyChanged;
                    }

                    this._Currency = value;

                    if (this._Currency != null)
                    {
                        ((PropertyChangedBase)this._Currency).PropertyChanged +=
                            this.OnCurrencyPropertyChanged;
                    }

                    this.NotifyCurrencyChanged();
                }
            }
        }

        public int Credits
        {
            get { return this._Currency == null ? 0 : this._Currency.Credits; }
            set
            {
                if (this._Currency != null)
                {
                    this._Currency.Credits = value;
                }
            }
        }

        public string EridiumLabel
        {
            get { return this._Currency == null ? "Eridium:" : this._Currency.EridiumLabel; }
        }

        public int Eridium
        {
            get { return this._Currency == null ? 0 : this._Currency.Eridium; }
            set
            {
                if (this._Currency != null)
                {
                    this._Currency.Eridium = value;
                }
            }
        }

        public bool ShowBl2Currencies
        {
            get { return this._Currency != null && this._Currency.ShowBl2Currencies; }
        }

        public int SeraphCrystals
        {
            get { return this._Currency == null ? 0 : this._Currency.SeraphCrystals; }
            set
            {
                if (this._Currency != null)
                {
                    this._Currency.SeraphCrystals = value;
                }
            }
        }

        public int TorgueTokens
        {
            get { return this._Currency == null ? 0 : this._Currency.TorgueTokens; }
            set
            {
                if (this._Currency != null)
                {
                    this._Currency.TorgueTokens = value;
                }
            }
        }

        public void DoMaxCredits()
        {
            this.Credits = StockMaxCredits;
        }

        public void DoMaxEridium()
        {
            this.Eridium = StockMaxEridium;
        }

        public void DoMaxSeraph()
        {
            this.SeraphCrystals = StockMaxTokens;
        }

        public void DoMaxTorgue()
        {
            this.TorgueTokens = StockMaxTokens;
        }

        private void OnCurrencyPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            this.NotifyCurrencyChanged();
        }

        private void NotifyCurrencyChanged()
        {
            this.NotifyOfPropertyChange(nameof(Credits));
            this.NotifyOfPropertyChange(nameof(Eridium));
            this.NotifyOfPropertyChange(nameof(EridiumLabel));
            this.NotifyOfPropertyChange(nameof(ShowBl2Currencies));
            this.NotifyOfPropertyChange(nameof(SeraphCrystals));
            this.NotifyOfPropertyChange(nameof(TorgueTokens));
        }
    }

    // One black market upgrade row. Known rows edit the number of times
    // the upgrade was bought and, for ammo pools, how much ammo the
    // save currently holds in that pool (the ResourceData amount --
    // Gibbed's resources list, folded into this tab). Amounts may go
    // past the pool's normal max; the row warns but never blocks.
    // Unknown rows come in two kinds: extra BlackMarketUpgrades
    // entries past the known ones (read-only, kept so the value
    // survives a save), and ResourceData entries no definition
    // knows (amount editable, everything else kept as-is).
    internal class BlackMarketRowViewModel : PropertyChangedBase
    {
        private readonly BlackMarketViewModel.SduDefinition _Definition;
        private readonly bool _IsUnknown;
        private readonly bool _IsUnknownResource;
        private readonly int _ListPosition;
        private readonly int _MaxCount;
        private readonly List<ResourceData> _ResourceData;
        private ResourceData _Entry;
        private int _Count;

        public BlackMarketRowViewModel(
            BlackMarketViewModel.SduDefinition definition, int count, List<ResourceData> resourceData)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            this._Definition = definition;
            this._IsUnknown = false;
            this._IsUnknownResource = false;
            this._ResourceData = resourceData;
            this._ListPosition = Array.IndexOf(BlackMarketViewModel.Definitions, definition) + 1;
            // A modded save can carry counts past the purchasable
            // max (the infinite-ammo trick does exactly that).
            // Keep the loaded value: the cap only stops raising a
            // normal count past the safe max, never lowers a
            // modded one. Ammo pools may be raised as far as
            // their safe upgrade count; backpack and bank stop
            // at the purchasable max (the game sanity-checks
            // those two).
            this._MaxCount = Math.Max(definition.SafeSduCount, count);
            this._Count = Math.Max(0, count);
        }

        public BlackMarketRowViewModel(int listPosition, int value)
        {
            this._Definition = null;
            this._IsUnknown = true;
            this._IsUnknownResource = false;
            this._ListPosition = listPosition;
            this._Count = value;
        }

        public BlackMarketRowViewModel(ResourceData entry, List<ResourceData> resourceData)
        {
            this._Definition = null;
            this._IsUnknown = false;
            this._IsUnknownResource = true;
            this._ResourceData = resourceData;
            this._Entry = entry;
        }

        // Links the row to its ResourceData entry (null when
        // the save has no entry for this pool yet).
        internal void AttachEntry(ResourceData entry)
        {
            this._Entry = entry;
            this.RefreshAmount();
        }

        // Re-reads the amount after something else (fill all
        // ammo) changed the entry behind the row's back.
        internal void RefreshAmount()
        {
            this.NotifyOfPropertyChange(nameof(Amount));
            this.NotifyOfPropertyChange(nameof(AmountNoteText));
            this.NotifyOfPropertyChange(nameof(HasEntry));
        }

        public string Name
        {
            get
            {
                if (this._IsUnknown == true)
                {
                    return string.Format("unknown upgrade {0}", this._ListPosition);
                }

                if (this._IsUnknownResource == true)
                {
                    var resource = this._Entry == null ? null : this._Entry.Resource;
                    if (string.IsNullOrEmpty(resource) == true)
                    {
                        return "unknown resource";
                    }

                    var dot = resource.LastIndexOf('.');
                    return dot >= 0 && dot + 1 < resource.Length
                        ? resource.Substring(dot + 1)
                        : resource;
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

        public bool IsUnknownResource
        {
            get { return this._IsUnknownResource; }
        }

        public bool IsEditable
        {
            get { return this._IsUnknown == false && this._IsUnknownResource == false; }
        }

        // The SDU count field shows on known rows only.
        public bool ShowSduField
        {
            get { return this._IsUnknownResource == false; }
        }

        // The amount field shows on ammo pools and on
        // unknown resource rows.
        public bool HasAmountField
        {
            get
            {
                return this._IsUnknownResource == true ||
                       (this._Definition != null && this._Definition.AmmoResource != null);
            }
        }

        public bool HasEntry
        {
            get { return this._Entry != null; }
        }

        // The per-pool safe-max button shows on known
        // ammo pools only.
        public bool ShowSafeMaxButton
        {
            get { return this.HasAmountField == true && this._IsUnknownResource == false; }
        }

        // The most times this upgrade can be bought in
        // game. "max all" uses this; the count field
        // itself may go higher (see MaxCount).
        public int LegitMaxCount
        {
            get
            {
                if (this._Definition == null)
                {
                    return this._Count;
                }

                return this._Definition.MaxCount;
            }
        }

        public int MaxCount
        {
            get
            {
                if (this._IsUnknown == true || this._IsUnknownResource == true)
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
                if (this._IsUnknown == true || this._IsUnknownResource == true)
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
                    this.NotifyOfPropertyChange(nameof(AmountNoteText));
                }
            }
        }

        // Current max for this pool: base + increase per upgrade bought.
        // Long math: a modded count in the hundreds of millions
        // would overflow a 32-bit product.
        public long MaxCapacity
        {
            get
            {
                if (this._IsUnknown == true || this._IsUnknownResource == true)
                {
                    return 0;
                }

                return (long)this._Definition.BaseCapacity +
                       (long)this._Definition.IncreasePerUpgrade * this._Count;
            }
        }

        // The most ammo this pool can hold without the
        // game zeroing it (see SduDefinition.SafeSduCount).
        public long SafeMaxAmount
        {
            get
            {
                if (this._Definition == null)
                {
                    return 0;
                }

                return this._Definition.SafeMaxAmount;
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

                if (this._IsUnknownResource == true)
                {
                    return "unknown resource -- amount editable, everything else kept as-is";
                }

                var text = string.Format(
                    "{0}: {1}",
                    this._Definition.CapacityLabel,
                    this.MaxCapacity);
                if (this.HasAmountField == true)
                {
                    text += string.Format("  ·  safe max: {0}", this.SafeMaxAmount);
                }

                return text;
            }
        }

        // How much ammo the save holds in this pool right
        // now. Editing writes straight to the save's
        // ResourceData entry (created on first edit when
        // the save has none yet), so the value lands on
        // save like any other. Amounts past the pool's
        // max are allowed -- the note under the row says
        // what the game will do with them.
        public double Amount
        {
            get
            {
                return this._Entry == null ? 0 : this._Entry.Amount;
            }
            set
            {
                if (this.HasAmountField == false)
                {
                    return;
                }

                if (double.IsNaN(value) == true)
                {
                    return;
                }

                var amount = Math.Round(Math.Max(0, Math.Min(value, float.MaxValue)));
                if (this._Entry == null)
                {
                    if (this._ResourceData == null || amount <= 0)
                    {
                        return;
                    }

                    this._Entry = new ResourceData()
                    {
                        Resource = this.AmmoResource,
                        Pool = this.AmmoPool,
                        Amount = (float)amount,
                        UpgradeLevel = Math.Min(this._Count, 6),
                    };
                    this._ResourceData.Add(this._Entry);
                }
                else
                {
                    this._Entry.Amount = (float)amount;
                }

                this.RefreshAmount();
            }
        }

        // Sets this pool to its safe max: upgrades raised
        // to the safe count and the amount filled to
        // match, so the ammo actually holds in game.
        public void DoSafeMax()
        {
            if (this._Definition == null || this._Definition.AmmoResource == null)
            {
                return;
            }

            this._Count = this._Definition.SafeSduCount;
            this.NotifyOfPropertyChange(nameof(Count));
            this.NotifyOfPropertyChange(nameof(MaxCapacity));
            this.NotifyOfPropertyChange(nameof(CapacityText));

            if (this._Entry == null)
            {
                if (this._ResourceData == null)
                {
                    return;
                }

                this._Entry = new ResourceData()
                {
                    Resource = this.AmmoResource,
                    Pool = this.AmmoPool,
                    Amount = (float)this.SafeMaxAmount,
                    UpgradeLevel = 6,
                };
                this._ResourceData.Add(this._Entry);
            }
            else
            {
                this._Entry.Amount = (float)this.SafeMaxAmount;
                this._Entry.UpgradeLevel = 6;
            }

            this.RefreshAmount();
        }

        // Plain-words warning under the row. Warn-only:
        // nothing here ever blocks an edit or a save.
        public string AmountNoteText
        {
            get
            {
                if (this.HasAmountField == false || this._IsUnknownResource == true)
                {
                    return "";
                }

                if (this._Count > this._Definition.SafeSduCount)
                {
                    return "upgrades above the safe max -- the game can zero this ammo out";
                }

                if (this._Entry == null)
                {
                    return "not in this save yet -- set an amount to add it";
                }

                if (this._Entry.Amount > this.SafeMaxAmount)
                {
                    return "above the safe max -- the game can zero this ammo out";
                }

                if (this._Entry.Amount > this.MaxCapacity)
                {
                    return string.Format(
                        "above your current max ({0}) -- the game will trim it back on load; raise the upgrades or use safe max to keep it",
                        this.MaxCapacity);
                }

                return "";
            }
        }

    }
}
