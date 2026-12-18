// Parts Guide window view model (TJ Ritz's fork, 2026-12-06).
// Slot chips + search filter the catalog; the detail card shows
// plain-words effects, the legality verdict for the item being
// edited, and Apply (warn-only: out-of-pool parts apply with the
// warning shown, matching the editor's hybrid rules).

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Caliburn.Micro;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal sealed class PartsGuideSlotChip : PropertyChangedBase
    {
        public string Slot { get; set; }
        public string Label { get; set; }
        private bool _IsSelected;
        public bool IsSelected
        {
            get { return this._IsSelected; }
            set
            {
                if (this._IsSelected != value)
                {
                    this._IsSelected = value;
                    this.NotifyOfPropertyChange("IsSelected");
                }
            }
        }
    }

    internal sealed class PartsGuideViewModel : PropertyChangedBase
    {
        private readonly string _Game;
        private readonly string _Kind;
        private readonly BaseWeapon _Weapon;
        private readonly BaseItem _Item;
        private readonly Action<string, string> _ApplyPart;

        public PartsGuideViewModel(string game, string kind, BaseWeapon weapon, BaseItem item,
            string initialSlot, Action<string, string> applyPart)
        {
            this._Game = game;
            this._Kind = kind;
            this._Weapon = weapon;
            this._Item = item;
            this._ApplyPart = applyPart;

            PartsGuideCatalog.EnsureLoaded();
            this.StatusLine = PartsGuideCatalog.LoadError;

            foreach (var slot in PartsGuideCatalog.SlotsFor(game, kind))
            {
                this.SlotChips.Add(new PartsGuideSlotChip
                {
                    Slot = slot,
                    Label = PartsGuideCatalog.SlotLabel(slot),
                });
            }
            var initial = this.SlotChips.Count > 0 ? this.SlotChips[0] : null;
            foreach (var chip in this.SlotChips)
            {
                if (chip.Slot == initialSlot)
                {
                    initial = chip;
                }
            }
            if (initial != null)
            {
                this.SelectSlot(initial);
            }
        }

        public ObservableCollection<PartsGuideSlotChip> SlotChips { get; } =
            new ObservableCollection<PartsGuideSlotChip>();
        public ObservableCollection<PartsGuideEntry> VisibleParts { get; } =
            new ObservableCollection<PartsGuideEntry>();

        private string _SearchText;
        public string SearchText
        {
            get { return this._SearchText; }
            set
            {
                if (this._SearchText != value)
                {
                    this._SearchText = value;
                    this.NotifyOfPropertyChange("SearchText");
                    this.RefreshVisible();
                }
            }
        }

        private PartsGuideSlotChip _SelectedChip;
        public void SelectSlot(PartsGuideSlotChip chip)
        {
            if (chip == null)
            {
                return;
            }
            foreach (var c in this.SlotChips)
            {
                c.IsSelected = c == chip;
            }
            this._SelectedChip = chip;
            this.RefreshVisible();
        }

        private PartsGuideEntry _SelectedPart;
        public PartsGuideEntry SelectedPart
        {
            get { return this._SelectedPart; }
            set
            {
                if (this._SelectedPart != value)
                {
                    this._SelectedPart = value;
                    this._SelectedVariant =
                        value != null && value.Variants.Count > 0 ? value.Variants[0] : null;
                    if (value != null)
                    {
                        foreach (var variant in value.Variants)
                        {
                            variant.IsSelected = variant == this._SelectedVariant;
                        }
                    }
                    this.NotifyOfPropertyChange("SelectedPart");
                    this.NotifyOfPropertyChange("HasSelection");
                    this.NotifyOfPropertyChange("LegalityLine");
                    this.NotifyOfPropertyChange("CanApply");
                    this.NotifyOfPropertyChange("SelectedVariant");
                    this.NotifyOfPropertyChange("DetailThumb");
                    this.NotifyOfPropertyChange("DetailManufacturerLine");
                    this.NotifyOfPropertyChange("HasVariants");
                }
            }
        }

        private PartsGuideVariant _SelectedVariant;
        public PartsGuideVariant SelectedVariant
        {
            get { return this._SelectedVariant; }
        }

        public void SelectVariant(PartsGuideVariant variant)
        {
            if (variant == null || this._SelectedVariant == variant)
            {
                return;
            }
            this._SelectedVariant = variant;
            if (this._SelectedPart != null)
            {
                foreach (var v in this._SelectedPart.Variants)
                {
                    v.IsSelected = v == variant;
                }
            }
            this.NotifyOfPropertyChange("SelectedVariant");
            this.NotifyOfPropertyChange("DetailThumb");
            this.NotifyOfPropertyChange("DetailManufacturerLine");
        }

        public bool HasVariants
        {
            get { return this._SelectedPart != null && this._SelectedPart.Variants.Count > 1; }
        }

        public string DetailThumb
        {
            get
            {
                if (this._SelectedVariant != null)
                {
                    return this._SelectedVariant.Thumb;
                }
                return this._SelectedPart == null ? null : this._SelectedPart.Thumb;
            }
        }

        public string DetailManufacturerLine
        {
            get
            {
                if (this._SelectedVariant != null)
                {
                    return this._SelectedVariant.Manufacturer + " paint";
                }
                return this._SelectedPart == null ? string.Empty : this._SelectedPart.ManufacturerLine;
            }
        }

        public bool HasSelection
        {
            get { return this._SelectedPart != null; }
        }

        private string _StatusLine;
        public string StatusLine
        {
            get { return this._StatusLine; }
            set
            {
                if (this._StatusLine != value)
                {
                    this._StatusLine = value;
                    this.NotifyOfPropertyChange("StatusLine");
                }
            }
        }

        public string CountLine
        {
            get
            {
                return this.VisibleParts.Count == 1
                    ? "1 part"
                    : this.VisibleParts.Count + " parts";
            }
        }

        private void RefreshVisible()
        {
            this.VisibleParts.Clear();
            if (this._SelectedChip == null)
            {
                return;
            }
            var search = (this._SearchText ?? string.Empty).Trim();
            foreach (var entry in PartsGuideCatalog.Entries)
            {
                if (entry.Game != this._Game || entry.Kind != this._Kind ||
                    entry.Slot != this._SelectedChip.Slot)
                {
                    continue;
                }
                if (search.Length > 0 &&
                    entry.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (entry.Manufacturer == null ||
                     entry.Manufacturer.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) &&
                    entry.Summary.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }
                this.VisibleParts.Add(entry);
            }
            this.NotifyOfPropertyChange("CountLine");
            if (this.VisibleParts.Count > 0 &&
                (this._SelectedPart == null || this.VisibleParts.Contains(this._SelectedPart) == false))
            {
                this.SelectedPart = this.VisibleParts[0];
            }
        }

        public bool CanApply
        {
            get { return this._SelectedPart != null && this._ApplyPart != null; }
        }

        public void ApplySelected()
        {
            if (this.CanApply == false)
            {
                return;
            }
            this._ApplyPart(this._SelectedPart.Slot, this._SelectedPart.Path);
            this.StatusLine = "Applied " + this._SelectedPart.Name + " to the " +
                PartsGuideCatalog.SlotLabel(this._SelectedPart.Slot) + " slot. " + this.LegalityLine;
        }

        public string LegalityLine
        {
            get
            {
                var part = this._SelectedPart;
                if (part == null)
                {
                    return string.Empty;
                }
                if (this._Game == "BL1")
                {
                    return "Borderlands 1 keeps hybrid parts — nothing gets deleted. " +
                        "A part from another weapon family may render wrong in game.";
                }
                var pool = this.PoolFor(part.Slot);
                if (pool == null)
                {
                    return "Open the guide from a gun or item to see whether this part is legal on it.";
                }
                foreach (var candidate in pool)
                {
                    if (candidate == part.Path)
                    {
                        return "Legal on this " + (this._Kind == "weapon" ? "gun" : "item") +
                            " — it is in the part pool.";
                    }
                }
                return "Not in this " + (this._Kind == "weapon" ? "gun" : "item") +
                    "'s part pool — the game's sanity check would delete it. " +
                    "Applying anyway makes a hybrid; the editor warns, it does not block.";
            }
        }

        private List<string> PoolFor(string slot)
        {
            if (this._Kind == "weapon" && this._Weapon != null)
            {
                WeaponBalanceDefinition balance;
                WeaponTypeDefinition weaponType;
                if (InfoManager.WeaponBalance.TryGetValue(this._Weapon.Balance, out balance) == false ||
                    InfoManager.WeaponTypes.TryGetValue(this._Weapon.WeaponType, out weaponType) == false)
                {
                    return null;
                }
                WeaponBalanceDefinition resolved;
                try
                {
                    resolved = balance.Create(weaponType);
                }
                catch (ResourceNotFoundException)
                {
                    return null;
                }
                switch (slot)
                {
                    case "Body": return resolved.Parts.BodyParts;
                    case "Grip": return resolved.Parts.GripParts;
                    case "Barrel": return resolved.Parts.BarrelParts;
                    case "Sight": return resolved.Parts.SightParts;
                    case "Stock": return resolved.Parts.StockParts;
                    case "Elemental": return resolved.Parts.ElementalParts;
                    case "Accessory1": return resolved.Parts.Accessory1Parts;
                    case "Accessory2": return resolved.Parts.Accessory2Parts;
                    case "Material": return resolved.Parts.MaterialParts;
                    default: return null;
                }
            }
            if (this._Kind == "item" && this._Item != null)
            {
                ItemBalanceDefinition balance;
                ItemDefinition itemType;
                if (InfoManager.ItemBalance.TryGetValue(this._Item.Balance, out balance) == false ||
                    InfoManager.Items.TryGetValue(this._Item.Item, out itemType) == false)
                {
                    return null;
                }
                ItemBalanceDefinition resolved;
                try
                {
                    resolved = balance.Create(itemType);
                }
                catch (ResourceNotFoundException)
                {
                    return null;
                }
                switch (slot)
                {
                    case "Alpha": return resolved.Parts.AlphaParts;
                    case "Beta": return resolved.Parts.BetaParts;
                    case "Gamma": return resolved.Parts.GammaParts;
                    case "Delta": return resolved.Parts.DeltaParts;
                    case "Epsilon": return resolved.Parts.EpsilonParts;
                    case "Zeta": return resolved.Parts.ZetaParts;
                    case "Eta": return resolved.Parts.EtaParts;
                    case "Theta": return resolved.Parts.ThetaParts;
                    case "Material": return resolved.Parts.MaterialParts;
                    default: return null;
                }
            }
            return null;
        }

        public string OnlineLookupUrl
        {
            get
            {
                var part = this._SelectedPart;
                if (part == null || this._Game == "BL1")
                {
                    return null;
                }
                var query = Uri.EscapeDataString(
                    "Borderlands " + (this._Game == "TPS" ? "Pre-Sequel" : "2") + " " + part.Name + " part");
                return "https://www.google.com/search?q=" + query;
            }
        }

        public void OpenOnlineLookup()
        {
            var url = this.OnlineLookupUrl;
            if (url == null)
            {
                return;
            }
            try
            {
                System.Diagnostics.Process.Start(url);
            }
            catch (Exception ex)
            {
                this.StatusLine = "The browser did not open: " + ex.Message;
            }
        }
    }
}
