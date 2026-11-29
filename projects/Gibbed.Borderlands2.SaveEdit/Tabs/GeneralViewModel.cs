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
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using Caliburn.Micro;
using Caliburn.Micro.Contrib;
using Caliburn.Micro.Contrib.Results;
using Gibbed.Borderlands2.FileFormats.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;
using Gibbed.Gearbox.WPF;
using DeserializeSettings = Gibbed.Borderlands2.FileFormats.SaveFile.DeserializeSettings;
using GameGuid = Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave.Guid;
using SaveFile = Gibbed.Borderlands2.FileFormats.SaveFile;
using SystemGuid = System.Guid;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(GeneralViewModel))]
    internal class GeneralViewModel : PropertyChangedBase
    {
        #region Imports
        private ShellViewModel _Shell;
        private SaveLoad _SaveLoad;

        [Import(typeof(ShellViewModel))]
        public ShellViewModel Shell
        {
            get { return this._Shell; }
            set
            {
                this._Shell = value;
                this.NotifyOfPropertyChange(nameof(Shell));
            }
        }

        [Import(typeof(SaveLoad))]
        public SaveLoad SaveLoad
        {
            get { return this._SaveLoad; }
            set
            {
                this._SaveLoad = value;
                this.NotifyOfPropertyChange(nameof(SaveLoad));
            }
        }
        #endregion

        #region Fields
        private Platform _Platform;
        private SystemGuid _SaveGuid;
        private int _SaveGameId;
        #endregion

        #region Properties
        public Platform Platform
        {
            get { return this._Platform; }
            set
            {
                if (this._Platform != value)
                {
                    this._Platform = value;
                    this.NotifyOfPropertyChange(nameof(Platform));
                }
            }
        }

        public SystemGuid SaveGuid
        {
            get { return this._SaveGuid; }
            set
            {
                this._SaveGuid = value;
                this.NotifyOfPropertyChange(nameof(SaveGuid));
            }
        }

        public int SaveGameId
        {
            get { return this._SaveGameId; }
            set
            {
                this._SaveGameId = value;
                this.NotifyOfPropertyChange(nameof(SaveGameId));
            }
        }

        public ObservableCollection<PlatformDisplay> Platforms { get; private set; }
        #endregion

        [ImportingConstructor]
        public GeneralViewModel()
        {
            this.Platforms = new ObservableCollection<PlatformDisplay>
            {
                new PlatformDisplay("PC", Platform.PC),
                new PlatformDisplay("Xbox 360", Platform.X360),
                new PlatformDisplay("PlayStation 3", Platform.PS3),
                new PlatformDisplay("PlayStation Vita", Platform.PSVita),
                new PlatformDisplay("NVIDIA SHIELD", Platform.Shield),
                new PlatformDisplay("Nintendo Switch", Platform.Switch),
            };
        }

        public void RandomizeSaveGuid()
        {
            this.SaveGuid = SystemGuid.NewGuid();
        }

        public IEnumerable<IResult> DoImportSkills()
        {
            string fileName = null;
            var platform = Platform.Invalid;

            foreach (var result in this.SaveLoad.OpenFile(s => fileName = s, p => platform = p))
            {
                yield return result;
            }

            if (fileName == null)
            {
                yield break;
            }

            SaveFile saveFile = null;

            yield return new DelegateResult(() =>
            {
                using (var input = File.OpenRead(fileName))
                {
                    saveFile = SaveFile.Deserialize(input, platform, DeserializeSettings.None);
                }
            })
                .Rescue<DllNotFoundException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<FileFormats.SaveFormatException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<FileFormats.SaveCorruptionException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new MyMessageBox(
                        $"An exception was thrown (press Ctrl+C to copy):\n\n{x.ToString()}",
                        "Error")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (saveFile != null)
            {
                // TODO: deep copy?
                this.Shell.SaveFile.SaveGame.SkillData = saveFile.SaveGame.SkillData;
                yield return
                    new MyMessageBox("Import successful.")
                        .WithButton(MessageBoxButton.OK)
                        .WithIcon(MessageBoxImage.Information);
            }
        }

        public IEnumerable<IResult> DoImportMissions()
        {
            string fileName = null;
            var platform = Platform.Invalid;

            foreach (var result in this.SaveLoad.OpenFile(s => fileName = s, p => platform = p))
            {
                yield return result;
            }

            if (fileName == null)
            {
                yield break;
            }

            FileFormats.SaveFile saveFile = null;

            yield return new DelegateResult(() =>
            {
                using (var input = File.OpenRead(fileName))
                {
                    saveFile = SaveFile.Deserialize(input, platform, DeserializeSettings.None);
                }
            })
                .Rescue<DllNotFoundException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<FileFormats.SaveFormatException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<FileFormats.SaveCorruptionException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new MyMessageBox(
                        $"An exception was thrown (press Ctrl+C to copy):\n\n{x.ToString()}",
                        "Error")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (saveFile != null)
            {
                // TODO: deep copy?
                this.Shell.SaveFile.SaveGame.MissionPlaythroughs = saveFile.SaveGame.MissionPlaythroughs;
                yield return
                    new MyMessageBox("Import successful.")
                        .WithButton(MessageBoxButton.OK)
                        .WithIcon(MessageBoxImage.Information);
            }
        }

        public IEnumerable<IResult> DoImportWorld()
        {
            string fileName = null;
            var platform = Platform.Invalid;

            foreach (var result in this.SaveLoad.OpenFile(s => fileName = s, p => platform = p))
            {
                yield return result;
            }

            if (fileName == null)
            {
                yield break;
            }

            SaveFile saveFile = null;

            yield return new DelegateResult(() =>
            {
                using (var input = File.OpenRead(fileName))
                {
                    saveFile = SaveFile.Deserialize(input, platform, DeserializeSettings.None);
                }
            })
                .Rescue<DllNotFoundException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<FileFormats.SaveFormatException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<FileFormats.SaveCorruptionException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new MyMessageBox(
                        $"An exception was thrown (press Ctrl+C to copy):\n\n{x.ToString()}",
                        "Error")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (saveFile != null)
            {
                // TODO: deep copy?
                this.Shell.SaveFile.SaveGame.RegionGameStages = saveFile.SaveGame.RegionGameStages;
                this.Shell.SaveFile.SaveGame.WorldDiscoveryList = saveFile.SaveGame.WorldDiscoveryList;
                this.Shell.SaveFile.SaveGame.FullyExploredAreas = saveFile.SaveGame.FullyExploredAreas;
                yield return
                    new MyMessageBox("Import successful.")
                        .WithButton(MessageBoxButton.OK)
                        .WithIcon(MessageBoxImage.Information);
            }
        }

        public IEnumerable<IResult> DoImportStats()
        {
            string fileName = null;
            var platform = Platform.Invalid;

            foreach (var result in this.SaveLoad.OpenFile(s => fileName = s, p => platform = p))
            {
                yield return result;
            }

            if (fileName == null)
            {
                yield break;
            }

            SaveFile saveFile = null;

            yield return new DelegateResult(() =>
            {
                using (var input = File.OpenRead(fileName))
                {
                    saveFile = SaveFile.Deserialize(input, platform, DeserializeSettings.None);
                }
            })
                .Rescue<DllNotFoundException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<FileFormats.SaveFormatException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<FileFormats.SaveCorruptionException>().Execute(
                    x => new MyMessageBox($"Failed to load save: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new MyMessageBox(
                        $"An exception was thrown (press Ctrl+C to copy):\n\n{x.ToString()}",
                        "Error")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (saveFile != null)
            {
                // TODO: deep copy?
                this.Shell.SaveFile.SaveGame.StatsData = saveFile.SaveGame.StatsData;
                yield return
                    new MyMessageBox("Import successful.")
                        .WithButton(MessageBoxButton.OK)
                        .WithIcon(MessageBoxImage.Information);
            }
        }

        // Added 2026-11-29: JSON import/export of the backpack and bank
        // (#178). Export writes one versioned .json backup file; import
        // rebuilds the backpack and bank from it, replacing the current
        // contents. The dialogs are the project's standard save/open file
        // results, with a .json filter.
        public IEnumerable<IResult> DoExportJson()
        {
            string fileName = null;

            yield return new MySaveFileResult()
                .PromptForOverwrite()
                .FilterFiles(
                    ffc => ffc.AddFilter("json", true)
                              .WithDescription("JSON Files")
                              .AddAllFilesFilter())
                .WithFileDo(s => fileName = s);

            if (fileName == null)
            {
                yield break;
            }

            var backpackCount = 0;
            var bankCount = 0;
            var succeeded = false;

            yield return new DelegateResult(() =>
            {
                backpackCount = this.Shell.Backpack.Slots.Count;
                bankCount = this.Shell.Bank.Slots.Count;
                var json = JsonImportExport.ExportToJson(
                    this.Shell.Backpack.Slots,
                    this.Shell.Bank.Slots);
                File.WriteAllText(fileName, json, new UTF8Encoding(false));
                succeeded = true;
            })
                .Rescue().Execute(
                    x => new MyMessageBox($"Failed to export: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (succeeded == true)
            {
                yield return
                    new MyMessageBox(
                        $"Exported {backpackCount} backpack and {bankCount} bank slots to {fileName}.")
                        .WithButton(MessageBoxButton.OK)
                        .WithIcon(MessageBoxImage.Information);
            }
        }

        public IEnumerable<IResult> DoImportJson()
        {
            string fileName = null;

            yield return new MyOpenFileResult()
                .FilterFiles(
                    ffc => ffc.AddFilter("json", true)
                              .WithDescription("JSON Files")
                              .AddAllFilesFilter())
                .WithFileDo(s => fileName = s);

            if (fileName == null)
            {
                yield break;
            }

            JsonImportExport.ImportResult importResult = null;
            var succeeded = false;

            yield return new DelegateResult(() =>
            {
                var json = File.ReadAllText(fileName, new UTF8Encoding(false));
                importResult = JsonImportExport.ImportFromJson(json, null);
                succeeded = true;
            })
                .Rescue<JsonImportException>().Execute(
                    x => new MyMessageBox($"Failed to import: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new MyMessageBox(
                        $"An exception was thrown (press Ctrl+C to copy):\n\n{x.ToString()}",
                        "Error")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (succeeded == false || importResult == null)
            {
                yield break;
            }

            // Import replaces the current contents: the file is the backup.
            this.Shell.Backpack.Slots.Clear();
            foreach (var slot in importResult.BackpackSlots)
            {
                if (slot is BackpackWeapon weapon)
                {
                    this.Shell.Backpack.Slots.Add(new BackpackWeaponViewModel(weapon));
                }
                else if (slot is BackpackItem item)
                {
                    this.Shell.Backpack.Slots.Add(new BackpackItemViewModel(item));
                }
            }
            this.Shell.Backpack.SelectedSlot = this.Shell.Backpack.Slots.FirstOrDefault();

            this.Shell.Bank.Slots.Clear();
            foreach (var slot in importResult.BankSlots)
            {
                if (slot is BaseWeapon weapon)
                {
                    this.Shell.Bank.Slots.Add(new BaseWeaponViewModel(weapon));
                }
                else if (slot is BaseItem item)
                {
                    this.Shell.Bank.Slots.Add(new BaseItemViewModel(item));
                }
            }
            this.Shell.Bank.SelectedSlot = this.Shell.Bank.Slots.FirstOrDefault();

            yield return
                new MyMessageBox(
                    $"Imported {importResult.BackpackCount} backpack and {importResult.BankCount} bank slots " +
                    $"({importResult.SkippedCount} skipped). The previous backpack and bank contents were replaced.")
                    .WithButton(MessageBoxButton.OK)
                    .WithIcon(MessageBoxImage.Information);
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame, Platform platform)
        {
            this.Platform = platform;
            this.SaveGuid = (SystemGuid)saveGame.SaveGuid;
            this.SaveGameId = saveGame.SaveGameId;
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame, out Platform platform)
        {
            platform = this.Platform;
            saveGame.SaveGuid = (GameGuid)this.SaveGuid;
            saveGame.SaveGameId = this.SaveGameId;
        }

        internal class PlatformDisplay
        {
            public string Name { get; private set; }
            public Platform Value { get; private set; }

            public PlatformDisplay(string name, Platform value)
            {
                this.Name = name;
                this.Value = value;
            }
        }
    }
}
