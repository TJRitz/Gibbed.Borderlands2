// TJ PropertyGrid, added 2026-12-17: Terry's own property grid,
// replacing Xceed's PropertyGrid (the old Raw tab's editor; the
// Raw tab itself was retired earlier, and this grid is the
// replacement standing ready in its place). Same behavior the
// old grid offered: pick an object and its public properties
// list by category or alphabetically, the search box filters by
// name, nested objects expand in place, and each value edits
// with the right editor — checkbox for bools, dropdown for
// enums, TJ number boxes for numbers, TJ colour picker for
// colours, text box for strings. Edits write straight back to
// the object. Theme-native: TjPropertyGrid.xaml paints it from
// the Tj brushes, with the same layout the themed Xceed template
// wore (title row, sort toggles, watermark search box, summary
// footer, draggable name column).

using System;
using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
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
    public enum TjPropertyEditorKind
    {
        Text,
        Boolean,
        Enum,
        Integer,
        Double,
        Color,
        Expandable,
        ReadOnly,
    }

    public class TjPropertyItem : INotifyPropertyChanged
    {
        private readonly object _Instance;
        private readonly PropertyInfo _Property;
        private bool _IsExpanded;

        public TjPropertyItem(object instance, PropertyInfo property)
        {
            this._Instance = instance;
            this._Property = property;
            this.Children = new ObservableCollection<TjPropertyItem>();

            DisplayNameAttribute displayName =
                GetAttribute<DisplayNameAttribute>(property);
            this.DisplayName = displayName != null
                ? displayName.DisplayName
                : property.Name;

            DescriptionAttribute description =
                GetAttribute<DescriptionAttribute>(property);
            this.Description = description != null
                ? description.Description
                : string.Empty;

            CategoryAttribute category =
                GetAttribute<CategoryAttribute>(property);
            this.Category = category != null && string.IsNullOrEmpty(category.Category) == false
                ? category.Category
                : "Misc";

            this.IsReadOnly = property.CanWrite == false ||
                GetAttribute<ReadOnlyAttribute>(property) != null &&
                GetAttribute<ReadOnlyAttribute>(property).IsReadOnly;

            this.EditorKind = Classify(property.PropertyType, this.IsReadOnly);
            if (this.EditorKind == TjPropertyEditorKind.Enum)
            {
                this.EnumValues = Enum.GetValues(property.PropertyType);
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public string DisplayName { get; private set; }

        public string Description { get; private set; }

        public string Category { get; private set; }

        public bool IsReadOnly { get; private set; }

        public TjPropertyEditorKind EditorKind { get; private set; }

        public Array EnumValues { get; private set; }

        public ObservableCollection<TjPropertyItem> Children { get; private set; }

        public bool IsExpanded
        {
            get { return this._IsExpanded; }
            set
            {
                if (this._IsExpanded != value)
                {
                    this._IsExpanded = value;
                    if (value == true)
                    {
                        this.LoadChildren();
                    }

                    this.Notify(nameof(IsExpanded));
                }
            }
        }

        public object Value
        {
            get
            {
                try
                {
                    return this._Property.GetValue(this._Instance, null);
                }
                catch (Exception)
                {
                    return null;
                }
            }
            set
            {
                if (this.IsReadOnly == true || value == null)
                {
                    return;
                }

                try
                {
                    object converted = ConvertValue(value, this._Property.PropertyType);
                    if (converted == null)
                    {
                        return;
                    }

                    object current = this.Value;
                    if (object.Equals(current, converted) == false)
                    {
                        this._Property.SetValue(this._Instance, converted, null);
                    }
                }
                catch (Exception)
                {
                    // A value the object refuses just reverts.
                }

                this.Notify(nameof(Value));
            }
        }

        public string ValueText
        {
            get
            {
                object value = this.Value;
                if (value == null)
                {
                    return string.Empty;
                }

                IEnumerable enumerable = value as IEnumerable;
                if (enumerable != null && value is string == false)
                {
                    int count = 0;
                    foreach (object ignored in enumerable)
                    {
                        count++;
                    }

                    return string.Format(
                        CultureInfo.CurrentCulture,
                        "{0} ({1} items)",
                        value.GetType().Name,
                        count);
                }

                return System.Convert.ToString(value, CultureInfo.CurrentCulture);
            }
        }

        private void LoadChildren()
        {
            this.Children.Clear();
            object value = this.Value;
            if (value == null)
            {
                return;
            }

            foreach (PropertyInfo property in SortedProperties(value.GetType()))
            {
                this.Children.Add(new TjPropertyItem(value, property));
            }
        }

        internal static PropertyInfo[] SortedProperties(Type type)
        {
            System.Collections.Generic.List<PropertyInfo> properties =
                new System.Collections.Generic.List<PropertyInfo>();
            foreach (PropertyInfo property in type.GetProperties(
                         BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.CanRead == false ||
                    property.GetIndexParameters().Length > 0)
                {
                    continue;
                }

                BrowsableAttribute browsable =
                    GetAttribute<BrowsableAttribute>(property);
                if (browsable != null && browsable.Browsable == false)
                {
                    continue;
                }

                properties.Add(property);
            }

            properties.Sort((a, b) => string.Compare(
                a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return properties.ToArray();
        }

        private static TjPropertyEditorKind Classify(Type type, bool isReadOnly)
        {
            Type underlying = Nullable.GetUnderlyingType(type) ?? type;
            if (underlying == typeof(bool))
            {
                return TjPropertyEditorKind.Boolean;
            }

            if (underlying.IsEnum)
            {
                return TjPropertyEditorKind.Enum;
            }

            if (underlying == typeof(Color))
            {
                return TjPropertyEditorKind.Color;
            }

            if (underlying == typeof(byte) || underlying == typeof(sbyte) ||
                underlying == typeof(short) || underlying == typeof(ushort) ||
                underlying == typeof(int) || underlying == typeof(uint) ||
                underlying == typeof(long) || underlying == typeof(ulong))
            {
                return TjPropertyEditorKind.Integer;
            }

            if (underlying == typeof(float) || underlying == typeof(double) ||
                underlying == typeof(decimal))
            {
                return TjPropertyEditorKind.Double;
            }

            if (underlying == typeof(string))
            {
                return isReadOnly
                    ? TjPropertyEditorKind.ReadOnly
                    : TjPropertyEditorKind.Text;
            }

            if (underlying.IsValueType == false &&
                typeof(IEnumerable).IsAssignableFrom(underlying) == false)
            {
                return TjPropertyEditorKind.Expandable;
            }

            return TjPropertyEditorKind.ReadOnly;
        }

        private static object ConvertValue(object value, Type targetType)
        {
            Type underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;
            if (underlying.IsInstanceOfType(value))
            {
                return value;
            }

            if (underlying.IsEnum)
            {
                return Enum.ToObject(underlying, value);
            }

            return System.Convert.ChangeType(value, underlying, CultureInfo.CurrentCulture);
        }

        private static T GetAttribute<T>(PropertyInfo property)
            where T : Attribute
        {
            object[] attributes = property.GetCustomAttributes(typeof(T), true);
            return attributes.Length > 0 ? (T)attributes[0] : null;
        }

        private void Notify(string propertyName)
        {
            PropertyChangedEventHandler handler = this.PropertyChanged;
            if (handler != null)
            {
                handler(this, new PropertyChangedEventArgs(propertyName));
            }
        }
    }

    public class TjObjectToIntConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value == null
                ? 0
                : System.Convert.ToInt32(value, CultureInfo.CurrentCulture);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value;
        }
    }

    public class TjObjectToDoubleConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value == null
                ? 0.0
                : System.Convert.ToDouble(value, CultureInfo.CurrentCulture);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value;
        }
    }

    public class TjObjectToBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is bool && (bool)value;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value;
        }
    }

    public class TjObjectToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is Color ? (Color?)value : null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value;
        }
    }

    public class TjInverseBoolConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is bool && (bool)value == false;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is bool && (bool)value == false;
        }
    }

    public class TjPropertyGrid : Control
    {
        private ItemsControl _ItemsControl;
        private Thumb _DragThumb;
        private ICollectionView _View;

        static TjPropertyGrid()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(typeof(TjPropertyGrid)));
        }

        public TjPropertyGrid()
        {
            this.Properties = new ObservableCollection<TjPropertyItem>();
            this.ClearFilterCommand = new TjRelayCommand(() => this.Filter = string.Empty);
        }

        public ObservableCollection<TjPropertyItem> Properties { get; private set; }

        public ICommand ClearFilterCommand { get; private set; }

        public static readonly DependencyProperty SelectedObjectProperty =
            DependencyProperty.Register(
                "SelectedObject",
                typeof(object),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(null, OnSelectedObjectChanged));

        public object SelectedObject
        {
            get { return this.GetValue(SelectedObjectProperty); }
            set { this.SetValue(SelectedObjectProperty, value); }
        }

        private static readonly DependencyPropertyKey SelectedObjectTypeNameKey =
            DependencyProperty.RegisterReadOnly(
                "SelectedObjectTypeName",
                typeof(string),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(string.Empty));

        public static readonly DependencyProperty SelectedObjectTypeNameProperty =
            SelectedObjectTypeNameKey.DependencyProperty;

        public string SelectedObjectTypeName
        {
            get { return (string)this.GetValue(SelectedObjectTypeNameProperty); }
        }

        private static readonly DependencyPropertyKey SelectedObjectNameKey =
            DependencyProperty.RegisterReadOnly(
                "SelectedObjectName",
                typeof(string),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(string.Empty));

        public static readonly DependencyProperty SelectedObjectNameProperty =
            SelectedObjectNameKey.DependencyProperty;

        public string SelectedObjectName
        {
            get { return (string)this.GetValue(SelectedObjectNameProperty); }
        }

        public static readonly DependencyProperty SelectedPropertyItemProperty =
            DependencyProperty.Register(
                "SelectedPropertyItem",
                typeof(TjPropertyItem),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(null));

        public TjPropertyItem SelectedPropertyItem
        {
            get { return (TjPropertyItem)this.GetValue(SelectedPropertyItemProperty); }
            set { this.SetValue(SelectedPropertyItemProperty, value); }
        }

        public static readonly DependencyProperty FilterProperty =
            DependencyProperty.Register(
                "Filter",
                typeof(string),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(
                    string.Empty,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnFilterChanged));

        public string Filter
        {
            get { return (string)this.GetValue(FilterProperty); }
            set { this.SetValue(FilterProperty, value); }
        }

        public static readonly DependencyProperty FilterWatermarkProperty =
            DependencyProperty.Register(
                "FilterWatermark",
                typeof(object),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata("Search"));

        public object FilterWatermark
        {
            get { return this.GetValue(FilterWatermarkProperty); }
            set { this.SetValue(FilterWatermarkProperty, value); }
        }

        public static readonly DependencyProperty IsCategorizedProperty =
            DependencyProperty.Register(
                "IsCategorized",
                typeof(bool),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(true, OnIsCategorizedChanged));

        public bool IsCategorized
        {
            get { return (bool)this.GetValue(IsCategorizedProperty); }
            set { this.SetValue(IsCategorizedProperty, value); }
        }

        public static readonly DependencyProperty ShowTitleProperty =
            DependencyProperty.Register(
                "ShowTitle",
                typeof(bool),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(true));

        public bool ShowTitle
        {
            get { return (bool)this.GetValue(ShowTitleProperty); }
            set { this.SetValue(ShowTitleProperty, value); }
        }

        public static readonly DependencyProperty ShowSortOptionsProperty =
            DependencyProperty.Register(
                "ShowSortOptions",
                typeof(bool),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(true));

        public bool ShowSortOptions
        {
            get { return (bool)this.GetValue(ShowSortOptionsProperty); }
            set { this.SetValue(ShowSortOptionsProperty, value); }
        }

        public static readonly DependencyProperty ShowSearchBoxProperty =
            DependencyProperty.Register(
                "ShowSearchBox",
                typeof(bool),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(true));

        public bool ShowSearchBox
        {
            get { return (bool)this.GetValue(ShowSearchBoxProperty); }
            set { this.SetValue(ShowSearchBoxProperty, value); }
        }

        public static readonly DependencyProperty ShowSummaryProperty =
            DependencyProperty.Register(
                "ShowSummary",
                typeof(bool),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(true));

        public bool ShowSummary
        {
            get { return (bool)this.GetValue(ShowSummaryProperty); }
            set { this.SetValue(ShowSummaryProperty, value); }
        }

        public static readonly DependencyProperty NameColumnWidthProperty =
            DependencyProperty.Register(
                "NameColumnWidth",
                typeof(double),
                typeof(TjPropertyGrid),
                new FrameworkPropertyMetadata(180.0));

        public double NameColumnWidth
        {
            get { return (double)this.GetValue(NameColumnWidthProperty); }
            set { this.SetValue(NameColumnWidthProperty, value); }
        }

        private static void OnSelectedObjectChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            ((TjPropertyGrid)d).RebuildProperties();
        }

        private static void OnFilterChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            TjPropertyGrid grid = (TjPropertyGrid)d;
            if (grid._View != null)
            {
                grid._View.Refresh();
            }
        }

        private static void OnIsCategorizedChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            ((TjPropertyGrid)d).ApplyGrouping();
        }

        private void RebuildProperties()
        {
            this.Properties.Clear();
            this.SelectedPropertyItem = null;

            object selected = this.SelectedObject;
            this.SetValue(
                SelectedObjectTypeNameKey,
                selected == null ? string.Empty : selected.GetType().Name);

            string name = string.Empty;
            if (selected != null)
            {
                PropertyInfo nameProperty = selected.GetType().GetProperty("Name");
                if (nameProperty != null && nameProperty.PropertyType == typeof(string))
                {
                    name = (string)nameProperty.GetValue(selected, null) ?? string.Empty;
                }

                foreach (PropertyInfo property in
                         TjPropertyItem.SortedProperties(selected.GetType()))
                {
                    this.Properties.Add(new TjPropertyItem(selected, property));
                }
            }

            this.SetValue(SelectedObjectNameKey, name);
            this.ApplyGrouping();
        }

        private void ApplyGrouping()
        {
            this._View = CollectionViewSource.GetDefaultView(this.Properties);
            if (this._View == null)
            {
                return;
            }

            this._View.GroupDescriptions.Clear();
            if (this.IsCategorized == true)
            {
                this._View.GroupDescriptions.Add(
                    new PropertyGroupDescription(nameof(TjPropertyItem.Category)));
            }

            this._View.Filter = this.MatchesFilter;
            this._View.Refresh();

            if (this._ItemsControl != null)
            {
                this._ItemsControl.ItemsSource = this._View;
            }
        }

        private bool MatchesFilter(object item)
        {
            TjPropertyItem property = item as TjPropertyItem;
            if (property == null || string.IsNullOrEmpty(this.Filter) == true)
            {
                return true;
            }

            return property.DisplayName.IndexOf(
                       this.Filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            if (this._DragThumb != null)
            {
                this._DragThumb.DragDelta -= this.OnDragThumbDelta;
            }

            if (this._ItemsControl != null)
            {
                this._ItemsControl.RemoveHandler(
                    MouseLeftButtonDownEvent,
                    new MouseButtonEventHandler(this.OnItemsMouseDown));
            }

            this._ItemsControl =
                this.GetTemplateChild("PART_PropertyItemsControl") as ItemsControl;
            this._DragThumb = this.GetTemplateChild("PART_DragThumb") as Thumb;

            if (this._DragThumb != null)
            {
                this._DragThumb.DragDelta += this.OnDragThumbDelta;
            }

            if (this._ItemsControl != null)
            {
                this._ItemsControl.AddHandler(
                    MouseLeftButtonDownEvent,
                    new MouseButtonEventHandler(this.OnItemsMouseDown),
                    true);
            }

            this.ApplyGrouping();
        }

        private void OnItemsMouseDown(object sender, MouseButtonEventArgs e)
        {
            FrameworkElement element = e.OriginalSource as FrameworkElement;
            while (element != null)
            {
                TjPropertyItem item = element.DataContext as TjPropertyItem;
                if (item != null)
                {
                    this.SelectedPropertyItem = item;
                    return;
                }

                element = VisualTreeHelper.GetParent(element) as FrameworkElement;
            }
        }

        private void OnDragThumbDelta(object sender, DragDeltaEventArgs e)
        {
            double width = this.NameColumnWidth + e.HorizontalChange;
            this.NameColumnWidth = Math.Max(60.0, Math.Min(600.0, width));
        }

        private class TjRelayCommand : ICommand
        {
            private readonly Action _Execute;

            public TjRelayCommand(Action execute)
            {
                this._Execute = execute;
            }

            public event EventHandler CanExecuteChanged
            {
                add { }
                remove { }
            }

            public bool CanExecute(object parameter)
            {
                return true;
            }

            public void Execute(object parameter)
            {
                this._Execute();
            }
        }
    }
}
