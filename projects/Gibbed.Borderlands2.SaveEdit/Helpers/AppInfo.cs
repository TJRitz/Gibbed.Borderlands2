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

// Added 2026-11-29 (TJRitz fork): the version of this build. Bump this
// when a new release is cut. The auto updater compares it against release
// tags like v1.0 on GitHub — a tag is newer only if its version number is
// higher than this one.
//
// 2026-12-06 (1.4.1 re-issue): this build first shipped with this still reading
// "1.4.0", so the updater saw v1.4.1 as newer forever and downloaded it
// in a loop. EffectiveVersion below makes that impossible: the running
// version is the higher of this constant and the version in the running
// exe's own file name (the updater renames the exe to
// "TJ Ritzs Borderlands Save Editor v<version>.exe" when it installs an
// update), so even a forgotten bump can never loop again. AppInfo stays
// the fallback whenever the file name carries no version (installed
// copies, dev builds, renamed-by-hand exes).

using System;
using System.IO;
using System.Reflection;

namespace Gibbed.Borderlands2.SaveEdit
{
    public static class AppInfo
    {
        public const string CurrentVersion = "1.4.1";

        private static string _EffectiveVersion;

        // The version this running copy actually is: max(CurrentVersion,
        // version parsed from the exe file name). Everything that
        // compares or displays the current version uses this, never the
        // raw constant.
        public static string EffectiveVersion
        {
            get
            {
                if (_EffectiveVersion == null)
                {
                    _EffectiveVersion = ComputeEffectiveVersion();
                }

                return _EffectiveVersion;
            }
        }

        private static string ComputeEffectiveVersion()
        {
            try
            {
                string fileVersion = ParseVersionFromExeFileName();
                if (fileVersion == null)
                {
                    return CurrentVersion;
                }

                int[] fileParts = ParseVersionParts(fileVersion);
                int[] currentParts = ParseVersionParts(CurrentVersion);
                if (fileParts == null || currentParts == null)
                {
                    return CurrentVersion;
                }

                return CompareVersionParts(fileParts, currentParts) > 0
                    ? fileVersion
                    : CurrentVersion;
            }
            catch
            {
                return CurrentVersion;
            }
        }

        // The version in the running exe's file name when it matches the
        // canonical pattern AutoUpdater renames to
        // ("TJ Ritzs Borderlands Save Editor v1.4.2.exe", hyphenated
        // spelling accepted too), or null when it does not.
        private static string ParseVersionFromExeFileName()
        {
            var entryAssembly = Assembly.GetEntryAssembly();
            string exePath = entryAssembly != null
                ? entryAssembly.Location
                : Assembly.GetExecutingAssembly().Location;
            if (string.IsNullOrEmpty(exePath) == true)
            {
                return null;
            }

            string fileName = Path.GetFileNameWithoutExtension(exePath);
            if (string.IsNullOrEmpty(fileName) == true)
            {
                return null;
            }

            string[] prefixes =
            {
                "TJ Ritzs Borderlands Save Editor v",
                "TJ-Ritzs-Borderlands-Save-Editor-v",
            };
            foreach (string prefix in prefixes)
            {
                if (fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true)
                {
                    string version = fileName.Substring(prefix.Length);
                    return IsVersionText(version) == true ? version : null;
                }
            }

            return null;
        }

        private static bool IsVersionText(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return false;
            }

            bool hasDigit = false;
            foreach (char ch in text)
            {
                if (char.IsDigit(ch) == true)
                {
                    hasDigit = true;
                }
                else if (ch != '.')
                {
                    return false;
                }
            }

            return hasDigit == true &&
                   text.StartsWith(".") == false &&
                   text.EndsWith(".") == false &&
                   text.Contains("..") == false;
        }

        // "1.2.3" -> { 1, 2, 3 }. Returns null when the text is not a
        // plain dotted version number.
        private static int[] ParseVersionParts(string version)
        {
            if (string.IsNullOrEmpty(version) == true)
            {
                return null;
            }

            if (version.StartsWith("v") == true)
            {
                version = version.Substring(1);
            }

            string[] pieces = version.Split('.');
            var parts = new int[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                int part;
                if (int.TryParse(pieces[i], out part) == false)
                {
                    return null;
                }
                parts[i] = part;
            }

            return parts;
        }

        // Negative when a < b, zero when equal, positive when a > b.
        // Missing trailing parts count as zero ("1.4" == "1.4.0").
        private static int CompareVersionParts(int[] a, int[] b)
        {
            int count = Math.Max(a.Length, b.Length);
            for (int i = 0; i < count; i++)
            {
                int aPart = i < a.Length ? a[i] : 0;
                int bPart = i < b.Length ? b[i] : 0;
                if (aPart != bPart)
                {
                    return aPart > bPart ? 1 : -1;
                }
            }

            return 0;
        }
    }
}
