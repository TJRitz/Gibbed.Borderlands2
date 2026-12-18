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

using System.Collections.Generic;
using System.IO;
using System.Windows;
using TJ.Borderlands.SaveFormats;
using TJ.Borderlands.SaveFormats.WillowTwo;
using Gibbed.Borderlands2.GameInfo;
using DeserializeSettings = TJ.Borderlands.SaveFormats.WillowTwo.SaveFile.DeserializeSettings;

namespace Gibbed.Borderlands2.SaveEdit
{
    // Added 2026-12-02 (TJRitz fork, console P0 pack): the one
    // way saves get opened. The platform used to come only from
    // the Open dialog filter, and picking wrong produced a
    // cryptic "invalid SHA1 hash" — the most common console-user
    // error there is. Now the file identifies itself:
    //
    //   * A specific filter choice (the manual override) wins
    //     whenever the file genuinely matches it.
    //   * Otherwise the detected platform opens the save, and if
    //     it differs from what the user picked, a plain message
    //     says what happened.
    //   * PS Vita and NVIDIA SHIELD share one format; when a
    //     Borderlands 2 save matches both, the user is asked
    //     which console it came from (a Pre-Sequel save can only
    //     be SHIELD — TPS never shipped on Vita).
    //   * A file no platform matches fails with a plain-language
    //     explanation (container still locked, damaged, wrong
    //     game) instead of a hash error. Nothing ever opens
    //     under a platform that failed its strict parse.
    internal static class SaveOpenHelper
    {
        public static SaveFile OpenSaveFile(string path, Platform preferred)
        {
            var data = File.ReadAllBytes(path);

            if (SaveFile.IsConContainer(data) == true)
            {
                throw new SaveFormatException(SaveFile.ConContainerMessage);
            }

            var candidates = SaveFile.DetectPlatforms(
                data, DeserializeSettings.None);

            if (candidates.Count == 0)
            {
                throw new SaveCorruptionException(
                    SaveFile.DescribeUndetectedSave(data));
            }

            Platform chosen;
            if (preferred != Platform.Invalid &&
                candidates.Contains(preferred) == true)
            {
                chosen = preferred;
            }
            else if (candidates.Count == 1)
            {
                chosen = candidates[0];
                if (preferred != Platform.Invalid)
                {
                    ThemedMessageBox.Show(
                        "This file is a " + PlatformNames.DisplayName(chosen) +
                        " save, so it was opened as " +
                        PlatformNames.DisplayName(chosen) + " (you had " +
                        PlatformNames.DisplayName(preferred) + " picked). " +
                        "To convert it, change the Platform dropdown " +
                        "on the General tab and save.",
                        "Opened as " + PlatformNames.DisplayName(chosen),
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            else if (IsVitaShieldPair(candidates) == true)
            {
                chosen = ResolveVitaShield(data);
            }
            else
            {
                // Should not happen with today's formats; fail
                // plainly rather than guess.
                var names = new List<string>();
                foreach (var candidate in candidates)
                {
                    names.Add(PlatformNames.DisplayName(candidate));
                }

                throw new SaveFormatException(
                    "This save matches more than one platform (" +
                    string.Join(", ", names.ToArray()) +
                    "). Open it again and pick its platform in the " +
                    "file dialog.");
            }

            using (var input = new MemoryStream(data, false))
            {
                return SaveFile.Deserialize(
                    input, chosen, DeserializeSettings.None);
            }
        }

        private static bool IsVitaShieldPair(List<Platform> candidates)
        {
            return candidates.Count == 2 &&
                   candidates.Contains(Platform.PSVita) == true &&
                   candidates.Contains(Platform.Shield) == true;
        }

        private static Platform ResolveVitaShield(byte[] data)
        {
            // Both parse identically; the game decides when it
            // can. The Pre-Sequel never shipped on PS Vita.
            SaveFile probe;
            using (var input = new MemoryStream(data, false))
            {
                probe = SaveFile.Deserialize(
                    input, Platform.PSVita, DeserializeSettings.None);
            }

            if (probe.Game == GameKind.PreSequel)
            {
                return Platform.Shield;
            }

            var result = ThemedMessageBox.Show(
                "PlayStation Vita and NVIDIA SHIELD saves use the " +
                "exact same format, so this file could be from " +
                "either one.\n\nIs it a PlayStation Vita save?\n\n" +
                "Yes = PlayStation Vita\nNo = NVIDIA SHIELD",
                "Which console is this save from?",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            return result == MessageBoxResult.Yes
                       ? Platform.PSVita
                       : Platform.Shield;
        }
    }
}
