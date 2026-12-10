// Borderlands 1 Inventory panel (BL1 phase 1): weapons and
// items with full part editing against the manifest tables.
// Part pools cross weapon types in BL1 (sample-proven), so
// pickers list the whole slot pool; the object's current part
// is always present even when a table misses it (custom /
// modded parts survive untouched). Warn-only everywhere:
// nothing here blocks a save.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel.Composition;
using System.Linq;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats.WillowOneSave;
using Gibbed.Borderlands2.GameInfo.Bl1;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(Bl1InventoryViewModel))]
    internal class Bl1InventoryViewModel : PropertyChangedBase
    {
        private Bl1SaveGame _Save;
        private Bl1ObjectRow _SelectedRow;
        private string _FilterText = string.Empty;
        private string _CountsText = string.Empty;

        public ObservableCollection<Bl1ObjectRow> Weapons { get; } =
            new ObservableCollection<Bl1ObjectRow>();

        public ObservableCollection<Bl1ObjectRow> Items { get; } =
            new ObservableCollection<Bl1ObjectRow>();

        // Moxxi's Underdome bank (2026-12-05): codec byte-proven
        // on game-written data from both editions; Terry's
        // in-game withdrawal test is the final proof.
        public ObservableCollection<Bl1BankRow> BankRows { get; } =
            new ObservableCollection<Bl1BankRow>();

        private Bl1BankRow _SelectedBankRow;
        private bool _BankAvailable;
        private int _BankSize;

        public ObservableCollection<Bl1SlotEditor> SlotEditors { get; } =
            new ObservableCollection<Bl1SlotEditor>();

        // BL1 stat card (Terry, 2026-12-04): the selected
        // weapon/item's part modifiers combined into one
        // readout, refreshed on selection and on every part,
        // quality or level change.
        public ObservableCollection<GearStatLine> StatLines { get; } =
            new ObservableCollection<GearStatLine>();

        private string _StatCardNote = string.Empty;

        public string StatCardNote
        {
            get { return this._StatCardNote; }
            private set
            {
                this._StatCardNote = value;
                this.NotifyOfPropertyChange(nameof(StatCardNote));
            }
        }

        private Bl1ObjectRow _StatCardRow;

        private void RefreshStatCard()
        {
            if (this._StatCardRow != null)
            {
                this._StatCardRow.PropertyChanged -= this.OnStatCardRowChanged;
                this._StatCardRow = null;
            }

            this.StatLines.Clear();
            var row = this._SelectedRow;
            if (row == null)
            {
                this.StatCardNote = "Select a weapon or item to see its stat card.";
                return;
            }

            this._StatCardRow = row;
            row.PropertyChanged += this.OnStatCardRowChanged;

            var obj = row.Object;
            this.StatLines.Add(new GearStatLine
            {
                Label = "Level requirement",
                Value = obj.LevelRequirement > 0 ? "Level " + obj.LevelRequirement : "None",
                Detail = "from the level index",
            });
            this.StatLines.Add(new GearStatLine
            {
                Label = "Quality",
                Value = obj.Quality.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Detail = "drives the rarity color in game",
            });

            var parts = row.IsWeapon == true
                ? ((Bl1Weapon)obj).Parts
                : ((Bl1Item)obj).Parts;

            // Computed finals from the extracted game formulas
            // (2026-12-06 verification): weapons, shields,
            // grenade mods and command decks compute real card
            // numbers; anything else totals what the parts add.
            var computed = row.IsWeapon == true
                ? Bl1Data.ComputedWeaponCard(parts, obj.Quality, obj.LevelIndex, this.IsEnhanced)
                : Bl1Data.ComputedItemCard(parts, obj.Quality, obj.LevelIndex, this.IsEnhanced);
            var cardLines = computed ?? Bl1Data.StatCardFor(parts, row.IsWeapon);
            foreach (var line in cardLines)
            {
                this.StatLines.Add(new GearStatLine
                {
                    Label = line.Label,
                    Value = line.Value,
                    Detail = line.Detail,
                });
            }

            this.StatCardNote = computed != null
                ? "Computed from the game's own formulas and the parts — verified against the extracted game code."
                : "Totals of what the parts add.";

            this.RefreshGodRoll(row, parts, obj);
        }

        // BL1 God-Roll verdict (1.4.3): scored off the computed
        // card against the best legal build, refreshed with
        // every part change like the BL2/TPS card.
        private Bl1GodRollResult _GodRollResult;
        private string _GodRollCacheKey;

        private bool _ShowGodRoll;

        public bool ShowGodRoll
        {
            get { return this._ShowGodRoll; }
            private set
            {
                if (this._ShowGodRoll != value)
                {
                    this._ShowGodRoll = value;
                    this.NotifyOfPropertyChange(nameof(ShowGodRoll));
                }
            }
        }

        private void RefreshGodRoll(Bl1ObjectRow row, string[] parts, Bl1Object obj)
        {
            try
            {
                var key = string.Join("|", parts) + "#" + obj.Quality + "#" +
                    obj.LevelIndex + "#" + this.IsEnhanced + "#" + row.IsWeapon;
                if (key != this._GodRollCacheKey)
                {
                    this._GodRollCacheKey = key;
                    this._GodRollResult = Bl1GodRoll.Analyze(
                        parts, row.IsWeapon == true, obj.Quality, obj.LevelIndex, this.IsEnhanced);
                }

                var result = this._GodRollResult;
                if (result == null || result.Rated == false)
                {
                    this.ShowGodRoll = false;
                    return;
                }

                this.StatLines.Add(new GearStatLine
                {
                    Label = "God Roll",
                    Value = result.Rating + " — " +
                        result.Percent.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%",
                    Detail = result.Detail,
                });
                this.ShowGodRoll = true;
            }
            catch
            {
                // A rating failure must never take the card down.
                this.ShowGodRoll = false;
            }
        }

        // One click gives the selected gear its best legal
        // parts (1.4.3), same promise as the BL2/TPS button.
        public void ApplyBestLegalBuild()
        {
            var result = this._GodRollResult;
            if (result == null || result.Rated == false || result.BestPaths == null)
            {
                return;
            }

            for (var i = 0; i < result.BestPaths.Length && i < this.SlotEditors.Count; i++)
            {
                if (result.BestPaths[i] != null)
                {
                    this.SlotEditors[i].SelectedPath = result.BestPaths[i];
                }
            }

        }

        private void OnStatCardRowChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            // Quality/level edits change the card's first two
            // lines. A full rebuild is cheap and keeps every
            // line honest; RefreshStatCard re-subscribes
            // itself, and rebuilding raises no row changes, so
            // this cannot recurse.
            this.RefreshStatCard();
        }

        // The weapons and items lists each bind their OWN
        // selection property. Binding both lists TwoWay to one
        // shared SelectedRow ping-pongs: the list that does not
        // contain the row coerces its selection to null and
        // pushes null back, wiping the other list's pick (and
        // rebuilding the slot editors on every bounce).
        private Bl1ObjectRow _SelectedWeaponRow;
        private Bl1ObjectRow _SelectedItemRow;

        public Bl1ObjectRow SelectedWeaponRow
        {
            get { return this._SelectedWeaponRow; }
            set
            {
                if (this._SelectedWeaponRow == value)
                {
                    return;
                }
                this._SelectedWeaponRow = value;
                if (value != null)
                {
                    this._SelectedItemRow = null;
                    this.NotifyOfPropertyChange(nameof(SelectedItemRow));
                }
                this.NotifyOfPropertyChange(nameof(SelectedWeaponRow));
                this.OnSelectionChanged();
            }
        }

        public Bl1ObjectRow SelectedItemRow
        {
            get { return this._SelectedItemRow; }
            set
            {
                if (this._SelectedItemRow == value)
                {
                    return;
                }
                this._SelectedItemRow = value;
                if (value != null)
                {
                    this._SelectedWeaponRow = null;
                    this.NotifyOfPropertyChange(nameof(SelectedWeaponRow));
                }
                this.NotifyOfPropertyChange(nameof(SelectedItemRow));
                this.OnSelectionChanged();
            }
        }

        public Bl1ObjectRow SelectedRow
        {
            get { return this._SelectedRow; }
            set
            {
                // Programmatic selection (import, add, delete):
                // route through the per-list properties so the
                // lists highlight the right row.
                if (value != null && value.IsWeapon == true)
                {
                    this.SelectedWeaponRow = value;
                }
                else if (value != null)
                {
                    this.SelectedItemRow = value;
                }
                else
                {
                    this.SelectedWeaponRow = null;
                    this.SelectedItemRow = null;
                    this.OnSelectionChanged();
                }
            }
        }

        private void OnSelectionChanged()
        {
            this._SelectedRow = this._SelectedWeaponRow ?? this._SelectedItemRow;
            this.NotifyOfPropertyChange(nameof(SelectedRow));
            this.NotifyOfPropertyChange(nameof(HasSelection));
            this.NotifyOfPropertyChange(nameof(SelectedTitle));
            this.NotifyOfPropertyChange(nameof(SelectedIsWeapon));
            this.NotifyOfPropertyChange(nameof(AmmoLabel));
            this.RebuildSlotEditors();
            this.RefreshStatCard();
        }

        public bool HasSelection
        {
            get { return this._SelectedRow != null; }
        }

        public bool SelectedIsWeapon
        {
            get { return this._SelectedRow != null && this._SelectedRow.IsWeapon == true; }
        }

        public string SelectedTitle
        {
            get
            {
                return this._SelectedRow == null
                    ? "Select a weapon or item"
                    : this._SelectedRow.DisplayName + " — " + this._SelectedRow.ManufacturerName;
            }
        }

        public string AmmoLabel
        {
            get { return this.SelectedIsWeapon == true ? "Ammo" : "Quantity"; }
        }

        public bool IsEnhanced
        {
            get { return this._Save != null && this._Save.IsEnhanced == true; }
        }

        public string FilterText
        {
            get { return this._FilterText; }
            set
            {
                this._FilterText = value;
                this.NotifyOfPropertyChange(nameof(FilterText));
                this.RefreshCounts();
            }
        }

        public string CountsText
        {
            get { return this._CountsText; }
            private set { if (this._CountsText != value) { this._CountsText = value; this.NotifyOfPropertyChange(nameof(CountsText)); } }
        }

        public IEnumerable<Bl1ObjectRow> VisibleWeapons
        {
            get { return this.Weapons.Where(r => r.Matches(this._FilterText)); }
        }

        public IEnumerable<Bl1ObjectRow> VisibleItems
        {
            get { return this.Items.Where(r => r.Matches(this._FilterText)); }
        }


        public Bl1BankRow SelectedBankRow
        {
            get { return this._SelectedBankRow; }

            set
            {
                if (this._SelectedBankRow == value)
                {
                    return;
                }

                this._SelectedBankRow = value;
                this.NotifyOfPropertyChange(nameof(SelectedBankRow));
                this.NotifyOfPropertyChange(nameof(HasBankSelection));
            }
        }

        public bool HasBankSelection
        {
            get { return this._SelectedBankRow != null; }
        }

        public bool BankAvailable
        {
            get { return this._BankAvailable; }
        }

        public string BankNoteText
        {
            get
            {
                if (this._Save == null)
                {
                    return "Open a Borderlands 1 save to see its bank.";
                }

                return this._BankAvailable == true
                    ? "Moxxi's Underdome bank. Move gear between the bank and the backpack, or delete bank entries. Size grows by 3 per SDU in game (12 up to 42); other sizes warn but still save."
                    : "This save's bank could not be read strictly, so its bank contents ride along untouched — nothing here can change them.";
            }
        }

        public int BankSize
        {
            get { return this._BankSize; }

            set
            {
                // Clamp, never wrap: the save field is int32
                // (see Bl1Data.ClampCapacity).
                var clamped = Bl1Data.ClampCapacity(value, int.MaxValue);
                if (this._BankSize == clamped)
                {
                    return;
                }

                this._BankSize = clamped;
                this.NotifyOfPropertyChange(nameof(BankSize));
                this.NotifyOfPropertyChange(nameof(BankSizeWarningText));
            }
        }

        public string BankSizeWarningText
        {
            get
            {
                if (this._BankAvailable == false)
                {
                    return string.Empty;
                }

                var warnings = new System.Collections.Generic.List<string>();
                var onLadder = this._BankSize >= 12 && this._BankSize <= 42 && (this._BankSize - 12) % 3 == 0;
                if (onLadder == false)
                {
                    warnings.Add("Bank size " + this._BankSize + " is off the game's ladder (12, 15, ... 42). It will save, but the game may clamp it.");
                }

                if (this.BankRows.Count > this._BankSize)
                {
                    warnings.Add("The bank holds " + this.BankRows.Count + " entries but its size is " + this._BankSize + " — the game may hide or drop the overflow.");
                }

                return string.Join(" ", warnings.ToArray());
            }
        }

        public string BankCountsText
        {
            get
            {
                if (this._BankAvailable == false)
                {
                    return string.Empty;
                }

                var weapons = 0;
                foreach (var row in this.BankRows)
                {
                    if (row.IsWeapon == true)
                    {
                        weapons++;
                    }
                }

                return this.BankRows.Count + " in bank (" + weapons + " weapons, " +
                       (this.BankRows.Count - weapons) + " items) · size " + this._BankSize;
            }
        }

        public void MoveSelectedToBank()
        {
            if (this._SelectedRow == null || this._BankAvailable == false)
            {
                return;
            }

            var entry = this._SelectedRow.IsWeapon == true
                ? Bl1BankEntry.FromWeapon((Bl1Weapon)this._SelectedRow.Object)
                : Bl1BankEntry.FromItem((Bl1Item)this._SelectedRow.Object);
            var row = new Bl1BankRow(entry);
            this.BankRows.Add(row);
            if (this._SelectedRow.IsWeapon == true)
            {
                this.Weapons.Remove(this._SelectedRow);
            }
            else
            {
                this.Items.Remove(this._SelectedRow);
            }

            this.SelectedRow = this.Weapons.FirstOrDefault() ?? this.Items.FirstOrDefault();
            this.SelectedBankRow = row;
            this.RefreshBankNotes();
            this.RefreshCounts();
        }

        public void MoveSelectedFromBank()
        {
            if (this._SelectedBankRow == null)
            {
                return;
            }

            var entry = this._SelectedBankRow.Entry;
            Bl1ObjectRow row;
            if (entry.IsWeapon == true)
            {
                row = new Bl1ObjectRow(entry.ToWeapon());
                this.Weapons.Add(row);
            }
            else
            {
                row = new Bl1ObjectRow(entry.ToItem());
                this.Items.Add(row);
            }

            this.BankRows.Remove(this._SelectedBankRow);
            this.SelectedBankRow = this.BankRows.FirstOrDefault();
            this.SelectedRow = row;
            this.RefreshBankNotes();
            this.RefreshCounts();
        }

        public void DeleteBankSelected()
        {
            if (this._SelectedBankRow == null)
            {
                return;
            }

            this.BankRows.Remove(this._SelectedBankRow);
            this.SelectedBankRow = this.BankRows.FirstOrDefault();
            this.RefreshBankNotes();
        }

        private void RefreshBankNotes()
        {
            this.NotifyOfPropertyChange(nameof(BankNoteText));
            this.NotifyOfPropertyChange(nameof(BankSizeWarningText));
            this.NotifyOfPropertyChange(nameof(BankCountsText));
        }

        private void ImportBank(Bl1SaveGame save)
        {
            this.BankRows.Clear();
            this._SelectedBankRow = null;
            this._BankAvailable = false;
            this._BankSize = 0;
            foreach (var section in save.DlcSections)
            {
                if (section.Id != Bl1DlcSection.BankSectionId)
                {
                    continue;
                }

                this._BankSize = section.BankSize;
                if (section.BankEntries != null)
                {
                    this._BankAvailable = true;
                    foreach (var entry in section.BankEntries)
                    {
                        this.BankRows.Add(new Bl1BankRow(entry));
                    }
                }

                break;
            }

            this._SelectedBankRow = this.BankRows.FirstOrDefault();
            this.NotifyOfPropertyChange(nameof(BankAvailable));
            this.NotifyOfPropertyChange(nameof(BankSize));
            this.NotifyOfPropertyChange(nameof(SelectedBankRow));
            this.NotifyOfPropertyChange(nameof(HasBankSelection));
            this.RefreshBankNotes();
        }

        private void ExportBank(Bl1SaveGame save)
        {
            if (this._BankAvailable == false)
            {
                // Unreadable bank: leave the section's raw bytes
                // exactly as loaded.
                return;
            }

            foreach (var section in save.DlcSections)
            {
                if (section.Id != Bl1DlcSection.BankSectionId)
                {
                    continue;
                }

                section.BankSize = this._BankSize;
                section.BankEntries = new System.Collections.Generic.List<Bl1BankEntry>();
                foreach (var row in this.BankRows)
                {
                    section.BankEntries.Add(row.Entry);
                }

                section.BankEntryCount = section.BankEntries.Count;
                break;
            }
        }

        public void ImportData(Bl1SaveGame save)
        {
            this._Save = save;
            this.Weapons.Clear();
            this.Items.Clear();
            foreach (var weapon in save.Weapons)
            {
                this.Weapons.Add(new Bl1ObjectRow(weapon));
            }

            foreach (var item in save.Items)
            {
                this.Items.Add(new Bl1ObjectRow(item));
            }

            this.ImportBank(save);
            this.PickerLevel = save.Level;
            this.SelectedRow = this.Weapons.FirstOrDefault() ?? this.Items.FirstOrDefault();
            this.NotifyOfPropertyChange(nameof(IsEnhanced));
            this.RefreshCounts();
        }

        public void ExportData(Bl1SaveGame save)
        {
            save.Weapons.Clear();
            save.Items.Clear();
            foreach (var row in this.Weapons)
            {
                save.Weapons.Add((Bl1Weapon)row.Object);
            }

            foreach (var row in this.Items)
            {
                save.Items.Add((Bl1Item)row.Object);
            }

            this.ExportBank(save);
        }

        public void ClearData()
        {
            this._Save = null;
            this.Weapons.Clear();
            this.Items.Clear();
            this.BankRows.Clear();
            this._SelectedBankRow = null;
            this._BankAvailable = false;
            this._BankSize = 0;
            this.NotifyOfPropertyChange(nameof(BankAvailable));
            this.NotifyOfPropertyChange(nameof(BankSize));
            this.NotifyOfPropertyChange(nameof(SelectedBankRow));
            this.NotifyOfPropertyChange(nameof(HasBankSelection));
            this.RefreshBankNotes();
            this.SlotEditors.Clear();
            this.SelectedRow = null;
            this.CountsText = string.Empty;
            this.NotifyOfPropertyChange(nameof(IsEnhanced));
        }

        private void RebuildSlotEditors()
        {
            this.SlotEditors.Clear();
            if (this._SelectedRow == null)
            {
                return;
            }

            var names = this._SelectedRow.IsWeapon == true
                ? Bl1Data.WeaponSlotNames
                : Bl1Data.ItemSlotNames;
            var parts = this._SelectedRow.IsWeapon == true
                ? ((Bl1Weapon)this._SelectedRow.Object).Parts
                : ((Bl1Item)this._SelectedRow.Object).Parts;
            for (var i = 0; i < names.Length; i++)
            {
                this.SlotEditors.Add(new Bl1SlotEditor(
                    names[i], i, parts[i], this._SelectedRow.IsWeapon, this.OnPartChanged));
            }
        }

        private void OnPartChanged(int slotIndex, string path)
        {
            if (this._SelectedRow == null)
            {
                return;
            }

            if (this._SelectedRow.IsWeapon == true)
            {
                ((Bl1Weapon)this._SelectedRow.Object).Parts[slotIndex] = path;
            }
            else
            {
                ((Bl1Item)this._SelectedRow.Object).Parts[slotIndex] = path;
            }

            this._SelectedRow.Refresh();
            this.NotifyOfPropertyChange(nameof(SelectedTitle));
            this.RefreshStatCard();
        }

        // Parts Guide (2026-12-06): BL1 catalog in the same
        // window; apply maps the catalog slot name to the
        // slot index and lands through OnPartChanged, then
        // rebuilds the slot editors so dropdowns show it.
        public void OpenPartsGuide()
        {
            var isWeapon = this._SelectedRow == null || this._SelectedRow.IsWeapon;
            var viewModel = new PartsGuideViewModel(
                "BL1", isWeapon == true ? "weapon" : "item",
                null, null, isWeapon == true ? "Barrel" : "Body",
                this.ApplyGuidePart);
            var window = new PartsGuideWindow(viewModel)
            {
                Owner = System.Windows.Application.Current.MainWindow,
            };
            window.Show();
        }

        private void ApplyGuidePart(string slot, string path)
        {
            if (this._SelectedRow == null)
            {
                return;
            }
            var names = this._SelectedRow.IsWeapon == true
                ? Bl1Data.WeaponSlotNames
                : Bl1Data.ItemSlotNames;
            for (var i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], slot, StringComparison.OrdinalIgnoreCase) == true)
                {
                    this.OnPartChanged(i, path);
                    this.RebuildSlotEditors();
                    return;
                }
            }
        }

        public void DuplicateSelected()
        {
            if (this._SelectedRow == null)
            {
                return;
            }

            var copy = this._SelectedRow.CloneObject();
            var row = new Bl1ObjectRow(copy);
            if (row.IsWeapon == true)
            {
                this.Weapons.Add(row);
            }
            else
            {
                this.Items.Add(row);
            }

            this.SelectedRow = row;
            this.RefreshCounts();
        }

        public void DeleteSelected()
        {
            if (this._SelectedRow == null)
            {
                return;
            }

            var row = this._SelectedRow;
            if (row.IsWeapon == true)
            {
                this.Weapons.Remove(row);
            }
            else
            {
                this.Items.Remove(row);
            }

            this.SelectedRow = this.Weapons.FirstOrDefault() ?? this.Items.FirstOrDefault();
            this.RefreshCounts();
        }

        // ---- Add Weapon / Add Item picker (1.4.0) ----
        // The old buttons built a blank template from the first
        // part in every pool. They now open the real picker:
        // pick a type (or a unique by name), a manufacturer, a
        // rarity and a level, and the gear is built legitimate
        // from the manifest pools — every part stays changeable
        // afterwards in the slot editors below.

        private bool _PickerIsWeapon = true;
        private Bl1PickerEntryRow _SelectedPickerEntryRow;
        private Bl1PartEntry _SelectedPickerManufacturer;
        private int _PickerQuality;
        private int _PickerLevel = 1;
        private string _PickerStatusText = string.Empty;
        private List<Bl1PickerDlcGroup> _PickerWeaponDlcGroups;
        private List<Bl1PickerDlcGroup> _PickerItemDlcGroups;

        public bool PickerIsWeapon
        {
            get { return this._PickerIsWeapon; }

            set
            {
                if (this._PickerIsWeapon == value)
                {
                    return;
                }

                this._PickerIsWeapon = value;
                this.NotifyOfPropertyChange(nameof(PickerIsWeapon));
                this.NotifyOfPropertyChange(nameof(PickerDlcGroups));
                this.NotifyOfPropertyChange(nameof(PickerManufacturers));
                this.SelectDefaultPickerEntry();
            }
        }

        // DLC-first grouping (1.4.3, Terry: like BL2's New
        // Weapon picker — pick a DLC, see that DLC's gear).
        // Weapon-type groups live inside each DLC group.
        public List<Bl1PickerDlcGroup> PickerDlcGroups
        {
            get { return this._PickerIsWeapon == true ? this.PickerWeaponDlcGroups : this.PickerItemDlcGroups; }
        }

        private List<Bl1PickerDlcGroup> PickerWeaponDlcGroups
        {
            get
            {
                if (this._PickerWeaponDlcGroups == null)
                {
                    this._PickerWeaponDlcGroups = BuildPickerDlcGroups(Bl1PickerBuilder.GetWeaponEntries());
                }

                return this._PickerWeaponDlcGroups;
            }
        }

        private List<Bl1PickerDlcGroup> PickerItemDlcGroups
        {
            get
            {
                if (this._PickerItemDlcGroups == null)
                {
                    this._PickerItemDlcGroups = BuildPickerDlcGroups(Bl1PickerBuilder.GetItemEntries());
                }

                return this._PickerItemDlcGroups;
            }
        }

        private static List<Bl1PickerDlcGroup> BuildPickerDlcGroups(List<Bl1PickerBuilder.PickerEntry> entries)
        {
            var dlcGroups = new List<Bl1PickerDlcGroup>();
            foreach (var entry in entries)
            {
                var dlcGroup = dlcGroups.FirstOrDefault(g => g.Name == entry.Dlc);
                if (dlcGroup == null)
                {
                    dlcGroup = new Bl1PickerDlcGroup
                    {
                        Name = entry.Dlc,
                        Order = entry.DlcOrder,
                    };
                    dlcGroups.Add(dlcGroup);
                }

                var group = dlcGroup.TypeGroups.FirstOrDefault(g => g.Name == entry.Group);
                if (group == null)
                {
                    group = new Bl1PickerGroup { Name = entry.Group };
                    dlcGroup.TypeGroups.Add(group);
                }

                group.Entries.Add(new Bl1PickerEntryRow(entry));
            }

            return dlcGroups;
        }

        public Bl1PickerEntryRow SelectedPickerEntryRow
        {
            get { return this._SelectedPickerEntryRow; }

            set
            {
                if (this._SelectedPickerEntryRow == value)
                {
                    return;
                }

                if (this._SelectedPickerEntryRow != null)
                {
                    this._SelectedPickerEntryRow.IsSelected = false;
                }

                this._SelectedPickerEntryRow = value;
                if (value != null)
                {
                    value.IsSelected = true;
                }

                this.NotifyOfPropertyChange(nameof(SelectedPickerEntryRow));
                this.ApplyDefaultManufacturer();
            }
        }

        public List<Bl1PartEntry> PickerManufacturers
        {
            get { return Bl1Data.PartsForSlot("Manufacturer", this._PickerIsWeapon); }
        }

        public Bl1PartEntry SelectedPickerManufacturer
        {
            get { return this._SelectedPickerManufacturer; }

            set
            {
                if (this._SelectedPickerManufacturer == value)
                {
                    return;
                }

                this._SelectedPickerManufacturer = value;
                this.NotifyOfPropertyChange(nameof(SelectedPickerManufacturer));
            }
        }

        public string[] PickerQualities
        {
            get { return new[] { "White", "Green", "Blue", "Purple", "Orange", "Pearlescent" }; }
        }

        public int PickerQuality
        {
            get { return this._PickerQuality; }

            set
            {
                if (this._PickerQuality == value)
                {
                    return;
                }

                this._PickerQuality = value;
                this.NotifyOfPropertyChange(nameof(PickerQuality));
            }
        }

        public int PickerLevel
        {
            get { return this._PickerLevel; }

            set
            {
                if (this._PickerLevel == value)
                {
                    return;
                }

                this._PickerLevel = value;
                this.NotifyOfPropertyChange(nameof(PickerLevel));
            }
        }

        public string PickerStatusText
        {
            get { return this._PickerStatusText; }

            set
            {
                if (this._PickerStatusText == value)
                {
                    return;
                }

                this._PickerStatusText = value;
                this.NotifyOfPropertyChange(nameof(PickerStatusText));
            }
        }

        private void SelectDefaultPickerEntry()
        {
            var first = this.PickerDlcGroups
                .SelectMany(d => d.TypeGroups)
                .SelectMany(g => g.Entries)
                .FirstOrDefault();
            this.SelectedPickerEntryRow = first;
        }

        private void ApplyDefaultManufacturer()
        {
            var row = this._SelectedPickerEntryRow;
            if (row == null)
            {
                return;
            }

            string manufacturerPath = null;
            if (row.Entry.IsWeapon == true)
            {
                var family = row.Entry.TypePath.Split('.')[0];
                const string prefix = "gd_weap_";
                if (family.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true)
                {
                    family = family.Substring(prefix.Length);
                }

                manufacturerPath = Bl1PickerBuilder.DefaultManufacturerForFamily(family, true);
            }

            var manufacturers = this.PickerManufacturers;
            this.SelectedPickerManufacturer =
                manufacturers.FirstOrDefault(m => m.Path == manufacturerPath) ??
                manufacturers.FirstOrDefault();
        }

        // 1.4.3 (Terry): the picker used to live in an
        // "Add Weapon Or Item" expander under the toolbar — a
        // second add route doing the toolbar buttons' job and
        // pushing his gear down the page. The expander is gone;
        // the toolbar buttons open the picker as a dialog, the
        // way BL2's New Weapon flow opens its picker.
        public void AddWeapon()
        {
            this.PickerIsWeapon = true;
            if (this._SelectedPickerEntryRow == null)
            {
                this.SelectDefaultPickerEntry();
            }

            this.PickerStatusText = "Pick a DLC, then a weapon type, then Add To Backpack.";
            this.ShowPickerDialog();
        }

        public void AddItem()
        {
            this.PickerIsWeapon = false;
            if (this._SelectedPickerEntryRow == null || this._SelectedPickerEntryRow.Entry.IsWeapon == true)
            {
                this.SelectDefaultPickerEntry();
            }

            this.PickerStatusText = "Pick a DLC, then an item type, then Add To Backpack.";
            this.ShowPickerDialog();
        }

        private void ShowPickerDialog()
        {
            var window = new Bl1PickerWindow(this)
            {
                Owner = System.Windows.Application.Current.MainWindow,
            };
            window.ShowDialog();
        }

        // Returns true when gear was added (the dialog closes);
        // false keeps the dialog open with the reason showing.
        public bool AddFromPicker()
        {
            var row = this._SelectedPickerEntryRow;
            var manufacturer = this._SelectedPickerManufacturer;
            if (row == null || manufacturer == null)
            {
                this.PickerStatusText = "Pick a type and a manufacturer first.";
                return false;
            }

            if (row.Entry.IsWeapon == true)
            {
                var weapon = Bl1PickerBuilder.BuildWeapon(
                    row.Entry, manufacturer.Path, this._PickerQuality, this._PickerLevel);
                var weaponRow = new Bl1ObjectRow(weapon);
                this.Weapons.Add(weaponRow);
                this.SelectedRow = weaponRow;
                this.PickerStatusText = "Added " + weaponRow.DisplayName + " to the backpack. " +
                    "Every part can still be changed in the slot editors.";
            }
            else
            {
                var item = Bl1PickerBuilder.BuildItem(
                    row.Entry, manufacturer.Path, this._PickerQuality, this._PickerLevel);
                var itemRow = new Bl1ObjectRow(item);
                this.Items.Add(itemRow);
                this.SelectedRow = itemRow;
                this.PickerStatusText = "Added " + itemRow.DisplayName + " to the backpack. " +
                    "Every part can still be changed in the slot editors.";
            }

            this.RefreshCounts();
            return true;
        }

        private void RefreshCounts()
        {
            this.NotifyOfPropertyChange(nameof(VisibleWeapons));
            this.NotifyOfPropertyChange(nameof(VisibleItems));
            if (this._Save == null)
            {
                this.CountsText = string.Empty;
                return;
            }

            var carried = this.Weapons.Count(r => r.Object.EquipSlot == 0) +
                          this.Items.Count(r => r.Object.EquipSlot == 0);
            var text = this.Weapons.Count + " weapons · " + this.Items.Count + " items · " +
                       carried + " in backpack (size " + this._Save.BackpackSize + ")";
            if (carried > this._Save.BackpackSize)
            {
                text += " — over backpack size; the game tolerates it, but new pickups may refuse until you make room";
            }

            this.CountsText = text;
        }
    }


    internal class Bl1BankRow : PropertyChangedBase
    {
        public Bl1BankRow(Bl1BankEntry entry)
        {
            this.Entry = entry;
        }

        public Bl1BankEntry Entry { get; }

        public bool IsWeapon
        {
            get { return this.Entry.IsWeapon; }
        }

        public string DisplayName
        {
            get
            {
                if (this.Entry.IsWeapon == true)
                {
                    var weapon = this.Entry.ToWeapon();
                    return Bl1Data.ObjectDisplayName(weapon.Prefix, weapon.Title, weapon.Type);
                }

                var item = this.Entry.ToItem();
                return Bl1Data.ObjectDisplayName(item.Prefix, item.Title, item.Type);
            }
        }

        public string DetailText
        {
            get
            {
                var requirement = this.Entry.LevelRequirement;
                var level = requirement > 0 ? "Lv " + requirement : "no level req";
                var kind = this.Entry.IsWeapon == true ? "weapon" : "item";
                var flags = string.Empty;
                if (this.Entry.Junk != 0)
                {
                    flags += " · junk";
                }

                if (this.Entry.Locked != 0)
                {
                    flags += " · favorite";
                }

                return kind + " · " + level + " · quality " + this.Entry.Quality + flags;
            }
        }
    }

    internal class Bl1ObjectRow : PropertyChangedBase
    {
        public Bl1ObjectRow(Bl1Object obj)
        {
            this.Object = obj;
        }

        public Bl1Object Object { get; }

        public bool IsWeapon
        {
            get { return this.Object is Bl1Weapon; }
        }

        public string DisplayName
        {
            get
            {
                if (this.Object is Bl1Weapon weapon)
                {
                    return Bl1Data.ObjectDisplayName(weapon.Prefix, weapon.Title, weapon.Type);
                }

                var item = (Bl1Item)this.Object;
                return Bl1Data.ObjectDisplayName(item.Prefix, item.Title, item.Type);
            }
        }

        public string ManufacturerName
        {
            get
            {
                var path = this.Object is Bl1Weapon weapon
                    ? weapon.Manufacturer
                    : ((Bl1Item)this.Object).Manufacturer;
                return Bl1Data.ManufacturerDisplayName(path);
            }
        }

        public string DetailText
        {
            get
            {
                var requirement = this.Object.LevelRequirement;
                var level = requirement > 0 ? "Lv " + requirement : "no level req";
                var slot = this.Object.EquipSlot == 0
                    ? "backpack"
                    : this.IsWeapon == true ? "slot " + this.Object.EquipSlot : "equipped";
                var flags = string.Empty;
                if (this.Object.Junk != 0)
                {
                    flags += " · junk";
                }

                if (this.Object.Locked != 0)
                {
                    flags += " · favorite";
                }

                return level + " · quality " + this.Object.Quality + " · " + slot + flags;
            }
        }

        public int Quality
        {
            get { return this.Object.Quality; }
            set { this.Object.Quality = value; this.Refresh(); }
        }

        public int LevelIndex
        {
            get { return this.Object.LevelIndex; }
            set { this.Object.LevelIndex = value; this.Refresh(); }
        }

        public int AmmoOrQuantity
        {
            get { return this.Object.AmmoOrQuantity; }
            set { this.Object.AmmoOrQuantity = value; this.Refresh(); }
        }

        public int EquipSlot
        {
            get { return this.Object.EquipSlot; }
            set { this.Object.EquipSlot = value; this.Refresh(); }
        }

        public bool IsJunk
        {
            get { return this.Object.Junk != 0; }
            set { this.Object.Junk = value == true ? 1 : 0; this.Refresh(); }
        }

        public bool IsFavorite
        {
            get { return this.Object.Locked != 0; }
            set { this.Object.Locked = value == true ? 1 : 0; this.Refresh(); }
        }

        public string LevelRequirementText
        {
            get
            {
                return this.Object.LevelRequirement > 0
                    ? "requires level " + this.Object.LevelRequirement
                    : "no level requirement";
            }
        }

        public bool Matches(string filter)
        {
            if (string.IsNullOrEmpty(filter) == true)
            {
                return true;
            }

            return this.DisplayName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   this.ManufacturerName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public Bl1Object CloneObject()
        {
            Bl1Object copy;
            if (this.Object is Bl1Weapon weapon)
            {
                var clone = new Bl1Weapon();
                Array.Copy(weapon.Parts, clone.Parts, weapon.Parts.Length);
                copy = clone;
            }
            else
            {
                var item = (Bl1Item)this.Object;
                var clone = new Bl1Item();
                Array.Copy(item.Parts, clone.Parts, item.Parts.Length);
                copy = clone;
            }

            copy.AmmoOrQuantity = this.Object.AmmoOrQuantity;
            copy.Quality = this.Object.Quality;
            copy.LevelIndex = this.Object.LevelIndex;
            copy.EquipSlot = 0;
            copy.Junk = this.Object.Junk;
            copy.Locked = this.Object.Locked;
            return copy;
        }

        public new void Refresh()
        {
            this.NotifyOfPropertyChange(nameof(DisplayName));
            this.NotifyOfPropertyChange(nameof(ManufacturerName));
            this.NotifyOfPropertyChange(nameof(DetailText));
            this.NotifyOfPropertyChange(nameof(Quality));
            this.NotifyOfPropertyChange(nameof(LevelIndex));
            this.NotifyOfPropertyChange(nameof(AmmoOrQuantity));
            this.NotifyOfPropertyChange(nameof(EquipSlot));
            this.NotifyOfPropertyChange(nameof(IsJunk));
            this.NotifyOfPropertyChange(nameof(IsFavorite));
            this.NotifyOfPropertyChange(nameof(LevelRequirementText));
        }
    }

    internal class Bl1SlotEditor : PropertyChangedBase
    {
        private readonly Action<int, string> _OnChanged;
        private readonly int _SlotIndex;
        private string _SelectedPath;

        public Bl1SlotEditor(string slotName, int slotIndex, string currentPath, bool isWeapon, Action<int, string> onChanged)
        {
            this.SlotName = slotName;
            this._SlotIndex = slotIndex;
            this._OnChanged = onChanged;

            var pool = new List<Bl1PartEntry>
            {
                new Bl1PartEntry { Path = "None", PartName = "None", DisplayName = "None" },
            };
            pool.AddRange(Bl1Data.PartsForSlot(slotName, isWeapon));
            if (Bl1Data.IsNone(currentPath) == false &&
                pool.Any(p => string.Equals(p.Path, currentPath, StringComparison.OrdinalIgnoreCase)) == false)
            {
                // A part the tables do not know (custom/modded):
                // keep it selectable so it survives untouched.
                pool.Insert(1, new Bl1PartEntry
                {
                    Path = currentPath,
                    PartName = Bl1Data.PrettifyPath(currentPath) + " (not in tables)",
                    DisplayName = Bl1Data.PrettifyPath(currentPath) + " (not in tables)",
                });
            }

            this.Pool = pool;

            // ComboBox value matching is case-sensitive;
            // select the pool's exact casing so a save path
            // written in different case still shows as
            // selected instead of blank.
            var match = pool.FirstOrDefault(p => string.Equals(
                p.Path, currentPath, StringComparison.OrdinalIgnoreCase));
            this._SelectedPath = Bl1Data.IsNone(currentPath) == true
                ? "None"
                : match != null ? match.Path : currentPath;
        }

        public string SlotName { get; }
        public List<Bl1PartEntry> Pool { get; }

        public string SelectedPath
        {
            get { return this._SelectedPath; }
            set
            {
                this._SelectedPath = value;
                this.NotifyOfPropertyChange(nameof(SelectedPath));
                this._OnChanged(this._SlotIndex, value ?? "None");
            }
        }
    }

    internal class Bl1PickerGroup : PropertyChangedBase
    {
        public string Name { get; set; }
        public List<Bl1PickerEntryRow> Entries { get; } = new List<Bl1PickerEntryRow>();

        public string HeaderText
        {
            get { return this.Name + " (" + this.Entries.Count + ")"; }
        }
    }

    // Top level of the BL1 picker (1.4.3): one group per DLC,
    // weapon/item type groups inside it — BL2's picker shape.
    internal class Bl1PickerDlcGroup : PropertyChangedBase
    {
        public string Name { get; set; }
        public int Order { get; set; }
        public List<Bl1PickerGroup> TypeGroups { get; } = new List<Bl1PickerGroup>();

        public string HeaderText
        {
            get
            {
                var count = this.TypeGroups.Sum(g => g.Entries.Count);
                return this.Name + " (" + count + ")";
            }
        }

        // Base Game opens expanded; DLCs start closed.
        public bool StartsExpanded
        {
            get { return this.Order == 0; }
        }
    }

    internal class Bl1PickerEntryRow : PropertyChangedBase
    {
        private bool _IsSelected;

        public Bl1PickerEntryRow(Bl1PickerBuilder.PickerEntry entry)
        {
            this.Entry = entry;
        }

        public Bl1PickerBuilder.PickerEntry Entry { get; }

        public string DisplayName
        {
            get { return this.Entry.DisplayName; }
        }

        public string Detail
        {
            get { return this.Entry.Detail; }
        }

        public bool IsSelected
        {
            get { return this._IsSelected; }

            set
            {
                if (this._IsSelected == value)
                {
                    return;
                }

                this._IsSelected = value;
                this.NotifyOfPropertyChange(nameof(IsSelected));
            }
        }
    }
}
