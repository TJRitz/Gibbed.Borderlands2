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
            foreach (var line in Bl1Data.StatCardFor(parts, row.IsWeapon))
            {
                this.StatLines.Add(new GearStatLine
                {
                    Label = line.Label,
                    Value = line.Value,
                    Detail = line.Detail,
                });
            }

            this.StatCardNote =
                "Combined part modifiers. Borderlands 1 keeps base stats in the weapon type, " +
                "so these totals are what the parts add — the in-game card starts from the type's base numbers.";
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
        }

        public void ClearData()
        {
            this._Save = null;
            this.Weapons.Clear();
            this.Items.Clear();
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

        public void AddWeapon()
        {
            var weapon = new Bl1Weapon();
            for (var i = 0; i < weapon.Parts.Length; i++)
            {
                weapon.Parts[i] = DefaultPart(Bl1Data.WeaponSlotNames[i], true);
            }

            weapon.Quality = 0;
            weapon.LevelIndex = 0;
            weapon.AmmoOrQuantity = 0;
            weapon.EquipSlot = 0;
            var row = new Bl1ObjectRow(weapon);
            this.Weapons.Add(row);
            this.SelectedRow = row;
            this.RefreshCounts();
        }

        public void AddItem()
        {
            var item = new Bl1Item();
            for (var i = 0; i < item.Parts.Length; i++)
            {
                item.Parts[i] = DefaultPart(Bl1Data.ItemSlotNames[i], false);
            }

            item.Quality = 0;
            item.LevelIndex = 0;
            item.AmmoOrQuantity = 1;
            item.EquipSlot = 0;
            var row = new Bl1ObjectRow(item);
            this.Items.Add(row);
            this.SelectedRow = row;
            this.RefreshCounts();
        }

        private static string DefaultPart(string slotName, bool isWeapon)
        {
            var pool = Bl1Data.PartsForSlot(slotName, isWeapon);
            return pool.Count > 0 ? pool[0].Path : "None";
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

        public void Refresh()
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
}
