// Added 2026-12-06 (1.4.3, Terry's build #591 test): the
// BL1 ammo grid trapped Terry in a cell he could not leave
// and could not save. The Remaining column bound straight
// to a float, so a big stored value displayed in
// scientific notation ("1E+08"); typing more digits after
// that text made an unparsable string, the binding
// conversion threw, and the DataGrid refused to end the
// edit — focus stuck, change never saved.
//
// Grid cells therefore bind to text through these helpers
// instead of raw numbers:
// - Format always renders a plain rounded integer, never
//   scientific notation, so the edit box only ever holds
//   digits the user can safely edit.
// - Parse never throws. A value it cannot read returns
//   false and the caller keeps the stored number, so a
//   bad edit reverts on commit instead of trapping focus.
// - Big values are welcome: ammo remaining is a float in
//   the save, so 9999999999 parses, stores, saves and
//   reloads. Past ~16 million a float cannot hold every
//   integer exactly, so the display shows the rounded
//   stored value (9999999999 stores as 10000000000) —
//   honest, and it round-trips.

using System;
using System.Globalization;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class GridNumberText
    {
        // Float amounts (BL1 ammo remaining).
        public static string FormatAmount(float value)
        {
            if (float.IsNaN(value) == true || float.IsInfinity(value) == true)
            {
                return "0";
            }

            var rounded = Math.Round((double)value, MidpointRounding.AwayFromZero);
            return rounded.ToString("F0", CultureInfo.InvariantCulture);
        }

        public static bool TryParseAmount(string text, out float value)
        {
            value = 0.0f;
            var cleaned = Clean(text);
            if (cleaned == null)
            {
                return false;
            }

            double parsed;
            if (double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) == false)
            {
                return false;
            }

            if (double.IsNaN(parsed) == true || double.IsInfinity(parsed) == true)
            {
                return false;
            }

            if (parsed < 0.0)
            {
                parsed = 0.0;
            }

            if (parsed > float.MaxValue)
            {
                parsed = float.MaxValue;
            }

            value = (float)parsed;
            return true;
        }

        // Whole-number counts (SDU levels, skill levels,
        // challenge values).
        public static string FormatCount(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        public static bool TryParseCount(string text, out int value)
        {
            value = 0;
            var cleaned = Clean(text);
            if (cleaned == null)
            {
                return false;
            }

            long parsed;
            if (long.TryParse(cleaned, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) == false)
            {
                return false;
            }

            if (parsed < 0)
            {
                parsed = 0;
            }

            if (parsed > int.MaxValue)
            {
                parsed = int.MaxValue;
            }

            value = (int)parsed;
            return true;
        }

        private static string Clean(string text)
        {
            if (string.IsNullOrWhiteSpace(text) == true)
            {
                return null;
            }

            // Tolerate thousands separators and stray spaces;
            // everything else must parse as a plain number.
            return text.Trim().Replace(",", string.Empty).Replace(" ", string.Empty);
        }
    }
}
