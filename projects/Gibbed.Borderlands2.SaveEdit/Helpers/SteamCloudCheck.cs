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

using System;
using System.IO;
using Microsoft.Win32;

namespace Gibbed.Borderlands2.SaveEdit
{
    // Added 2026-11-30 (TJRitz fork): the closed-game trap (Terry,
    // Nov 30). With the game completely CLOSED, edits saved by the old
    // Gibbed editor still got wiped — the game loaded the OLD data from
    // the same slot, and only a copy into a NEW slot picked the edit up.
    // The cause is Steam Cloud, not the file. Steam syncs Borderlands 2
    // saves when the game launches and exits, and it decides local vs
    // cloud from the timestamps in its own metadata
    // (userdata\<id>\49520\remotecache.vdf: "localtime" vs "remotetime")
    // — it does not re-check whether the local file was actually
    // changed. If the cloud copy and the edited local file disagree,
    // Steam throws a sync-conflict prompt at launch, and picking the
    // cloud side overwrites the file just edited. The new-slot copy
    // worked because that file has no cloud copy and no cache entry, so
    // Steam treats it as a brand-new local file and uploads it instead
    // of downloading over it. (The official Borderlands support article
    // "Save files reverting to previous point on PC" describes exactly
    // this: pick the local save when Steam asks, or disable Cloud for
    // Borderlands 2 while editing.)
    //
    // What the editor can do about it: it cannot make Steam respect the
    // edit by writing the file differently — the write already updates
    // the file's timestamp and contents, and the only way to force
    // Steam to notice would be hand-editing its remotecache.vdf, which
    // is Steam's own sync state and unsafe to touch. So the editor
    // detects that Steam Cloud has handled Borderlands 2 saves on this
    // machine and warns once per session, right after the first save,
    // with the remedy: pick LOCAL if Steam asks at launch, or turn
    // Cloud off for Borderlands 2 while editing.
    internal static class SteamCloudCheck
    {
        // Borderlands 2's Steam AppID.
        private const int Borderlands2AppId = 49520;

        private const string CloudEnabledKey = "\"cloudenabled\"";

        public static bool IsSteamCloudEnabledForBorderlands2()
        {
            try
            {
                var steamPath = FindSteamPath();
                if (string.IsNullOrEmpty(steamPath) == true)
                {
                    return false;
                }

                var userdataPath = Path.Combine(steamPath, "userdata");
                if (Directory.Exists(userdataPath) == false)
                {
                    return false;
                }

                foreach (var userPath in Directory.GetDirectories(userdataPath))
                {
                    // remotecache.vdf is Steam's per-game record of what
                    // it has synced for this app. If it exists, Steam
                    // Cloud has handled Borderlands 2 saves for this
                    // Steam account on this machine.
                    var remoteCachePath = Path.Combine(
                        userPath,
                        Borderlands2AppId.ToString(),
                        "remotecache.vdf");
                    if (File.Exists(remoteCachePath) == false)
                    {
                        continue;
                    }

                    // The user may have turned Cloud off for Borderlands
                    // 2 since the last sync, which leaves a stale
                    // remotecache.vdf behind. Only treat it as disabled
                    // when the toggle is positively found set to off;
                    // anything ambiguous warns (the safe direction).
                    if (IsCloudDisabledForApp(userPath) == true)
                    {
                        continue;
                    }

                    return true;
                }

                return false;
            }
            catch
            {
                // If Steam's folders cannot be read, do not nag — the
                // check is a safety net, not a gate.
                return false;
            }
        }

        public static string CloudWarning()
        {
            return "Steam Cloud has synced Borderlands 2 saves on this machine, and it can undo the save you just made.\n\n" +
                   "Steam keeps its own copy of your saves. When you launch the game, if Steam thinks its copy is the one to keep, it downloads that copy over the file you just saved — your changes are gone.\n\n" +
                   "If Steam asks which copy to keep when you launch the game, pick LOCAL. That is the one you just edited.\n\n" +
                   "Or turn Steam Cloud off for Borderlands 2 while you edit: in Steam, right-click Borderlands 2, Properties, General, turn off \"Keep game saves in the Steam Cloud\". You can turn it back on after.";
        }

        // Internal since 2026-12-02: the Save Library's discovery
        // reuses this to find Steam's userdata save folders.
        internal static string FindSteamPath()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    var path = key?.GetValue("SteamPath") as string;
                    if (string.IsNullOrEmpty(path) == false)
                    {
                        // Steam writes this value with forward slashes.
                        return path.Replace('/', Path.DirectorySeparatorChar);
                    }
                }
            }
            catch
            {
                // Fall through to the next source.
            }

            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                {
                    var path = key?.GetValue("InstallPath") as string;
                    if (string.IsNullOrEmpty(path) == false)
                    {
                        return path;
                    }
                }
            }
            catch
            {
                // Fall through to the next source.
            }

            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Valve\Steam"))
                {
                    var path = key?.GetValue("InstallPath") as string;
                    if (string.IsNullOrEmpty(path) == false)
                    {
                        return path;
                    }
                }
            }
            catch
            {
                // Fall through to the defaults.
            }

            var defaultPath = @"C:\Program Files (x86)\Steam";
            if (Directory.Exists(defaultPath) == true)
            {
                return defaultPath;
            }

            defaultPath = @"C:\Program Files\Steam";
            if (Directory.Exists(defaultPath) == true)
            {
                return defaultPath;
            }

            return null;
        }

        // Reads the per-game Cloud toggle from sharedconfig.vdf
        // (userdata\<id>\7\remote\sharedconfig.vdf:
        // UserRoamingConfigStore > Software > Valve > Steam > Apps >
        // "49520" > "cloudenabled" "0"|"1"). Returns true only when the
        // toggle is positively found set to "0" (off). Anything else —
        // no file, no entry, no toggle, unreadable — returns false, so
        // the caller warns instead of staying silent.
        private static bool IsCloudDisabledForApp(string userPath)
        {
            try
            {
                var sharedConfigPath = Path.Combine(
                    userPath, "7", "remote", "sharedconfig.vdf");
                if (File.Exists(sharedConfigPath) == false)
                {
                    return false;
                }

                var text = File.ReadAllText(sharedConfigPath);
                var appIndex = text.IndexOf(
                    "\"" + Borderlands2AppId.ToString() + "\"",
                    StringComparison.Ordinal);
                if (appIndex < 0)
                {
                    return false;
                }

                // The app's own block opens with the first '{' after its
                // id. Walk it tracking brace depth and look for the
                // toggle among the app's own keys (depth 1); stop at the
                // block's closing brace so a neighbour app's setting can
                // never be mistaken for this one.
                var blockStart = text.IndexOf('{', appIndex);
                if (blockStart < 0)
                {
                    return false;
                }

                var depth = 0;
                for (var i = blockStart; i < text.Length; i++)
                {
                    var c = text[i];
                    if (c == '{')
                    {
                        depth++;
                    }
                    else if (c == '}')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            break;
                        }
                    }
                    else if (depth == 1 && c == '"' &&
                             i + CloudEnabledKey.Length <= text.Length &&
                             string.CompareOrdinal(
                                 text, i,
                                 CloudEnabledKey, 0,
                                 CloudEnabledKey.Length) == 0 &&
                             (i + CloudEnabledKey.Length >= text.Length ||
                              char.IsWhiteSpace(text[i + CloudEnabledKey.Length]) == true))
                    {
                        // The value is the next quoted string after the
                        // key: "0" = off, "1" = on.
                        var valueQuote = text.IndexOf('"', i + CloudEnabledKey.Length);
                        if (valueQuote < 0)
                        {
                            return false;
                        }

                        var valueEnd = text.IndexOf('"', valueQuote + 1);
                        if (valueEnd < 0)
                        {
                            return false;
                        }

                        var value = text.Substring(valueQuote + 1, valueEnd - valueQuote - 1);
                        return value == "0";
                    }
                }

                return false;
            }
            catch
            {
                return false;
            }
        }
    }
}
