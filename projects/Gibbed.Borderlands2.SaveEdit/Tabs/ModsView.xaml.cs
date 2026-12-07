using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class ModsView : UserControl
    {
        public ModsView()
        {
            this.InitializeComponent();
            // 1.4.3 fix8: no page-first wheel capture — the
            // area under the pointer scrolls first (see
            // WheelScrolling); the page takes the wheel only
            // when inner areas are at their limit.
            this.DataContextChanged += (s, e) =>
            {
                var vm = e.NewValue as ModsViewModel;
                if (vm != null)
                {
                    vm.ScrollToSdkBrowseRequested += () =>
                    {
                        if (this.SdkBrowseHeading != null)
                        {
                            this.SdkBrowseHeading.BringIntoView();
                        }
                    };
                }
            };

            // fix11 (Terry's field video): clicking a mod
            // row yanked the whole page up to Browse Mods
            // instead of staying at the settings. Two
            // mechanisms did it: focus-driven
            // BringIntoView scrolling the page to the
            // clicked row, and the detail panel's height
            // change re-clamping the page offset. Guard
            // both: a row already on screen never
            // bring-into-views the page, and the page
            // offset is restored after selection layout.
            foreach (var list in new[] { this.SdkBrowseList, this.SdkInstalledList })
            {
                if (list == null)
                {
                    continue;
                }

                list.AddHandler(
                    FrameworkElement.RequestBringIntoViewEvent,
                    new RequestBringIntoViewEventHandler(this.OnRowBringIntoView));
                list.SelectionChanged += this.OnSdkSelectionChanged;
            }
        }

        private void OnRowBringIntoView(object sender, RequestBringIntoViewEventArgs e)
        {
            var scroller = this.ModsPageScroller;
            var target = e.TargetObject as FrameworkElement;
            if (scroller == null || target == null)
            {
                return;
            }

            try
            {
                var bounds = target.TransformToAncestor(scroller)
                    .TransformBounds(new Rect(target.RenderSize));
                var viewport = new Rect(0, 0, scroller.ViewportWidth, scroller.ViewportHeight);
                if (viewport.IntersectsWith(bounds) == true)
                {
                    // Already on screen: the page stays put.
                    e.Handled = true;
                }
            }
            catch
            {
                // Layout not ready: leave the default behavior.
            }
        }

        private void OnSdkSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var scroller = this.ModsPageScroller;
            if (scroller == null)
            {
                return;
            }

            var offset = scroller.VerticalOffset;
            this.Dispatcher.BeginInvoke(new Action(() =>
            {
                var max = Math.Max(0, scroller.ExtentHeight - scroller.ViewportHeight);
                var restored = Math.Min(offset, max);
                if (Math.Abs(scroller.VerticalOffset - restored) > 0.5)
                {
                    scroller.ScrollToVerticalOffset(restored);
                }
            }), DispatcherPriority.Background);
        }
    }

    // Indents tree rows (text mod categories, SDK option
    // groups) by their depth.
    public sealed class DepthToIndentConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var depth = value is int ? (int)value : 0;
            return new Thickness(depth * 18, 2, 0, 2);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
