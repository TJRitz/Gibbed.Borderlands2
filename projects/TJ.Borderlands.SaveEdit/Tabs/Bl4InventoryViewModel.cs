// Borderlands 4 Inventory panel (2026-12-19): backpack,
// equipped and Lost Loot item serials, shown decoded to
// their token text and editable as serial text. Same
// Inventory section slot as every other game. A changed
// serial must round-trip through the serial codec exactly
// before anything writes; part names and part editing are
// a later stream, so gear is never guessed at.

using System;
using System.Collections.ObjectModel;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    [TjExport(typeof(Bl4InventoryViewModel))]
    internal class Bl4InventoryViewModel : TjPropertyChangedBase
    {
        private string _SummaryText = string.Empty;
        private int _ActiveSlot;
        private long _ImportedActiveSlot;

        public ObservableCollection<Bl4SerialRow> SerialRows { get; } =
            new ObservableCollection<Bl4SerialRow>();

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

        public int ActiveSlot
        {
            get { return this._ActiveSlot; }
            set
            {
                var clamped = Math.Max(0, value);
                if (this._ActiveSlot != clamped)
                {
                    this._ActiveSlot = clamped;
                    this.NotifyOfPropertyChange(nameof(ActiveSlot));
                }
            }
        }

        public void ImportData(Oak2SaveFile save)
        {
            var yaml = save.YamlText;
            // Item serials only: activity records carry a
            // serial-shaped id that is not an item and must
            // never be edited as one.
            Bl4SaveFields.FillSerialRows(
                this.SerialRows, yaml, slot => slot.Container != "Activities");
            this._ImportedActiveSlot = Bl4SaveFields.GetLong(
                yaml, 0, "state", "inventory", "active_slot");
            this._ActiveSlot = Bl4SaveFields.ClampToBox(this._ImportedActiveSlot);
            this.NotifyOfPropertyChange(nameof(ActiveSlot));
            this.SummaryText =
                Bl4SaveFields.CountSerials(yaml, "Backpack") + " Backpack Item(s) · " +
                Bl4SaveFields.CountSerials(yaml, "Equipped") + " Equipped Item(s) · " +
                Bl4SaveFields.CountSerials(yaml, "Lost Loot") + " Lost Loot Item(s). " +
                "Serials decode to their token text as stored; edit a serial and " +
                "I prove it round-trips through the codec before saving. The bank " +
                "lives in profile.sav, on the Profile section.";
        }

        public void ExportData(Oak2SaveFile save)
        {
            var yaml = Bl4SaveFields.ExportSerialRows(save.YamlText, this.SerialRows);
            yaml = Bl4SaveFields.SetLongIfChanged(
                yaml, this._ActiveSlot, this._ImportedActiveSlot,
                "state", "inventory", "active_slot");
            save.YamlText = yaml;
        }

        public void ClearData()
        {
            this.SerialRows.Clear();
            this.SummaryText = string.Empty;
            this._ActiveSlot = 0;
            this.NotifyOfPropertyChange(nameof(ActiveSlot));
        }
    }
}
