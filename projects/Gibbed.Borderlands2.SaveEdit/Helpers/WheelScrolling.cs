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

using System.Windows;
using System.Windows.Controls;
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

            var current = e.OriginalSource as DependencyObject;
            while (current != null)
            {
                var scrollViewer = current as ScrollViewer;
                if (scrollViewer != null && CanScroll(scrollViewer, e.Delta) == true)
                {
                    scrollViewer.ScrollToVerticalOffset(
                        scrollViewer.VerticalOffset - e.Delta);
                    e.Handled = true;
                    return;
                }

                current = GetParent(current);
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
