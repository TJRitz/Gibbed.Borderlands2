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
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Data;
using Caliburn.Micro;
using TJ.Borderlands.SaveFormats.WillowTwo.Items;
using Gibbed.Borderlands2.GameInfo;
using Gibbed.Borderlands2.SaveEdit.Games;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal class BaseItemViewModel : PropertyChangedBase, IBaseSlotViewModel, ICustomUnknownSlot
    {
        private static readonly EnumerableComparer<object> _AssetListComparer;

        static BaseItemViewModel()
        {
            _AssetListComparer = new EnumerableComparer<object>();
        }

        private readonly BaseItem _Item;
        private string _DisplayName = "Unknown Item";
        private readonly bool _IsCustomUnknown;

        // Safe Load (2026-12-02): this item uses a balance, item
        // definition, manufacturer or part the editor's game data
        // does not know — custom/modded content. It is preserved
        // exactly as stored: part editing is disabled for it and
        // bulk operations skip it, because rewriting its parts
        // with stock ones would destroy the modded item in game.
        // Level edits stay available (they only touch the grade
        // bits).
        public bool IsCustomUnknown
        {
            get { return this._IsCustomUnknown; }
        }

        public bool IsPartEditingEnabled
        {
            get { return this._IsCustomUnknown == false; }
        }

        public string CustomUnknownNote
        {
            get
            {
                return "Custom/modded item — it uses parts or a balance this editor doesn't know, so it's kept exactly as stored. Part editing is off for this item; its level can still be changed.";
            }
        }

        public System.Windows.Visibility CustomUnknownVisibility
        {
            get
            {
                return this._IsCustomUnknown == true
                    ? System.Windows.Visibility.Visible
                    : System.Windows.Visibility.Collapsed;
            }
        }

        // Added 2026-12-01 (TJRitz fork): multi-select tick box (see
        // IBaseSlotViewModel). Backpack items inherit this; the old
        // duplicate on BackpackItemViewModel was removed so there is
        // one tick state, not two.
        private bool _IsTicked;

        public IPackableSlot BaseSlot
        {
            get { return this._Item; }
        }

        public System.Collections.ObjectModel.ObservableCollection<GearStatLine> StatLines { get; } =
            new System.Collections.ObjectModel.ObservableCollection<GearStatLine>();

        private string _StatNote = string.Empty;

        public string StatNote
        {
            get { return this._StatNote; }
            private set
            {
                if (this._StatNote == value)
                {
                    return;
                }

                this._StatNote = value;
                this.NotifyOfPropertyChange(nameof(StatNote));
            }
        }

        // God-Roll verdict + Apply Best Legal Build (1.4.3):
        // the verdict lives on the stat card and the button
        // under it applies the analyzer's best legal part per
        // slot — the Gear Browser's button, in the editor.
        private GodRollResult _GodRollResult;
        private bool _ShowGodRoll;

        public bool ShowGodRoll
        {
            get { return this._ShowGodRoll; }
            private set
            {
                if (this._ShowGodRoll == value)
                {
                    return;
                }

                this._ShowGodRoll = value;
                this.NotifyOfPropertyChange(nameof(ShowGodRoll));
            }
        }

        public void ApplyBestLegalBuild()
        {
            var result = this._GodRollResult;
            if (result == null || this._IsCustomUnknown == true)
            {
                return;
            }

            foreach (var slot in result.Slots)
            {
                switch (slot.Slot)
                {
                    case "Alpha":
                        if (this.AlphaPart != slot.BestPart) { this.AlphaPart = slot.BestPart; }
                        break;
                    case "Beta":
                        if (this.BetaPart != slot.BestPart) { this.BetaPart = slot.BestPart; }
                        break;
                    case "Gamma":
                        if (this.GammaPart != slot.BestPart) { this.GammaPart = slot.BestPart; }
                        break;
                    case "Delta":
                        if (this.DeltaPart != slot.BestPart) { this.DeltaPart = slot.BestPart; }
                        break;
                    case "Epsilon":
                        if (this.EpsilonPart != slot.BestPart) { this.EpsilonPart = slot.BestPart; }
                        break;
                    case "Zeta":
                        if (this.ZetaPart != slot.BestPart) { this.ZetaPart = slot.BestPart; }
                        break;
                    case "Eta":
                        if (this.EtaPart != slot.BestPart) { this.EtaPart = slot.BestPart; }
                        break;
                    case "Theta":
                        if (this.ThetaPart != slot.BestPart) { this.ThetaPart = slot.BestPart; }
                        break;
                    case "Material":
                        if (this.MaterialPart != slot.BestPart) { this.MaterialPart = slot.BestPart; }
                        break;
                }
            }
        }

        // Parts Guide apply (2026-12-06): one part slot from
        // the guide through the usual setters (warn-only for
        // out-of-pool parts, like the weapon side).
        public void ApplyGuidePart(string slot, string path)
        {
            switch (slot)
            {
                case "Alpha": this.AlphaPart = path; break;
                case "Beta": this.BetaPart = path; break;
                case "Gamma": this.GammaPart = path; break;
                case "Delta": this.DeltaPart = path; break;
                case "Epsilon": this.EpsilonPart = path; break;
                case "Zeta": this.ZetaPart = path; break;
                case "Eta": this.EtaPart = path; break;
                case "Theta": this.ThetaPart = path; break;
                case "Material": this.MaterialPart = path; break;
            }
        }

        private void RefreshStats()
        {
            this.StatLines.Clear();
            this._GodRollResult = null;
            this.ShowGodRoll = false;
            if (this._IsCustomUnknown == true)
            {
                this.StatNote = "Custom/modded item — no stat card for parts this editor doesn't know.";
                return;
            }

            if (GameModules.Current.HasGearStats == false)
            {
                this.StatNote = "Stat cards for " + GameModules.Current.DisplayName +
                    " are coming in a later update.";
                return;
            }

            try
            {
                var cap = GameModules.Current.LevelCap;
                var grade = this._Item.ManufacturerGradeIndex;
                var level = grade < 1 ? 1 : (grade > cap ? cap : grade);
                var overpower = grade > cap ? grade - cap : 0;
                if (overpower > 10)
                {
                    overpower = 10;
                }

                var stats = GearStatEngine.ComputeItem(this._Item, level, overpower);
                foreach (var line in stats.Lines)
                {
                    this.StatLines.Add(line);
                }

                this.StatNote = stats.Message ?? string.Empty;

                // God-Roll verdict on the card (1.4.3): same
                // analyzer the Gear Browser uses, recomputed on
                // every part change with the rest of the card.
                try
                {
                    var godRoll = GodRollAnalyzer.AnalyzeItem(this._Item, level, overpower);
                    this._GodRollResult = godRoll;
                    this.ShowGodRoll = godRoll.Slots.Count > 0;
                    foreach (var line in GodRollAnalyzer.ToStatLines(godRoll))
                    {
                        this.StatLines.Add(line);
                    }
                }
                catch (Exception)
                {
                    // A rating failure never takes the stat card
                    // down with it.
                }
            }
            catch (Exception)
            {
                this.StatLines.Clear();
                this.StatNote = "Stats couldn't be computed for this item.";
            }
        }

        public BaseItemViewModel(BaseItem item)
        {
            this._Item = item ?? throw new ArgumentNullException(nameof(item));

            // Safe Load (2026-12-02): detect custom/modded content
            // before anything else reads the item, so the sanity
            // warnings and the part-editing guards below can treat
            // it as preserve-verbatim from the start.
            this._IsCustomUnknown = CustomItemCheck.IsUnknownItem(item);

            IEnumerable<ItemDefinition> resources;
            resources = InfoManager.ItemBalance.Items
                .Where(kv => kv.Value.Item != null)
                .Select(kv => kv.Value.Item);
            resources = resources.Concat(
                InfoManager.ItemBalance.Items
                    .Where(kv => kv.Value.Items != null)
                    .SelectMany(bd => bd.Value.Items));

            var itemTypeFilters = new List<ItemTypeFilter>()
            {
                new ItemTypeFilter("All", ItemType.Unknown),
                new ItemTypeFilter(SlotDisplay.GetDisplayNameForItemType(ItemType.Artifact, GameModules.Current.Kind), ItemType.Artifact),
                new ItemTypeFilter(SlotDisplay.GetDisplayNameForItemType(ItemType.ClassMod, GameModules.Current.Kind),
                                   ItemType.ClassMod,
                                   ItemType.CrossDLCClassMod),
                new ItemTypeFilter(SlotDisplay.GetDisplayNameForItemType(ItemType.GrenadeMod, GameModules.Current.Kind), ItemType.GrenadeMod),
                new ItemTypeFilter(SlotDisplay.GetDisplayNameForItemType(ItemType.MissionItem, GameModules.Current.Kind), ItemType.MissionItem),
                new ItemTypeFilter(SlotDisplay.GetDisplayNameForItemType(ItemType.Shield, GameModules.Current.Kind), ItemType.Shield),
                new ItemTypeFilter(SlotDisplay.GetDisplayNameForItemType(ItemType.UsableCustomizationItem, GameModules.Current.Kind),
                                   ItemType.UsableCustomizationItem),
                new ItemTypeFilter(SlotDisplay.GetDisplayNameForItemType(ItemType.UsableItem, GameModules.Current.Kind), ItemType.UsableItem),
            };
            this._ItemTypeFilters = itemTypeFilters;

            // Sorted by item category first, so the grouped Item
            // drop-down lists its categories in picker order.
            this.ItemAssets = SanityCheckerSettings.IncludeCurrentValue(
                CreateAssetList(resources.Distinct().Select(t => t.ResourcePath)),
                this.Item)
                .OrderBy(itemPath => ItemCategoryGroupConverter.ItemCategoryGroupOrder(
                    ItemCategoryGroupConverter.ItemCategoryGroup(itemPath)))
                .ThenBy(itemPath => ItemCategoryGroupConverter.ItemCategoryGroup(itemPath), StringComparer.Ordinal)
                .ThenBy(itemPath => itemPath, StringComparer.Ordinal)
                .ToList();
            this.BuildBalanceAssets();
            this.UpdateDisplayName();

            // Added 2026-11-30 (TJRitz fork): the balance warnings below
            // must follow the "disable sanity checker" switch live. The
            // switch lives on the tab view models and only flips the static
            // flag, so this view model listens for the flag change through
            // a weak self-unsubscribing handler - the static event must
            // never keep a discarded slot view model alive.
            var weakSelf = new WeakReference(this);
            EventHandler sanityHandler = null;
            sanityHandler = (sender, e) =>
            {
                var viewModel = weakSelf.Target as BaseItemViewModel;
                if (viewModel != null)
                {
                    viewModel.UpdateBalanceWarnings();
                }
                else
                {
                    SanityCheckerSettings.IsEnabledChanged -= sanityHandler;
                }
            };
            SanityCheckerSettings.IsEnabledChanged += sanityHandler;

            // Stat card (Terry, 2026-12-04): same live card as
            // the weapon editor — what the selected item does,
            // computed from its parts and level.
            this.PropertyChanged += (sender, e) =>
            {
                if (e.PropertyName != nameof(StatNote) &&
                    e.PropertyName != nameof(ShowGodRoll))
                {
                    this.RefreshStats();
                }
            };
            this.RefreshStats();

            this._FilteredItemAssets = CollectionViewSource.GetDefaultView(this.ItemAssets);
            this._FilteredItemAssets.Filter += this.FilterItem;
            this._FilteredItemAssets.GroupDescriptions.Add(new PropertyGroupDescription(
                ".", new ItemCategoryGroupConverter()));

            ItemTypeFilter selectedItemFilter = null;
            if (InfoManager.Items.TryGetValue(item.Item, out var itemDef) == true)
            {
                selectedItemFilter = itemTypeFilters.SingleOrDefault(
                    itf =>
                    itf.Value == itemDef.Type ||
                    (itf.SecondValue != ItemType.Unknown && itf.SecondValue == itemDef.Type));
            }
            this.SelectedItemTypeFilter = selectedItemFilter ?? itemTypeFilters.First();
        }

        private bool FilterItem(object o)
        {
            var itemPath = o as string;
            if (itemPath == null)
            {
                return false;
            }

            if (itemPath == "None")
            {
                return true;
            }

            if (this._SelectedItemTypeFilter == null)
            {
                return false;
            }

            var selectedItemType = this._SelectedItemTypeFilter.Value;
            var selectedSecondItemType = this._SelectedItemTypeFilter.SecondValue;
            if (selectedItemType == ItemType.Unknown)
            {
                return true;
            }

            if (InfoManager.Items.TryGetValue(itemPath, out var item) == false)
            {
                return false;
            }

            if (selectedItemType == item.Type)
            {
                return true;
            }

            if (selectedSecondItemType != ItemType.Unknown && selectedSecondItemType == item.Type)
            {
                return true;
            }

            return false;
        }

        // The naming/category logic lives in SlotDisplay now, so
        // Search Saves shows exactly the names this list shows
        // (2026-12-01).
        private void UpdateDisplayName()
        {
            var name = SlotDisplay.ItemDisplayName(this._Item);

            // Safe Load (2026-12-02): mark custom/modded items in
            // the list so they are recognizable at a glance.
            if (this._IsCustomUnknown == true &&
                string.IsNullOrEmpty(name) == false &&
                name.EndsWith(" (custom)", StringComparison.Ordinal) == false)
            {
                name += " (custom)";
            }

            this.DisplayName = name;
        }

        #region Properties
        public string Item
        {
            get { return this._Item.Item; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.Item = value;
                this.NotifyOfPropertyChange(nameof(Item));
                // Modified 2026-11-29: the item's type (and so its group in
                // the backpack list) comes from this, so tell the list when
                // it changes (e.g. after an "All Parts" item sync).
                this.NotifyOfPropertyChange(nameof(DisplayGroup));
                this.NotifyOfPropertyChange(nameof(DisplayCategory));
                this.NotifyOfPropertyChange(nameof(DisplayCategoryOrder));
                this.BuildBalanceAssets();
                this.UpdateDisplayName();
            }
        }

        public string Balance
        {
            get { return this._Item.Balance; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.Balance = value;
                this.NotifyOfPropertyChange(nameof(Balance));
                this.BuildPartAssets();
            }
        }

        public string Manufacturer
        {
            get { return this._Item.Manufacturer; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.Manufacturer = value;
                this.NotifyOfPropertyChange(nameof(Manufacturer));
                this.UpdateBalanceWarnings();
            }
        }

        public int ManufacturerGradeIndex
        {
            get { return this._Item.ManufacturerGradeIndex; }
            set
            {
                this._Item.ManufacturerGradeIndex = value;
                this.NotifyOfPropertyChange(nameof(ManufacturerGradeIndex));
            }
        }

        public string AlphaPart
        {
            get { return this._Item.AlphaPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.AlphaPart = value;
                this.NotifyOfPropertyChange(nameof(AlphaPart));
                this.UpdateBalanceWarnings();
            }
        }

        public string BetaPart
        {
            get { return this._Item.BetaPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.BetaPart = value;
                this.NotifyOfPropertyChange(nameof(BetaPart));
                // Added 2026-12-01: this part feeds the black-rarity
                // verdict, so it recomputes like Alpha does.
                this.UpdateBalanceWarnings();
            }
        }

        public string GammaPart
        {
            get { return this._Item.GammaPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.GammaPart = value;
                this.NotifyOfPropertyChange(nameof(GammaPart));
                // Added 2026-12-01: this part feeds the black-rarity
                // verdict, so it recomputes like Alpha does.
                this.UpdateBalanceWarnings();
            }
        }

        public string DeltaPart
        {
            get { return this._Item.DeltaPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.DeltaPart = value;
                this.NotifyOfPropertyChange(nameof(DeltaPart));
                // Added 2026-12-01: this part feeds the black-rarity
                // verdict, so it recomputes like Alpha does.
                this.UpdateBalanceWarnings();
            }
        }

        public string EpsilonPart
        {
            get { return this._Item.EpsilonPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.EpsilonPart = value;
                this.NotifyOfPropertyChange(nameof(EpsilonPart));
                // Added 2026-12-01: this part feeds the black-rarity
                // verdict, so it recomputes like Alpha does.
                this.UpdateBalanceWarnings();
            }
        }

        public string ZetaPart
        {
            get { return this._Item.ZetaPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.ZetaPart = value;
                this.NotifyOfPropertyChange(nameof(ZetaPart));
                // Added 2026-12-01: this part feeds the black-rarity
                // verdict, so it recomputes like Alpha does.
                this.UpdateBalanceWarnings();
            }
        }

        public string EtaPart
        {
            get { return this._Item.EtaPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.EtaPart = value;
                this.NotifyOfPropertyChange(nameof(EtaPart));
                // Added 2026-12-01: this part feeds the black-rarity
                // verdict, so it recomputes like Alpha does.
                this.UpdateBalanceWarnings();
            }
        }

        public string ThetaPart
        {
            get { return this._Item.ThetaPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.ThetaPart = value;
                this.NotifyOfPropertyChange(nameof(ThetaPart));
                // Added 2026-12-01: this part feeds the black-rarity
                // verdict, so it recomputes like Alpha does.
                this.UpdateBalanceWarnings();
            }
        }

        public string MaterialPart
        {
            get { return this._Item.MaterialPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.MaterialPart = value;
                this.NotifyOfPropertyChange(nameof(MaterialPart));
                // Added 2026-12-01: this part feeds the black-rarity
                // verdict, so it recomputes like Alpha does.
                this.UpdateBalanceWarnings();
            }
        }

        public string PrefixPart
        {
            get { return this._Item.PrefixPart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.PrefixPart = value;
                this.NotifyOfPropertyChange(nameof(PrefixPart));
                this.UpdateDisplayName();
            }
        }

        public string TitlePart
        {
            get { return this._Item.TitlePart; }
            set
            {
                // A null/empty pushback from a rebinding ComboBox is
                // never a real choice (the user clears with "None"),
                // so ignore it instead of wiping the part.
                if (string.IsNullOrEmpty(value) == true)
                {
                    return;
                }
                // Safe Load: a custom/modded item's parts are
                // preserve-verbatim (see IsCustomUnknown).
                if (this._IsCustomUnknown == true)
                {
                    return;
                }
                this._Item.TitlePart = value;
                this.NotifyOfPropertyChange(nameof(TitlePart));
                this.UpdateDisplayName();
            }
        }

        public int GameStage
        {
            get { return this._Item.GameStage; }
            set
            {
                this._Item.GameStage = value;
                this.NotifyOfPropertyChange(nameof(GameStage));
            }
        }

        public int UniqueId
        {
            get { return this._Item.UniqueId; }
            set
            {
                this._Item.UniqueId = value;
                this.NotifyOfPropertyChange(nameof(UniqueId));
            }
        }

        public int AssetLibrarySetId
        {
            get { return this._Item.AssetLibrarySetId; }
            set
            {
                this._Item.AssetLibrarySetId = value;
                this.NotifyOfPropertyChange(nameof(AssetLibrarySetId));
            }
        }
        #endregion Properties

        #region Display Properties
        public string AssetLibrarySetName
        {
            get
            {
                if (this.AssetLibrarySetId == 0)
                {
                    return "Base Game";
                }

                var package = InfoManager.DownloadablePackages
                    .Items
                    .Select(kv => kv.Value)
                    .FirstOrDefault(dp => dp.Id == this.AssetLibrarySetId);
                if (package == null)
                {
                    return $"(unknown #{this.AssetLibrarySetId})";
                }

                return $"{package.DisplayName} (#{this.AssetLibrarySetId})";
            }
        }

        public virtual string DisplayName
        {
            get { return this._DisplayName; }
            private set
            {
                this._DisplayName = value;
                this.NotifyOfPropertyChange(nameof(DisplayName));
            }
        }

        public bool IsTicked
        {
            get { return this._IsTicked; }
            set
            {
                this._IsTicked = value;
                this.NotifyOfPropertyChange(nameof(IsTicked));
            }
        }

        // Modified 2026-11-30 (TJRitz fork): the list groups in two levels —
        // Weapons / Items / Equipped on top, then the kind inside it. The
        // kind used to be DisplayGroup itself; it is DisplayCategory now,
        // so the top level stays "Items (n)" with the overall total.
        public virtual string DisplayGroup
        {
            get { return "Items"; }
        }

        public virtual int DisplayGroupOrder
        {
            get { return 2; }
        }

        public virtual string DisplayCategory
        {
            get
            {
                return SlotDisplay.ItemCategory(
                    this._Item, GameModules.Current.Kind);
            }
        }

        public virtual int DisplayCategoryOrder
        {
            get
            {
                return SlotDisplay.ItemCategoryOrder(this._Item);
            }
        }
        #endregion

        #region Assets
        // Internal so the Hybrid tab can build its unfiltered item
        // lists from the same helper (the weapon side already does
        // this with BaseWeaponViewModel.CreateAssetList).
        internal static IEnumerable<string> CreateAssetList(IEnumerable<string> items)
        {
            var list = new List<string>()
            {
                "None",
            };

            if (items != null)
            {
                object convert(string str)
                {
                    if (int.TryParse(str, out var value) == true)
                    {
                        return value;
                    }
                    return str;
                }
                list.AddRange(items
                    .Distinct()
                    // Added 2026-11-30 (TJRitz fork): drop real "_None"
                    // parts (SG_Sight_None, ...) - the "None" entry
                    // above already is that choice, and keeping both
                    // shows two identical "None" rows in the drop-down.
                    .Where(s => SanityCheckerSettings.IsNonePart(s) == false)
                    .OrderBy(s => Regex.Split(s.Replace(" ", ""), "([0-9]+)").Select(convert), _AssetListComparer));
            }

            return list;
        }

        // Added 2026-11-30 (TJRitz fork): wrap a flat asset list in a
        // grouped view for the drop-downs, so the long lists show in
        // sections instead of one flat wall. The source is sorted by
        // (group order, group name, path), so the groups come out in
        // their intended order and the items inside each group are
        // alphabetical. Grouping is a PropertyGroupDescription on the
        // item itself (".") with the converter that names the group.
        private static string GroupName(IValueConverter converter, string path)
        {
            return converter.Convert(path, typeof(string), null, CultureInfo.InvariantCulture) as string ?? "Other";
        }

        private static ICollectionView GroupedAssets(IEnumerable<string> assets, IValueConverter converter, Func<string, int> groupOrder)
        {
            var list = assets
                .OrderBy(p => groupOrder(GroupName(converter, p)))
                .ThenBy(p => GroupName(converter, p), StringComparer.Ordinal)
                .ThenBy(p => p, StringComparer.Ordinal)
                .ToList();
            var view = new ListCollectionView(list);
            view.GroupDescriptions.Add(new PropertyGroupDescription(".", converter));
            return view;
        }

        #region Fields
        private IEnumerable<string> _ItemAssets;
        private readonly IEnumerable<ItemTypeFilter> _ItemTypeFilters;
        private ItemTypeFilter _SelectedItemTypeFilter;
        private readonly ICollectionView _FilteredItemAssets;

        private ICollectionView _BalanceAssets;
        private IEnumerable<string> _ManufacturerAssets;
        private ICollectionView _AlphaPartAssets;
        private ICollectionView _BetaPartAssets;
        private ICollectionView _GammaPartAssets;
        private ICollectionView _DeltaPartAssets;
        private ICollectionView _EpsilonPartAssets;
        private ICollectionView _ZetaPartAssets;
        private ICollectionView _EtaPartAssets;
        private ICollectionView _ThetaPartAssets;
        private ICollectionView _MaterialPartAssets;

        // Added 2026-11-30 (TJRitz fork): the current balance's own lists,
        // for the "doesn't match the balance" warnings. The drop-down lists
        // above are pooled across the item, so they cannot tell a
        // cross-balance pick from a legal one.
        private List<string> _BalanceManufacturers;
        private List<string> _BalanceAlphaParts;
        private List<string> _PooledAlphaParts;

        // Added 2026-12-01 (TJRitz fork): the balance's lists for the
        // remaining slots, plus the item/balance pair verdict, for
        // the whole-slot black-rarity check below. Beta..Theta and
        // Material have no pooled list and no per-part warning of
        // their own (their drop-downs are balance-only), but an
        // illegal part in any of them is what makes an item
        // black-rarity, so the verdict needs their lists too.
        private List<string> _BalanceBetaParts;
        private List<string> _BalanceGammaParts;
        private List<string> _BalanceDeltaParts;
        private List<string> _BalanceEpsilonParts;
        private List<string> _BalanceZetaParts;
        private List<string> _BalanceEtaParts;
        private List<string> _BalanceThetaParts;
        private List<string> _BalanceMaterialParts;
        private bool _ItemBalancePairIllegal;
        private bool _FailsSanityCheck;
        private bool _ManufacturerNotInBalance;
        private bool _AlphaPartNotInBalance;
        #endregion

        #region Properties
        public IEnumerable<ItemTypeFilter> ItemTypeFilters
        {
            get { return this._ItemTypeFilters; }
        }

        public ItemTypeFilter SelectedItemTypeFilter
        {
            get { return this._SelectedItemTypeFilter; }
            set
            {
                this._SelectedItemTypeFilter = value;
                this.NotifyOfPropertyChange(nameof(SelectedItemTypeFilter));
                this.FilteredItemAssets.Refresh();
            }
        }

        public IEnumerable<string> ItemAssets
        {
            get { return this._ItemAssets; }
            private set
            {
                this._ItemAssets = value;
                this.NotifyOfPropertyChange(nameof(ItemAssets));
            }
        }

        public ICollectionView FilteredItemAssets
        {
            get { return this._FilteredItemAssets; }
        }

        public ICollectionView BalanceAssets
        {
            get { return this._BalanceAssets; }
            private set
            {
                this._BalanceAssets = value;
                this.NotifyOfPropertyChange(nameof(BalanceAssets));
            }
        }

        public IEnumerable<string> ManufacturerAssets
        {
            get { return this._ManufacturerAssets; }
            private set
            {
                this._ManufacturerAssets = value;
                this.NotifyOfPropertyChange(nameof(ManufacturerAssets));
            }
        }

        public ICollectionView AlphaPartAssets
        {
            get { return this._AlphaPartAssets; }
            private set
            {
                this._AlphaPartAssets = value;
                this.NotifyOfPropertyChange(nameof(AlphaPartAssets));
            }
        }

        public ICollectionView BetaPartAssets
        {
            get { return this._BetaPartAssets; }
            private set
            {
                this._BetaPartAssets = value;
                this.NotifyOfPropertyChange(nameof(BetaPartAssets));
            }
        }

        public ICollectionView GammaPartAssets
        {
            get { return this._GammaPartAssets; }
            private set
            {
                this._GammaPartAssets = value;
                this.NotifyOfPropertyChange(nameof(GammaPartAssets));
            }
        }

        public ICollectionView DeltaPartAssets
        {
            get { return this._DeltaPartAssets; }
            private set
            {
                this._DeltaPartAssets = value;
                this.NotifyOfPropertyChange(nameof(DeltaPartAssets));
            }
        }

        public ICollectionView EpsilonPartAssets
        {
            get { return this._EpsilonPartAssets; }
            private set
            {
                this._EpsilonPartAssets = value;
                this.NotifyOfPropertyChange(nameof(EpsilonPartAssets));
            }
        }

        public ICollectionView ZetaPartAssets
        {
            get { return this._ZetaPartAssets; }
            private set
            {
                this._ZetaPartAssets = value;
                this.NotifyOfPropertyChange(nameof(ZetaPartAssets));
            }
        }

        public ICollectionView EtaPartAssets
        {
            get { return this._EtaPartAssets; }
            private set
            {
                this._EtaPartAssets = value;
                this.NotifyOfPropertyChange(nameof(EtaPartAssets));
            }
        }

        public ICollectionView ThetaPartAssets
        {
            get { return this._ThetaPartAssets; }
            private set
            {
                this._ThetaPartAssets = value;
                this.NotifyOfPropertyChange(nameof(ThetaPartAssets));
            }
        }

        public ICollectionView MaterialPartAssets
        {
            get { return this._MaterialPartAssets; }
            private set
            {
                this._MaterialPartAssets = value;
                this.NotifyOfPropertyChange(nameof(MaterialPartAssets));
            }
        }

        // Added 2026-11-30 (TJRitz fork): true when the picked value is
        // legal for the item but not for this item's balance. Bound to the
        // warning icon next to the Manufacturer/Alpha rows. False when the
        // sanity checker is disabled.
        public bool ManufacturerNotInBalance
        {
            get { return this._ManufacturerNotInBalance; }
            private set
            {
                if (this._ManufacturerNotInBalance == value)
                {
                    return;
                }

                this._ManufacturerNotInBalance = value;
                this.NotifyOfPropertyChange(nameof(ManufacturerNotInBalance));
            }
        }

        public bool AlphaPartNotInBalance
        {
            get { return this._AlphaPartNotInBalance; }
            private set
            {
                if (this._AlphaPartNotInBalance == value)
                {
                    return;
                }

                this._AlphaPartNotInBalance = value;
                this.NotifyOfPropertyChange(nameof(AlphaPartNotInBalance));
            }
        }

        // Added 2026-12-01 (TJRitz fork): the sanity checker's verdict
        // for the whole item — true when the checker is on and the
        // item is black-rarity: an illegal manufacturer or part for
        // its balance (every slot, Alpha through Theta plus Material),
        // or an item/balance pair the game data rejects. Computed in
        // UpdateBalanceWarnings from the same balance lists as the
        // per-part warnings above, so the list highlight is the same
        // verdict the detail view warns from. A custom
        // (modded) item or balance is not black-rarity — it groups
        // under Custom Items instead — and "None" parts never fail,
        // exactly like the warnings. False when the sanity checker is
        // disabled.
        public bool FailsSanityCheck
        {
            get { return this._FailsSanityCheck; }
            private set
            {
                if (this._FailsSanityCheck == value)
                {
                    return;
                }

                this._FailsSanityCheck = value;
                this.NotifyOfPropertyChange(nameof(FailsSanityCheck));
            }
        }
        #endregion

        private readonly string[] _NoneAssets = new[]
        {
            "None"
        };

        // Added 2026-11-30 (TJRitz fork): recompute the balance warnings.
        // A pick warns when it is not in the current balance's own list;
        // "None" never warns, and there is no warning at all when there is
        // no valid balance to compare against. The Alpha warning is exclusive
        // with the existing icon: it only fires for a part that IS valid for
        // the item, so the old icon, bound to the pooled list, stays the one
        // that flags parts from another item or made-up values.
        //
        // Modified 2026-12-01: the per-slot test is the shared
        // SanityCheckerSettings.IsIllegalForBalance, which also treats
        // a stored "_None" part as "no part" (the drop-downs and the
        // old icon's converter already do). The whole-slot
        // FailsSanityCheck verdict is computed here too, from the same
        // lists: it drops the pooled-list condition (a part from
        // another item or a made-up value is illegal for the balance
        // whether or not the pool knows it), adds Beta..Theta and
        // Material, and adds the item/balance pair verdict from
        // BuildPartAssets.
        private void UpdateBalanceWarnings()
        {
            // Safe Load (2026-12-02): a custom/modded item is not a
            // sanity failure. Its parts cannot be judged against
            // stock pools, so it carries the custom marker instead
            // of black-rarity warnings — warned about, never
            // "fixed" or deleted.
            if (this._IsCustomUnknown == true)
            {
                this.ManufacturerNotInBalance = false;
                this.AlphaPartNotInBalance = false;
                this.FailsSanityCheck = false;
                return;
            }

            var enabled = SanityCheckerSettings.IsEnabled;
            this.ManufacturerNotInBalance = enabled &&
                SanityCheckerSettings.IsIllegalForBalance(this.Manufacturer, this._BalanceManufacturers);
            this.AlphaPartNotInBalance = enabled &&
                SanityCheckerSettings.IsIllegalForBalance(this.AlphaPart, this._BalanceAlphaParts) &&
                this._PooledAlphaParts != null &&
                this._PooledAlphaParts.Contains(this.AlphaPart) == true;
            this.FailsSanityCheck = enabled && (
                this._ItemBalancePairIllegal == true ||
                SanityCheckerSettings.IsIllegalForBalance(this.Manufacturer, this._BalanceManufacturers) ||
                SanityCheckerSettings.IsIllegalForBalance(this.AlphaPart, this._BalanceAlphaParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.BetaPart, this._BalanceBetaParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.GammaPart, this._BalanceGammaParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.DeltaPart, this._BalanceDeltaParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.EpsilonPart, this._BalanceEpsilonParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.ZetaPart, this._BalanceZetaParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.EtaPart, this._BalanceEtaParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.ThetaPart, this._BalanceThetaParts) ||
                SanityCheckerSettings.IsIllegalForBalance(this.MaterialPart, this._BalanceMaterialParts));
        }

        // Added 2026-12-01 (TJRitz fork): is the stored item/balance
        // pair one the game data rejects? A known item paired with a
        // balance that is not suitable for it is black-rarity even
        // when every part happens to fit. An item or balance the game
        // data does not know is custom (modded) content, not
        // black-rarity: it groups under Custom Items and its parts
        // cannot be checked. A blank item or balance is an item still
        // being built, so it never fails here.
        private bool ComputeItemBalancePairIllegal()
        {
            if (string.IsNullOrEmpty(this.Item) == true ||
                this.Item == "None" ||
                string.IsNullOrEmpty(this.Balance) == true ||
                this.Balance == "None")
            {
                return false;
            }

            if (InfoManager.Items.TryGetValue(this.Item, out var item) == false ||
                InfoManager.ItemBalance.TryGetValue(this.Balance, out var balanceDefinition) == false)
            {
                return false;
            }

            return balanceDefinition.IsSuitableFor(item) == false;
        }

        private void BuildBalanceAssets()
        {
            if (InfoManager.Items.TryGetValue(this.Item, out var item) == true)
            {
                this.BalanceAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(
                        CreateAssetList(InfoManager.ItemBalance.Items
                            .Where(kv => kv.Value.IsSuitableFor(item) == true)
                            .Select(kv => kv.Key)),
                        this.Balance),
                    new ItemBalanceCategoryGroupConverter(),
                    ItemBalanceCategoryGroupConverter.ItemBalanceCategoryGroupOrder);
            }
            else
            {
                this.BalanceAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(
                        CreateAssetList(null),
                        this.Balance),
                    new ItemBalanceCategoryGroupConverter(),
                    ItemBalanceCategoryGroupConverter.ItemBalanceCategoryGroupOrder);
            }

            this.BuildPartAssets();
        }

        private void BuildPartAssets()
        {
            // Same as weapons: an item and a balance can each be valid while
            // the pair is illegal, and Create throws on an illegal pair - so
            // an unsuitable pair falls back to the None+current lists.
            if (InfoManager.Items.TryGetValue(this.Item, out var item) == false ||
                this.BalanceAssets.Cast<string>().Contains(this.Balance) == false ||
                InfoManager.ItemBalance.TryGetValue(this.Balance, out var itemBalance) == false ||
                this.Balance == "None" ||
                itemBalance.IsSuitableFor(item) == false)
            {
                this.ManufacturerAssets = SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.Manufacturer);
                this.AlphaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.AlphaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.AlphaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.AlphaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.BetaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.BetaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.GammaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.GammaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.DeltaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.DeltaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.EpsilonPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.EpsilonPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.ZetaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.ZetaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.EtaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.EtaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.ThetaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.ThetaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.MaterialPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(_NoneAssets, this.MaterialPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this._BalanceManufacturers = null;
                this._BalanceAlphaParts = null;
                this._PooledAlphaParts = null;
                this._BalanceBetaParts = null;
                this._BalanceGammaParts = null;
                this._BalanceDeltaParts = null;
                this._BalanceEpsilonParts = null;
                this._BalanceZetaParts = null;
                this._BalanceEtaParts = null;
                this._BalanceThetaParts = null;
                this._BalanceMaterialParts = null;
                // Added 2026-12-01: this fallback is also where an
                // illegal item/balance pair lands — record it for the
                // black-rarity verdict (custom items/balances and
                // blanks compute to false inside the helper).
                this._ItemBalancePairIllegal = this.ComputeItemBalancePairIllegal();
                this.UpdateBalanceWarnings();
            }
            else
            {
                var balance = itemBalance.Create(item);

                // Added 2026-11-30 (TJRitz fork): Manufacturer and Alpha are
                // pooled across every balance of this item, not just the
                // selected balance - Terry wants to pick any manufacturer or
                // body for an item and let the sanity checker warn about a
                // mismatch instead of locking the list. (Alpha is the items'
                // body slot: shields Alpha=Body, class mods Alpha=
                // Specialization.) Every other slot stays balance-driven.
                var manufacturers = new List<string>();
                var alphaParts = new List<string>();
                foreach (var kv in InfoManager.ItemBalance.Items)
                {
                    if (kv.Value.IsSuitableFor(item) == false)
                    {
                        continue;
                    }

                    ItemBalanceDefinition pooledBalance;
                    try
                    {
                        pooledBalance = kv.Value.Create(item);
                    }
                    catch (ResourceNotFoundException)
                    {
                        continue;
                    }

                    if (pooledBalance.Manufacturers != null)
                    {
                        manufacturers.AddRange(pooledBalance.Manufacturers);
                    }

                    alphaParts.AddRange(pooledBalance.Parts.AlphaParts);
                }

                // The balance's own lists, for the warnings above: the
                // pooled lists cannot tell a cross-balance pick from a
                // legal one. A null Manufacturers list means the balance
                // declares none, so it is treated as empty.
                this._BalanceManufacturers = balance.Manufacturers != null
                    ? new List<string>(balance.Manufacturers)
                    : new List<string>();
                this._BalanceAlphaParts = balance.Parts.AlphaParts != null
                    ? new List<string>(balance.Parts.AlphaParts)
                    : new List<string>();
                this._PooledAlphaParts = alphaParts;
                // Added 2026-12-01: the remaining slots' lists and the
                // pair verdict for FailsSanityCheck. Reaching this
                // branch means the pair is suitable, so the pair
                // verdict is false by construction.
                this._BalanceBetaParts = balance.Parts.BetaParts != null
                    ? new List<string>(balance.Parts.BetaParts)
                    : new List<string>();
                this._BalanceGammaParts = balance.Parts.GammaParts != null
                    ? new List<string>(balance.Parts.GammaParts)
                    : new List<string>();
                this._BalanceDeltaParts = balance.Parts.DeltaParts != null
                    ? new List<string>(balance.Parts.DeltaParts)
                    : new List<string>();
                this._BalanceEpsilonParts = balance.Parts.EpsilonParts != null
                    ? new List<string>(balance.Parts.EpsilonParts)
                    : new List<string>();
                this._BalanceZetaParts = balance.Parts.ZetaParts != null
                    ? new List<string>(balance.Parts.ZetaParts)
                    : new List<string>();
                this._BalanceEtaParts = balance.Parts.EtaParts != null
                    ? new List<string>(balance.Parts.EtaParts)
                    : new List<string>();
                this._BalanceThetaParts = balance.Parts.ThetaParts != null
                    ? new List<string>(balance.Parts.ThetaParts)
                    : new List<string>();
                this._BalanceMaterialParts = balance.Parts.MaterialParts != null
                    ? new List<string>(balance.Parts.MaterialParts)
                    : new List<string>();
                this._ItemBalancePairIllegal = false;
                this.ManufacturerAssets = SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(manufacturers), this.Manufacturer);
                this.AlphaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(alphaParts), this.AlphaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.BetaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.BetaParts), this.BetaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.GammaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.GammaParts), this.GammaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.DeltaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.DeltaParts), this.DeltaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.EpsilonPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.EpsilonParts), this.EpsilonPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.ZetaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.ZetaParts), this.ZetaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.EtaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.EtaParts), this.EtaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.ThetaPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.ThetaParts), this.ThetaPart),
                    new ItemPartFamilyGroupConverter(),
                    ItemPartFamilyGroupConverter.ItemPartFamilyGroupOrder);
                this.MaterialPartAssets = GroupedAssets(
                    SanityCheckerSettings.IncludeCurrentValue(CreateAssetList(balance.Parts.MaterialParts), this.MaterialPart),
                    new PartManufacturerGroupConverter(),
                    PartManufacturerGroupConverter.PartManufacturerGroupOrder);
                this.UpdateBalanceWarnings();
            }
        }
        #endregion
    }

    // Added 2026-11-30 (TJRitz fork): group names for the categorized
    // item drop-downs. Item slots group by the part's own functional
    // family (shields Alpha=Body, Beta=Battery, Gamma=Capacitor,
    // Delta=Accessory, Material=material; class mods Alpha=
    // Specialization, Beta/Gamma=Primary Stat; grenades Alpha=Payload,
    // Beta=Delivery, Gamma=Trigger, Eta=Child Count, Zeta=Damage
    // Radius, Theta=Status Damage; relics Alpha..Delta=Relic Effect),
    // the Item/Balance lists group by item category, and Material
    // groups by manufacturer through the shared converter. "Other"
    // is honest: a part lands there only when no group can be derived
    // from its path.
    public sealed class ItemPartFamilyGroupConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return ItemPartFamilyGroup(value as string);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        public static string ItemPartFamilyGroup(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return "Other";
            }

            if (path == "None")
            {
                return "None";
            }

            var lastSegment = path;
            var dotIndex = path.LastIndexOf('.');
            if (dotIndex >= 0 && dotIndex + 1 < path.Length)
            {
                lastSegment = path.Substring(dotIndex + 1);
            }

            var tokens = lastSegment.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0)
            {
                return "Other";
            }

            string stem;
            if (tokens[0] == "Iris" || tokens[0] == "Gladiolus" || tokens[0] == "Orchid" ||
                tokens[0] == "Aster" || tokens[0] == "Anemone")
            {
                // A DLC word leads the name (seraph/raid parts): the
                // functional word is the last token, e.g.
                // Iris_Seraph_GrenadeMod_Crossfire_Part_Damage6 -> Damage.
                // The trailing digit run is a grade/index, not a
                // family of its own (Grade 8-15 would be 8 one-item
                // groups) - strip it, as the accessory stems do.
                stem = tokens[tokens.Length - 1];
                stem = Regex.Replace(stem, "[0-9]+$", string.Empty);
            }
            else
            {
                stem = tokens[0];
                // A single trailing digit is a grade/index suffix
                // (Body1 -> Body); a longer digit run is part of the
                // name (PrimaryStat02 -> Primary Stat 2).
                if (stem.Length > 1 &&
                    char.IsDigit(stem[stem.Length - 1]) == true &&
                    char.IsDigit(stem[stem.Length - 2]) == false)
                {
                    stem = stem.Substring(0, stem.Length - 1);
                }
            }

            if (stem == "EnableFirst" || stem == "EnableSecond" ||
                stem == "EnableThird" || stem == "EnableFourth")
            {
                return "Relic Effect";
            }

            if (stem == "Spec")
            {
                return "Specialization";
            }

            var pretty = PrettifyPartFamilyStem(stem);
            if (string.IsNullOrEmpty(pretty) == true)
            {
                return "Other";
            }

            return pretty;
        }

        // Group order for the drop-downs: "None" first, families
        // alphabetical (0, so the sort falls through to the family
        // name), "Other" last.
        public static int ItemPartFamilyGroupOrder(string group)
        {
            if (group == "None")
            {
                return -1;
            }

            if (group == "Other")
            {
                return 100;
            }

            return 0;
        }

        // "ChildCount" -> "Child Count", "PrimaryStat02" -> "Primary
        // Stat 2", "CandyPart" -> "Candy".
        private static string PrettifyPartFamilyStem(string stem)
        {
            if (string.IsNullOrEmpty(stem) == true)
            {
                return string.Empty;
            }

            // A space before a capital that follows a lowercase letter.
            var pretty = Regex.Replace(stem, "([a-z])([A-Z])", "$1 $2");
            // Digit runs become their own word, without leading zeros.
            pretty = Regex.Replace(pretty, "[0-9]+", match =>
            {
                var digits = match.Value.TrimStart('0');
                return " " + (digits.Length == 0 ? "0" : digits) + " ";
            });
            pretty = Regex.Replace(pretty, "\\s+", " ").Trim();
            if (pretty.EndsWith(" Part", StringComparison.Ordinal) == true)
            {
                pretty = pretty.Substring(0, pretty.Length - " Part".Length);
            }

            return pretty;
        }
    }

    /// <summary>
    /// Maps an item path to its picker category, for grouping the Item
    /// drop-down (class mods split per Vault Hunter, everything else
    /// by item type). An unknown path honestly goes in "Other".
    /// </summary>
    public sealed class ItemCategoryGroupConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return ItemCategoryGroup(value as string);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        public static string ItemCategoryGroup(string itemPath)
        {
            if (string.IsNullOrEmpty(itemPath) == true)
            {
                return "Other";
            }

            if (itemPath == "None")
            {
                return "None";
            }

            if (InfoManager.Items.TryGetValue(itemPath, out var itemDef) == false)
            {
                return "Other";
            }

            return PickerBuilder.ItemGroupName(itemDef, itemPath);
        }

        // Group order for the drop-downs: "None" first, then the
        // picker order (hunters' class mods, Relics, Shields, Grenade
        // Mods, Usable Items, Customizations, Mission Items), "Other" last.
        public static int ItemCategoryGroupOrder(string group)
        {
            if (group == "None")
            {
                return -1;
            }

            return PickerBuilder.ItemGroupOrder(group);
        }
    }

    /// <summary>
    /// Maps an item balance path to the category of the item it
    /// covers, for grouping the Balance drop-down. The balance is
    /// resolved through its base chain the way
    /// PickerBuilder.ResolveItemPaths does; a balance that covers no
    /// item honestly goes in "Other".
    /// </summary>
    public sealed class ItemBalanceCategoryGroupConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return ItemBalanceCategoryGroup(value as string);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }

        public static string ItemBalanceCategoryGroup(string balancePath)
        {
            if (string.IsNullOrEmpty(balancePath) == true)
            {
                return "Other";
            }

            if (balancePath == "None")
            {
                return "None";
            }

            if (InfoManager.ItemBalance.TryGetValue(balancePath, out var balance) == false)
            {
                return "Other";
            }

            var itemPaths = PickerBuilder.ResolveItemPaths(balance);
            if (itemPaths == null || itemPaths.Count == 0)
            {
                return "Other";
            }

            return ItemCategoryGroupConverter.ItemCategoryGroup(itemPaths[0]);
        }

        // Same order as the item categories.
        public static int ItemBalanceCategoryGroupOrder(string group)
        {
            return ItemCategoryGroupConverter.ItemCategoryGroupOrder(group);
        }
    }

}
