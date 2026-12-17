// Added 2026-12-05 (TJRitz fork): combo box whose selection-box
// content is clamped to the box width in code. Long part text
// (name + effects) wraps inside the closed dropdown instead of
// running under the chevron and clipping. A XAML width binding
// on the item template did not take effect on the selection box
// (field failure, Dec 4 2026), so the clamp lives here where it
// cannot fail silently: the presenter stretches and its MaxWidth
// tracks the combo's actual width minus the chevron zone.
// TJ-owned replacement for the inherited Gearbox combo box.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Collections;

namespace Gibbed.Borderlands2.SaveEdit
{
    public class TjComboBox : ComboBox
    {
        private ContentPresenter _ContentSite;

        // Behavior the inherited MyComboBox carried: editable
        // combos swallow selection changes that add nothing
        // (typing must not clear the pick), and a fresh items
        // source re-selects the current text.
        protected override void OnSelectionChanged(SelectionChangedEventArgs e)
        {
            if (this.IsEditable == false || e.AddedItems.Count > 0)
            {
                base.OnSelectionChanged(e);
            }
            e.Handled = true;
        }

        protected override void OnItemsSourceChanged(IEnumerable oldValue, IEnumerable newValue)
        {
            base.OnItemsSourceChanged(oldValue, newValue);
            this.SelectedItem = this.Text;
        }

        static TjComboBox()
        {
            // Terry, Dec 5 2026: dropdowns near the bottom of the window
            // (Prefix/Title in the Hybrid builder) flipped upward because
            // their tall lists did not fit below. Cap the popup height so
            // lists open downward and scroll inside themselves.
            // The override targets this subclass: overriding metadata on
            // ComboBox itself throws ("PropertyMetadata is already
            // registered for type 'ComboBox'") because ComboBox owns the
            // property's registration, and that throw inside the static
            // constructor took down every panel that creates a
            // TjComboBox (found Dec 9 2026 in the Character General
            // panel). Plain ComboBoxes get the same cap set on load in
            // OnComboLoaded below.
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

            // Terry, Dec 9 2026: a dropdown menu rendered outside the
            // editor window (popup at the screen's top-left instead of
            // under its button). Root cause: the stock popup placement
            // trusts the placement target's arranged bounds; when a
            // dropdown opens while its window is inactive or mid-layout
            // those bounds read as the screen origin, and even in normal
            // use a plain Bottom placement can run past the window's
            // edges. Every ComboBox popup now uses a custom placement
            // that clamps the menu fully inside the owner window:
            // below the button when it fits, flipped above when it
            // does not, shifted sideways at the window edges.
            EventManager.RegisterClassHandler(
                typeof(ComboBox),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler(OnComboLoaded),
                true);
        }

        private static void OnComboLoaded(object sender, RoutedEventArgs e)
        {
            ComboBox combo = sender as ComboBox;
            if (combo == null || combo.Template == null)
            {
                return;
            }

            // Same 300 cap the subclass gets from metadata, applied to
            // plain ComboBoxes (see the static constructor note).
            if (combo.MaxDropDownHeight > 300.0)
            {
                combo.MaxDropDownHeight = 300.0;
            }

            Popup popup = combo.Template.FindName("PART_Popup", combo) as Popup;
            if (popup == null)
            {
                return;
            }

            popup.PlacementTarget = combo;
            popup.Placement = PlacementMode.Custom;
            popup.CustomPopupPlacementCallback = (popupSize, targetSize, offset) =>
                ClampPopupToWindow(combo, popupSize, targetSize);
        }

        private static CustomPopupPlacement[] ClampPopupToWindow(
            ComboBox combo, Size popupSize, Size targetSize)
        {
            double x = 0.0;
            double y = targetSize.Height;

            Window window = Window.GetWindow(combo);
            PresentationSource source = PresentationSource.FromVisual(combo);
            if (window != null && source != null && source.CompositionTarget != null)
            {
                // Target position inside the window, in DIPs. Screen
                // points come back in device pixels; run them through
                // the inverse device transform so everything below is
                // in the same DIP space as ActualWidth/Height.
                Matrix fromDevice = source.CompositionTarget.TransformFromDevice;
                Point targetScreen = fromDevice.Transform(combo.PointToScreen(new Point(0, 0)));
                Point windowScreen = fromDevice.Transform(window.PointToScreen(new Point(0, 0)));
                double targetX = targetScreen.X - windowScreen.X;
                double targetY = targetScreen.Y - windowScreen.Y;
                double windowWidth = window.ActualWidth;
                double windowHeight = window.ActualHeight;
                double popupWidth = System.Math.Max(popupSize.Width, targetSize.Width);
                double popupHeight = popupSize.Height;

                // Horizontal: keep the menu inside the window's left
                // and right edges (a menu wider than the window pins
                // to the window's left edge).
                double minX = -targetX;
                double maxX = windowWidth - targetX - popupWidth;
                x = maxX < minX ? minX : System.Math.Max(minX, System.Math.Min(0.0, maxX));

                // Vertical: below the button when the whole menu fits
                // inside the window; flipped above when below does
                // not fit but above does; otherwise clamped so the
                // menu's bottom meets the window's bottom edge.
                if (targetY + y + popupHeight > windowHeight)
                {
                    if (targetY - popupHeight >= 0.0)
                    {
                        y = -popupHeight;
                    }
                    else
                    {
                        y = System.Math.Max(-targetY, windowHeight - targetY - popupHeight);
                    }
                }
            }

            return new[]
            {
                new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.None),
            };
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
