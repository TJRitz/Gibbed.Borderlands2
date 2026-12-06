using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Gibbed.Borderlands2.SaveEdit
{
    public partial class ModsView : UserControl
    {
        public ModsView()
        {
            this.InitializeComponent();
            // 1.4.3: the wheel scrolls the page, not the inner lists.
            WheelScrolling.SetPageFirst(this, true);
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
