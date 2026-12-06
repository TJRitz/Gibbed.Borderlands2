// Borderlands 1 Profile panel (BL1 phase 1): Golden Keys
// (Enhanced profile.bin record 0x87), bank status, DLC flags.
//
// Keys editing is surgical: the one varint is replaced and
// the SHA1 recomputed; every other profile byte survives. A
// backup copy is dropped before any profile write. Bank
// contents stay read-only until a save with banked items
// proves the entry format — the panel says so plainly.

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.IO;
using System.Windows;
using Caliburn.Micro;
using Caliburn.Micro.Contrib;
using Caliburn.Micro.Contrib.Results;
using Gibbed.Borderlands2.FileFormats.WillowOneSave;
using Gibbed.Gearbox.WPF;
using Microsoft.Win32;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(Bl1ProfileViewModel))]
    internal class Bl1ProfileViewModel : PropertyChangedBase
    {
        private Bl1SaveGame _Save;
        private string _ProfilePath;
        private Bl1ProfileFile _Profile;
        private int _GoldenKeys;
        private string _ProfileStatus = "No BL1 profile opened yet.";
        private string _BankText = string.Empty;
        private string _DlcText = string.Empty;

        public string ProfilePath
        {
            get { return this._ProfilePath; }
            private set { if (this._ProfilePath != value) { this._ProfilePath = value; this.NotifyOfPropertyChange(nameof(ProfilePath)); } }
        }

        public string ProfileStatus
        {
            get { return this._ProfileStatus; }
            private set { if (this._ProfileStatus != value) { this._ProfileStatus = value; this.NotifyOfPropertyChange(nameof(ProfileStatus)); } }
        }

        public int GoldenKeys
        {
            get { return this._GoldenKeys; }
            set { if (this._GoldenKeys != value) { this._GoldenKeys = value; this.NotifyOfPropertyChange(nameof(GoldenKeys)); } }
        }

        public bool CanEditKeys
        {
            get { return this._Profile != null && this._Profile.GoldenKeys.HasValue == true; }
        }

        public string BankText
        {
            get { return this._BankText; }
            private set { if (this._BankText != value) { this._BankText = value; this.NotifyOfPropertyChange(nameof(BankText)); } }
        }

        public string DlcText
        {
            get { return this._DlcText; }
            private set { if (this._DlcText != value) { this._DlcText = value; this.NotifyOfPropertyChange(nameof(DlcText)); } }
        }

        public void ImportData(Bl1SaveGame save)
        {
            this._Save = save;

            Bl1DlcSection bank = null;
            var flags = new List<string>();
            foreach (var section in save.DlcSections)
            {
                if (section.Id == Bl1DlcSection.BankSectionId)
                {
                    bank = section;
                }
                else if (section.Id == Bl1DlcSection.FlagsSectionId && section.FlagValues != null)
                {
                    flags.Add("DLC flags: " + string.Join(", ", section.FlagValues));
                }
                else if (section.Id == Bl1DlcSection.Section3Id)
                {
                    flags.Add("Section 3 flag: " + section.Section3Flag);
                }
                else if (section.Id == Bl1DlcSection.SecondaryInventorySectionId)
                {
                    flags.Add("Secondary inventory flag: " + section.SecondaryFlag);
                }
            }

            this.BankText = bank == null
                ? "This save has no bank section."
                : "Bank size " + bank.BankSize + " · " + bank.BankEntryCount + " banked item(s). " +
                  (bank.BankEntryCount > 0
                      ? "Bank contents are preserved exactly as stored; editing them unlocks once a banked-items save proves the entry format."
                      : "Deposit items in the Moxxi Underdome bank in-game, then re-open the save — bank editing unlocks once a banked-items save proves the entry format.");
            this.DlcText = string.Join("\n", flags);

            // Offer the profile sitting next to the open save.
            if (this._Profile == null)
            {
                this.ProfileStatus = save.IsEnhanced == true
                    ? "Golden Keys live in profile.bin (Enhanced). Open it to view or change the count."
                    : "Golden Keys are a GOTY Enhanced feature — this original-edition save has none.";
            }
        }

        public void ExportData(Bl1SaveGame save)
        {
            // Nothing save-side to export: bank entries and DLC
            // flags are preserved verbatim by the codec.
        }

        public void ClearData()
        {
            this._Save = null;
            this.BankText = string.Empty;
            this.DlcText = string.Empty;
        }

        public IEnumerable<IResult> OpenBl1Profile()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Open Borderlands 1 profile.bin",
                Filter = "BL1 profile (profile.bin)|profile.bin|All files (*.*)|*.*",
            };
            if (dialog.ShowDialog() != true)
            {
                yield break;
            }

            yield return new DelegateResult(
                () =>
                {
                    var bytes = File.ReadAllBytes(dialog.FileName);
                    var profile = Bl1ProfileFile.Parse(bytes);
                    this._Profile = profile;
                    this.ProfilePath = dialog.FileName;
                    this.GoldenKeys = profile.GoldenKeys ?? 0;
                    this.NotifyOfPropertyChange(nameof(CanEditKeys));
                    this.ProfileStatus =
                        (profile.IsEnhanced == true ? "Enhanced profile" : "Original-edition profile") +
                        " · SHA1 " + (profile.Sha1Valid == true ? "valid" : "MISMATCH — file may be corrupt") +
                        (profile.GoldenKeys.HasValue == true
                            ? " · Golden Keys: " + profile.GoldenKeys.Value
                            : profile.IsEnhanced == true
                                ? " · no Golden Keys record yet (redeem a SHIFT code in-game first)"
                                : " · Golden Keys do not exist on the original edition");
                })
                .Rescue()
                .Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        "Failed to open profile: " + x.Message,
                        "Error")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }

        public IEnumerable<IResult> SaveBl1Profile()
        {
            if (this._Profile == null || string.IsNullOrEmpty(this._ProfilePath) == true)
            {
                yield break;
            }

            var keys = this._GoldenKeys;
            var path = this._ProfilePath;
            var profile = this._Profile;

            yield return new DelegateResult(
                () =>
                {
                    var bytes = profile.WithGoldenKeys(keys);

                    // Verify before touching the file.
                    var check = Bl1ProfileFile.Parse(bytes);
                    if (check.Sha1Valid == false || check.GoldenKeys != keys)
                    {
                        throw new InvalidOperationException("profile verification failed; nothing was written");
                    }

                    var backup = path + ".bak";
                    File.Copy(path, backup, true);
                    File.WriteAllBytes(path, bytes);
                    this._Profile = check;
                    this.ProfileStatus = "Golden Keys set to " + keys + " (backup at profile.bin.bak).";
                })
                .Rescue()
                .Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        "Failed to save profile: " + x.Message,
                        "Error")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());
        }
    }
}
