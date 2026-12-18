/* Borderlands 2 Save Editor -- TJRitz fork addition (2026-11-29).
 *
 * Profile tab: Badass Rank / Tokens editing for profile.bin.
 *
 * This is a new file written for the fork, not part of the original
 * software. Based on Gibbed's Borderlands 2 Save Editor
 * (Copyright (c) 2019 Rick), released under the zlib license:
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

using System;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Windows;
using Caliburn.Micro;
using TJ.Borderlands.SaveFormats.WillowTwo;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(ProfileViewModel))]
    internal class ProfileViewModel : PropertyChangedBase
    {
        #region Fields
        private uint _BadassFirstValue;
        private uint _BadassSecondValue;
        private bool _HasBadassFirstValue;
        private bool _HasBadassSecondValue;
        private uint _BadassTokens;
        private bool _HasBadassTokens;
        private uint _GoldenKeys;
        private uint _GoldenKeysLoaded;
        private bool _HasGoldenKeys;
        // Added 2026-12-01 (DLC Unlocks tab): heads & skins unlock
        // state for record 0x062c. The unlock itself is requested here
        // and applied in ExportData, so the profile file is only ever
        // written by the normal profile-save path.
        private bool _HasCustomizationRecord;
        private bool _CustomizationsAllUnlocked;
        private bool _UnlockCustomizationsRequested;
        private int _RecordCount;
        private bool _IsLoaded;
        // Added 2026-12-02 (TPS profile support): which game the open
        // profile.bin belongs to. The profile format and record ids
        // are the same for Borderlands 2 and The Pre-Sequel, so one
        // tab edits both; the kind only labels the profile and gates
        // the DLC Unlocks profile actions to the matching game.
        private GameKind _GameKind = GameKind.Borderlands2;
        // Badass bonus stats (record 0x048f): one row per stat, the
        // token counts as loaded (so ExportData only writes when
        // they changed), and whether the record decoded cleanly.
        private readonly ObservableCollection<BadassBonusStatViewModel> _BonusStats =
            new ObservableCollection<BadassBonusStatViewModel>();
        private uint[] _BonusTokensLoaded;
        private bool _HasBonusStats;
        #endregion

        #region Properties
        /// <summary>
        /// Badass Rank as the game shows it: (0x0188 + 0x0189) / 10.
        /// Setting it writes the value x 5 to both halves behind the
        /// scenes, so the tab shows one box instead of the two raw
        /// halves. The halves stay private backing fields; an untouched
        /// profile keeps its original halves byte-for-byte. See ProfileData.
        /// </summary>
        public uint BadassRank
        {
            get { return (this._BadassFirstValue + this._BadassSecondValue) / 10; }
            set
            {
                if (value != this.BadassRank)
                {
                    this._BadassFirstValue = value * 5;
                    this._BadassSecondValue = value * 5;
                    this.NotifyOfPropertyChange(nameof(BadassRank));
                    this.NotifyOfPropertyChange(nameof(HasVeryHighBadassValue));
                    this.NotifyOfPropertyChange(nameof(VeryHighBadassWarningVisibility));
                }
            }
        }

        /// <summary>
        /// Badass Tokens (property 0x018a), written as-is. See ProfileData.
        /// </summary>
        public uint BadassTokens
        {
            get { return this._BadassTokens; }
            set
            {
                if (this._BadassTokens != value)
                {
                    this._BadassTokens = value;
                    this.NotifyOfPropertyChange(nameof(BadassTokens));
                    this.NotifyOfPropertyChange(nameof(BonusRefundWouldOverflow));
                    this.NotifyOfPropertyChange(nameof(BonusRefundOverflowVisibility));
                }
            }
        }

        /// <summary>
        /// Golden Keys count, derived from the 0x06a2 array
        /// (sum of byte[1] - byte[2] over its 3-byte entries). The game
        /// caps the displayed count at 999. See ProfileData.
        /// </summary>
        public uint GoldenKeys
        {
            get { return this._GoldenKeys; }
            set
            {
                if (this._GoldenKeys != value)
                {
                    this._GoldenKeys = value;
                    this.NotifyOfPropertyChange(nameof(GoldenKeys));
                }
            }
        }

        /// <summary>
        /// True when either Badass Rank half is above VeryHighBadassThreshold.
        /// Very high Badass Rank values are known to cause trouble in-game;
        /// either half being very high is worth warning about.
        /// </summary>
        public bool HasVeryHighBadassValue
        {
            get
            {
                return this._BadassFirstValue > VeryHighBadassThreshold ||
                       this._BadassSecondValue > VeryHighBadassThreshold;
            }
        }

        public Visibility VeryHighBadassWarningVisibility
        {
            get
            {
                return this.HasVeryHighBadassValue == true
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public int RecordCount
        {
            get { return this._RecordCount; }
            set
            {
                if (this._RecordCount != value)
                {
                    this._RecordCount = value;
                    this.NotifyOfPropertyChange(nameof(RecordCount));
                }
            }
        }

        public bool IsLoaded
        {
            get { return this._IsLoaded; }
            set
            {
                if (this._IsLoaded != value)
                {
                    this._IsLoaded = value;
                    this.NotifyOfPropertyChange(nameof(IsLoaded));
                }
            }
        }

        /// <summary>
        /// True when the open profile carries the heads & skins unlock
        /// record (0x062c). False before a profile opens and when the
        /// record is absent — an absent record is never invented.
        /// </summary>
        public bool HasCustomizationRecord
        {
            get { return this._HasCustomizationRecord; }
        }

        /// <summary>
        /// True when the 0x062c bitfield is already all-0xFF (every
        /// head and skin unlocked), including after an unlock-all
        /// request has been made for the next profile save.
        /// </summary>
        public bool CustomizationsAllUnlocked
        {
            get
            {
                return this._CustomizationsAllUnlocked == true ||
                       this._UnlockCustomizationsRequested == true;
            }
        }

        /// <summary>
        /// True after the DLC Unlocks tab asked for unlock-all; the
        /// fill is applied in ExportData when the profile is saved.
        /// </summary>
        public bool UnlockCustomizationsRequested
        {
            get { return this._UnlockCustomizationsRequested; }
        }

        /// <summary>
        /// True when the unlock-all button can do something: a
        /// profile with a heads &amp; skins record is open and not
        /// everything is unlocked (or already asked for) yet.
        /// </summary>
        public bool CanUnlockCustomizations
        {
            get
            {
                return this._IsLoaded == true &&
                       this._HasCustomizationRecord == true &&
                       this.CustomizationsAllUnlocked == false;
            }
        }

        /// <summary>
        /// One-line state of the heads &amp; skins record for the
        /// Profile tab, mirroring the DLC Unlocks wording.
        /// </summary>
        public string CustomizationsStatusText
        {
            get
            {
                if (this._IsLoaded == false)
                {
                    return "Open profile.bin to unlock heads, skins and vehicle skins.";
                }

                if (this._HasCustomizationRecord == false)
                {
                    return "This profile has no customization record (0x062c), so there's nothing to unlock — the editor never invents records.";
                }

                if (this._UnlockCustomizationsRequested == true)
                {
                    return "All heads, skins and vehicle skins will be unlocked when you save the profile.";
                }

                if (this._CustomizationsAllUnlocked == true)
                {
                    return "All heads, skins and vehicle skins are already unlocked in this profile.";
                }

                return "Customization record found. Unlock-all fills it — every head, character skin and vehicle skin for this game, Fight for Sanctuary items included, all at once (which bit is which item isn't known, so per-DLC unlocking isn't possible yet).";
            }
        }

        /// <summary>
        /// Which game the open profile.bin belongs to, decided when
        /// the profile was opened (its folder, or the active game).
        /// Borderlands 2 before any profile opens.
        /// </summary>
        public GameKind GameKind
        {
            get { return this._GameKind; }
        }

        /// <summary>
        /// Display name of the open profile's game ("Borderlands 2"
        /// / "The Pre-Sequel"), for the Profile tab header.
        /// </summary>
        public string ProfileGameName
        {
            get { return GameModules.For(this._GameKind).DisplayName; }
        }

        /// <summary>
        /// True when the open profile carries a usable Golden Keys
        /// record (0x06a2 as whole 3-byte entries). False before a
        /// profile opens and when the record is absent or misshaped —
        /// keys then stay uneditable instead of being guessed at.
        /// </summary>
        public bool HasGoldenKeys
        {
            get { return this._HasGoldenKeys; }
        }

        /// <summary>
        /// The 14 Badass bonus stats (record 0x048f), one row per
        /// stat. Empty when the profile has no usable bonus-stat
        /// record.
        /// </summary>
        public ObservableCollection<BadassBonusStatViewModel> BonusStats
        {
            get { return this._BonusStats; }
        }

        /// <summary>
        /// True when the open profile carries a bonus-stat record
        /// (0x048f) that decodes and re-encodes byte-for-byte. False
        /// before a profile opens and when the record is absent or
        /// in a shape this editor cannot reproduce — the stats then
        /// stay uneditable instead of being guessed at.
        /// </summary>
        public bool HasBonusStats
        {
            get { return this._HasBonusStats; }
        }

        /// <summary>
        /// Total Badass Tokens currently spent across all bonus
        /// stats — what "Reset Badass bonuses" refunds.
        /// </summary>
        public ulong BonusTokensSpent
        {
            get
            {
                ulong total = 0;
                foreach (var row in this._BonusStats)
                {
                    total += row.Tokens;
                }
                return total;
            }
        }

        /// <summary>
        /// True when refunding the spent bonus tokens would push
        /// Badass Tokens past the largest value the profile can
        /// hold; the reset then caps the refund instead of wrapping.
        /// </summary>
        public bool BonusRefundWouldOverflow
        {
            get
            {
                return this._HasBadassTokens == true &&
                       (ulong)this._BadassTokens + this.BonusTokensSpent >
                       uint.MaxValue;
            }
        }

        public Visibility BonusRefundOverflowVisibility
        {
            get
            {
                return this.BonusRefundWouldOverflow == true
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }
        #endregion

        /// <summary>
        /// Values above this count as "very high" for the warning. The
        /// reference profile holds 10,080 in both fields and completing
        /// every challenge legitimately earns 24,578 Badass Rank, so
        /// 100,000 is well past anything a normal playthrough produces.
        /// </summary>
        public const uint VeryHighBadassThreshold = 100000;

        [ImportingConstructor]
        public ProfileViewModel()
        {
        }

        public void ImportData(ProfileData profile, GameKind gameKind)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            this._GameKind = gameKind;
            this.NotifyOfPropertyChange(nameof(GameKind));
            this.NotifyOfPropertyChange(nameof(ProfileGameName));

            uint value;
            this._HasBadassFirstValue = profile.TryGetIntValue(
                ProfileData.BadassFirstPropertyId, out value);
            this._BadassFirstValue = value;
            this._HasBadassSecondValue = profile.TryGetIntValue(
                ProfileData.BadassSecondPropertyId, out value);
            this._BadassSecondValue = value;
            this._HasBadassTokens = profile.TryGetIntValue(
                ProfileData.BadassTokensPropertyId, out value);
            this._BadassTokens = value;
            this.NotifyOfPropertyChange(nameof(BadassRank));
            this.NotifyOfPropertyChange(nameof(BadassTokens));
            this.NotifyOfPropertyChange(nameof(HasVeryHighBadassValue));
            this.NotifyOfPropertyChange(nameof(VeryHighBadassWarningVisibility));
            this._HasGoldenKeys = profile.TryGetGoldenKeys(out value);
            this.GoldenKeys = value;
            this._GoldenKeysLoaded = value;
            this.NotifyOfPropertyChange(nameof(HasGoldenKeys));
            this._BonusStats.Clear();
            uint[] bonusTokens;
            this._HasBonusStats = profile.TryGetBadassBonusTokens(out bonusTokens);
            this._BonusTokensLoaded = bonusTokens;
            if (this._HasBonusStats == true)
            {
                for (int i = 0; i < bonusTokens.Length; i++)
                {
                    var row = new BadassBonusStatViewModel(
                        ProfileData.BadassBonusStatNames[i], bonusTokens[i]);
                    row.TokensChanged += this.OnBonusStatTokensChanged;
                    this._BonusStats.Add(row);
                }
            }
            this.NotifyOfPropertyChange(nameof(HasBonusStats));
            this.NotifyOfPropertyChange(nameof(BonusTokensSpent));
            this.NotifyOfPropertyChange(nameof(BonusRefundWouldOverflow));
            this.NotifyOfPropertyChange(nameof(BonusRefundOverflowVisibility));
            this._HasCustomizationRecord = profile.HasCustomizationRecord;
            this._CustomizationsAllUnlocked = profile.AreAllCustomizationsUnlocked;
            this._UnlockCustomizationsRequested = false;
            this.NotifyOfPropertyChange(nameof(HasCustomizationRecord));
            this.NotifyOfPropertyChange(nameof(CustomizationsAllUnlocked));
            this.NotifyOfPropertyChange(nameof(UnlockCustomizationsRequested));
            this.NotifyOfPropertyChange(nameof(CanUnlockCustomizations));
            this.NotifyOfPropertyChange(nameof(CustomizationsStatusText));
            this.RecordCount = profile.Records.Count;
            this.IsLoaded = true;
        }

        /// <summary>
        /// Asks for every head and skin to be unlocked (record 0x062c
        /// filled with 0xFF) on the next profile save. Returns false
        /// when no profile is open or the profile has no 0x062c record
        /// — the record is never created. Unlock-all is the only
        /// granularity the data supports: which bit is which
        /// customization is unknown, so per-DLC unlocking is not
        /// offered. See ProfileData.TryUnlockAllCustomizations.
        /// </summary>
        public bool RequestUnlockAllCustomizations()
        {
            if (this._IsLoaded == false ||
                this._HasCustomizationRecord == false)
            {
                return false;
            }

            if (this._UnlockCustomizationsRequested == false)
            {
                this._UnlockCustomizationsRequested = true;
                this.NotifyOfPropertyChange(nameof(UnlockCustomizationsRequested));
                this.NotifyOfPropertyChange(nameof(CustomizationsAllUnlocked));
                this.NotifyOfPropertyChange(nameof(CanUnlockCustomizations));
                this.NotifyOfPropertyChange(nameof(CustomizationsStatusText));
            }

            return true;
        }

        /// <summary>
        /// The Profile tab's unlock-all button (2026-12-03): same
        /// request the DLC Unlocks tab makes, offered where the
        /// profile's other values live. The fill lands on the next
        /// profile save.
        /// </summary>
        public void DoUnlockAllCustomizations()
        {
            this.RequestUnlockAllCustomizations();
        }

        private void OnBonusStatTokensChanged(object sender, EventArgs e)
        {
            this.NotifyOfPropertyChange(nameof(BonusTokensSpent));
            this.NotifyOfPropertyChange(nameof(BonusRefundWouldOverflow));
            this.NotifyOfPropertyChange(nameof(BonusRefundOverflowVisibility));
        }

        /// <summary>
        /// Resets every Badass bonus stat to zero and refunds the
        /// spent tokens to Badass Tokens, like the game's own respec
        /// at a Quick Change station — except the game charges cash
        /// and this is free. The refund caps at the largest token
        /// count the profile can hold instead of wrapping. The
        /// five-choice record (0x04a4) is left alone; the game
        /// regenerates the choices.
        /// </summary>
        public void DoResetBadassBonuses()
        {
            if (this._HasBonusStats == false)
            {
                return;
            }

            ulong refund = this.BonusTokensSpent;
            foreach (var row in this._BonusStats)
            {
                row.Tokens = 0;
            }

            if (this._HasBadassTokens == true && refund > 0)
            {
                ulong total = (ulong)this._BadassTokens + refund;
                this.BadassTokens = total > uint.MaxValue
                    ? uint.MaxValue
                    : (uint)total;
            }
        }

        public void ExportData(ProfileData profile)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            // Only write back records that were present when the profile
            // was opened; never invent a record the file did not have.
            if (this._HasBadassFirstValue == true)
            {
                profile.SetIntValue(ProfileData.BadassFirstPropertyId,
                                    this._BadassFirstValue);
            }
            if (this._HasBadassSecondValue == true)
            {
                profile.SetIntValue(ProfileData.BadassSecondPropertyId,
                                    this._BadassSecondValue);
            }
            if (this._HasBadassTokens == true)
            {
                profile.SetIntValue(ProfileData.BadassTokensPropertyId,
                                    this._BadassTokens);
            }
            // Golden Keys: only rebuild the 0x06a2 array when the count
            // actually changed. An untouched count preserves the original
            // 256-entry array byte-for-byte.
            if (this._HasGoldenKeys == true &&
                this._GoldenKeys != this._GoldenKeysLoaded)
            {
                profile.SetGoldenKeys(this._GoldenKeys);
            }
            // Bonus stats: only rewrite the 0x048f string when a token
            // count actually changed. Untouched counts preserve the
            // original string byte-for-byte.
            if (this._HasBonusStats == true &&
                this._BonusTokensLoaded != null &&
                this.BonusTokensChanged() == true)
            {
                var tokens = new uint[this._BonusStats.Count];
                for (int i = 0; i < tokens.Length; i++)
                {
                    tokens[i] = this._BonusStats[i].Tokens;
                }
                profile.SetBadassBonusTokens(tokens);
            }
            // Heads & skins: apply the DLC Unlocks tab's unlock-all
            // request. TryUnlockAllCustomizations fills 0x062c with
            // 0xFF and is a no-op when the bytes are already all-0xFF,
            // so an untouched profile keeps its original record.
            if (this._UnlockCustomizationsRequested == true &&
                this._HasCustomizationRecord == true)
            {
                profile.TryUnlockAllCustomizations();
            }
        }

        private bool BonusTokensChanged()
        {
            if (this._BonusStats.Count != this._BonusTokensLoaded.Length)
            {
                return true;
            }
            for (int i = 0; i < this._BonusStats.Count; i++)
            {
                if (this._BonusStats[i].Tokens != this._BonusTokensLoaded[i])
                {
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>
    /// One Badass bonus stat row: the token count the profile
    /// stores and the percentage the game shows for it
    /// (round(tokens ^ 0.75, 1)). Editing either side converts to
    /// the other; the token count is the stored truth, so a typed
    /// percentage lands on the nearest token count and the box
    /// then shows the percentage that count produces.
    /// </summary>
    internal class BadassBonusStatViewModel : PropertyChangedBase
    {
        private readonly string _Name;
        private uint _Tokens;
        private bool _Syncing;

        public BadassBonusStatViewModel(string name, uint tokens)
        {
            this._Name = name;
            this._Tokens = tokens;
        }

        public event EventHandler TokensChanged;

        public string Name
        {
            get { return this._Name; }
        }

        public uint Tokens
        {
            get { return this._Tokens; }
            set
            {
                if (this._Tokens != value)
                {
                    this._Tokens = value;
                    this.NotifyOfPropertyChange(nameof(Tokens));
                    this.NotifyOfPropertyChange(nameof(TokensValue));
                    if (this._Syncing == false)
                    {
                        this.NotifyOfPropertyChange(nameof(Percent));
                    }
                    var handler = this.TokensChanged;
                    if (handler != null)
                    {
                        handler(this, EventArgs.Empty);
                    }
                }
            }
        }

        // DoubleUpDown binds doubles; the token count itself never
        // exceeds uint range, and whole numbers survive the double
        // round-trip exactly at these magnitudes.
        public double TokensValue
        {
            get { return this._Tokens; }
            set
            {
                double clamped = Math.Max(0, Math.Min(uint.MaxValue, value));
                this.Tokens = (uint)Math.Round(clamped);
            }
        }

        public double Percent
        {
            get { return ProfileData.BadassBonusPercent(this._Tokens); }
            set
            {
                uint tokens = ProfileData.BadassBonusTokensForPercent(value);
                if (tokens != this._Tokens)
                {
                    this._Syncing = true;
                    this.Tokens = tokens;
                    this._Syncing = false;
                    this.NotifyOfPropertyChange(nameof(TokensValue));
                }
                this.NotifyOfPropertyChange(nameof(Percent));
            }
        }
    }
}
