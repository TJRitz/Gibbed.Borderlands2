// Mods section (2026-12-05, TJRitz fork): everything that
// changes the game itself, in one place — Game Patches
// (moved from Settings), Text Mods (moved from Settings and
// upgraded with real BLCMM categories), and SDK Mods (new).
// Settings keeps editor-only preferences. The three cards
// share one game selector (Game Patches' GamePatchGame).

using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveEdit.Games;
using Microsoft.Win32;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(ModsViewModel))]
    internal sealed class ModsViewModel : TjPropertyChangedBase
    {
        public ModsViewModel()
        {
            this.InitializeGamePatch();
        }

        // Console status up top: text mods and several game
        // patches need the in-game console, so its state is
        // the first thing the Mods section shows.
        // Borderlands 3, Wonderlands and Borderlands 4 have
        // no Game Patches / Text Mods / SDK Mods in this
        // editor: the Mods section shows one plain card for
        // them and nothing here touches their exe. The name
        // predates Borderlands 4 joining the same exclusion.
        private bool IsOakModsGame
        {
            get
            {
                return this.GamePatchGame == GameKind.Borderlands3 ||
                       this.GamePatchGame == GameKind.Wonderlands ||
                       this.GamePatchGame == GameKind.Borderlands4;
            }
        }

        public string ModsConsoleStatusText
        {
            get
            {
                if (this.IsOakModsGame == true)
                {
                    var module = GameModules.For(this.GamePatchGame);
                    return module.DisplayName + " Game Patches, Text Mods and SDK Mods do not apply in this editor yet. Nothing on this page will touch " + module.ExeFileName + " while " + module.DisplayName + " is the active game.";
                }

                if (this.GamePatchGame == GameKind.Borderlands1)
                {
                    if (this._Bl1ConsoleIniFound == false)
                    {
                        return "In-game console: Borderlands 1 config not found yet — launch the game once, then set the console key in the Game Patches card below.";
                    }

                    return this._Bl1ConsoleKey == null
                        ? "In-game console: no key set yet — set one in the Game Patches card below. Borderlands 1 patches here are config-file edits, each backed up first."
                        : "In-game console key: " + this._Bl1ConsoleKey + " — Borderlands 1 patches here are config-file edits (console key, startup movies, launcher), each backed up first.";
                }

                var exePath = SettingsViewModel.CurrentGameExePath(this.GamePatchGame);
                if (string.IsNullOrEmpty(exePath) == true)
                {
                    return "Pick your game exe in the Game Patches card below to see console status.";
                }

                switch (this._ConsoleSetState)
                {
                    case GamePatcher.PatchState.Disabled:
                        return "In-game console: ON — text mods can run (exec TJMods in game).";
                    case GamePatcher.PatchState.Enabled:
                        return "In-game console: OFF — enable it in the Game Patches card below; text mods need it.";
                    case GamePatcher.PatchState.Ambiguous:
                        return "In-game console: mixed state — use the Game Patches card below to set it cleanly.";
                    default:
                        return "In-game console: not found in this exe (see the Game Patches card below).";
                }
            }
        }

        private void OpenFolder(string path, bool create)
        {
            try
            {
                if (create == true)
                {
                    Directory.CreateDirectory(path);
                }

                System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Open folder failed: " + path, ex);
            }
        }

        // Added 2026-12-01 (TJRitz fork): Game Patches. The editor
        // can disable the game's item sanity check itself (the
        // same hex edit OpenBLCMM / the Hex Multitool do), so
        // hybrid and modded gear from Custom Items survives
        // loading without a separate tool. GamePatcher does the
        // work; this is just the Settings card around it. The
        // backup/restore path is spelled out in the card so it is
        // obvious where the original exe went.

        // Which game this card is showing, in release order
        // (0 = Borderlands 1, 1 = Borderlands 2, 2 = The
        // Pre-Sequel, 3 = Borderlands 3, 4 = Wonderlands,
        // 5 = Borderlands 4). Defaults to the game
        // of the open save.
        // Borderlands 1 patches are INI-only (console key,
        // startup movies, Enhanced launcher); the byte-patch
        // rows below belong to Borderlands 2 / The Pre-Sequel.
        private int _GamePatchGameIndex = -1;

        // The toolbar's game selection is the one source
        // of truth for every Mods card (Terry, Dec 6,
        // 2026: "just use the one up top in the toolbar
        // for the selection for both and get rid of the
        // game selection in the patches altogether"). The
        // index is derived from the toolbar game; there
        // is no in-card selector to diverge.
        private static int ToolbarGameIndex()
        {
            return GameModules.Current.Kind == GameKind.Borderlands1 ? 0 :
                GameModules.Current.Kind == GameKind.PreSequel ? 2 :
                GameModules.Current.Kind == GameKind.Borderlands3 ? 3 :
                GameModules.Current.Kind == GameKind.Wonderlands ? 4 :
                GameModules.Current.Kind == GameKind.Borderlands4 ? 5 : 1;
        }

        public int GamePatchGameIndex
        {
            get { return ToolbarGameIndex(); }

            set
            {
                // No in-card selector binds this any more;
                // a stray set just re-syncs to the toolbar.
                this.FollowCurrentGame();
            }
        }

        // The Game Patches card's target line: which game
        // (and BL1 edition) every switch, deploy and
        // install on this page acts on, with the exe it
        // will touch. Follows the toolbar live.
        public string PatchTargetText
        {
            get
            {
                switch (this.GamePatchGame)
                {
                    case GameKind.Borderlands1:
                        return "Patching: " +
                            GamePatcher.Bl1EditionName(this.Bl1Edition) +
                            (this._Bl1ExePath != null
                                ? " — " + this._Bl1ExePath
                                : " — not found on this PC (install it in Steam, then Check Again)");
                    case GameKind.PreSequel:
                        return "Patching: Borderlands: The Pre-Sequel" +
                            (string.IsNullOrEmpty(this.GameExePath) == false
                                ? " — " + this.GameExePath
                                : " — exe not found yet");
                    case GameKind.Borderlands3:
                    case GameKind.Wonderlands:
                    case GameKind.Borderlands4:
                        var oakModule = GameModules.For(this.GamePatchGame);
                        return oakModule.DisplayName + ": Game Patches, Text Mods and SDK Mods do not apply in this editor yet — nothing here patches " + oakModule.ExeFileName + ".";
                    default:
                        return "Patching: Borderlands 2" +
                            (string.IsNullOrEmpty(this.GameExePath) == false
                                ? " — " + this.GameExePath
                                : " — exe not found yet");
                }
            }
        }

        private void ApplyGameIndex(int value)
        {
            this._GamePatchGameIndex = value;
            this.NotifyOfPropertyChange(nameof(GamePatchGameIndex));
            this.NotifyOfPropertyChange(nameof(PatchTargetText));
            this.NotifyOfPropertyChange(nameof(GameExePath));
            this.NotifyOfPropertyChange(nameof(GamePatchExeName));
            this.NotifyOfPropertyChange(nameof(BytePatchVisibility));
            this.NotifyOfPropertyChange(nameof(Bl1Visibility));
            this.NotifyOfPropertyChange(nameof(TextModsNormalVisibility));
            this.NotifyOfPropertyChange(nameof(TextModsBl1Visibility));
            this.NotifyOfPropertyChange(nameof(SdkNormalVisibility));
            this.NotifyOfPropertyChange(nameof(SdkBl1Visibility));
            this.NotifyOfPropertyChange(nameof(OakModsVisibility));
            this.NotifyOfPropertyChange(nameof(ModsCardsVisibility));
            this.InitializeGamePatch();
            this.EnsureTextModsLoaded();
            this.EnsureSdkModsLoaded();
            this.NotifyOfPropertyChange(nameof(ModsConsoleStatusText));
        }

        // 1.4.1: the Mods cards follow the shell's game. The
        // index used to initialize once from the open save's
        // game and never follow shell switches, so picking
        // Borderlands 1 in the shell still showed Borderlands 2
        // mods. The shell calls this after every game switch.
        public void FollowCurrentGame()
        {
            var index = ToolbarGameIndex();
            if (this._GamePatchGameIndex != index)
            {
                this.ApplyGameIndex(index);
            }
            else
            {
                this.NotifyOfPropertyChange(nameof(PatchTargetText));
            }
        }

        private GameKind GamePatchGame
        {
            get
            {
                switch (this.GamePatchGameIndex)
                {
                    case 0:
                        return GameKind.Borderlands1;
                    case 2:
                        return GameKind.PreSequel;
                    case 3:
                        return GameKind.Borderlands3;
                    case 4:
                        return GameKind.Wonderlands;
                    case 5:
                        return GameKind.Borderlands4;
                    default:
                        return GameKind.Borderlands2;
                }
            }
        }

        public string GamePatchExeName
        {
            get
            {
                switch (this.GamePatchGame)
                {
                    case GameKind.Borderlands1:
                        return this.Bl1Edition == GamePatcher.Bl1Edition.Enhanced
                            ? "BorderlandsGOTY.exe"
                            : "Borderlands.exe";
                    case GameKind.PreSequel:
                        return "BorderlandsPreSequel.exe";
                    case GameKind.Borderlands3:
                        return "Borderlands3.exe";
                    case GameKind.Wonderlands:
                        return "Wonderlands.exe";
                    case GameKind.Borderlands4:
                        return "Borderlands4.exe";
                    default:
                        return "Borderlands2.exe";
                }
            }
        }

        public Visibility BytePatchVisibility
        {
            get
            {
                return this.GamePatchGame == GameKind.Borderlands1 ||
                       this.IsOakModsGame
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        // Borderlands 3 / Wonderlands (2026-12-18): the Mods cards below
        // are Borderlands 1 / 2 / Pre-Sequel systems. While
        // Borderlands 3 is active they hide entirely and one
        // plain card says so, instead of showing Borderlands 2
        // patches under a Borderlands 3 toolbar selection.
        public Visibility OakModsVisibility
        {
            get
            {
                return this.IsOakModsGame
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Visibility ModsCardsVisibility
        {
            get
            {
                return this.IsOakModsGame
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        public Visibility Bl1Visibility
        {
            get
            {
                return this.GamePatchGame == GameKind.Borderlands1
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        private GamePatcher.PatchState _WeaponPatchState = GamePatcher.PatchState.ExeMissing;
        private GamePatcher.PatchState _ItemPatchState = GamePatcher.PatchState.NotCovered;
        private bool _GameBackupExists;
        private string _GamePatchStatusText = "";
        private string _GamePatchBackupText = "";
        private string _ItemDiagnosticKey = "";

        // Console card state (the `set` command, the auto-`say`
        // prefix, and the WillowInput.ini console key),
        // refreshed together with the sanity state.
        private GamePatcher.PatchState _ConsoleSetState = GamePatcher.PatchState.ExeMissing;
        private GamePatcher.PatchState _ConsoleSayState = GamePatcher.PatchState.ExeMissing;
        private bool _ConsoleSayStringPatched;
        private bool _ConsoleSayCodeForm;
        private string _ConsoleCurrentKey;
        private bool _ConsoleIniFound;
        private bool _ConsoleIniBackupExists;
        private bool _DragonKeepStandalone;
        private string _ConsoleStatusText = "";
        private List<string> _ConsoleKeyOptions =
            new List<string>(GamePatcher.ConsoleKeyNames);
        private int _SelectedConsoleKeyIndex;
        private bool _ConsoleKeySelectionInitialized;

        // Array-limit card state (the 100-entry cap and its
        // truncation warning), refreshed together with the
        // sanity state. The Legacy flags mean an older tool's
        // bytes removed the cap; Remove upgrades them.
        private GamePatcher.PatchState _ArrayLimitState = GamePatcher.PatchState.ExeMissing;
        private GamePatcher.PatchState _ArrayMessageState = GamePatcher.PatchState.ExeMissing;
        private bool _ArrayLimitLegacy;
        private bool _ArrayMessageLegacy;
        private string _ArrayLimitStatusText = "";

        // Infinite-ammo card state (the pool clamp site
        // and its routine site), refreshed together with
        // the sanity state.
        private GamePatcher.PatchState _InfiniteAmmoClampState = GamePatcher.PatchState.ExeMissing;
        private GamePatcher.PatchState _InfiniteAmmoCaveState = GamePatcher.PatchState.ExeMissing;
        private string _InfiniteAmmoStatusText = "";

        // Currency-cap card state (the per-currency caps in
        // the exe's constant table), refreshed together with
        // the sanity state. Values align with
        // GamePatcher.CurrencySlotNames for the shown game;
        // the input fields reset to the exe's current caps
        // on every refresh.
        private GamePatcher.PatchState _CurrencyState = GamePatcher.PatchState.ExeMissing;
        private int[] _CurrencyValues;
        private bool _CurrencyHasRecord;
        private string _CurrencyStatusText = "";
        private string _CashCapInput = "";
        private string _EridiumCapInput = "";
        private string _MoonstoneCapInput = "";
        private string _TorgueCapInput = "";
        private string _SeraphCapInput = "";

        // Backpack/bank space card state, same refresh. The
        // space takes over in game once the matching SDUs
        // are bought.
        private GamePatcher.PatchState _BackpackState = GamePatcher.PatchState.ExeMissing;
        private int _BackpackSpaceValue;
        private int _VaultSpaceValue;
        private bool _BackpackHasRecord;
        private string _BackpackStatusText = "";
        private string _BackpackSpaceInput = "";
        private string _VaultSpaceInput = "";

        // Max-level card state, same refresh. StockMax is
        // version-exact once an exe resolves (72 on
        // pre-Lilith Borderlands 2 builds, else 80 / 70).
        private GamePatcher.PatchState _MaxLevelState = GamePatcher.PatchState.ExeMissing;
        private int _MaxLevelCurrent;
        private int _MaxLevelStock;
        private bool _MaxLevelCanRestore;
        private bool _MaxLevelHasRecord;
        private string _MaxLevelStatusText = "";
        private string _MaxLevelInput = "";

        // Borderlands 1 card state (INI-only patches),
        // refreshed whenever Borderlands 1 is the shown game
        // or its edition changes. The edition itself is
        // picked in the toolbar dropdown beside the game
        // selector (SettingsViewModel.CurrentBl1Edition —
        // remembered, defaulting to the installed edition);
        // every BL1 surface here reads that one choice.
        private string _Bl1ConsoleKey;
        private bool _Bl1ConsoleIniFound;
        private bool _Bl1ConsoleBackupExists;
        private bool? _Bl1MoviesSkipped;
        private string _Bl1MoviesNote = "";
        private bool _Bl1MoviesCanSkip;
        private bool _Bl1MoviesCanRestore;
        private bool? _Bl1LauncherDisabled;
        private bool? _Bl1FallDamageRemoved;
        private bool? _Bl1InfiniteAmmoOn;
        private bool? _Bl1BottomlessPoolsOn;
        private bool? _Bl1CalmFlourishOn;
        private string _Bl1FallDamageExecKey;
        private string _Bl1ExePath;
        private string _Bl1StatusText = "";
        private List<string> _Bl1ConsoleKeyOptions =
            new List<string>(GamePatcher.ConsoleKeyNames);
        private int _Bl1SelectedConsoleKeyIndex;
        private bool _Bl1ConsoleKeySelectionInitialized;

        private GamePatcher.Bl1Edition Bl1Edition
        {
            get { return SettingsViewModel.CurrentBl1Edition; }
        }

        // The toolbar edition dropdown changed: every BL1
        // surface re-reads the newly picked edition.
        public void OnBl1EditionChanged()
        {
            this._Bl1ConsoleKeySelectionInitialized = false;
            this.NotifyOfPropertyChange(nameof(Bl1EditionNameText));
            this.NotifyOfPropertyChange(nameof(GamePatchExeName));
            this.NotifyOfPropertyChange(nameof(Bl1LauncherVisibility));
            this.NotifyOfPropertyChange(nameof(Bl1LauncherNoteVisibility));
            this.NotifyOfPropertyChange(nameof(Bl1HugeBackpackFixStatusText));
            this.NotifyOfPropertyChange(nameof(Bl1MoveInFfylStatusText));
            this.NotifyOfPropertyChange(nameof(CanGetBl1HugeBackpackFix));
            this.RefreshBl1StateInternal();
            this.NotifyOfPropertyChange(nameof(ModsConsoleStatusText));
            // The BL1 Text Mods and SDK Mods cards follow
            // the same edition selector.
            this.EnsureBl1TextModsLoaded();
            this.EnsureSdkModsLoaded();
        }

        // Names the edition the toolbar dropdown picked.
        // The card's target line (PatchTargetText) is the
        // main surface; this stays as the edition echo
        // inside the BL1 section.
        public string Bl1EditionNameText
        {
            get
            {
                return "Edition: " +
                    GamePatcher.Bl1EditionName(this.Bl1Edition) +
                    " (the toolbar selection — every card on this page follows it).";
            }
        }

        public string Bl1InstalledText
        {
            get
            {
                if (this._Bl1ExePath != null)
                {
                    return GamePatcher.Bl1EditionName(this.Bl1Edition) +
                        " found — " + this._Bl1ExePath;
                }

                var other = this.Bl1Edition == GamePatcher.Bl1Edition.Enhanced
                    ? GamePatcher.Bl1Edition.Original
                    : GamePatcher.Bl1Edition.Enhanced;
                if (GamePatcher.FindBl1Exe(other) != null)
                {
                    return GamePatcher.Bl1EditionName(this.Bl1Edition) +
                        " was not found on this PC. " +
                        GamePatcher.Bl1EditionName(other) +
                        " is installed — switch the edition dropdown in the toolbar.";
                }

                return GamePatcher.Bl1EditionName(this.Bl1Edition) +
                    " was not found on this PC — install it (Steam), then the switches below can work. The config-file patches still apply once the game has run once.";
            }
        }

        public string Bl1ConsoleStatusText
        {
            get
            {
                if (this._Bl1ConsoleIniFound == false)
                {
                    return "console key: WillowInput.ini not found — launch Borderlands 1 once so it creates its config files, then set the key here.";
                }

                if (this._Bl1ConsoleKey == null)
                {
                    return "console key: not set in WillowInput.ini yet — pick a key below and set it.";
                }

                return "console key: " + this._Bl1ConsoleKey + " (in WillowInput.ini).";
            }
        }

        public List<string> Bl1ConsoleKeyOptions
        {
            get { return this._Bl1ConsoleKeyOptions; }
        }

        public int Bl1SelectedConsoleKeyIndex
        {
            get { return this._Bl1SelectedConsoleKeyIndex; }

            set
            {
                if (value < 0 || value >= this._Bl1ConsoleKeyOptions.Count ||
                    this._Bl1SelectedConsoleKeyIndex == value)
                {
                    return;
                }

                this._Bl1SelectedConsoleKeyIndex = value;
                this.NotifyOfPropertyChange(nameof(Bl1SelectedConsoleKeyIndex));
                this.NotifyOfPropertyChange(nameof(CanBl1SetConsoleKey));
            }
        }

        private string Bl1SelectedConsoleKey
        {
            get
            {
                return this._Bl1SelectedConsoleKeyIndex >= 0 &&
                    this._Bl1SelectedConsoleKeyIndex < this._Bl1ConsoleKeyOptions.Count
                    ? this._Bl1ConsoleKeyOptions[this._Bl1SelectedConsoleKeyIndex]
                    : "Tilde";
            }
        }

        public bool CanBl1SetConsoleKey
        {
            get
            {
                return this._Bl1ConsoleIniFound == true &&
                    string.Equals(
                        this._Bl1ConsoleKey, this.Bl1SelectedConsoleKey,
                        StringComparison.OrdinalIgnoreCase) == false;
            }
        }

        public bool CanBl1RestoreConsoleKey
        {
            get { return this._Bl1ConsoleBackupExists; }
        }

        public string Bl1MoviesStatusText
        {
            get
            {
                if (this._Bl1MoviesSkipped == null)
                {
                    return "startup movies: WillowEngine.ini not found — launch Borderlands 1 once so it creates its config files.";
                }

                var text = this._Bl1MoviesSkipped == true
                    ? "startup movies: skipped — the game goes straight to the menu."
                    : "startup movies: on — the intro movies play at launch.";
                if (string.IsNullOrEmpty(this._Bl1MoviesNote) == false)
                {
                    text += "\n" + this._Bl1MoviesNote;
                }

                return text;
            }
        }

        public bool CanBl1SkipStartupMovies
        {
            get { return this._Bl1MoviesCanSkip; }
        }

        public bool CanBl1RestoreStartupMovies
        {
            get { return this._Bl1MoviesCanRestore; }
        }

        public Visibility Bl1LauncherVisibility
        {
            get
            {
                return this.Bl1Edition == GamePatcher.Bl1Edition.Enhanced
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Visibility Bl1LauncherNoteVisibility
        {
            get
            {
                return this.Bl1Edition == GamePatcher.Bl1Edition.Enhanced
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        public string Bl1LauncherStatusText
        {
            get
            {
                if (this._Bl1LauncherDisabled == null)
                {
                    return "launcher: WillowGame.ini not found — launch Borderlands 1 (GOTY Enhanced) once so it creates its config files.";
                }

                return this._Bl1LauncherDisabled == true
                    ? "launcher: disabled — the game starts straight into Borderlands 1."
                    : "launcher: on — the launcher window shows before the game.";
            }
        }

        public bool CanBl1DisableLauncher
        {
            get
            {
                return this.Bl1Edition == GamePatcher.Bl1Edition.Enhanced &&
                    this._Bl1LauncherDisabled == false;
            }
        }

        public bool CanBl1RestoreLauncher
        {
            get
            {
                return this.Bl1Edition == GamePatcher.Bl1Edition.Enhanced &&
                    this._Bl1LauncherDisabled == true;
            }
        }

        // A one-line note pinned to the switch Terry just
        // clicked (Terry, Dec 6, 2026: a refusal at the
        // card's bottom read as a dead button). Every
        // switch click ends with its outcome named at the
        // switch itself.
        private string _Bl1SwitchNoteKey;
        private string _Bl1SwitchNoteText;

        private string WithSwitchNote(string key, string text)
        {
            return this._Bl1SwitchNoteKey == key &&
                   this._Bl1SwitchNoteText != null
                ? text + " " + this._Bl1SwitchNoteText
                : text;
        }

        private void SetSwitchNote(string key, string note)
        {
            this._Bl1SwitchNoteKey = key;
            this._Bl1SwitchNoteText = note;
        }

        public string Bl1FallDamageStatusText
        {
            get
            {
                if (this._Bl1FallDamageRemoved == null)
                {
                    return this.WithSwitchNote("fall", "fall damage: " + GamePatcher.Bl1EditionName(this.Bl1Edition) + " was not found on this PC — install it (Steam), then this switch can work.");
                }

                if (this._Bl1FallDamageRemoved == true)
                {
                    var apply = this._Bl1FallDamageExecKey != null
                        ? "press " + this._Bl1FallDamageExecKey + " in game to apply it"
                        : "run exec patch.txt from the console in game to apply it";
                    return this.WithSwitchNote("fall", "fall damage: removed — patch.txt raises your fall-speed limit so falls never reach damaging speed; " + apply + ", once per session.");
                }

                return this.WithSwitchNote("fall", "fall damage: on — falls hurt like the base game.");
            }
        }

        public bool CanBl1RemoveFallDamage
        {
            get { return this._Bl1FallDamageRemoved == false; }
        }

        public bool CanBl1RestoreFallDamage
        {
            get { return this._Bl1FallDamageRemoved == true; }
        }

        public string Bl1InfiniteAmmoStatusText
        {
            get
            {
                if (this._Bl1InfiniteAmmoOn == null)
                {
                    return this.WithSwitchNote("ammo", "infinite ammo: " + GamePatcher.Bl1EditionName(this.Bl1Edition) + " was not found on this PC — install it (Steam), then this switch can work.");
                }

                if (this._Bl1InfiniteAmmoOn == true)
                {
                    var apply = this._Bl1FallDamageExecKey != null
                        ? "press " + this._Bl1FallDamageExecKey + " in game after loading in to apply it"
                        : "run exec patch.txt from the console in game after loading in to apply it";
                    return this.WithSwitchNote("ammo", "infinite ammo: on — guns, grenades and Eridan weapons never drain; " + apply + ", and again after fast travel or respawn (the game resets the flag on spawn).");
                }

                return this.WithSwitchNote("ammo", "infinite ammo: off — ammo drains like the base game.");
            }
        }

        public bool CanBl1EnableInfiniteAmmo
        {
            get { return this._Bl1InfiniteAmmoOn == false; }
        }

        public bool CanBl1RestoreInfiniteAmmo
        {
            get { return this._Bl1InfiniteAmmoOn == true; }
        }

        public string Bl1BottomlessPoolsStatusText
        {
            get
            {
                if (this._Bl1BottomlessPoolsOn == null)
                {
                    return this.WithSwitchNote("pools", "bottomless ammo pools: " + GamePatcher.Bl1EditionName(this.Bl1Edition) + " was not found on this PC — install it (Steam), then this switch can work.");
                }

                if (this._Bl1BottomlessPoolsOn == true)
                {
                    var apply = this._Bl1FallDamageExecKey != null
                        ? "press " + this._Bl1FallDamageExecKey + " in game to apply it"
                        : "run exec patch.txt from the console in game to apply it";
                    return this.WithSwitchNote("pools", "bottomless ammo pools: on — the SDU upgrade cap is raised from 6 to 1000; " + apply + ", once per session (the title screen is fine), then use Fill Bottomless Ammo on the Character page.");
                }

                return this.WithSwitchNote("pools", "bottomless ammo pools: off — SDU levels cap at 6 like the base game.");
            }
        }

        public bool CanBl1EnableBottomlessPools
        {
            get { return this._Bl1BottomlessPoolsOn == false; }
        }

        public bool CanBl1RestoreBottomlessPools
        {
            get { return this._Bl1BottomlessPoolsOn == true; }
        }

        public string Bl1CalmFlourishStatusText
        {
            get
            {
                if (this._Bl1CalmFlourishOn == null)
                {
                    return this.WithSwitchNote("calm", "calm inventory flourish: " + GamePatcher.Bl1EditionName(this.Bl1Edition) + " was not found on this PC — install it (Steam), then this switch can work.");
                }

                if (this._Bl1CalmFlourishOn == true)
                {
                    var apply = this._Bl1FallDamageExecKey != null
                        ? "press " + this._Bl1FallDamageExecKey + " in game to apply it"
                        : "run exec patch.txt from the console in game to apply it";
                    return this.WithSwitchNote("calm", "calm inventory flourish: on — the new-slot animation storm is stopped; " + apply + ", once per session before opening the inventory. Partial help for huge backpacks — the full cure is the Huge Backpack Fix mod on the SDK Mods card.");
                }

                return this.WithSwitchNote("calm", "calm inventory flourish: off — the new-slot animation plays like stock (and fires once per slot on first open, which is half of why huge backpacks crash the menu).");
            }
        }

        public bool CanBl1EnableCalmFlourish
        {
            get { return this._Bl1CalmFlourishOn == false; }
        }

        public bool CanBl1RestoreCalmFlourish
        {
            get { return this._Bl1CalmFlourishOn == true; }
        }

        public string Bl1StatusText
        {
            get { return this._Bl1StatusText; }
        }

        private void RefreshBl1StateInternal()
        {
            this.NotifyOfPropertyChange(nameof(PatchTargetText));

            // The byte-patch rows are hidden for Borderlands 1;
            // park their states at ExeMissing so no Borderlands
            // 2 / Pre-Sequel action can stay enabled under it.
            this._WeaponPatchState = GamePatcher.PatchState.ExeMissing;
            this._ItemPatchState = GamePatcher.PatchState.ExeMissing;
            this._ConsoleSetState = GamePatcher.PatchState.ExeMissing;
            this._ConsoleSayState = GamePatcher.PatchState.ExeMissing;
            this._ArrayLimitState = GamePatcher.PatchState.ExeMissing;
            this._ArrayMessageState = GamePatcher.PatchState.ExeMissing;
            this._InfiniteAmmoClampState = GamePatcher.PatchState.ExeMissing;
            this._InfiniteAmmoCaveState = GamePatcher.PatchState.ExeMissing;
            this._CurrencyState = GamePatcher.PatchState.ExeMissing;
            this._BackpackState = GamePatcher.PatchState.ExeMissing;
            this._MaxLevelState = GamePatcher.PatchState.ExeMissing;
            this._GameBackupExists = false;
            this._ConsoleIniBackupExists = false;
            this._DragonKeepStandalone = false;
            this.NotifyOfPropertyChange(nameof(CanDisableSanityCheck));
            this.NotifyOfPropertyChange(nameof(CanRestoreGameExe));
            this.NotifyOfPropertyChange(nameof(CanEnableConsole));
            this.NotifyOfPropertyChange(nameof(CanRestoreConsole));
            this.NotifyOfPropertyChange(nameof(CanRemoveArrayLimit));
            this.NotifyOfPropertyChange(nameof(CanRestoreArrayLimit));
            this.NotifyOfPropertyChange(nameof(CanEnableInfiniteAmmo));
            this.NotifyOfPropertyChange(nameof(CanRestoreInfiniteAmmo));
            this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            this.NotifyOfPropertyChange(nameof(CanRestoreCurrencyCaps));
            this.NotifyOfPropertyChange(nameof(CanApplyBackpackSpace));
            this.NotifyOfPropertyChange(nameof(CanRestoreBackpackSpace));
            this.NotifyOfPropertyChange(nameof(CanApplyMaxLevel));
            this.NotifyOfPropertyChange(nameof(CanRestoreMaxLevel));

            var previousKey = this.Bl1SelectedConsoleKey;
            try
            {
                var state = GamePatcher.GetBl1State(this.Bl1Edition);
                this._Bl1ConsoleKey = state.ConsoleKey;
                this._Bl1ConsoleIniFound = state.ConsoleIniFound;
                this._Bl1ConsoleBackupExists = state.ConsoleBackupExists;
                this._Bl1MoviesSkipped = state.MoviesSkipped;
                this._Bl1MoviesNote = state.MoviesNote ?? "";
                this._Bl1MoviesCanSkip = state.MoviesCanSkip;
                this._Bl1MoviesCanRestore = state.MoviesCanRestore;
                this._Bl1LauncherDisabled = state.LauncherDisabled;
                this._Bl1FallDamageRemoved = state.FallDamageRemoved;
                this._Bl1InfiniteAmmoOn = state.InfiniteAmmoOn;
                this._Bl1BottomlessPoolsOn = state.BottomlessPoolsOn;
                this._Bl1CalmFlourishOn = state.CalmFlourishOn;
                this._Bl1FallDamageExecKey = state.FallDamageExecKey;
                this._Bl1ExePath = state.ExePath;
            }
            catch
            {
                this._Bl1ConsoleIniFound = false;
                this._Bl1MoviesSkipped = null;
                this._Bl1LauncherDisabled = null;
                this._Bl1FallDamageRemoved = null;
                this._Bl1InfiniteAmmoOn = null;
                this._Bl1BottomlessPoolsOn = null;
                this._Bl1CalmFlourishOn = null;
                this._Bl1FallDamageExecKey = null;
            }

            // Key picker: the standard list, with the INI's
            // current key first when it is not a standard name
            // (same rule as the Borderlands 2 picker).
            var options = new List<string>(GamePatcher.ConsoleKeyNames);
            if (this._Bl1ConsoleKey != null &&
                options.Exists(name => string.Equals(
                    name, this._Bl1ConsoleKey,
                    StringComparison.OrdinalIgnoreCase)) == false)
            {
                options.Insert(0, this._Bl1ConsoleKey);
            }

            this._Bl1ConsoleKeyOptions = options;
            var selectKey = this._Bl1ConsoleKeySelectionInitialized == false &&
                this._Bl1ConsoleKey != null
                ? this._Bl1ConsoleKey
                : previousKey;
            int index = options.FindIndex(name => string.Equals(
                name, selectKey, StringComparison.OrdinalIgnoreCase));
            if (index < 0 && this._Bl1ConsoleKey != null)
            {
                index = options.FindIndex(name => string.Equals(
                    name, this._Bl1ConsoleKey,
                    StringComparison.OrdinalIgnoreCase));
            }

            this._Bl1SelectedConsoleKeyIndex = index >= 0 ? index : 0;
            this._Bl1ConsoleKeySelectionInitialized = true;

            this.NotifyOfPropertyChange(nameof(Bl1InstalledText));
            this.NotifyOfPropertyChange(nameof(Bl1ConsoleStatusText));
            this.NotifyOfPropertyChange(nameof(Bl1ConsoleKeyOptions));
            this.NotifyOfPropertyChange(nameof(Bl1SelectedConsoleKeyIndex));
            this.NotifyOfPropertyChange(nameof(CanBl1SetConsoleKey));
            this.NotifyOfPropertyChange(nameof(CanBl1RestoreConsoleKey));
            this.NotifyOfPropertyChange(nameof(Bl1MoviesStatusText));
            this.NotifyOfPropertyChange(nameof(CanBl1SkipStartupMovies));
            this.NotifyOfPropertyChange(nameof(CanBl1RestoreStartupMovies));
            this.NotifyOfPropertyChange(nameof(Bl1LauncherStatusText));
            this.NotifyOfPropertyChange(nameof(CanBl1DisableLauncher));
            this.NotifyOfPropertyChange(nameof(CanBl1RestoreLauncher));
            this.NotifyOfPropertyChange(nameof(Bl1FallDamageStatusText));
            this.NotifyOfPropertyChange(nameof(CanBl1RemoveFallDamage));
            this.NotifyOfPropertyChange(nameof(CanBl1RestoreFallDamage));
            this.NotifyOfPropertyChange(nameof(Bl1InfiniteAmmoStatusText));
            this.NotifyOfPropertyChange(nameof(CanBl1EnableInfiniteAmmo));
            this.NotifyOfPropertyChange(nameof(CanBl1RestoreInfiniteAmmo));
            this.NotifyOfPropertyChange(nameof(Bl1BottomlessPoolsStatusText));
            this.NotifyOfPropertyChange(nameof(CanBl1EnableBottomlessPools));
            this.NotifyOfPropertyChange(nameof(CanBl1RestoreBottomlessPools));
            this.NotifyOfPropertyChange(nameof(Bl1CalmFlourishStatusText));
            this.NotifyOfPropertyChange(nameof(CanBl1EnableCalmFlourish));
            this.NotifyOfPropertyChange(nameof(CanBl1RestoreCalmFlourish));
            this.NotifyOfPropertyChange(nameof(Bl1StatusText));
            this.NotifyOfPropertyChange(nameof(ModsConsoleStatusText));
        }

        private void ApplyBl1Result(GamePatcher.PatchResult result)
        {
            this._Bl1StatusText = result.Message;
            this.RefreshBl1StateInternal();
        }

        public void Bl1SetConsoleKey()
        {
            this.ApplyBl1Result(GamePatcher.SetBl1ConsoleKey(
                this.Bl1Edition, this.Bl1SelectedConsoleKey));
        }

        public void Bl1RestoreConsoleKey()
        {
            this.ApplyBl1Result(GamePatcher.RestoreBl1ConsoleKey(this.Bl1Edition));
        }

        public void Bl1SkipStartupMovies()
        {
            this.ApplyBl1Result(GamePatcher.SetBl1SkipStartupMovies(
                this.Bl1Edition, true));
        }

        public void Bl1RestoreStartupMovies()
        {
            this.ApplyBl1Result(GamePatcher.SetBl1SkipStartupMovies(
                this.Bl1Edition, false));
        }

        public void Bl1DisableLauncher()
        {
            this.ApplyBl1Result(GamePatcher.SetBl1DisableLauncher(true));
        }

        public void Bl1RestoreLauncher()
        {
            this.ApplyBl1Result(GamePatcher.SetBl1DisableLauncher(false));
        }

        // Every switch click ends visibly at the switch
        // (Terry, Dec 6, 2026): a foreign patch.txt opens
        // the adoption dialog right there instead of a
        // refusal buried at the card's bottom, and the
        // outcome is pinned to the switch's own status
        // line either way.
        private void RunBl1Switch(
            string noteKey, string noun, bool turningOn,
            Func<GamePatcher.PatchResult> run,
            Func<GamePatcher.PatchResult> runAdopting)
        {
            var result = run();
            if (result.NeedsAdoption == true)
            {
                var choice = ThemedMessageBox.ShowChoice(
                    "A patch.txt this editor didn't write is beside the game exe. Back it up and let the editor manage it? Your existing lines are kept — the " +
                    noun + " switch is written after them, and the backup (patch.txt.tjbak) can put your file back.",
                    "Back Up Patch.txt?",
                    "Back Up And " + (turningOn == true ? "Enable" : "Restore"),
                    "Cancel");
                if (choice == 0)
                {
                    result = runAdopting();
                    this.SetSwitchNote(noteKey, result.Success == true
                        ? "Done — your patch.txt was backed up and its lines kept."
                        : "Not done: " + result.Message);
                }
                else
                {
                    this.SetSwitchNote(noteKey,
                        "Nothing was changed — your patch.txt was left exactly as it was.");
                }
            }
            else
            {
                this.SetSwitchNote(noteKey, result.Success == true
                    ? "Done."
                    : "Not done: " + result.Message);
            }

            this.ApplyBl1Result(result);
        }

        public void Bl1RemoveFallDamage()
        {
            this.RunBl1Switch("fall", "fall damage", true,
                () => GamePatcher.SetBl1FallDamage(this.Bl1Edition, true),
                () => GamePatcher.SetBl1FallDamageAdopting(this.Bl1Edition, true));
        }

        public void Bl1RestoreFallDamage()
        {
            this.RunBl1Switch("fall", "fall damage", false,
                () => GamePatcher.SetBl1FallDamage(this.Bl1Edition, false),
                () => GamePatcher.SetBl1FallDamageAdopting(this.Bl1Edition, false));
        }

        public void Bl1EnableInfiniteAmmo()
        {
            this.RunBl1Switch("ammo", "infinite ammo", true,
                () => GamePatcher.SetBl1InfiniteAmmo(this.Bl1Edition, true),
                () => GamePatcher.SetBl1InfiniteAmmoAdopting(this.Bl1Edition, true));
        }

        public void Bl1RestoreInfiniteAmmo()
        {
            this.RunBl1Switch("ammo", "infinite ammo", false,
                () => GamePatcher.SetBl1InfiniteAmmo(this.Bl1Edition, false),
                () => GamePatcher.SetBl1InfiniteAmmoAdopting(this.Bl1Edition, false));
        }

        public void Bl1EnableBottomlessPools()
        {
            this.RunBl1Switch("pools", "bottomless ammo pools", true,
                () => GamePatcher.SetBl1BottomlessPools(this.Bl1Edition, true),
                () => GamePatcher.SetBl1BottomlessPoolsAdopting(this.Bl1Edition, true));
        }

        public void Bl1RestoreBottomlessPools()
        {
            this.RunBl1Switch("pools", "bottomless ammo pools", false,
                () => GamePatcher.SetBl1BottomlessPools(this.Bl1Edition, false),
                () => GamePatcher.SetBl1BottomlessPoolsAdopting(this.Bl1Edition, false));
        }

        public void Bl1EnableCalmFlourish()
        {
            this.RunBl1Switch("calm", "calm inventory flourish", true,
                () => GamePatcher.SetBl1CalmFlourish(this.Bl1Edition, true),
                () => GamePatcher.SetBl1CalmFlourishAdopting(this.Bl1Edition, true));
        }

        public void Bl1RestoreCalmFlourish()
        {
            this.RunBl1Switch("calm", "calm inventory flourish", false,
                () => GamePatcher.SetBl1CalmFlourish(this.Bl1Edition, false),
                () => GamePatcher.SetBl1CalmFlourishAdopting(this.Bl1Edition, false));
        }

        public void Bl1EnableMoveInFfyl()
        {
            string error;
            var ok = Bl1SdkMods.SetMoveInFfylEnabled(this.Bl1Edition, true, out error);
            this._Bl1StatusText = ok == true
                ? "Move In Fight For Your Life on — launch the game and get downed: you'll crawl at 175 (about crouch speed) instead of sitting locked in place. Second Wind, revives and respawn move like stock."
                : "Move In Fight For Your Life failed: " + error;
            this.RefreshSdkMods();
            this.NotifyOfPropertyChange(nameof(Bl1MoveInFfylStatusText));
            this.NotifyOfPropertyChange(nameof(Bl1StatusText));
        }

        public void Bl1RestoreMoveInFfyl()
        {
            string error;
            var ok = Bl1SdkMods.SetMoveInFfylEnabled(this.Bl1Edition, false, out error);
            this._Bl1StatusText = ok == true
                ? "Move In Fight For Your Life off — downed means locked in place again, like stock. The mod stays installed; Enable switches it back on."
                : "Move In Fight For Your Life failed: " + error;
            this.RefreshSdkMods();
            this.NotifyOfPropertyChange(nameof(Bl1MoveInFfylStatusText));
            this.NotifyOfPropertyChange(nameof(Bl1StatusText));
        }

        // Runs once when the Settings tab is built: resolve the
        // exe path (remembered, else auto-detect) and read the
        // current patch state.
        private void InitializeGamePatch()
        {
            if (this.IsOakModsGame)
            {
                return;
            }

            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                this.RefreshBl1StateInternal();
                return;
            }

            try
            {
                var game = this.GamePatchGame;
                var remembered = SettingsViewModel.CurrentGameExePath(game);
                if (string.IsNullOrEmpty(remembered) == true ||
                    File.Exists(remembered) == false)
                {
                    var detected = GamePatcher.FindGameExe(game);
                    if (string.IsNullOrEmpty(detected) == false)
                    {
                        SettingsViewModel.SetGameExePath(game, detected);
                    }
                }
            }
            catch
            {
                // Detection trouble just means Browse is needed.
            }

            this.RefreshGamePatchStateInternal();
        }

        public string GameExePath
        {
            get
            {
                // Borderlands 1 patches work from the config
                // files; the detected exe is shown for the
                // installed label only, and the remembered
                // Borderlands 2 / Pre-Sequel paths are never
                // read or written for it.
                if (this.GamePatchGame == GameKind.Borderlands1)
                {
                    return this._Bl1ExePath ?? "";
                }

                if (this.IsOakModsGame)
                {
                    return "";
                }

                return SettingsViewModel.CurrentGameExePath(this.GamePatchGame);
            }

            set
            {
                if (this.GamePatchGame == GameKind.Borderlands1 ||
                    this.IsOakModsGame)
                {
                    return;
                }

                if (value == null)
                {
                    value = "";
                }

                if (SettingsViewModel.CurrentGameExePath(this.GamePatchGame) == value)
                {
                    return;
                }

                SettingsViewModel.SetGameExePath(this.GamePatchGame, value);
                this.NotifyOfPropertyChange(nameof(GameExePath));
                this.RefreshGamePatchStateInternal();
            }
        }

        public string GamePatchStatusText
        {
            get { return this._GamePatchStatusText; }
        }

        public string GamePatchBackupText
        {
            get { return this._GamePatchBackupText; }
        }

        public bool CanDisableSanityCheck
        {
            get
            {
                bool anyEnabled =
                    this._WeaponPatchState == GamePatcher.PatchState.Enabled ||
                    this._ItemPatchState == GamePatcher.PatchState.Enabled;
                bool anyBlocked =
                    this._WeaponPatchState == GamePatcher.PatchState.UnknownBuild ||
                    this._WeaponPatchState == GamePatcher.PatchState.Ambiguous ||
                    this._WeaponPatchState == GamePatcher.PatchState.Unreadable ||
                    this._ItemPatchState == GamePatcher.PatchState.UnknownBuild ||
                    this._ItemPatchState == GamePatcher.PatchState.Ambiguous ||
                    this._ItemPatchState == GamePatcher.PatchState.Unreadable;
                return anyEnabled == true && anyBlocked == false;
            }
        }

        public bool CanRestoreGameExe
        {
            get
            {
                return this._WeaponPatchState == GamePatcher.PatchState.Disabled ||
                    this._ItemPatchState == GamePatcher.PatchState.Disabled ||
                    this._WeaponPatchState == GamePatcher.PatchState.Ambiguous ||
                    this._ItemPatchState == GamePatcher.PatchState.Ambiguous ||
                    this._GameBackupExists == true;
            }
        }

        public string ConsoleStatusText
        {
            get { return this._ConsoleStatusText; }
        }

        public List<string> ConsoleKeyOptions
        {
            get { return this._ConsoleKeyOptions; }
        }

        public int SelectedConsoleKeyIndex
        {
            get { return this._SelectedConsoleKeyIndex; }

            set
            {
                if (value < 0 || value >= this._ConsoleKeyOptions.Count ||
                    this._SelectedConsoleKeyIndex == value)
                {
                    return;
                }

                this._SelectedConsoleKeyIndex = value;
                this.NotifyOfPropertyChange(nameof(SelectedConsoleKeyIndex));
                this.NotifyOfPropertyChange(nameof(CanEnableConsole));
            }
        }

        private string SelectedConsoleKey
        {
            get
            {
                return this._SelectedConsoleKeyIndex >= 0 &&
                    this._SelectedConsoleKeyIndex < this._ConsoleKeyOptions.Count
                    ? this._ConsoleKeyOptions[this._SelectedConsoleKeyIndex]
                    : "Tilde";
            }
        }

        private static bool PatchStateBlocked(GamePatcher.PatchState state)
        {
            return state == GamePatcher.PatchState.UnknownBuild ||
                state == GamePatcher.PatchState.Ambiguous ||
                state == GamePatcher.PatchState.Unreadable ||
                state == GamePatcher.PatchState.ExeMissing ||
                state == GamePatcher.PatchState.NotCovered;
        }

        public bool CanEnableConsole
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    PatchStateBlocked(this._ConsoleSetState) == true ||
                    PatchStateBlocked(this._ConsoleSayState) == true)
                {
                    return false;
                }

                bool needsPatch =
                    this._ConsoleSetState == GamePatcher.PatchState.Enabled ||
                    this._ConsoleSayState == GamePatcher.PatchState.Enabled;
                bool keyDiffers = this._ConsoleIniFound == false ||
                    string.Equals(
                        this._ConsoleCurrentKey, this.SelectedConsoleKey,
                        StringComparison.OrdinalIgnoreCase) == false;
                return needsPatch == true || keyDiffers == true;
            }
        }

        public bool CanRestoreConsole
        {
            get
            {
                if (this._DragonKeepStandalone == true)
                {
                    return false;
                }

                return this._ConsoleSetState == GamePatcher.PatchState.Disabled ||
                    this._ConsoleSayState == GamePatcher.PatchState.Disabled ||
                    this._ConsoleIniBackupExists == true;
            }
        }

        public string ArrayLimitStatusText
        {
            get { return this._ArrayLimitStatusText; }
        }

        public bool CanRemoveArrayLimit
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    PatchStateBlocked(this._ArrayLimitState) == true ||
                    PatchStateBlocked(this._ArrayMessageState) == true)
                {
                    return false;
                }

                // Something to do when a site is still stock or
                // carries an older tool's bytes to upgrade.
                return this._ArrayLimitState == GamePatcher.PatchState.Enabled ||
                    this._ArrayMessageState == GamePatcher.PatchState.Enabled ||
                    this._ArrayLimitLegacy == true ||
                    this._ArrayMessageLegacy == true;
            }
        }

        public bool CanRestoreArrayLimit
        {
            get
            {
                if (this._DragonKeepStandalone == true)
                {
                    return false;
                }

                return this._ArrayLimitState == GamePatcher.PatchState.Disabled ||
                    this._ArrayMessageState == GamePatcher.PatchState.Disabled;
            }
        }

        public string InfiniteAmmoStatusText
        {
            get { return this._InfiniteAmmoStatusText; }
        }

        public bool CanEnableInfiniteAmmo
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    PatchStateBlocked(this._InfiniteAmmoClampState) == true ||
                    PatchStateBlocked(this._InfiniteAmmoCaveState) == true)
                {
                    return false;
                }

                return this._InfiniteAmmoClampState == GamePatcher.PatchState.Enabled ||
                    this._InfiniteAmmoCaveState == GamePatcher.PatchState.Enabled;
            }
        }

        public bool CanRestoreInfiniteAmmo
        {
            get
            {
                if (this._DragonKeepStandalone == true)
                {
                    return false;
                }

                return this._InfiniteAmmoClampState == GamePatcher.PatchState.Disabled ||
                    this._InfiniteAmmoCaveState == GamePatcher.PatchState.Disabled;
            }
        }

        public string CurrencyStatusText
        {
            get { return this._CurrencyStatusText; }
        }

        public string CashCapInput
        {
            get { return this._CashCapInput; }

            set
            {
                if (this._CashCapInput == value)
                {
                    return;
                }

                this._CashCapInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(CashCapInput));
                this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            }
        }

        public string EridiumCapInput
        {
            get { return this._EridiumCapInput; }

            set
            {
                if (this._EridiumCapInput == value)
                {
                    return;
                }

                this._EridiumCapInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(EridiumCapInput));
                this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            }
        }

        public string MoonstoneCapInput
        {
            get { return this._MoonstoneCapInput; }

            set
            {
                if (this._MoonstoneCapInput == value)
                {
                    return;
                }

                this._MoonstoneCapInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(MoonstoneCapInput));
                this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            }
        }

        public string TorgueCapInput
        {
            get { return this._TorgueCapInput; }

            set
            {
                if (this._TorgueCapInput == value)
                {
                    return;
                }

                this._TorgueCapInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(TorgueCapInput));
                this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            }
        }

        public string SeraphCapInput
        {
            get { return this._SeraphCapInput; }

            set
            {
                if (this._SeraphCapInput == value)
                {
                    return;
                }

                this._SeraphCapInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(SeraphCapInput));
                this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            }
        }

        // Which cap rows the shown game has: Borderlands 2
        // carries eridium, Torgue tokens and Seraph
        // crystals; The Pre-Sequel carries Moonstone. Cash
        // is always shown.
        public Visibility EridiumCapVisibility
        {
            get
            {
                return this.GamePatchGame == GameKind.PreSequel
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        public Visibility MoonstoneCapVisibility
        {
            get
            {
                return this.GamePatchGame == GameKind.PreSequel
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Visibility TorgueCapVisibility
        {
            get { return this.EridiumCapVisibility; }
        }

        public Visibility SeraphCapVisibility
        {
            get { return this.EridiumCapVisibility; }
        }

        private string CurrencyInputFor(string slotName)
        {
            switch (slotName)
            {
                case "Cash cap":
                    return this._CashCapInput;
                case "Eridium cap":
                    return this._EridiumCapInput;
                case "Moonstone cap":
                    return this._MoonstoneCapInput;
                case "Torgue token cap":
                    return this._TorgueCapInput;
                case "Seraph crystal cap":
                    return this._SeraphCapInput;
                default:
                    return "";
            }
        }

        private void SetCurrencyInputFor(string slotName, string value)
        {
            switch (slotName)
            {
                case "Cash cap":
                    this._CashCapInput = value;
                    break;
                case "Eridium cap":
                    this._EridiumCapInput = value;
                    break;
                case "Moonstone cap":
                    this._MoonstoneCapInput = value;
                    break;
                case "Torgue token cap":
                    this._TorgueCapInput = value;
                    break;
                case "Seraph crystal cap":
                    this._SeraphCapInput = value;
                    break;
            }
        }

        // Parses a cap/space field: plain digits or
        // comma-grouped, inside the allowed range. Out of
        // range is refused, never silently clamped.
        private static bool TryParseValueInput(
            string text, int min, int max, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text) == true)
            {
                return false;
            }

            if (int.TryParse(
                    text.Trim(),
                    NumberStyles.Integer | NumberStyles.AllowThousands,
                    CultureInfo.InvariantCulture,
                    out value) == false)
            {
                return false;
            }

            return value >= min && value <= max;
        }

        private static string FormatCapValue(int value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        public bool CanApplyCurrencyCaps
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    this._CurrencyValues == null ||
                    (this._CurrencyState != GamePatcher.PatchState.Enabled &&
                        this._CurrencyState != GamePatcher.PatchState.Disabled))
                {
                    return false;
                }

                var names = GamePatcher.CurrencySlotNames(this.GamePatchGame);
                var stocks = GamePatcher.CurrencyStockValues(this.GamePatchGame);
                var maxes = GamePatcher.CurrencyMaxValues(this.GamePatchGame);
                bool differs = false;
                for (int i = 0; i < names.Length; i++)
                {
                    int value;
                    if (TryParseValueInput(
                            this.CurrencyInputFor(names[i]),
                            stocks[i], maxes[i], out value) == false)
                    {
                        return false;
                    }

                    if (value != this._CurrencyValues[i])
                    {
                        differs = true;
                    }
                }

                return differs;
            }
        }

        public bool CanRestoreCurrencyCaps
        {
            get
            {
                return this._DragonKeepStandalone == false &&
                    this._CurrencyState == GamePatcher.PatchState.Disabled;
            }
        }

        public string BackpackStatusText
        {
            get { return this._BackpackStatusText; }
        }

        public string BackpackSpaceInput
        {
            get { return this._BackpackSpaceInput; }

            set
            {
                if (this._BackpackSpaceInput == value)
                {
                    return;
                }

                this._BackpackSpaceInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(BackpackSpaceInput));
                this.NotifyOfPropertyChange(nameof(CanApplyBackpackSpace));
            }
        }

        public string VaultSpaceInput
        {
            get { return this._VaultSpaceInput; }

            set
            {
                if (this._VaultSpaceInput == value)
                {
                    return;
                }

                this._VaultSpaceInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(VaultSpaceInput));
                this.NotifyOfPropertyChange(nameof(CanApplyBackpackSpace));
            }
        }

        public bool CanApplyBackpackSpace
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    (this._BackpackState != GamePatcher.PatchState.Enabled &&
                        this._BackpackState != GamePatcher.PatchState.Disabled))
                {
                    return false;
                }

                int backpack;
                int vault;
                if (TryParseValueInput(
                        this._BackpackSpaceInput,
                        GamePatcher.BackpackStockSpace(this.GamePatchGame),
                        GamePatcher.MaxSpaceValue,
                        out backpack) == false ||
                    TryParseValueInput(
                        this._VaultSpaceInput,
                        GamePatcher.VaultStockSpace(this.GamePatchGame),
                        GamePatcher.MaxSpaceValue,
                        out vault) == false)
                {
                    return false;
                }

                return backpack != this._BackpackSpaceValue ||
                    vault != this._VaultSpaceValue;
            }
        }

        public bool CanRestoreBackpackSpace
        {
            get
            {
                return this._DragonKeepStandalone == false &&
                    this._BackpackState == GamePatcher.PatchState.Disabled;
            }
        }

        public string MaxLevelStatusText
        {
            get { return this._MaxLevelStatusText; }
        }

        public string MaxLevelInput
        {
            get { return this._MaxLevelInput; }

            set
            {
                if (this._MaxLevelInput == value)
                {
                    return;
                }

                this._MaxLevelInput = value ?? "";
                this.NotifyOfPropertyChange(nameof(MaxLevelInput));
                this.NotifyOfPropertyChange(nameof(CanApplyMaxLevel));
                this.NotifyOfPropertyChange(nameof(MaxLevelOpWarningText));
                this.NotifyOfPropertyChange(nameof(MaxLevelOpWarningVisibility));
            }
        }

        // Borderlands 2 only: OP levels add on top of the
        // cap, and past a combined 100 loot and ammo stop
        // spawning correctly and saves can break. Warns
        // (never blocks) when the typed max crosses the
        // OP-safe line.
        public string MaxLevelOpWarningText
        {
            get
            {
                int value;
                if (this.GamePatchGame != GameKind.Borderlands2 ||
                    TryParseValueInput(
                        this._MaxLevelInput,
                        this._MaxLevelStock,
                        GamePatcher.MaxLevelMaxValue,
                        out value) == false ||
                    value <= GamePatcher.MaxLevelOpSafeMax)
                {
                    return "";
                }

                return "OP warning: OP levels add on top of this cap (OP10 = +10), so at OP10 the effective level is " +
                    (value + 10) +
                    ". Keep max level + OP at 100 or below — past that, loot and ammo stop spawning correctly and saves can break.";
            }
        }

        public Visibility MaxLevelOpWarningVisibility
        {
            get
            {
                return string.IsNullOrEmpty(this.MaxLevelOpWarningText) == true
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        public bool CanApplyMaxLevel
        {
            get
            {
                if (this._DragonKeepStandalone == true ||
                    (this._MaxLevelState != GamePatcher.PatchState.Enabled &&
                        this._MaxLevelState != GamePatcher.PatchState.Disabled))
                {
                    return false;
                }

                int value;
                if (TryParseValueInput(
                        this._MaxLevelInput,
                        this._MaxLevelStock,
                        GamePatcher.MaxLevelMaxValue,
                        out value) == false)
                {
                    return false;
                }

                // The stock cap itself goes through Restore,
                // not Apply.
                return value > this._MaxLevelStock &&
                    value != this._MaxLevelCurrent;
            }
        }

        public bool CanRestoreMaxLevel
        {
            get
            {
                return this._DragonKeepStandalone == false &&
                    this._MaxLevelCanRestore == true;
            }
        }


        public void BrowseForGameExe()
        {
            if (this.GamePatchGame == GameKind.Borderlands1 ||
                this.IsOakModsGame)
            {
                return;
            }

            var exeName = this.GamePatchExeName;
            var dialog = new OpenFileDialog();
            dialog.Title = "find " + exeName;
            dialog.Filter = exeName + "|" + exeName + "|Programs (*.exe)|*.exe";
            dialog.FileName = exeName;

            try
            {
                var current = this.GameExePath;
                if (string.IsNullOrEmpty(current) == false)
                {
                    var folder = Path.GetDirectoryName(current);
                    if (string.IsNullOrEmpty(folder) == false &&
                        Directory.Exists(folder) == true)
                    {
                        dialog.InitialDirectory = folder;
                    }
                }
            }
            catch
            {
            }

            if (dialog.ShowDialog() == true)
            {
                this.GameExePath = dialog.FileName;
            }
        }

        public void RefreshGamePatchState()
        {
            if (this.IsOakModsGame)
            {
                return;
            }

            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                this.RefreshBl1StateInternal();
                return;
            }

            // Re-detect when the remembered path is gone (game
            // moved, new Steam library, ...).
            try
            {
                if (string.IsNullOrEmpty(this.GameExePath) == true ||
                    File.Exists(this.GameExePath) == false)
                {
                    var detected = GamePatcher.FindGameExe(this.GamePatchGame);
                    if (string.IsNullOrEmpty(detected) == false)
                    {
                        SettingsViewModel.SetGameExePath(this.GamePatchGame, detected);
                        this.NotifyOfPropertyChange(nameof(GameExePath));
                    }
                }
            }
            catch
            {
            }

            this.RefreshGamePatchStateInternal();
        }

        private void RefreshGamePatchStateInternal()
        {
            if (this.IsOakModsGame)
            {
                return;
            }

            // Borderlands 1 never reaches the byte-patch state
            // reads below; its rows refresh from the INI state.
            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                this.RefreshBl1StateInternal();
                return;
            }

            try
            {
                this._WeaponPatchState = GamePatcher.GetWeaponPatchState(this.GameExePath, this.GamePatchGame);
                this._ItemPatchState = GamePatcher.GetItemPatchState(this.GameExePath, this.GamePatchGame);
            }
            catch
            {
                this._WeaponPatchState = GamePatcher.PatchState.Unreadable;
                this._ItemPatchState = GamePatcher.PatchState.Unreadable;
            }

            if (this._WeaponPatchState == GamePatcher.PatchState.ExeMissing)
            {
                this._GamePatchStatusText =
                    this.GamePatchExeName + " not found yet. Use Browse to point at it — it usually lives in Binaries\\Win32 inside the game folder.";
            }
            else if (this._WeaponPatchState == GamePatcher.PatchState.Unreadable)
            {
                this._GamePatchStatusText =
                    this.GamePatchExeName + " could not be read. Check the path above.";
            }
            else
            {
                this._GamePatchStatusText =
                    "weapons sanity check: " + DescribePatchState(this._WeaponPatchState, "weapon") +
                    "\nitems sanity check: " + DescribePatchState(this._ItemPatchState, "item");

                // A BLCMM / Multitool console hex edit in the
                // exe is a recognized variant, not an unknown
                // build: name it, and say plainly that sanity
                // patching works around it and never writes
                // over it (Terry's Dec 6, 2026 report — his
                // BLCMM-edited exe read as refused).
                try
                {
                    if (GamePatcher.HasBlcmmHexEdit(this.GameExePath, this.GamePatchGame) == true)
                    {
                        this._GamePatchStatusText +=
                            "\nconsole hex edit detected — this exe already carries the BLCMM / Multitool `set`-command edit. It is recognized: sanity patching works around it and never overwrites it.";
                    }
                }
                catch
                {
                    // The variant line is informational; a
                    // failed probe never blocks the card.
                }
            }

            try
            {
                var backup = GamePatcher.FindNewestBackup(this.GameExePath);
                this._GameBackupExists = backup != null;
                this._GamePatchBackupText = backup != null
                    ? "newest backup of the game exe: " + backup
                    : "no backup yet — one is made automatically before patching, next to the game exe and in your AppData folder, so Restore can always put the original back.";
            }
            catch
            {
                this._GameBackupExists = false;
                this._GamePatchBackupText = "";
            }

            this.RunItemDiagnosticIfNeeded();
            this.RefreshConsoleStateInternal();
            this.RefreshArrayLimitStateInternal();
            this.RefreshInfiniteAmmoStateInternal();
            this.RefreshCurrencyStateInternal();
            this.RefreshBackpackStateInternal();
            this.RefreshMaxLevelStateInternal();

            this.NotifyOfPropertyChange(nameof(GamePatchStatusText));
            this.NotifyOfPropertyChange(nameof(GamePatchBackupText));
            this.NotifyOfPropertyChange(nameof(CanDisableSanityCheck));
            this.NotifyOfPropertyChange(nameof(CanRestoreGameExe));
            this.NotifyOfPropertyChange(nameof(ConsoleStatusText));
            this.NotifyOfPropertyChange(nameof(ModsConsoleStatusText));
            this.NotifyOfPropertyChange(nameof(ConsoleKeyOptions));
            this.NotifyOfPropertyChange(nameof(SelectedConsoleKeyIndex));
            this.NotifyOfPropertyChange(nameof(CanEnableConsole));
            this.NotifyOfPropertyChange(nameof(CanRestoreConsole));
            this.NotifyOfPropertyChange(nameof(ArrayLimitStatusText));
            this.NotifyOfPropertyChange(nameof(CanRemoveArrayLimit));
            this.NotifyOfPropertyChange(nameof(CanRestoreArrayLimit));
            this.NotifyOfPropertyChange(nameof(InfiniteAmmoStatusText));
            this.NotifyOfPropertyChange(nameof(CanEnableInfiniteAmmo));
            this.NotifyOfPropertyChange(nameof(CanRestoreInfiniteAmmo));
            this.NotifyOfPropertyChange(nameof(CurrencyStatusText));
            this.NotifyOfPropertyChange(nameof(CashCapInput));
            this.NotifyOfPropertyChange(nameof(EridiumCapInput));
            this.NotifyOfPropertyChange(nameof(MoonstoneCapInput));
            this.NotifyOfPropertyChange(nameof(TorgueCapInput));
            this.NotifyOfPropertyChange(nameof(SeraphCapInput));
            this.NotifyOfPropertyChange(nameof(EridiumCapVisibility));
            this.NotifyOfPropertyChange(nameof(MoonstoneCapVisibility));
            this.NotifyOfPropertyChange(nameof(TorgueCapVisibility));
            this.NotifyOfPropertyChange(nameof(SeraphCapVisibility));
            this.NotifyOfPropertyChange(nameof(CanApplyCurrencyCaps));
            this.NotifyOfPropertyChange(nameof(CanRestoreCurrencyCaps));
            this.NotifyOfPropertyChange(nameof(BackpackStatusText));
            this.NotifyOfPropertyChange(nameof(BackpackSpaceInput));
            this.NotifyOfPropertyChange(nameof(VaultSpaceInput));
            this.NotifyOfPropertyChange(nameof(CanApplyBackpackSpace));
            this.NotifyOfPropertyChange(nameof(CanRestoreBackpackSpace));
            this.NotifyOfPropertyChange(nameof(MaxLevelStatusText));
            this.NotifyOfPropertyChange(nameof(MaxLevelInput));
            this.NotifyOfPropertyChange(nameof(MaxLevelOpWarningText));
            this.NotifyOfPropertyChange(nameof(MaxLevelOpWarningVisibility));
            this.NotifyOfPropertyChange(nameof(CanApplyMaxLevel));
            this.NotifyOfPropertyChange(nameof(CanRestoreMaxLevel));
        }

        // Reads the console state (exe sites + WillowInput.ini
        // key) and rebuilds the console rows and the key picker.
        // The picker keeps the user's chosen key across
        // refreshes; the first refresh selects the key already
        // in the INI when there is one.
        private void RefreshConsoleStateInternal()
        {
            var previousKey = this.SelectedConsoleKey;

            try
            {
                var state = GamePatcher.GetConsoleState(
                    this.GameExePath, this.GamePatchGame);
                this._ConsoleSetState = state.SetState;
                this._ConsoleSayState = state.SayState;
                this._ConsoleSayStringPatched = state.SayStringPatched;
                this._ConsoleSayCodeForm = state.SayCodeFormPatched;
                this._ConsoleCurrentKey = state.ConsoleKey;
                this._ConsoleIniFound = state.IniFound;
                this._ConsoleIniBackupExists = state.IniBackupExists;
                this._DragonKeepStandalone = state.DragonKeepStandalone;
            }
            catch
            {
                this._ConsoleSetState = GamePatcher.PatchState.Unreadable;
                this._ConsoleSayState = GamePatcher.PatchState.Unreadable;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._ConsoleStatusText =
                    "console: not available — this exe looks like the standalone Assault on Dragon Keep game, and the `set` edit breaks it. Point the card at Borderlands 2 or The Pre-Sequel.";
            }
            else if (this._ConsoleSetState == GamePatcher.PatchState.ExeMissing)
            {
                this._ConsoleStatusText =
                    "console: game exe not found yet.";
            }
            else if (this._ConsoleSetState == GamePatcher.PatchState.Unreadable)
            {
                this._ConsoleStatusText =
                    "console: the game exe could not be read. Check the path above.";
            }
            else
            {
                this._ConsoleStatusText =
                    "console `set` command: " + DescribeConsoleSetState(this._ConsoleSetState) +
                    "\nauto-`say`: " + DescribeConsoleSayState() +
                    "\nconsole key: " + DescribeConsoleKey();
            }

            // Rebuild the key picker: the standard list, with
            // the INI's current key first when it is not one of
            // the standard names.
            var options = new List<string>(GamePatcher.ConsoleKeyNames);
            if (this._ConsoleCurrentKey != null &&
                options.Exists(name => string.Equals(
                    name, this._ConsoleCurrentKey,
                    StringComparison.OrdinalIgnoreCase)) == false)
            {
                options.Insert(0, this._ConsoleCurrentKey);
            }

            this._ConsoleKeyOptions = options;

            var selectKey = this._ConsoleKeySelectionInitialized == false &&
                this._ConsoleCurrentKey != null
                ? this._ConsoleCurrentKey
                : previousKey;
            int index = options.FindIndex(name => string.Equals(
                name, selectKey, StringComparison.OrdinalIgnoreCase));
            if (index < 0 && this._ConsoleCurrentKey != null)
            {
                index = options.FindIndex(name => string.Equals(
                    name, this._ConsoleCurrentKey,
                    StringComparison.OrdinalIgnoreCase));
            }

            this._SelectedConsoleKeyIndex = index >= 0 ? index : 0;
            this._ConsoleKeySelectionInitialized = true;
        }

        private static string DescribeConsoleSetState(GamePatcher.PatchState state)
        {
            switch (state)
            {
                case GamePatcher.PatchState.Enabled:
                    return "OFF — `set` commands (and text mods) will not run.";
                case GamePatcher.PatchState.Disabled:
                    return "ON — `set` commands and text mods run.";
                case GamePatcher.PatchState.UnknownBuild:
                    return "unknown — this game exe does not match a build the editor knows how to patch, so console patching is off for safety; nothing will be written.";
                case GamePatcher.PatchState.Ambiguous:
                    return "unknown — the patch pattern matched more than once in this exe, so console patching is off for safety.";
                default:
                    return "unknown.";
            }
        }

        private string DescribeConsoleSayState()
        {
            switch (this._ConsoleSayState)
            {
                case GamePatcher.PatchState.Enabled:
                    return "present — console commands the game doesn't recognize get sent as chat text.";
                case GamePatcher.PatchState.Disabled:
                    if (this._ConsoleSayCodeForm == true &&
                        this._ConsoleSayStringPatched == false)
                    {
                        return "removed (by another tool — Restore console leaves that part to an exe backup or Steam verify).";
                    }

                    return "removed — commands stay commands.";
                case GamePatcher.PatchState.UnknownBuild:
                    return "unknown — this game exe does not match a build the editor knows how to patch, so console patching is off for safety; nothing will be written.";
                case GamePatcher.PatchState.Ambiguous:
                    return "unknown — the patch pattern matched more than once in this exe, so console patching is off for safety.";
                default:
                    return "unknown.";
            }
        }

        // Reads the array-limit state (cap site + warning
        // site) and rebuilds the array-limit rows.
        private void RefreshArrayLimitStateInternal()
        {
            try
            {
                var state = GamePatcher.GetArrayLimitState(
                    this.GameExePath, this.GamePatchGame);
                this._ArrayLimitState = state.LimitState;
                this._ArrayMessageState = state.MessageState;
                this._ArrayLimitLegacy = state.LimitLegacy;
                this._ArrayMessageLegacy = state.MessageLegacy;
            }
            catch
            {
                this._ArrayLimitState = GamePatcher.PatchState.Unreadable;
                this._ArrayMessageState = GamePatcher.PatchState.Unreadable;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._ArrayLimitStatusText =
                    "array limit: not available — this exe looks like the standalone Assault on Dragon Keep game. Point the card at Borderlands 2 or The Pre-Sequel.";
            }
            else if (this._ArrayLimitState == GamePatcher.PatchState.ExeMissing)
            {
                this._ArrayLimitStatusText =
                    "array limit: game exe not found yet.";
            }
            else if (this._ArrayLimitState == GamePatcher.PatchState.Unreadable)
            {
                this._ArrayLimitStatusText =
                    "array limit: the game exe could not be read. Check the path above.";
            }
            else
            {
                this._ArrayLimitStatusText =
                    "array limit: " + DescribeArrayLimitState() +
                    "\ntruncation warning: " + DescribeArrayMessageState();
            }
        }

        private string DescribeArrayLimitState()
        {
            switch (this._ArrayLimitState)
            {
                case GamePatcher.PatchState.Enabled:
                    return "capped at 100 entries — big text mods get cut off.";
                case GamePatcher.PatchState.Disabled:
                    return this._ArrayLimitLegacy == true
                        ? "removed (old-style patch) — an older tool's bytes; Remove upgrades them to the modern form."
                        : "removed — big text mods load past the 100-entry cap.";
                case GamePatcher.PatchState.UnknownBuild:
                    return "unknown — this game exe does not match a build the editor knows how to patch, so array-limit patching is off for safety; nothing will be written.";
                case GamePatcher.PatchState.Ambiguous:
                    return "unknown — the patch pattern matched more than once in this exe, so array-limit patching is off for safety.";
                default:
                    return "unknown.";
            }
        }

        private string DescribeArrayMessageState()
        {
            switch (this._ArrayMessageState)
            {
                case GamePatcher.PatchState.Enabled:
                    return "present — the game prints its array-too-large warning when a dump is cut off.";
                case GamePatcher.PatchState.Disabled:
                    return this._ArrayMessageLegacy == true
                        ? "removed (old-style patch) — the old bytes still print the warning at exactly 100 entries; Remove upgrades them."
                        : "removed — no warning printed.";
                case GamePatcher.PatchState.UnknownBuild:
                    return "unknown — this game exe does not match a build the editor knows how to patch, so array-limit patching is off for safety; nothing will be written.";
                case GamePatcher.PatchState.Ambiguous:
                    return "unknown — the patch pattern matched more than once in this exe, so array-limit patching is off for safety.";
                default:
                    return "unknown.";
            }
        }

        // Reads the infinite-ammo state (clamp site +
        // routine site) and rebuilds the status row.
        private void RefreshInfiniteAmmoStateInternal()
        {
            try
            {
                var state = GamePatcher.GetInfiniteAmmoState(
                    this.GameExePath, this.GamePatchGame);
                this._InfiniteAmmoClampState = state.ClampState;
                this._InfiniteAmmoCaveState = state.CaveState;
            }
            catch
            {
                this._InfiniteAmmoClampState = GamePatcher.PatchState.Unreadable;
                this._InfiniteAmmoCaveState = GamePatcher.PatchState.Unreadable;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._InfiniteAmmoStatusText =
                    "infinite ammo: not available — this exe looks like the standalone Assault on Dragon Keep game. Point the card at Borderlands 2 or The Pre-Sequel.";
            }
            else if (this._InfiniteAmmoClampState == GamePatcher.PatchState.ExeMissing)
            {
                this._InfiniteAmmoStatusText =
                    "infinite ammo: game exe not found yet.";
            }
            else if (this._InfiniteAmmoClampState == GamePatcher.PatchState.Unreadable)
            {
                this._InfiniteAmmoStatusText =
                    "infinite ammo: the game exe could not be read. Check the path above.";
            }
            else
            {
                this._InfiniteAmmoStatusText =
                    "infinite ammo: " + DescribeInfiniteAmmoState();
            }
        }

        private string DescribeInfiniteAmmoState()
        {
            if (this._InfiniteAmmoClampState == GamePatcher.PatchState.Disabled &&
                this._InfiniteAmmoCaveState == GamePatcher.PatchState.Disabled)
            {
                return "on — ammo pools (grenades included) never go down, so your reserve never empties. The clip still counts down and reloads like normal. To test it: watch the reserve number while firing — it never drops.";
            }

            if (this._InfiniteAmmoClampState == GamePatcher.PatchState.Enabled &&
                this._InfiniteAmmoCaveState == GamePatcher.PatchState.Enabled)
            {
                return "off — ammo runs out like stock.";
            }

            if (this._InfiniteAmmoClampState == GamePatcher.PatchState.UnknownBuild ||
                this._InfiniteAmmoCaveState == GamePatcher.PatchState.UnknownBuild)
            {
                return "unknown — this game exe does not match a build the editor knows how to patch, so infinite-ammo patching is off for safety; nothing will be written.";
            }

            if (this._InfiniteAmmoClampState == GamePatcher.PatchState.Ambiguous ||
                this._InfiniteAmmoCaveState == GamePatcher.PatchState.Ambiguous)
            {
                return "unknown — a patch pattern matched more than once in this exe, so infinite-ammo patching is off for safety.";
            }

            return "partly patched — one site is patched and the other is stock. Enable finishes the patch; Restore puts both back.";
        }

        // Reads the currency-cap state and rebuilds the cap
        // rows; the input fields reset to the exe's current
        // caps.
        private void RefreshCurrencyStateInternal()
        {
            try
            {
                var state = GamePatcher.GetCurrencyState(
                    this.GameExePath, this.GamePatchGame);
                this._CurrencyState = state.State;
                this._CurrencyValues = state.Values;
                this._CurrencyHasRecord = state.HasRecord;
            }
            catch
            {
                this._CurrencyState = GamePatcher.PatchState.Unreadable;
                this._CurrencyValues = null;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._CurrencyStatusText =
                    "currency caps: not available — this exe looks like the standalone Assault on Dragon Keep game. Point the card at Borderlands 2 or The Pre-Sequel.";
                return;
            }

            switch (this._CurrencyState)
            {
                case GamePatcher.PatchState.ExeMissing:
                    this._CurrencyStatusText =
                        "currency caps: game exe not found yet.";
                    return;
                case GamePatcher.PatchState.Unreadable:
                    this._CurrencyStatusText =
                        "currency caps: the game exe could not be read. Check the path above.";
                    return;
                case GamePatcher.PatchState.NotCovered:
                    this._CurrencyStatusText =
                        "currency caps: not covered for this build — this Pre-Sequel exe is the pre-UHD build, whose currency table layout couldn't be verified (the Hex Multitool reads its caps at one pair of offsets and writes at another), so the editor won't guess at it. The current UHD/2022 builds are covered.";
                    return;
                case GamePatcher.PatchState.UnknownBuild:
                    this._CurrencyStatusText =
                        "currency caps: unknown — this game exe does not match a build the editor knows how to patch, so currency patching is off for safety; nothing will be written.";
                    return;
                case GamePatcher.PatchState.Ambiguous:
                    this._CurrencyStatusText =
                        "currency caps: unknown — the cap table matched more than once in this exe, so currency patching is off for safety.";
                    return;
            }

            var names = GamePatcher.CurrencySlotNames(this.GamePatchGame);
            var stocks = GamePatcher.CurrencyStockValues(this.GamePatchGame);
            var lines = new List<string>();
            for (int i = 0; i < names.Length; i++)
            {
                int value = this._CurrencyValues[i];
                lines.Add(names[i].ToLowerInvariant() + ": " +
                    FormatCapValue(value) +
                    (value == stocks[i]
                        ? " (stock)"
                        : " (stock is " + FormatCapValue(stocks[i]) + ")"));
                this.SetCurrencyInputFor(names[i], FormatCapValue(value));
            }

            this._CurrencyStatusText = string.Join("\n", lines.ToArray());
        }

        // Reads the backpack/bank space state and rebuilds
        // the space rows; the input fields reset to the
        // exe's current space.
        private void RefreshBackpackStateInternal()
        {
            try
            {
                var state = GamePatcher.GetBackpackState(
                    this.GameExePath, this.GamePatchGame);
                this._BackpackState = state.State;
                this._BackpackSpaceValue = state.BackpackSpace;
                this._VaultSpaceValue = state.VaultSpace;
                this._BackpackHasRecord = state.HasRecord;
            }
            catch
            {
                this._BackpackState = GamePatcher.PatchState.Unreadable;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._BackpackStatusText =
                    "backpack & bank space: not available — this exe looks like the standalone Assault on Dragon Keep game. Point the card at Borderlands 2 or The Pre-Sequel.";
                return;
            }

            switch (this._BackpackState)
            {
                case GamePatcher.PatchState.ExeMissing:
                    this._BackpackStatusText =
                        "backpack & bank space: game exe not found yet.";
                    return;
                case GamePatcher.PatchState.Unreadable:
                    this._BackpackStatusText =
                        "backpack & bank space: the game exe could not be read. Check the path above.";
                    return;
                case GamePatcher.PatchState.UnknownBuild:
                    this._BackpackStatusText =
                        "backpack & bank space: unknown — this game exe does not match a build the editor knows how to patch, so space patching is off for safety; nothing will be written.";
                    return;
                case GamePatcher.PatchState.Ambiguous:
                    this._BackpackStatusText =
                        "backpack & bank space: unknown — the space table matched more than once in this exe, so space patching is off for safety.";
                    return;
            }

            int backpackStock = GamePatcher.BackpackStockSpace(this.GamePatchGame);
            int vaultStock = GamePatcher.VaultStockSpace(this.GamePatchGame);
            this._BackpackStatusText =
                "backpack space: " + FormatCapValue(this._BackpackSpaceValue) + " slots" +
                    (this._BackpackSpaceValue == backpackStock
                        ? " (stock)"
                        : " (stock is " + FormatCapValue(backpackStock) + ")") +
                "\nbank space: " + FormatCapValue(this._VaultSpaceValue) + " slots" +
                    (this._VaultSpaceValue == vaultStock
                        ? " (stock)"
                        : " (stock is " + FormatCapValue(vaultStock) + ")");
            this._BackpackSpaceInput = FormatCapValue(this._BackpackSpaceValue);
            this._VaultSpaceInput = FormatCapValue(this._VaultSpaceValue);
        }

        private void RefreshMaxLevelStateInternal()
        {
            try
            {
                var state = GamePatcher.GetMaxLevelState(
                    this.GameExePath, this.GamePatchGame);
                this._MaxLevelState = state.State;
                this._MaxLevelCurrent = state.CurrentMax;
                this._MaxLevelStock = state.StockMax;
                this._MaxLevelCanRestore = state.CanRestore;
                this._MaxLevelHasRecord = state.HasRecord;
            }
            catch
            {
                this._MaxLevelState = GamePatcher.PatchState.Unreadable;
                this._MaxLevelCanRestore = false;
            }

            if (this._DragonKeepStandalone == true)
            {
                this._MaxLevelStatusText =
                    "max level: not available — this exe looks like the standalone Assault on Dragon Keep game. Point the card at Borderlands 2 or The Pre-Sequel.";
                return;
            }

            switch (this._MaxLevelState)
            {
                case GamePatcher.PatchState.ExeMissing:
                    this._MaxLevelStatusText =
                        "max level: game exe not found yet.";
                    return;
                case GamePatcher.PatchState.Unreadable:
                    this._MaxLevelStatusText =
                        "max level: the game exe could not be read. Check the path above.";
                    return;
                case GamePatcher.PatchState.UnknownBuild:
                    this._MaxLevelStatusText =
                        "max level: unknown — this game exe does not match a build the editor knows how to patch, so max-level patching is off for safety; nothing will be written.";
                    return;
                case GamePatcher.PatchState.Ambiguous:
                    this._MaxLevelStatusText = this._MaxLevelCanRestore == true
                        ? "max level: mixed — the max-level sites are in mixed states (some stock, some raised), likely from another tool. Restore max level puts the stock cap back."
                        : "max level: unknown — a max-level pattern matched more than once in this exe, so max-level patching is off for safety.";
                    return;
            }

            this._MaxLevelStatusText =
                "max level: " + FormatCapValue(this._MaxLevelCurrent) +
                    (this._MaxLevelCurrent == this._MaxLevelStock
                        ? " (stock)"
                        : " (stock is " + FormatCapValue(this._MaxLevelStock) + ")");
            this._MaxLevelInput = FormatCapValue(this._MaxLevelCurrent);
        }

        private string DescribeConsoleKey()
        {
            if (this._ConsoleIniFound == false)
            {
                return "WillowInput.ini not found — launch the game once so it creates its config files, then set the key here.";
            }

            if (this._ConsoleCurrentKey == null)
            {
                return "not set in WillowInput.ini yet — pick a key below and enable the console.";
            }

            return this._ConsoleCurrentKey + " (in WillowInput.ini).";
        }

        private static string DescribePatchState(GamePatcher.PatchState state, string kind)
        {
            switch (state)
            {
                case GamePatcher.PatchState.Enabled:
                    return "ON — the game will delete hybrid " + kind + "s when it loads.";
                case GamePatcher.PatchState.Disabled:
                    return "OFF — hybrid " + kind + "s will survive loading. (Steam's \"verify integrity of game files\" turns it back on; just disable it again here.)";
                case GamePatcher.PatchState.UnknownBuild:
                    return "unknown — this game exe does not match a build the editor knows how to patch (a game update can cause this). Patching is off for safety; nothing will be written.";
                case GamePatcher.PatchState.Ambiguous:
                    return "unknown — the patch pattern matched more than once in this exe, so patching is off for safety. Restore can still put a backup back.";
                case GamePatcher.PatchState.NotCovered:
                    return "not covered yet — no verified " + kind + " patterns for this game, so hybrid " + kind + "s still need the Sanity Saver SDK mod. A read-only diagnostic scan runs below and its results go to the error log, so the patterns can be verified and added.";
                case GamePatcher.PatchState.Unreadable:
                    return "could not be read.";
                default:
                    return "unknown.";
            }
        }

        // When the item call site does not resolve cleanly on
        // this exe (unknown build or ambiguous), scan it
        // (read-only) for locator candidates and put the report
        // in the error log, once per exe version. The status
        // line shows the candidate count.
        private void RunItemDiagnosticIfNeeded()
        {
            try
            {
                if ((this._ItemPatchState != GamePatcher.PatchState.UnknownBuild &&
                        this._ItemPatchState != GamePatcher.PatchState.Ambiguous &&
                        this._ItemPatchState != GamePatcher.PatchState.NotCovered) ||
                    this._WeaponPatchState == GamePatcher.PatchState.ExeMissing ||
                    this._WeaponPatchState == GamePatcher.PatchState.Unreadable)
                {
                    return;
                }

                var exePath = this.GameExePath;
                var info = new FileInfo(exePath);
                var key = exePath + "|" + info.Length + "|" +
                    info.LastWriteTimeUtc.Ticks;
                if (this._ItemDiagnosticKey == key)
                {
                    return;
                }

                this._ItemDiagnosticKey = key;
                int candidateCount;
                var report = GamePatcher.RunItemDiagnostic(exePath, this.GamePatchGame, out candidateCount);
                ErrorLog.Log(report, null);
                this._GamePatchStatusText +=
                    "\nitem diagnostic: " + candidateCount +
                    " call-site candidate(s) found — full report is in the error log (Error Log tab). Send it to Aurora so the item pattern can be checked for this build.";
            }
            catch
            {
                // The diagnostic must never break Settings.
            }
        }

        public void DisableSanityCheck()
        {
            var exeName = this.GamePatchExeName;
            var gameName = this.GamePatchGame == GameKind.PreSequel
                ? "Borderlands: The Pre-Sequel"
                : "Borderlands 2";
            var confirm = ThemedMessageBox.Show(
                "Disable the sanity check in " + exeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + exeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• a few bytes in the exe are changed — the same edit OpenBLCMM and the Hex Multitool make\n" +
                "• hybrid and modded gear will then survive loading in game\n" +
                "• \"Restore original\" puts the backup back at any time\n\n" +
                "Quit " + gameName + " first if it is running. Steam's \"verify integrity of game files\" will undo this — just disable it again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.DisableSanityCheck(this.GameExePath, this.GamePatchGame);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreGameExe()
        {
            var confirm = ThemedMessageBox.Show(
                "Restore the original " + this.GamePatchExeName + "?\n\n" +
                "The newest backup is copied back over the game exe and checked byte-for-byte. The sanity check will be back on, so the game will delete hybrid and modded gear on load again.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreOriginal(this.GameExePath, this.GamePatchGame);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void EnableConsole()
        {
            var confirm = ThemedMessageBox.Show(
                "Enable the in-game console in " + this.GamePatchExeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• the `set` command is enabled and the auto-`say` prefix is removed — the same edits the Hex Multitool makes\n" +
                "• the console key (" + this.SelectedConsoleKey + ") is written to WillowInput.ini, after backing that file up too\n" +
                "• \"Restore console\" puts both back at any time\n\n" +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo the exe edits — just enable the console again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.EnableConsole(
                this.GameExePath, this.GamePatchGame, this.SelectedConsoleKey);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreConsole()
        {
            var confirm = ThemedMessageBox.Show(
                "Restore the console patches in " + this.GamePatchExeName + "?\n\n" +
                "The `set` command and the auto-`say` prefix go back to stock, and WillowInput.ini is restored from its backup (the console key goes back to what it was). The sanity check patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreConsole(this.GameExePath, this.GamePatchGame);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RemoveArrayLimit()
        {
            var confirm = ThemedMessageBox.Show(
                "Remove the 100-entry array limit in " + this.GamePatchExeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• the cap and its truncation warning are patched out — the modern form of the edit OpenBLCMM makes (an older tool's patch bytes are upgraded to match)\n" +
                "• big text mods then load past the game's 100-entry array cap instead of being cut off\n" +
                "• \"Restore array limit\" puts the cap back at any time\n\n" +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo this — just remove the limit again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.EnableArrayLimit(this.GameExePath, this.GamePatchGame);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreArrayLimit()
        {
            var confirm = ThemedMessageBox.Show(
                "Restore the 100-entry array limit in " + this.GamePatchExeName + "?\n\n" +
                "The cap and its truncation warning go back to stock, so big text mods get cut off at 100 entries again. The sanity check and console patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreArrayLimit(this.GameExePath, this.GamePatchGame);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void EnableInfiniteAmmo()
        {
            var confirm = ThemedMessageBox.Show(
                "Turn on infinite ammo in " + this.GamePatchExeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• ammo pools (grenades included) stop going down when you fire, so your reserve never empties — the clip still counts down and reloads like normal, the reload just always refills\n" +
                "• health, shields" + (this.GamePatchGame == GameKind.PreSequel ? ", oxygen" : "") + " and experience are untouched\n" +
                "• if a pool is empty, pick up that ammo once and it never runs out from there\n" +
                "• \"Restore infinite ammo\" puts stock ammo behaviour back at any time\n\n" +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo this — just turn it on again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.EnableInfiniteAmmo(this.GameExePath, this.GamePatchGame);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreInfiniteAmmo()
        {
            var confirm = ThemedMessageBox.Show(
                "Restore stock ammo behaviour in " + this.GamePatchExeName + "?\n\n" +
                "Ammo pools go down when you fire again, exactly like stock. The sanity check, console and array-limit patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreInfiniteAmmo(this.GameExePath, this.GamePatchGame);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void ApplyCurrencyCaps()
        {
            var names = GamePatcher.CurrencySlotNames(this.GamePatchGame);
            var stocks = GamePatcher.CurrencyStockValues(this.GamePatchGame);
            var maxes = GamePatcher.CurrencyMaxValues(this.GamePatchGame);
            var values = new int[names.Length];
            var lines = new List<string>();
            for (int i = 0; i < names.Length; i++)
            {
                int value;
                if (TryParseValueInput(
                        this.CurrencyInputFor(names[i]),
                        stocks[i], maxes[i], out value) == false)
                {
                    ThemedMessageBox.Show(
                        "The " + names[i].ToLowerInvariant() +
                        " must be a whole number between " +
                        FormatCapValue(stocks[i]) + " and " +
                        FormatCapValue(maxes[i]) +
                        ". Nothing was changed.",
                        "Game Patches",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                values[i] = value;
                lines.Add(names[i].ToLowerInvariant() + ": " +
                    FormatCapValue(value));
            }

            var confirm = ThemedMessageBox.Show(
                "Change the currency caps in " + this.GamePatchExeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• the cap numbers in the exe's constant table are changed — the same edit the Hex Multitool makes\n" +
                "• characters can then hold that much before the game stops counting\n" +
                "• \"Restore currency caps\" puts the original numbers back at any time\n\n" +
                "New caps:\n" + string.Join("\n", lines.ToArray()) + "\n\n" +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo this — just apply the caps again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.ApplyCurrencyCaps(
                this.GameExePath, this.GamePatchGame, values);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreCurrencyCaps()
        {
            var confirm = ThemedMessageBox.Show(
                "Restore the currency caps in " + this.GamePatchExeName + "?\n\n" +
                "The caps go back to the numbers that were in the exe before this editor first changed them (or the stock caps, if those weren't recorded). Anything a character is holding above the restored cap stays in the save — the game just stops adding more until it drops below the cap. The sanity check, console and array-limit patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreCurrencyCaps(this.GameExePath, this.GamePatchGame);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void ApplyBackpackSpace()
        {
            int backpack;
            int vault;
            if (TryParseValueInput(
                    this._BackpackSpaceInput,
                    GamePatcher.BackpackStockSpace(this.GamePatchGame),
                    GamePatcher.MaxSpaceValue,
                    out backpack) == false ||
                TryParseValueInput(
                    this._VaultSpaceInput,
                    GamePatcher.VaultStockSpace(this.GamePatchGame),
                    GamePatcher.MaxSpaceValue,
                    out vault) == false)
            {
                ThemedMessageBox.Show(
                    "Backpack space must be a whole number between " +
                    FormatCapValue(GamePatcher.BackpackStockSpace(this.GamePatchGame)) +
                    " and " + FormatCapValue(GamePatcher.MaxSpaceValue) +
                    ", and bank space between " +
                    FormatCapValue(GamePatcher.VaultStockSpace(this.GamePatchGame)) +
                    " and " + FormatCapValue(GamePatcher.MaxSpaceValue) +
                    ". Nothing was changed.",
                    "Game Patches",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var confirm = ThemedMessageBox.Show(
                "Change the backpack and bank space in " + this.GamePatchExeName + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• the space numbers in the exe are changed — the same edit the Hex Multitool makes\n" +
                "• the bigger space applies once the matching SDUs are bought in game: backpack " +
                FormatCapValue(backpack) + " slots, bank " + FormatCapValue(vault) + " slots\n" +
                "• \"Restore space\" puts the original numbers back at any time\n\n" +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo this — just apply the space again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.ApplyBackpackSpace(
                this.GameExePath, this.GamePatchGame, backpack, vault);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreBackpackSpace()
        {
            var confirm = ThemedMessageBox.Show(
                "Restore the backpack and bank space in " + this.GamePatchExeName + "?\n\n" +
                "The space goes back to the numbers that were in the exe before this editor first changed them (or the stock space, if those weren't recorded). Gear already in an oversized backpack or bank stays there — you just can't add more until it's under the restored space. The sanity check, console and array-limit patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreBackpackSpace(this.GameExePath, this.GamePatchGame);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void ApplyMaxLevel()
        {
            int maxLevel;
            if (TryParseValueInput(
                    this._MaxLevelInput,
                    this._MaxLevelStock,
                    GamePatcher.MaxLevelMaxValue,
                    out maxLevel) == false)
            {
                ThemedMessageBox.Show(
                    "Max level must be a whole number between " +
                    FormatCapValue(this._MaxLevelStock) +
                    " (stock) and " +
                    FormatCapValue(GamePatcher.MaxLevelMaxValue) +
                    ". Nothing was changed.",
                    "Game Patches",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            var opWarning = this.MaxLevelOpWarningText;
            var confirm = ThemedMessageBox.Show(
                "Raise the max level in " + this.GamePatchExeName + " to " + maxLevel + "?\n\n" +
                "What happens:\n" +
                "• a timestamped backup of " + this.GamePatchExeName + " is made first (next to the game exe and in your AppData folder)\n" +
                "• the level-cap sites in the exe are changed — the same edit the Hex Multitool makes\n" +
                "• characters can level past " + FormatCapValue(this._MaxLevelStock) + " and enemies scale with them\n" +
                "• \"Restore max level\" puts the stock cap back at any time\n\n" +
                (string.IsNullOrEmpty(opWarning) == true
                    ? ""
                    : opWarning + "\n\n") +
                "Quit the game first if it is running. Steam's \"verify integrity of game files\" will undo this — just apply the max level again here.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.ApplyMaxLevel(
                this.GameExePath, this.GamePatchGame, maxLevel);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        public void RestoreMaxLevel()
        {
            var confirm = ThemedMessageBox.Show(
                "Restore the max level in " + this.GamePatchExeName + "?\n\n" +
                "The cap goes back to the stock " + FormatCapValue(this._MaxLevelStock) + ". Characters already above it keep their level and gear — they just stop gaining levels until the cap is raised again. The sanity check, console, array-limit, currency and space patches are not touched.\n\n" +
                "Quit the game first if it is running.\n\n" +
                "Game exe:\n" + this.GameExePath,
                "Game Patches",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            var result = GamePatcher.RestoreMaxLevel(this.GameExePath, this.GamePatchGame);
            ThemedMessageBox.Show(
                result.Message,
                "Game Patches",
                MessageBoxButton.OK,
                result.Success == true
                    ? MessageBoxImage.Information
                    : MessageBoxImage.Warning);
            this.RefreshGamePatchStateInternal();
        }

        // ---- Text Mods (2026-12-05 upgrade) ----
        // Real BLCMM categories: per-mod category tree with
        // ticks, deploy merges ticked categories only, exec/
        // say lines always deploy (BLCMM behavior, stated in
        // the card). Enabled state + category ticks + order
        // persist via TextMods.SaveState.

        private readonly ObservableCollection<TextModEntry> _TextModEntries =
            new ObservableCollection<TextModEntry>();
        private string _TextModsStatusText = "";
        private bool _TextModsLoaded;

        // 1.4.1: mod scans run in the background (kicked off at
        // app startup, Terry's approach) and cache per game for
        // the session, so the Mods section opens instantly
        // instead of freezing for seconds on big mod packs.
        // Refresh buttons clear the current game's cache and
        // rescan. A card shows its loading line only while its
        // own scan is still running.
        private readonly Dictionary<GameKind, List<TextModEntry>> _TextModsCache =
            new Dictionary<GameKind, List<TextModEntry>>();
        private List<Bl1TextModEntry> _Bl1TextModsCache;
        private readonly Dictionary<string, List<SdkModInfo>> _SdkModsCache =
            new Dictionary<string, List<SdkModInfo>>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<GameKind> _TextModsScanning = new HashSet<GameKind>();
        private bool _Bl1TextModsScanning;
        private readonly HashSet<string> _SdkScanning =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _TextModsLoading;
        private bool _Bl1TextModsLoading;
        private bool _SdkLoading;

        public Visibility TextModsLoadingVisibility
        {
            get { return this._TextModsLoading == true ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility Bl1TextModsLoadingVisibility
        {
            get { return this._Bl1TextModsLoading == true ? Visibility.Visible : Visibility.Collapsed; }
        }

        public Visibility SdkLoadingVisibility
        {
            get { return this._SdkLoading == true ? Visibility.Visible : Visibility.Collapsed; }
        }

        private void SetTextModsLoading(bool value)
        {
            if (this._TextModsLoading != value)
            {
                this._TextModsLoading = value;
                this.NotifyOfPropertyChange(nameof(TextModsLoadingVisibility));
            }
        }

        private void SetBl1TextModsLoading(bool value)
        {
            if (this._Bl1TextModsLoading != value)
            {
                this._Bl1TextModsLoading = value;
                this.NotifyOfPropertyChange(nameof(Bl1TextModsLoadingVisibility));
            }
        }

        private void SetSdkLoading(bool value)
        {
            if (this._SdkLoading != value)
            {
                this._SdkLoading = value;
                this.NotifyOfPropertyChange(nameof(SdkLoadingVisibility));
            }
        }

        private static void RunOnUiThread(System.Action action)
        {
            var dispatcher = Application.Current == null ? null : Application.Current.Dispatcher;
            if (dispatcher == null || dispatcher.CheckAccess() == true)
            {
                action();
            }
            else
            {
                dispatcher.BeginInvoke(action);
            }
        }

        // Called once at app startup (AppBootstrapper): scan
        // every game's mod libraries in the background so the
        // Mods section is already populated when Terry opens
        // it. Nothing here blocks the main window.
        public void BeginBackgroundScans()
        {
            this.LoadTextModsAsync(GameKind.Borderlands2);
            this.LoadTextModsAsync(GameKind.PreSequel);
            this.LoadBl1TextModsAsync();
            this.LoadSdkModsAsyncForGame(GameKind.Borderlands2);
            this.LoadSdkModsAsyncForGame(GameKind.PreSequel);
            this.LoadSdkModsAsyncForGame(GameKind.Borderlands1);
        }
        private TextModEntry _SelectedTextMod;
        private readonly ObservableCollection<TextModCategoryRow> _TextModCategoryRows =
            new ObservableCollection<TextModCategoryRow>();

        public ObservableCollection<TextModEntry> TextModEntries
        {
            get
            {
                if (this._TextModsLoaded == false)
                {
                    this.EnsureTextModsLoaded();
                }

                return this._TextModEntries;
            }
        }

        public string TextModsStatusText
        {
            get { return this._TextModsStatusText; }
        }

        public Visibility TextModsNormalVisibility
        {
            get
            {
                return this.GamePatchGame == GameKind.Borderlands1 ||
                       this.IsOakModsGame
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        public Visibility TextModsBl1Visibility
        {
            get
            {
                return this.GamePatchGame == GameKind.Borderlands1
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public string TextModsLibraryPath
        {
            get
            {
                return this.GamePatchGame == GameKind.Borderlands1
                    ? Bl1TextMods.LibraryFolder()
                    : TextMods.LibraryFolder(this.GamePatchGame);
            }
        }

        public string TextModsDeployedText
        {
            get
            {
                if (this.GamePatchGame == GameKind.Borderlands1)
                {
                    return this.Bl1TextModsDeployedText;
                }

                var exePath = SettingsViewModel.CurrentGameExePath(this.GamePatchGame);
                if (string.IsNullOrEmpty(exePath) == true)
                {
                    return "Pick your game exe in the Game Patches card above first.";
                }

                var deployed = TextMods.DeployedPath(exePath);
                return TextMods.IsDeployed(exePath) == true
                    ? "Deployed: " + deployed + " — at the title screen, open the console and run: exec " + TextMods.DeployedFileName
                    : "Not deployed yet. Deploy writes " + deployed + "; in game, run: exec " + TextMods.DeployedFileName;
            }
        }

        public string TextModsConsoleText
        {
            get { return this.ModsConsoleStatusText; }
        }

        public string TextModsGameNote
        {
            get
            {
                if (this.GamePatchGame == GameKind.Borderlands1)
                {
                    return "Text mods for Borderlands 1 — exec files of set commands, merged into one patch.txt. The edition follows the Game Patches card above; the mod library is shared by both editions.";
                }

                return this.GamePatchGame == GameKind.PreSequel
                    ? "Text mods for Borderlands: The Pre-Sequel (they deploy beside the Pre-Sequel exe)."
                    : "Text mods for Borderlands 2 (they deploy beside the Borderlands 2 exe). Switch the game in the Game Patches card above for Pre-Sequel mods.";
            }
        }

        public TextModEntry SelectedTextMod
        {
            get { return this._SelectedTextMod; }

            set
            {
                if (this._SelectedTextMod == value)
                {
                    return;
                }

                this._SelectedTextMod = value;
                this.NotifyOfPropertyChange(nameof(SelectedTextMod));
                this.RebuildCategoryRows();
                this.NotifyOfPropertyChange(nameof(HasSelectedTextMod));
                this.NotifyOfPropertyChange(nameof(SelectedTextModTickedSummary));
            }
        }

        public bool HasSelectedTextMod
        {
            get { return this._SelectedTextMod != null; }
        }

        public ObservableCollection<TextModCategoryRow> TextModCategoryRows
        {
            get { return this._TextModCategoryRows; }
        }

        public string SelectedTextModTickedSummary
        {
            get
            {
                return this._SelectedTextMod == null
                    ? ""
                    : this._SelectedTextMod.TickedSummary;
            }
        }

        // 1.4.3: "Also deploy commands the file switched
        // off" (Terry's ask). One value per game, persisted
        // in the text-mods state file and mirrored onto
        // every entry so deploy, counts, and category rows
        // all read the same truth.
        private bool _TextModsIncludeFileOff;

        public bool TextModsIncludeFileOff
        {
            get { return this._TextModsIncludeFileOff; }
            set
            {
                if (this._TextModsIncludeFileOff == value)
                {
                    return;
                }

                this._TextModsIncludeFileOff = value;
                foreach (var entry in this._TextModEntries)
                {
                    entry.IncludeFileOffCommands = value;
                }

                if (this.GamePatchGame != GameKind.Borderlands1)
                {
                    TextMods.SaveState(this.GamePatchGame, this._TextModEntries);
                }

                foreach (var row in this._TextModCategoryRows)
                {
                    row.RefreshDisplayRecursive();
                }

                this.NotifyOfPropertyChange(nameof(TextModsIncludeFileOff));
                this.NotifyOfPropertyChange(nameof(SelectedTextModTickedSummary));
            }
        }

        // Refresh button / after library file changes: drop
        // the current game's cache and rescan in the
        // background (the card shows its loading line).
        public void RefreshTextMods()
        {
            this._TextModsLoaded = true;
            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                this.RefreshBl1TextMods();
                this.ShowBl1TextModsCard();
                return;
            }

            this._TextModsCache.Remove(this.GamePatchGame);
            this.LoadTextModsAsync(this.GamePatchGame);
        }

        private void EnsureTextModsLoaded()
        {
            this._TextModsLoaded = true;
            if (this.IsOakModsGame)
            {
                return;
            }

            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                this.ShowBl1TextModsCard();
                return;
            }

            List<TextModEntry> cached;
            if (this._TextModsCache.TryGetValue(this.GamePatchGame, out cached) == true)
            {
                this.ApplyTextMods(cached);
            }
            else
            {
                this.LoadTextModsAsync(this.GamePatchGame);
            }
        }

        // Borderlands 1 text mods are console exec files with
        // their own engine (Bl1TextMods) and library. Never
        // load another game's library under BL1.
        private void ShowBl1TextModsCard()
        {
            foreach (var old in this._TextModEntries)
            {
                old.PropertyChanged -= this.OnTextModEntryChanged;
            }

            this._TextModEntries.Clear();
            this._SelectedTextMod = null;
            this.RebuildCategoryRows();
            this.EnsureBl1TextModsLoaded();
            this.NotifyOfPropertyChange(nameof(TextModsLibraryPath));
            this.NotifyOfPropertyChange(nameof(TextModsDeployedText));
            this.NotifyOfPropertyChange(nameof(TextModsConsoleText));
            this.NotifyOfPropertyChange(nameof(TextModsGameNote));
            this.NotifyOfPropertyChange(nameof(SelectedTextMod));
            this.NotifyOfPropertyChange(nameof(HasSelectedTextMod));
            this.NotifyOfPropertyChange(nameof(SelectedTextModTickedSummary));
        }

        private void LoadTextModsAsync(GameKind game)
        {
            if (this._TextModsScanning.Contains(game) == true)
            {
                if (this.GamePatchGame == game)
                {
                    this.SetTextModsLoading(true);
                }

                return;
            }

            this._TextModsScanning.Add(game);
            if (this.GamePatchGame == game)
            {
                this.SetTextModsLoading(true);
            }

            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                List<TextModEntry> entries;
                try
                {
                    entries = TextMods.LoadLibrary(game);
                }
                catch (Exception ex)
                {
                    ErrorLog.Log("Text Mods background scan failed: " + game, ex);
                    entries = new List<TextModEntry>();
                }

                RunOnUiThread(() =>
                {
                    this._TextModsScanning.Remove(game);
                    this._TextModsCache[game] = entries;
                    if (this.GamePatchGame == game)
                    {
                        this.SetTextModsLoading(false);
                        this.ApplyTextMods(entries);
                    }
                });
            });
        }

        private void ApplyTextMods(List<TextModEntry> entries)
        {
            this._TextModsIncludeFileOff =
                TextMods.LoadIncludeFileOff(this.GamePatchGame);
            this.NotifyOfPropertyChange(nameof(TextModsIncludeFileOff));
            foreach (var old in this._TextModEntries)
            {
                old.PropertyChanged -= this.OnTextModEntryChanged;
            }

            this._TextModEntries.Clear();
            foreach (var entry in entries)
            {
                entry.PropertyChanged += this.OnTextModEntryChanged;
                this._TextModEntries.Add(entry);
            }

            if (this._SelectedTextMod != null &&
                this._TextModEntries.Contains(this._SelectedTextMod) == false)
            {
                this._SelectedTextMod = null;
            }

            this.RebuildCategoryRows();
            this.NotifyOfPropertyChange(nameof(TextModsLibraryPath));
            this.NotifyOfPropertyChange(nameof(TextModsDeployedText));
            this.NotifyOfPropertyChange(nameof(TextModsConsoleText));
            this.NotifyOfPropertyChange(nameof(TextModsGameNote));
            this.NotifyOfPropertyChange(nameof(SelectedTextMod));
            this.NotifyOfPropertyChange(nameof(HasSelectedTextMod));
            this.NotifyOfPropertyChange(nameof(SelectedTextModTickedSummary));
        }

        private void OnTextModEntryChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "Enabled" &&
                this.GamePatchGame != GameKind.Borderlands1)
            {
                TextMods.SaveState(this.GamePatchGame, this._TextModEntries);
                this._TextModsStatusText = "";
                this.NotifyOfPropertyChange(nameof(TextModsStatusText));
            }
        }

        public void TextModToggled()
        {
            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                return;
            }

            TextMods.SaveState(this.GamePatchGame, this._TextModEntries);
            this._TextModsStatusText = "";
            this.NotifyOfPropertyChange(nameof(TextModsStatusText));
        }

        // 1.4.1: categories are a real hierarchy now (TreeView
        // with virtualization). The old flat list realized all
        // 3,055 rows of a big pack at once and lagged; tick
        // state lives in these row view models (backed by the
        // entry's cached category states), never in containers,
        // so virtualization cannot lose a tick. Top-level
        // categories start expanded, deeper ones collapsed.
        private void RebuildCategoryRows()
        {
            this._TextModCategoryRows.Clear();
            if (this._SelectedTextMod == null)
            {
                return;
            }

            foreach (var child in this._SelectedTextMod.Root.Children)
            {
                this._TextModCategoryRows.Add(
                    BuildCategoryRow(this._SelectedTextMod, child, 0));
            }
        }

        private static TextModCategoryRow BuildCategoryRow(
            TextModEntry entry,
            TextModCategory category,
            int depth)
        {
            var row = new TextModCategoryRow(entry, category, depth)
            {
                IsExpanded = depth == 0,
            };
            foreach (var child in category.Children)
            {
                row.Children.Add(BuildCategoryRow(entry, child, depth + 1));
            }

            return row;
        }

        public void ToggleTextModCategory(TextModCategoryRow row)
        {
            if (row == null || this._SelectedTextMod == null)
            {
                return;
            }

            var state = this._SelectedTextMod.CategoryState(row.Category);
            this._SelectedTextMod.SetCategoryOn(row.Category, state == 0);
            TextMods.SaveState(this.GamePatchGame, this._TextModEntries);
            foreach (var other in this._TextModCategoryRows)
            {
                other.RefreshStateRecursive();
            }

            this.NotifyOfPropertyChange(nameof(SelectedTextModTickedSummary));
        }

        public void EditTextMod(TextModEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            var window = new TextModEditorWindow(entry);
            if (window.ShowDialog() == true && window.UpdatedEntry != null)
            {
                var updated = window.UpdatedEntry;
                var index = this._TextModEntries.IndexOf(entry);
                if (index >= 0)
                {
                    entry.PropertyChanged -= this.OnTextModEntryChanged;
                    updated.PropertyChanged += this.OnTextModEntryChanged;
                    this._TextModEntries[index] = updated;
                    TextMods.SaveState(this.GamePatchGame, this._TextModEntries);
                    this.SelectedTextMod = updated;
                    this._TextModsStatusText = "Saved " + updated.FileName + " — now " + updated.CountsText + ".";
                    this.NotifyOfPropertyChange(nameof(TextModsStatusText));
                }
            }
        }

        public void MoveTextModUp(TextModEntry entry)
        {
            var index = this._TextModEntries.IndexOf(entry);
            if (index > 0)
            {
                this._TextModEntries.Move(index, index - 1);
                TextMods.SaveState(this.GamePatchGame, this._TextModEntries);
            }
        }

        public void MoveTextModDown(TextModEntry entry)
        {
            var index = this._TextModEntries.IndexOf(entry);
            if (index >= 0 && index < this._TextModEntries.Count - 1)
            {
                this._TextModEntries.Move(index, index + 1);
                TextMods.SaveState(this.GamePatchGame, this._TextModEntries);
            }
        }

        public void AddTextMod()
        {
            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                return;
            }

            var dialog = new OpenFileDialog
            {
                Title = "Add a text mod",
                Filter = "Text mods (*.txt;*.blcm)|*.txt;*.blcm|All files (*.*)|*.*",
                Multiselect = true,
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            var added = 0;
            string lastError = null;
            foreach (var file in dialog.FileNames)
            {
                string error;
                if (TextMods.AddModFile(this.GamePatchGame, file, out error) != null)
                {
                    added++;
                }
                else
                {
                    lastError = error;
                }
            }

            this.RefreshTextMods();
            this._TextModsStatusText = added > 0
                ? "Added " + added + " mod(s) to the library. Tick the ones you want, then Deploy."
                : "Nothing added: " + (lastError ?? "unknown error");
            this.NotifyOfPropertyChange(nameof(TextModsStatusText));
        }

        public void DeployTextMods()
        {
            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                return;
            }

            var exePath = SettingsViewModel.CurrentGameExePath(this.GamePatchGame);
            string error;
            var target = TextMods.Deploy(this.GamePatchGame, exePath, this._TextModEntries, out error);
            this._TextModsStatusText = target != null
                ? "Deployed to " + target + ". In game: console → exec " + TextMods.DeployedFileName + " (re-run it each session — text mods don't persist)."
                : "Deploy failed: " + error;
            this.NotifyOfPropertyChange(nameof(TextModsStatusText));
            this.NotifyOfPropertyChange(nameof(TextModsDeployedText));
        }

        public void RemoveDeployedTextMods()
        {
            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                return;
            }

            var exePath = SettingsViewModel.CurrentGameExePath(this.GamePatchGame);
            string removeError;
            var removed = TextMods.RemoveDeployed(exePath, out removeError);
            this._TextModsStatusText = removed == true
                ? "Removed the deployed " + TextMods.DeployedFileName + ". Mods already exec'd this session stay until the game restarts."
                : "Nothing deployed to remove.";
            this.NotifyOfPropertyChange(nameof(TextModsStatusText));
            this.NotifyOfPropertyChange(nameof(TextModsDeployedText));
        }

        public void OpenTextModsFolder()
        {
            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                return;
            }

            this.OpenFolder(TextMods.LibraryFolder(this.GamePatchGame), true);
        }

        // ---- BL1 Text Mods (2026-12-05) ----
        // Console exec files of set commands. Enabled mods
        // merge in list order into Binaries\patch.txt (later
        // lines win); in game: console -> exec patch.txt, or
        // the optional key binding below. Bl1TextMods does
        // the work; the edition follows the Game Patches
        // selector, the library is shared by both editions.

        private readonly ObservableCollection<Bl1TextModEntry> _Bl1TextModEntries =
            new ObservableCollection<Bl1TextModEntry>();
        private Bl1TextModEntry _SelectedBl1TextMod;
        private string _Bl1TextModsStatusText = "";
        private int _Bl1ExecKeyIndex = 9; // F9 in ConsoleKeyNames

        public ObservableCollection<Bl1TextModEntry> Bl1TextModEntries
        {
            get { return this._Bl1TextModEntries; }
        }

        public Bl1TextModEntry SelectedBl1TextMod
        {
            get { return this._SelectedBl1TextMod; }

            set
            {
                if (this._SelectedBl1TextMod == value)
                {
                    return;
                }

                this._SelectedBl1TextMod = value;
                this.NotifyOfPropertyChange(nameof(SelectedBl1TextMod));
                this.NotifyOfPropertyChange(nameof(HasSelectedBl1TextMod));
            }
        }

        public bool HasSelectedBl1TextMod
        {
            get { return this._SelectedBl1TextMod != null; }
        }

        public string Bl1TextModsStatusText
        {
            get { return this._Bl1TextModsStatusText; }
        }

        public string Bl1TextModsDeployedText
        {
            get
            {
                var exePath = GamePatcher.FindBl1Exe(this.Bl1Edition);
                if (exePath == null)
                {
                    return GamePatcher.Bl1EditionName(this.Bl1Edition) + " was not found on this PC — install it (Steam) first.";
                }

                var deployed = Bl1TextMods.DeployedPath(exePath);
                if (Bl1TextMods.IsOursDeployed(exePath) == true)
                {
                    var backup = Bl1TextMods.HasDeployBackup(exePath) == true
                        ? " The patch.txt that was there before is backed up and comes back on Remove."
                        : "";
                    return "Deployed: " + deployed + " — in game, open the console and run: exec patch.txt (each session)." + backup;
                }

                if (Bl1TextMods.HasForeignPatch(exePath) == true)
                {
                    return "A patch.txt already sits at " + deployed + " (not written by this editor). Deploy backs it up first; Remove puts it back.";
                }

                return "Not deployed yet. Deploy writes " + deployed + "; in game, run: exec patch.txt";
            }
        }

        public string Bl1TextModsConsoleText
        {
            get
            {
                var state = GamePatcher.GetBl1State(this.Bl1Edition);
                var consoleKey = state.ConsoleKey;
                if (state.ConsoleIniFound == false)
                {
                    return "Console: Borderlands 1 config not found yet — launch the game once, then set the console key in the Game Patches card above. Text mods need the console.";
                }

                var text = consoleKey == null
                    ? "Console: no key set yet — set one in the Game Patches card above. Text mods need the console."
                    : "Console key: " + consoleKey + ". At the main menu or in game, open the console and run: exec patch.txt";
                if (this.Bl1Edition == GamePatcher.Bl1Edition.Original)
                {
                    text += " On the original 2009 game, typed console commands can come out as chat unless the game's console is fully unlocked (an Engine.u patch modders use) — if exec patch.txt seems to do nothing there, that is why. The Enhanced edition takes console commands normally.";
                }

                return text;
            }
        }

        public List<string> Bl1ExecKeyOptions
        {
            get { return new List<string>(GamePatcher.ConsoleKeyNames); }
        }

        public int Bl1ExecKeyIndex
        {
            get { return this._Bl1ExecKeyIndex; }

            set
            {
                if (value < 0 || value >= GamePatcher.ConsoleKeyNames.Length ||
                    this._Bl1ExecKeyIndex == value)
                {
                    return;
                }

                this._Bl1ExecKeyIndex = value;
                this.NotifyOfPropertyChange(nameof(Bl1ExecKeyIndex));
            }
        }

        private string Bl1ExecKeySelected
        {
            get
            {
                return this._Bl1ExecKeyIndex >= 0 &&
                    this._Bl1ExecKeyIndex < GamePatcher.ConsoleKeyNames.Length
                    ? GamePatcher.ConsoleKeyNames[this._Bl1ExecKeyIndex]
                    : "F9";
            }
        }

        public string Bl1ExecBindingText
        {
            get
            {
                var bound = GamePatcher.GetBl1ExecBindingKey(this.Bl1Edition);
                return bound == null
                    ? "No exec key bound. Optional: bind a key so one press runs exec patch.txt in game (writes one Bindings line to WillowInput.ini, backed up first)."
                    : "Exec key bound: " + bound + " runs exec patch.txt in game.";
            }
        }

        public bool HasBl1ExecBinding
        {
            get { return GamePatcher.GetBl1ExecBindingKey(this.Bl1Edition) != null; }
        }

        public void RefreshBl1TextMods()
        {
            this._Bl1TextModsCache = null;
            this.LoadBl1TextModsAsync();
        }

        private void EnsureBl1TextModsLoaded()
        {
            if (this._Bl1TextModsCache != null)
            {
                this.ApplyBl1TextMods(this._Bl1TextModsCache);
            }
            else
            {
                this.LoadBl1TextModsAsync();
            }
        }

        private void LoadBl1TextModsAsync()
        {
            if (this._Bl1TextModsScanning == true)
            {
                this.SetBl1TextModsLoading(true);
                return;
            }

            this._Bl1TextModsScanning = true;
            this.SetBl1TextModsLoading(true);
            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                List<Bl1TextModEntry> entries;
                try
                {
                    entries = Bl1TextMods.LoadLibrary();
                }
                catch (Exception ex)
                {
                    ErrorLog.Log("BL1 Text Mods background scan failed", ex);
                    entries = new List<Bl1TextModEntry>();
                }

                RunOnUiThread(() =>
                {
                    this._Bl1TextModsScanning = false;
                    this._Bl1TextModsCache = entries;
                    this.SetBl1TextModsLoading(false);
                    if (this.GamePatchGame == GameKind.Borderlands1)
                    {
                        this.ApplyBl1TextMods(entries);
                    }
                });
            });
        }

        private void ApplyBl1TextMods(List<Bl1TextModEntry> entries)
        {
            foreach (var old in this._Bl1TextModEntries)
            {
                old.PropertyChanged -= this.OnBl1TextModEntryChanged;
            }

            this._Bl1TextModEntries.Clear();
            foreach (var entry in entries)
            {
                entry.PropertyChanged += this.OnBl1TextModEntryChanged;
                this._Bl1TextModEntries.Add(entry);
            }

            if (this._SelectedBl1TextMod != null &&
                this._Bl1TextModEntries.Contains(this._SelectedBl1TextMod) == false)
            {
                this._SelectedBl1TextMod = null;
            }

            this.NotifyOfPropertyChange(nameof(Bl1TextModsStatusText));
            this.NotifyOfPropertyChange(nameof(Bl1TextModsDeployedText));
            this.NotifyOfPropertyChange(nameof(Bl1TextModsConsoleText));
            this.NotifyOfPropertyChange(nameof(Bl1ExecBindingText));
            this.NotifyOfPropertyChange(nameof(HasBl1ExecBinding));
            this.NotifyOfPropertyChange(nameof(SelectedBl1TextMod));
            this.NotifyOfPropertyChange(nameof(HasSelectedBl1TextMod));
        }

        private void OnBl1TextModEntryChanged(
            object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "Enabled")
            {
                Bl1TextMods.SaveState(this._Bl1TextModEntries);
                this._Bl1TextModsStatusText = "";
                this.NotifyOfPropertyChange(nameof(Bl1TextModsStatusText));
            }
        }

        public void Bl1TextModToggled()
        {
            Bl1TextMods.SaveState(this._Bl1TextModEntries);
            this._Bl1TextModsStatusText = "";
            this.NotifyOfPropertyChange(nameof(Bl1TextModsStatusText));
        }

        public void MoveBl1TextModUp(Bl1TextModEntry entry)
        {
            var index = this._Bl1TextModEntries.IndexOf(entry);
            if (index > 0)
            {
                this._Bl1TextModEntries.Move(index, index - 1);
                Bl1TextMods.SaveState(this._Bl1TextModEntries);
            }
        }

        public void MoveBl1TextModDown(Bl1TextModEntry entry)
        {
            var index = this._Bl1TextModEntries.IndexOf(entry);
            if (index >= 0 && index < this._Bl1TextModEntries.Count - 1)
            {
                this._Bl1TextModEntries.Move(index, index + 1);
                Bl1TextMods.SaveState(this._Bl1TextModEntries);
            }
        }

        public void EditBl1TextMod(Bl1TextModEntry entry)
        {
            if (entry == null)
            {
                return;
            }

            var window = new TextModEditorWindow(entry);
            if (window.ShowDialog() == true && window.UpdatedBl1Entry != null)
            {
                var updated = window.UpdatedBl1Entry;
                var index = this._Bl1TextModEntries.IndexOf(entry);
                if (index >= 0)
                {
                    entry.PropertyChanged -= this.OnBl1TextModEntryChanged;
                    updated.PropertyChanged += this.OnBl1TextModEntryChanged;
                    this._Bl1TextModEntries[index] = updated;
                    Bl1TextMods.SaveState(this._Bl1TextModEntries);
                    this.SelectedBl1TextMod = updated;
                    this._Bl1TextModsStatusText = "Saved " + updated.FileName + " — now " + updated.CountsText + ". Deploy again to apply it in game.";
                    this.NotifyOfPropertyChange(nameof(Bl1TextModsStatusText));
                }
            }
        }

        public void AddBl1TextMod()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Add a Borderlands 1 text mod",
                Filter = "Text mods (*.txt)|*.txt|All files (*.*)|*.*",
                Multiselect = true,
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            var added = 0;
            string lastError = null;
            foreach (var file in dialog.FileNames)
            {
                string error;
                if (Bl1TextMods.AddModFile(file, out error) != null)
                {
                    added++;
                }
                else
                {
                    lastError = error;
                }
            }

            this.RefreshBl1TextMods();
            this._Bl1TextModsStatusText = added > 0
                ? "Added " + added + " mod(s) to the library. Tick the ones you want, order them (later wins), then Deploy."
                : "Nothing added: " + (lastError ?? "unknown error");
            this.NotifyOfPropertyChange(nameof(Bl1TextModsStatusText));
        }

        public void DeployBl1TextMods()
        {
            var exePath = GamePatcher.FindBl1Exe(this.Bl1Edition);
            string error;
            var target = Bl1TextMods.Deploy(exePath, this._Bl1TextModEntries, out error);
            this._Bl1TextModsStatusText = target != null
                ? "Deployed to " + target + ". In game: console → exec patch.txt (re-run it each session — text mods don't persist)."
                : "Deploy failed: " + error;
            this.NotifyOfPropertyChange(nameof(Bl1TextModsStatusText));
            this.NotifyOfPropertyChange(nameof(Bl1TextModsDeployedText));
        }

        public void RemoveBl1DeployedTextMods()
        {
            var exePath = GamePatcher.FindBl1Exe(this.Bl1Edition);
            string error;
            var removed = Bl1TextMods.RemoveDeployed(exePath, out error);
            this._Bl1TextModsStatusText = removed == true
                ? "Removed the deployed patch.txt. Mods already exec'd this session stay until the game restarts."
                : "Nothing removed: " + error;
            this.NotifyOfPropertyChange(nameof(Bl1TextModsStatusText));
            this.NotifyOfPropertyChange(nameof(Bl1TextModsDeployedText));
        }

        public void OpenBl1TextModsFolder()
        {
            this.OpenFolder(Bl1TextMods.LibraryFolder(), true);
        }

        public void SetBl1ExecBinding()
        {
            var result = GamePatcher.SetBl1ExecBinding(this.Bl1Edition, this.Bl1ExecKeySelected);
            this._Bl1TextModsStatusText = result.Message;
            this.NotifyOfPropertyChange(nameof(Bl1TextModsStatusText));
            this.NotifyOfPropertyChange(nameof(Bl1ExecBindingText));
            this.NotifyOfPropertyChange(nameof(HasBl1ExecBinding));
        }

        public void RemoveBl1ExecBinding()
        {
            var result = GamePatcher.RemoveBl1ExecBinding(this.Bl1Edition);
            this._Bl1TextModsStatusText = result.Message;
            this.NotifyOfPropertyChange(nameof(Bl1TextModsStatusText));
            this.NotifyOfPropertyChange(nameof(Bl1ExecBindingText));
            this.NotifyOfPropertyChange(nameof(HasBl1ExecBinding));
        }

        // ---- SDK Mods (2026-12-05) ----
        // bl-sdk settings editing: enumerate sdk_mods next to
        // the game exe, parse options from the mod's Python,
        // merge edits into <sdk_mods>/settings/<mod>.json
        // preserving unknown keys, raw-JSON fallback. Ground
        // truth: ~/workspace/borderlands-editor/
        // sdk-mods-research.md (bl-sdk source, verified).

        private string _SdkGameRoot;
        private bool _SdkLoaded;
        private string _SdkStatusText = "";
        private string _SdkSearchText = "";
        private SdkModInfo _SelectedSdkMod;
        private bool _SdkRawEditOpen;
        private string _SdkRawText = "";
        private readonly ObservableCollection<SdkModInfo> _SdkMods =
            new ObservableCollection<SdkModInfo>();

        // Browse Mods (1.4.3 fix10): the bl-sdk mod database,
        // fetched and cached by SdkCatalog; installs run through
        // SdkCatalogInstall.
        private readonly ObservableCollection<SdkBrowseRow> _SdkBrowseRows =
            new ObservableCollection<SdkBrowseRow>();
        private string _SdkBrowseSearchText = "";
        private SdkBrowseRow _SelectedSdkBrowseRow;
        private string _SdkBrowseStatusText = "";
        private bool _SdkBrowseLoading;
        private bool _SdkBrowseBusy;
        private bool _SdkCatalogStarted;
        private readonly ObservableCollection<SdkOptionRow> _SdkOptionRows =
            new ObservableCollection<SdkOptionRow>();
        private readonly List<SdkOptionRow> _AllSdkOptionRows = new List<SdkOptionRow>();

        // The mod list + settings editor serve all three
        // games (BL1's SDK uses the same mods_base settings
        // format); BL1 adds its install/manage block above.
        public Visibility SdkNormalVisibility
        {
            get
            {
                return this.IsOakModsGame
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        public Visibility SdkBl1Visibility
        {
            get
            {
                return this.GamePatchGame == GameKind.Borderlands1
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public string SdkGameRootText
        {
            get
            {
                if (this._SdkGameRoot != null)
                {
                    return this._SdkGameRoot;
                }

                if (this.GamePatchGame == GameKind.Borderlands1)
                {
                    return Bl1SdkMods.GameRoot(this.Bl1Edition) ??
                        "Not found yet — " + GamePatcher.Bl1EditionName(this.Bl1Edition) + " was not found on this PC (Steam), or browse for the game folder.";
                }

                var exePath = SettingsViewModel.CurrentGameExePath(this.GamePatchGame);
                var root = SdkMods.GameRootFromExe(exePath);
                return root ?? "Not found yet — pick your game exe in the Game Patches card above, or browse for the game folder.";
            }
        }

        public string Bl1SdkStateText
        {
            get
            {
                string detail;
                Bl1SdkMods.Detect(this.Bl1Edition, out detail);
                return detail;
            }
        }

        public string Bl1HugeBackpackFixStatusText
        {
            get
            {
                string detail;
                Bl1SdkMods.GetHugeBackpackFixState(this.Bl1Edition, out detail);
                return detail;
            }
        }

        public string Bl1MoveInFfylStatusText
        {
            get
            {
                string detail;
                Bl1SdkMods.GetMoveInFfylState(this.Bl1Edition, out detail);
                return detail;
            }
        }

        public bool CanGetBl1HugeBackpackFix
        {
            get
            {
                return this.Bl1Edition == GamePatcher.Bl1Edition.Enhanced;
            }
        }

        public string SdkStatusText
        {
            get { return this._SdkStatusText; }
        }

        public string SdkGameRunningText
        {
            get
            {
                var exePath = this.GamePatchGame == GameKind.Borderlands1
                    ? GamePatcher.FindBl1Exe(this.Bl1Edition)
                    : SettingsViewModel.CurrentGameExePath(this.GamePatchGame);
                return SdkMods.IsGameRunning(exePath) == true
                    ? "The game is running right now — it rewrites mod settings while it runs, so saves here can be overwritten. Close the game first for changes to stick."
                    : "";
            }
        }

        public string SdkSearchText
        {
            get { return this._SdkSearchText; }

            set
            {
                if (this._SdkSearchText == value)
                {
                    return;
                }

                this._SdkSearchText = value ?? "";
                this.NotifyOfPropertyChange(nameof(SdkSearchText));
                this.ApplySdkSearchFilter();
            }
        }

        public ObservableCollection<SdkModInfo> SdkModsList
        {
            get
            {
                if (this._SdkLoaded == false)
                {
                    this.EnsureSdkModsLoaded();
                }

                return this._SdkMods;
            }
        }

        public ObservableCollection<SdkOptionRow> SdkOptionRows
        {
            get { return this._SdkOptionRows; }
        }

        public SdkModInfo SelectedSdkMod
        {
            get { return this._SelectedSdkMod; }

            set
            {
                if (this._SelectedSdkMod == value)
                {
                    return;
                }

                this._SelectedSdkMod = value;
                this._SdkRawEditOpen = false;
                this.NotifyOfPropertyChange(nameof(SelectedSdkMod));
                this.NotifyOfPropertyChange(nameof(SdkRawEditOpen));
                this.RebuildSdkOptionRows();
                this.NotifySdkEmptySettings();
                this.NotifyOfPropertyChange(nameof(HasSelectedSdkMod));
                this.NotifyOfPropertyChange(nameof(SdkSelectedHeaderText));
                this.NotifyOfPropertyChange(nameof(SdkSelectedNoteText));
                this.NotifyOfPropertyChange(nameof(SdkCanSave));
                this.NotifyOfPropertyChange(nameof(SdkEnabledVisible));
                this.NotifyOfPropertyChange(nameof(SdkEnabledChecked));
            }
        }

        public bool HasSelectedSdkMod
        {
            get { return this._SelectedSdkMod != null; }
        }

        // 1.4.1: selecting a mod never shows a blank body.
        // When no settings controls could be built, the raw
        // editor opens by itself if a settings file exists;
        // otherwise this plain-words line explains why there
        // is nothing to edit.
        public Visibility SdkEmptySettingsVisibility
        {
            get
            {
                return this._SelectedSdkMod != null &&
                       this._AllSdkOptionRows.Count == 0 &&
                       this._SdkRawEditOpen == false
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public string SdkEmptySettingsText
        {
            get
            {
                if (this._SelectedSdkMod == null)
                {
                    return "";
                }

                if (this._SelectedSdkMod.SettingsPathKnown == false)
                {
                    return "This mod's settings path isn't known from its code, so there's nothing to edit here — change its settings in game.";
                }

                return "This mod has no editable settings yet — it hasn't written a settings file. Run it in game once so it creates one, or use Edit Raw Settings to write one by hand.";
            }
        }

        private void NotifySdkEmptySettings()
        {
            this.NotifyOfPropertyChange(nameof(SdkEmptySettingsVisibility));
            this.NotifyOfPropertyChange(nameof(SdkEmptySettingsText));
        }

        public string SdkSelectedHeaderText
        {
            get
            {
                if (this._SelectedSdkMod == null)
                {
                    return "";
                }

                var text = this._SelectedSdkMod.DisplayName;
                if (string.IsNullOrEmpty(this._SelectedSdkMod.Version) == false)
                {
                    text += "  v" + this._SelectedSdkMod.Version;
                }

                if (string.IsNullOrEmpty(this._SelectedSdkMod.Author) == false)
                {
                    text += "  by " + this._SelectedSdkMod.Author;
                }

                if (this._SelectedSdkMod.IsLegacy == true)
                {
                    text += "  (legacy ModMenu mod)";
                }

                if (this._SelectedSdkMod.IsSdkmod == true)
                {
                    text += "  (.sdkmod)";
                }

                return text;
            }
        }

        public string SdkSelectedNoteText
        {
            get
            {
                if (this._SelectedSdkMod == null)
                {
                    return "";
                }

                var parts = new List<string>();
                if (string.IsNullOrEmpty(this._SelectedSdkMod.ParseNote) == false)
                {
                    parts.Add(this._SelectedSdkMod.ParseNote);
                }

                if (this._SelectedSdkMod.SettingsPathKnown == false)
                {
                    parts.Add("Settings path is not known from the mod's code, so the editor won't write one — change this mod's settings in game.");
                }
                else
                {
                    parts.Add("Settings file: " + this._SelectedSdkMod.SettingsPath);
                }

                string loadNote;
                SdkMods.LoadSettings(this._SelectedSdkMod, out loadNote);
                if (loadNote != null)
                {
                    parts.Add(loadNote);
                }

                return string.Join(" ", parts.ToArray());
            }
        }

        public Visibility SdkEnabledVisible
        {
            get
            {
                return this._SelectedSdkMod != null &&
                       this._SelectedSdkMod.AutoEnable.HasValue == true &&
                       this._SelectedSdkMod.AutoEnable.Value == true
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public bool? SdkEnabledChecked
        {
            get
            {
                if (this._SelectedSdkMod == null)
                {
                    return null;
                }

                string note;
                var settings = SdkMods.LoadSettings(this._SelectedSdkMod, out note);
                var enabled = SdkMods.GetEnabled(settings);
                return enabled.HasValue == true ? enabled.Value : true;
            }

            set
            {
                if (this._SelectedSdkMod == null || value.HasValue == false)
                {
                    return;
                }

                this._SdkEnabledPending = value.Value;
                this.NotifyOfPropertyChange(nameof(SdkEnabledChecked));
                this.NotifyOfPropertyChange(nameof(SdkCanSave));
            }
        }

        private bool? _SdkEnabledPending;

        public bool SdkCanSave
        {
            get
            {
                if (this._SelectedSdkMod == null || this._SelectedSdkMod.SettingsPathKnown == false)
                {
                    return false;
                }

                if (this._SdkEnabledPending.HasValue == true)
                {
                    return true;
                }

                foreach (var row in this._AllSdkOptionRows)
                {
                    if (row.IsDirty == true)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public bool SdkRawEditOpen
        {
            get { return this._SdkRawEditOpen; }
        }

        public string SdkRawText
        {
            get { return this._SdkRawText; }

            set
            {
                if (this._SdkRawText == value)
                {
                    return;
                }

                this._SdkRawText = value ?? "";
                this.NotifyOfPropertyChange(nameof(SdkRawText));
            }
        }

        // Refresh button / after install or removal: drop
        // this root's cache and rescan in the background.
        public void RefreshSdkMods()
        {
            this._SdkLoaded = true;
            var root = this.ResolveSdkRoot(this.GamePatchGame);
            if (root != null)
            {
                this._SdkModsCache.Remove(root);
            }

            this.EnsureSdkModsLoaded();
        }

        // ------------------------------------------------------------
        // Browse Mods (bl-sdk mod database)
        // ------------------------------------------------------------

        public ObservableCollection<SdkBrowseRow> SdkBrowseRows
        {
            get
            {
                this.EnsureSdkCatalogStarted();
                return this._SdkBrowseRows;
            }
        }

        public string SdkBrowseSearchText
        {
            get { return this._SdkBrowseSearchText; }

            set
            {
                if (this._SdkBrowseSearchText == value)
                {
                    return;
                }

                this._SdkBrowseSearchText = value ?? "";
                this.NotifyOfPropertyChange(nameof(SdkBrowseSearchText));
                this.ApplySdkBrowse();
            }
        }

        public SdkBrowseRow SelectedSdkBrowseRow
        {
            get { return this._SelectedSdkBrowseRow; }

            set
            {
                if (this._SelectedSdkBrowseRow == value)
                {
                    return;
                }

                this._SelectedSdkBrowseRow = value;
                this.NotifyOfPropertyChange(nameof(SelectedSdkBrowseRow));
                this.NotifyOfPropertyChange(nameof(SdkBrowseDetailText));
                this.NotifyOfPropertyChange(nameof(SdkBrowseInstallText));
                this.NotifyOfPropertyChange(nameof(CanInstallSdkBrowseMod));
                this.NotifyOfPropertyChange(nameof(CanUninstallSdkBrowseMod));
                this.NotifyOfPropertyChange(nameof(CanOpenSdkBrowsePage));
                this.NotifyOfPropertyChange(nameof(SdkBrowseInstallVisibility));
                this.NotifyOfPropertyChange(nameof(SdkBrowseUninstallVisibility));
                this.NotifyOfPropertyChange(nameof(SdkBrowsePageVisibility));
            }
        }

        public string SdkBrowseStatusText
        {
            get { return this._SdkBrowseStatusText; }
        }

        public Visibility SdkBrowseLoadingVisibility
        {
            get { return this._SdkBrowseLoading == true ? Visibility.Visible : Visibility.Collapsed; }
        }

        public string SdkBrowseDetailText
        {
            get
            {
                var row = this._SelectedSdkBrowseRow;
                if (row == null)
                {
                    return "Pick a mod in the list to see what it does.";
                }

                return row.DetailText;
            }
        }

        public string SdkBrowseInstallText
        {
            get
            {
                var row = this._SelectedSdkBrowseRow;
                return row != null && row.UpdateAvailable == true ? "Update" : "Install";
            }
        }

        public Visibility SdkBrowseInstallVisibility
        {
            get
            {
                var row = this._SelectedSdkBrowseRow;
                return row != null && row.IsManual == false
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Visibility SdkBrowseUninstallVisibility
        {
            get
            {
                var row = this._SelectedSdkBrowseRow;
                return row != null && row.IsInstalled == true
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public Visibility SdkBrowsePageVisibility
        {
            get
            {
                var row = this._SelectedSdkBrowseRow;
                return row != null && row.IsManual == true
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        public bool CanInstallSdkBrowseMod
        {
            get
            {
                var row = this._SelectedSdkBrowseRow;
                return this._SdkBrowseBusy == false && row != null && row.IsManual == false &&
                    (row.IsInstalled == false || row.UpdateAvailable == true);
            }
        }

        public bool CanUninstallSdkBrowseMod
        {
            get
            {
                var row = this._SelectedSdkBrowseRow;
                return this._SdkBrowseBusy == false && row != null && row.IsInstalled == true;
            }
        }

        public bool CanOpenSdkBrowsePage
        {
            get
            {
                var row = this._SelectedSdkBrowseRow;
                return row != null && row.IsManual == true;
            }
        }

        public bool CanRefreshSdkCatalog
        {
            get { return this._SdkBrowseBusy == false && this._SdkBrowseLoading == false; }
        }

        // BL2/TPS SDK manager block (BL1 has its own above).
        public Visibility SdkWillow2Visibility
        {
            get
            {
                return this.GamePatchGame == GameKind.Borderlands1 ||
                       this.IsOakModsGame
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        public string SdkWillow2StateText
        {
            get
            {
                var root = this.ResolveSdkRoot(this.GamePatchGame);
                string detail;
                SdkCatalogInstall.DetectWillow2(root, out detail);
                return "SDK: " + detail;
            }
        }

        public bool CanInstallWillow2Sdk
        {
            get
            {
                if (this._SdkBrowseBusy == true || this.GamePatchGame == GameKind.Borderlands1)
                {
                    return false;
                }

                var root = this.ResolveSdkRoot(this.GamePatchGame);
                string detail;
                return SdkCatalogInstall.DetectWillow2(root, out detail) != SdkManagerState.Installed;
            }
        }

        private string SdkBrowseGameCode()
        {
            switch (this.GamePatchGame)
            {
                case GameKind.Borderlands1:
                    return this.Bl1Edition == GamePatcher.Bl1Edition.Enhanced ? "BL1E" : "BL1";
                case GameKind.Borderlands2:
                    return "BL2";
                default:
                    return "TPS";
            }
        }

        private bool SdkInstalledForCurrentGame()
        {
            if (this.GamePatchGame == GameKind.Borderlands1)
            {
                string detail;
                return Bl1SdkMods.Detect(this.Bl1Edition, out detail) == Bl1SdkState.Installed;
            }

            var root = this.ResolveSdkRoot(this.GamePatchGame);
            string willow2Detail;
            return SdkCatalogInstall.DetectWillow2(root, out willow2Detail) == SdkManagerState.Installed;
        }

        private void EnsureSdkCatalogStarted()
        {
            if (this._SdkCatalogStarted == true)
            {
                return;
            }

            this._SdkCatalogStarted = true;
            if (SdkCatalog.LoadCache() == true)
            {
                this.ApplySdkBrowse();
                var fetched = SdkCatalog.FetchedUtc;
                this.SetSdkBrowseStatus(
                    "Showing the saved mod list from " +
                    fetched.ToLocalTime().ToString("MMM d, h:mm tt") +
                    " — Refresh Catalog gets the newest.");
            }
            else
            {
                this.RefreshSdkCatalog();
            }
        }

        public void RefreshSdkCatalog()
        {
            if (this._SdkBrowseLoading == true)
            {
                return;
            }

            this._SdkBrowseLoading = true;
            this.NotifyOfPropertyChange(nameof(SdkBrowseLoadingVisibility));
            this.NotifyOfPropertyChange(nameof(CanRefreshSdkCatalog));
            this.SetSdkBrowseStatus("Fetching the mod list from the bl-sdk database…");
            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                string error;
                string note;
                var entries = SdkCatalog.FetchCatalog(out error, out note);
                RunOnUiThread(() =>
                {
                    this._SdkBrowseLoading = false;
                    this.NotifyOfPropertyChange(nameof(SdkBrowseLoadingVisibility));
                    this.NotifyOfPropertyChange(nameof(CanRefreshSdkCatalog));
                    if (entries == null)
                    {
                        var haveCache = SdkCatalog.CachedEntries != null;
                        this.SetSdkBrowseStatus(
                            "Couldn't refresh the mod list (" + (error ?? "no connection") + "). " +
                            (haveCache == true
                                ? "Showing the saved list — nothing was changed."
                                : "Check your connection and Refresh again — nothing was changed."));
                        return;
                    }

                    this.ApplySdkBrowse();
                    this.SetSdkBrowseStatus(
                        "Mod list updated: " + entries.Count + " mods in the database." +
                        (note != null ? " " + note : ""));
                });
            });
        }

        private void SetSdkBrowseStatus(string text)
        {
            this._SdkBrowseStatusText = text ?? "";
            this.NotifyOfPropertyChange(nameof(SdkBrowseStatusText));
        }

        private void ApplySdkBrowse()
        {
            // Rebuilding the rows must not eat the user's
            // selection (Terry's video: Browse Mods clicks
            // never stuck — a catalog refresh rebuilt the
            // list and the picked row vanished). Remember
            // the picked mod and re-select its new row.
            var selectedKey = this._SelectedSdkBrowseRow == null
                ? null
                : this._SelectedSdkBrowseRow.Entry.Db + "/" +
                  this._SelectedSdkBrowseRow.Entry.EntryFile;
            var catalog = SdkCatalog.CachedEntries;
            this._SdkBrowseRows.Clear();
            if (catalog == null)
            {
                return;
            }

            var gameCode = this.SdkBrowseGameCode();
            var search = (this._SdkBrowseSearchText ?? "").Trim();
            var installed = new List<SdkModInfo>(this._SdkMods);
            var states = SdkCatalogInstall.MatchInstalled(catalog, installed);
            foreach (var entry in catalog)
            {
                if (entry.SupportsGame(gameCode) == false)
                {
                    continue;
                }

                if (search.Length > 0 &&
                    entry.DisplayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    entry.Author.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    entry.Description.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    entry.ModuleName.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                SdkCatalogInstall.SdkInstallState state;
                states.TryGetValue(entry.Db + "/" + entry.EntryFile, out state);
                this._SdkBrowseRows.Add(new SdkBrowseRow(entry, state));
            }

            this.NotifyOfPropertyChange(nameof(SdkBrowseRows));
            if (selectedKey != null)
            {
                foreach (var row in this._SdkBrowseRows)
                {
                    if (row.Entry.Db + "/" + row.Entry.EntryFile == selectedKey)
                    {
                        this.SelectedSdkBrowseRow = row;
                        break;
                    }
                }
            }
        }

        public void InstallSdkBrowseMod()
        {
            var row = this._SelectedSdkBrowseRow;
            if (row == null || this._SdkBrowseBusy == true)
            {
                return;
            }

            var game = this.GamePatchGame;
            var root = this.ResolveSdkRoot(game);
            if (root == null)
            {
                this.SetSdkBrowseStatus(
                    "Install failed: the game folder was not found — set the exe in the Game Patches card above, or browse for the folder here. Nothing was installed.");
                return;
            }

            var exePath = game == GameKind.Borderlands1
                ? GamePatcher.FindBl1Exe(this.Bl1Edition)
                : SettingsViewModel.CurrentGameExePath(game);
            if (SdkMods.IsGameRunning(exePath) == true)
            {
                this.SetSdkBrowseStatus(
                    "Install failed: the game is running. Quit the game first, then install — nothing was changed.");
                return;
            }

            var catalog = SdkCatalog.CachedEntries;
            var plan = SdkCatalog.PlanInstall(
                catalog, row.Entry,
                SdkCatalogInstall.InstalledNameSet(new List<SdkModInfo>(this._SdkMods)),
                this.SdkInstalledForCurrentGame());
            if (plan.Blocker != null)
            {
                this.SetSdkBrowseStatus("Install failed: " + plan.Blocker + " Nothing was installed.");
                return;
            }

            this._SdkBrowseBusy = true;
            this.NotifySdkBrowseBusy();
            this.SetSdkBrowseStatus("Installing " + row.Entry.DisplayName + "…");
            var edition = this.Bl1Edition;
            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                // Terry's install flow (Dec 6, 2026): every
                // download happens BEFORE the game folder is
                // touched — base SDK first in the install
                // order, dependencies auto-installed
                // transitively, and a dependency that can't
                // be fetched stops the whole install with
                // the game folder untouched, naming the
                // dependency that failed.
                var lines = new List<string>();
                var failed = false;

                byte[] managerBytes = null;
                if (plan.NeedsManager == true)
                {
                    string managerError;
                    managerBytes = game == GameKind.Borderlands1
                        ? Bl1SdkMods.DownloadSdkZip(edition, out managerError)
                        : SdkCatalog.DownloadBytes(
                            SdkCatalogInstall.Willow2SdkUrl,
                            SdkCatalog.MaxDownloadBytes, out managerError);
                    if (managerBytes == null)
                    {
                        failed = true;
                        lines.Add("Install stopped before changing anything: the SDK download failed (" +
                            managerError + "). Check your connection and try again.");
                    }
                }

                var stepBytes = new List<byte[]>();
                if (failed == false)
                {
                    foreach (var step in plan.Steps)
                    {
                        string downloadError;
                        var bytes = SdkCatalog.DownloadBytes(
                            step.DownloadUrl, SdkCatalog.MaxDownloadBytes, out downloadError);
                        if (bytes == null)
                        {
                            failed = true;
                            lines.Add("Install stopped before changing anything: " +
                                step.DisplayName + " couldn't be downloaded (" + downloadError +
                                "). Check your connection and try again, or install it by hand from " +
                                step.DownloadUrl + ".");
                            break;
                        }

                        stepBytes.Add(bytes);
                    }
                }

                if (failed == false && plan.NeedsManager == true)
                {
                    string managerError;
                    string managerLine;
                    if (game == GameKind.Borderlands1)
                    {
                        var backup = Bl1SdkMods.InstallSdkZipBytes(
                            edition, root, managerBytes, out managerError);
                        managerLine = backup != null
                            ? "PythonSDK " + Bl1SdkMods.SdkVersionName + " installed first (replaced files backed up in " + backup + ")."
                            : null;
                    }
                    else
                    {
                        managerLine = SdkCatalogInstall.InstallWillow2SdkFromBytes(
                            root, managerBytes, out managerError);
                    }

                    if (managerLine == null)
                    {
                        failed = true;
                        lines.Add("SDK install failed: " + managerError);
                    }
                    else
                    {
                        lines.Add(managerLine);
                    }
                }

                if (failed == false)
                {
                    for (int i = 0; i < plan.Steps.Count; i++)
                    {
                        var step = plan.Steps[i];
                        string installError;
                        var line = SdkCatalogInstall.InstallModFromBytes(root, step, stepBytes[i], out installError);
                        if (line == null)
                        {
                            failed = true;
                            lines.Add(step.DisplayName + " install failed: " + installError);
                            break;
                        }

                        lines.Add(line);
                    }
                }

                foreach (var planNote in plan.Notes)
                {
                    lines.Add("Note: " + planNote);
                }

                RunOnUiThread(() =>
                {
                    this._SdkBrowseBusy = false;
                    this.NotifySdkBrowseBusy();
                    this.SetSdkBrowseStatus(string.Join(" ", lines.ToArray()));
                    this.RefreshSdkMods();
                    this.NotifyOfPropertyChange(nameof(SdkWillow2StateText));
                    this.NotifyOfPropertyChange(nameof(CanInstallWillow2Sdk));
                });
            });
        }

        private string InstallSdkManager(
            GameKind game, GamePatcher.Bl1Edition edition, string root, out string error)
        {
            error = null;
            if (game == GameKind.Borderlands1)
            {
                return Bl1SdkMods.InstallSdk(edition, out error);
            }

            var bytes = SdkCatalog.DownloadBytes(
                SdkCatalogInstall.Willow2SdkUrl, SdkCatalog.MaxDownloadBytes, out error);
            if (bytes == null)
            {
                error = "the SDK download failed (" + error +
                    "). Check your connection and try again, or install it by hand: download willow2-sdk.zip from " +
                    SdkCatalogInstall.Willow2SdkUrl + " and extract it into " + root + ".";
                return null;
            }

            return SdkCatalogInstall.InstallWillow2SdkFromBytes(root, bytes, out error);
        }

        public void InstallWillow2Sdk()
        {
            if (this._SdkBrowseBusy == true || this.GamePatchGame == GameKind.Borderlands1)
            {
                return;
            }

            var game = this.GamePatchGame;
            var root = this.ResolveSdkRoot(game);
            if (root == null)
            {
                this.SetSdkBrowseStatus(
                    "SDK install failed: the game folder was not found — set the exe in the Game Patches card above, or browse for the folder here. Nothing was installed.");
                return;
            }

            var exePath = SettingsViewModel.CurrentGameExePath(game);
            if (SdkMods.IsGameRunning(exePath) == true)
            {
                this.SetSdkBrowseStatus(
                    "SDK install failed: the game is running. Quit the game first, then install — nothing was changed.");
                return;
            }

            this._SdkBrowseBusy = true;
            this.NotifySdkBrowseBusy();
            this.SetSdkBrowseStatus("Installing the SDK…");
            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                string error;
                var line = this.InstallSdkManager(game, this.Bl1Edition, root, out error);
                RunOnUiThread(() =>
                {
                    this._SdkBrowseBusy = false;
                    this.NotifySdkBrowseBusy();
                    this.SetSdkBrowseStatus(line != null
                        ? line + " Now pick mods in Browse Mods below — dependencies install automatically."
                        : "SDK install failed: " + error);
                    if (line != null)
                    {
                        this.EnsureSdkCatalogStarted();
                        var handler = this.ScrollToSdkBrowseRequested;
                        if (handler != null)
                        {
                            handler();
                        }
                    }

                    this.RefreshSdkMods();
                    this.NotifyOfPropertyChange(nameof(SdkWillow2StateText));
                    this.NotifyOfPropertyChange(nameof(CanInstallWillow2Sdk));
                });
            });
        }

        public void UninstallSdkBrowseMod()
        {
            var row = this._SelectedSdkBrowseRow;
            if (row == null || row.InstalledInfo == null || this._SdkBrowseBusy == true)
            {
                return;
            }

            var root = this.ResolveSdkRoot(this.GamePatchGame);
            string error;
            var line = SdkCatalogInstall.UninstallMod(root, row.InstalledInfo, out error);
            this.SetSdkBrowseStatus(line ?? ("Remove failed: " + error));
            this.RefreshSdkMods();
        }

        public void OpenSdkBrowsePage()
        {
            var row = this._SelectedSdkBrowseRow;
            if (row == null)
            {
                return;
            }

            var url = row.Entry.DownloadUrl.Length > 0 ? row.Entry.DownloadUrl : row.Entry.SourceUrl;
            if (url.Length == 0)
            {
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(url);
            }
            catch (Exception ex)
            {
                this.SetSdkBrowseStatus("Couldn't open the download page (" + ex.Message + "). The address is: " + url);
            }
        }

        private void NotifySdkBrowseBusy()
        {
            this.NotifyOfPropertyChange(nameof(CanInstallSdkBrowseMod));
            this.NotifyOfPropertyChange(nameof(CanUninstallSdkBrowseMod));
            this.NotifyOfPropertyChange(nameof(CanRefreshSdkCatalog));
            this.NotifyOfPropertyChange(nameof(CanInstallWillow2Sdk));
        }

        // Borderlands 1: the root follows the edition selector
        // (or a browsed override); enumeration and settings
        // editing are the shared SdkMods engine — BL1's SDK
        // uses the same mods_base settings format.
        private string ResolveSdkRoot(GameKind game)
        {
            if (this._SdkGameRoot != null)
            {
                return this._SdkGameRoot;
            }

            var exePath = game == GameKind.Borderlands1
                ? GamePatcher.FindBl1Exe(this.Bl1Edition)
                : SettingsViewModel.CurrentGameExePath(game);
            return SdkMods.GameRootFromExe(exePath);
        }

        private void EnsureSdkModsLoaded()
        {
            this._SdkLoaded = true;
            if (this.IsOakModsGame)
            {
                return;
            }

            var root = this.ResolveSdkRoot(this.GamePatchGame);
            List<SdkModInfo> cached;
            if (root != null && this._SdkModsCache.TryGetValue(root, out cached) == true)
            {
                this.ApplySdkMods(root, cached);
                return;
            }

            if (root == null ||
                System.IO.Directory.Exists(SdkMods.SdkModsFolder(root)) == false)
            {
                this.ApplySdkMods(root, null);
                return;
            }

            this.LoadSdkModsAsync(root);
        }

        private void LoadSdkModsAsyncForGame(GameKind game)
        {
            var root = this.ResolveSdkRoot(game);
            if (root == null ||
                System.IO.Directory.Exists(SdkMods.SdkModsFolder(root)) == false ||
                this._SdkModsCache.ContainsKey(root) == true)
            {
                return;
            }

            this.LoadSdkModsAsync(root);
        }

        private void LoadSdkModsAsync(string root)
        {
            if (this._SdkScanning.Contains(root) == true)
            {
                if (string.Equals(this.ResolveSdkRoot(this.GamePatchGame), root, StringComparison.OrdinalIgnoreCase) == true)
                {
                    this.SetSdkLoading(true);
                }

                return;
            }

            this._SdkScanning.Add(root);
            if (string.Equals(this.ResolveSdkRoot(this.GamePatchGame), root, StringComparison.OrdinalIgnoreCase) == true)
            {
                this.SetSdkLoading(true);
            }

            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                List<SdkModInfo> mods;
                try
                {
                    mods = SdkMods.EnumerateMods(root);
                }
                catch (Exception ex)
                {
                    ErrorLog.Log("SDK Mods background scan failed: " + root, ex);
                    mods = new List<SdkModInfo>();
                }

                RunOnUiThread(() =>
                {
                    this._SdkScanning.Remove(root);
                    this._SdkModsCache[root] = mods;
                    if (string.Equals(this.ResolveSdkRoot(this.GamePatchGame), root, StringComparison.OrdinalIgnoreCase) == true)
                    {
                        this.SetSdkLoading(false);
                        this.ApplySdkMods(root, mods);
                    }
                });
            });
        }

        // mods == null means "no scan result" (no root, or no
        // sdk_mods folder): the status line explains, the list
        // stays empty.
        private void ApplySdkMods(string root, List<SdkModInfo> mods)
        {
            this._SdkMods.Clear();
            if (root == null)
            {
                this._SdkStatusText = this.GamePatchGame == GameKind.Borderlands1
                    ? "No game folder yet — " + GamePatcher.Bl1EditionName(this.Bl1Edition) + " was not found on this PC (Steam), or browse for the folder here."
                    : "No game folder yet — set the exe in the Game Patches card above, or browse for the folder here.";
            }
            else if (mods == null)
            {
                this._SdkStatusText = this.GamePatchGame == GameKind.Borderlands1
                    ? "No sdk_mods folder in " + root + " yet — use Install SDK above, then Refresh."
                    : "No sdk_mods folder in " + root + " — install the SDK (bl-sdk) in the game first, then Refresh.";
            }
            else
            {
                foreach (var mod in mods)
                {
                    this._SdkMods.Add(mod);
                }

                this._SdkStatusText = this._SdkMods.Count == 0
                    ? "sdk_mods found, but no mods in it yet."
                    : "Found " + this._SdkMods.Count + " mod(s). Pick one to edit its settings.";
            }

            if (this._SelectedSdkMod != null && this._SdkMods.Contains(this._SelectedSdkMod) == false)
            {
                this._SelectedSdkMod = null;
                this._SdkOptionRows.Clear();
                this._AllSdkOptionRows.Clear();
            }

            this.NotifyOfPropertyChange(nameof(SdkGameRootText));
            this.NotifyOfPropertyChange(nameof(SdkStatusText));
            this.NotifyOfPropertyChange(nameof(SdkGameRunningText));
            this.NotifyOfPropertyChange(nameof(Bl1SdkStateText));
            this.NotifyOfPropertyChange(nameof(Bl1HugeBackpackFixStatusText));
            this.NotifyOfPropertyChange(nameof(Bl1MoveInFfylStatusText));
            this.NotifyOfPropertyChange(nameof(CanGetBl1HugeBackpackFix));
            this.NotifyOfPropertyChange(nameof(SelectedSdkMod));
            this.NotifyOfPropertyChange(nameof(HasSelectedSdkMod));
            this.NotifySdkEmptySettings();
            this.NotifyOfPropertyChange(nameof(SdkWillow2Visibility));
            this.NotifyOfPropertyChange(nameof(SdkWillow2StateText));
            this.NotifyOfPropertyChange(nameof(CanInstallWillow2Sdk));
            if (this._SdkCatalogStarted == true)
            {
                this.ApplySdkBrowse();
            }
        }

        public void BrowseSdkGameFolder()
        {

            using (var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Pick the game folder (the one containing sdk_mods)",
                ShowNewFolderButton = false,
            })
            {
                if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                {
                    return;
                }

                this._SdkGameRoot = dialog.SelectedPath;
                this.RefreshSdkMods();
            }
        }

        private void RebuildSdkOptionRows()
        {
            this._AllSdkOptionRows.Clear();
            this._SdkOptionRows.Clear();
            this._SdkEnabledPending = null;
            if (this._SelectedSdkMod == null)
            {
                return;
            }

            string note;
            var settings = SdkMods.LoadSettings(this._SelectedSdkMod, out note);
            foreach (var option in this._SelectedSdkMod.Options)
            {
                AddSdkOptionRows(option, settings, 0);
            }

            foreach (var keybind in this._SelectedSdkMod.Keybinds)
            {
                AddSdkOptionRows(keybind, settings, 0);
            }

            this.ApplySdkSearchFilter();

            // 1.4.1: no controls could be built — if the mod
            // has a settings file, open the raw editor on it
            // instead of leaving a blank body.
            if (this._AllSdkOptionRows.Count == 0 &&
                this._SelectedSdkMod.SettingsPathKnown == true &&
                this._SelectedSdkMod.SettingsPath != null &&
                System.IO.File.Exists(this._SelectedSdkMod.SettingsPath) == true)
            {
                this._SdkRawEditOpen = true;
                try
                {
                    this._SdkRawText = System.IO.File.ReadAllText(this._SelectedSdkMod.SettingsPath);
                }
                catch
                {
                    this._SdkRawText = "";
                }

                this.NotifyOfPropertyChange(nameof(SdkRawText));
                this.NotifyOfPropertyChange(nameof(SdkRawEditOpen));
            }

            this.NotifySdkEmptySettings();
        }

        private void AddSdkOptionRows(SdkOption option, JObject settings, int depth)
        {
            var row = new SdkOptionRow(option, SdkMods.GetOptionValue(settings, option), depth);
            row.PropertyChanged += (s, e) => this.NotifyOfPropertyChange(nameof(SdkCanSave));
            this._AllSdkOptionRows.Add(row);
            foreach (var child in option.Children)
            {
                AddSdkOptionRows(child, settings, depth + 1);
            }
        }

        private void ApplySdkSearchFilter()
        {
            this._SdkOptionRows.Clear();
            var filter = (this._SdkSearchText ?? "").Trim();
            foreach (var row in this._AllSdkOptionRows)
            {
                if (filter.Length == 0 ||
                    row.DisplayName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    row.Identifier.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    this._SdkOptionRows.Add(row);
                }
            }
        }

        public void SaveSdkSettings()
        {
            if (this._SelectedSdkMod == null)
            {
                return;
            }

            if (this.Bl1SdkWriteBlocked() == true)
            {
                return;
            }

            var changes = new List<KeyValuePair<SdkOption, JToken>>();
            foreach (var row in this._AllSdkOptionRows)
            {
                if (row.IsDirty == true)
                {
                    changes.Add(new KeyValuePair<SdkOption, JToken>(row.Option, row.ToJsonValue()));
                }
            }

            string error;
            var ok = SdkMods.SaveSettings(this._SelectedSdkMod, changes, this._SdkEnabledPending, out error);
            this._SdkStatusText = ok == true
                ? "Saved " + this._SelectedSdkMod.DisplayName + " settings (previous file backed up as .tjbak). Changes apply next time the game loads the mod."
                : "Save failed: " + error;
            if (ok == true)
            {
                this.RebuildSdkOptionRows();
            }

            this.NotifyOfPropertyChange(nameof(SdkStatusText));
            this.NotifyOfPropertyChange(nameof(SdkCanSave));
            this.NotifyOfPropertyChange(nameof(SdkSelectedNoteText));
        }

        public void ToggleSdkRawEdit()
        {
            if (this._SelectedSdkMod == null)
            {
                return;
            }

            this._SdkRawEditOpen = this._SdkRawEditOpen == false;
            if (this._SdkRawEditOpen == true)
            {
                var path = this._SelectedSdkMod.SettingsPath;
                this._SdkRawText = path != null && File.Exists(path) == true
                    ? File.ReadAllText(path)
                    : "";
                this.NotifyOfPropertyChange(nameof(SdkRawText));
            }

            this.NotifyOfPropertyChange(nameof(SdkRawEditOpen));
            this.NotifySdkEmptySettings();
        }

        public void SaveSdkRawSettings()
        {
            if (this._SelectedSdkMod == null)
            {
                return;
            }

            if (this.Bl1SdkWriteBlocked() == true)
            {
                return;
            }

            string error;
            var ok = SdkMods.SaveRawSettings(this._SelectedSdkMod, this._SdkRawText, out error);
            this._SdkStatusText = ok == true
                ? "Saved raw settings for " + this._SelectedSdkMod.DisplayName + " (previous file backed up as .tjbak)."
                : "Raw save failed: " + error;
            if (ok == true)
            {
                this.RebuildSdkOptionRows();
            }

            this.NotifyOfPropertyChange(nameof(SdkStatusText));
            this.NotifyOfPropertyChange(nameof(SdkCanSave));
        }

        public void OpenSdkModsFolder()
        {
            var exePath = this.GamePatchGame == GameKind.Borderlands1
                ? GamePatcher.FindBl1Exe(this.Bl1Edition)
                : SettingsViewModel.CurrentGameExePath(this.GamePatchGame);
            var root = this._SdkGameRoot ?? SdkMods.GameRootFromExe(exePath);
            var folder = SdkMods.SdkModsFolder(root);
            if (folder != null)
            {
                this.OpenFolder(folder, false);
            }
        }

        // BL1 settings writes refuse while the game runs:
        // the game rewrites settings on exit and would undo
        // them. (BL2/TPS keep their warn-only text.)
        private bool Bl1SdkWriteBlocked()
        {
            if (this.GamePatchGame != GameKind.Borderlands1)
            {
                return false;
            }

            var exePath = GamePatcher.FindBl1Exe(this.Bl1Edition);
            if (SdkMods.IsGameRunning(exePath) == false)
            {
                return false;
            }

            this._SdkStatusText = "Borderlands 1 is running. Quit the game first — it rewrites mod settings when it exits, which would undo this save. Nothing was changed.";
            this.NotifyOfPropertyChange(nameof(SdkStatusText));
            return true;
        }

        // ---- BL1 SDK install/manage (2026-12-05) ----
        // Bl1SdkMods does the work (pinned bl-sdk v2.3
        // download, SHA-256 verified, overwrites backed up,
        // game-running guard). These are the card actions.

        // Raised after a base SDK install lands: the view
        // scrolls the Browse Mods panel into sight (Terry,
        // Dec 6, 2026: Install SDK installs the base SDK
        // first, then opens the mod browser).
        public event System.Action ScrollToSdkBrowseRequested;

        // Installs run on a background thread with the
        // busy state named at the card immediately (Terry,
        // Dec 6, 2026: the old synchronous install froze
        // the window on a 30 MB download with no feedback,
        // so the click looked dead — and a game-running
        // refusal landed in a status line below the fold).
        public void InstallBl1Sdk()
        {
            if (this._SdkBrowseBusy == true)
            {
                return;
            }

            var edition = this.Bl1Edition;
            this._SdkBrowseBusy = true;
            this._SdkStatusText = "Installing PythonSDK " + Bl1SdkMods.SdkVersionName + " for " + GamePatcher.Bl1EditionName(edition) + " — downloading and verifying…";
            this.NotifyOfPropertyChange(nameof(SdkStatusText));
            this.NotifySdkBrowseBusy();

            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                string error;
                var backup = Bl1SdkMods.InstallSdk(edition, out error);
                return new object[] { backup, error };
            }).ContinueWith(task =>
            {
                this._SdkBrowseBusy = false;
                if (task.IsFaulted == true)
                {
                    this._SdkStatusText = "SDK install failed: " + task.Exception.GetBaseException().Message + " Nothing was changed.";
                }
                else
                {
                    var backup = (string)task.Result[0];
                    var error = (string)task.Result[1];
                    this._SdkStatusText = backup != null
                        ? "PythonSDK " + Bl1SdkMods.SdkVersionName + " installed and verified. Files the install replaced are backed up in " + backup + ". Now pick mods in Browse Mods below — dependencies install automatically. Launch the game and a MODS entry appears on the main menu."
                        : "SDK install failed: " + error;
                    if (backup != null)
                    {
                        this.EnsureSdkCatalogStarted();
                        var handler = this.ScrollToSdkBrowseRequested;
                        if (handler != null)
                        {
                            handler();
                        }
                    }
                }

                this.RefreshSdkMods();
                this.NotifyOfPropertyChange(nameof(SdkStatusText));
                this.NotifySdkBrowseBusy();
            }, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }

        public void GetBl1InfiniteAmmo()
        {
            if (this._SdkBrowseBusy == true)
            {
                return;
            }

            var edition = this.Bl1Edition;
            this._SdkBrowseBusy = true;
            this._SdkStatusText = "Downloading Infinite Ammo…";
            this.NotifyOfPropertyChange(nameof(SdkStatusText));
            this.NotifySdkBrowseBusy();

            System.Threading.Tasks.Task.Factory.StartNew(() =>
            {
                string sha256;
                string error;
                var installed = Bl1SdkMods.InstallInfiniteAmmo(edition, out sha256, out error);
                return new object[] { installed, sha256, error };
            }).ContinueWith(task =>
            {
                this._SdkBrowseBusy = false;
                if (task.IsFaulted == true)
                {
                    this._SdkStatusText = "Infinite Ammo failed: " + task.Exception.GetBaseException().Message + " Nothing was changed.";
                }
                else
                {
                    var installed = (string)task.Result[0];
                    var sha256 = (string)task.Result[1];
                    var error = (string)task.Result[2];
                    this._SdkStatusText = installed != null
                        ? "Infinite Ammo installed to " + installed + " (SHA-256 " + sha256 + "). Launch the game, open MODS on the main menu, and switch Infinite Ammo on — it remembers that. Its \"No Reload\" option lives in the settings below."
                        : "Infinite Ammo failed: " + error;
                }

                this.RefreshSdkMods();
                this.NotifyOfPropertyChange(nameof(SdkStatusText));
                this.NotifySdkBrowseBusy();
            }, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }

        public void GetBl1HugeBackpackFix()
        {
            string error;
            var installed = Bl1SdkMods.InstallHugeBackpackFix(this.Bl1Edition, out error);
            if (installed != null)
            {
                string detail;
                var state = Bl1SdkMods.GetHugeBackpackFixState(this.Bl1Edition, out detail);
                this._SdkStatusText = state == Bl1SdkMods.HugeBackpackState.InstalledOn
                    ? "Huge Backpack Fix installed and switched on (" + installed + "). Launch the game — backpacks of 200,000+ slots now open in the inventory without crashing. Its settings (empty slots shown, flourish) are in the mod list below."
                    : "Huge Backpack Fix installed (" + installed + ") but not switched on yet — switch it on in the mod list below, or under MODS in game.";
            }
            else
            {
                this._SdkStatusText = "Huge Backpack Fix failed: " + error;
            }

            this.RefreshSdkMods();
            this.NotifyOfPropertyChange(nameof(SdkStatusText));
        }

        public void AddBl1SdkMod()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Add a Borderlands 1 SDK mod",
                Filter = "SDK mods (*.sdkmod;*.zip)|*.sdkmod;*.zip|All files (*.*)|*.*",
                Multiselect = false,
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            string error;
            var added = Bl1SdkMods.AddModFile(this.Bl1Edition, dialog.FileName, out error);
            this._SdkStatusText = added != null
                ? "Added " + System.IO.Path.GetFileName(dialog.FileName) + ". Launch the game and switch it on under MODS on the main menu (auto-enable mods can also be switched on below)."
                : "Nothing added: " + error;
            this.RefreshSdkMods();
            this.NotifyOfPropertyChange(nameof(SdkStatusText));
        }

        public void RemoveBl1SdkMod()
        {
            if (this._SelectedSdkMod == null)
            {
                this._SdkStatusText = "Pick a mod in the list first, then Remove Mod.";
                this.NotifyOfPropertyChange(nameof(SdkStatusText));
                return;
            }

            var name = this._SelectedSdkMod.DisplayName;
            string error;
            var moved = Bl1SdkMods.RemoveMod(this.Bl1Edition, this._SelectedSdkMod, out error);
            this._SdkStatusText = moved != null
                ? "Removed " + name + " — its files were moved to " + moved + ", not deleted, so copying them back undoes this."
                : "Remove failed: " + error;
            this.RefreshSdkMods();
            this.NotifyOfPropertyChange(nameof(SdkStatusText));
        }
    }

    // One visible category row in the Text Mods card.
    internal sealed class TextModCategoryRow : TjPropertyChangedBase
    {
        private readonly TextModEntry _Entry;
        private bool _IsExpanded;

        public TextModCategoryRow(TextModEntry entry, TextModCategory category, int depth)
        {
            this._Entry = entry;
            this.Category = category;
            this.Depth = depth;
        }

        public TextModCategory Category { get; private set; }

        public int Depth { get; private set; }

        public ObservableCollection<TextModCategoryRow> Children { get; } =
            new ObservableCollection<TextModCategoryRow>();

        public bool IsExpanded
        {
            get { return this._IsExpanded; }
            set
            {
                if (this._IsExpanded != value)
                {
                    this._IsExpanded = value;
                    this.NotifyOfPropertyChange(nameof(IsExpanded));
                }
            }
        }

        public string DisplayText
        {
            get
            {
                var text = this.Category.Name;
                if (this.Category.IsMut == true)
                {
                    text += " (pick one)";
                }

                var count = this._Entry.CategoryCommandCount(this.Category);
                if (count > 0)
                {
                    text += " — " + count + (count == 1 ? " command" : " commands");
                }

                return text;
            }
        }

        public bool? IsChecked
        {
            get
            {
                var state = this._Entry.CategoryState(this.Category);
                return state == 2 ? true : state == 0 ? (bool?)false : null;
            }

            set
            {
                // Toggling goes through the view model's
                // ToggleTextModCategory (MUT siblings + save).
            }
        }

        public void RefreshState()
        {
            this.NotifyOfPropertyChange(nameof(IsChecked));
        }

        public void RefreshStateRecursive()
        {
            this.RefreshState();
            foreach (var child in this.Children)
            {
                child.RefreshStateRecursive();
            }
        }

        // Counts follow the file-off toggle, so a toggle
        // flip refreshes every row's text and tick state.
        public void RefreshDisplayRecursive()
        {
            this.NotifyOfPropertyChange(nameof(DisplayText));
            this.RefreshStateRecursive();
        }
    }

    // One Browse Mods catalog row. Every bindable member is a
    // CLR property (fix8 rule: WPF binding cannot read fields,
    // and field-backed rows render blank).
    internal sealed class SdkBrowseRow : TjPropertyChangedBase
    {
        public SdkBrowseRow(
            SdkCatalogEntry entry, SdkCatalogInstall.SdkInstallState state)
        {
            this.Entry = entry;
            this.InstalledInfo = state?.Installed;
            this.UpdateAvailable = state?.UpdateAvailable ?? false;
            this.StateText = state?.StateText ?? "Not installed";
        }

        public SdkCatalogEntry Entry { get; private set; }

        public SdkModInfo InstalledInfo { get; private set; }

        public bool UpdateAvailable { get; private set; }

        public string StateText { get; private set; }

        public string DisplayName
        {
            get { return this.Entry.DisplayName; }
        }

        public string Author
        {
            get { return this.Entry.Author; }
        }

        public string Version
        {
            get { return this.Entry.Version; }
        }

        public string VersionText
        {
            get { return this.Entry.Version.Length > 0 ? "  v" + this.Entry.Version : ""; }
        }

        public string AuthorText
        {
            get { return this.Entry.Author.Length > 0 ? "  by " + this.Entry.Author : ""; }
        }

        public string GamesText
        {
            get { return this.Entry.GamesText; }
        }

        public bool IsInstalled
        {
            get { return this.InstalledInfo != null; }
        }

        public bool IsManual
        {
            get
            {
                return SdkCatalog.ClassifyDownload(this.Entry.DownloadUrl) ==
                    SdkDownloadKind.ManualPage;
            }
        }

        public string DetailText
        {
            get
            {
                var entry = this.Entry;
                var text = entry.DisplayName;
                if (entry.Version.Length > 0)
                {
                    text += " v" + entry.Version;
                }

                if (entry.Author.Length > 0)
                {
                    text += " by " + entry.Author;
                }

                text += " — " + entry.GamesText + ". " + this.StateText + ".";
                if (entry.Description.Length > 0)
                {
                    text += " " + entry.Description;
                }

                if (entry.Dependencies.Count > 0)
                {
                    text += " Needs: " + string.Join(", ", entry.Dependencies.ToArray()) +
                        " (installed for you when the database has them).";
                }

                if (entry.ManagerMinVersion.Length > 0)
                {
                    text += " Needs SDK " + entry.ManagerMinVersion + " or newer.";
                }

                if (entry.AutoEnable == true)
                {
                    text += " Switches itself on after install.";
                }

                if (this.IsManual == true)
                {
                    text += " This one is a manual download — Open Download Page takes you to it; " +
                        "put the mod in sdk_mods by hand, or use Add Mod File on the Borderlands 1 card.";
                }

                if (entry.LicenseName.Length > 0)
                {
                    text += " License: " + entry.LicenseName + ".";
                }

                return text;
            }
        }
    }

    // One editable SDK option row. Holds the current value
    // in control-friendly shapes; IsDirty compares against
    // the loaded value so Save only writes real changes
    // (merge preserves everything else in the JSON).
    internal sealed class SdkOptionRow : TjPropertyChangedBase
    {
        private readonly JToken _LoadedValue;
        private bool _BoolValue;
        private double _NumberValue;
        private string _TextValue = "";
        private int _ChoiceIndex = -1;

        public SdkOptionRow(SdkOption option, JToken loadedValue, int depth)
        {
            this.Option = option;
            this.Depth = depth;
            this._LoadedValue = loadedValue;
            this.ResetFromLoaded();
        }

        public SdkOption Option { get; private set; }

        public int Depth { get; private set; }

        public string Identifier
        {
            get { return this.Option.Identifier; }
        }

        public string DisplayName
        {
            get { return this.Option.DisplayName; }
        }

        public string DescriptionText
        {
            get { return this.Option.Description ?? ""; }
        }

        public bool IsGroup
        {
            get
            {
                return this.Option.Kind == SdkOptionKind.Grouped ||
                       this.Option.Kind == SdkOptionKind.Nested;
            }
        }

        public bool IsBool
        {
            get { return this.Option.Kind == SdkOptionKind.Bool; }
        }

        public bool IsSlider
        {
            get { return this.Option.Kind == SdkOptionKind.Slider; }
        }

        public bool IsChoice
        {
            get
            {
                return this.Option.Kind == SdkOptionKind.Spinner ||
                       this.Option.Kind == SdkOptionKind.Dropdown;
            }
        }

        public bool IsText
        {
            get
            {
                return this.Option.Kind == SdkOptionKind.Keybind ||
                       this.Option.Kind == SdkOptionKind.Hidden ||
                       this.Option.Kind == SdkOptionKind.Unknown;
            }
        }

        public bool IsButton
        {
            get { return this.Option.Kind == SdkOptionKind.Button; }
        }

        public string BoolLabel
        {
            get
            {
                var on = this.Option.TrueText ?? "On";
                var off = this.Option.FalseText ?? "Off";
                return this._BoolValue == true ? on : off;
            }
        }

        public bool BoolValue
        {
            get { return this._BoolValue; }

            set
            {
                if (this._BoolValue == value)
                {
                    return;
                }

                this._BoolValue = value;
                this.NotifyOfPropertyChange(nameof(BoolValue));
                this.NotifyOfPropertyChange(nameof(BoolLabel));
                this.NotifyOfPropertyChange(nameof(IsDirty));
            }
        }

        public double NumberValue
        {
            get { return this._NumberValue; }

            set
            {
                if (this._NumberValue == value)
                {
                    return;
                }

                this._NumberValue = value;
                this.NotifyOfPropertyChange(nameof(NumberValue));
                this.NotifyOfPropertyChange(nameof(NumberText));
                this.NotifyOfPropertyChange(nameof(IsDirty));
            }
        }

        public string NumberText
        {
            get
            {
                return this.Option.IsInteger == true
                    ? ((long)Math.Round(this._NumberValue)).ToString(CultureInfo.InvariantCulture)
                    : this._NumberValue.ToString("0.###", CultureInfo.InvariantCulture);
            }

            set
            {
                double parsed;
                if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) == true)
                {
                    this.NumberValue = parsed;
                }
            }
        }

        public double SliderMin
        {
            get { return this.Option.MinValue; }
        }

        public double SliderMax
        {
            get { return this.Option.MaxValue > this.Option.MinValue ? this.Option.MaxValue : this.Option.MinValue + 1; }
        }

        public double SliderStep
        {
            get { return this.Option.Step > 0 ? this.Option.Step : 1; }
        }

        public List<string> Choices
        {
            get { return this.Option.Choices; }
        }

        // Plain display names for the dropdown (enum
        // choices read "Standard", never
        // "SpawnLimitType.Standard"); the stored values
        // in Choices are untouched — selection is by
        // index, saving writes Choices[ChoiceIndex].
        public List<string> DisplayChoices
        {
            get
            {
                var display = new List<string>();
                foreach (var choice in this.Option.Choices)
                {
                    display.Add(PlainChoiceName(choice));
                }

                return display;
            }
        }

        private static string PlainChoiceName(string choice)
        {
            if (choice == null)
            {
                return "";
            }

            var dot = choice.LastIndexOf('.');
            return dot >= 0 && dot + 1 < choice.Length
                ? choice.Substring(dot + 1)
                : choice;
        }

        private int FindChoiceIndex(string value)
        {
            if (value == null)
            {
                return -1;
            }

            var exact = this.Option.Choices.IndexOf(value);
            if (exact >= 0)
            {
                return exact;
            }

            var plain = PlainChoiceName(value);
            for (var i = 0; i < this.Option.Choices.Count; i++)
            {
                if (string.Equals(PlainChoiceName(this.Option.Choices[i]), plain,
                        StringComparison.OrdinalIgnoreCase) == true)
                {
                    return i;
                }
            }

            return -1;
        }

        public int ChoiceIndex
        {
            get { return this._ChoiceIndex; }

            set
            {
                if (this._ChoiceIndex == value)
                {
                    return;
                }

                this._ChoiceIndex = value;
                this.NotifyOfPropertyChange(nameof(ChoiceIndex));
                this.NotifyOfPropertyChange(nameof(IsDirty));
            }
        }

        public string TextValue
        {
            get { return this._TextValue; }

            set
            {
                if (this._TextValue == value)
                {
                    return;
                }

                this._TextValue = value ?? "";
                this.NotifyOfPropertyChange(nameof(TextValue));
                this.NotifyOfPropertyChange(nameof(IsDirty));
            }
        }

        public string KindNote
        {
            get
            {
                switch (this.Option.Kind)
                {
                    case SdkOptionKind.Button:
                        return "Runs in game only — nothing to set here.";
                    case SdkOptionKind.Hidden:
                        return "Hidden option (the mod manages this itself) — edit with care.";
                    case SdkOptionKind.Keybind:
                        return "Key name as the game writes it (for example F9 or LeftAlt).";
                    case SdkOptionKind.Unknown:
                        return "This option's type could not be read from the mod's code — raw text editing only.";
                    default:
                        return "";
                }
            }
        }

        public bool IsDirty
        {
            get
            {
                if (this.IsGroup == true || this.IsButton == true)
                {
                    return false;
                }

                var current = this.ToJsonValue();
                return JsonValuesEqual(current, this._LoadedValue) == false;
            }
        }

        public JToken ToJsonValue()
        {
            switch (this.Option.Kind)
            {
                case SdkOptionKind.Bool:
                    return new JValue(this._BoolValue);
                case SdkOptionKind.Slider:
                    var number = this.Option.IsInteger == true
                        ? Math.Round(this._NumberValue)
                        : this._NumberValue;
                    return TjJson.Number(number);
                case SdkOptionKind.Spinner:
                case SdkOptionKind.Dropdown:
                    if (this._ChoiceIndex >= 0 && this._ChoiceIndex < this.Option.Choices.Count)
                    {
                        return new JValue(this.Option.Choices[this._ChoiceIndex]);
                    }

                    return this._LoadedValue;
                case SdkOptionKind.Keybind:
                    // Keybinds persist as {"key": "..."} only
                    // when the event differs; the common shape
                    // is a plain string. Preserve an object
                    // shape if the file already has one.
                    var loadedObject = this._LoadedValue as JObject;
                    if (loadedObject != null)
                    {
                        var copy = new JObject();
                        foreach (var member in loadedObject.Properties())
                        {
                            copy.Add(member.Name, member.Value);
                        }

                        copy["key"] = new JValue(this._TextValue);
                        return copy;
                    }

                    return new JValue(this._TextValue);
                default:
                    // 1.4.1: an untouched string stays a string
                    // (raw-text parsing would turn "5" into a
                    // number and mark the row dirty).
                    var loadedString = this._LoadedValue.JsonStringOrNull();
                    if (loadedString != null && loadedString == this._TextValue)
                    {
                        return this._LoadedValue;
                    }

                    return ParseRawTextValue(this._TextValue, this._LoadedValue);
            }
        }

        private void ResetFromLoaded()
        {
            // No saved value: the mod's declared default is
            // the starting point, never a bare 0/blank.
            var effective = this._LoadedValue ?? this.Option.DefaultValue;
            var boolean = effective.JsonBoolOrNull();
            if (boolean != null)
            {
                this._BoolValue = boolean.Value;
            }

            var number = effective.JsonNumberOrNull();
            if (number != null)
            {
                this._NumberValue = number.Value;
            }

            var str = effective.JsonStringOrNull();
            if (str != null)
            {
                this._TextValue = str;
                this._ChoiceIndex = this.FindChoiceIndex(str);
            }

            var obj = effective as JObject;
            if (obj != null)
            {
                JToken keyValue;
                var keyString = obj.TryGetValue("key", out keyValue) == true
                    ? keyValue.JsonStringOrNull()
                    : null;
                this._TextValue = keyString != null
                    ? keyString
                    : TjJson.Write(this._LoadedValue);
            }

            if (effective != null && str == null && number == null && boolean == null && obj == null)
            {
                this._TextValue = TjJson.Write(effective);
            }

            // A choice with no resolvable saved value shows
            // its default (or first choice), never blank.
            if (this.IsChoice == true && this._ChoiceIndex < 0 &&
                this.Option.Choices.Count > 0)
            {
                var defaultString = this.Option.DefaultValue.JsonStringOrNull();
                var defaultIndex = defaultString == null
                    ? -1
                    : this.FindChoiceIndex(defaultString);
                this._ChoiceIndex = defaultIndex >= 0 ? defaultIndex : 0;
            }
        }

        private static JToken ParseRawTextValue(string text, JToken fallback)
        {
            if (string.IsNullOrWhiteSpace(text) == true)
            {
                return fallback;
            }

            try
            {
                return TjJson.Parse(text);
            }
            catch
            {
                return new JValue(text);
            }
        }

        private static bool JsonValuesEqual(JToken a, JToken b)
        {
            if (a == null && b == null)
            {
                return true;
            }

            if (a == null || b == null)
            {
                return false;
            }

            return TjJson.Write(a) == TjJson.Write(b);
        }
    }
}
