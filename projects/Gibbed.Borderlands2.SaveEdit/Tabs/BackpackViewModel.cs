ï»¿/* Copyright (c) 2019 Rick (rick 'at' gibbed 'dot' us)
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
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Input;
using Caliburn.Micro;
using Caliburn.Micro.Contrib.Results;
using Gibbed.Borderlands2.FileFormats.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave;
using Gibbed.Gearbox.WPF;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(BackpackViewModel))]
    internal class BackpackViewModel : PropertyChangedBase
    {
        private static readonly DownloadablePackageDefinition[] _DefaultDownloadablePackages;

        // Modified 2026-11-29: aspects offered by the "Sync Parts" dropdown.
        // "All Parts" is the first entry and means every part below.
        private static readonly string[] _SyncPartsAspects = new[]
        {
            "All Parts",
            "Body",
            "Grip",
            "Barrel",
            "Sight",
            "Stock",
            "Elemental",
            "Accessory 1",
            "Accessory 2",
            "Material",
            "Prefix",
            "Title",
        };

        static BackpackViewModel()
        {
            _DefaultDownloadablePackages = new[] { DownloadablePackageDefinition.Default };
        }

        #region Imports
        private CharacterViewModel _Character;
        private BankViewModel _Bank;

        [Import(typeof(CharacterViewModel))]
        public CharacterViewModel Character
        {
            get { return this._Character; }
            set
            {
                this._Character = value;
                this.NotifyOfPropertyChange(nameof(Character));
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
        #endregion

        #region Fields
        private readonly ObservableCollection<IBackpackSlotViewModel> _Slots;

        private readonly List<PackedItemData> _ExpansionItems;

        private readonly List<KeyValuePair<PackedWeaponData, Exception>> _BrokenWeapons;
        private readonly List<KeyValuePair<PackedItemData, Exception>> _BrokenItems;

        private IBackpackSlotViewModel _SelectedSlot;

        private readonly ICommand _NewWeapon;
        private bool _NewWeaponDropDownIsOpen;
        private readonly ICommand _NewItem;
        private bool _NewItemDropDownIsOpen;

        private string _SelectedSyncPartsAspect = "All Parts";
        #endregion

        #region Properties
        public IEnumerable<DownloadablePackageDefinition> DownloadablePackages
        {
            get
            {
                return _DefaultDownloadablePackages.Concat(
                    InfoManager.DownloadableContents.Items
                               .Where(dc => dc.Value.Type == DownloadableContentType.ItemSet &&
                                            dc.Value.Package != null)
                               .Select(dc => dc.Value.Package)
                               .Where(dp => InfoManager.AssetLibraryManager.Sets.Any(s => s.Id == dp.Id) == true)
                               .Distinct()
                               .OrderBy(dp => dp.Id));
            }
        }

        public bool HasDownloadablePackages
        {
            get { return this.DownloadablePackages.Any(); }
        }

        public ObservableCollection<IBackpackSlotViewModel> Slots
        {
            get { return this._Slots; }
        }

        public List<KeyValuePair<PackedWeaponData, Exception>> BrokenWeapons
        {
            get { return this._BrokenWeapons; }
        }

        public List<KeyValuePair<PackedItemData, Exception>> BrokenItems
        {
            get { return this._BrokenItems; }
        }

        public IBackpackSlotViewModel SelectedSlot
        {
            get { return this._SelectedSlot; }
            set
            {
                this._SelectedSlot = value;
                this.NotifyOfPropertyChange(nameof(SelectedSlot));
            }
        }

        public ICommand NewWeapon
        {
            get { return this._NewWeapon; }
        }

        public bool NewWeaponDropDownIsOpen
        {
            get { return this._NewWeaponDropDownIsOpen; }
            set
            {
                this._NewWeaponDropDownIsOpen = value;
                this.NotifyOfPropertyChange(nameof(NewWeaponDropDownIsOpen));
            }
        }

        public ICommand NewItem
        {
            get { return this._NewItem; }
        }

        public bool NewItemDropDownIsOpen
        {
            get { return this._NewItemDropDownIsOpen; }
            set
            {
                this._NewItemDropDownIsOpen = value;
                this.NotifyOfPropertyChange(nameof(NewItemDropDownIsOpen));
            }
        }

        // Modified 2026-11-29: aspects offered by the "Sync Parts" dropdown.
        public IEnumerable<string> SyncPartsAspects
        {
            get { return _SyncPartsAspects; }
        }

        public string SelectedSyncPartsAspect
        {
            get { return this._SelectedSyncPartsAspect; }
            set
            {
                this._SelectedSyncPartsAspect = value;
                this.NotifyOfPropertyChange(nameof(SelectedSyncPartsAspect));
            }
        }
        #endregion

        [ImportingConstructor]
        public BackpackViewModel()
        {
            this._Slots = new ObservableCollection<IBackpackSlotViewModel>();
            this._ExpansionItems = new List<PackedItemData>();
            this._BrokenWeapons = new List<KeyValuePair<PackedWeaponData, Exception>>();
            this._BrokenItems = new List<KeyValuePair<PackedItemData, Exception>>();
            this._NewWeapon = new DelegateCommand<int>(this.DoNewWeapon);
            this._NewItem = new DelegateCommand<int>(this.DoNewItem);
        }

        public void DoNewWeapon(int assetLibrarySetId)
        {
            var weapon = new BackpackWeapon()
            {
                UniqueId = new Random().Next(int.MinValue, int.MaxValue),
                // TODO: check other item unique IDs to prevent rare collisions
                AssetLibrarySetId = assetLibrarySetId,
            };
            var viewModel = new BackpackWeaponViewModel(weapon);
            this.Slots.Add(viewModel);
            this.SelectedSlot = viewModel;
            this.NewWeaponDropDownIsOpen = false;
        }

        public void DoNewItem(int assetLibrarySetId)
        {
            var item = new BackpackItem()
            {
                UniqueId = new Random().Next(int.MinValue, int.MaxValue),
                // TODO: check other item unique IDs to prevent rare collisions
                AssetLibrarySetId = assetLibrarySetId,
            };
            var viewModel = new BackpackItemViewModel(item);
            this.Slots.Add(viewModel);
            this.SelectedSlot = viewModel;
            this.NewItemDropDownIsOpen = false;
        }

        private static readonly Regex _CodeSignature =
            new Regex(@"BL2\((?<data>(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?)\)",
                      RegexOptions.CultureInvariant | RegexOptions.Multiline);

        public IEnumerable<IResult> PasteCode()
        {
            bool containsUnicodeText = false;
            if (MyClipboard.ContainsText(TextDataFormat.Text, out var containsText) != MyClipboard.Result.Success ||
                MyClipboard.ContainsText(TextDataFormat.UnicodeText, out containsUnicodeText) !=
                MyClipboard.Result.Success)
            {
                yield return new MyMessageBox("Clipboard failure.", "Error")
                    .WithIcon(MessageBoxImage.Error);
            }

            if (containsText == false &&
                containsUnicodeText == false)
            {
                yield break;
            }

            var errors = 0;
            var viewModels = new List<IBackpackSlotViewModel>();
            yield return new DelegateResult(
                () =>
                {
                    if (MyClipboard.GetText(out var codes) != MyClipboard.Result.Success)
                    {
                        MessageBox.Show("Clipboard failure.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    // strip whitespace
                    codes = Regex.Replace(codes, @"\s+", "");

                    foreach (var match in _CodeSignature.Matches(codes).Cast<Match>()
                                                        .Where(m => m.Success == true))
                    {
                        var code = match.Groups["data"].Value;

                        IPackableSlot packable;

                        try
                        {
                            var data = Convert.FromBase64String(code);
                            packable = BackpackDataHelper.Decode(data, Platform.PC);
                        }
                        catch (Exception)
                        {
                            errors++;
                            continue;
                        }

                        // TODO: check other item unique IDs to prevent rare collisions
                        packable.UniqueId = new Random().Next(int.MinValue, int.MaxValue);

                        if (packable is BackpackWeapon weapon)
                        {
                            weapon.QuickSlot = QuickWeaponSlot.None;
                            weapon.Mark = PlayerMark.Standard;
                            var viewModel = new BackpackWeaponViewModel(weapon);
                            viewModels.Add(viewModel);
                        }
                        else if (packable is BackpackItem item)
                        {
                            item.Quantity = 1;
                            item.Equipped = false;
                            item.Mark = PlayerMark.Standard;
                            var viewModel = new BackpackItemViewModel(item);
                            viewModels.Add(viewModel);
                        }
                    }
                });

            if (viewModels.Count > 0)
            {
                viewModels.ForEach(vm => this.Slots.Add(vm));
                this.SelectedSlot = viewModels.First();
            }

            if (errors > 0)
            {
                yield return new MyMessageBox($"Failed to load {errors} codes.", "Warning")
                        .WithIcon(MessageBoxImage.Warning);
            }
            else if (viewModels.Count == 0)
            {
                yield return new MyMessageBox("Did not find any codes in clipboard.", "Warning")
                        .WithIcon(MessageBoxImage.Warning);
            }
        }

        public IEnumerable<IResult> CopySelectedSlotCode()
        {
            yield return new DelegateResult(
                () =>
                {
                    if (this.SelectedSlot == null ||
                        this.SelectedSlot.BackpackSlot == null)
                    {
                        if (MyClipboard.SetText("") != MyClipboard.Result.Success)
                        {
                            MessageBox.Show(
                                "Clipboard failure.",
                                "Error",
                                MessageBoxButton.OK,
                                MessageBoxImage.Error);
                        }
                        return;
                    }

                    // just a hack until I add a way to override the unique ID in Encode()
                    var copy = (IPackableSlot)this.SelectedSlot.BackpackSlot.Clone();
                    copy.UniqueId = 0;

                    var data = BackpackDataHelper.Encode(copy, Platform.PC);
                    var sb = new StringBuilder();
                    sb.Append("BL2(");
                    sb.Append(Convert.ToBase64String(data, Base64FormattingOptions.None));
                    sb.Append(")");

                    /*
                    if (MyClipboard.SetText(sb.ToString()) != MyClipboard.Result.Success)
                    {
                        MessageBox.Show("Clipboard failure.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    */

                    var dobj = new DataObject();
                    dobj.SetText(sb.ToString());
                    if (MyClipboard.SetDataObject(dobj, false) != MyClipboard.Result.Success)
                    {
                        MessageBox.Show(
                            "Clipboard failure.",
                            "Error",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                });
        }

        public void DuplicateSelectedSlot()
        {
            if (this.SelectedSlot == null)
            {
                return;
            }

            var copy = (IBackpackSlot)this.SelectedSlot.BackpackSlot.Clone();
            copy.UniqueId = new Random().Next(int.MinValue, int.MaxValue);
            // TODO: check other item unique IDs to prevent rare collisions

            if (copy is BackpackWeapon weapon)
            {
                weapon.QuickSlot = QuickWeaponSlot.None;
                weapon.Mark = PlayerMark.Standard;

                var viewModel = new BackpackWeaponViewModel(weapon);
                this.Slots.Add(viewModel);
                this.SelectedSlot = viewModel;
            }
            else if (copy is BackpackItem item)
            {
                item.Equipped = false;
                item.Mark = PlayerMark.Standard;

                var viewModel = new BackpackItemViewModel(item);
                this.Slots.Add(viewModel);
                this.SelectedSlot = viewModel;
            }
            else
            {
                throw new NotSupportedException();
            }
        }

        public void BankSelectedSlot()
        {
            if (this.SelectedSlot == null)
            {
                return;
            }

            var slot = this.SelectedSlot.BackpackSlot;
            this.Slots.Remove(this.SelectedSlot);

            if (slot is BaseWeapon weapon)
            {
                this.Bank.Slots.Add(new BaseWeaponViewModel(new BaseWeapon(weapon)));
            }
            else if (slot is BaseItem item)
            {
                this.Bank.Slots.Add(new BaseItemViewModel(new BaseItem(item)));
            }
        }

        public void DeleteSelectedSlot()
        {
            if (this.SelectedSlot == null)
            {
                return;
            }

            this.Slots.Remove(this.SelectedSlot);
            this.SelectedSlot = this.Slots.FirstOrDefault();
        }

        public void SyncEquippedLevels()
        {
            foreach (var viewModel in this.Slots)
            {
                if (viewModel is BackpackWeaponViewModel weapon)
                {
                    if (weapon.QuickSlot != QuickWeaponSlot.None &&
                        (weapon.ManufacturerGradeIndex + weapon.GameStage) >= 2)
                    {
                        weapon.ManufacturerGradeIndex = this.Character.SyncLevel;
                        weapon.GameStage = this.Character.SyncLevel;
                    }
                }
                else if (viewModel is BackpackItemViewModel item)
                {
                    if (item.Equipped == true &&
                        (item.ManufacturerGradeIndex + item.GameStage) >= 2)
                    {
                        item.ManufacturerGradeIndex = this.Character.SyncLevel;
                        item.GameStage = this.Character.SyncLevel;
                    }
                }
                else
                {
                    throw new NotSupportedException();
                }
            }
        }

        public void SyncAllLevels()
        {
            foreach (var viewModel in this.Slots)
            {
                if (viewModel is BackpackWeaponViewModel weapon)
                {
                    if ((weapon.ManufacturerGradeIndex + weapon.GameStage) >= 2)
                    {
                        weapon.ManufacturerGradeIndex = this.Character.SyncLevel;
                        weapon.GameStage = this.Character.SyncLevel;
                    }
                }
                else if (viewModel is BackpackItemViewModel item)
                {
                    if ((item.ManufacturerGradeIndex + item.GameStage) >= 2)
                    {
                        item.ManufacturerGradeIndex = this.Character.SyncLevel;
                        item.GameStage = this.Character.SyncLevel;
                    }
                }
                else
                {
                    throw new NotSupportedException();
                }
            }
        }

        // Modified 2026-11-29: added Sync Parts feature.
        // Copies the selected weapon's parts onto every other weapon in
        // the backpack, for the aspect chosen in the dropdown ("All Parts"
        // copies every part). Items are skipped; only weapons have parts.
        // Fixed 2026-11-29: the first version silently did nothing when
        // no weapon was selected (or an item was selected) and gave no
        // feedback at all, so a dead click looked identical to a working
        // one. Now it falls back to the first weapon in the backpack as
        // the source, and always pops up a message saying what happened.
        public void SyncPartsFromSelectedSlot()
        {
            var source = this.SelectedSlot as BackpackWeaponViewModel;
            if (source == null)
            {
                source = this.Slots.OfType<BackpackWeaponViewModel>().FirstOrDefault();
            }

            if (source == null)
            {
                MessageBox.Show(
                    "There are no weapons in the backpack to sync parts from.",
                    "Sync Parts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var aspects = this.SelectedSyncPartsAspect == "All Parts"
                ? _SyncPartsAspects.Skip(1)
                : new[] { this.SelectedSyncPartsAspect };

            var synced = 0;
            foreach (var viewModel in this.Slots)
            {
                var target = viewModel as BackpackWeaponViewModel;
                if (target == null ||
                    ReferenceEquals(target, source) == true)
                {
                    continue;
                }

                foreach (var aspect in aspects)
                {
                    SyncPart(source, target, aspect);
                }

                synced++;
            }

            if (synced == 0)
            {
                MessageBox.Show(
                    "There are no other weapons in the backpack to sync parts to.",
                    "Sync Parts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(
                    string.Format(
                        "Synced {0} to {1} other weapon{2}.",
                        this.SelectedSyncPartsAspect,
                        synced,
                        synced == 1 ? string.Empty : "s"),
                    "Sync Parts",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        private static void SyncPart(BackpackWeaponViewModel source, BackpackWeaponViewModel target, string aspect)
        {
            // A part is only copied when it appears in the target weapon's
            // own part list (built from its balance). That is the same list
            // the editor shows in the part dropdowns, so a part that does
            // not fit the target weapon is skipped instead of breaking
            // the save.
            switch (aspect)
            {
                case "Body":
                    if (target.BodyPartAssets.Contains(source.BodyPart) == true)
                    {
                        target.BodyPart = source.BodyPart;
                    }
                    break;
                case "Grip":
                    if (target.GripPartAssets.Contains(source.GripPart) == true)
                    {
                        target.GripPart = source.GripPart;
                    }
                    break;
                case "Barrel":
                    if (target.BarrelPartAssets.Contains(source.BarrelPart) == true)
                    {
                        target.BarrelPart = source.BarrelPart;
                    }
                    break;
                case "Sight":
                    if (target.SightPartAssets.Contains(source.SightPart) == true)
                    {
                        target.SightPart = source.SightPart;
                    }
                    break;
                case "Stock":
                    if (target.StockPartAssets.Contains(source.StockPart) == true)
                    {
                        target.StockPart = source.StockPart;
                    }
                    break;
                case "Elemental":
                    if (target.ElementalPartAssets.Contains(source.ElementalPart) == true)
                    {
                        target.ElementalPart = source.ElementalPart;
                    }
                    break;
                case "Accessory 1":
                    if (target.Accessory1PartAssets.Contains(source.Accessory1Part) == true)
                    {
                        target.Accessory1Part = source.Accessory1Part;
                    }
                    break;
                case "Accessory 2":
                    if (target.Accessory2PartAssets.Contains(source.Accessory2Part) == true)
                    {
                        target.Accessory2Part = source.Accessory2Part;
                    }
                    break;
                case "Material":
                    if (target.MaterialPartAssets.Contains(source.MaterialPart) == true)
                    {
                        target.MaterialPart = source.MaterialPart;
                    }
                    break;
                case "Prefix":
                    // Prefix and title have no per-balance part list in the
                    // editor (they are free-form, validated only as known
                    // weapon-part assets), so they are always copied.
                    target.PrefixPart = source.PrefixPart;
                    break;
                case "Title":
                    target.TitlePart = source.TitlePart;
                    break;
            }
        }

        public void ImportData(WillowTwoPlayerSaveGame saveGame, Platform platform)
        {
            this.Slots.Clear();

            this._BrokenWeapons.Clear();
            foreach (var packedWeapon in saveGame.PackedWeaponData)
            {
                BackpackWeapon weapon;
                try
                {
                    weapon = (BackpackWeapon)BackpackDataHelper.Decode(packedWeapon.InventorySerialNumber, platform);
                }
                catch (Exception e)
                {
                    this._BrokenWeapons.Add(new KeyValuePair<PackedWeaponData, Exception>(packedWeapon, e));
                    continue;
                }

                var test = BackpackDataHelper.Encode(weapon, platform);
                if (packedWeapon.InventorySerialNumber.SequenceEqual(test) == false)
                {
                    throw new FormatException("backpack weapon reencode mismatch");
                }

                weapon.QuickSlot = packedWeapon.QuickSlot;
                weapon.Mark = packedWeapon.Mark;

                var viewModel = new BackpackWeaponViewModel(weapon);
                this.Slots.Add(viewModel);
            }

            this._ExpansionItems.Clear();
            this._BrokenItems.Clear();
            foreach (var packedItem in saveGame.PackedItemData)
            {
                if (packedItem.Quantity < 0)
                {
                    this._ExpansionItems.Add(packedItem);
                    continue;
                }

                BackpackItem item;
                try
                {
                    item = (BackpackItem)BackpackDataHelper.Decode(packedItem.InventorySerialNumber, platform);
                }
                catch (Exception e)
                {
                    this._BrokenItems.Add(new KeyValuePair<PackedItemData, Exception>(packedItem, e));
                    continue;
                }

                var test = BackpackDataHelper.Encode(item, platform);
                if (packedItem.InventorySerialNumber.SequenceEqual(test) == false)
                {
                    throw new FormatException("backpack item reencode mismatch");
                }

                item.Quantity = packedItem.Quantity;
                item.Equipped = packedItem.Equipped;
                item.Mark = (PlayerMark)packedItem.Mark;

                // required since protobuf is no longer doing the validation for us
                if (item.Mark != PlayerMark.Trash &&
                    item.Mark != PlayerMark.Standard &&
                    item.Mark != PlayerMark.Favorite)
                {
                    throw new FormatException("invalid PlayerMark value");
                }

                var viewModel = new BackpackItemViewModel(item);
                this.Slots.Add(viewModel);
            }
        }

        public void ExportData(WillowTwoPlayerSaveGame saveGame, Platform platform)
        {
            saveGame.PackedWeaponData.Clear();
            saveGame.PackedItemData.Clear();

            foreach (var viewModel in this.Slots)
            {
                var slot = viewModel.BackpackSlot;

                if (slot is BackpackWeapon weapon)
                {
                    var data = BackpackDataHelper.Encode(weapon, platform);
                    saveGame.PackedWeaponData.Add(new PackedWeaponData()
                    {
                        InventorySerialNumber = data,
                        QuickSlot = weapon.QuickSlot,
                        Mark = weapon.Mark,
                    });
                }
                else if (slot is BackpackItem item)
                {
                    var data = BackpackDataHelper.Encode(item, platform);
                    saveGame.PackedItemData.Add(new PackedItemData()
                    {
                        InventorySerialNumber = data,
                        Quantity = item.Quantity,
                        Equipped = item.Equipped,
                        Mark = (int)item.Mark,
                    });
                }
                else
                {
                    throw new NotSupportedException();
                }
            }

            this._BrokenWeapons.ForEach(kv => saveGame.PackedWeaponData.Add(kv.Key));
            this._BrokenItems.ForEach(kv => saveGame.PackedItemData.Add(kv.Key));

            foreach (var packedItem in this._ExpansionItems)
            {
                saveGame.PackedItemData.Add(packedItem);
            }
        }
    }
}
