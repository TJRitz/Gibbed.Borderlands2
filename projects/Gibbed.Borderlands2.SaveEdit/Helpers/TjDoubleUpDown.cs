// TJ DoubleUpDown, added 2026-12-17: Terry's own decimal number
// input box, replacing Xceed's DoubleUpDown (Black Market amount,
// Profile percent and tokens). Same behavior his hands expect:
// type a number, arrow keys and the mouse wheel step it by
// Increment, the chevron buttons repeat while held, the value
// always clamps inside Minimum/Maximum, and FormatString decides
// how many decimals show. Theme-native: the template in App.xaml
// paints it from the Tj brushes, the same face as the TJ
// IntegerUpDown beside it.

using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Gibbed.Borderlands2.SaveEdit
{
    public class TjDoubleUpDown : Control
    {
        private TextBox _TextBox;
        private RepeatButton _IncreaseButton;
        private RepeatButton _DecreaseButton;
        private bool _SyncingText;

        static TjDoubleUpDown()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(TjDoubleUpDown),
                new FrameworkPropertyMetadata(typeof(TjDoubleUpDown)));
            FocusableProperty.OverrideMetadata(
                typeof(TjDoubleUpDown),
                new FrameworkPropertyMetadata(true));
            VerticalContentAlignmentProperty.OverrideMetadata(
                typeof(TjDoubleUpDown),
                new FrameworkPropertyMetadata(VerticalAlignment.Center));
        }

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(
                "Value",
                typeof(double),
                typeof(TjDoubleUpDown),
                new FrameworkPropertyMetadata(
                    0.0,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnValueChanged,
                    CoerceValue)
                {
                    DefaultUpdateSourceTrigger =
                        System.Windows.Data.UpdateSourceTrigger.PropertyChanged,
                });

        public double Value
        {
            get { return (double)this.GetValue(ValueProperty); }
            set { this.SetValue(ValueProperty, value); }
        }

        public static readonly DependencyProperty MinimumProperty =
            DependencyProperty.Register(
                "Minimum",
                typeof(double),
                typeof(TjDoubleUpDown),
                new FrameworkPropertyMetadata(double.MinValue, OnRangeChanged));

        public double Minimum
        {
            get { return (double)this.GetValue(MinimumProperty); }
            set { this.SetValue(MinimumProperty, value); }
        }

        public static readonly DependencyProperty MaximumProperty =
            DependencyProperty.Register(
                "Maximum",
                typeof(double),
                typeof(TjDoubleUpDown),
                new FrameworkPropertyMetadata(double.MaxValue, OnRangeChanged));

        public double Maximum
        {
            get { return (double)this.GetValue(MaximumProperty); }
            set { this.SetValue(MaximumProperty, value); }
        }

        public static readonly DependencyProperty IncrementProperty =
            DependencyProperty.Register(
                "Increment",
                typeof(double),
                typeof(TjDoubleUpDown),
                new FrameworkPropertyMetadata(1.0));

        public double Increment
        {
            get { return (double)this.GetValue(IncrementProperty); }
            set { this.SetValue(IncrementProperty, value); }
        }

        public static readonly DependencyProperty FormatStringProperty =
            DependencyProperty.Register(
                "FormatString",
                typeof(string),
                typeof(TjDoubleUpDown),
                new FrameworkPropertyMetadata(null, OnFormatStringChanged));

        public string FormatString
        {
            get { return (string)this.GetValue(FormatStringProperty); }
            set { this.SetValue(FormatStringProperty, value); }
        }

        private static void OnFormatStringChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            ((TjDoubleUpDown)d).SyncText();
        }

        public static readonly DependencyProperty AllowSpinProperty =
            DependencyProperty.Register(
                "AllowSpin",
                typeof(bool),
                typeof(TjDoubleUpDown),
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
                typeof(TjDoubleUpDown),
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
                typeof(TjDoubleUpDown),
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
                typeof(TjDoubleUpDown),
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
                typeof(TjDoubleUpDown),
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
                typeof(TjDoubleUpDown),
                new FrameworkPropertyMetadata(null));

        public DataTemplate WatermarkTemplate
        {
            get { return (DataTemplate)this.GetValue(WatermarkTemplateProperty); }
            set { this.SetValue(WatermarkTemplateProperty, value); }
        }

        private double EffectiveMinimum
        {
            get { return Math.Min(this.Minimum, this.Maximum); }
        }

        private double EffectiveMaximum
        {
            get { return Math.Max(this.Minimum, this.Maximum); }
        }

        private static object CoerceValue(DependencyObject d, object baseValue)
        {
            TjDoubleUpDown control = (TjDoubleUpDown)d;
            double value = (double)baseValue;
            if (value < control.EffectiveMinimum)
            {
                value = control.EffectiveMinimum;
            }

            if (value > control.EffectiveMaximum)
            {
                value = control.EffectiveMaximum;
            }

            return value;
        }

        private static void OnValueChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            TjDoubleUpDown control = (TjDoubleUpDown)d;
            control.SyncText();
            control.UpdateSpinButtons();
        }

        private static void OnRangeChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            TjDoubleUpDown control = (TjDoubleUpDown)d;
            control.CoerceValue(ValueProperty);
            control.SyncText();
            control.UpdateSpinButtons();
        }

        private static void OnSpinChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            ((TjDoubleUpDown)d).UpdateSpinButtons();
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

            double step = this.Increment == 0 ? 1.0 : Math.Abs(this.Increment);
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

            double step = this.Increment == 0 ? 1.0 : Math.Abs(this.Increment);
            if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            {
                step *= 10;
            }

            this.Step(e.Delta > 0 ? step : -step);
            e.Handled = true;
        }

        private void OnIncreaseClick(object sender, RoutedEventArgs e)
        {
            this.Step(this.Increment == 0 ? 1.0 : Math.Abs(this.Increment));
        }

        private void OnDecreaseClick(object sender, RoutedEventArgs e)
        {
            this.Step(this.Increment == 0 ? -1.0 : -Math.Abs(this.Increment));
        }

        private void Step(double delta)
        {
            if (this.IsEnabled == false || this.IsReadOnly == true ||
                this.AllowSpin == false)
            {
                return;
            }

            double next = this.Value + delta;
            if (next < this.EffectiveMinimum)
            {
                next = this.EffectiveMinimum;
            }

            if (next > this.EffectiveMaximum)
            {
                next = this.EffectiveMaximum;
            }

            // Round off binary dust from decimal steps (0.1
            // steps landing on 12.300000000000001).
            this.Value = Math.Round(next, 10);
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

                string separator = CultureInfo.CurrentCulture
                    .NumberFormat.NumberDecimalSeparator;
                if (separator.Length == 1 && c == separator[0] &&
                    this._TextBox.Text.Contains(separator) == false)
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

            double parsed;
            if (double.TryParse(
                    this._TextBox.Text,
                    NumberStyles.Float | NumberStyles.AllowThousands,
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

                if (this.Value != parsed)
                {
                    // Setting Value syncs the text back; keep the
                    // caret where Terry is typing.
                    int caret = this._TextBox.SelectionStart;
                    // Do not reformat mid-type: "12." must stay
                    // "12." while Terry is still typing the
                    // fraction, not snap to "12.0" under his
                    // caret. Commit on focus loss formats it.
                    this._SyncingText = true;
                    try
                    {
                        this.Value = parsed;
                    }
                    finally
                    {
                        this._SyncingText = false;
                    }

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

            double parsed;
            if (double.TryParse(
                    this._TextBox.Text,
                    NumberStyles.Float | NumberStyles.AllowThousands,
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

                this.Value = parsed;
            }

            this.SyncText();
        }

        private void SyncText()
        {
            if (this._SyncingText == true || this._TextBox == null)
            {
                return;
            }

            string text = string.IsNullOrEmpty(this.FormatString) == true
                ? this.Value.ToString(CultureInfo.CurrentCulture)
                : this.Value.ToString(this.FormatString, CultureInfo.CurrentCulture);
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
