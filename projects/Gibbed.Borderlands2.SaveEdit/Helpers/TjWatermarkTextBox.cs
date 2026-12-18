// TJ WatermarkTextBox, added 2026-12-17: Terry's own text box with
// a watermark hint, replacing Xceed's WatermarkTextBox. The hint
// shows while the box is empty and hides the moment text lands,
// exactly as the old box behaved. Theme-native: the template in
// App.xaml paints it from the Tj brushes.

using System.Windows;
using System.Windows.Controls;

namespace Gibbed.Borderlands2.SaveEdit
{
    public class TjWatermarkTextBox : TextBox
    {
        private ContentControl _WatermarkHost;

        static TjWatermarkTextBox()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(TjWatermarkTextBox),
                new FrameworkPropertyMetadata(typeof(TjWatermarkTextBox)));
        }

        public static readonly DependencyProperty WatermarkProperty =
            DependencyProperty.Register(
                "Watermark",
                typeof(object),
                typeof(TjWatermarkTextBox),
                new FrameworkPropertyMetadata(null, OnWatermarkChanged));

        public object Watermark
        {
            get { return this.GetValue(WatermarkProperty); }
            set { this.SetValue(WatermarkProperty, value); }
        }

        public static readonly DependencyProperty WatermarkTemplateProperty =
            DependencyProperty.Register(
                "WatermarkTemplate",
                typeof(DataTemplate),
                typeof(TjWatermarkTextBox),
                new FrameworkPropertyMetadata(null));

        public DataTemplate WatermarkTemplate
        {
            get { return (DataTemplate)this.GetValue(WatermarkTemplateProperty); }
            set { this.SetValue(WatermarkTemplateProperty, value); }
        }

        public static readonly DependencyProperty SelectAllOnGotFocusProperty =
            DependencyProperty.Register(
                "SelectAllOnGotFocus",
                typeof(bool),
                typeof(TjWatermarkTextBox),
                new FrameworkPropertyMetadata(false));

        public bool SelectAllOnGotFocus
        {
            get { return (bool)this.GetValue(SelectAllOnGotFocusProperty); }
            set { this.SetValue(SelectAllOnGotFocusProperty, value); }
        }

        private static void OnWatermarkChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            ((TjWatermarkTextBox)d).UpdateWatermarkVisibility();
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            this._WatermarkHost = this.Template == null
                ? null
                : this.Template.FindName("PART_WatermarkHost", this) as ContentControl;
            this.UpdateWatermarkVisibility();
        }

        protected override void OnTextChanged(TextChangedEventArgs e)
        {
            base.OnTextChanged(e);
            this.UpdateWatermarkVisibility();
        }

        protected override void OnGotKeyboardFocus(
            System.Windows.Input.KeyboardFocusChangedEventArgs e)
        {
            base.OnGotKeyboardFocus(e);
            if (this.SelectAllOnGotFocus == true)
            {
                this.SelectAll();
            }
        }

        private void UpdateWatermarkVisibility()
        {
            if (this._WatermarkHost == null)
            {
                return;
            }

            this._WatermarkHost.Visibility =
                string.IsNullOrEmpty(this.Text) == true &&
                this.Watermark != null
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }
    }
}
