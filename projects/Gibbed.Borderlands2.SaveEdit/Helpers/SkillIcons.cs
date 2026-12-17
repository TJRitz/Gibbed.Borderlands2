// Added 2026-12-05 (TJRitz fork): real in-game skill icons on
// the skill tiles. Icons ship as three sprite sheets (one per
// game) plus a code -> rectangle map, embedded in GameInfo.
// Coverage is complete: BL1 88/88, BL2 202/202, TPS 219/219
// (verified against the games' skill tables). Unknown codes
// (modded skills) return null and the tile simply shows no
// picture — never a wrong one.

using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using Gibbed.Borderlands2.GameInfo;

namespace Gibbed.Borderlands2.SaveEdit
{
    internal static class SkillIcons
    {
        private sealed class IconRect
        {
            public string Game;
            public int X;
            public int Y;
            public int Width;
            public int Height;
        }

        private static bool _Loaded;
        private static readonly Dictionary<string, IconRect> _Rects =
            new Dictionary<string, IconRect>(StringComparer.Ordinal);
        private static readonly Dictionary<string, BitmapImage> _Sheets =
            new Dictionary<string, BitmapImage>(StringComparer.Ordinal);
        private static readonly Dictionary<string, BitmapSource> _Cache =
            new Dictionary<string, BitmapSource>(StringComparer.Ordinal);

        public static BitmapSource GetIcon(string skillCode)
        {
            if (string.IsNullOrEmpty(skillCode) == true)
            {
                return null;
            }

            EnsureLoaded();
            BitmapSource cached;
            if (_Cache.TryGetValue(skillCode, out cached) == true)
            {
                return cached;
            }

            BitmapSource result = null;
            IconRect rect;
            if (_Rects.TryGetValue(skillCode, out rect) == true)
            {
                var sheet = GetSheet(rect.Game);
                if (sheet != null)
                {
                    var cropped = new CroppedBitmap(
                        sheet,
                        new Int32Rect(rect.X, rect.Y, rect.Width, rect.Height));
                    cropped.Freeze();
                    result = cropped;
                }
            }

            _Cache[skillCode] = result;
            return result;
        }

        private static BitmapImage GetSheet(string game)
        {
            BitmapImage sheet;
            if (_Sheets.TryGetValue(game, out sheet) == true)
            {
                return sheet;
            }

            sheet = null;
            try
            {
                var assembly = Assembly.GetAssembly(typeof(InfoManager));
                using (var stream = assembly.GetManifestResourceStream(
                    "Gibbed.Borderlands2.GameInfo.Resources.SkillIcons." + game + ".png"))
                {
                    if (stream != null)
                    {
                        sheet = new BitmapImage();
                        sheet.BeginInit();
                        sheet.CacheOption = BitmapCacheOption.OnLoad;
                        sheet.StreamSource = stream;
                        sheet.EndInit();
                        sheet.Freeze();
                    }
                }
            }
            catch (Exception)
            {
                sheet = null;
            }

            _Sheets[game] = sheet;
            return sheet;
        }

        private static void EnsureLoaded()
        {
            if (_Loaded == true)
            {
                return;
            }

            _Loaded = true;
            try
            {
                var assembly = Assembly.GetAssembly(typeof(InfoManager));
                using (var stream = assembly.GetManifestResourceStream(
                    "Gibbed.Borderlands2.GameInfo.Resources.SkillIcons.skill-icons.json"))
                {
                    if (stream == null)
                    {
                        return;
                    }

                    string text;
                    using (var reader = new StreamReader(stream))
                    {
                        text = reader.ReadToEnd();
                    }

                    var root = TjJson.Parse(text) as JObject;
                    if (root == null)
                    {
                        return;
                    }

                    foreach (var gameEntry in root.Properties())
                    {
                        var game = gameEntry.Name;
                        var gameObject = gameEntry.Value as JObject;
                        if (gameObject == null)
                        {
                            continue;
                        }

                        foreach (var entry in gameObject.Properties())
                        {
                            var rectObject = entry.Value as JObject;
                            if (rectObject == null)
                            {
                                continue;
                            }

                            _Rects[entry.Name] = new IconRect
                            {
                                Game = game,
                                X = ReadInt(rectObject, "x"),
                                Y = ReadInt(rectObject, "y"),
                                Width = ReadInt(rectObject, "w"),
                                Height = ReadInt(rectObject, "h"),
                            };
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Icons are decoration; a load failure leaves
                // tiles text-only instead of breaking the editor.
            }
        }

        private static int ReadInt(JObject obj, string key)
        {
            JToken value;
            if (obj.TryGetValue(key, out value) == true && (value.Type == JTokenType.Integer || value.Type == JTokenType.Float))
            {
                return (int)value.Value<double>();
            }

            return 0;
        }
    }
}
