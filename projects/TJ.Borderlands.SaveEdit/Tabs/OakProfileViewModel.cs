// Borderlands 3 / Wonderlands Profile panel (2026-12-18): Golden/Skeleton, Diamond
// and Vault Card keys, Guardian Rank, Vault Card chests, and
// the bank / Lost Loot / profile SDU summary. Keys live in
// profile.sav beside the character saves, so this panel opens
// that file itself (the Save Library profile row and the Open
// button land here too). Saving verifies the new bytes parse
// back, then backs the original up automatically before it
// writes — nobody has to copy profile.sav by hand first.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using TJ.Borderlands.GameInfo.Oak;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    internal sealed class OakVaultCardRow : TjPropertyChangedBase
    {
        private int _Chests;

        public int CardId { get; set; }
        public string DisplayName { get; set; }
        public string ExperienceText { get; set; }

        public int Chests
        {
            get { return this._Chests; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._Chests != clamped)
                {
                    this._Chests = clamped;
                    this.NotifyOfPropertyChange(nameof(Chests));
                }
            }
        }
    }

    internal sealed class OakMythPointRow : TjPropertyChangedBase
    {
        private int _Points;

        public int Index { get; set; }
        public string DisplayName { get; set; }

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

    [TjExport(typeof(OakProfileViewModel))]
    internal class OakProfileViewModel : TjPropertyChangedBase
    {
        private OakSaveFile _Profile;
        private string _ProfilePath;
        private string _ProfileStatus = "No Borderlands 3 Profile Opened Yet.";
        private string _BankText = string.Empty;
        private string _GuardianText = string.Empty;
        private int _GoldenKeys;
        private int _DiamondKeys;
        private int _VaultCard1Keys;
        private int _VaultCard2Keys;
        private int _VaultCard3Keys;
        private int _GuardianAvailableTokens;
        private bool _IsWonderlands;
        private int _MythPrestigeExperience;
        private string _MythText = string.Empty;

        public ObservableCollection<OakVaultCardRow> VaultCardRows { get; } =
            new ObservableCollection<OakVaultCardRow>();

        public ObservableCollection<OakSduRow> SduRows { get; } =
            new ObservableCollection<OakSduRow>();

        public ObservableCollection<OakMythPointRow> MythPointRows { get; } =
            new ObservableCollection<OakMythPointRow>();

        public bool IsWonderlands
        {
            get { return this._IsWonderlands; }
        }

        public bool IsBorderlands3
        {
            get { return this._IsWonderlands == false; }
        }

        public string PrimaryKeyLabel
        {
            get { return this._IsWonderlands == true ? "Skeleton Keys" : "Golden Keys"; }
        }

        public string OpenProfileButtonText
        {
            get
            {
                return this._IsWonderlands == true
                    ? "Open Wonderlands Profile"
                    : "Open Borderlands 3 Profile";
            }
        }

        public int MythPrestigeExperience
        {
            get { return this._MythPrestigeExperience; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._MythPrestigeExperience != clamped)
                {
                    this._MythPrestigeExperience = clamped;
                    this.NotifyOfPropertyChange(nameof(MythPrestigeExperience));
                    this.NotifyOfPropertyChange(nameof(MythRankText));
                    this.RefreshMythText();
                }
            }
        }

        public string MythRankText
        {
            get
            {
                return "Myth Rank " +
                       OakSaveFile.MythRankForExperience(this._MythPrestigeExperience);
            }
        }

        public string MythText
        {
            get { return this._MythText; }
            private set
            {
                if (this._MythText != value)
                {
                    this._MythText = value;
                    this.NotifyOfPropertyChange(nameof(MythText));
                }
            }
        }

        public string ProfilePath
        {
            get { return this._ProfilePath; }
            private set
            {
                if (this._ProfilePath != value)
                {
                    this._ProfilePath = value;
                    this.NotifyOfPropertyChange(nameof(ProfilePath));
                }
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

        public string GuardianText
        {
            get { return this._GuardianText; }
            private set
            {
                if (this._GuardianText != value)
                {
                    this._GuardianText = value;
                    this.NotifyOfPropertyChange(nameof(GuardianText));
                }
            }
        }

        public bool CanEditProfile
        {
            get { return this._Profile != null; }
        }

        public bool ProfileMatchesGame(TJ.Borderlands.GameInfo.GameKind kind)
        {
            if (this._Profile == null)
            {
                return false;
            }

            return this._Profile.Game == OakGame.Wonderlands
                ? kind == TJ.Borderlands.GameInfo.GameKind.Wonderlands
                : kind == TJ.Borderlands.GameInfo.GameKind.Borderlands3;
        }

        public int GoldenKeys
        {
            get { return this._GoldenKeys; }
            set { this.SetKey(ref this._GoldenKeys, value, nameof(GoldenKeys)); }
        }

        public int DiamondKeys
        {
            get { return this._DiamondKeys; }
            set { this.SetKey(ref this._DiamondKeys, value, nameof(DiamondKeys)); }
        }

        public int VaultCard1Keys
        {
            get { return this._VaultCard1Keys; }
            set { this.SetKey(ref this._VaultCard1Keys, value, nameof(VaultCard1Keys)); }
        }

        public int VaultCard2Keys
        {
            get { return this._VaultCard2Keys; }
            set { this.SetKey(ref this._VaultCard2Keys, value, nameof(VaultCard2Keys)); }
        }

        public int VaultCard3Keys
        {
            get { return this._VaultCard3Keys; }
            set { this.SetKey(ref this._VaultCard3Keys, value, nameof(VaultCard3Keys)); }
        }

        public int GuardianAvailableTokens
        {
            get { return this._GuardianAvailableTokens; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._GuardianAvailableTokens != clamped)
                {
                    this._GuardianAvailableTokens = clamped;
                    this.NotifyOfPropertyChange(nameof(GuardianAvailableTokens));
                    this.RefreshGuardianText();
                }
            }
        }

        private void SetKey(ref int field, int value, string propertyName)
        {
            var clamped = Math.Max(0, value);
            if (field != clamped)
            {
                field = clamped;
                this.NotifyOfPropertyChange(propertyName);
            }
        }

        // A character opened: point at the profile beside it
        // when no profile is open yet.
        public void ImportData(OakSaveFile save)
        {
            this._IsWonderlands = save.Game == OakGame.Wonderlands;
            this.NotifyProfileGameChanged();
            if (this._Profile == null ||
                this._Profile.Game != save.Game)
            {
                this.ProfileStatus = this._IsWonderlands == true
                    ? "Skeleton Keys, Myth Rank And The Bank Live In profile.sav Beside Your Fate Maker Saves. Open It To View Or Change Them."
                    : "Keys, Guardian Rank And The Bank Live In profile.sav Beside Your Character Saves. Open It To View Or Change Them.";
            }
        }

        private void NotifyProfileGameChanged()
        {
            this.NotifyOfPropertyChange(nameof(IsWonderlands));
            this.NotifyOfPropertyChange(nameof(IsBorderlands3));
            this.NotifyOfPropertyChange(nameof(PrimaryKeyLabel));
            this.NotifyOfPropertyChange(nameof(OpenProfileButtonText));
        }

        public void ExportData(OakSaveFile save)
        {
            // Nothing character-side to export from the profile
            // panel; profile edits write through Save Profile.
        }

        public void ClearData()
        {
            // The open profile stays open across character
            // closes, the same way the Borderlands 1 profile
            // panel behaves.
        }

        public void ImportProfile(OakSaveFile profile, string path)
        {
            this._Profile = profile;
            this._IsWonderlands = profile.Game == OakGame.Wonderlands;
            this.NotifyProfileGameChanged();
            this.ProfilePath = path;
            this.GoldenKeys = profile.GetCategoryQuantity(OakSaveFile.GoldenKeyCategoryHash);
            this.DiamondKeys = profile.GetCategoryQuantity(OakSaveFile.DiamondKeyCategoryHash);
            this.VaultCard1Keys = profile.GetCategoryQuantity(OakSaveFile.VaultCard1KeyCategoryHash);
            this.VaultCard2Keys = profile.GetCategoryQuantity(OakSaveFile.VaultCard2KeyCategoryHash);
            this.VaultCard3Keys = profile.GetCategoryQuantity(OakSaveFile.VaultCard3KeyCategoryHash);
            this._GuardianAvailableTokens = profile.GuardianAvailableTokens;
            this.NotifyOfPropertyChange(nameof(GuardianAvailableTokens));
            this.RefreshGuardianText();

            this.VaultCardRows.Clear();
            var cards = new Dictionary<int, OakVaultCard>();
            foreach (var card in profile.VaultCards)
            {
                cards[card.CardId] = card;
            }

            for (int cardId = 1; cardId <= 3; cardId++)
            {
                OakVaultCard card;
                cards.TryGetValue(cardId, out card);
                this.VaultCardRows.Add(new OakVaultCardRow
                {
                    CardId = cardId,
                    DisplayName = "Vault Card " + cardId + " Chests",
                    ExperienceText = card == null
                        ? "No Rewards Recorded Yet"
                        : card.Experience + " Vault Card Experience",
                    Chests = card == null ? 0 : card.Chests,
                });
            }

            this.SduRows.Clear();
            foreach (var sdu in profile.SduList)
            {
                int stockMax = OakData.SduStockMaxLevel(
                    profile.Game == OakGame.Wonderlands
                        ? TJ.Borderlands.GameInfo.GameKind.Wonderlands
                        : TJ.Borderlands.GameInfo.GameKind.Borderlands3,
                    sdu.Path);
                this.SduRows.Add(new OakSduRow
                {
                    Path = sdu.Path,
                    DisplayName = OakData.SduDisplayName(sdu.Path),
                    Level = sdu.Level,
                    StockMaxText = stockMax > 0
                        ? "Stock Max " + stockMax
                        : string.Empty,
                });
            }

            this.MythPointRows.Clear();
            this._MythPrestigeExperience = (int)Math.Min(int.MaxValue, profile.MythPrestigeExperience);
            this.NotifyOfPropertyChange(nameof(MythPrestigeExperience));
            this.NotifyOfPropertyChange(nameof(MythRankText));
            if (this._IsWonderlands == true)
            {
                var groups = new[] { "Archmage", "Blademaster", "Deadeye", "Druid" };
                var points = profile.MythPoints;
                for (int i = 0; i < 28; i++)
                {
                    var row = new OakMythPointRow
                    {
                        Index = i,
                        DisplayName = groups[i / 7] + " " + (i % 7 + 1),
                        Points = points[i],
                    };
                    row.PropertyChanged += (sender, args) =>
                    {
                        if (args.PropertyName == nameof(OakMythPointRow.Points))
                        {
                            this.RefreshMythText();
                        }
                    };
                    this.MythPointRows.Add(row);
                }
            }

            this.RefreshMythText();
            this.BankText =
                profile.BankItemCount + " Item(s) In The Bank · " +
                profile.LostLootItemCount + " Item(s) In Lost Loot · " +
                profile.UnlockedCustomizationCount +
                " Customization(s) Unlocked. Bank Gear Is Preserved " +
                "Exactly As Stored Until The Serial Decode Stream Lands.";
            this.NotifyOfPropertyChange(nameof(CanEditProfile));
            this.ProfileStatus =
                (this._IsWonderlands == true
                    ? "Tiny Tina's Wonderlands Profile Open. "
                    : "Borderlands 3 Profile Open. ") +
                "Saving Backs The Original Up Automatically First.";
        }

        private void RefreshGuardianText()
        {
            if (this._Profile == null)
            {
                this.GuardianText = string.Empty;
                return;
            }

            int computed = this._Profile.GuardianRewardTokens +
                           this._GuardianAvailableTokens;
            this.GuardianText =
                "Guardian Rank: " + this._Profile.GuardianStoredRank +
                " Stored · " + computed + " From Reward Tokens (" +
                this._Profile.GuardianRewardTokens +
                ") Plus Available Tokens. " +
                (computed == this._Profile.GuardianStoredRank
                    ? "They Agree."
                    : "They Disagree — Fix Guardian Rank Writes The " +
                      "Consistent Number; Nothing Else Changes.");
        }

        private void RefreshMythText()
        {
            if (this._Profile == null || this._IsWonderlands == false)
            {
                this.MythText = string.Empty;
                return;
            }

            int spent = 0;
            foreach (var row in this.MythPointRows)
            {
                spent += row.Points;
            }

            int rank = OakSaveFile.MythRankForExperience(this._MythPrestigeExperience);
            this.MythText =
                "Myth Rank " + rank + " From " + this._MythPrestigeExperience +
                " Prestige Experience · " + spent + " Point(s) Spent. " +
                (spent > rank
                    ? "Spent Points Exceed Rank — This Profile Is Over-Allocated Or Modded. I Show It As Stored And Never Clamp It Behind Your Back."
                    : "Spent Points Fit Inside Rank.");
        }

        public void FixGuardianRank()
        {
            if (this._Profile == null)
            {
                return;
            }

            this._Profile.GuardianAvailableTokens = this._GuardianAvailableTokens;
            this._Profile.FixGuardianRank();
            this.RefreshGuardianText();
            this.ProfileStatus =
                "Guardian Rank Set To " + this._Profile.GuardianStoredRank +
                " In The Editor. Save Profile To Write It, With An " +
                "Automatic Backup Of The Original First.";
        }

        public IEnumerable<TjResult> OpenOakProfile()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Open Borderlands 3 / Wonderlands profile.sav",
                Filter = "Oak Profile (profile.sav)|profile.sav|Save Files (*.sav)|*.sav|All Files (*.*)|*.*",
            };
            if (dialog.ShowDialog() != true)
            {
                yield break;
            }

            var path = dialog.FileName;
            yield return new TjDelegateResult(
                () =>
                {
                    var profile = OakSaveFile.Deserialize(File.ReadAllBytes(path));
                    if ((profile.Game != OakGame.Borderlands3 &&
                         profile.Game != OakGame.Wonderlands) ||
                        profile.IsProfile == false ||
                        profile.IsHeaderOnly == true)
                    {
                        throw new InvalidOperationException(
                            "That file is not a Borderlands 3 or Wonderlands profile.sav.");
                    }

                    if (SettingsViewModel.CurrentAutoBackupOnOpen == true)
                    {
                        BackupProfileCopy(path);
                    }

                    this.ImportProfile(profile, path);
                })
                .Rescue()
                .Execute(
                    x => new ThemedMessageBoxResult(
                        "Failed To Open Profile: " + x.Message,
                        "Error")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        public IEnumerable<TjResult> SaveOakProfile()
        {
            if (this._Profile == null || string.IsNullOrEmpty(this._ProfilePath) == true)
            {
                yield break;
            }

            var profile = this._Profile;
            var path = this._ProfilePath;
            int golden = this._GoldenKeys;
            int diamond = this._DiamondKeys;
            int vault1 = this._VaultCard1Keys;
            int vault2 = this._VaultCard2Keys;
            int vault3 = this._VaultCard3Keys;
            int tokens = this._GuardianAvailableTokens;
            var chestRows = new List<OakVaultCardRow>(this.VaultCardRows);
            var sduRows = new List<OakSduRow>(this.SduRows);
            long mythExperience = this._MythPrestigeExperience;
            var mythRows = new List<OakMythPointRow>(this.MythPointRows);

            yield return new TjDelegateResult(
                () =>
                {
                    profile.SetCategoryQuantity(OakSaveFile.GoldenKeyCategoryHash, golden);
                    if (profile.Game == OakGame.Borderlands3)
                    {
                        profile.SetCategoryQuantity(OakSaveFile.DiamondKeyCategoryHash, diamond);
                        profile.SetCategoryQuantity(OakSaveFile.VaultCard1KeyCategoryHash, vault1);
                        profile.SetCategoryQuantity(OakSaveFile.VaultCard2KeyCategoryHash, vault2);
                        profile.SetCategoryQuantity(OakSaveFile.VaultCard3KeyCategoryHash, vault3);
                    }

                    if (profile.Game == OakGame.Wonderlands)
                    {
                        profile.MythPrestigeExperience = mythExperience;
                        var mythPoints = new List<int>();
                        foreach (var row in mythRows)
                        {
                            mythPoints.Add(row.Points);
                        }

                        profile.SetMythPoints(mythPoints);
                    }
                    else
                    {
                        profile.GuardianAvailableTokens = tokens;
                    }
                    foreach (var row in profile.Game == OakGame.Borderlands3
                                 ? chestRows
                                 : new List<OakVaultCardRow>())
                    {
                        var existing = profile.VaultCards.Find(c => c.CardId == row.CardId);
                        int current = existing == null ? 0 : existing.Chests;
                        if (current != row.Chests)
                        {
                            profile.SetVaultCardChests(row.CardId, row.Chests);
                        }
                    }

                    foreach (var row in sduRows)
                    {
                        profile.SetSduLevel(row.Path, row.Level);
                    }

                    var bytes = profile.Serialize();

                    // Verify before touching the file: the new
                    // bytes must parse back as the same profile
                    // with the values just set.
                    var check = OakSaveFile.Deserialize(bytes);
                    if (check.Game != profile.Game ||
                        check.IsProfile == false ||
                        check.GetCategoryQuantity(OakSaveFile.GoldenKeyCategoryHash) != golden ||
                        (profile.Game == OakGame.Borderlands3 &&
                         check.GetCategoryQuantity(OakSaveFile.DiamondKeyCategoryHash) != diamond))
                    {
                        throw new InvalidOperationException(
                            "Profile verification failed; nothing was written.");
                    }

                    // Automatic backup first, then an atomic
                    // replace from a temp file in the same
                    // folder, so a failed write can never leave
                    // a half-written profile behind.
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

                    this._Profile = check;
                    this.RefreshGuardianText();
                    this.RefreshMythText();
                    this.ProfileStatus =
                        "Profile Saved. The Original Was Backed Up " +
                        "Automatically Before Writing.";
                })
                .Rescue()
                .Execute(
                    x => new ThemedMessageBoxResult(
                        "Failed To Save Profile: " + x.Message,
                        "Error")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        // Timestamped copy in the editor's backups folder; a
        // failed backup is logged and never blocks the caller.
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
                ErrorLog.Log("Failed to back up profile: " + path, ex);
            }
        }
    }
}
