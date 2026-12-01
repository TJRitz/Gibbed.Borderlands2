// Added 2026-12-01: weapon/item browser window view model
// (TJ Ritz's fork, zlib). Lists every weapon and item by real
// name with DLC/set, kind, group and search filters; selecting
// one builds it whole (PickerBuilder), part pickers swap legal
// parts with a live stat card (GearStatEngine) and god-roll
// rating (GodRollAnalyzer); Add to Backpack/Bank uses the tabs'
// existing add paths.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using Caliburn.Micro;
using Gibbed.Borderlands2.FileFormats.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;
using Gibbed.Gearbox.WPF;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal sealed class GearBrowserEntry
    {
        public PickerBuilder.PickerEntry Entry;
        public int SetId;
        public bool IsWeapon;

        public string DisplayName
        {
            get { return this.Entry.DisplayName; }
        }

        public string Detail
        {
            get
            {
                // Custom Items rows carry their description/author
                // credit in the picker entry's Detail already.
                if (this.Entry.Custom != null)
                {
                    return this.Entry.Detail;
                }

                var set = PickerBuilder.DlcDisplayName(this.SetId) ?? "Base Game";
                return this.Entry.Group + " — " + set;
            }
        }

        public string Group
        {
            get { return this.Entry.Group; }
        }
    }

    internal sealed class GearBrowserPartSlot : PropertyChangedBase
    {
        private readonly GearBrowserViewModel _Owner;
        private string _Selected;

        public GearBrowserPartSlot(GearBrowserViewModel owner, string label, List<string> options, string selected)
        {
            this._Owner = owner;
            this.Label = label;
            this.Options = options;
            this._Selected = selected;
        }

        public string Label { get; private set; }
        public List<string> Options { get; private set; }

        public string Selected
        {
            get { return this._Selected; }
            set
            {
                if (this._Selected == value)
                {
                    return;
                }

                this._Selected = value;
                this.NotifyOfPropertyChange(nameof(Selected));
                this._Owner.OnPartChanged(this);
            }
        }

        public void SetSelectedQuietly(string value)
        {
            this._Selected = value;
            this.NotifyOfPropertyChange(nameof(Selected));
        }
    }

    internal sealed class GearBrowserViewModel : PropertyChangedBase
    {
        private readonly Action<BaseWeapon> _AddWeaponToBackpack;
        private readonly Action<BaseWeapon> _AddWeaponToBank;
        private readonly Action<BaseItem> _AddItemToBackpack;
        private readonly Action<BaseItem> _AddItemToBank;

        private readonly List<GearBrowserEntry> _AllEntries = new List<GearBrowserEntry>();
        private ICollectionView _Entries;
        private GearBrowserEntry _SelectedEntry;
        private BaseWeapon _Weapon;
        private BaseItem _Item;
        // Phase 1: defaults follow the active game (BL2 80/OP10,
        // TPS 70, no OP). Set in the constructor.
        private int _Level = 80;
        private int _Overpower = 10;
        private string _Search = string.Empty;
        private string _KindFilter = "All";
        private string _SetFilter = "All DLC";
        private string _GroupFilter = "All";
        private string _DisplayName = "Pick a weapon or item";
        private string _DetailText = string.Empty;
        private string _GodRollText = string.Empty;
        private string _Message = string.Empty;
        private string _PartEffectsText = string.Empty;
        private bool _IsWeapon;
        private readonly ICommand _AddToBackpack;
        private readonly ICommand _AddToBank;
        private readonly ICommand _BestBuild;

        public GearBrowserViewModel(
            Action<BaseWeapon> addWeaponToBackpack,
            Action<BaseWeapon> addWeaponToBank,
            Action<BaseItem> addItemToBackpack,
            Action<BaseItem> addItemToBank)
        {
            this._Level = GameModules.Current.LevelCap;
            this._Overpower = GameModules.Current.SupportsOverpower == true ? 10 : 0;
            this._AddWeaponToBackpack = addWeaponToBackpack;
            this._AddWeaponToBank = addWeaponToBank;
            this._AddItemToBackpack = addItemToBackpack;
            this._AddItemToBank = addItemToBank;
            this._AddToBackpack = new DelegateCommand<object>(o => this.AddCurrent(false));
            this._AddToBank = new DelegateCommand<object>(o => this.AddCurrent(true));
            this._BestBuild = new DelegateCommand<object>(o => this.ApplyBestBuild());

            this.StatLines = new ObservableCollection<GearStatLine>();
            this.PartSlots = new ObservableCollection<GearBrowserPartSlot>();
            this.KindOptions = new List<string>() { "All", "Weapons", "Items", "Custom Items" };
            this.SetOptions = new List<string>() { "All DLC" };
            this.GroupOptions = new List<string>() { "All" };

            LoadEntries();
            RefreshEntries();
        }

        public ObservableCollection<GearStatLine> StatLines { get; private set; }
        public ObservableCollection<GearBrowserPartSlot> PartSlots { get; private set; }
        public List<string> KindOptions { get; private set; }
        public List<string> SetOptions { get; private set; }
        public List<string> GroupOptions { get; private set; }

        public ICommand AddToBackpack
        {
            get { return this._AddToBackpack; }
        }

        public ICommand AddToBank
        {
            get { return this._AddToBank; }
        }

        public ICommand BestBuild
        {
            get { return this._BestBuild; }
        }

        public ICollectionView Entries
        {
            get { return this._Entries; }
            private set
            {
                this._Entries = value;
                this.NotifyOfPropertyChange(nameof(Entries));
            }
        }

        public GearBrowserEntry SelectedEntry
        {
            get { return this._SelectedEntry; }
            set
            {
                this._SelectedEntry = value;
                this.NotifyOfPropertyChange(nameof(SelectedEntry));
                LoadSelection();
            }
        }

        public int Level
        {
            get { return this._Level; }
            set
            {
                this._Level = Math.Max(1, Math.Min(GameModules.Current.LevelCap, value));
                this.NotifyOfPropertyChange(nameof(Level));
                RefreshStats();
            }
        }

        public int Overpower
        {
            get { return this._Overpower; }
            set
            {
                this._Overpower = GameModules.Current.SupportsOverpower == true
                                      ? Math.Max(0, Math.Min(10, value))
                                      : 0;
                this.NotifyOfPropertyChange(nameof(Overpower));
                RefreshStats();
            }
        }

        public string Search
        {
            get { return this._Search; }
            set
            {
                this._Search = value ?? string.Empty;
                this.NotifyOfPropertyChange(nameof(Search));
                RefreshEntries();
            }
        }

        public string KindFilter
        {
            get { return this._KindFilter; }
            set
            {
                this._KindFilter = value;
                this.NotifyOfPropertyChange(nameof(KindFilter));
                RefreshEntries();
            }
        }

        public string SetFilter
        {
            get { return this._SetFilter; }
            set
            {
                this._SetFilter = value;
                this.NotifyOfPropertyChange(nameof(SetFilter));
                RefreshEntries();
            }
        }

        public string GroupFilter
        {
            get { return this._GroupFilter; }
            set
            {
                this._GroupFilter = value;
                this.NotifyOfPropertyChange(nameof(GroupFilter));
                RefreshEntries();
            }
        }

        public string DisplayName
        {
            get { return this._DisplayName; }
            private set
            {
                this._DisplayName = value;
                this.NotifyOfPropertyChange(nameof(DisplayName));
            }
        }

        public string DetailText
        {
            get { return this._DetailText; }
            private set
            {
                this._DetailText = value;
                this.NotifyOfPropertyChange(nameof(DetailText));
            }
        }

        // Added 2026-12-01: Custom Items detail — the entry's
        // warning/requirement note and its community screenshot
        // (cached local file), shown under the stat card header.
        private string _NoteText = string.Empty;
        private string _ScreenshotPath;

        public string NoteText
        {
            get { return this._NoteText; }
            private set
            {
                this._NoteText = value;
                this.NotifyOfPropertyChange(nameof(NoteText));
            }
        }

        public string ScreenshotPath
        {
            get { return this._ScreenshotPath; }
            private set
            {
                this._ScreenshotPath = value;
                this.NotifyOfPropertyChange(nameof(ScreenshotPath));
            }
        }

        public void SubmitCustomItem()
        {
            try
            {
                System.Diagnostics.Process.Start(CustomItems.CommunitySubmitUrl);
            }
            catch (Exception)
            {
            }
        }

        public string GodRollText
        {
            get { return this._GodRollText; }
            private set
            {
                this._GodRollText = value;
                this.NotifyOfPropertyChange(nameof(GodRollText));
            }
        }

        public string Message
        {
            get { return this._Message; }
            private set
            {
                this._Message = value;
                this.NotifyOfPropertyChange(nameof(Message));
            }
        }

        public string PartEffectsText
        {
            get { return this._PartEffectsText; }
            private set
            {
                this._PartEffectsText = value;
                this.NotifyOfPropertyChange(nameof(PartEffectsText));
            }
        }

        public bool IsWeapon
        {
            get { return this._IsWeapon; }
            private set
            {
                this._IsWeapon = value;
                this.NotifyOfPropertyChange(nameof(IsWeapon));
            }
        }

        private bool _ShowGodRoll;

        public bool ShowGodRoll
        {
            get { return this._ShowGodRoll; }
            private set
            {
                this._ShowGodRoll = value;
                this.NotifyOfPropertyChange(nameof(ShowGodRoll));
            }
        }

        private void LoadEntries()
        {
            foreach (var set in InfoManager.AssetLibraryManager.Sets.OrderBy(s => s.Id))
            {
                var weapons = PickerBuilder.GetWeaponPickerEntries(set.Id);
                var items = PickerBuilder.GetItemPickerEntries(set.Id);
                if (weapons.Count == 0 && items.Count == 0)
                {
                    continue;
                }

                this.SetOptions.Add(PickerBuilder.DlcDisplayName(set.Id) ?? "Base Game");
                foreach (var entry in weapons)
                {
                    this._AllEntries.Add(new GearBrowserEntry()
                    {
                        Entry = entry,
                        SetId = set.Id,
                        IsWeapon = true,
                    });
                }

                foreach (var entry in items)
                {
                    this._AllEntries.Add(new GearBrowserEntry()
                    {
                        Entry = entry,
                        SetId = set.Id,
                        IsWeapon = false,
                    });
                }
            }

            LoadCustomEntries();

            foreach (var group in this._AllEntries
                .Select(e => e.Group)
                .Distinct()
                .OrderBy(g => g, StringComparer.Ordinal))
            {
                this.GroupOptions.Add(group);
            }

            // Community catalog refresh: rebuild the custom rows
            // when the fetch lands (cache/built-in show meanwhile).
            CustomItems.RefreshCommunityAsync(() =>
            {
                System.Windows.Application.Current.Dispatcher.BeginInvoke(new System.Action(() =>
                {
                    this._AllEntries.RemoveAll(e => e.Entry.Custom != null);
                    LoadCustomEntries();
                    this.GroupOptions.Clear();
                    this.GroupOptions.Add("All");
                    foreach (var group in this._AllEntries
                        .Select(e => e.Group)
                        .Distinct()
                        .OrderBy(g => g, StringComparer.Ordinal))
                    {
                        this.GroupOptions.Add(group);
                    }

                    RefreshEntries();
                }));
            });
        }

        // Added 2026-12-01: Custom Items rows (built-in catalog +
        // community cache). Their part slots start from the built
        // gear's actual parts, so hybrids keep their impossible
        // combos; AddSlot already inserts an out-of-pool selected
        // part at the top of its list.
        private void LoadCustomEntries()
        {
            foreach (var entry in PickerBuilder.GetCustomWeaponPickerEntries())
            {
                this._AllEntries.Add(new GearBrowserEntry()
                {
                    Entry = entry,
                    SetId = entry.Custom.SetId,
                    IsWeapon = true,
                });
            }

            foreach (var entry in PickerBuilder.GetCustomItemPickerEntries())
            {
                this._AllEntries.Add(new GearBrowserEntry()
                {
                    Entry = entry,
                    SetId = entry.Custom.SetId,
                    IsWeapon = false,
                });
            }
        }

        private void RefreshEntries()
        {
            var filtered = this._AllEntries.Where(e =>
            {
                if (this._KindFilter == "Custom Items" && e.Entry.Custom == null)
                {
                    return false;
                }

                if (this._KindFilter == "Weapons" && e.IsWeapon == false)
                {
                    return false;
                }

                if (this._KindFilter == "Items" && e.IsWeapon == true)
                {
                    return false;
                }

                if (this._SetFilter != "All DLC" &&
                    (PickerBuilder.DlcDisplayName(e.SetId) ?? "Base Game") != this._SetFilter)
                {
                    return false;
                }

                if (this._GroupFilter != "All" && e.Group != this._GroupFilter)
                {
                    return false;
                }

                if (string.IsNullOrEmpty(this._Search) == false &&
                    e.DisplayName.IndexOf(this._Search, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }

                return true;
            }).OrderBy(e => e.IsWeapon ? 0 : 1)
              .ThenBy(e => e.Group, StringComparer.Ordinal)
              .ThenBy(e => e.DisplayName, StringComparer.Ordinal)
              .ToList();

            this.Entries = new ListCollectionView(filtered);
        }

        private void LoadSelection()
        {
            this.PartSlots.Clear();
            this.StatLines.Clear();
            this._Weapon = null;
            this._Item = null;

            if (this._SelectedEntry == null)
            {
                this.DisplayName = "Pick a weapon or item";
                this.DetailText = string.Empty;
                this.NoteText = string.Empty;
                this.ScreenshotPath = null;
                this.GodRollText = string.Empty;
                this.ShowGodRoll = false;
                this.Message = string.Empty;
                this.PartEffectsText = string.Empty;
                return;
            }

            var entry = this._SelectedEntry;
            this.IsWeapon = entry.IsWeapon;
            this.NoteText = entry.Entry.Note ?? string.Empty;
            this.ScreenshotPath = entry.Entry.ScreenshotPath;
            if (entry.IsWeapon == true)
            {
                this._Weapon = entry.Entry.Custom != null
                    ? CustomItems.BuildWeapon(entry.Entry.Custom)
                    : PickerBuilder.BuildWeapon(entry.Entry.BalancePath, entry.SetId);
                if (this._Weapon == null)
                {
                    this.Message = "This weapon couldn't be built from its balance.";
                    return;
                }

                BuildWeaponSlots();
            }
            else
            {
                this._Item = entry.Entry.Custom != null
                    ? CustomItems.BuildItem(entry.Entry.Custom)
                    : PickerBuilder.BuildItem(
                        entry.Entry.BalancePath, entry.Entry.ItemPath, entry.SetId);
                if (this._Item == null)
                {
                    this.Message = "This item couldn't be built from its balance.";
                    return;
                }

                BuildItemSlots();
            }

            RefreshStats();
        }

        private void BuildWeaponSlots()
        {
            WeaponBalanceDefinition balance;
            WeaponTypeDefinition weaponType;
            if (InfoManager.WeaponBalance.TryGetValue(this._Weapon.Balance, out balance) == false ||
                InfoManager.WeaponTypes.TryGetValue(this._Weapon.WeaponType, out weaponType) == false)
            {
                return;
            }

            WeaponBalanceDefinition resolved;
            try
            {
                resolved = balance.Create(weaponType);
            }
            catch (ResourceNotFoundException)
            {
                return;
            }

            AddSlot("Body", resolved.Parts.BodyParts, this._Weapon.BodyPart);
            AddSlot("Grip", resolved.Parts.GripParts, this._Weapon.GripPart);
            AddSlot("Barrel", resolved.Parts.BarrelParts, this._Weapon.BarrelPart);
            AddSlot("Sight", resolved.Parts.SightParts, this._Weapon.SightPart);
            AddSlot("Stock", resolved.Parts.StockParts, this._Weapon.StockPart);
            AddSlot("Elemental", resolved.Parts.ElementalParts, this._Weapon.ElementalPart);
            AddSlot("Accessory #1", resolved.Parts.Accessory1Parts, this._Weapon.Accessory1Part);
            AddSlot("Accessory #2", resolved.Parts.Accessory2Parts, this._Weapon.Accessory2Part);
            AddSlot("Material", resolved.Parts.MaterialParts, this._Weapon.MaterialPart);
        }

        private void BuildItemSlots()
        {
            ItemBalanceDefinition balance;
            ItemDefinition itemDef;
            if (InfoManager.ItemBalance.TryGetValue(this._Item.Balance, out balance) == false ||
                InfoManager.Items.TryGetValue(this._Item.Item, out itemDef) == false)
            {
                return;
            }

            ItemBalanceDefinition resolved;
            try
            {
                resolved = balance.Create(itemDef);
            }
            catch (ResourceNotFoundException)
            {
                return;
            }

            AddSlot("Alpha", resolved.Parts.AlphaParts, this._Item.AlphaPart);
            AddSlot("Beta", resolved.Parts.BetaParts, this._Item.BetaPart);
            AddSlot("Gamma", resolved.Parts.GammaParts, this._Item.GammaPart);
            AddSlot("Delta", resolved.Parts.DeltaParts, this._Item.DeltaPart);
            AddSlot("Epsilon", resolved.Parts.EpsilonParts, this._Item.EpsilonPart);
            AddSlot("Zeta", resolved.Parts.ZetaParts, this._Item.ZetaPart);
            AddSlot("Eta", resolved.Parts.EtaParts, this._Item.EtaPart);
            AddSlot("Theta", resolved.Parts.ThetaParts, this._Item.ThetaPart);
            AddSlot("Material", resolved.Parts.MaterialParts, this._Item.MaterialPart);
        }

        private void AddSlot(string label, List<string> pool, string selected)
        {
            if (pool == null || pool.Count == 0)
            {
                return;
            }

            var options = pool.Distinct().ToList();
            if (options.Contains(selected) == false)
            {
                options.Insert(0, selected);
            }

            this.PartSlots.Add(new GearBrowserPartSlot(this, label, options, selected));
        }

        public void OnPartChanged(GearBrowserPartSlot slot)
        {
            if (this._Weapon != null)
            {
                switch (slot.Label)
                {
                    case "Body":
                        this._Weapon.BodyPart = slot.Selected;
                        break;
                    case "Grip":
                        this._Weapon.GripPart = slot.Selected;
                        break;
                    case "Barrel":
                        this._Weapon.BarrelPart = slot.Selected;
                        break;
                    case "Sight":
                        this._Weapon.SightPart = slot.Selected;
                        break;
                    case "Stock":
                        this._Weapon.StockPart = slot.Selected;
                        break;
                    case "Elemental":
                        this._Weapon.ElementalPart = slot.Selected;
                        break;
                    case "Accessory #1":
                        this._Weapon.Accessory1Part = slot.Selected;
                        break;
                    case "Accessory #2":
                        this._Weapon.Accessory2Part = slot.Selected;
                        break;
                    case "Material":
                        this._Weapon.MaterialPart = slot.Selected;
                        break;
                }

                UpdateWeaponNameParts();
            }
            else if (this._Item != null)
            {
                switch (slot.Label)
                {
                    case "Alpha":
                        this._Item.AlphaPart = slot.Selected;
                        break;
                    case "Beta":
                        this._Item.BetaPart = slot.Selected;
                        break;
                    case "Gamma":
                        this._Item.GammaPart = slot.Selected;
                        break;
                    case "Delta":
                        this._Item.DeltaPart = slot.Selected;
                        break;
                    case "Epsilon":
                        this._Item.EpsilonPart = slot.Selected;
                        break;
                    case "Zeta":
                        this._Item.ZetaPart = slot.Selected;
                        break;
                    case "Eta":
                        this._Item.EtaPart = slot.Selected;
                        break;
                    case "Theta":
                        this._Item.ThetaPart = slot.Selected;
                        break;
                    case "Material":
                        this._Item.MaterialPart = slot.Selected;
                        break;
                }
            }

            RefreshStats();
        }

        // Keep the displayed name honest when barrel/accessory/
        // elemental change: title from the barrel (else the type),
        // prefix from barrel, then accessory, then elemental —
        // the same priority the picker build uses.
        private void UpdateWeaponNameParts()
        {
            WeaponPartDefinition barrel;
            if (InfoManager.WeaponParts.TryGetValue(this._Weapon.BarrelPart, out barrel) == true &&
                barrel.Titles != null && barrel.Titles.Count > 0)
            {
                this._Weapon.TitlePart = barrel.Titles[0];
            }

            string prefix = null;
            if (barrel != null && barrel.Prefixes != null && barrel.Prefixes.Count > 0)
            {
                prefix = barrel.Prefixes[0];
            }

            if (prefix == null)
            {
                WeaponPartDefinition accessory;
                if (InfoManager.WeaponParts.TryGetValue(this._Weapon.Accessory1Part, out accessory) == true &&
                    accessory.Prefixes != null && accessory.Prefixes.Count > 0)
                {
                    prefix = accessory.Prefixes[0];
                }
            }

            if (prefix == null)
            {
                WeaponPartDefinition elemental;
                if (InfoManager.WeaponParts.TryGetValue(this._Weapon.ElementalPart, out elemental) == true &&
                    elemental.Prefixes != null && elemental.Prefixes.Count > 0)
                {
                    prefix = elemental.Prefixes[0];
                }
            }

            this._Weapon.PrefixPart = prefix ?? "None";
        }

        private void RefreshStats()
        {
            this.StatLines.Clear();
            if (this._SelectedEntry == null)
            {
                return;
            }

            // Phase 1: TPS stat data lands in a follow-up batch.
            // Until then the card says so plainly instead of
            // showing Borderlands 2 numbers for Pre-Sequel gear.
            if (GameModules.Current.HasGearStats == false)
            {
                this.DisplayName = this._Weapon != null
                    ? PickerBuilder.WeaponDisplayName(this._Weapon)
                    : PickerBuilder.ItemDisplayName(this._Item);
                this.DetailText =
                    (this._Weapon != null
                         ? HybridViewModel.FriendlyPartName(this._Weapon.WeaponType) + " — " +
                           PickerBuilder.RarityForBalance(this._Weapon.Balance)
                         : this._SelectedEntry.Group) +
                    " — " + (PickerBuilder.DlcDisplayName(this._SelectedEntry.SetId) ?? "Base Game");
                this.StatLines.Add(new GearStatLine()
                {
                    Label = "Stat cards",
                    Value = "coming soon",
                    Detail = "Stat cards for " + GameModules.Current.DisplayName +
                        " are coming in a later update. Parts, levels and adding gear work now.",
                });
                this.GodRollText = string.Empty;
                this.ShowGodRoll = false;
                return;
            }

            GearStatResult stats;
            if (this._Weapon != null)
            {
                this.DisplayName = PickerBuilder.WeaponDisplayName(this._Weapon);
                this.DetailText =
                    HybridViewModel.FriendlyPartName(this._Weapon.WeaponType) + " — " +
                    PickerBuilder.RarityForBalance(this._Weapon.Balance) + " — " +
                    (PickerBuilder.DlcDisplayName(this._SelectedEntry.SetId) ?? "Base Game");
                stats = GearStatEngine.ComputeWeapon(this._Weapon, this._Level, this._Overpower);
                var godRoll = GodRollAnalyzer.Analyze(this._Weapon, this._Level, this._Overpower);
                this.GodRollText = GodRollAnalyzer.Describe(godRoll);
                this.ShowGodRoll = true;
            }
            else if (this._Item != null)
            {
                this.DisplayName = PickerBuilder.ItemDisplayName(this._Item);
                this.DetailText =
                    this._SelectedEntry.Group + " — " +
                    (PickerBuilder.DlcDisplayName(this._SelectedEntry.SetId) ?? "Base Game");
                stats = GearStatEngine.ComputeItem(this._Item, this._Level, this._Overpower);
                if (GearStatEngine.IsClassMod(this._Item) == true ||
                    GearStatEngine.IsRelic(this._Item) == true)
                {
                    var itemGodRoll = GodRollAnalyzer.AnalyzeItem(
                        this._Item, this._Level, this._Overpower);
                    this.GodRollText = GodRollAnalyzer.Describe(itemGodRoll);
                    this.ShowGodRoll = true;
                }
                else
                {
                    this.GodRollText = string.Empty;
                    this.ShowGodRoll = false;
                }
            }
            else
            {
                return;
            }

            // Custom Items: keep the catalog description/author
            // credit on the card next to the computed detail.
            if (this._SelectedEntry.Entry.Custom != null)
            {
                this.DetailText = this._SelectedEntry.Entry.DisplayName + " — " +
                    this.DetailText;
                if (string.IsNullOrEmpty(this._SelectedEntry.Entry.Detail) == false)
                {
                    this.DetailText += Environment.NewLine + this._SelectedEntry.Entry.Detail;
                }
            }

            foreach (var line in stats.Lines)
            {
                this.StatLines.Add(line);
            }

            this.PartEffectsText = string.Join(
                Environment.NewLine, stats.PartEffects.ToArray());
            this.Message = stats.Message ?? string.Empty;
        }

        private void ApplyBestBuild()
        {
            if (this._Item != null &&
                (GearStatEngine.IsClassMod(this._Item) == true ||
                 GearStatEngine.IsRelic(this._Item) == true))
            {
                var itemGodRoll = GodRollAnalyzer.AnalyzeItem(
                    this._Item, this._Level, this._Overpower);
                foreach (var slotResult in itemGodRoll.Slots)
                {
                    var slot = this.PartSlots.FirstOrDefault(s => s.Label == slotResult.Slot);
                    if (slot != null && slot.Selected != slotResult.BestPart)
                    {
                        slot.SetSelectedQuietly(slotResult.BestPart);
                        OnPartChanged(slot);
                    }
                }

                return;
            }

            if (this._Weapon == null)
            {
                return;
            }

            var godRoll = GodRollAnalyzer.Analyze(this._Weapon, this._Level, this._Overpower);
            foreach (var slotResult in godRoll.Slots)
            {
                var slot = this.PartSlots.FirstOrDefault(s => s.Label == slotResult.Slot);
                if (slot != null && slot.Selected != slotResult.BestPart)
                {
                    slot.SetSelectedQuietly(slotResult.BestPart);
                    OnPartChanged(slot);
                }
            }
        }

        private void AddCurrent(bool toBank)
        {
            var effectiveLevel = this._Level + this._Overpower;
            if (this._Weapon != null)
            {
                var weapon = new BaseWeapon(this._Weapon);
                weapon.ManufacturerGradeIndex = effectiveLevel;
                weapon.GameStage = effectiveLevel;
                if (toBank == true)
                {
                    this._AddWeaponToBank(weapon);
                }
                else
                {
                    this._AddWeaponToBackpack(weapon);
                }

                this.Message = this.DisplayName + " added to your " +
                               (toBank == true ? "Bank" : "Backpack") +
                               " at level " + this._Level +
                               (this._Overpower > 0 ? " OP" + this._Overpower : string.Empty) + ".";
            }
            else if (this._Item != null)
            {
                var item = new BaseItem(this._Item);
                item.ManufacturerGradeIndex = effectiveLevel;
                item.GameStage = effectiveLevel;
                if (toBank == true)
                {
                    this._AddItemToBank(item);
                }
                else
                {
                    this._AddItemToBackpack(item);
                }

                this.Message = this.DisplayName + " added to your " +
                               (toBank == true ? "Bank" : "Backpack") +
                               " at level " + this._Level +
                               (this._Overpower > 0 ? " OP" + this._Overpower : string.Empty) + ".";
            }
        }
    }
}
