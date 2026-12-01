// Added 2026-12-01 (TJRitz fork): theme styles for the Xceed
// number boxes that XAML cannot name.
//
// The Raw tab's PropertyGrid edits uint/ushort/float/byte values
// with Xceed's UIntegerUpDown / UShortUpDown / SingleUpDown /
// ByteUpDown editors. Byte and Single are public, so App.xaml
// styles them directly. SByte / UShort / UInteger / ULong are
// NOT public in Xceed.Wpf.Toolkit 2.7 (kept off the public API
// for CLS compliance), and the markup compiler refuses
// non-public types in a Style TargetType (error MC3064), so
// those four get the same TjUpDownBaseStyle here instead:
// styles built in code are not subject to the markup rule.
// TimeSpanUpDown is included for the same reason in case a
// toolkit version hides or drops it. Any type that is missing
// is skipped, and a failure here only leaves those editors
// stock-styled — it must never break startup.

using System;
using System.Windows;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class NonPublicUpDownStyles
    {
        private static readonly string[] _TypeNames =
        {
            "SByteUpDown",
            "UShortUpDown",
            "UIntegerUpDown",
            "ULongUpDown",
            "TimeSpanUpDown",
        };

        public static void Register()
        {
            try
            {
                var application = Application.Current;
                if (application == null)
                {
                    return;
                }

                var baseStyle = application.TryFindResource("TjUpDownBaseStyle") as Style;
                if (baseStyle == null)
                {
                    return;
                }

                var assembly = typeof(Xceed.Wpf.Toolkit.IntegerUpDown).Assembly;
                foreach (var typeName in _TypeNames)
                {
                    var type = assembly.GetType("Xceed.Wpf.Toolkit." + typeName);
                    if (type == null || application.Resources.Contains(type) == true)
                    {
                        continue;
                    }

                    application.Resources[type] = new Style(type, baseStyle);
                }
            }
            catch (Exception ex)
            {
                ErrorLog.Log("Non-public UpDown style registration failed", ex);
            }
        }
    }
}
