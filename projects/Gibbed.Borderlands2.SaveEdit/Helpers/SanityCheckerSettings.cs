/* Modified 2026-11-29 (TJRitz fork): on/off switch for the sanity
 * checker (issue #116). When the checker is off, modded parts are left
 * exactly as they are instead of being cleared back to None.
 */

using System.Collections.Generic;
using System.Linq;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class SanityCheckerSettings
    {
        // True by default: the editor behaves exactly as before, and only
        // parts valid for an item's balance are offered or accepted. Set to
        // false (from the About tab) to leave modded parts as they are.
        // Applies to saves and codes opened or pasted after changing it.
        public static bool IsEnabled { get; set; } = true;

        // When the checker is off, make sure an item's current value is in
        // its drop-down list, so the combo box never clears it back to None
        // when the list is rebuilt. When the checker is on, the list is
        // returned untouched, so the default behaviour does not change.
        public static IEnumerable<string> IncludeCurrentValue(IEnumerable<string> assets, string currentValue)
        {
            if (IsEnabled == true ||
                string.IsNullOrEmpty(currentValue) == true ||
                assets == null)
            {
                return assets;
            }

            if (assets.Contains(currentValue) == true)
            {
                return assets;
            }

            return assets.Concat(new[] { currentValue });
        }
    }
}
