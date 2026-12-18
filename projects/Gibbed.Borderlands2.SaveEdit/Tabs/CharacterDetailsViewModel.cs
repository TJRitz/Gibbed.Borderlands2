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

// Added 2026-12-03 (TJRitz fork): Character Details — the readable
// home for the character-level fields the old Raw tab exposed as a
// property grid (playtime, dates, playthrough counters, toggles,
// save identity, and the leftover internals with clear buttons).

using System;
using System.ComponentModel.Composition;
using System.Text;
using Caliburn.Micro;
using TJ.Borderlands.SaveFormats.WillowTwo;
using Gibbed.Borderlands2.GameInfo;
using TJ.Borderlands.SaveFormats.WillowTwo.Models;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(CharacterDetailsViewModel))]
    internal class CharacterDetailsViewModel : PropertyChangedBase
    {
        private int _TotalPlayTime;
        private string _LastSavedDate = string.Empty;
        private int _PlaythroughsCompleted;
        private int _LastPlaythroughNumber;
        private bool _ShowNewPlaythroughNotification;
        private bool _IsBadassModeSaveGame;
        private bool _AwesomeSkillDisabled;
        private bool _ReceivedDefaultWeapon;
        private int _SaveGameId;
        private string _SaveGuid = string.Empty;
        private int _NumGoldenKeysNotified;
        private int _PlayerHasPlayedInPlaythroughThree = -1;
        private int _LastOverpowerChoice = -1;
        private int _VehicleSteeringMode = -1;
        private string _InternalsText = string.Empty;
        private string _StatsText = string.Empty;

        private WillowTwoPlayerSaveGame _SaveGame;

        public int TotalPlayTime
        {
            get { return this._TotalPlayTime; }
            set
            {
                if (this._TotalPlayTime != value)
                {
                    this._TotalPlayTime = value;
                    this.NotifyOfPropertyChange(nameof(TotalPlayTime));
                    this.NotifyOfPropertyChange(nameof(PlayTimeText));
                }
            }
        }

        public string PlayTimeText
        {
            get
            {
                var span = TimeSpan.FromSeconds(Math.Max(0, this._TotalPlayTime));
                return string.Format(
                    "{0} days, {1} hours, {2} minutes, {3} seconds",
                    span.Days, span.Hours, span.Minutes, span.Seconds);
            }
        }

        public string LastSavedDate
        {
            get { return this._LastSavedDate; }
            set
            {
                if (this._LastSavedDate != value)
                {
                    this._LastSavedDate = value;
                    this.NotifyOfPropertyChange(nameof(LastSavedDate));
                }
            }
        }

        public int PlaythroughsCompleted
        {
            get { return this._PlaythroughsCompleted; }
            set
            {
                if (this._PlaythroughsCompleted != value)
                {
                    this._PlaythroughsCompleted = value;
                    this.NotifyOfPropertyChange(nameof(PlaythroughsCompleted));
                }
            }
        }

        public int LastPlaythroughNumber
        {
            get { return this._LastPlaythroughNumber; }
            set
            {
                if (this._LastPlaythroughNumber != value)
                {
                    this._LastPlaythroughNumber = value;
                    this.NotifyOfPropertyChange(nameof(LastPlaythroughNumber));
                }
            }
        }

        public bool ShowNewPlaythroughNotification
        {
            get { return this._ShowNewPlaythroughNotification; }
            set
            {
                if (this._ShowNewPlaythroughNotification != value)
                {
                    this._ShowNewPlaythroughNotification = value;
                    this.NotifyOfPropertyChange(nameof(ShowNewPlaythroughNotification));
                }
            }
        }

        public bool IsBadassModeSaveGame
        {
            get { return this._IsBadassModeSaveGame; }
            set
            {
                if (this._IsBadassModeSaveGame != value)
                {
                    this._IsBadassModeSaveGame = value;
                    this.NotifyOfPropertyChange(nameof(IsBadassModeSaveGame));
                }
            }
        }

        public bool AwesomeSkillDisabled
        {
            get { return this._AwesomeSkillDisabled; }
            set
            {
                if (this._AwesomeSkillDisabled != value)
                {
                    this._AwesomeSkillDisabled = value;
                    this.NotifyOfPropertyChange(nameof(AwesomeSkillDisabled));
                }
            }
        }

        public bool ReceivedDefaultWeapon
        {
            get { return this._ReceivedDefaultWeapon; }
            set
            {
                if (this._ReceivedDefaultWeapon != value)
                {
                    this._ReceivedDefaultWeapon = value;
                    this.NotifyOfPropertyChange(nameof(ReceivedDefaultWeapon));
                }
            }
        }

        public int SaveGameId
        {
            get { return this._SaveGameId; }
            set
            {
                if (this._SaveGameId != value)
                {
                    this._SaveGameId = value;
                    this.NotifyOfPropertyChange(nameof(SaveGameId));
                }
            }
        }

        public string SaveGuid
        {
            get { return this._SaveGuid; }
            set
            {
                if (this._SaveGuid != value)
                {
                    this._SaveGuid = value;
                    this.NotifyOfPropertyChange(nameof(SaveGuid));
                }
            }
        }

        public int NumGoldenKeysNotified
        {
            get { return this._NumGoldenKeysNotified; }
            set
            {
                if (this._NumGoldenKeysNotified != value)
                {
                    this._NumGoldenKeysNotified = value;
                    this.NotifyOfPropertyChange(nameof(NumGoldenKeysNotified));
                }
            }
        }

        // Nullable in the save: -1 means "not set" and exports
        // back as unset.
        public int PlayerHasPlayedInPlaythroughThree
        {
            get { return this._PlayerHasPlayedInPlaythroughThree; }
            set
            {
                if (this._PlayerHasPlayedInPlaythroughThree != value)
                {
                    this._PlayerHasPlayedInPlaythroughThree = value;
                    this.NotifyOfPropertyChange(nameof(PlayerHasPlayedInPlaythroughThree));
                }
            }
        }

        public int LastOverpowerChoice
        {
            get { return this._LastOverpowerChoice; }
            set
            {
                if (this._LastOverpowerChoice != value)
                {
                    this._LastOverpowerChoice = value;
                    this.NotifyOfPropertyChange(nameof(LastOverpowerChoice));
                }
            }
        }

        public int VehicleSteeringMode
        {
            get { return this._VehicleSteeringMode; }
            set
            {
                if (this._VehicleSteeringMode != value)
                {
                    this._VehicleSteeringMode = value;
                    this.NotifyOfPropertyChange(nameof(VehicleSteeringMode));
                }
            }
        }

        public string InternalsText
        {
            get { return this._InternalsText; }
            private set
            {
                if (this._InternalsText != value)
                {
                    this._InternalsText = value;
                    this.NotifyOfPropertyChange(nameof(InternalsText));
                }
            }
        }

        public string StatsText
        {
            get { return this._StatsText; }
            private set
            {
                if (this._StatsText != value)
                {
                    this._StatsText = value;
                    this.NotifyOfPropertyChange(nameof(StatsText));
                }
            }
        }

        public void DoRegenerateGuid()
        {
            this.SaveGuid = System.Guid.NewGuid().ToString();
        }

        public void DoClearInternals()
        {
            if (this._SaveGame == null)
            {
                return;
            }

            this._SaveGame.UsedMarketingCodes.Clear();
            this._SaveGame.MarketingCodesNeedingNotification.Clear();
            this._SaveGame.QueuedTrainingMessages.Clear();
            this.RefreshInternalsText();
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame, Gibbed.Borderlands2.GameInfo.Platform platform)
        {
            this._SaveGame = saveGame;
            this.TotalPlayTime = saveGame.TotalPlayTime;
            this.LastSavedDate = saveGame.LastSavedDate ?? string.Empty;
            this.PlaythroughsCompleted = saveGame.PlaythroughsCompleted;
            this.LastPlaythroughNumber = saveGame.LastPlaythroughNumber;
            this.ShowNewPlaythroughNotification = saveGame.ShowNewPlaythroughNotification;
            this.IsBadassModeSaveGame = saveGame.IsBadassModeSaveGame;
            this.AwesomeSkillDisabled = saveGame.AwesomeSkillDisabled;
            this.ReceivedDefaultWeapon = saveGame.ReceivedDefaultWeapon;
            this.SaveGameId = saveGame.SaveGameId;
            this.SaveGuid = ((System.Guid)saveGame.SaveGuid).ToString();
            this.NumGoldenKeysNotified = saveGame.NumGoldenKeysNotified;
            this.PlayerHasPlayedInPlaythroughThree = saveGame.PlayerHasPlayedInPlaythroughThree ?? -1;
            this.LastOverpowerChoice = saveGame.LastOverpowerChoice ?? -1;
            this.VehicleSteeringMode = saveGame.VehicleSteeringMode ?? -1;
            this.RefreshInternalsText();
            this.RefreshStatsText(saveGame, platform);
        }

        public void ClearData()
        {
            this._SaveGame = null;
            this.TotalPlayTime = 0;
            this.LastSavedDate = string.Empty;
            this.PlaythroughsCompleted = 0;
            this.LastPlaythroughNumber = 0;
            this.ShowNewPlaythroughNotification = false;
            this.IsBadassModeSaveGame = false;
            this.AwesomeSkillDisabled = false;
            this.ReceivedDefaultWeapon = false;
            this.SaveGameId = 0;
            this.SaveGuid = string.Empty;
            this.NumGoldenKeysNotified = 0;
            this.PlayerHasPlayedInPlaythroughThree = -1;
            this.LastOverpowerChoice = -1;
            this.VehicleSteeringMode = -1;
            this.RefreshInternalsText();
            this.StatsText = string.Empty;
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame)
        {
            saveGame.TotalPlayTime = this.TotalPlayTime;
            saveGame.LastSavedDate = this.LastSavedDate;
            saveGame.PlaythroughsCompleted = this.PlaythroughsCompleted;
            saveGame.LastPlaythroughNumber = this.LastPlaythroughNumber;
            saveGame.ShowNewPlaythroughNotification = this.ShowNewPlaythroughNotification;
            saveGame.IsBadassModeSaveGame = this.IsBadassModeSaveGame;
            saveGame.AwesomeSkillDisabled = this.AwesomeSkillDisabled;
            saveGame.ReceivedDefaultWeapon = this.ReceivedDefaultWeapon;
            saveGame.SaveGameId = this.SaveGameId;

            System.Guid guid;
            if (System.Guid.TryParse(this.SaveGuid, out guid) == true)
            {
                saveGame.SaveGuid = (TJ.Borderlands.SaveFormats.WillowTwo.Models.Guid)guid;
            }

            saveGame.NumGoldenKeysNotified = this.NumGoldenKeysNotified;
            saveGame.PlayerHasPlayedInPlaythroughThree =
                this.PlayerHasPlayedInPlaythroughThree < 0 ? (int?)null : this.PlayerHasPlayedInPlaythroughThree;
            saveGame.LastOverpowerChoice =
                this.LastOverpowerChoice < 0 ? (int?)null : this.LastOverpowerChoice;
            saveGame.VehicleSteeringMode =
                this.VehicleSteeringMode < 0 ? (int?)null : this.VehicleSteeringMode;
        }

        private void RefreshInternalsText()
        {
            if (this._SaveGame == null)
            {
                this.InternalsText = string.Empty;
                return;
            }

            this.InternalsText = string.Format(
                "marketing codes used: {0} · marketing notifications pending: {1} · queued training messages: {2} · unknown lists (9/10/28): {3}/{4}/{5} entries — the clear button empties the first three; unknown lists are preserved exactly as stored.",
                this._SaveGame.UsedMarketingCodes.Count,
                this._SaveGame.MarketingCodesNeedingNotification.Count,
                this._SaveGame.QueuedTrainingMessages.Count,
                this._SaveGame.Unknown9.Count,
                this._SaveGame.Unknown10.Count,
                this._SaveGame.Unknown28.Count);
        }

        private void RefreshStatsText(WillowTwoPlayerSaveGame saveGame, Gibbed.Borderlands2.GameInfo.Platform platform)
        {
            var builder = new StringBuilder();
            try
            {
                var stats = new TJ.Borderlands.SaveFormats.WillowTwo.PlayerStats();
                var endian = platform == Platform.X360 || platform == Platform.PS3 ? TJ.Borderlands.SaveFormats.Endian.Big : TJ.Borderlands.SaveFormats.Endian.Little;
                if (saveGame.StatsData != null &&
                    saveGame.StatsData.Length > 0 &&
                    TJ.Borderlands.SaveFormats.WillowTwo.PlayerStats.IsSupportedVersion(saveGame.StatsData, endian) == true)
                {
                    stats.Deserialize(saveGame.StatsData, endian);
                    foreach (var stat in stats.Stats)
                    {
                        builder.AppendLine(string.Format(
                            "stat #{0}: {1} / {2}", stat.Id, stat.Value1, stat.Value2));
                    }
                }
            }
            catch (Exception)
            {
                // Display only; a stats blob we cannot decode stays
                // preserved byte-for-byte on save either way.
            }

            this.StatsText = builder.Length == 0
                ? "no readable player stats in this save (the raw stats block is preserved exactly as stored)."
                : builder.ToString();
        }
    }
}
