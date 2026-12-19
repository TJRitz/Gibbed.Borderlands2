// Borderlands 4 Progress panel (2026-12-19): difficulty,
// True Mode, unlocked Mayhem and Vault Hunter levels, and
// honest mission / challenge / progression counts. Same
// Progress section slot as every other game. Mission and
// challenge editing arrive in a later stream; every record
// is preserved exactly as stored meanwhile.

using System;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(Bl4ProgressViewModel))]
    internal class Bl4ProgressViewModel : TjPropertyChangedBase
    {
        private string _SummaryText = string.Empty;
        private string _Difficulty = string.Empty;
        private string _ImportedDifficulty = string.Empty;
        private bool _TrueMode;
        private bool _ImportedTrueMode;
        private bool _HasTrueMode;
        private int _MayhemLevel;
        private long _ImportedMayhemLevel;
        private bool _HasMayhemLevel;
        private int _VaultHunterLevel;
        private long _ImportedVaultHunterLevel;
        private bool _HasVaultHunterLevel;
        private string _LocationText = string.Empty;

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

        public string Difficulty
        {
            get { return this._Difficulty; }
            set
            {
                if (this._Difficulty != value)
                {
                    this._Difficulty = value ?? string.Empty;
                    this.NotifyOfPropertyChange(nameof(Difficulty));
                }
            }
        }

        public bool TrueMode
        {
            get { return this._TrueMode; }
            set
            {
                if (this._TrueMode != value)
                {
                    this._TrueMode = value;
                    this.NotifyOfPropertyChange(nameof(TrueMode));
                }
            }
        }

        public int MayhemLevel
        {
            get { return this._MayhemLevel; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._MayhemLevel != clamped)
                {
                    this._MayhemLevel = clamped;
                    this.NotifyOfPropertyChange(nameof(MayhemLevel));
                }
            }
        }

        public int VaultHunterLevel
        {
            get { return this._VaultHunterLevel; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._VaultHunterLevel != clamped)
                {
                    this._VaultHunterLevel = clamped;
                    this.NotifyOfPropertyChange(nameof(VaultHunterLevel));
                }
            }
        }

        public string LocationText
        {
            get { return this._LocationText; }
            private set
            {
                if (this._LocationText != value)
                {
                    this._LocationText = value;
                    this.NotifyOfPropertyChange(nameof(LocationText));
                }
            }
        }

        public void ImportData(Oak2SaveFile save)
        {
            var yaml = save.YamlText;
            this._ImportedDifficulty =
                Oak2Yaml.GetScalar(yaml, "state", "player_difficulty") ?? string.Empty;
            this.Difficulty = this._ImportedDifficulty;

            var trueMode = Oak2Yaml.GetScalar(yaml, "state", "true_mode");
            this._HasTrueMode = trueMode != null;
            this._ImportedTrueMode =
                string.Equals(trueMode, "true", StringComparison.OrdinalIgnoreCase);
            this._TrueMode = this._ImportedTrueMode;
            this.NotifyOfPropertyChange(nameof(TrueMode));

            this._HasMayhemLevel = Oak2Yaml.HasPath(
                yaml, "state", "highest_unlocked_mayhem_level");
            this._ImportedMayhemLevel = Bl4SaveFields.GetLong(
                yaml, 0, "state", "highest_unlocked_mayhem_level");
            this._MayhemLevel = Bl4SaveFields.ClampToBox(this._ImportedMayhemLevel);
            this.NotifyOfPropertyChange(nameof(MayhemLevel));

            this._HasVaultHunterLevel = Oak2Yaml.HasPath(
                yaml, "globals", "vault_hunter_level");
            this._ImportedVaultHunterLevel = Bl4SaveFields.GetLong(
                yaml, 0, "globals", "vault_hunter_level");
            this._VaultHunterLevel = Bl4SaveFields.ClampToBox(this._ImportedVaultHunterLevel);
            this.NotifyOfPropertyChange(nameof(VaultHunterLevel));

            var checkpoint = Oak2Yaml.GetScalar(yaml, "state", "checkpoint_name");
            var region = Oak2Yaml.GetScalar(yaml, "state", "world_region_name");
            this.LocationText =
                (string.IsNullOrEmpty(region) == true ? "Kairos" : region) +
                (string.IsNullOrEmpty(checkpoint) == true
                    ? string.Empty
                    : " · Checkpoint " + checkpoint);

            this.SummaryText =
                Oak2Yaml.CountKey(yaml, "mission") + " Mission Record(s) · " +
                Oak2Yaml.CountKey(yaml, "challenge_ident") + " Challenge Record(s) · " +
                Oak2Yaml.CountKey(yaml, "group_def_name") + " Progression Graph(s) · " +
                Oak2Yaml.CountKey(yaml, "unlockable") + " Unlockable Record(s). " +
                "Mission and challenge editing arrives in a later stream; I count " +
                "them honestly and preserve every record exactly as stored." +
                (this._HasMayhemLevel == true
                    ? string.Empty
                    : " This save carries no unlocked Mayhem level yet, so there is nothing to edit there.") +
                (this._HasVaultHunterLevel == true
                    ? string.Empty
                    : " This save carries no Vault Hunter level yet either.");
        }

        public void ExportData(Oak2SaveFile save)
        {
            var yaml = save.YamlText;
            yaml = Bl4SaveFields.SetTextIfChanged(
                yaml, this._Difficulty, this._ImportedDifficulty,
                "state", "player_difficulty");
            if (this._HasTrueMode == true && this._TrueMode != this._ImportedTrueMode)
            {
                yaml = Oak2Yaml.SetScalar(
                    yaml, this._TrueMode == true ? "true" : "false",
                    "state", "true_mode");
            }
            if (this._HasMayhemLevel == true)
            {
                yaml = Bl4SaveFields.SetLongIfChanged(
                    yaml, this._MayhemLevel, this._ImportedMayhemLevel,
                    "state", "highest_unlocked_mayhem_level");
            }
            if (this._HasVaultHunterLevel == true)
            {
                yaml = Bl4SaveFields.SetLongIfChanged(
                    yaml, this._VaultHunterLevel, this._ImportedVaultHunterLevel,
                    "globals", "vault_hunter_level");
            }
            save.YamlText = yaml;
        }

        public void ClearData()
        {
            this.SummaryText = string.Empty;
            this.Difficulty = string.Empty;
            this._ImportedDifficulty = string.Empty;
            this._TrueMode = false;
            this._MayhemLevel = 0;
            this._VaultHunterLevel = 0;
            this.LocationText = string.Empty;
            this.NotifyOfPropertyChange(nameof(TrueMode));
            this.NotifyOfPropertyChange(nameof(MayhemLevel));
            this.NotifyOfPropertyChange(nameof(VaultHunterLevel));
        }
    }
}
