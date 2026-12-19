// Phase 1 (unified editor, TJRitz fork): the game-module seam.
//
// The shell (themes, title bar, navigation, Settings, Updates,
// updater) is game-agnostic and finished. Each Borderlands game
// plugs in as a module: its save format lives in FileFormats
// (SaveFile detection), its data set in GameInfo (GameInfoSet),
// and everything game-shaped the UI needs — code prefix, level
// cap, save folder, exe patch profile, theme pack — comes from
// here. Borderlands 2 is the first module; The Pre-Sequel is the
// second, Borderlands 1 the third, Borderlands 3 the
// fourth, Wonderlands the fifth (2026-12-18) and
// Borderlands 4 the sixth (2026-12-19). Tales joins in a
// later phase behind this same seam.

using System.Collections.Generic;
using TJ.Borderlands.GameInfo;

namespace TJ.Borderlands.SaveEdit.Games
{
    internal interface IGameModule
    {
        GameKind Kind { get; }

        // Short badge text for the toolbar ("Borderlands 2",
        // "The Pre-Sequel").
        string DisplayName { get; }

        // Item-code prefix ("BL2(", "BLOZ(").
        string CodePrefix { get; }

        // Highest gear level the game uses (BL2 80 + OP, TPS 70).
        int LevelCap { get; }

        // Overpower levels exist (BL2 only).
        bool SupportsOverpower { get; }

        // Folder under Documents\My Games holding this game's saves.
        string SaveFolderName { get; }

        // Game executable file name for Game Patches.
        string ExeFileName { get; }

        // Steam app id (install detection for Game Patches).
        string SteamAppId { get; }

        // Theme-picker category holding this game's theme pack.
        string ThemePackCategory { get; }

        // Display label for the Artifact item type ("Relics" in
        // BL2, "Oz Kits" in TPS).
        string ArtifactLabel { get; }

        // Whether the gear browser has stat data for this game.
        bool HasGearStats { get; }
    }

    internal sealed class Borderlands2Module : IGameModule
    {
        public GameKind Kind { get { return GameKind.Borderlands2; } }
        public string DisplayName { get { return "Borderlands 2"; } }
        public string CodePrefix { get { return "BL2("; } }
        public int LevelCap { get { return 80; } }
        public bool SupportsOverpower { get { return true; } }
        public string SaveFolderName { get { return "Borderlands 2"; } }
        public string ExeFileName { get { return "Borderlands2.exe"; } }
        public string SteamAppId { get { return "49520"; } }
        public string ThemePackCategory { get { return "Locations"; } }
        public string ArtifactLabel { get { return "Relics"; } }
        public bool HasGearStats { get { return true; } }
    }

    internal sealed class PreSequelModule : IGameModule
    {
        public GameKind Kind { get { return GameKind.PreSequel; } }
        public string DisplayName { get { return "The Pre-Sequel"; } }
        public string CodePrefix { get { return "BLOZ("; } }
        public int LevelCap { get { return 70; } }
        public bool SupportsOverpower { get { return false; } }
        public string SaveFolderName { get { return "Borderlands The Pre-Sequel"; } }
        public string ExeFileName { get { return "BorderlandsPreSequel.exe"; } }
        public string SteamAppId { get { return "261640"; } }
        public string ThemePackCategory { get { return "Pre-Sequel"; } }
        public string ArtifactLabel { get { return "Oz Kits"; } }

        // TPS stat cards compute from the TPS dataset
        // (1.10-per-level scaling, lasers, cryo, Oz kits).
        public bool HasGearStats { get { return true; } }
    }

    internal sealed class Borderlands1Module : IGameModule
    {
        public GameKind Kind { get { return GameKind.Borderlands1; } }
        public string DisplayName { get { return "Borderlands 1"; } }
        public string CodePrefix { get { return "BL1("; } }
        public int LevelCap { get { return 69; } }
        public bool SupportsOverpower { get { return false; } }

        // Original GOTY saves live under Borderlands\SaveData;
        // the library scanner also checks the Enhanced folder
        // (Borderlands Game of the Year\SaveData).
        public string SaveFolderName { get { return "Borderlands"; } }
        public string ExeFileName { get { return "BorderlandsGOTY.exe"; } }
        public string SteamAppId { get { return "8980"; } }
        public string ThemePackCategory { get { return "Borderlands 1"; } }
        public string ArtifactLabel { get { return "Artifacts"; } }

        // BL1 gear stats are not computed (no stat engine for
        // the BL1 part system yet); the browser says so plainly.
        public bool HasGearStats { get { return false; } }
    }

    internal sealed class Borderlands3Module : IGameModule
    {
        public GameKind Kind { get { return GameKind.Borderlands3; } }
        public string DisplayName { get { return "Borderlands 3"; } }
        public string CodePrefix { get { return "BL3("; } }
        public int LevelCap { get { return 72; } }
        public bool SupportsOverpower { get { return false; } }

        // Saves live under Borderlands 3\Saved\SaveGames with
        // one account subfolder inside (SaveLoad.GameSavePath
        // knows the Oak layout).
        public string SaveFolderName { get { return "Borderlands 3"; } }
        public string ExeFileName { get { return "Borderlands3.exe"; } }
        public string SteamAppId { get { return "397540"; } }
        public string ThemePackCategory { get { return "Borderlands 3"; } }
        public string ArtifactLabel { get { return "Artifacts"; } }

        // Gear stat cards need the serial decode tables, a
        // later stream; the browser says so plainly.
        public bool HasGearStats { get { return false; } }
    }

    internal sealed class WonderlandsModule : IGameModule
    {
        public GameKind Kind { get { return GameKind.Wonderlands; } }
        public string DisplayName { get { return "Tiny Tina's Wonderlands"; } }
        public string CodePrefix { get { return "WL("; } }
        public int LevelCap { get { return 40; } }
        public bool SupportsOverpower { get { return false; } }

        // Saves live under Tiny Tina's Wonderlands\Saved\
        // SaveGames with one account subfolder inside
        // (SaveLoad.GameSavePath knows the Oak layout).
        public string SaveFolderName { get { return "Tiny Tina's Wonderlands"; } }
        public string ExeFileName { get { return "Wonderlands.exe"; } }
        public string SteamAppId { get { return "1769870"; } }
        public string ThemePackCategory { get { return "Wonderlands"; } }
        public string ArtifactLabel { get { return "Amulets"; } }

        // Gear stat cards need the serial decode tables, a
        // later stream; the browser says so plainly.
        public bool HasGearStats { get { return false; } }
    }

    internal sealed class Borderlands4Module : IGameModule
    {
        public GameKind Kind { get { return GameKind.Borderlands4; } }
        public string DisplayName { get { return "Borderlands 4"; } }
        public string CodePrefix { get { return "BL4("; } }

        // The launch cap. Donated saves already carry
        // characters past it, so every surface warns about
        // levels above the cap and keeps them as stored —
        // warn, never block, never clamp.
        public int LevelCap { get { return 50; } }
        public bool SupportsOverpower { get { return false; } }

        // Saves live under Borderlands 4\Saved\SaveGames\
        // <account id>\Profiles\ (profile.sav there,
        // numbered characters in client\ under it). The
        // account folder names the encryption key; see
        // Oak2Account. SaveLoad.GameSavePath knows the
        // layout, and the id is never logged or shown.
        public string SaveFolderName { get { return "Borderlands 4"; } }
        public string ExeFileName { get { return "Borderlands4.exe"; } }
        public string SteamAppId { get { return "1285190"; } }
        public string ThemePackCategory { get { return "Borderlands 4"; } }
        public string ArtifactLabel { get { return "Enhancements"; } }

        // Gear stat cards need the part tables, a later
        // stream; serials decode to tokens meanwhile and
        // the browser says so plainly.
        public bool HasGearStats { get { return false; } }
    }

    internal static class GameModules
    {
        // Release-date order (Terry's continuity rule): the
        // picker lists games as they shipped — BL1 (2009),
        // BL2 (2012), TPS (2014), BL3 (2019), Wonderlands
        // (2022), Borderlands 4 (2025) last.
        private static readonly IGameModule[] _All =
        {
            new Borderlands1Module(),
            new Borderlands2Module(),
            new PreSequelModule(),
            new Borderlands3Module(),
            new WonderlandsModule(),
            new Borderlands4Module(),
        };

        // Startup default stays Borderlands 2 (the editor's home
        // game); the picker ORDER is release-date, but launch
        // behavior does not change just because BL1 joined the
        // list. (1.1.0 first shipped with BL1 as the startup
        // game and the window froze on launch for Terry.)
        private static IGameModule _Current = _All[1];

        public static IEnumerable<IGameModule> All
        {
            get { return _All; }
        }

        public static IGameModule Current
        {
            get { return _Current; }
        }

        public static IGameModule For(GameKind kind)
        {
            foreach (var module in _All)
            {
                if (module.Kind == kind)
                {
                    return module;
                }
            }

            // Never silently map an unimplemented game onto
            // Borderlands 1: that could send a save, profile or
            // patch at the wrong game. Every GameKind with a
            // module is listed above; anything else is a bug
            // and should say so plainly.
            throw new System.ArgumentOutOfRangeException(
                nameof(kind), kind, "No editor module is registered for this game yet.");
        }

        // Switches the active game everywhere: module + GameInfo
        // data set. Called when a save is opened (detection) and
        // from the shell's game switcher.
        public static void SetCurrent(GameKind kind)
        {
            // Load the data set first: if the load ever fails, the
            // module and InfoManager both stay on the old game
            // instead of disagreeing about which game is active.
            InfoManager.SetGame(kind);
            _Current = For(kind);
        }
    }
}
