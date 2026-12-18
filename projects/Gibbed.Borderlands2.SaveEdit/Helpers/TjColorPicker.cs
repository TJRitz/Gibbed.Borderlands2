// TJ ColorPicker, added 2026-12-17: Terry's own colour picker,
// replacing Xceed's ColorPicker on the Settings tab (the fifteen
// custom theme colours) and Xceed's ColorCanvas behind its
// Advanced button. Same behavior his hands expect: the closed
// face shows the colour (and its name), the chevron drops the
// palette with Available / Standard / Recent colours, picking a
// swatch sets the colour and closes, and Advanced swaps the
// palette for the full canvas — saturation/value square, hue and
// alpha sliders, R/G/B/A boxes and a hex box. Recent colours are
// shared by every picker, the way the old one shared them.
// Theme-native: the templates in App.xaml paint it from the Tj
// brushes, keeping the part names the themed template already
// used (PART_ColorPickerToggleButton and friends).

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace Gibbed.Borderlands2.SaveEdit
{
    public enum TjColorMode
    {
        ColorPalette,
        ColorCanvas,
    }

    public class TjColorItem
    {
        public TjColorItem(string name, Color color)
        {
            this.Name = name;
            this.Color = color;
        }

        public string Name { get; private set; }

        public Color Color { get; private set; }
    }

    public class TjColorToBrushConverter : IValueConverter
    {
        public object Convert(
            object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Color)
            {
                return new SolidColorBrush((Color)value);
            }

            return Brushes.Transparent;
        }

        public object ConvertBack(
            object value, Type targetType, object parameter, CultureInfo culture)
        {
            SolidColorBrush brush = value as SolidColorBrush;
            return brush == null ? (object)null : brush.Color;
        }
    }

    public class TjColorPicker : Control
    {
        private static readonly ObservableCollection<TjColorItem> SharedRecentColors =
            new ObservableCollection<TjColorItem>();

        private ListBox _AvailableColorsList;
        private ListBox _StandardColorsList;
        private ListBox _RecentColorsList;
        private Button _ColorModeButton;

        static TjColorPicker()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(typeof(TjColorPicker)));
            FocusableProperty.OverrideMetadata(
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(false));
        }

        public TjColorPicker()
        {
            this.AvailableColors = BuildAvailableColors();
            this.StandardColors = BuildStandardColors();
            this.RecentColors = SharedRecentColors;
        }

        public static readonly DependencyProperty SelectedColorProperty =
            DependencyProperty.Register(
                "SelectedColor",
                typeof(Color?),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(
                    null,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnSelectedColorChanged)
                {
                    DefaultUpdateSourceTrigger =
                        UpdateSourceTrigger.PropertyChanged,
                });

        public Color? SelectedColor
        {
            get { return (Color?)this.GetValue(SelectedColorProperty); }
            set { this.SetValue(SelectedColorProperty, value); }
        }

        private static readonly DependencyPropertyKey SelectedColorTextKey =
            DependencyProperty.RegisterReadOnly(
                "SelectedColorText",
                typeof(string),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(string.Empty));

        public static readonly DependencyProperty SelectedColorTextProperty =
            SelectedColorTextKey.DependencyProperty;

        public string SelectedColorText
        {
            get { return (string)this.GetValue(SelectedColorTextProperty); }
        }

        public static readonly DependencyProperty IsOpenProperty =
            DependencyProperty.Register(
                "IsOpen",
                typeof(bool),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(
                    false,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnIsOpenChanged));

        public bool IsOpen
        {
            get { return (bool)this.GetValue(IsOpenProperty); }
            set { this.SetValue(IsOpenProperty, value); }
        }

        public static readonly DependencyProperty ColorModeProperty =
            DependencyProperty.Register(
                "ColorMode",
                typeof(TjColorMode),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(TjColorMode.ColorPalette));

        public TjColorMode ColorMode
        {
            get { return (TjColorMode)this.GetValue(ColorModeProperty); }
            set { this.SetValue(ColorModeProperty, value); }
        }

        public static readonly DependencyProperty DisplayColorAndNameProperty =
            DependencyProperty.Register(
                "DisplayColorAndName",
                typeof(bool),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(true));

        public bool DisplayColorAndName
        {
            get { return (bool)this.GetValue(DisplayColorAndNameProperty); }
            set { this.SetValue(DisplayColorAndNameProperty, value); }
        }

        public static readonly DependencyProperty ShowDropDownButtonProperty =
            DependencyProperty.Register(
                "ShowDropDownButton",
                typeof(bool),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(true));

        public bool ShowDropDownButton
        {
            get { return (bool)this.GetValue(ShowDropDownButtonProperty); }
            set { this.SetValue(ShowDropDownButtonProperty, value); }
        }

        public static readonly DependencyProperty ShowAvailableColorsProperty =
            DependencyProperty.Register(
                "ShowAvailableColors",
                typeof(bool),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(true));

        public bool ShowAvailableColors
        {
            get { return (bool)this.GetValue(ShowAvailableColorsProperty); }
            set { this.SetValue(ShowAvailableColorsProperty, value); }
        }

        public static readonly DependencyProperty ShowStandardColorsProperty =
            DependencyProperty.Register(
                "ShowStandardColors",
                typeof(bool),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(true));

        public bool ShowStandardColors
        {
            get { return (bool)this.GetValue(ShowStandardColorsProperty); }
            set { this.SetValue(ShowStandardColorsProperty, value); }
        }

        public static readonly DependencyProperty ShowRecentColorsProperty =
            DependencyProperty.Register(
                "ShowRecentColors",
                typeof(bool),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(true));

        public bool ShowRecentColors
        {
            get { return (bool)this.GetValue(ShowRecentColorsProperty); }
            set { this.SetValue(ShowRecentColorsProperty, value); }
        }

        public static readonly DependencyProperty ShowAdvancedButtonProperty =
            DependencyProperty.Register(
                "ShowAdvancedButton",
                typeof(bool),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(true));

        public bool ShowAdvancedButton
        {
            get { return (bool)this.GetValue(ShowAdvancedButtonProperty); }
            set { this.SetValue(ShowAdvancedButtonProperty, value); }
        }

        public static readonly DependencyProperty UsingAlphaChannelProperty =
            DependencyProperty.Register(
                "UsingAlphaChannel",
                typeof(bool),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(true));

        public bool UsingAlphaChannel
        {
            get { return (bool)this.GetValue(UsingAlphaChannelProperty); }
            set { this.SetValue(UsingAlphaChannelProperty, value); }
        }

        public static readonly DependencyProperty AvailableColorsHeaderProperty =
            DependencyProperty.Register(
                "AvailableColorsHeader",
                typeof(object),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata("Available Colors"));

        public object AvailableColorsHeader
        {
            get { return this.GetValue(AvailableColorsHeaderProperty); }
            set { this.SetValue(AvailableColorsHeaderProperty, value); }
        }

        public static readonly DependencyProperty StandardColorsHeaderProperty =
            DependencyProperty.Register(
                "StandardColorsHeader",
                typeof(object),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata("Standard Colors"));

        public object StandardColorsHeader
        {
            get { return this.GetValue(StandardColorsHeaderProperty); }
            set { this.SetValue(StandardColorsHeaderProperty, value); }
        }

        public static readonly DependencyProperty RecentColorsHeaderProperty =
            DependencyProperty.Register(
                "RecentColorsHeader",
                typeof(object),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata("Recent Colors"));

        public object RecentColorsHeader
        {
            get { return this.GetValue(RecentColorsHeaderProperty); }
            set { this.SetValue(RecentColorsHeaderProperty, value); }
        }

        public static readonly DependencyProperty AdvancedButtonHeaderProperty =
            DependencyProperty.Register(
                "AdvancedButtonHeader",
                typeof(object),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata("Advanced"));

        public object AdvancedButtonHeader
        {
            get { return this.GetValue(AdvancedButtonHeaderProperty); }
            set { this.SetValue(AdvancedButtonHeaderProperty, value); }
        }

        public static readonly DependencyProperty StandardButtonHeaderProperty =
            DependencyProperty.Register(
                "StandardButtonHeader",
                typeof(object),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata("Standard"));

        public object StandardButtonHeader
        {
            get { return this.GetValue(StandardButtonHeaderProperty); }
            set { this.SetValue(StandardButtonHeaderProperty, value); }
        }

        public static readonly DependencyProperty ButtonStyleProperty =
            DependencyProperty.Register(
                "ButtonStyle",
                typeof(Style),
                typeof(TjColorPicker),
                new FrameworkPropertyMetadata(null));

        public Style ButtonStyle
        {
            get { return (Style)this.GetValue(ButtonStyleProperty); }
            set { this.SetValue(ButtonStyleProperty, value); }
        }

        public ObservableCollection<TjColorItem> AvailableColors { get; private set; }

        public ObservableCollection<TjColorItem> StandardColors { get; private set; }

        public ObservableCollection<TjColorItem> RecentColors { get; private set; }

        private static void OnSelectedColorChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            TjColorPicker picker = (TjColorPicker)d;
            picker.SetValue(
                SelectedColorTextKey,
                DescribeColor(picker.SelectedColor));
        }

        private static void OnIsOpenChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            TjColorPicker picker = (TjColorPicker)d;
            if ((bool)e.NewValue == false && picker.SelectedColor.HasValue)
            {
                // Closing the popup banks the colour as a recent,
                // so the next picker offers it back.
                AddRecentColor(picker.SelectedColor.Value);
            }
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            UnhookList(this._AvailableColorsList);
            UnhookList(this._StandardColorsList);
            UnhookList(this._RecentColorsList);
            if (this._ColorModeButton != null)
            {
                this._ColorModeButton.Click -= this.OnColorModeButtonClick;
            }

            this._AvailableColorsList = this.GetTemplateChild("PART_AvailableColors") as ListBox;
            this._StandardColorsList = this.GetTemplateChild("PART_StandardColors") as ListBox;
            this._RecentColorsList = this.GetTemplateChild("PART_RecentColors") as ListBox;
            this._ColorModeButton = this.GetTemplateChild("PART_ColorModeButton") as Button;

            HookList(this._AvailableColorsList);
            HookList(this._StandardColorsList);
            HookList(this._RecentColorsList);
            if (this._ColorModeButton != null)
            {
                this._ColorModeButton.Click += this.OnColorModeButtonClick;
            }
        }

        private void HookList(ListBox list)
        {
            if (list != null)
            {
                list.SelectionChanged += this.OnSwatchSelectionChanged;
            }
        }

        private void UnhookList(ListBox list)
        {
            if (list != null)
            {
                list.SelectionChanged -= this.OnSwatchSelectionChanged;
            }
        }

        private void OnSwatchSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ListBox list = sender as ListBox;
            TjColorItem item = list == null ? null : list.SelectedItem as TjColorItem;
            if (item == null)
            {
                return;
            }

            this.SelectedColor = item.Color;
            AddRecentColor(item.Color);
            this.IsOpen = false;
            list.SelectedItem = null;
        }

        private void OnColorModeButtonClick(object sender, RoutedEventArgs e)
        {
            this.ColorMode = this.ColorMode == TjColorMode.ColorPalette
                ? TjColorMode.ColorCanvas
                : TjColorMode.ColorPalette;
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (e.Key == Key.Escape && this.IsOpen == true)
            {
                this.IsOpen = false;
                e.Handled = true;
            }
        }

        private static void AddRecentColor(Color color)
        {
            for (int i = SharedRecentColors.Count - 1; i >= 0; i--)
            {
                if (SharedRecentColors[i].Color == color)
                {
                    SharedRecentColors.RemoveAt(i);
                }
            }

            SharedRecentColors.Insert(
                0, new TjColorItem(DescribeColor(color), color));
            while (SharedRecentColors.Count > 10)
            {
                SharedRecentColors.RemoveAt(SharedRecentColors.Count - 1);
            }
        }

        internal static string DescribeColor(Color? color)
        {
            if (color.HasValue == false)
            {
                return string.Empty;
            }

            string name = FindColorName(color.Value);
            if (name != null)
            {
                return name;
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "#{0:X2}{1:X2}{2:X2}{3:X2}",
                color.Value.A,
                color.Value.R,
                color.Value.G,
                color.Value.B);
        }

        private static string FindColorName(Color color)
        {
            foreach (PropertyInfo property in typeof(Colors).GetProperties(
                         BindingFlags.Public | BindingFlags.Static))
            {
                if (property.PropertyType == typeof(Color) &&
                    (Color)property.GetValue(null, null) == color)
                {
                    return property.Name;
                }
            }

            return null;
        }

        private static ObservableCollection<TjColorItem> BuildAvailableColors()
        {
            List<TjColorItem> items = new List<TjColorItem>();
            foreach (PropertyInfo property in typeof(Colors).GetProperties(
                         BindingFlags.Public | BindingFlags.Static))
            {
                if (property.PropertyType == typeof(Color))
                {
                    items.Add(new TjColorItem(
                        property.Name,
                        (Color)property.GetValue(null, null)));
                }
            }

            items.Sort((a, b) => string.Compare(
                a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return new ObservableCollection<TjColorItem>(items);
        }

        private static ObservableCollection<TjColorItem> BuildStandardColors()
        {
            // The standard palette rows the old picker offered:
            // greys, then saturated hues in light-to-dark rows.
            string[] hexes =
            {
                "#000000", "#434343", "#666666", "#999999", "#CCCCCC",
                "#EEEEEE", "#F3F3F3", "#FFFFFF",
                "#FF0000", "#FF9900", "#FFFF00", "#00FF00", "#00FFFF",
                "#0000FF", "#9900FF", "#FF00FF",
                "#F4CCCC", "#FCE5CD", "#FFF2CC", "#D9EAD3", "#D0E0E3",
                "#CFE2F3", "#D9D2E9", "#EAD1DC",
                "#EA9999", "#F9CB9C", "#FFE599", "#B6D7A8", "#A2C4C9",
                "#9FC5E8", "#B4A7D6", "#D5A6BD",
                "#E06666", "#F6B26B", "#FFD966", "#93C47D", "#76A5AF",
                "#6FA8DC", "#8E7CC3", "#C27BA0",
                "#CC0000", "#E69138", "#F1C232", "#6AA84F", "#45818E",
                "#3D85C6", "#674EA7", "#A64D79",
                "#990000", "#B45F06", "#BF9000", "#38761D", "#134F5C",
                "#0B5394", "#351C75", "#741B47",
                "#660000", "#783F04", "#7F6000", "#274E13", "#0C343D",
                "#073763", "#20124D", "#4C1130",
            };

            ObservableCollection<TjColorItem> items =
                new ObservableCollection<TjColorItem>();
            foreach (string hex in hexes)
            {
                Color color = (Color)ColorConverter.ConvertFromString(hex);
                items.Add(new TjColorItem(DescribeColor(color), color));
            }

            return items;
        }
    }

    // The Advanced canvas: saturation/value square with a draggable
    // thumb, hue and alpha sliders, R/G/B/A number boxes and a hex
    // box, all kept in step with SelectedColor.
    public class TjColorCanvas : Control
    {
        private Border _SvSurface;
        private FrameworkElement _SvThumb;
        private Slider _HueSlider;
        private Slider _AlphaSlider;
        private TjIntegerUpDown _RedBox;
        private TjIntegerUpDown _GreenBox;
        private TjIntegerUpDown _BlueBox;
        private TjIntegerUpDown _AlphaBox;
        private TextBox _HexBox;
        private bool _Syncing;
        private double _Hue;
        private double _Saturation;
        private double _Value;

        static TjColorCanvas()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(TjColorCanvas),
                new FrameworkPropertyMetadata(typeof(TjColorCanvas)));
            FocusableProperty.OverrideMetadata(
                typeof(TjColorCanvas),
                new FrameworkPropertyMetadata(false));
        }

        public static readonly DependencyProperty SelectedColorProperty =
            DependencyProperty.Register(
                "SelectedColor",
                typeof(Color?),
                typeof(TjColorCanvas),
                new FrameworkPropertyMetadata(
                    null,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnSelectedColorChanged)
                {
                    DefaultUpdateSourceTrigger =
                        UpdateSourceTrigger.PropertyChanged,
                });

        public Color? SelectedColor
        {
            get { return (Color?)this.GetValue(SelectedColorProperty); }
            set { this.SetValue(SelectedColorProperty, value); }
        }

        public static readonly DependencyProperty UsingAlphaChannelProperty =
            DependencyProperty.Register(
                "UsingAlphaChannel",
                typeof(bool),
                typeof(TjColorCanvas),
                new FrameworkPropertyMetadata(true, OnUsingAlphaChanged));

        public bool UsingAlphaChannel
        {
            get { return (bool)this.GetValue(UsingAlphaChannelProperty); }
            set { this.SetValue(UsingAlphaChannelProperty, value); }
        }

        private static void OnSelectedColorChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            TjColorCanvas canvas = (TjColorCanvas)d;
            if (canvas._Syncing == false)
            {
                canvas.LoadFromColor();
            }
        }

        private static void OnUsingAlphaChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            ((TjColorCanvas)d).SyncControls();
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            if (this._SvSurface != null)
            {
                this._SvSurface.MouseLeftButtonDown -= this.OnSvMouseDown;
                this._SvSurface.MouseMove -= this.OnSvMouseMove;
                this._SvSurface.MouseLeftButtonUp -= this.OnSvMouseUp;
                this._SvSurface.SizeChanged -= this.OnSvSizeChanged;
            }

            UnhookSlider(this._HueSlider);
            UnhookSlider(this._AlphaSlider);
            UnhookBox(this._RedBox);
            UnhookBox(this._GreenBox);
            UnhookBox(this._BlueBox);
            UnhookBox(this._AlphaBox);
            if (this._HexBox != null)
            {
                this._HexBox.LostKeyboardFocus -= this.OnHexCommit;
                this._HexBox.KeyDown -= this.OnHexKeyDown;
            }

            this._SvSurface = this.GetTemplateChild("PART_SvSurface") as Border;
            this._SvThumb = this.GetTemplateChild("PART_SvThumb") as FrameworkElement;
            this._HueSlider = this.GetTemplateChild("PART_HueSlider") as Slider;
            this._AlphaSlider = this.GetTemplateChild("PART_AlphaSlider") as Slider;
            this._RedBox = this.GetTemplateChild("PART_RedBox") as TjIntegerUpDown;
            this._GreenBox = this.GetTemplateChild("PART_GreenBox") as TjIntegerUpDown;
            this._BlueBox = this.GetTemplateChild("PART_BlueBox") as TjIntegerUpDown;
            this._AlphaBox = this.GetTemplateChild("PART_AlphaBox") as TjIntegerUpDown;
            this._HexBox = this.GetTemplateChild("PART_HexBox") as TextBox;

            if (this._SvSurface != null)
            {
                this._SvSurface.MouseLeftButtonDown += this.OnSvMouseDown;
                this._SvSurface.MouseMove += this.OnSvMouseMove;
                this._SvSurface.MouseLeftButtonUp += this.OnSvMouseUp;
                this._SvSurface.SizeChanged += this.OnSvSizeChanged;
            }

            HookSlider(this._HueSlider);
            HookSlider(this._AlphaSlider);
            HookBox(this._RedBox);
            HookBox(this._GreenBox);
            HookBox(this._BlueBox);
            HookBox(this._AlphaBox);
            if (this._HexBox != null)
            {
                this._HexBox.LostKeyboardFocus += this.OnHexCommit;
                this._HexBox.KeyDown += this.OnHexKeyDown;
            }

            this.LoadFromColor();
        }

        private void HookSlider(Slider slider)
        {
            if (slider != null)
            {
                slider.ValueChanged += this.OnSliderChanged;
            }
        }

        private void UnhookSlider(Slider slider)
        {
            if (slider != null)
            {
                slider.ValueChanged -= this.OnSliderChanged;
            }
        }

        private void HookBox(TjIntegerUpDown box)
        {
            if (box != null)
            {
                box.LostKeyboardFocus += this.OnRgbCommit;
                box.KeyDown += this.OnRgbKeyDown;
            }
        }

        private void UnhookBox(TjIntegerUpDown box)
        {
            if (box != null)
            {
                box.LostKeyboardFocus -= this.OnRgbCommit;
                box.KeyDown -= this.OnRgbKeyDown;
            }
        }

        private void LoadFromColor()
        {
            Color color = this.SelectedColor.HasValue
                ? this.SelectedColor.Value
                : Colors.Black;
            RgbToHsv(color, out this._Hue, out this._Saturation, out this._Value);
            this.SyncControls();
        }

        private void SyncControls()
        {
            Color color = this.SelectedColor.HasValue
                ? this.SelectedColor.Value
                : Colors.Black;

            this._Syncing = true;
            try
            {
                if (this._HueSlider != null)
                {
                    this._HueSlider.Value = this._Hue;
                }

                if (this._AlphaSlider != null)
                {
                    this._AlphaSlider.Value = color.A;
                    this._AlphaSlider.Visibility = this.UsingAlphaChannel
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }

                SetBox(this._RedBox, color.R);
                SetBox(this._GreenBox, color.G);
                SetBox(this._BlueBox, color.B);
                SetBox(this._AlphaBox, color.A);
                if (this._AlphaBox != null)
                {
                    this._AlphaBox.Visibility = this.UsingAlphaChannel
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }

                if (this._HexBox != null && this._HexBox.IsKeyboardFocusWithin == false)
                {
                    this._HexBox.Text = string.Format(
                        CultureInfo.InvariantCulture,
                        "#{0:X2}{1:X2}{2:X2}{3:X2}",
                        color.A, color.R, color.G, color.B);
                }

                this.PaintSvSurface();
                this.PlaceSvThumb();
            }
            finally
            {
                this._Syncing = false;
            }
        }

        private static void SetBox(TjIntegerUpDown box, int value)
        {
            if (box != null && box.IsKeyboardFocusWithin == false)
            {
                box.Value = value;
            }
        }

        private void PaintSvSurface()
        {
            if (this._SvSurface == null)
            {
                return;
            }

            // White-to-hue across, transparent-to-black down: the
            // standard saturation/value square.
            Color hueColor = HsvToRgb(this._Hue, 1.0, 1.0, 255);
            LinearGradientBrush across = new LinearGradientBrush(
                Colors.White, hueColor, 0.0);
            LinearGradientBrush down = new LinearGradientBrush(
                Color.FromArgb(0, 0, 0, 0), Colors.Black, 90.0);

            Grid layers = this._SvSurface.Child as Grid;
            if (layers != null && layers.Children.Count >= 2)
            {
                ((Border)layers.Children[0]).Background = across;
                ((Border)layers.Children[1]).Background = down;
            }
        }

        private void PlaceSvThumb()
        {
            if (this._SvSurface == null || this._SvThumb == null)
            {
                return;
            }

            double width = this._SvSurface.ActualWidth;
            double height = this._SvSurface.ActualHeight;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            Canvas.SetLeft(
                this._SvThumb,
                this._Saturation * width - this._SvThumb.ActualWidth / 2.0);
            Canvas.SetTop(
                this._SvThumb,
                (1.0 - this._Value) * height - this._SvThumb.ActualHeight / 2.0);
        }

        private void OnSvSizeChanged(object sender, SizeChangedEventArgs e)
        {
            this.PlaceSvThumb();
        }

        private void OnSvMouseDown(object sender, MouseButtonEventArgs e)
        {
            this._SvSurface.CaptureMouse();
            this.UpdateSvFromMouse(e);
            e.Handled = true;
        }

        private void OnSvMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed &&
                this._SvSurface.IsMouseCaptured == true)
            {
                this.UpdateSvFromMouse(e);
            }
        }

        private void OnSvMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (this._SvSurface.IsMouseCaptured == true)
            {
                this._SvSurface.ReleaseMouseCapture();
            }
        }

        private void UpdateSvFromMouse(MouseEventArgs e)
        {
            Point point = e.GetPosition(this._SvSurface);
            double width = Math.Max(1.0, this._SvSurface.ActualWidth);
            double height = Math.Max(1.0, this._SvSurface.ActualHeight);
            this._Saturation = Clamp01(point.X / width);
            this._Value = Clamp01(1.0 - point.Y / height);
            this.PushHsvColor();
        }

        private void OnSliderChanged(
            object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (this._Syncing == true)
            {
                return;
            }

            if (sender == this._HueSlider)
            {
                this._Hue = this._HueSlider.Value;
            }

            this.PushHsvColor();
        }

        private void PushHsvColor()
        {
            byte alpha = this.SelectedColor.HasValue
                ? this.SelectedColor.Value.A
                : (byte)255;
            if (this._AlphaSlider != null && this.UsingAlphaChannel == true)
            {
                alpha = (byte)Math.Round(this._AlphaSlider.Value);
            }
            else if (this.UsingAlphaChannel == false)
            {
                alpha = 255;
            }

            this._Syncing = true;
            try
            {
                this.SelectedColor = HsvToRgb(
                    this._Hue, this._Saturation, this._Value, alpha);
            }
            finally
            {
                this._Syncing = false;
            }

            this.SyncControls();
        }

        private void OnRgbKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                this.OnRgbCommit(sender, e);
            }
        }

        private void OnRgbCommit(object sender, RoutedEventArgs e)
        {
            if (this._Syncing == true || this._RedBox == null)
            {
                return;
            }

            Color color = Color.FromArgb(
                (byte)(this.UsingAlphaChannel && this._AlphaBox != null
                    ? this._AlphaBox.Value
                    : 255),
                (byte)this._RedBox.Value,
                (byte)this._GreenBox.Value,
                (byte)this._BlueBox.Value);
            this._Syncing = true;
            try
            {
                this.SelectedColor = color;
            }
            finally
            {
                this._Syncing = false;
            }

            RgbToHsv(color, out this._Hue, out this._Saturation, out this._Value);
            this.SyncControls();
        }

        private void OnHexKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                this.OnHexCommit(sender, e);
                e.Handled = true;
            }
        }

        private void OnHexCommit(object sender, RoutedEventArgs e)
        {
            if (this._Syncing == true || this._HexBox == null)
            {
                return;
            }

            try
            {
                object converted = ColorConverter.ConvertFromString(
                    this._HexBox.Text.Trim());
                if (converted is Color)
                {
                    Color color = (Color)converted;
                    this._Syncing = true;
                    try
                    {
                        this.SelectedColor = color;
                    }
                    finally
                    {
                        this._Syncing = false;
                    }

                    RgbToHsv(
                        color, out this._Hue, out this._Saturation, out this._Value);
                }
            }
            catch (FormatException)
            {
                // A half-typed hex value just reverts on sync.
            }

            this.SyncControls();
        }

        private static double Clamp01(double value)
        {
            return value < 0.0 ? 0.0 : value > 1.0 ? 1.0 : value;
        }

        internal static void RgbToHsv(
            Color color, out double hue, out double saturation, out double value)
        {
            double r = color.R / 255.0;
            double g = color.G / 255.0;
            double b = color.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;

            value = max;
            saturation = max <= 0.0 ? 0.0 : delta / max;
            if (delta <= 0.0)
            {
                hue = 0.0;
            }
            else if (max == r)
            {
                hue = 60.0 * (((g - b) / delta) % 6.0);
            }
            else if (max == g)
            {
                hue = 60.0 * ((b - r) / delta + 2.0);
            }
            else
            {
                hue = 60.0 * ((r - g) / delta + 4.0);
            }

            if (hue < 0.0)
            {
                hue += 360.0;
            }
        }

        internal static Color HsvToRgb(
            double hue, double saturation, double value, byte alpha)
        {
            double c = value * saturation;
            double x = c * (1.0 - Math.Abs(hue / 60.0 % 2.0 - 1.0));
            double m = value - c;
            double r, g, b;
            if (hue < 60.0) { r = c; g = x; b = 0.0; }
            else if (hue < 120.0) { r = x; g = c; b = 0.0; }
            else if (hue < 180.0) { r = 0.0; g = c; b = x; }
            else if (hue < 240.0) { r = 0.0; g = x; b = c; }
            else if (hue < 300.0) { r = x; g = 0.0; b = c; }
            else { r = c; g = 0.0; b = x; }

            return Color.FromArgb(
                alpha,
                (byte)Math.Round((r + m) * 255.0),
                (byte)Math.Round((g + m) * 255.0),
                (byte)Math.Round((b + m) * 255.0));
        }
    }
}
