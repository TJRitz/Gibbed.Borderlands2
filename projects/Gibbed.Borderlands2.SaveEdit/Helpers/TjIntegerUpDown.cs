// TJ IntegerUpDown, added 2026-12-17: Terry's own number input box,
// replacing Xceed's IntegerUpDown everywhere in the editor. Same
// behavior his hands expect: type a whole number, arrow keys and the
// mouse wheel step it, the chevron buttons repeat while held, and
// the value always clamps inside Minimum/Maximum. Theme-native: the
// template in App.xaml paints it from the Tj brushes, so no
// reflection into toolkit internals is needed to theme it.

using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Gibbed.Borderlands2.SaveEdit
{
    public class TjIntegerUpDown : Control
    {
        private TextBox _TextBox;
        private RepeatButton _IncreaseButton;
        private RepeatButton _DecreaseButton;
        private bool _SyncingText;

        static TjIntegerUpDown()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(typeof(TjIntegerUpDown)));
            FocusableProperty.OverrideMetadata(
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(true));
            VerticalContentAlignmentProperty.OverrideMetadata(
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(VerticalAlignment.Center));
        }

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                "Value",
                typeof(int),
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(
                    0,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnValueChanged,
                    CoerceValue)
                {
                    DefaultUpdateSourceTrigger =
                        System.Windows.Data.UpdateSourceTrigger.PropertyChanged,
                });

        public int Value
        {
            get { return (int)this.GetValue(ValueProperty); }
            set { this.SetValue(ValueProperty, value); }
        }

        public static readonly DependencyProperty MinimumProperty =
            DependencyProperty.Register(
                "Minimum",
                typeof(int),
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(int.MinValue, OnRangeChanged));

        public int Minimum
        {
            get { return (int)this.GetValue(MinimumProperty); }
            set { this.SetValue(MinimumProperty, value); }
        }

        public static readonly DependencyProperty MaximumProperty =
            DependencyProperty.Register(
                "Maximum",
                typeof(int),
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(int.MaxValue, OnRangeChanged));

        public int Maximum
        {
            get { return (int)this.GetValue(MaximumProperty); }
            set { this.SetValue(MaximumProperty, value); }
        }

        public static readonly DependencyProperty IncrementProperty =
            DependencyProperty.Register(
                "Increment",
                typeof(int),
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(1));

        public int Increment
        {
            get { return (int)this.GetValue(IncrementProperty); }
            set { this.SetValue(IncrementProperty, value); }
        }

        public static readonly DependencyProperty AllowSpinProperty =
            DependencyProperty.Register(
                "AllowSpin",
                typeof(bool),
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(true, OnSpinChanged));

        public bool AllowSpin
        {
            get { return (bool)this.GetValue(AllowSpinProperty); }
            set { this.SetValue(AllowSpinProperty, value); }
        }

        public static readonly DependencyProperty ShowButtonSpinnerProperty =
            DependencyProperty.Register(
                "ShowButtonSpinner",
                typeof(bool),
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(true));

        public bool ShowButtonSpinner
        {
            get { return (bool)this.GetValue(ShowButtonSpinnerProperty); }
            set { this.SetValue(ShowButtonSpinnerProperty, value); }
        }

        public static readonly DependencyProperty IsReadOnlyProperty =
            DependencyProperty.Register(
                "IsReadOnly",
                typeof(bool),
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(false, OnSpinChanged));

        public bool IsReadOnly
        {
            get { return (bool)this.GetValue(IsReadOnlyProperty); }
            set { this.SetValue(IsReadOnlyProperty, value); }
        }

        public static readonly DependencyProperty TextAlignmentProperty =
            DependencyProperty.Register(
                "TextAlignment",
                typeof(TextAlignment),
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(TextAlignment.Left));

        public TextAlignment TextAlignment
        {
            get { return (TextAlignment)this.GetValue(TextAlignmentProperty); }
            set { this.SetValue(TextAlignmentProperty, value); }
        }

        public static readonly DependencyProperty WatermarkProperty =
            DependencyProperty.Register(
                "Watermark",
                typeof(object),
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(null));

        public object Watermark
        {
            get { return this.GetValue(WatermarkProperty); }
            set { this.SetValue(WatermarkProperty, value); }
        }

        public static readonly DependencyProperty WatermarkTemplateProperty =
            DependencyProperty.Register(
                "WatermarkTemplate",
                typeof(DataTemplate),
                typeof(TjIntegerUpDown),
                new FrameworkPropertyMetadata(null));

        public DataTemplate WatermarkTemplate
        {
            get { return (DataTemplate)this.GetValue(WatermarkTemplateProperty); }
            set { this.SetValue(WatermarkTemplateProperty, value); }
        }

        private int EffectiveMinimum
        {
            get { return Math.Min(this.Minimum, this.Maximum); }
        }

        private int EffectiveMaximum
        {
            get { return Math.Max(this.Minimum, this.Maximum); }
        }

        private static object CoerceValue(DependencyObject d, object baseValue)
        {
            TjIntegerUpDown control = (TjIntegerUpDown)d;
            long value = (int)baseValue;
            if (value < control.EffectiveMinimum)
            {
                value = control.EffectiveMinimum;
            }

            if (value > control.EffectiveMaximum)
            {
                value = control.EffectiveMaximum;
            }

            return (int)value;
        }

        private static void OnValueChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            TjIntegerUpDown control = (TjIntegerUpDown)d;
            control.SyncText();
            control.UpdateSpinButtons();
        }

        private static void OnRangeChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            TjIntegerUpDown control = (TjIntegerUpDown)d;
            control.CoerceValue(ValueProperty);
            control.SyncText();
            control.UpdateSpinButtons();
        }

        private static void OnSpinChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            ((TjIntegerUpDown)d).UpdateSpinButtons();
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            if (this._TextBox != null)
            {
                this._TextBox.TextChanged -= this.OnTextChanged;
                this._TextBox.PreviewTextInput -= this.OnPreviewTextInput;
                this._TextBox.GotKeyboardFocus -= this.OnTextBoxGotFocus;
                this._TextBox.LostKeyboardFocus -= this.OnTextBoxLostFocus;
            }

            if (this._IncreaseButton != null)
            {
                this._IncreaseButton.Click -= this.OnIncreaseClick;
            }

            if (this._DecreaseButton != null)
            {
                this._DecreaseButton.Click -= this.OnDecreaseClick;
            }

            this._TextBox = this.Template == null
                ? null
                : this.Template.FindName("PART_TextBox", this) as TextBox;
            this._IncreaseButton = this.Template == null
                ? null
                : this.Template.FindName("PART_IncreaseButton", this) as RepeatButton;
            this._DecreaseButton = this.Template == null
                ? null
                : this.Template.FindName("PART_DecreaseButton", this) as RepeatButton;

            if (this._TextBox != null)
            {
                this._TextBox.TextChanged += this.OnTextChanged;
                this._TextBox.PreviewTextInput += this.OnPreviewTextInput;
                this._TextBox.GotKeyboardFocus += this.OnTextBoxGotFocus;
                this._TextBox.LostKeyboardFocus += this.OnTextBoxLostFocus;
            }

            if (this._IncreaseButton != null)
            {
                this._IncreaseButton.Click += this.OnIncreaseClick;
            }

            if (this._DecreaseButton != null)
            {
                this._DecreaseButton.Click += this.OnDecreaseClick;
            }

            this.SyncText();
            this.UpdateSpinButtons();
        }

        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnGotKeyboardFocus(e);
            if (e.NewFocus == this && this._TextBox != null)
            {
                this._TextBox.Focus();
            }
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (this.IsEnabled == false || this.IsReadOnly == true)
            {
                return;
            }

            int step = Math.Max(1, Math.Abs(this.Increment));
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                step *= 10;
            }

            switch (e.Key)
            {
                case Key.Up:
                    this.Step(step);
                    e.Handled = true;
                    break;
                case Key.Down:
                    this.Step(-step);
                    e.Handled = true;
                    break;
                case Key.PageUp:
                    this.Step(step * 10);
                    e.Handled = true;
                    break;
                case Key.PageDown:
                    this.Step(-step * 10);
                    e.Handled = true;
                    break;
                case Key.Enter:
                    this.CommitText();
                    if (this._TextBox != null)
                    {
                        this._TextBox.SelectAll();
                    }

                    e.Handled = true;
                    break;
                case Key.Escape:
                    this.SyncText();
                    if (this._TextBox != null)
                    {
                        this._TextBox.SelectAll();
                    }

                    e.Handled = true;
                    break;
            }
        }

        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
        {
            base.OnPreviewMouseWheel(e);
            if (this.IsEnabled == false || this.IsReadOnly == true ||
                this.AllowSpin == false ||
                (this.IsKeyboardFocusWithin == false && this.IsMouseOver == false))
            {
                return;
            }

            int step = Math.Max(1, Math.Abs(this.Increment));
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                step *= 10;
            }

            this.Step(e.Delta > 0 ? step : -step);
            e.Handled = true;
        }

        private void OnIncreaseClick(object sender, RoutedEventArgs e)
        {
            this.Step(Math.Max(1, Math.Abs(this.Increment)));
        }

        private void OnDecreaseClick(object sender, RoutedEventArgs e)
        {
            this.Step(-Math.Max(1, Math.Abs(this.Increment)));
        }

        private void Step(int delta)
        {
            if (this.IsEnabled == false || this.IsReadOnly == true ||
                this.AllowSpin == false)
            {
                return;
            }

            long next = (long)this.Value + delta;
            if (next < this.EffectiveMinimum)
            {
                next = this.EffectiveMinimum;
            }

            if (next > this.EffectiveMaximum)
            {
                next = this.EffectiveMaximum;
            }

            this.Value = (int)next;
            this.SyncText();
        }

        private void OnTextBoxGotFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (this._TextBox != null)
            {
                this._TextBox.SelectAll();
            }
        }

        private void OnTextBoxLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            this.CommitText();
        }

        private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (this._TextBox == null)
            {
                return;
            }

            foreach (char c in e.Text)
            {
                if (char.IsDigit(c) == true)
                {
                    continue;
                }

                if (c == '-' && this.EffectiveMinimum < 0 &&
                    this._TextBox.SelectionStart == 0 &&
                    this._TextBox.Text.StartsWith("-", StringComparison.Ordinal) == false)
                {
                    continue;
                }

                e.Handled = true;
                return;
            }
        }

        private void OnTextChanged(object sender, TextChangedEventArgs e)
        {
            if (this._SyncingText == true || this._TextBox == null)
            {
                return;
            }

            long parsed;
            if (long.TryParse(
                    this._TextBox.Text,
                    NumberStyles.Integer,
                    CultureInfo.CurrentCulture,
                    out parsed) == true)
            {
                if (parsed < this.EffectiveMinimum)
                {
                    parsed = this.EffectiveMinimum;
                }

                if (parsed > this.EffectiveMaximum)
                {
                    parsed = this.EffectiveMaximum;
                }

                if (this.Value != (int)parsed)
                {
                    // Setting Value syncs the text back; keep the
                    // caret where Terry is typing.
                    int caret = this._TextBox.SelectionStart;
                    this.Value = (int)parsed;
                    if (caret <= this._TextBox.Text.Length)
                    {
                        this._TextBox.SelectionStart = caret;
                    }
                }
            }
        }

        private void CommitText()
        {
            if (this._TextBox == null)
            {
                return;
            }

            long parsed;
            if (long.TryParse(
                    this._TextBox.Text,
                    NumberStyles.Integer,
                    CultureInfo.CurrentCulture,
                    out parsed) == true)
            {
                if (parsed < this.EffectiveMinimum)
                {
                    parsed = this.EffectiveMinimum;
                }

                if (parsed > this.EffectiveMaximum)
                {
                    parsed = this.EffectiveMaximum;
                }

                this.Value = (int)parsed;
            }

            this.SyncText();
        }

        private void SyncText()
        {
            if (this._TextBox == null)
            {
                return;
            }

            string text = this.Value.ToString(CultureInfo.CurrentCulture);
            if (this._TextBox.Text == text)
            {
                return;
            }

            this._SyncingText = true;
            try
            {
                this._TextBox.Text = text;
            }
            finally
            {
                this._SyncingText = false;
            }
        }

        private void UpdateSpinButtons()
        {
            bool canSpin = this.IsEnabled && this.IsReadOnly == false &&
                           this.AllowSpin;
            if (this._IncreaseButton != null)
            {
                this._IncreaseButton.IsEnabled =
                    canSpin && this.Value < this.EffectiveMaximum;
            }

            if (this._DecreaseButton != null)
            {
                this._DecreaseButton.IsEnabled =
                    canSpin && this.Value > this.EffectiveMinimum;
            }
        }
    }
}
