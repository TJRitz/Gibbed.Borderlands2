/* Copyright (c) 2026 TJ Ritz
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

// The unsaved-profile-changes prompt, shared by every profile
// the editor can hold open (Borderlands 2 / Pre-Sequel
// profile.bin, Borderlands 3 / Wonderlands profile.sav, and
// the Borderlands 1 profile). Character saves have their own
// guard in the shell; profiles used to have none, so closing
// the window, switching games or opening another profile
// threw profile edits away without a word. One prompt, one
// wording, whichever profile is dirty: Yes saves through the
// profile's own verified write path, No discards back to the
// opened state, Cancel stops whatever the caller was doing.

using System;
using System.Windows;

namespace TJ.Borderlands.SaveEdit
{
    internal static class ProfileDirtyPrompt
    {
        // True when the caller may proceed (profile clean,
        // changes saved, or changes discarded). False means
        // the user cancelled or the save failed — the caller
        // must stop what it was doing.
        internal static bool Confirm(
            string profileFileName,
            string action,
            Func<bool> isDirty,
            Func<bool> saveSync,
            Action discard)
        {
            bool dirty;
            try
            {
                dirty = isDirty();
            }
            catch
            {
                // State that no longer serializes is a change
                // worth asking about; the Yes path surfaces
                // the actual error.
                dirty = true;
            }
            if (dirty == false)
            {
                return true;
            }

            var name = string.IsNullOrEmpty(profileFileName) == true
                ? "your profile"
                : profileFileName;
            var result = ThemedMessageBox.Show(
                "You have unsaved changes to " + name + ".\n\n" +
                "Save them before " + action + "?",
                "Unsaved Profile Changes",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);
            if (result == MessageBoxResult.Cancel)
            {
                return false;
            }
            if (result == MessageBoxResult.No)
            {
                discard();
                return true;
            }

            try
            {
                return saveSync();
            }
            catch (Exception ex)
            {
                ThemedMessageBox.Show(
                    FriendlyError.LoggedMessage(
                        "save " + name, ex,
                        (message, error) => ErrorLog.Log(message, error)),
                    "Could Not Save Profile",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return false;
            }
        }
    }
}
