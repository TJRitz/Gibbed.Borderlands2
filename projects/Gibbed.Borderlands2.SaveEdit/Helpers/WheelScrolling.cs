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
        // Added 2026-12-06 (1.4.3): page-first scrolling for
        // the inventory pages. Terry: "you should be able to
        // scroll up and down the page entirely" — nested lists
        // (bank list, editor pane) were trapping the wheel until
        // they hit their own limits. A view marked PageFirst
        // makes the wheel scroll the PAGE (the outermost
        // ScrollViewer) whenever the page can move; inner lists
        // keep their scrollbars for dragging and keyboard, and
        // still wheel-scroll once the page is at its limit.
        // Dropdown popups live in their own visual tree and
        // never reach this handler, so they keep capturing the
        // wheel (standing rule).
        public static readonly DependencyProperty PageFirstProperty =
            DependencyProperty.RegisterAttached(
                "PageFirst", typeof(bool), typeof(WheelScrolling),
                new PropertyMetadata(false));

        public static bool GetPageFirst(DependencyObject element)
        {
            return (bool)element.GetValue(PageFirstProperty);
        }

        public static void SetPageFirst(DependencyObject element, bool value)
        {
            element.SetValue(PageFirstProperty, value);
        }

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
            var pageFirst = false;
            var current = e.OriginalSource as DependencyObject;
            while (current != null)
            {
                if (GetPageFirst(current) == true)
                {
                    pageFirst = true;
                }

                var scrollViewer = current as ScrollViewer;
                if (scrollViewer != null)
                {
                    scrollers.Add(scrollViewer);
                }

                current = GetParent(current);
            }

            // scrollers[0] is innermost. Page-first walks from
            // the outermost (the page) inward; otherwise the
            // innermost scrollable viewer wins, as before.
            var start = pageFirst == true ? scrollers.Count - 1 : 0;
            var step = pageFirst == true ? -1 : 1;
            for (var i = start; i >= 0 && i < scrollers.Count; i += step)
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
