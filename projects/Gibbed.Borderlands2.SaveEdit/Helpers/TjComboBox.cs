// Added 2026-12-05 (TJRitz fork): combo box whose selection-box
// content is clamped to the box width in code. Long part text
// (name + effects) wraps inside the closed dropdown instead of
// running under the chevron and clipping. A XAML width binding
// on the item template did not take effect on the selection box
// (field failure, Dec 4 2026), so the clamp lives here where it
// cannot fail silently: the presenter stretches and its MaxWidth
// tracks the combo's actual width minus the chevron zone.
// Lives in SaveEdit (not the Gearbox submodule) so the change
// ships with Terry's repo.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Gibbed.Gearbox.WPF;

namespace Gibbed.Borderlands2.SaveEdit
{
    public class TjComboBox : MyComboBox
    {
        private ContentPresenter _ContentSite;

        static TjComboBox()
        {
            // Terry, Dec 5 2026: dropdowns near the bottom of the window
            // (Prefix/Title in the Hybrid builder) flipped upward because
            // their tall lists did not fit below. Cap the popup height so
            // lists open downward and scroll inside themselves.
            //
            // Fixed 2026-12-06 (1.4.1): the override targeted ComboBox
            // itself, which throws ("PropertyMetadata is already
            // registered for type 'ComboBox'") because the owner type
            // already has metadata — the exception killed this static
            // constructor, so every view containing a TjComboBox failed
            // to load (General panel, item detail pane). Override for
            // TjComboBox only; plain ComboBox controls get the same
            // 300 cap from the MaxDropDownHeight setter in each theme's
            // ComboBox style.
            ComboBox.MaxDropDownHeightProperty.OverrideMetadata(
                typeof(TjComboBox),
                new FrameworkPropertyMetadata(300.0));

            // Terry, Dec 5 2026: scrolling an open dropdown (the theme
            // picker in Settings) also scrolled the page behind it.
            // While a dropdown is open, the wheel belongs to the
            // dropdown list alone: scroll the popup's own scroller and
            // swallow the event so it never chains to the background.
            // Registered for every ComboBox in the app.
            EventManager.RegisterClassHandler(
                typeof(ComboBox),
                UIElement.PreviewMouseWheelEvent,
                new MouseWheelEventHandler(OnComboPreviewMouseWheel),
                true);
        }

        private static void OnComboPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            ComboBox combo = sender as ComboBox;
            if (combo == null || combo.IsDropDownOpen == false)
            {
                return;
            }

            ScrollViewer scroller = FindPopupScroller(combo);
            if (scroller != null)
            {
                int lines = System.Math.Abs(e.Delta) / 40;
                if (lines < 1)
                {
                    lines = 1;
                }

                for (int i = 0; i < lines; i++)
                {
                    if (e.Delta > 0)
                    {
                        scroller.LineUp();
                    }
                    else
                    {
                        scroller.LineDown();
                    }
                }
            }

            // Handled even at the list's edge: the wheel stops here
            // instead of scrolling whatever sits behind the dropdown.
            e.Handled = true;
        }

        private static ScrollViewer FindPopupScroller(ComboBox combo)
        {
            Popup popup = combo.Template == null
                ? null
                : combo.Template.FindName("PART_Popup", combo) as Popup;
            if (popup == null || popup.Child == null)
            {
                return null;
            }

            return FindScrollViewer(popup.Child);
        }

        private static ScrollViewer FindScrollViewer(DependencyObject node)
        {
            ScrollViewer scroller = node as ScrollViewer;
            if (scroller != null)
            {
                return scroller;
            }

            int count = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
            {
                ScrollViewer found = FindScrollViewer(VisualTreeHelper.GetChild(node, i));
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            this._ContentSite = this.GetTemplateChild("ContentSite") as ContentPresenter;
            if (this._ContentSite != null)
            {
                this._ContentSite.HorizontalAlignment = HorizontalAlignment.Stretch;
                this.ClampContentSite();
            }
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            this.ClampContentSite();
        }

        private void ClampContentSite()
        {
            if (this._ContentSite == null)
            {
                return;
            }

            double maxWidth = this.ActualWidth - 36;
            this._ContentSite.MaxWidth = maxWidth > 0 ? maxWidth : 0;
        }
    }
}
