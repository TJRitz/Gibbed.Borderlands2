// Borderlands 4 Profile panel (2026-12-19): Vault Card
// tokens and experience, and the bank item serials. Same
// Profile section slot as every other game. The profile
// is profile.sav beside the character saves (one level up
// from client\), so this panel opens that file itself; the
// account id comes from the SaveGames folder in its path
// and is never logged or shown. Saving verifies the new
// bytes parse back as the same profile, backs the original
// up automatically, then replaces it — nobody copies
// profile.sav by hand first. Unsaved profile edits get the
// same save / discard / cancel guard as every profile.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    internal sealed class Bl4VaultCardRow : TjPropertyChangedBase
    {
        private int _Tokens;
        private int _Level;
        private int _Points;

        public int CardId { get; set; }
        public string DisplayName { get; set; }
        public long ImportedTokens { get; set; }
        public long ImportedLevel { get; set; }
        public long ImportedPoints { get; set; }
        public bool HasTokens { get; set; }
        public bool HasExperience { get; set; }

        public int Tokens
        {
            get { return this._Tokens; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._Tokens != clamped)
                {
                    this._Tokens = clamped;
                    this.NotifyOfPropertyChange(nameof(Tokens));
                }
            }
        }

        public int Level
        {
            get { return this._Level; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._Level != clamped)
                {
                    this._Level = clamped;
                    this.NotifyOfPropertyChange(nameof(Level));
                }
            }
        }

        public int Points
        {
            get { return this._Points; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._Points != clamped)
                {
                    this._Points = clamped;
                    this.NotifyOfPropertyChange(nameof(Points));
                }
            }
        }
    }

    [TjExport(typeof(Bl4ProfileViewModel))]
    internal class Bl4ProfileViewModel : TjPropertyChangedBase
    {
        private Oak2SaveFile _Profile;
        private Oak2Account _Account;
        private string _ProfilePath;
        private string _ProfileBaselineHash;
        private byte[] _ProfileSnapshotBytes;
        private Oak2Account _SnapshotAccount;
        private string _ProfileStatus = "No Borderlands 4 Profile Opened Yet.";
        private string _BankText = string.Empty;

        public ObservableCollection<Bl4VaultCardRow> VaultCardRows { get; } =
            new ObservableCollection<Bl4VaultCardRow>();

        public ObservableCollection<Bl4SerialRow> BankRows { get; } =
            new ObservableCollection<Bl4SerialRow>();

        public string ProfilePath
        {
            get { return this._ProfilePath; }
            private set
            {
                if (this._ProfilePath != value)
                {
                    this._ProfilePath = value;
                    this.NotifyOfPropertyChange(nameof(ProfilePath));
                    this.NotifyOfPropertyChange(nameof(ProfilePathText));
                }
            }
        }

        // The account folder in the path is the encryption
        // key, so the panel names the file without ever
        // showing the id.
        public string ProfilePathText
        {
            get
            {
                return string.IsNullOrEmpty(this._ProfilePath) == true
                    ? string.Empty
                    : Oak2Account.MaskPath(this._ProfilePath);
            }
        }

        public string ProfileStatus
        {
            get { return this._ProfileStatus; }
            private set
            {
                if (this._ProfileStatus != value)
                {
                    this._ProfileStatus = value;
                    this.NotifyOfPropertyChange(nameof(ProfileStatus));
                }
            }
        }

        public string BankText
        {
            get { return this._BankText; }
            private set
            {
                if (this._BankText != value)
                {
                    this._BankText = value;
                    this.NotifyOfPropertyChange(nameof(BankText));
                }
            }
        }

        public bool CanEditProfile
        {
            get { return this._Profile != null; }
        }

        // A character opened: point at the profile beside it
        // when no profile is open yet.
        public void ImportData(Oak2SaveFile save)
        {
            if (this._Profile == null)
            {
                this.ProfileStatus =
                    "Vault Card Tokens, Vault Card Experience And The Bank Live In " +
                    "profile.sav Beside Your Character Saves. Open It To View Or Change Them.";
            }
        }

        public void ExportData(Oak2SaveFile save)
        {
            // Nothing character-side to export from the
            // profile panel; profile edits write through
            // Save Profile.
        }

        public void ClearData()
        {
            // The open profile stays open across character
            // closes, the same way the other profile panels
            // behave.
        }

        public void ImportProfile(Oak2SaveFile profile, Oak2Account account, string path)
        {
            this._Profile = profile;
            this._Account = account;
            this.ProfilePath = path;
            var yaml = profile.YamlText;

            this.VaultCardRows.Clear();
            for (int cardId = 1; cardId <= 5; cardId++)
            {
                var tokenKey = "vaultcard0" + cardId + "_tokens";
                var typeName = "VaultCard0" + cardId + "_Experience";
                var row = new Bl4VaultCardRow
                {
                    CardId = cardId,
                    DisplayName = "Vault Card " + cardId,
                    HasTokens = Oak2Yaml.HasPath(
                        yaml, "domains", "local", "shared", "currencies", tokenKey),
                    HasExperience = Bl4SaveFields.GetListEntryLong(
                        yaml, typeName, "level", -1,
                        "domains", "local", "shared", "experience") >= 0,
                };
                row.ImportedTokens = Bl4SaveFields.GetLong(
                    yaml, 0, "domains", "local", "shared", "currencies", tokenKey);
                row.Tokens = Bl4SaveFields.ClampToBox(row.ImportedTokens);
                row.ImportedLevel = Bl4SaveFields.GetListEntryLong(
                    yaml, typeName, "level", 0,
                    "domains", "local", "shared", "experience");
                row.Level = Bl4SaveFields.ClampToBox(row.ImportedLevel);
                row.ImportedPoints = Bl4SaveFields.GetListEntryLong(
                    yaml, typeName, "points", 0,
                    "domains", "local", "shared", "experience");
                row.Points = Bl4SaveFields.ClampToBox(row.ImportedPoints);
                this.VaultCardRows.Add(row);
            }

            Bl4SaveFields.FillSerialRows(
                this.BankRows, yaml, slot => slot.Container == "Bank");
            this.BankText =
                this.BankRows.Count + " Item(s) In The Bank. Bank serials decode " +
                "to their token text as stored, and a changed serial must " +
                "round-trip through the codec before saving.";
            this.NotifyOfPropertyChange(nameof(CanEditProfile));
            this.ProfileStatus =
                "Borderlands 4 Profile Open. Saving Backs The Original Up " +
                "Automatically First.";
            this._ProfileSnapshotBytes = profile.Serialize();
            this._SnapshotAccount = account;
            this.CaptureProfileBaseline();
        }

        // ---- Unsaved profile changes guard ----

        private string ApplyEditsToYaml(string yaml)
        {
            foreach (var row in this.VaultCardRows)
            {
                if (row.HasTokens == true)
                {
                    yaml = Bl4SaveFields.SetLongIfChanged(
                        yaml, row.Tokens, row.ImportedTokens,
                        "domains", "local", "shared", "currencies",
                        "vaultcard0" + row.CardId + "_tokens");
                }
                if (row.HasExperience == true)
                {
                    var typeName = "VaultCard0" + row.CardId + "_Experience";
                    yaml = Bl4SaveFields.SetListEntryLongIfChanged(
                        yaml, typeName, "level", row.Level, row.ImportedLevel,
                        "domains", "local", "shared", "experience");
                    yaml = Bl4SaveFields.SetListEntryLongIfChanged(
                        yaml, typeName, "points", row.Points, row.ImportedPoints,
                        "domains", "local", "shared", "experience");
                }
            }
            yaml = Bl4SaveFields.ExportSerialRows(yaml, this.BankRows);
            return yaml;
        }

        private byte[] SerializeWithEdits()
        {
            var yaml = this.ApplyEditsToYaml(this._Profile.YamlText);
            var clone = this._Account.Open(this._Profile.Serialize());
            clone.YamlText = yaml;
            return clone.Serialize();
        }

        private static string HashBytes(byte[] bytes)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                return Convert.ToBase64String(sha.ComputeHash(bytes));
            }
        }

        private void CaptureProfileBaseline()
        {
            try
            {
                this._ProfileBaselineHash = this._Profile == null
                    ? null
                    : HashBytes(this.SerializeWithEdits());
            }
            catch
            {
                this._ProfileBaselineHash = null;
            }
        }

        public bool IsProfileDirty
        {
            get
            {
                if (this._Profile == null || this._ProfileBaselineHash == null)
                {
                    return false;
                }
                try
                {
                    return HashBytes(this.SerializeWithEdits()) !=
                           this._ProfileBaselineHash;
                }
                catch
                {
                    return true;
                }
            }
        }

        private void DiscardProfileEdits()
        {
            if (this._ProfileSnapshotBytes == null || this._SnapshotAccount == null)
            {
                return;
            }
            var restored = this._SnapshotAccount.Open(this._ProfileSnapshotBytes);
            this.ImportProfile(restored, this._SnapshotAccount, this._ProfilePath);
        }

        public bool SaveProfileSync()
        {
            if (this._Profile == null ||
                string.IsNullOrEmpty(this._ProfilePath) == true)
            {
                return false;
            }

            var path = this._ProfilePath;
            var bytes = this.SerializeWithEdits();
            if (this._Account.VerifyWritten(bytes, Oak2SaveKind.Profile) == false)
            {
                throw new InvalidOperationException(
                    "The edited profile did not verify, so nothing was written. " +
                    "Your original profile is untouched.");
            }

            BackupProfileCopy(path);
            var tempPath = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(tempPath, bytes);
                if (File.Exists(path) == true)
                {
                    File.Replace(tempPath, path, path + ".bak");
                }
                else
                {
                    File.Move(tempPath, path);
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath) == true)
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                }
            }

            var written = this._Account.Open(bytes);
            written.MarkSaved(bytes);
            this.ImportProfile(written, this._Account, path);
            this.ProfileStatus =
                "Profile Saved. The Original Was Backed Up Automatically Before Writing.";
            return true;
        }

        public bool ConfirmDiscardProfileChanges(string action)
        {
            return ProfileDirtyPrompt.Confirm(
                string.IsNullOrEmpty(this._ProfilePath) == true
                    ? null
                    : Path.GetFileName(this._ProfilePath),
                action,
                () => this.IsProfileDirty,
                () => this.SaveProfileSync(),
                () => this.DiscardProfileEdits());
        }

        public IEnumerable<TjResult> OpenBl4Profile()
        {
            if (this.ConfirmDiscardProfileChanges("opening another profile") == false)
            {
                yield break;
            }

            var dialog = new OpenFileDialog
            {
                Title = "Open Borderlands 4 Profile",
                Filter = "Save Files (*.sav)|*.sav|Borderlands 4 Profile (profile.sav)|profile.sav|All Files (*.*)|*.*",
            };
            var folder = SaveLoad.GameSavePath(
                TJ.Borderlands.GameInfo.GameKind.Borderlands4);
            if (string.IsNullOrEmpty(folder) == false && Directory.Exists(folder) == true)
            {
                dialog.InitialDirectory = folder;
            }
            if (dialog.ShowDialog() != true)
            {
                yield break;
            }

            var path = dialog.FileName;
            Oak2Account account;
            if (Oak2Account.TryFromPath(path, out account) == false)
            {
                account = Bl4AccountIdPrompt.Ask(Path.GetFileName(path));
                if (account == null)
                {
                    yield break;
                }
            }

            yield return new TjDelegateResult(
                () =>
                {
                    var profile = account.Open(File.ReadAllBytes(path));
                    if (profile.IsProfile == false)
                    {
                        throw new InvalidOperationException(
                            "That file is not a Borderlands 4 profile. Pick profile.sav, " +
                            "or a renamed copy of it, from the Profiles folder beside " +
                            "your character saves.");
                    }
                    if (SettingsViewModel.CurrentAutoBackupOnOpen == true)
                    {
                        BackupProfileCopy(path);
                    }
                    this.ImportProfile(profile, account, path);
                })
                .Rescue()
                .Execute(
                    x => new ThemedMessageBoxResult(
                        FriendlyError.LoggedMessage(
                            "open that profile", x,
                            (message, error) => ErrorLog.Log(message, error)),
                        "Could Not Open Profile")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        public IEnumerable<TjResult> SaveBl4Profile()
        {
            if (this._Profile == null || string.IsNullOrEmpty(this._ProfilePath) == true)
            {
                yield break;
            }

            yield return new TjDelegateResult(
                () => { this.SaveProfileSync(); })
                .Rescue()
                .Execute(
                    x => new ThemedMessageBoxResult(
                        FriendlyError.LoggedMessage(
                            "save your profile", x,
                            (message, error) => ErrorLog.Log(message, error)),
                        "Could Not Save Profile")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        private static void BackupProfileCopy(string path)
        {
            try
            {
                var backupDir = AppPaths.BackupsFolder;
                Directory.CreateDirectory(backupDir);
                var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                var backupPath = Path.Combine(
                    backupDir,
                    Path.GetFileNameWithoutExtension(path) + "_" + stamp +
                    Path.GetExtension(path));
                for (int i = 1; File.Exists(backupPath) == true && i < 100; i++)
                {
                    backupPath = Path.Combine(
                        backupDir,
                        Path.GetFileNameWithoutExtension(path) + "_" + stamp +
                        "_" + i + Path.GetExtension(path));
                }
                File.Copy(path, backupPath);
            }
            catch (Exception ex)
            {
                // Masked: the account folder in the path is
                // the encryption key and never reaches a log.
                ErrorLog.Log(
                    "Failed to back up profile: " + Oak2Account.MaskPath(path), ex);
            }
        }
    }
}
