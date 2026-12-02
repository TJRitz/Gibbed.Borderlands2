/* Modified 2026-11-29 (TJRitz fork): on/off switch for the sanity
 * checker (issue #116). When the checker is off, modded parts are left
 * exactly as they are instead of being cleared back to None.
 */

using System;
using System.Collections.Generic;
using System.Linq;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class SanityCheckerSettings
    {
        // True by default: parts that are not valid for an item's balance
        // are flagged with a warning icon. The item's current value is
        // always in its drop-down list, so the box never goes blank when
        // the list is rebuilt. Set to false (from the check box on the
        // Backpack and Bank tabs) to turn the warnings off, so modded parts
        // are never flagged. Applies to saves and codes opened or pasted
        // after changing it.
        // Raised whenever IsEnabled changes (for example the "disable sanity
        // checker" check box on the Backpack and Bank tabs), so item views
        // can hide or show their warning icons live. Item view models listen
        // through a weak self-unsubscribing handler, so the static event
        // never keeps a discarded slot view model alive.
        public static event EventHandler IsEnabledChanged;

        private static bool _IsEnabled = true;
        public static bool IsEnabled
        {
            get { return _IsEnabled; }
            set
            {
                if (_IsEnabled == value)
                {
                    return;
                }

                _IsEnabled = value;
                IsEnabledChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        // Always make sure an item's current value is in its drop-down
        // list, so the combo box never clears it back to None when the
        // list is rebuilt. The part boxes are editable MyComboBoxes whose
        // Text is bound two-way to the part value, and MyComboBox re-selects
        // Text when its list changes: if the current value is not in the
        // new list (weapon type or balance just changed, or the part is a
        // modded one), the box goes blank AND pushes an empty string back
        // through the binding, destroying the part value in the save.
        // Including the current value keeps the box showing it (flagged by
        // the warning icon when it is not valid for the balance) until the
        // user picks a replacement. For a valid save the current value is
        // already in the list, so this changes nothing there. The on/off
        // switch still controls the validation warnings, so it stays
        // meaningful.
        // Added 2026-11-30 (TJRitz fork): a real asset part whose name
        // ends in "_None" (SG_Sight_None, AR_Elemental_None, ...) means
        // "no part" - exactly what the "None" entry in every drop-down
        // already means. The two must never show as two rows: the
        // asset lists drop the real part and keep the sentinel, and a
        // stored one is treated as the same choice everywhere else.
        public static bool IsNonePart(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) == true)
            {
                return false;
            }

            var name = assetPath;
            var dot = assetPath.LastIndexOf('.');
            if (dot >= 0)
            {
                name = assetPath.Substring(dot + 1);
            }

            return name.EndsWith("_None", StringComparison.OrdinalIgnoreCase);
        }

        // Added 2026-12-01 (TJRitz fork): the one "is this pick illegal
        // for the balance" test, shared by the per-part warning icons
        // and the whole-slot black-rarity verdict in the weapon and
        // item view models. A pick is illegal when it is a real part
        // (not empty, not "None", and not a stored "_None" part — those
        // mean "no part", exactly like the "None" entry) and the
        // balance's own list for that slot exists but does not contain
        // it. No list (no valid balance to compare against) means no
        // verdict, never a warning.
        public static bool IsIllegalForBalance(string value, List<string> balanceParts)
        {
            return value != null &&
                value != "None" &&
                IsNonePart(value) == false &&
                balanceParts != null &&
                balanceParts.Contains(value) == false;
        }

        public static IEnumerable<string> IncludeCurrentValue(IEnumerable<string> assets, string currentValue)
        {
            if (string.IsNullOrEmpty(currentValue) == true ||
                assets == null)
            {
                return assets;
            }

            if (assets.Contains(currentValue) == true)
            {
                return assets;
            }

            // Added 2026-11-30 (TJRitz fork): a stored "_None" part is
            // the same choice as the "None" entry already in the list -
            // appending it would show a second identical "None" row.
            // The closed box still renders the stored value fine: the
            // item template shows "None" for it.
            if (IsNonePart(currentValue) == true &&
                assets.Contains("None") == true)
            {
                return assets;
            }

            return assets.Concat(new[] { currentValue });
        }
    }
}
