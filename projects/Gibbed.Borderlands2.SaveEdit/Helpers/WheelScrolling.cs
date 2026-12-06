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
                        scrollViewer.VerticalOffset - e.Delta);
                    e.Handled = true;
                    return;
                }
            }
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
