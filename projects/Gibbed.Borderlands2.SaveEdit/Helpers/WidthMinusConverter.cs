// Added 2026-12-05 (TJRitz fork): lets a ComboBox's selected-item
// text wrap inside the closed box. The selection-box template
// binds its width to the combo's actual width minus the toggle
// button and padding, so long part text wraps to a second line
// instead of cutting off (Terry's report).

using System;
using System.Globalization;
using System.Windows.Data;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal class WidthMinusConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            double width = value is double ? (double)value : 0;
            double minus = 0;
            if (parameter != null)
            {
                double.TryParse(parameter.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out minus);
            }

            double result = width - minus;
            return result > 0 ? result : 0;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
