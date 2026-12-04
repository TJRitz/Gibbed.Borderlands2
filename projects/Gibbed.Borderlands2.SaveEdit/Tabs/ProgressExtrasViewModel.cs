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

// Added 2026-12-03 (TJRitz fork): Progress Extras — challenges,
// raid lockouts, exploration, and mission counters. These lived
// only in the old Raw property grid; now they are readable panels
// with the actions people actually want (clear lockouts, see what
// is left to explore).

using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Linq;
using Caliburn.Micro;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(ProgressExtrasViewModel))]
    internal class ProgressExtrasViewModel : PropertyChangedBase
    {
        private int _NumChallengePrestiges;
        private int _PlotMissionNumber;
        private int _ActiveMissionNumber;
        private string _ExplorationText = string.Empty;

        private WillowTwoPlayerSaveGame _SaveGame;

        public ObservableCollection<string> ChallengeRows { get; } =
            new ObservableCollection<string>();

        public ObservableCollection<string> LockoutRows { get; } =
            new ObservableCollection<string>();

        public ObservableCollection<string> ExploredRows { get; } =
            new ObservableCollection<string>();

        public int NumChallengePrestiges
        {
            get { return this._NumChallengePrestiges; }
            set
            {
                if (this._NumChallengePrestiges != value)
                {
                    this._NumChallengePrestiges = value;
                    this.NotifyOfPropertyChange(nameof(NumChallengePrestiges));
                }
            }
        }

        public int PlotMissionNumber
        {
            get { return this._PlotMissionNumber; }
            set
            {
                if (this._PlotMissionNumber != value)
                {
                    this._PlotMissionNumber = value;
                    this.NotifyOfPropertyChange(nameof(PlotMissionNumber));
                }
            }
        }

        public int ActiveMissionNumber
        {
            get { return this._ActiveMissionNumber; }
            set
            {
                if (this._ActiveMissionNumber != value)
                {
                    this._ActiveMissionNumber = value;
                    this.NotifyOfPropertyChange(nameof(ActiveMissionNumber));
                }
            }
        }

        public string ExplorationText
        {
            get { return this._ExplorationText; }
            private set
            {
                if (this._ExplorationText != value)
                {
                    this._ExplorationText = value;
                    this.NotifyOfPropertyChange(nameof(ExplorationText));
                }
            }
        }

        public void DoClearLockouts()
        {
            if (this._SaveGame == null)
            {
                return;
            }

            this._SaveGame.LockoutList.Clear();
            this.RefreshLockouts();
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame)
        {
            this._SaveGame = saveGame;
            this.NumChallengePrestiges = saveGame.NumChallengePrestiges;
            this.PlotMissionNumber = saveGame.PlotMissionNumber;
            this.ActiveMissionNumber = saveGame.ActiveMissionNumber;

            this.ChallengeRows.Clear();
            foreach (var challenge in saveGame.ChallengeList.OrderBy(c => c.Challenge))
            {
                this.ChallengeRows.Add(challenge.Challenge);
            }

            this.RefreshLockouts();

            this.ExploredRows.Clear();
            foreach (var area in saveGame.FullyExploredAreas.OrderBy(a => a))
            {
                this.ExploredRows.Add(area);
            }

            this.ExplorationText = string.Format(
                "fully explored areas: {0} · discovered world entries: {1} · region game stages: {2} · level-challenge unlocks: {3} · one-off level challenges done: {4}. The lists are read-only here — the Fast Travel panel is where travel points are edited.",
                saveGame.FullyExploredAreas.Count,
                saveGame.WorldDiscoveryList.Count,
                saveGame.RegionGameStages.Count,
                saveGame.LevelChallengeUnlocks.Count,
                saveGame.OneOffLevelChallengeCompletion.Count);
        }

        public void ClearData()
        {
            this._SaveGame = null;
            this.NumChallengePrestiges = 0;
            this.PlotMissionNumber = 0;
            this.ActiveMissionNumber = 0;
            this.ChallengeRows.Clear();
            this.ExploredRows.Clear();
            this.ExplorationText = string.Empty;
            this.RefreshLockouts();
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame)
        {
            saveGame.NumChallengePrestiges = this.NumChallengePrestiges;
            saveGame.PlotMissionNumber = this.PlotMissionNumber;
            saveGame.ActiveMissionNumber = this.ActiveMissionNumber;
        }

        private void RefreshLockouts()
        {
            this.LockoutRows.Clear();
            if (this._SaveGame == null)
            {
                return;
            }

            foreach (var lockout in this._SaveGame.LockoutList.OrderBy(l => l.Lockout))
            {
                this.LockoutRows.Add(string.Format("{0} — locked for {1}s", lockout.Lockout, lockout.Time));
            }

            if (this.LockoutRows.Count == 0)
            {
                this.LockoutRows.Add("no raid lockouts — every boss is available.");
            }
        }
    }
}
