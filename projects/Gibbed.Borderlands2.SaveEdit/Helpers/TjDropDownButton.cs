// TJ DropDownButton, added 2026-12-17: Terry's own dropdown
// button, replacing Xceed's DropDownButton in the main toolbar
// (New) and the inventory bar (New Weapon / New Item / Gear /
// Slots / TJ's Presets). Same behavior his hands expect: click
// the button and the menu drops under it, click a menu button
// and the menu closes, click anywhere else and it closes, Esc
// closes it. IsOpen binds two ways so the viewmodels can open
// and close it exactly as they did with the old button.
// Theme-native: every theme dictionary carries the template,
// painted from the Tj brushes, with the same part names
// (PART_DropDownButton / PART_Popup) the themes already used.

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Gibbed.Borderlands2.SaveEdit
{
    public class TjDropDownButton : ContentControl
    {
        private Popup _Popup;

        static TjDropDownButton()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(TjDropDownButton),
                new FrameworkPropertyMetadata(typeof(TjDropDownButton)));
            FocusableProperty.OverrideMetadata(
                typeof(TjDropDownButton),
                new FrameworkPropertyMetadata(true));
            HorizontalContentAlignmentProperty.OverrideMetadata(
                typeof(TjDropDownButton),
                new FrameworkPropertyMetadata(HorizontalAlignment.Left));
            VerticalContentAlignmentProperty.OverrideMetadata(
                typeof(TjDropDownButton),
                new FrameworkPropertyMetadata(VerticalAlignment.Center));
        }

        public static readonly DependencyProperty DropDownContentProperty =
            DependencyProperty.Register(
                "DropDownContent",
                typeof(object),
                typeof(TjDropDownButton),
                new FrameworkPropertyMetadata(null));

        public object DropDownContent
        {
            get { return this.GetValue(DropDownContentProperty); }
            set { this.SetValue(DropDownContentProperty, value); }
        }

        public static readonly DependencyProperty DropDownContentTemplateProperty =
            DependencyProperty.Register(
                "DropDownContentTemplate",
                typeof(DataTemplate),
                typeof(TjDropDownButton),
                new FrameworkPropertyMetadata(null));

        public DataTemplate DropDownContentTemplate
        {
            get { return (DataTemplate)this.GetValue(DropDownContentTemplateProperty); }
            set { this.SetValue(DropDownContentTemplateProperty, value); }
        }

        public static readonly DependencyProperty IsOpenProperty =
            DependencyProperty.Register(
                "IsOpen",
                typeof(bool),
                typeof(TjDropDownButton),
                new FrameworkPropertyMetadata(
                    false,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnIsOpenChanged));

        public bool IsOpen
        {
            get { return (bool)this.GetValue(IsOpenProperty); }
            set { this.SetValue(IsOpenProperty, value); }
        }

        private static void OnIsOpenChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            TjDropDownButton button = (TjDropDownButton)d;
            if ((bool)e.NewValue == true)
            {
                button.ClampPopupToWindow();
            }
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            if (this._Popup != null)
            {
                this._Popup.RemoveHandler(
                    ButtonBase.ClickEvent,
                    new RoutedEventHandler(this.OnDropDownContentClick));
            }

            this._Popup = this.Template == null
                ? null
                : this.Template.FindName("PART_Popup", this) as Popup;

            if (this._Popup != null)
            {
                // Picking a menu item closes the menu, the way the
                // old dropdown behaved. The handler sits on the
                // popup itself so it hears clicks from every
                // button inside the drop-down content.
                this._Popup.AddHandler(
                    ButtonBase.ClickEvent,
                    new RoutedEventHandler(this.OnDropDownContentClick),
                    true);
                this.ClampPopupToWindow();
            }
        }

        private void OnDropDownContentClick(object sender, RoutedEventArgs e)
        {
            // The toggle that opens the menu lives outside the
            // popup, so every button click heard here is a menu
            // pick. Close after the pick's own command has run:
            // Click handlers and commands fire before this
            // bubbled handler finishes the route.
            if (this.IsOpen == true)
            {
                this.IsOpen = false;
            }
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (e.Key == Key.Escape && this.IsOpen == true)
            {
                this.IsOpen = false;
                e.Handled = true;
            }
            else if ((e.Key == Key.Enter || e.Key == Key.Space ||
                      e.Key == Key.Down) &&
                     this.IsEnabled == true &&
                     e.OriginalSource == this)
            {
                this.IsOpen = this.IsOpen == false;
                e.Handled = true;
            }
        }

        // Same window clamp the combo boxes use (TjComboBox,
        // Dec 9 2026): the menu opens below the button when it
        // fits inside the window, flips above when it does not,
        // and shifts sideways at the window edges, so it never
        // renders outside the editor window.
        private void ClampPopupToWindow()
        {
            if (this._Popup == null)
            {
                return;
            }

            this._Popup.PlacementTarget = this;
            this._Popup.Placement = PlacementMode.Custom;
            this._Popup.CustomPopupPlacementCallback =
                (popupSize, targetSize, offset) =>
                    ClampToWindow(this, popupSize, targetSize);
        }

        private static CustomPopupPlacement[] ClampToWindow(
            TjDropDownButton button, Size popupSize, Size targetSize)
        {
            double x = 1.0;
            double y = targetSize.Height + 1.0;

            Window window = Window.GetWindow(button);
            PresentationSource source = PresentationSource.FromVisual(button);
            if (window != null && source != null &&
                source.CompositionTarget != null &&
                button.IsLoaded == true)
            {
                Matrix fromDevice = source.CompositionTarget.TransformFromDevice;
                Point targetScreen = fromDevice.Transform(
                    button.PointToScreen(new Point(0, 0)));
                Point windowScreen = fromDevice.Transform(
                    window.PointToScreen(new Point(0, 0)));
                double targetX = targetScreen.X - windowScreen.X;
                double targetY = targetScreen.Y - windowScreen.Y;
                double windowWidth = window.ActualWidth;
                double windowHeight = window.ActualHeight;
                double popupWidth = popupSize.Width;
                double popupHeight = popupSize.Height;

                double minX = -targetX;
                double maxX = windowWidth - targetX - popupWidth;
                x = maxX < minX
                    ? minX
                    : System.Math.Max(minX, System.Math.Min(1.0, maxX));

                if (targetY + y + popupHeight > windowHeight)
                {
                    if (targetY - popupHeight >= 0.0)
                    {
                        y = -popupHeight;
                    }
                    else
                    {
                        y = System.Math.Max(
                            -targetY,
                            windowHeight - targetY - popupHeight);
                    }
                }
            }

            return new[]
            {
                new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.None),
            };
        }
    }
}
