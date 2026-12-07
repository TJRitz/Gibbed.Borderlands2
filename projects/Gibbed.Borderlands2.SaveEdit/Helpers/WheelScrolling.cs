// Added 2026-12-03 (TJRitz fork): scroll with the mouse wheel from
// anywhere in the window, not just while hovering the scrollbar.
//
// Why this exists: WPF routes the wheel to the innermost control
// under the pointer, and plenty of controls swallow it even when
// they have nowhere to scroll — a ListBox's inner ScrollViewer
// marks the event handled at its limits, a ComboBox cycles its
// selection, a TextBox eats it. The page then sits still unless
// the pointer happens to be over the scrollbar itself (Terry's
// 1.0.7 field report: "you have to hover over the scroll bar to
// scroll... make it scrollable everywhere").
//
// The fix intercepts PreviewMouseWheel at the window root (the
// tunnel phase runs before any child sees the event), walks up
// from the element under the pointer collecting ScrollViewers,
// and scrolls the first one that can still move in the wheel's
// direction. A list that can scroll keeps scrolling itself; at
// its limit the wheel falls through to the page. Popups (open
// dropdowns, menus) live in their own visual tree and never
// reach this handler, so they keep their native scrolling.
//
// 1.4.3 fix8 (Terry, 2026-12-06 18:04 EST): the area under the
// pointer wins, always. The PageFirst mode added earlier in
// 1.4.3 made the page consume the wheel even while the pointer
// sat over the SDK mod list or its settings editor — "it still
// scrolls the entire page instead of just the area you're on."
// PageFirst is removed: routing is innermost-first, and the
// page scrolls only when every inner area under the pointer is
// at its limit in the wheel's direction (or there is no inner
// area). Whole-page scrolling from anywhere still works — it
// just stops stealing the wheel from areas that can use it.
// An open dropdown popup keeps the wheel entirely (guard
// below; TjComboBox also swallows it class-wide).
//
// 1.4.3 fix10 follow-up (Terry, Dec 6, 2026 19:03 EST):
// wheel steps now respect the target's scroll unit —
// item-aligned lists step whole rows per notch instead
// of taking the raw pixel delta, which rested tall
// inventory rows half-clipped at the top of the list.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class WheelScrolling
    {
        public static void Enable(FrameworkElement root)
        {
            if (root == null)
            {
                return;
            }

            root.PreviewMouseWheel += OnPreviewMouseWheel;
        }

        private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Delta == 0)
            {
                return;
            }

            var scrollers = new System.Collections.Generic.List<ScrollViewer>();
            var current = e.OriginalSource as DependencyObject;
            while (current != null)
            {
                // An open dropdown popup owns the wheel: never
                // scroll the page behind it. Popups live in
                // their own visual tree, but a ComboBox with
                // its dropdown open can still appear in the
                // walk when the pointer is over the box itself.
                if (current is Popup)
                {
                    return;
                }

                var comboBox = current as ComboBox;
                if (comboBox != null && comboBox.IsDropDownOpen == true)
                {
                    return;
                }

                var scrollViewer = current as ScrollViewer;
                if (scrollViewer != null)
                {
                    scrollers.Add(scrollViewer);
                }

                current = GetParent(current);
            }

            // scrollers[0] is innermost. The first area that
            // can still move in the wheel's direction takes
            // it; areas at their limit fall through outward,
            // ending at the page. Nothing movable: leave the
            // event alone.
            for (var i = 0; i < scrollers.Count; i++)
            {
                var scrollViewer = scrollers[i];
                if (CanScroll(scrollViewer, e.Delta) == true)
                {
                    scrollViewer.ScrollToVerticalOffset(
                        scrollViewer.VerticalOffset + WheelStep(scrollViewer, e.Delta));
                    e.Handled = true;
                    return;
                }
            }
        }

        // The offset change for one wheel notch, in the
        // ScrollViewer's own units. Pixel scrollers (page
        // content) take the raw delta. Item-aligned
        // scrollers (the inventory lists, Terry Dec 6,
        // 2026) take whole rows per notch — the raw
        // 120-unit delta is pixels, and feeding it to an
        // item-unit offset would jump 120 rows, while
        // pixel offsets on tall rows rest half-clipped.
        private static double WheelStep(ScrollViewer scrollViewer, int delta)
        {
            if (scrollViewer.CanContentScroll == true &&
                IsItemScrolling(scrollViewer) == true)
            {
                var lines = SystemParameters.WheelScrollLines;
                var step = lines < 0
                    ? System.Math.Max(1, scrollViewer.ViewportHeight)
                    : System.Math.Max(1, lines);
                return delta > 0 ? -step : step;
            }

            return -delta;
        }

        // True when the scroller's panel scrolls by item
        // (VirtualizingPanel.ScrollUnit=Item, the 4.5+
        // default). The property does not exist in net40
        // reference assemblies, so it is read by
        // reflection off the owning ItemsControl, the
        // same route GroupedListVirtualization uses.
        private static System.Windows.DependencyProperty _ScrollUnitProperty;
        private static bool _ScrollUnitLookedUp;

        private static bool IsItemScrolling(ScrollViewer scrollViewer)
        {
            if (_ScrollUnitLookedUp == false)
            {
                _ScrollUnitLookedUp = true;
                var field = typeof(VirtualizingPanel).GetField(
                    "ScrollUnitProperty",
                    System.Reflection.BindingFlags.Public |
                    System.Reflection.BindingFlags.Static);
                if (field != null)
                {
                    _ScrollUnitProperty =
                        field.GetValue(null) as System.Windows.DependencyProperty;
                }
            }

            if (_ScrollUnitProperty == null)
            {
                // net40 runtime: logical scrolling is
                // item-based by definition.
                return true;
            }

            var current = GetParent(scrollViewer);
            while (current != null)
            {
                var itemsControl = current as ItemsControl;
                if (itemsControl != null)
                {
                    var value = itemsControl.GetValue(_ScrollUnitProperty);
                    return value != null && value.ToString() == "Item";
                }

                current = GetParent(current);
            }

            return true;
        }

        private static bool CanScroll(ScrollViewer scrollViewer, int delta)
        {
            if (scrollViewer.ScrollableHeight <= 0)
            {
                return false;
            }

            // Positive delta is wheel-up (toward the top).
            return delta > 0
                ? scrollViewer.VerticalOffset > 0
                : scrollViewer.VerticalOffset < scrollViewer.ScrollableHeight;
        }

        private static DependencyObject GetParent(DependencyObject current)
        {
            // Text runs and other content elements have no visual
            // parent; their logical parent leads back to the tree.
            var contentElement = current as ContentElement;
            if (contentElement != null)
            {
                return LogicalTreeHelper.GetParent(contentElement);
            }

            var parent = VisualTreeHelper.GetParent(current);
            if (parent != null)
            {
                return parent;
            }

            var frameworkElement = current as FrameworkElement;
            return frameworkElement != null ? frameworkElement.Parent : null;
        }
    }
}
