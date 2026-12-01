/* Copyright (c) 2019 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

/* Altered 2026-11-30 (TJRitz fork): this is a copy of
 * Gibbed.Gearbox.WPF.ContainsToVisiblityConverter, moved into the
 * SaveEdit project because the original lives in the Gearbox
 * submodule, which the fork cannot change. The grouped-view branch
 * below is the fork's addition: the part dropdowns now bind
 * ItemsSource to a grouped ListCollectionView, which is IEnumerable
 * but not IEnumerable<string> and not an ItemCollection. */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace Gibbed.Borderlands2.SaveEdit
{
    public class ContainsToVisiblityConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Length != 2)
            {
                return Visibility.Collapsed;
            }

            if (values[0] is IEnumerable<string> strings)
            {
                var value = values[1];
                if (strings.Contains(value) == true)
                {
                    return Visibility.Collapsed;
                }
            }
            else if (values[0] is ItemCollection collection)
            {
                var value = values[1];
                if (collection.Contains(value) == true)
                {
                    return Visibility.Collapsed;
                }
            }
            // Added 2026-11-30 (TJRitz fork): the part dropdowns
            // now bind ItemsSource to a grouped ListCollectionView,
            // which is IEnumerable but not IEnumerable<string> and
            // not an ItemCollection - without this branch every old
            // warning icon would stay visible permanently. A view
            // enumerates its flat item list, so Contains still
            // answers the same question as for the plain list.
            else if (values[0] is System.Collections.IEnumerable enumerable)
            {
                var value = values[1];
                if (enumerable.Cast<object>().Contains(value) == true)
                {
                    return Visibility.Collapsed;
                }
            }

            // Added 2026-11-30 (TJRitz fork): a real "_None" part
            // (SG_Sight_None, ...) is the same choice as the "None"
            // entry - the asset lists no longer carry the real part, so
            // a stored one would otherwise flag this icon even though
            // the gun is fine. Treat it as contained when "None" is in
            // the list.
            if (values[1] is string nonePartValue &&
                SanityCheckerSettings.IsNonePart(nonePartValue) == true &&
                values[0] is System.Collections.IEnumerable enumerable2 &&
                enumerable2.Cast<object>().Contains("None") == true)
            {
                return Visibility.Collapsed;
            }

            return Visibility.Visible;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
