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

// Added 2026-11-30 (TJRitz fork): TJ's Picks — Terry's recommendation
// page. Three things on it: his Perfect parts (one entry per weapon type,
// Preset 1 / Preset 2, applied to every gun of that type in the backpack
// AND the bank; v1.1 adds the all-types Preset 1/2 entries and the SMG
// HH/DH/HD grip/stock variants, mirroring the Backpack/Bank TJ's Presets
// menu), his theme pick (Kiss Land), and his settings pick.
// The page is not tied to one tab, so the Perfect buttons cover both
// tabs at once. The theme and settings picks work with no save open;
// the Perfect buttons stay disabled until there is one.
//
// Added 2026-12-02: Hybrid Presets (NAureliosV's ask) — surgical
// one-click part swaps for famous hybrid combos on specific guns,
// applied to the gun selected in the Backpack tab. The preset
// definitions and the apply logic live in Helpers/HybridPresets.cs;
// this page only shows the cards and routes the click. Every
// preset is unverified until Terry tests it in-game, and the
// section says so.
//
// The Perfect part paths live in the shared Helpers/TJPerfect.cs
// — this page NEVER hardcodes part paths. Contract:
//   internal static class TJPerfect
//   {
//       // Applies the whole Perfect preset for one weapon type to one
//       // gun: sight, grip, stock, accessory 1. Barrel, body, element,
//       // manufacturer, grade and accessory #2 are never touched.
//       // weaponType is the lowercase sync word: "pistol", "smg",
//       // "sniper", "assault rifle", "shotgun", "rocket launcher".
//       // preset is 1 or 2 (the two accessory variants).
//       public static void ApplyPerfect(BaseWeaponViewModel weapon,
//                                       string weaponType,
//                                       int preset);
//   }

using System;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Linq;
using Caliburn.Micro;
using Gibbed.Borderlands2.GameInfo;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(TJRecommendationsViewModel))]
    internal class TJRecommendationsViewModel : PropertyChangedBase
    {
        private BackpackViewModel _Backpack;
        private BankViewModel _Bank;
        private ShellViewModel _Shell;
        private string _Status = string.Empty;
        private readonly BindableCollection<HybridPresetCardViewModel> _HybridPresets =
            new BindableCollection<HybridPresetCardViewModel>();

        [Import(typeof(BackpackViewModel))]
        public BackpackViewModel Backpack
        {
            get { return this._Backpack; }

            set
            {
                if (this._Backpack != null)
                {
                    this._Backpack.PropertyChanged -= this.OnBackpackPropertyChanged;
                }

                this._Backpack = value;

                if (this._Backpack != null)
                {
                    this._Backpack.PropertyChanged += this.OnBackpackPropertyChanged;
                }

                this.NotifyOfPropertyChange(nameof(Backpack));
                this.NotifyOfPropertyChange(nameof(SelectedWeaponText));
            }
        }

        private void OnBackpackPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "SelectedSlot" || string.IsNullOrEmpty(e.PropertyName))
            {
                this.NotifyOfPropertyChange(nameof(SelectedWeaponText));
            }
        }

        [Import(typeof(BankViewModel))]
        public BankViewModel Bank
        {
            get { return this._Bank; }

            set
            {
                this._Bank = value;
                this.NotifyOfPropertyChange(nameof(Bank));
            }
        }

        [Import(typeof(ShellViewModel))]
        public ShellViewModel Shell
        {
            get { return this._Shell; }

            set
            {
                if (this._Shell != null)
                {
                    this._Shell.PropertyChanged -= this.OnShellPropertyChanged;
                }

                this._Shell = value;

                if (this._Shell != null)
                {
                    this._Shell.PropertyChanged += this.OnShellPropertyChanged;
                }

                this.NotifyOfPropertyChange(nameof(Shell));
                this.NotifyOfPropertyChange(nameof(HasSave));
                this.RefreshHybridPresets();
            }
        }

        private void OnShellPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "SaveFile" || string.IsNullOrEmpty(e.PropertyName))
            {
                this.NotifyOfPropertyChange(nameof(HasSave));
                this.NotifyOfPropertyChange(nameof(SelectedWeaponText));
                // A save of the other game may have just opened:
                // the hybrid cards are per-game.
                this.RefreshHybridPresets();
            }
        }

        // True when a save is open. The Perfect buttons need guns to work
        // on, so they stay disabled until there is one; the theme and
        // settings picks work with no save open.
        public bool HasSave
        {
            get { return this._Shell != null && this._Shell.SaveFile != null; }
        }

        public string Status
        {
            get { return this._Status; }
            set
            {
                if (this._Status != value)
                {
                    this._Status = value;
                    this.NotifyOfPropertyChange(nameof(Status));
                }
            }
        }

        // The lowercase sync type of a weapon ("shotgun", "pistol", "smg",
        // "sniper", "assault rifle", "rocket launcher"), from its
        // WeaponType. Mirrors BackpackViewModel.GetWeaponSyncType, which
        // is private to that file — same lookup, same words.
        private static string GetWeaponSyncType(BaseWeaponViewModel weapon)
        {
            if (weapon == null)
            {
                return null;
            }

            if (InfoManager.WeaponTypes.TryGetValue(weapon.WeaponType, out var definition) == false)
            {
                return null;
            }

            switch (definition.Type)
            {
                case WeaponType.Shotgun:
                    return "shotgun";
                case WeaponType.Pistol:
                    return "pistol";
                case WeaponType.SMG:
                    return "smg";
                case WeaponType.SniperRifle:
                    return "sniper";
                case WeaponType.AssaultRifle:
                    return "assault rifle";
                case WeaponType.RocketLauncher:
                    return "rocket launcher";
                case WeaponType.Laser:
                    return "laser";
                default:
                    return null;
            }
        }

        // One entry's buttons all land here: apply that type's Perfect
        // (this preset) to every gun of the type in the backpack and the
        // bank. Parts are set through the normal VM property setters, so
        // the display name, warnings and dirty state all follow.
        private void ApplyPerfectToType(string weaponType, int preset, string singular, string plural)
        {
            if (this.HasSave == false)
            {
                this.Status = "Open a save first — the Perfect needs guns to work on.";
                return;
            }

            if (this.Backpack == null || this.Bank == null)
            {
                this.Status = "The backpack and bank aren't ready yet — try again in a moment.";
                return;
            }

            var backpackCount = 0;
            var bankCount = 0;

            foreach (var weapon in this.Backpack.Slots.OfType<BaseWeaponViewModel>()
                                                  .Where(vm => GetWeaponSyncType(vm) == weaponType))
            {
                TJPerfect.ApplyPerfect(weapon, weaponType, preset);
                backpackCount++;
            }

            foreach (var weapon in this.Bank.Slots.OfType<BaseWeaponViewModel>()
                                              .Where(vm => GetWeaponSyncType(vm) == weaponType))
            {
                TJPerfect.ApplyPerfect(weapon, weaponType, preset);
                bankCount++;
            }

            var total = backpackCount + bankCount;
            if (total == 0)
            {
                this.Status = string.Format(
                    "No {0} in the backpack or bank — nothing to change.",
                    plural);
                return;
            }

            this.Status = string.Format(
                "TJ's Preset {0} on {1} {2} ({3} in the backpack, {4} in the bank).",
                preset,
                total,
                total == 1 ? singular : plural,
                backpackCount,
                bankCount);
        }

        public void ApplyPistolPreset1()
        {
            this.ApplyPerfectToType("pistol", 1, "pistol", "pistols");
        }

        public void ApplyPistolPreset2()
        {
            this.ApplyPerfectToType("pistol", 2, "pistol", "pistols");
        }

        public void ApplySmgPreset1()
        {
            this.ApplyPerfectToType("smg", 1, "SMG", "SMGs");
        }

        public void ApplySmgPreset2()
        {
            this.ApplyPerfectToType("smg", 2, "SMG", "SMGs");
        }

        public void ApplySniperPreset1()
        {
            this.ApplyPerfectToType("sniper", 1, "sniper rifle", "sniper rifles");
        }

        public void ApplySniperPreset2()
        {
            this.ApplyPerfectToType("sniper", 2, "sniper rifle", "sniper rifles");
        }

        public void ApplyAssaultRiflePreset1()
        {
            this.ApplyPerfectToType("assault rifle", 1, "assault rifle", "assault rifles");
        }

        public void ApplyAssaultRiflePreset2()
        {
            this.ApplyPerfectToType("assault rifle", 2, "assault rifle", "assault rifles");
        }

        public void ApplyShotgunPreset1()
        {
            this.ApplyPerfectToType("shotgun", 1, "shotgun", "shotguns");
        }

        public void ApplyShotgunPreset2()
        {
            this.ApplyPerfectToType("shotgun", 2, "shotgun", "shotguns");
        }

        public void ApplyRocketLauncherPreset1()
        {
            this.ApplyPerfectToType("rocket launcher", 1, "rocket launcher", "rocket launchers");
        }

        public void ApplyRocketLauncherPreset2()
        {
            this.ApplyPerfectToType("rocket launcher", 2, "rocket launcher", "rocket launchers");
        }

        // v1.1: the all-types entries, mirroring the top of the
        // Backpack/Bank TJ's Presets menu ("Preset 1/2 — all
        // selected"): every gun in the backpack and bank gets the
        // preset for its own type. The menu scopes to selected/ticked
        // guns; this page covers both tabs whole, like the per-type
        // entries above.
        private void ApplyPerfectToAllTypes(int preset)
        {
            if (this.HasSave == false)
            {
                this.Status = "Open a save first — the Perfect needs guns to work on.";
                return;
            }

            if (this.Backpack == null || this.Bank == null)
            {
                this.Status = "The backpack and bank aren't ready yet — try again in a moment.";
                return;
            }

            var backpackCount = 0;
            var bankCount = 0;

            foreach (var weapon in this.Backpack.Slots.OfType<BaseWeaponViewModel>())
            {
                var weaponType = GetWeaponSyncType(weapon);
                if (weaponType == null)
                {
                    continue;
                }
                TJPerfect.ApplyPerfect(weapon, weaponType, preset);
                backpackCount++;
            }

            foreach (var weapon in this.Bank.Slots.OfType<BaseWeaponViewModel>())
            {
                var weaponType = GetWeaponSyncType(weapon);
                if (weaponType == null)
                {
                    continue;
                }
                TJPerfect.ApplyPerfect(weapon, weaponType, preset);
                bankCount++;
            }

            var total = backpackCount + bankCount;
            if (total == 0)
            {
                this.Status = "No guns in the backpack or bank — nothing to change.";
                return;
            }

            this.Status = string.Format(
                "TJ's Preset {0} on {1} {2} ({3} in the backpack, {4} in the bank), each by its own type.",
                preset,
                total,
                total == 1 ? "gun" : "guns",
                backpackCount,
                bankCount);
        }

        public void ApplyAllPreset1()
        {
            this.ApplyPerfectToAllTypes(1);
        }

        public void ApplyAllPreset2()
        {
            this.ApplyPerfectToAllTypes(2);
        }

        // v1.1: the SMG grip/stock variants from the TJ's Presets
        // menu. The code is grip then stock (H = Hyperion, D = Dahl);
        // DD is Preset 1's Dahl/Dahl above, so the extra buttons are
        // HH, DH and HD. Like the menu, the variants carry the
        // Preset 1 damage accessory — there are no flying variants.
        // Sight stays Maliwan (TJPerfect.ApplySmgVariantCounted).
        private void ApplySmgVariantToType(string grip, string stock, string variantLabel)
        {
            if (this.HasSave == false)
            {
                this.Status = "Open a save first — the Perfect needs guns to work on.";
                return;
            }

            if (this.Backpack == null || this.Bank == null)
            {
                this.Status = "The backpack and bank aren't ready yet — try again in a moment.";
                return;
            }

            var backpackCount = 0;
            var bankCount = 0;

            foreach (var weapon in this.Backpack.Slots.OfType<BaseWeaponViewModel>()
                                                  .Where(vm => GetWeaponSyncType(vm) == "smg"))
            {
                int skippedParts;
                TJPerfect.ApplySmgVariantCounted(weapon, grip, stock, 1, out skippedParts);
                backpackCount++;
            }

            foreach (var weapon in this.Bank.Slots.OfType<BaseWeaponViewModel>()
                                              .Where(vm => GetWeaponSyncType(vm) == "smg"))
            {
                int skippedParts;
                TJPerfect.ApplySmgVariantCounted(weapon, grip, stock, 1, out skippedParts);
                bankCount++;
            }

            var total = backpackCount + bankCount;
            if (total == 0)
            {
                this.Status = "No SMGs in the backpack or bank — nothing to change.";
                return;
            }

            this.Status = string.Format(
                "TJ's Preset 1 {0} on {1} {2} ({3} in the backpack, {4} in the bank).",
                variantLabel,
                total,
                total == 1 ? "SMG" : "SMGs",
                backpackCount,
                bankCount);
        }

        public void ApplySmgHH()
        {
            this.ApplySmgVariantToType("Hyperion", "Hyperion", "HH");
        }

        public void ApplySmgDH()
        {
            this.ApplySmgVariantToType("Dahl", "Hyperion", "DH");
        }

        public void ApplySmgHD()
        {
            this.ApplySmgVariantToType("Hyperion", "Dahl", "HD");
        }

        // Hybrid Presets (2026-12-02): the cards for the current
        // game. Rebuilt when a save opens, because opening a save
        // can switch the game.
        public BindableCollection<HybridPresetCardViewModel> HybridPresetCards
        {
            get { return this._HybridPresets; }
        }

        private void RefreshHybridPresets()
        {
            this._HybridPresets.Clear();
            foreach (var preset in HybridPresets.GetForCurrentGame())
            {
                this._HybridPresets.Add(new HybridPresetCardViewModel(preset, this));
            }
            this.RefreshHybridCardStates();
        }

        private void RefreshHybridCardStates()
        {
            foreach (var card in this._HybridPresets)
            {
                card.CanApply = this.HasSave;
            }
        }

        // Which gun a hybrid preset would land on right now: the
        // Backpack tab's selected slot. Shown above the cards so
        // there is no guessing.
        public string SelectedWeaponText
        {
            get
            {
                var slot = this._Backpack == null ? null : this._Backpack.SelectedSlot;
                var weapon = slot as BaseWeaponViewModel;
                if (weapon != null)
                {
                    return string.Format("Selected in Backpack: {0}", weapon.DisplayName);
                }
                if (slot != null)
                {
                    return "Selected in Backpack: an item, not a gun — hybrid presets need a gun selected.";
                }
                return "No gun selected — pick one in the Backpack tab first, then come back and apply a preset.";
            }
        }

        // One card's Apply button lands here. The swap itself is
        // HybridPresets.Apply; this only routes the selected gun
        // in and the result message out. A mismatched gun is a
        // warning, never a silent edit.
        public void ApplyHybridPreset(HybridPresets.HybridPreset preset)
        {
            if (this.HasSave == false)
            {
                this.Status = "Open a save first — hybrid presets need a gun to work on.";
                return;
            }

            if (this.Backpack == null)
            {
                this.Status = "The backpack isn't ready yet — try again in a moment.";
                return;
            }

            var slot = this.Backpack.SelectedSlot;
            var weapon = slot as BaseWeaponViewModel;
            if (weapon == null && slot != null)
            {
                this.Status = string.Format(
                    "The selected slot holds an item, not a gun — select a {0} in the Backpack tab and try again. Nothing was changed.",
                    preset.BaseWeaponName);
                return;
            }

            var result = HybridPresets.Apply(preset, weapon);
            this.Status = result.Message;
            this.NotifyOfPropertyChange(nameof(SelectedWeaponText));
        }

        // TJ's theme pick (Nov 30, 2026): Kiss Land. Set the category
        // first: the Settings theme box lists only the current
        // category's themes, so changing Theme first would leave the
        // box pointing at a list that no longer contains the theme,
        // and it comes back blank.
        public void ApplyTheme()
        {
            SettingsViewModel.Current.ThemeCategory = "Weeknd Albums";
            SettingsViewModel.Current.Theme = "Kiss Land";
            this.Status = "Theme set to Kiss Land — TJ's pick.";
        }

        // TJ's settings pick: the settings-batch defaults he approved.
        // Each setter saves, so setting all seven writes the file.
        public void ApplySettings()
        {
            var settings = SettingsViewModel.Current;
            settings.CheckForUpdatesOnStartup = true;
            settings.AutoBackupOnOpen = true;
            settings.RememberLastFolder = true;
            settings.ConfirmBeforeOverwrite = false;
            settings.UiSize = "Medium";
            settings.CustomTitleFont = "Segoe UI";
            settings.NavigationStyle = "Dropdown";
            this.Status = "TJ's settings applied: updates check on, auto-backup on, remember last folder on, overwrite confirm off, Medium text, Segoe UI title font, dropdown navigation.";
        }
    }

    // One hybrid preset card on TJ's Picks. The card carries its
    // own Apply action (the DlcUnlocks card pattern): Caliburn
    // routes the click here, and the card hands the preset to the
    // page, which owns the selected gun and the status line.
    internal class HybridPresetCardViewModel : PropertyChangedBase
    {
        private readonly HybridPresets.HybridPreset _Preset;
        private readonly TJRecommendationsViewModel _Page;
        private bool _CanApply;

        public HybridPresetCardViewModel(
            HybridPresets.HybridPreset preset,
            TJRecommendationsViewModel page)
        {
            this._Preset = preset;
            this._Page = page;
        }

        public string Name
        {
            get { return this._Preset.Name; }
        }

        public string BaseWeaponText
        {
            get { return string.Format("Base weapon: {0}", this._Preset.BaseWeaponName); }
        }

        public string SwapText
        {
            get { return this._Preset.SwapText; }
        }

        public string StatusLabel
        {
            get { return this._Preset.StatusLabel; }
        }

        public bool CanApply
        {
            get { return this._CanApply; }
            set
            {
                if (this._CanApply == value)
                {
                    return;
                }
                this._CanApply = value;
                this.NotifyOfPropertyChange(nameof(CanApply));
            }
        }

        public void ApplyHybrid()
        {
            this._Page.ApplyHybridPreset(this._Preset);
        }
    }
}
