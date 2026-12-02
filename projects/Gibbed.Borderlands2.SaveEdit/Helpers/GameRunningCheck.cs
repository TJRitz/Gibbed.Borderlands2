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
using System.Diagnostics;

namespace Gibbed.Borderlands2.SaveEdit
{
    // Added 2026-11-30 (TJRitz fork): the running-game trap (Terry,
    // Nov 30). With the old Gibbed editor, editing a gun and saving
    // looked fine, but the game loaded the OLD data from the same slot
    // — Terry had to copy the edited save into a NEW slot for the game
    // to pick it up. The cause is the game itself, not the file: while
    // Borderlands 2 is running it holds the character in memory and
    // writes it back over the save file on its next autosave / quit, so
    // any edit written to that slot while the game runs gets wiped out.
    // A slot the game is not playing is never rewritten, which is why
    // the new-slot copy worked. (Steam Cloud can do the same thing a
    // second time over: if it asks which copy to keep at launch, pick
    // the local one.) So every save path in the editor checks first and
    // warns before overwriting a file the game may be playing.
    internal static class GameRunningCheck
    {
        public static bool IsGameRunning(string processName)
        {
            try
            {
                return Process.GetProcessesByName(processName).Length > 0;
            }
            catch
            {
                return false;
            }
        }

        // The running-game check for one game's exe (process name
        // without ".exe": "Borderlands2", "BorderlandsPreSequel").
        // Both games hold the character/profile in memory and write
        // it back on save/quit, so the trap — and this warning —
        // applies to whichever game is being saved.
        public static bool IsGameExeRunning(string processName)
        {
            try
            {
                return Process.GetProcessesByName(processName).Length > 0;
            }
            catch
            {
                // If the process list cannot be read, do not block
                // saving — the check is a safety net, not a gate.
                return false;
            }
        }

        public static string SaveWarning(string gameName, string savePath)
        {
            return gameName + " is still running.\n\n" +
                   "The game keeps your character in its memory and writes it back over this file " +
                   "when it saves or quits, so the changes you just made will be wiped out.\n\n" +
                   "Quit the game first, then save.\n\n" +
                   "Save anyway?\n\n" +
                   savePath;
        }

        public static string ProfileWarning(string gameName, string profilePath)
        {
            return gameName + " is still running.\n\n" +
                   "The game keeps your profile in its memory and writes it back over this file " +
                   "when it quits, so the changes you just made will be wiped out.\n\n" +
                   "Quit the game first, then save.\n\n" +
                   "Save anyway?\n\n" +
                   profilePath;
        }
    }
}
