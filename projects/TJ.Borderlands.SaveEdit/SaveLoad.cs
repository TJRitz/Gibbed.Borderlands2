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

using System;
using System.Collections.Generic;
using System.IO;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveEdit.Games;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(SaveLoad))]
    internal class SaveLoad : TjPropertyChangedBase
    {
        private readonly string _SavePath;
        private int _FilterIndex = 1;

        public string SavePath
        {
            get { return this._SavePath; }
        }

        public SaveLoad()
        {
            this._SavePath = GameSavePath(GameKind.Borderlands2);
        }

        // Phase 1 (unified editor): each game's default save folder
        // (Documents\My Games\<game>\WillowGame\SaveData).
        internal static string GameSavePath(GameKind game)
        {
            var savePath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(savePath) == true)
            {
                return null;
            }

            savePath = Path.Combine(savePath, "My Games");

            // Borderlands 1 keeps saves directly under
            // SaveData (no WillowGame level), in two edition
            // folders; the first that exists wins. Each edition
            // also has a Binaries\SaveData variant (2026-12-04:
            // Terry's Enhanced saves live there) — prefer the
            // variant that actually holds saves.
            if (game == GameKind.Borderlands1)
            {
                foreach (var edition in new[] { "Borderlands Game of the Year", "Borderlands" })
                {
                    foreach (var level in new[] { Path.Combine("Binaries", "SaveData"), "SaveData" })
                    {
                        var folder = Path.Combine(savePath, edition, level);
                        if (Directory.Exists(folder) == true &&
                            Directory.GetFiles(folder, "*.sav").Length > 0)
                        {
                            return folder;
                        }
                    }
                }

                var enhanced = Path.Combine(savePath, "Borderlands Game of the Year", "SaveData");
                if (Directory.Exists(enhanced) == true)
                {
                    return enhanced;
                }

                var original = Path.Combine(savePath, "Borderlands", "SaveData");
                return Directory.Exists(original) == true ? original : null;
            }

            // Borderlands 3, Wonderlands and Borderlands 4
            // keep saves under Saved\SaveGames with one
            // account subfolder inside (Borderlands 4 nests
            // Profiles\client under it); the library scanner
            // recurses and the Open dialog starts here.
            if (game == GameKind.Borderlands3 || game == GameKind.Wonderlands ||
                game == GameKind.Borderlands4)
            {
                savePath = Path.Combine(
                    savePath, GameModules.For(game).SaveFolderName, "Saved", "SaveGames");
                return Directory.Exists(savePath) == true ? savePath : null;
            }

            savePath = Path.Combine(
                savePath, GameModules.For(game).SaveFolderName, "WillowGame", "SaveData");
            return Directory.Exists(savePath) == true ? savePath : null;
        }

        // Added 2026-11-30 (TJRitz fork): where the file dialogs start.
        // Reworked 2026-12-03 (Terry's ask): Open lands in the
        // SELECTED game's own save location first — Documents\My
        // Games\<game>\WillowGame\SaveData, auto-detected down to
        // the SteamID subfolder holding the newest save. The
        // remembered folder used to outrank it whenever it held
        // any .sav at all, which kept sending Open to Downloads
        // (where other people's saves land). Steam userdata
        // copies and library folders come next, then the
        // remembered folder, then the plain SaveData root.
        private string InitialFolder()
        {
            string lastFolder = SettingsViewModel.CurrentLastFolder;
            bool lastFolderUsable =
                SettingsViewModel.CurrentRememberLastFolder == true &&
                string.IsNullOrEmpty(lastFolder) == false &&
                Directory.Exists(lastFolder) == true;

            string gameSaves = SaveLibraryScanner.GameSaveFolder(
                GameModules.Current.Kind);
            if (string.IsNullOrEmpty(gameSaves) == false)
            {
                return gameSaves;
            }

            string best = SaveLibraryScanner.BestSaveFolder(
                GameModules.Current.Kind,
                SettingsViewModel.CurrentSaveLibraryFolders);
            if (string.IsNullOrEmpty(best) == false)
            {
                return best;
            }

            if (lastFolderUsable == true && FolderHasSaves(lastFolder) == true)
            {
                return lastFolder;
            }

            string gameFolder = GameSavePath(GameModules.Current.Kind) ?? this._SavePath;
            if (string.IsNullOrEmpty(gameFolder) == false)
            {
                return gameFolder;
            }

            if (lastFolderUsable == true)
            {
                return lastFolder;
            }

            var documents = Environment.GetFolderPath(
                Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(documents) == false)
            {
                var myGames = Path.Combine(documents, "My Games");
                if (Directory.Exists(myGames) == true)
                {
                    return myGames;
                }
            }

            return null;
        }

        private static bool FolderHasSaves(string folder)
        {
            try
            {
                return Directory.GetFiles(folder, "*.sav").Length > 0;
            }
            catch
            {
                return false;
            }
        }

        public IEnumerable<TjResult> OpenFile(Action<string> fileNameAction, Action<Platform> platformAction)
        {
            fileNameAction(null);
            platformAction(Platform.Invalid);

            string fileName = null;
            int filterIndex = -1;

            // Console P0 pack (2026-12-02): the first filter is
            // Auto-detect — the editor works out the platform from
            // the file itself (see SaveOpenHelper). The per-platform
            // filters stay as the manual override.
            var ofr = new TjOpenFileResult()
                .FilterFiles(
                    ffc => ffc.AddFilter("sav", this._FilterIndex == 1)
                              .WithDescription("Auto-detect platform (recommended)")
                              .AddFilter("sav", this._FilterIndex == 2)
                              .WithDescription("PC Save Files")
                              .AddFilter("sav", this._FilterIndex == 3)
                              .WithDescription("Xbox 360 Save Files")
                              .AddFilter("sav", this._FilterIndex == 4)
                              .WithDescription("PlayStation 3 Save Files")
                              .AddFilter("sav", this._FilterIndex == 5)
                              .WithDescription("PlayStation Vita Save Files")
                              .AddFilter("sav", this._FilterIndex == 6)
                              .WithDescription("NVIDIA SHIELD Save Files")
                              .AddFilter("sav", this._FilterIndex == 7)
                              .WithDescription("Nintendo Switch Save Files"))
                .WithFileDo(s => fileName = s)
                .WithFilterIndexDo(i => filterIndex = i);

            var initialFolder = this.InitialFolder();
            if (string.IsNullOrEmpty(initialFolder) == false &&
                Directory.Exists(initialFolder) == true)
            {
                ofr = ofr.In(initialFolder);
            }

            yield return ofr;

            if (fileName == null)
            {
                yield break;
            }

            this._FilterIndex = filterIndex;
            SettingsViewModel.SetLastFolder(Path.GetDirectoryName(fileName));

            // Index 1 is Auto-detect, reported as Platform.Invalid;
            // SaveOpenHelper treats Invalid as "detect it". A
            // specific filter is the manual override and wins
            // whenever the file actually matches it.
            var platforms = new[]
            {
                Platform.Invalid,
                Platform.Invalid,
                Platform.PC,
                Platform.X360,
                Platform.PS3,
                Platform.PSVita,
                Platform.Shield,
                Platform.Switch,
            };

            fileNameAction(fileName);
            platformAction(filterIndex < 1 || filterIndex > 7
                               ? Platform.Invalid
                               : platforms[filterIndex]);
        }

        public IEnumerable<TjResult> SaveFile(Action<string> fileNameAction)
        {
            fileNameAction(null);

            string fileName = null;

            // Added 2026-11-30 (TJRitz fork): with "ask before overwriting
            // a save" on, the editor asks itself after the dialog (see
            // WriteSaveAs), so the dialog must not ask first too - one
            // prompt, not two. With the setting off, the dialog asks like
            // it always has.
            var ofr = new TjSaveFileResult();
            if (SettingsViewModel.CurrentConfirmBeforeOverwrite == false)
            {
                ofr = ofr.PromptForOverwrite();
            }
            ofr = ofr
                .FilterFiles(
                    ffc => ffc.AddFilter("sav", true)
                              .WithDescription("Save Files")
                              .AddAllFilesFilter())
                .WithFileDo(s => fileName = s);

            var initialFolder = this.InitialFolder();
            if (string.IsNullOrEmpty(initialFolder) == false &&
                Directory.Exists(initialFolder) == true)
            {
                ofr = ofr.In(initialFolder);
            }

            yield return ofr;

            if (fileName == null)
            {
                yield break;
            }

            SettingsViewModel.SetLastFolder(Path.GetDirectoryName(fileName));
            fileNameAction(fileName);
        }
    }
}
