// Borderlands 3 Progress panel (2026-12-18): playthrough
// state, mission and challenge counts, and Mayhem per
// playthrough. Mayhem is stored per playthrough in the save;
// both playthroughs get their own box, and setting the True
// Vault Hunter Mode value on a Normal-only save adds that
// playthrough's game-state entry the same way the game does.

using System;
using TJ.Borderlands.GameInfo.Oak;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(OakProgressViewModel))]
    internal class OakProgressViewModel : TjPropertyChangedBase
    {
        private string _SummaryText = "No Save Open";
        private int _LastPlaythroughIndex;
        private int _PlaythroughsCompleted;
        private int _MayhemNormal;
        private int _MayhemTrueVaultHunter;
        private string _MayhemSeedText = string.Empty;

        public string SummaryText
        {
            get { return this._SummaryText; }
            private set
            {
                if (this._SummaryText != value)
                {
                    this._SummaryText = value;
                    this.NotifyOfPropertyChange(nameof(SummaryText));
                }
            }
        }

        public string LastPlaythroughText
        {
            get
            {
                return "Last Played: " +
                       OakData.PlaythroughDisplayName(this._LastPlaythroughIndex);
            }
        }

        public int PlaythroughsCompleted
        {
            get { return this._PlaythroughsCompleted; }
            set
            {
                var clamped = Math.Max(0, Math.Min(2, value));
                if (this._PlaythroughsCompleted != clamped)
                {
                    this._PlaythroughsCompleted = clamped;
                    this.NotifyOfPropertyChange(nameof(PlaythroughsCompleted));
                }
            }
        }

        // Mayhem runs 0 (off) through 11.
        public int MayhemNormal
        {
            get { return this._MayhemNormal; }
            set
            {
                var clamped = Math.Max(0, Math.Min(11, value));
                if (this._MayhemNormal != clamped)
                {
                    this._MayhemNormal = clamped;
                    this.NotifyOfPropertyChange(nameof(MayhemNormal));
                }
            }
        }

        public int MayhemTrueVaultHunter
        {
            get { return this._MayhemTrueVaultHunter; }
            set
            {
                var clamped = Math.Max(0, Math.Min(11, value));
                if (this._MayhemTrueVaultHunter != clamped)
                {
                    this._MayhemTrueVaultHunter = clamped;
                    this.NotifyOfPropertyChange(nameof(MayhemTrueVaultHunter));
                }
            }
        }

        public string MayhemSeedText
        {
            get { return this._MayhemSeedText; }
            private set
            {
                if (this._MayhemSeedText != value)
                {
                    this._MayhemSeedText = value;
                    this.NotifyOfPropertyChange(nameof(MayhemSeedText));
                }
            }
        }

        public void ImportData(OakSaveFile save)
        {
            this._LastPlaythroughIndex = save.LastPlaythroughIndex;
            this.NotifyOfPropertyChange(nameof(LastPlaythroughText));
            this.PlaythroughsCompleted = save.PlaythroughsCompleted;
            this.MayhemNormal = save.GetMayhemLevel(0);
            this.MayhemTrueVaultHunter = save.GetMayhemLevel(1);
            this.MayhemSeedText =
                "Mayhem Modifier Seed: Normal " + save.GetMayhemSeed(0) +
                " · True Vault Hunter Mode " + save.GetMayhemSeed(1) +
                " (The Seed Picks The Modifiers; It Is Preserved As Stored)";
            this.SummaryText =
                save.CompletedMissionCount + " Of " + save.MissionCount +
                " Mission(s) Completed · " + save.ChallengeCount +
                " Challenge Record(s) Tracked";
        }

        public void ExportData(OakSaveFile save)
        {
            save.PlaythroughsCompleted = this._PlaythroughsCompleted;

            // Only touch a playthrough's Mayhem entry when the
            // value actually changes, so an untouched save
            // stays byte-identical and a Normal-only save does
            // not grow a second entry by accident.
            if (save.GetMayhemLevel(0) != this._MayhemNormal)
            {
                save.SetMayhemLevel(0, this._MayhemNormal);
            }

            if (save.GetMayhemLevel(1) != this._MayhemTrueVaultHunter)
            {
                save.SetMayhemLevel(1, this._MayhemTrueVaultHunter);
            }
        }

        public void ClearData()
        {
            this.SummaryText = "No Save Open";
            this._LastPlaythroughIndex = 0;
            this.NotifyOfPropertyChange(nameof(LastPlaythroughText));
            this.PlaythroughsCompleted = 0;
            this.MayhemNormal = 0;
            this.MayhemTrueVaultHunter = 0;
            this.MayhemSeedText = string.Empty;
        }
    }
}
