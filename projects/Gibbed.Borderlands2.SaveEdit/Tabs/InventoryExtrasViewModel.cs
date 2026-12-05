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

// Added 2026-12-03 (TJRitz fork): Inventory Extras — item
// mementos and pending mission rewards. Pending rewards are the
// console-transfer trick modders use: an item stored as a
// mission's pending reward is not in the inventory at load time,
// so the game's sanity check never sees it; the game grants it
// when the reward is claimed. Attach moves the selected backpack
// or bank item into a mission's pending rewards (the exact shape
// the game itself writes: a PendingMissionRewards entry with the
// packed serial, mission Complete with NeedsRewards set); Remove
// returns it to the backpack.

using System;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Linq;
using System.Windows;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.FileFormats.Items;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(InventoryExtrasViewModel))]
    internal class InventoryExtrasViewModel : PropertyChangedBase
    {
        private string _MementosText = string.Empty;
        private int _MaxBankSlots;
        private string _SlotDataText = string.Empty;
        private string _StatusText = string.Empty;
        private int _SelectedPlaythroughIndex;
        private PendingMissionRow _SelectedMissionRow;
        private PendingRewardRow _SelectedReward;
        private IBackpackSlot _StagedHybridSlot;
        private string _StagedHybridName;

        private WillowTwoPlayerSaveGame _SaveGame;
        private Platform _Platform;

        [Import(typeof(BackpackViewModel))]
        public BackpackViewModel Backpack { get; set; }

        [Import(typeof(BankViewModel))]
        public BankViewModel Bank { get; set; }

        [Import(typeof(MissionViewModel))]
        public MissionViewModel Mission { get; set; }

        public ObservableCollection<string> PlaythroughNames { get; } =
            new ObservableCollection<string>();

        // Every mission in the game (Terry, 2026-12-04): any
        // mission can carry a pending reward, on any
        // playthrough the save has — started, finished, or
        // never touched. Rows carry their DLC group and the
        // mission's current state on the chosen playthrough.
        public ObservableCollection<PendingMissionRow> MissionRows { get; } =
            new ObservableCollection<PendingMissionRow>();

        public ObservableCollection<PendingRewardRow> RewardRows { get; } =
            new ObservableCollection<PendingRewardRow>();

        public string MementosText
        {
            get { return this._MementosText; }
            private set
            {
                if (this._MementosText != value)
                {
                    this._MementosText = value;
                    this.NotifyOfPropertyChange(nameof(MementosText));
                }
            }
        }

        public int MaxBankSlots
        {
            get { return this._MaxBankSlots; }
            set
            {
                if (this._MaxBankSlots != value)
                {
                    this._MaxBankSlots = value;
                    this.NotifyOfPropertyChange(nameof(MaxBankSlots));
                }
            }
        }

        public string SlotDataText
        {
            get { return this._SlotDataText; }
            private set
            {
                if (this._SlotDataText != value)
                {
                    this._SlotDataText = value;
                    this.NotifyOfPropertyChange(nameof(SlotDataText));
                }
            }
        }

        public string StatusText
        {
            get { return this._StatusText; }
            private set
            {
                if (this._StatusText != value)
                {
                    this._StatusText = value;
                    this.NotifyOfPropertyChange(nameof(StatusText));
                }
            }
        }

        public int SelectedPlaythroughIndex
        {
            get { return this._SelectedPlaythroughIndex; }
            set
            {
                if (this._SelectedPlaythroughIndex != value)
                {
                    this._SelectedPlaythroughIndex = value;
                    this.NotifyOfPropertyChange(nameof(SelectedPlaythroughIndex));
                    this.RefreshMissions();
                }
            }
        }

        public PendingMissionRow SelectedMissionRow
        {
            get { return this._SelectedMissionRow; }
            set
            {
                if (this._SelectedMissionRow != value)
                {
                    this._SelectedMissionRow = value;
                    this.NotifyOfPropertyChange(nameof(SelectedMissionRow));
                }
            }
        }

        // A hybrid build staged from the Hybrid editor: pick a
        // mission and attach it straight in, no backpack round
        // trip. Stays staged after attaching so the same build
        // can go on another mission or mode.
        public bool HasStagedHybrid
        {
            get { return this._StagedHybridSlot != null; }
        }

        public string StagedHybridText
        {
            get
            {
                return this._StagedHybridSlot == null
                    ? string.Empty
                    : "hybrid build staged: " + this._StagedHybridName +
                      " — pick a mission above and attach it.";
            }
        }

        public void StageHybridReward(IBackpackSlot slot, string displayName)
        {
            this._StagedHybridSlot = slot;
            this._StagedHybridName = displayName;
            this.NotifyOfPropertyChange(nameof(HasStagedHybrid));
            this.NotifyOfPropertyChange(nameof(StagedHybridText));
            this.StatusText = "hybrid build staged. Pick a playthrough and a mission, then attach it.";
        }

        public void DoAttachStagedHybrid()
        {
            if (this._StagedHybridSlot == null)
            {
                this.StatusText = "no hybrid build staged — build one in the Hybrid editor first.";
                return;
            }

            var serial = BackpackDataHelper.Encode(this._StagedHybridSlot, this._Platform);
            var isWeapon = this._StagedHybridSlot is BackpackWeapon;
            if (this.AttachSerial(serial, isWeapon, this._StagedHybridName) == true)
            {
                this.StatusText += " The build stays staged — attach it to another mission or mode, or stage a different one.";
            }
        }

        public PendingRewardRow SelectedReward
        {
            get { return this._SelectedReward; }
            set
            {
                if (this._SelectedReward != value)
                {
                    this._SelectedReward = value;
                    this.NotifyOfPropertyChange(nameof(SelectedReward));
                }
            }
        }

        public void DoClearMementos()
        {
            if (this._SaveGame == null)
            {
                return;
            }

            this._SaveGame.WeaponMementos.Clear();
            this._SaveGame.ItemMementos.Clear();
            this.RefreshMementos();
        }

        public void DoAttachBackpackItem()
        {
            var slot = this.Backpack?.SelectedSlot;
            if (slot == null)
            {
                this.StatusText = "select an item in the backpack list first, then attach it.";
                return;
            }

            if (slot is CustomPreservedSlotViewModel)
            {
                this.StatusText = "custom/modded slots stay exactly as stored (Safe Load) — they cannot move into a pending reward.";
                return;
            }

            byte[] serial;
            bool isWeapon;
            if (slot.BackpackSlot is BackpackWeapon weapon)
            {
                serial = BackpackDataHelper.Encode(weapon, this._Platform);
                isWeapon = true;
            }
            else if (slot.BackpackSlot is BackpackItem item)
            {
                serial = BackpackDataHelper.Encode(item, this._Platform);
                isWeapon = false;
            }
            else
            {
                this.StatusText = "that slot cannot be packed into a pending reward.";
                return;
            }

            if (this.AttachSerial(serial, isWeapon, slot.DisplayName) == true)
            {
                this.Backpack.Slots.Remove(slot);
            }
        }

        public void DoAttachBankItem()
        {
            var slot = this.Bank?.SelectedSlot;
            if (slot == null)
            {
                this.StatusText = "select an item in the bank list first, then attach it.";
                return;
            }

            if (slot is CustomPreservedSlotViewModel)
            {
                this.StatusText = "custom/modded slots stay exactly as stored (Safe Load) — they cannot move into a pending reward.";
                return;
            }

            byte[] serial;
            bool isWeapon;
            if (slot.BaseSlot is BaseWeapon weapon)
            {
                serial = BaseDataHelper.Encode(weapon, this._Platform);
                isWeapon = true;
            }
            else if (slot.BaseSlot is BaseItem item)
            {
                serial = BaseDataHelper.Encode(item, this._Platform);
                isWeapon = false;
            }
            else
            {
                this.StatusText = "that slot cannot be packed into a pending reward.";
                return;
            }

            if (this.AttachSerial(serial, isWeapon, slot.DisplayName) == true)
            {
                this.Bank.Slots.Remove(slot);
            }
        }

        public void DoRemoveReward()
        {
            var row = this.SelectedReward;
            if (row == null || this._SaveGame == null)
            {
                this.StatusText = "select a pending reward first.";
                return;
            }

            var playthrough = this._SaveGame.MissionPlaythroughs[row.PlaythroughIndex];
            var entry = playthrough.PendingMissionRewards.FirstOrDefault(p => p.Mission == row.MissionPath);
            if (entry == null)
            {
                this.RefreshRewards();
                return;
            }

            // Return the item to the backpack when it decodes.
            var returned = false;
            try
            {
                if (row.IsWeapon == true && entry.PackedWeaponRewards.Count > row.RewardIndex)
                {
                    var packed = entry.PackedWeaponRewards[row.RewardIndex];
                    var decoded = BackpackDataHelper.Decode(packed.InventorySerialNumber, this._Platform);
                    if (decoded is BackpackWeapon weapon)
                    {
                        this.Backpack.Slots.Add(new BackpackWeaponViewModel(weapon));
                        returned = true;
                    }

                    entry.PackedWeaponRewards.RemoveAt(row.RewardIndex);
                }
                else if (row.IsWeapon == false && entry.PackedItemRewards.Count > row.RewardIndex)
                {
                    var packed = entry.PackedItemRewards[row.RewardIndex];
                    var decoded = BackpackDataHelper.Decode(packed.InventorySerialNumber, this._Platform);
                    if (decoded is BackpackItem item)
                    {
                        this.Backpack.Slots.Add(new BackpackItemViewModel(item));
                        returned = true;
                    }

                    entry.PackedItemRewards.RemoveAt(row.RewardIndex);
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Pending reward removal hit a decode problem.", ex);
            }

            if (entry.PackedWeaponRewards.Count == 0 &&
                entry.PackedItemRewards.Count == 0 &&
                entry.WeaponRewards.Count == 0 &&
                entry.ItemRewards.Count == 0)
            {
                playthrough.PendingMissionRewards.Remove(entry);
            }

            this.StatusText = returned == true
                ? "reward removed — the item is back in your backpack."
                : "reward removed.";
            this.RefreshRewards();
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame, Platform platform)
        {
            this._SaveGame = saveGame;
            this._Platform = platform;

            this.PlaythroughNames.Clear();
            var names = new[] { "Normal", "True Vault Hunter", "Ultimate Vault Hunter" };
            for (var i = 0; i < saveGame.MissionPlaythroughs.Count; i++)
            {
                this.PlaythroughNames.Add(i < names.Length ? names[i] : "Playthrough " + (i + 1));
            }

            this._SelectedPlaythroughIndex = 0;
            this.NotifyOfPropertyChange(nameof(SelectedPlaythroughIndex));
            this.RefreshMissions();
            this.RefreshRewards();
            this.RefreshMementos();
            this.MaxBankSlots = saveGame.MaxBankSlots;
            this.SlotDataText = string.Format(
                "inventory slot bookkeeping: slot max {0}, weapon-ready max {1}, quick slots flourished {2} (preserved exactly as stored).",
                saveGame.InventorySlotData.InventorySlotMax,
                saveGame.InventorySlotData.WeaponReadyMax,
                saveGame.InventorySlotData.NumQuickSlotsFlourished);
        }

        public void ClearData()
        {
            this._SaveGame = null;
            this.PlaythroughNames.Clear();
            this._SelectedPlaythroughIndex = 0;
            this.NotifyOfPropertyChange(nameof(SelectedPlaythroughIndex));
            this.RefreshMissions();
            this.RefreshRewards();
            this.RefreshMementos();
            this.MaxBankSlots = 0;
            this.SlotDataText = string.Empty;
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame)
        {
            saveGame.MaxBankSlots = this.MaxBankSlots;
        }

        private bool AttachSerial(byte[] serial, bool isWeapon, string displayName)
        {
            if (this._SaveGame == null ||
                this.SelectedMissionRow == null ||
                this.SelectedPlaythroughIndex < 0 ||
                this.SelectedPlaythroughIndex >= this._SaveGame.MissionPlaythroughs.Count)
            {
                this.StatusText = "pick a playthrough and a mission first.";
                return false;
            }

            var missionPath = this.SelectedMissionRow.Code;
            var playthrough = this._SaveGame.MissionPlaythroughs[this.SelectedPlaythroughIndex];

            var entry = playthrough.PendingMissionRewards.FirstOrDefault(p => p.Mission == missionPath);
            if (entry == null)
            {
                entry = new PendingMissionRewards
                {
                    Mission = missionPath,
                    IsFromDLC = this.SelectedMissionRow.IsFromDLC,
                    DLCPackageId = this.SelectedMissionRow.DLCPackageId,
                };
                playthrough.PendingMissionRewards.Add(entry);
            }

            if (isWeapon == true)
            {
                entry.PackedWeaponRewards.Add(new PackedWeaponDataOptional
                {
                    InventorySerialNumber = serial,
                });
            }
            else
            {
                entry.PackedItemRewards.Add(new PackedItemDataOptional
                {
                    InventorySerialNumber = serial,
                    Quantity = 1,
                });
            }

            // The state the game grants from: mission complete with
            // rewards still owed — added to the playthrough first
            // when the character never started it. Marked through
            // the Missions tab's row copy so its export writes the
            // state back.
            if (this.Mission == null ||
                this.Mission.EnsureMissionRewardOwed(this.SelectedPlaythroughIndex, missionPath) == false)
            {
                var missionData = playthrough.MissionData.FirstOrDefault(m => m.Mission == missionPath);
                if (missionData == null)
                {
                    missionData = new MissionData
                    {
                        Mission = missionPath,
                        IsFromDLC = this.SelectedMissionRow.IsFromDLC,
                        DLCPackageId = this.SelectedMissionRow.DLCPackageId,
                    };
                    playthrough.MissionData.Add(missionData);
                }

                missionData.Status = Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave.MissionStatus.Complete;
                missionData.NeedsRewards = true;
            }

            this.StatusText = string.Format(
                "{0} is now a pending reward on {1}. Save, load the save in game, and claim the mission's reward — the game hands the item over itself.",
                displayName, this.SelectedMissionRow.Name);
            this.RefreshRewards();
            this.RefreshMissions();
            return true;
        }

        private void RefreshMissions()
        {
            var keepCode = this._SelectedMissionRow?.Code;
            this.MissionRows.Clear();
            this._SelectedMissionRow = null;
            if (this._SaveGame == null ||
                this.SelectedPlaythroughIndex < 0 ||
                this.SelectedPlaythroughIndex >= this._SaveGame.MissionPlaythroughs.Count ||
                this.Mission == null)
            {
                this.NotifyOfPropertyChange(nameof(SelectedMissionRow));
                return;
            }

            var playthrough = this._SaveGame.MissionPlaythroughs[this.SelectedPlaythroughIndex];
            foreach (var entry in this.Mission.GetMissionCatalog())
            {
                var data = playthrough.MissionData.FirstOrDefault(m => m.Mission == entry.Code);
                var status = data == null
                    ? "not started"
                    : data.NeedsRewards == true
                        ? "complete — reward owed"
                        : data.Status.ToString().ToLowerInvariant();
                this.MissionRows.Add(new PendingMissionRow
                {
                    Code = entry.Code,
                    Name = entry.Name,
                    Group = entry.Group,
                    IsFromDLC = entry.IsFromDLC,
                    DLCPackageId = entry.DLCPackageId,
                    StatusText = status,
                });
            }

            this._SelectedMissionRow = this.MissionRows.FirstOrDefault(r => r.Code == keepCode) ??
                this.MissionRows.FirstOrDefault();
            this.NotifyOfPropertyChange(nameof(SelectedMissionRow));
        }

        public void RefreshRewardsForTest()
        {
            this.RefreshRewards();
        }

        private void RefreshRewards()
        {
            this.RewardRows.Clear();
            if (this._SaveGame == null)
            {
                return;
            }

            for (var i = 0; i < this._SaveGame.MissionPlaythroughs.Count; i++)
            {
                var playthrough = this._SaveGame.MissionPlaythroughs[i];
                foreach (var entry in playthrough.PendingMissionRewards)
                {
                    for (var w = 0; w < entry.PackedWeaponRewards.Count; w++)
                    {
                        this.RewardRows.Add(new PendingRewardRow
                        {
                            PlaythroughIndex = i,
                            MissionPath = entry.Mission,
                            RewardIndex = w,
                            IsWeapon = true,
                            Text = string.Format("PT{0} · {1} · weapon reward #{2}", i + 1, entry.Mission, w + 1),
                        });
                    }

                    for (var it = 0; it < entry.PackedItemRewards.Count; it++)
                    {
                        this.RewardRows.Add(new PendingRewardRow
                        {
                            PlaythroughIndex = i,
                            MissionPath = entry.Mission,
                            RewardIndex = it,
                            IsWeapon = false,
                            Text = string.Format("PT{0} · {1} · item reward #{2}", i + 1, entry.Mission, it + 1),
                        });
                    }
                }
            }
        }

        private void RefreshMementos()
        {
            if (this._SaveGame == null)
            {
                this.MementosText = string.Empty;
                return;
            }

            this.MementosText = string.Format(
                "item mementos on record: {0} weapons, {1} items (the game's pickup history). Clearing them is cosmetic.",
                this._SaveGame.WeaponMementos.Count,
                this._SaveGame.ItemMementos.Count);
        }

        internal class PendingMissionRow
        {
            public string Code { get; set; }
            public string Name { get; set; }
            public string Group { get; set; }
            public bool IsFromDLC { get; set; }
            public int DLCPackageId { get; set; }
            public string StatusText { get; set; }
        }

        internal class PendingRewardRow
        {
            public int PlaythroughIndex { get; set; }
            public string MissionPath { get; set; }
            public int RewardIndex { get; set; }
            public bool IsWeapon { get; set; }
            public string Text { get; set; }
        }
    }
}
