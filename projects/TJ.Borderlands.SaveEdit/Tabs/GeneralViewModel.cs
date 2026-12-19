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
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using TJ.Borderlands.GameInfo;
using TJ.Borderlands.SaveFormats.WillowTwo.Models;
using TJ.Borderlands.SaveEdit.Games;
using DeserializeSettings = TJ.Borderlands.SaveFormats.WillowTwo.SaveFile.DeserializeSettings;
using GameGuid = TJ.Borderlands.SaveFormats.WillowTwo.Models.Guid;
using SaveFile = TJ.Borderlands.SaveFormats.WillowTwo.SaveFile;
using SystemGuid = System.Guid;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(GeneralViewModel))]
    internal class GeneralViewModel : TjPropertyChangedBase
    {
        #region Imports
        private ShellViewModel _Shell;
        private SaveLoad _SaveLoad;

        [TjImport(typeof(ShellViewModel))]
        public ShellViewModel Shell
        {
            get { return this._Shell; }
            set
            {
                this._Shell = value;
                this.NotifyOfPropertyChange(nameof(Shell));
            }
        }

        [TjImport(typeof(SaveLoad))]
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
        public GeneralViewModel()
        {
            // Names come from PlatformNames (GameInfo) so the
            // dropdown, detection messages and the conversion
            // guard all agree.
            this.Platforms = new ObservableCollection<PlatformDisplay>
            {
                new PlatformDisplay(PlatformNames.DisplayName(Platform.PC), Platform.PC),
                new PlatformDisplay(PlatformNames.DisplayName(Platform.X360), Platform.X360),
                new PlatformDisplay(PlatformNames.DisplayName(Platform.PS3), Platform.PS3),
                new PlatformDisplay(PlatformNames.DisplayName(Platform.PSVita), Platform.PSVita),
                new PlatformDisplay(PlatformNames.DisplayName(Platform.Shield), Platform.Shield),
                new PlatformDisplay(PlatformNames.DisplayName(Platform.Switch), Platform.Switch),
            };
        }

        public void RandomizeSaveGuid()
        {
            this.SaveGuid = SystemGuid.NewGuid();
        }

        public IEnumerable<TjResult> DoImportSkills()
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

            yield return new TjDelegateResult(() =>
            {
                saveFile = SaveOpenHelper.OpenSaveFile(fileName, platform);
            })
                .Rescue<DllNotFoundException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveFormatException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveCorruptionException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)),
                        "Could Not Open Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (saveFile != null)
            {
                // TODO: deep copy?
                this.Shell.SaveFile.SaveGame.SkillData = saveFile.SaveGame.SkillData;
                yield return
                    new ThemedMessageBoxResult("Import successful.")
                        .WithButton(MessageBoxButton.OK)
                        .WithIcon(MessageBoxImage.Information);
            }
        }

        public IEnumerable<TjResult> DoImportMissions()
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

            TJ.Borderlands.SaveFormats.WillowTwo.SaveFile saveFile = null;

            yield return new TjDelegateResult(() =>
            {
                saveFile = SaveOpenHelper.OpenSaveFile(fileName, platform);
            })
                .Rescue<DllNotFoundException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveFormatException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveCorruptionException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)),
                        "Could Not Open Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (saveFile != null)
            {
                // TODO: deep copy?
                this.Shell.SaveFile.SaveGame.MissionPlaythroughs = saveFile.SaveGame.MissionPlaythroughs;
                yield return
                    new ThemedMessageBoxResult("Import successful.")
                        .WithButton(MessageBoxButton.OK)
                        .WithIcon(MessageBoxImage.Information);
            }
        }

        public IEnumerable<TjResult> DoImportWorld()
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

            yield return new TjDelegateResult(() =>
            {
                saveFile = SaveOpenHelper.OpenSaveFile(fileName, platform);
            })
                .Rescue<DllNotFoundException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveFormatException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveCorruptionException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)),
                        "Could Not Open Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (saveFile != null)
            {
                // TODO: deep copy?
                this.Shell.SaveFile.SaveGame.RegionGameStages = saveFile.SaveGame.RegionGameStages;
                this.Shell.SaveFile.SaveGame.WorldDiscoveryList = saveFile.SaveGame.WorldDiscoveryList;
                this.Shell.SaveFile.SaveGame.FullyExploredAreas = saveFile.SaveGame.FullyExploredAreas;
                yield return
                    new ThemedMessageBoxResult("Import successful.")
                        .WithButton(MessageBoxButton.OK)
                        .WithIcon(MessageBoxImage.Information);
            }
        }

        public IEnumerable<TjResult> DoImportStats()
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

            yield return new TjDelegateResult(() =>
            {
                saveFile = SaveOpenHelper.OpenSaveFile(fileName, platform);
            })
                .Rescue<DllNotFoundException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveFormatException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue<TJ.Borderlands.SaveFormats.SaveCorruptionException>().Execute(
                    x => new ThemedMessageBoxResult(FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)), "Could Not Open Save")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)),
                        "Could Not Open Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (saveFile != null)
            {
                // TODO: deep copy?
                this.Shell.SaveFile.SaveGame.StatsData = saveFile.SaveGame.StatsData;
                yield return
                    new ThemedMessageBoxResult("Import successful.")
                        .WithButton(MessageBoxButton.OK)
                        .WithIcon(MessageBoxImage.Information);
            }
        }

        // Added 2026-11-29: JSON import/export of the backpack and bank
        // (#178). Extended 2026-12-02: the same one Export / one
        // Import pair now speaks .txt and .xml as well (the txt/xml
        // mass-editing idea comes from Squiggs' Squigged tool; the
        // formats are this editor's own -- see InventoryFileIO). The
        // save dialog's filter picks the format; import detects it
        // from the extension, falling back to the file's first
        // characters, and asks Replace vs Append before touching
        // anything. All three formats rebuild slots through the
        // shared codec in InventoryFileIO.
        public IEnumerable<TjResult> DoExportInventory()
        {
            string fileName = null;

            yield return new TjSaveFileResult()
                .PromptForOverwrite()
                .FilterFiles(
                    ffc => ffc.AddFilter("txt", true)
                              .WithDescription("Text Files (mass-editable)")
                              .AddFilter("xml")
                              .WithDescription("XML Files")
                              .AddFilter("json")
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

            yield return new TjDelegateResult(() =>
            {
                backpackCount = this.Shell.Backpack.Slots.Count;
                bankCount = this.Shell.Bank.Slots.Count;

                string content;
                var extension = Path.GetExtension(fileName);
                if (string.Equals(extension, ".xml", StringComparison.OrdinalIgnoreCase) == true)
                {
                    content = InventoryFileIO.WriteXml(
                        this.BuildInventoryEntries(), GameModules.Current.DisplayName);
                }
                else if (string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase) == true)
                {
                    content = JsonImportExport.ExportToJson(
                        this.Shell.Backpack.Slots,
                        this.Shell.Bank.Slots);
                }
                else
                {
                    content = InventoryFileIO.WriteText(
                        this.BuildInventoryEntries(), GameModules.Current.DisplayName);
                }

                File.WriteAllText(fileName, content, new UTF8Encoding(false));
                succeeded = true;
            })
                .Rescue().Execute(
                    x => new ThemedMessageBoxResult($"Failed to export: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (succeeded == true)
            {
                var skippedPreserved =
                    this.Shell.Backpack.CustomPreservedSlots.Count +
                    this.Shell.Bank.CustomPreservedSlots.Count;
                var skipNote = skippedPreserved > 0
                    ? $" {skippedPreserved} custom/modded slot(s) were left out of the export — Safe Load keeps them in your save, but they can't be written to an inventory file."
                    : string.Empty;

                yield return
                    new ThemedMessageBoxResult(
                        $"Exported {backpackCount - this.Shell.Backpack.CustomPreservedSlots.Count} backpack and {bankCount - this.Shell.Bank.CustomPreservedSlots.Count} bank slots to {fileName}.{skipNote}")
                        .WithButton(MessageBoxButton.OK)
                        .WithIcon(MessageBoxImage.Information);
            }
        }

        private List<InventoryFileIO.Entry> BuildInventoryEntries()
        {
            var sources = new List<InventoryFileIO.SlotSource>();
            foreach (var viewModel in this.Shell.Backpack.Slots)
            {
                // Safe Load (2026-12-02): preserved custom/modded
                // slots have no decodable model to export; they
                // stay in the save and are left out of the export
                // (the export dialog reports the skip).
                if (viewModel is CustomPreservedSlotViewModel)
                {
                    continue;
                }

                sources.Add(new InventoryFileIO.SlotSource
                {
                    Slot = viewModel.BackpackSlot,
                    DisplayName = viewModel.DisplayName,
                    IsBank = false,
                });
            }
            foreach (var viewModel in this.Shell.Bank.Slots)
            {
                if (viewModel is CustomPreservedSlotViewModel)
                {
                    continue;
                }

                sources.Add(new InventoryFileIO.SlotSource
                {
                    Slot = viewModel.BaseSlot,
                    DisplayName = viewModel.DisplayName,
                    IsBank = true,
                });
            }

            var game = GameModules.Current.Kind;
            return InventoryFileIO.BuildEntries(
                sources,
                PickerBuilder.RarityForBalance,
                HybridViewModel.FriendlyPartName,
                grade => SlotDisplay.LevelText(grade, game));
        }

        public IEnumerable<TjResult> DoImportInventory()
        {
            string fileName = null;

            yield return new TjOpenFileResult()
                .FilterFiles(
                    ffc => ffc.AddFilter("txt", "xml", "json")
                              .WithDescription("Inventory Files")
                              .AddFilter("txt")
                              .WithDescription("Text Files")
                              .AddFilter("xml")
                              .WithDescription("XML Files")
                              .AddFilter("json")
                              .WithDescription("JSON Files")
                              .AddAllFilesFilter())
                .WithFileDo(s => fileName = s);

            if (fileName == null)
            {
                yield break;
            }

            InventoryFileIO.ImportResult importResult = null;
            JsonImportExport.ImportResult jsonResult = null;
            var format = DetectInventoryFormat(fileName);
            var succeeded = false;

            // Replace vs Append is asked before anything is touched:
            // Yes replaces (the file is the backup), No appends to
            // what is already there, Cancel stops. Append keeps the
            // current slots' unique IDs in the collision set, so an
            // imported slot can never duplicate one in use (#154).
            var append = false;
            var cancelled = false;
            yield return new ThemedMessageBoxResult(
                    "Replace the current backpack and bank with this file's contents?\n\n" +
                    "Yes = replace everything\n" +
                    "No = add the file's items to what is already there\n" +
                    "Cancel = don't import",
                    "Import inventory")
                .WithButton(MessageBoxButton.YesNoCancel)
                .WithIcon(MessageBoxImage.Question)
                .WithDefaultResult(MessageBoxResult.Yes)
                .WithResultDo(result =>
                {
                    append = result == MessageBoxResult.No;
                    cancelled = result != MessageBoxResult.Yes && result != MessageBoxResult.No;
                });

            if (cancelled == true)
            {
                yield break;
            }

            yield return new TjDelegateResult(() =>
            {
                var content = File.ReadAllText(fileName, new UTF8Encoding(false));
                if (format == "unknown")
                {
                    format = SniffInventoryFormat(content);
                }

                IEnumerable<int> existingIds = null;
                if (append == true)
                {
                    existingIds = this.Shell.Backpack.Slots
                        .Select(vm => vm.BackpackSlot.UniqueId)
                        .Concat(this.Shell.Bank.Slots.Select(vm => vm.BaseSlot.UniqueId))
                        .ToList();
                }

                if (format == "json")
                {
                    jsonResult = JsonImportExport.ImportFromJson(content, existingIds);
                }
                else if (format == "xml")
                {
                    importResult = InventoryFileIO.DecodeEntries(
                        InventoryFileIO.ParseXml(content), existingIds);
                }
                else
                {
                    importResult = InventoryFileIO.DecodeEntries(
                        InventoryFileIO.ParseText(content), existingIds);
                }
                succeeded = true;
            })
                .Rescue<JsonImportException>().Execute(
                    x => new ThemedMessageBoxResult($"Failed to import: {x.Message}", "Error")
                             .WithIcon(MessageBoxImage.Error).AsCoroutine())
                .Rescue().Execute(
                    x =>
                    new ThemedMessageBoxResult(
                        FriendlyError.LoggedMessage("open that save", x, (message, error) => ErrorLog.Log(message, error)),
                        "Could Not Open Save")
                        .WithIcon(MessageBoxImage.Error).AsCoroutine());

            if (succeeded == false || (importResult == null && jsonResult == null))
            {
                yield break;
            }

            var backpackSlots = jsonResult != null ? jsonResult.BackpackSlots : importResult.BackpackSlots;
            var bankSlots = jsonResult != null ? jsonResult.BankSlots : importResult.BankSlots;
            var skippedCount = jsonResult != null ? jsonResult.SkippedCount : importResult.SkippedCount;
            var levelAdjustedCount = importResult != null ? importResult.LevelAdjustedCount : 0;

            var hybridCount = 0;

            if (append == false)
            {
                this.Shell.Backpack.Slots.Clear();
            }
            foreach (var slot in backpackSlots)
            {
                if (slot is BackpackWeapon weapon)
                {
                    var viewModel = new BackpackWeaponViewModel(weapon);
                    this.Shell.Backpack.Slots.Add(viewModel);
                    if (viewModel.FailsSanityCheck == true)
                    {
                        hybridCount++;
                    }
                }
                else if (slot is BackpackItem item)
                {
                    var viewModel = new BackpackItemViewModel(item);
                    this.Shell.Backpack.Slots.Add(viewModel);
                    if (viewModel.FailsSanityCheck == true)
                    {
                        hybridCount++;
                    }
                }
            }
            if (append == false)
            {
                this.Shell.Backpack.SelectedSlot = this.Shell.Backpack.Slots.FirstOrDefault();
            }

            if (append == false)
            {
                this.Shell.Bank.Slots.Clear();
            }
            foreach (var slot in bankSlots)
            {
                if (slot is BaseWeapon weapon)
                {
                    var viewModel = new BaseWeaponViewModel(weapon);
                    this.Shell.Bank.Slots.Add(viewModel);
                    if (viewModel.FailsSanityCheck == true)
                    {
                        hybridCount++;
                    }
                }
                else if (slot is BaseItem item)
                {
                    var viewModel = new BaseItemViewModel(item);
                    this.Shell.Bank.Slots.Add(viewModel);
                    if (viewModel.FailsSanityCheck == true)
                    {
                        hybridCount++;
                    }
                }
            }
            if (append == false)
            {
                this.Shell.Bank.SelectedSlot = this.Shell.Bank.Slots.FirstOrDefault();
            }

            var summary = new StringBuilder();
            summary.Append(
                $"Imported {backpackSlots.Count} backpack and {bankSlots.Count} bank slots");
            if (skippedCount > 0)
            {
                summary.Append(
                    $" ({skippedCount} {(skippedCount == 1 ? "line" : "lines")} couldn't be read and {(skippedCount == 1 ? "was" : "were")} skipped)");
            }
            summary.Append(append == true
                               ? ". They were added to the current contents."
                               : ". The previous backpack and bank contents were replaced.");
            if (levelAdjustedCount > 0)
            {
                summary.Append(
                    $" {levelAdjustedCount} {(levelAdjustedCount == 1 ? "level was" : "levels were")} clamped to the editor's level ceiling.");
            }
            if (hybridCount > 0)
            {
                summary.Append(
                    $" {hybridCount} imported {(hybridCount == 1 ? "item fails" : "items fail")} the sanity check (hybrids) -- imported and flagged as usual.");
            }

            yield return
                new ThemedMessageBoxResult(summary.ToString())
                    .WithButton(MessageBoxButton.OK)
                    .WithIcon(MessageBoxImage.Information);
        }

        private static string DetectInventoryFormat(string fileName)
        {
            var extension = Path.GetExtension(fileName);
            if (string.Equals(extension, ".xml", StringComparison.OrdinalIgnoreCase) == true)
            {
                return "xml";
            }
            if (string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase) == true)
            {
                return "json";
            }
            if (string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase) == true)
            {
                return "txt";
            }
            return "unknown";
        }

        private static string SniffInventoryFormat(string content)
        {
            var trimmed = (content ?? string.Empty).TrimStart();
            if (trimmed.StartsWith("<", StringComparison.Ordinal) == true)
            {
                return "xml";
            }
            if (trimmed.StartsWith("{", StringComparison.Ordinal) == true)
            {
                return "json";
            }
            return "txt";
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame, Platform platform)
        {
            this.Platform = platform;
            this.SaveGuid = (SystemGuid)saveGame.SaveGuid;
            this.SaveGameId = saveGame.SaveGameId;
        }

        // Closing a save must empty every section, not just
        // null the shell's reference (Terry, 2026-12-03:
        // switching games "closed" the save but every tab
        // still showed its data).
        public void ClearData()
        {
            this.SaveGuid = default(SystemGuid);
            this.SaveGameId = 0;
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
