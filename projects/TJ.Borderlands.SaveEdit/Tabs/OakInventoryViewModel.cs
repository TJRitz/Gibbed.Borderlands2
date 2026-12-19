// Borderlands 3 / Wonderlands Inventory panel (2026-12-18): the backpack
// summary, the equipped slots, and the character SDU levels.
// Item names and part editing need the serial decode tables
// (a later stream), so gear itself is preserved exactly as
// stored and this panel says so plainly instead of guessing
// at names. SDU levels are real edits and land on save.

using System.Collections.ObjectModel;
using TJ.Borderlands.GameInfo.Oak;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    internal sealed class OakEquippedSlotRow
    {
        public string SlotName { get; set; }
        public string ItemText { get; set; }
    }

    internal sealed class OakSduRow : TjPropertyChangedBase
    {
        private int _Level;

        public string Path { get; set; }
        public string DisplayName { get; set; }
        public string StockMaxText { get; set; }

        public int Level
        {
            get { return this._Level; }
            set
            {
                var clamped = value < 0 ? 0 : value;
                if (this._Level != clamped)
                {
                    this._Level = clamped;
                    this.NotifyOfPropertyChange(nameof(Level));
                }
            }
        }
    }

    [TjExport(typeof(OakInventoryViewModel))]
    internal class OakInventoryViewModel : TjPropertyChangedBase
    {
        private string _SummaryText = "No Save Open";

        public ObservableCollection<OakEquippedSlotRow> EquippedSlots { get; } =
            new ObservableCollection<OakEquippedSlotRow>();

        public ObservableCollection<OakSduRow> SduRows { get; } =
            new ObservableCollection<OakSduRow>();

        public string SummaryText
        {
            get { return this._SummaryText; }
            private set
            {
                if (this._SummaryText != value)
                {
                    this._SummaryText = value;
                    this.NotifyOfPropertyChange(nameof(SummaryText));
                }
            }
        }

        public void ImportData(OakSaveFile save)
        {
            this.EquippedSlots.Clear();
            int equipped = 0;
            foreach (var slot in save.EquippedSlots)
            {
                string itemText;
                if (slot.Enabled == false)
                {
                    itemText = "Slot Not Unlocked Yet";
                }
                else if (slot.InventoryIndex < 0)
                {
                    itemText = "Empty";
                }
                else
                {
                    itemText = "Item " + (slot.InventoryIndex + 1) +
                               " In The Backpack";
                    equipped++;
                }

                var slotName = OakData.SlotDisplayName(slot.SlotPath);
                if (save.Game == OakGame.Wonderlands && slotName == "Shield")
                {
                    slotName = "Ward";
                }

                this.EquippedSlots.Add(new OakEquippedSlotRow
                {
                    SlotName = slotName,
                    ItemText = itemText,
                });
            }

            this.SduRows.Clear();
            foreach (var sdu in save.SduList)
            {
                int stockMax = OakData.SduStockMaxLevel(
                    save.Game == OakGame.Wonderlands
                        ? TJ.Borderlands.GameInfo.GameKind.Wonderlands
                        : TJ.Borderlands.GameInfo.GameKind.Borderlands3,
                    sdu.Path);
                this.SduRows.Add(new OakSduRow
                {
                    Path = sdu.Path,
                    DisplayName = OakData.SduDisplayName(sdu.Path),
                    Level = sdu.Level,
                    StockMaxText = stockMax > 0
                        ? "Stock Max " + stockMax
                        : string.Empty,
                });
            }

            this.SummaryText =
                save.ItemCount + " Item(s) In The Backpack · " +
                equipped + " Equipped · Gear Names And Part Editing " +
                "Arrive With The Serial Decode Stream; Until Then " +
                "Every Item Is Preserved Exactly As Stored.";
        }

        public void ExportData(OakSaveFile save)
        {
            foreach (var row in this.SduRows)
            {
                save.SetSduLevel(row.Path, row.Level);
            }
        }

        public void ClearData()
        {
            this.EquippedSlots.Clear();
            this.SduRows.Clear();
            this.SummaryText = "No Save Open";
        }
    }
}
