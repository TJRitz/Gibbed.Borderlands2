// Parts Guide thumbnails (TJ Ritz's fork, 2026-12-06).
// Part renders are produced offline from the game packages
// (mesh export + headless render) and shipped as a thumbnail
// pack the editor caches under %APPDATA%; a small prototype
// set rides embedded in GameInfo so the guide shows real
// renders before the pack lands. Missing renders show the
// slot placeholder, never a broken image.

using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class PartsGuideThumbs
    {
        public static string CacheDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "TJ Ritzs Borderlands Save Editor", "part-thumbs");
            }
        }

        public static BitmapImage Load(string thumbKey)
        {
            if (string.IsNullOrEmpty(thumbKey) == true)
            {
                return null;
            }
            try
            {
                var cached = Path.Combine(CacheDirectory, thumbKey + ".png");
                if (File.Exists(cached) == true)
                {
                    return LoadFromFile(cached);
                }
                var assembly = Assembly.GetAssembly(typeof(Gibbed.Borderlands2.GameInfo.InfoManager));
                using (var stream = assembly.GetManifestResourceStream(
                    "Gibbed.Borderlands2.GameInfo.Resources.PartThumbs." + thumbKey + ".png"))
                {
                    if (stream == null)
                    {
                        return null;
                    }
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                    return image;
                }
            }
            catch
            {
                return null;
            }
        }

        private static BitmapImage LoadFromFile(string path)
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource = new Uri(path, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            return image;
        }
    }

    internal sealed class PartsGuideThumbConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return PartsGuideThumbs.Load(value as string);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}
