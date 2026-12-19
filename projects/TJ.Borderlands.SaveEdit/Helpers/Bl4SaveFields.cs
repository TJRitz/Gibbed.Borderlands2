// Borderlands 4 panel helpers (2026-12-19): the shared
// read / splice rules behind the Bl4 Character, Inventory,
// Progress and Profile panels. Every edit is a YAML
// text-splice (Oak2Yaml): only a field the player actually
// changed is rewritten, only when the save already carries
// that field, and everything else in the payload stays
// byte-for-byte as stored. Values past the editor's number
// boxes are shown as stored and preserved — warn, never
// block, never clamp behind the player's back.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using TJ.Borderlands.SaveFormats;

namespace TJ.Borderlands.SaveEdit
{
    // One editable item serial row (backpack, equipped,
    // bank, Lost Loot). The decoded token text is shown as
    // stored; part names are a later stream.
    internal sealed class Bl4SerialRow : TjPropertyChangedBase
    {
        private string _Serial;

        public int Ordinal { get; set; }
        public string Container { get; set; }
        public string Slot { get; set; }
        public string OriginalSerial { get; set; }

        public string SlotText
        {
            get
            {
                return string.IsNullOrEmpty(this.Slot) == true
                    ? this.Container
                    : this.Container + " " + this.Slot.Replace('_', ' ');
            }
        }

        public string Serial
        {
            get { return this._Serial; }
            set
            {
                var trimmed = (value ?? string.Empty).Trim();
                if (this._Serial != trimmed)
                {
                    this._Serial = trimmed;
                    this.NotifyOfPropertyChange(nameof(Serial));
                    this.NotifyOfPropertyChange(nameof(DecodedText));
                }
            }
        }

        public string DecodedText
        {
            get
            {
                string error;
                if (Oak2Serial.TryValidate(this._Serial, out error) == false)
                {
                    return error;
                }
                try
                {
                    return Oak2Serial.DecodeToText(this._Serial);
                }
                catch (Exception ex)
                {
                    return ex.Message;
                }
            }
        }

        public bool IsChanged
        {
            get { return this._Serial != this.OriginalSerial; }
        }
    }

    internal static class Bl4SaveFields
    {
        public static long GetLong(string yaml, long fallback, params string[] path)
        {
            long value;
            return long.TryParse(
                Oak2Yaml.GetScalar(yaml, path),
                NumberStyles.Integer, CultureInfo.InvariantCulture,
                out value) == true
                ? value
                : fallback;
        }

        public static long GetListEntryLong(
            string yaml, string typeValue, string field, long fallback,
            params string[] listPath)
        {
            long value;
            return long.TryParse(
                Oak2Yaml.GetListEntryScalar(yaml, typeValue, field, listPath),
                NumberStyles.Integer, CultureInfo.InvariantCulture,
                out value) == true
                ? value
                : fallback;
        }

        // The number boxes are int-sized; a stored value past
        // that shows at the ceiling and, untouched, exports
        // as no change, so the stored value survives exactly.
        public static int ClampToBox(long value)
        {
            if (value > int.MaxValue)
            {
                return int.MaxValue;
            }
            if (value < 0)
            {
                return 0;
            }
            return (int)value;
        }

        // Splices only when the panel value differs from what
        // was imported. Returns the (possibly unchanged) YAML.
        public static string SetLongIfChanged(
            string yaml, int panelValue, long importedValue, params string[] path)
        {
            if (panelValue == ClampToBox(importedValue) &&
                importedValue >= 0 && importedValue <= int.MaxValue)
            {
                return yaml;
            }
            if (panelValue == ClampToBox(importedValue))
            {
                // Untouched ceiling display of an over-range
                // stored value: preserve it exactly.
                return yaml;
            }
            return Oak2Yaml.SetScalar(
                yaml, panelValue.ToString(CultureInfo.InvariantCulture), path);
        }

        public static string SetListEntryLongIfChanged(
            string yaml, string typeValue, string field,
            int panelValue, long importedValue, params string[] listPath)
        {
            if (panelValue == ClampToBox(importedValue))
            {
                return yaml;
            }
            return Oak2Yaml.SetListEntryScalar(
                yaml, typeValue, field,
                panelValue.ToString(CultureInfo.InvariantCulture), listPath);
        }

        public static string SetTextIfChanged(
            string yaml, string panelValue, string importedValue,
            params string[] path)
        {
            if ((panelValue ?? string.Empty) == (importedValue ?? string.Empty))
            {
                return yaml;
            }
            return Oak2Yaml.SetScalar(yaml, panelValue ?? string.Empty, path);
        }

        // "Char_DarkSiren" reads as "Dark Siren" until the
        // class table stream names the Vault Hunters; the
        // stored token is never invented over.
        public static string ClassDisplayName(string classToken)
        {
            if (string.IsNullOrEmpty(classToken) == true)
            {
                return "Vault Hunter";
            }
            var name = classToken;
            if (name.StartsWith("Char_", StringComparison.Ordinal) == true)
            {
                name = name.Substring(5);
            }
            var builder = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                var c = name[i];
                if (c == '_')
                {
                    builder.Append(' ');
                }
                else
                {
                    if (i > 0 && char.IsUpper(c) == true &&
                        char.IsLower(name[i - 1]) == true)
                    {
                        builder.Append(' ');
                    }
                    builder.Append(c);
                }
            }
            return builder.ToString().Trim();
        }

        public static void FillSerialRows(
            ObservableCollection<Bl4SerialRow> rows, string yaml,
            Func<Oak2SerialSlot, bool> include)
        {
            rows.Clear();
            foreach (var slot in Oak2Yaml.EnumerateSerials(yaml))
            {
                if (include != null && include(slot) == false)
                {
                    continue;
                }
                rows.Add(new Bl4SerialRow
                {
                    Ordinal = slot.Ordinal,
                    Container = slot.Container,
                    Slot = slot.Slot,
                    OriginalSerial = slot.Serial,
                    Serial = slot.Serial,
                });
            }
        }

        // Validates every changed serial by codec round-trip
        // before splicing any of them: a serial the codec
        // cannot reproduce exactly is refused plainly and
        // nothing is written.
        public static string ExportSerialRows(
            string yaml, IEnumerable<Bl4SerialRow> rows)
        {
            foreach (var row in rows)
            {
                if (row.IsChanged == false)
                {
                    continue;
                }
                string error;
                if (Oak2Serial.TryValidate(row.Serial, out error) == false)
                {
                    throw new InvalidOperationException(
                        "The " + row.SlotText + " serial was not saved: " + error +
                        " Your original save is untouched.");
                }
            }
            foreach (var row in rows)
            {
                if (row.IsChanged == true)
                {
                    yaml = Oak2Yaml.SetSerial(yaml, row.Ordinal, row.Serial);
                }
            }
            return yaml;
        }

        public static int CountSerials(string yaml, string container)
        {
            int count = 0;
            foreach (var slot in Oak2Yaml.EnumerateSerials(yaml))
            {
                if (slot.Container == container)
                {
                    count++;
                }
            }
            return count;
        }
    }
}
