/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;
using System.Collections.Generic;

namespace TJ.Borderlands.SaveFormats.WillowOne
{
    public enum Bl1InventoryLocation
    {
        Backpack,
        Bank,
    }

    /// <summary>
    /// One bindable inventory slot — the engine-side surface the
    /// BL2-style inventory detail panel binds to (see
    /// engine/spec/BL1-INVENTORY-PARITY.md). A slot wraps either a
    /// backpack object (Bl1Weapon/Bl1Item) or a Moxxi bank entry
    /// (Bl1BankEntry) and presents both in BACKPACK part order, so
    /// one detail view serves backpack and bank alike. The bank's
    /// own part order (manufacturer third) is translated here and
    /// nowhere else.
    ///
    /// Display names, part pools, stat cards, and legality are
    /// game-data concerns and stay in the editor's data layer;
    /// this surface exposes only what the save bytes carry.
    /// </summary>
    public sealed class Bl1InventorySlot
    {
        // Backpack-order slot names. Weapon 14, item 9 — the same
        // order Bl1Weapon.Parts / Bl1Item.Parts use.
        public static readonly string[] WeaponSlotNames =
        {
            "Grade", "Manufacturer", "Type", "Body", "Grip",
            "Magazine", "Barrel", "Sight", "Stock", "Action",
            "Accessory", "Material", "Prefix", "Title",
        };

        public static readonly string[] ItemSlotNames =
        {
            "Grade", "Type", "Body", "Left Side", "Right Side",
            "Material", "Manufacturer", "Prefix", "Title",
        };

        // Backpack-order index -> bank-order index. Weapon: bank
        // swaps Manufacturer/Type (bank[1]=Type, bank[2]=Mfr).
        // Item: bank moves Manufacturer from index 6 to index 2.
        private static readonly int[] WeaponBankIndex =
            { 0, 2, 1, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 };

        private static readonly int[] ItemBankIndex =
            { 0, 1, 3, 4, 5, 6, 2, 7, 8 };

        private readonly Bl1Object _Object;
        private readonly Bl1BankEntry _BankEntry;

        // Set by Bl1Inventory when the slot comes from a
        // WillowOneSaveFile: every mutation marks the file
        // edited, so the preservation writer never swallows a
        // UI edit made through this surface.
        internal Action MutatedCallback;

        internal Bl1InventorySlot(Bl1Object obj)
        {
            this._Object = obj;
            this.Location = Bl1InventoryLocation.Backpack;
        }

        internal Bl1InventorySlot(Bl1BankEntry entry)
        {
            this._BankEntry = entry;
            this.Location = Bl1InventoryLocation.Bank;
        }

        private void NotifyMutated()
        {
            if (this.MutatedCallback != null)
            {
                this.MutatedCallback();
            }
        }

        public Bl1InventoryLocation Location { get; private set; }

        /// <summary>Backpack object, or null for a bank slot.</summary>
        public Bl1Object Object
        {
            get { return this._Object; }
        }

        /// <summary>Bank entry, or null for a backpack slot.</summary>
        public Bl1BankEntry BankEntry
        {
            get { return this._BankEntry; }
        }

        public bool IsWeapon
        {
            get
            {
                return this._BankEntry != null
                    ? this._BankEntry.IsWeapon
                    : this._Object is Bl1Weapon;
            }
        }

        public int SlotCount
        {
            get { return this.IsWeapon ? 14 : 9; }
        }

        public string[] SlotNames
        {
            get { return this.IsWeapon ? WeaponSlotNames : ItemSlotNames; }
        }

        private int BankIndex(int backpackIndex)
        {
            return this.IsWeapon
                ? WeaponBankIndex[backpackIndex]
                : ItemBankIndex[backpackIndex];
        }

        /// <summary>Part path at a backpack-order slot index.
        /// "None" (or null in an unedited model) = empty slot.</summary>
        public string GetPart(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= this.SlotCount)
            {
                throw new ArgumentOutOfRangeException(nameof(slotIndex));
            }
            if (this._BankEntry != null)
            {
                return this._BankEntry.Parts[this.BankIndex(slotIndex)];
            }
            return this.IsWeapon
                ? ((Bl1Weapon)this._Object).Parts[slotIndex]
                : ((Bl1Item)this._Object).Parts[slotIndex];
        }

        public void SetPart(int slotIndex, string partPath)
        {
            if (slotIndex < 0 || slotIndex >= this.SlotCount)
            {
                throw new ArgumentOutOfRangeException(nameof(slotIndex));
            }
            if (partPath == null)
            {
                partPath = "None";
            }
            if (this._BankEntry != null)
            {
                this._BankEntry.Parts[this.BankIndex(slotIndex)] = partPath;
                this.NotifyMutated();
                return;
            }
            if (this.IsWeapon == true)
            {
                ((Bl1Weapon)this._Object).Parts[slotIndex] = partPath;
            }
            else
            {
                ((Bl1Item)this._Object).Parts[slotIndex] = partPath;
            }
            this.NotifyMutated();
        }

        // Convenience accessors in backpack-order semantics. The
        // detail panel's identity rows (Type / Grade /
        // Manufacturer) and the list's display name (Prefix +
        // Title, falling back to Type) bind here.
        public string Grade
        {
            get { return this.GetPart(0); }
            set { this.SetPart(0, value); }
        }

        public string Manufacturer
        {
            get { return this.GetPart(this.IsWeapon ? 1 : 6); }
            set { this.SetPart(this.IsWeapon ? 1 : 6, value); }
        }

        public string Type
        {
            get { return this.GetPart(this.IsWeapon ? 2 : 1); }
            set { this.SetPart(this.IsWeapon ? 2 : 1, value); }
        }

        public string Prefix
        {
            get { return this.GetPart(this.IsWeapon ? 12 : 7); }
            set { this.SetPart(this.IsWeapon ? 12 : 7, value); }
        }

        public string Title
        {
            get { return this.GetPart(this.IsWeapon ? 13 : 8); }
            set { this.SetPart(this.IsWeapon ? 13 : 8, value); }
        }

        /// <summary>Quality 0–5 (packed low 16 bits).</summary>
        public int Quality
        {
            get
            {
                return this._BankEntry != null
                    ? this._BankEntry.Quality
                    : this._Object.Quality;
            }
            set
            {
                if (this._BankEntry != null)
                {
                    this._BankEntry.Quality = value;
                }
                else
                {
                    this._Object.Quality = value;
                }
                this.NotifyMutated();
            }
        }

        /// <summary>Level index (packed high 16 bits);
        /// requirement = LevelIndex − 2, 0 = no requirement.</summary>
        public int LevelIndex
        {
            get
            {
                return this._BankEntry != null
                    ? this._BankEntry.LevelIndex
                    : this._Object.LevelIndex;
            }
            set
            {
                if (this._BankEntry != null)
                {
                    this._BankEntry.LevelIndex = value;
                }
                else
                {
                    this._Object.LevelIndex = value;
                }
                this.NotifyMutated();
            }
        }

        public int LevelRequirement
        {
            get { return this.LevelIndex == 0 ? 0 : this.LevelIndex - 2; }
        }

        /// <summary>Weapons: loaded ammo. Items: quantity.</summary>
        public int AmmoOrQuantity
        {
            get
            {
                return this._BankEntry != null
                    ? this._BankEntry.Quantity
                    : this._Object.AmmoOrQuantity;
            }
            set
            {
                if (this._BankEntry != null)
                {
                    this._BankEntry.Quantity = value;
                }
                else
                {
                    this._Object.AmmoOrQuantity = value;
                }
                this.NotifyMutated();
            }
        }

        /// <summary>0 = backpack; weapons 1–4, items 1 = equipped.
        /// Bank slots are never equipped: reads 0, writes throw —
        /// the detail panel hides the equip row for bank slots.</summary>
        public int EquipSlot
        {
            get
            {
                return this._BankEntry != null ? 0 : this._Object.EquipSlot;
            }
            set
            {
                if (this._BankEntry != null)
                {
                    throw new InvalidOperationException(
                        "bank slots have no equip slot");
                }
                this._Object.EquipSlot = value;
                this.NotifyMutated();
            }
        }

        /// <summary>Enhanced-only junk mark (0/1 in practice;
        /// preserved verbatim). On Original saves the codec does
        /// not write these fields.</summary>
        public int Junk
        {
            get
            {
                return this._BankEntry != null
                    ? this._BankEntry.Junk
                    : this._Object.Junk;
            }
            set
            {
                if (this._BankEntry != null)
                {
                    this._BankEntry.Junk = value;
                }
                else
                {
                    this._Object.Junk = value;
                }
                this.NotifyMutated();
            }
        }

        /// <summary>Enhanced-only favorite/lock mark.</summary>
        public int Locked
        {
            get
            {
                return this._BankEntry != null
                    ? this._BankEntry.Locked
                    : this._Object.Locked;
            }
            set
            {
                if (this._BankEntry != null)
                {
                    this._BankEntry.Locked = value;
                }
                else
                {
                    this._Object.Locked = value;
                }
                this.NotifyMutated();
            }
        }

        /// <summary>Deep copy as a backpack object (bank slots
        /// convert; equip slot resets to backpack, matching the
        /// transfer semantics).</summary>
        public Bl1Object ToBackpackObject()
        {
            if (this._BankEntry != null)
            {
                return this._BankEntry.IsWeapon
                    ? (Bl1Object)this._BankEntry.ToWeapon()
                    : this._BankEntry.ToItem();
            }
            if (this._Object is Bl1Weapon weapon)
            {
                var copy = new Bl1Weapon();
                Array.Copy(weapon.Parts, copy.Parts, 14);
                CopyScalars(weapon, copy);
                return copy;
            }
            var item = (Bl1Item)this._Object;
            var itemCopy = new Bl1Item();
            Array.Copy(item.Parts, itemCopy.Parts, 9);
            CopyScalars(item, itemCopy);
            return itemCopy;
        }

        /// <summary>Deep copy as a bank entry (backpack slots
        /// convert; equip state does not travel into the bank).</summary>
        public Bl1BankEntry ToBankEntry()
        {
            if (this._BankEntry != null)
            {
                var copy = new Bl1BankEntry
                {
                    TypeId = this._BankEntry.TypeId,
                    Parts = new string[this._BankEntry.Parts.Length],
                    Quality = this._BankEntry.Quality,
                    LevelIndex = this._BankEntry.LevelIndex,
                    EquipSlot = this._BankEntry.EquipSlot,
                    Marker = this._BankEntry.Marker,
                    Junk = this._BankEntry.Junk,
                    Locked = this._BankEntry.Locked,
                    Quantity = this._BankEntry.Quantity,
                };
                Array.Copy(
                    this._BankEntry.Parts, copy.Parts,
                    this._BankEntry.Parts.Length);
                return copy;
            }
            return this._Object is Bl1Weapon weapon
                ? Bl1BankEntry.FromWeapon(weapon)
                : Bl1BankEntry.FromItem((Bl1Item)this._Object);
        }

        private static void CopyScalars(Bl1Object from, Bl1Object to)
        {
            to.AmmoOrQuantity = from.AmmoOrQuantity;
            to.Quality = from.Quality;
            to.LevelIndex = from.LevelIndex;
            to.EquipSlot = from.EquipSlot;
            to.Junk = from.Junk;
            to.Locked = from.Locked;
        }
    }

    /// <summary>
    /// The unified BL1 inventory over one parsed save: backpack
    /// weapons + items as one slot surface, the Moxxi bank as the
    /// second, and transfers between them — the shape the
    /// BL2-style two-panel inventory (Backpack left, Bank right)
    /// binds to. Capacity is reported, never enforced here: the
    /// editor's warn-only policy owns the messaging (the game
    /// itself tolerates over-capacity saves within limits).
    ///
    /// Secondary-inventory objects (DLC section 0x234BA901) are
    /// merged into the save's Weapons/Items lists by the codec
    /// and re-split on write, so slots never distinguish them.
    /// </summary>
    public sealed class Bl1Inventory
    {
        private readonly Bl1SaveGame _Game;
        private readonly Bl1DlcSection _BankSection;
        private readonly WillowOneSaveFile _File;

        private Bl1Inventory(Bl1SaveGame game, WillowOneSaveFile file)
        {
            this._Game = game;
            this._File = file;
            foreach (var section in game.DlcSections)
            {
                if (section.Id == Bl1DlcSection.BankSectionId &&
                    section.BankEntries != null)
                {
                    this._BankSection = section;
                    break;
                }
            }
        }

        public static Bl1Inventory From(Bl1SaveGame game)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }
            return new Bl1Inventory(game, null);
        }

        /// <summary>Inventory over a parsed save file. Every
        /// mutation through this surface (slot edits, transfers,
        /// adds, removals, capacity changes) marks the file
        /// edited, so Serialize writes the change instead of
        /// returning preserved original bytes. This is the
        /// overload the editor UI binds to.</summary>
        public static Bl1Inventory From(WillowOneSaveFile file)
        {
            if (file == null)
            {
                throw new ArgumentNullException(nameof(file));
            }
            return new Bl1Inventory(file.Game, file);
        }

        private void MarkEdited()
        {
            if (this._File != null)
            {
                this._File.MarkEdited();
            }
        }

        private Bl1InventorySlot Wrap(Bl1Object obj)
        {
            var slot = new Bl1InventorySlot(obj);
            slot.MutatedCallback = this.MarkEdited;
            return slot;
        }

        private Bl1InventorySlot Wrap(Bl1BankEntry entry)
        {
            var slot = new Bl1InventorySlot(entry);
            slot.MutatedCallback = this.MarkEdited;
            return slot;
        }

        public Bl1SaveGame Game
        {
            get { return this._Game; }
        }

        public bool IsEnhanced
        {
            get { return this._Game.IsEnhanced; }
        }

        /// <summary>True when the Moxxi bank section parsed
        /// strictly. When false the bank bytes ride verbatim in
        /// the section remainder and bank operations throw —
        /// fail closed, never corrupt.</summary>
        public bool BankAvailable
        {
            get { return this._BankSection != null; }
        }

        public int BackpackCapacity
        {
            get { return this._Game.BackpackSize; }
            set { this._Game.BackpackSize = value; this.MarkEdited(); }
        }

        public int EquipSlotCount
        {
            get { return this._Game.EquipSlots; }
            set { this._Game.EquipSlots = value; this.MarkEdited(); }
        }

        public int BankCapacity
        {
            get
            {
                this.RequireBank();
                return this._BankSection.BankSize;
            }
            set
            {
                this.RequireBank();
                this._BankSection.BankSize = value;
                this.MarkEdited();
            }
        }

        public int BackpackCount
        {
            get { return this._Game.Weapons.Count + this._Game.Items.Count; }
        }

        public int BankCount
        {
            get
            {
                return this._BankSection == null
                    ? 0
                    : this._BankSection.BankEntries.Count;
            }
        }

        /// <summary>Backpack weapon slots, in save order.</summary>
        public List<Bl1InventorySlot> WeaponSlots
        {
            get
            {
                var slots = new List<Bl1InventorySlot>();
                foreach (var weapon in this._Game.Weapons)
                {
                    slots.Add(this.Wrap(weapon));
                }
                return slots;
            }
        }

        /// <summary>Backpack item slots, in save order.</summary>
        public List<Bl1InventorySlot> ItemSlots
        {
            get
            {
                var slots = new List<Bl1InventorySlot>();
                foreach (var item in this._Game.Items)
                {
                    slots.Add(this.Wrap(item));
                }
                return slots;
            }
        }

        /// <summary>All backpack slots — weapons first, then
        /// items, each in save order. The unified list groups
        /// these by category for display; grouping is a view
        /// concern.</summary>
        public List<Bl1InventorySlot> BackpackSlots
        {
            get
            {
                var slots = this.WeaponSlots;
                slots.AddRange(this.ItemSlots);
                return slots;
            }
        }

        /// <summary>Bank slots, in bank order. Empty when the
        /// bank is unavailable.</summary>
        public List<Bl1InventorySlot> BankSlots
        {
            get
            {
                var slots = new List<Bl1InventorySlot>();
                if (this._BankSection != null)
                {
                    foreach (var entry in this._BankSection.BankEntries)
                    {
                        slots.Add(this.Wrap(entry));
                    }
                }
                return slots;
            }
        }

        /// <summary>Moves a backpack slot into the bank. Parts,
        /// quality, level, ammo/quantity, and Enhanced marks
        /// travel; equip state does not. Returns the new bank
        /// slot. Capacity is not enforced (warn-only is UI
        /// policy).</summary>
        public Bl1InventorySlot TransferToBank(Bl1InventorySlot slot)
        {
            this.RequireBank();
            if (slot == null || slot.Location != Bl1InventoryLocation.Backpack)
            {
                throw new ArgumentException(
                    "only a backpack slot can move to the bank", nameof(slot));
            }
            var entry = slot.ToBankEntry();
            this.RemoveBackpackObject(slot.Object);
            this._BankSection.BankEntries.Add(entry);
            this.MarkEdited();
            return this.Wrap(entry);
        }

        /// <summary>Moves a bank slot into the backpack (equip
        /// slot 0). Returns the new backpack slot.</summary>
        public Bl1InventorySlot TransferToBackpack(Bl1InventorySlot slot)
        {
            this.RequireBank();
            if (slot == null || slot.Location != Bl1InventoryLocation.Bank)
            {
                throw new ArgumentException(
                    "only a bank slot can move to the backpack", nameof(slot));
            }
            var obj = slot.ToBackpackObject();
            this._BankSection.BankEntries.Remove(slot.BankEntry);
            this.AddBackpackObject(obj);
            this.MarkEdited();
            return this.Wrap(obj);
        }

        /// <summary>Adds a fresh weapon with the given identity
        /// parts and every other slot None. The editor's New
        /// Weapon flow fills the remaining slots from its data
        /// tables before the save is written.</summary>
        public Bl1InventorySlot AddWeapon(
            string gradePath, string manufacturerPath, string typePath)
        {
            var weapon = new Bl1Weapon();
            for (int i = 0; i < weapon.Parts.Length; i++)
            {
                weapon.Parts[i] = "None";
            }
            weapon.Grade = gradePath;
            weapon.Manufacturer = manufacturerPath;
            weapon.Type = typePath;
            this._Game.Weapons.Add(weapon);
            this.MarkEdited();
            return this.Wrap(weapon);
        }

        /// <summary>Adds a fresh item with the given identity
        /// parts and every other slot None.</summary>
        public Bl1InventorySlot AddItem(
            string gradePath, string typePath, string manufacturerPath)
        {
            var item = new Bl1Item();
            for (int i = 0; i < item.Parts.Length; i++)
            {
                item.Parts[i] = "None";
            }
            item.Grade = gradePath;
            item.Type = typePath;
            item.Manufacturer = manufacturerPath;
            this._Game.Items.Add(item);
            this.MarkEdited();
            return this.Wrap(item);
        }

        /// <summary>Duplicates a slot in place (same location,
        /// appended after the originals).</summary>
        public Bl1InventorySlot Duplicate(Bl1InventorySlot slot)
        {
            if (slot == null)
            {
                throw new ArgumentNullException(nameof(slot));
            }
            if (slot.Location == Bl1InventoryLocation.Bank)
            {
                this.RequireBank();
                var entry = slot.ToBankEntry();
                this._BankSection.BankEntries.Add(entry);
                this.MarkEdited();
            return this.Wrap(entry);
            }
            var obj = slot.ToBackpackObject();
            this.AddBackpackObject(obj);
            this.MarkEdited();
            return this.Wrap(obj);
        }

        public void Remove(Bl1InventorySlot slot)
        {
            if (slot == null)
            {
                throw new ArgumentNullException(nameof(slot));
            }
            if (slot.Location == Bl1InventoryLocation.Bank)
            {
                this.RequireBank();
                this._BankSection.BankEntries.Remove(slot.BankEntry);
                this.MarkEdited();
                return;
            }
            this.RemoveBackpackObject(slot.Object);
            this.MarkEdited();
        }

        private void AddBackpackObject(Bl1Object obj)
        {
            if (obj is Bl1Weapon weapon)
            {
                this._Game.Weapons.Add(weapon);
            }
            else
            {
                this._Game.Items.Add((Bl1Item)obj);
            }
        }

        private void RemoveBackpackObject(Bl1Object obj)
        {
            if (obj is Bl1Weapon weapon)
            {
                this._Game.Weapons.Remove(weapon);
            }
            else
            {
                this._Game.Items.Remove((Bl1Item)obj);
            }
        }

        private void RequireBank()
        {
            if (this._BankSection == null)
            {
                throw new InvalidOperationException(
                    "the Moxxi bank section did not parse strictly; " +
                    "bank bytes are preserved verbatim and bank " +
                    "operations are unavailable");
            }
        }
    }
}
