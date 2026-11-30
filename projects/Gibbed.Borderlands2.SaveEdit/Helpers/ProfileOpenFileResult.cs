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

// Added 2026-11-29 (TJRitz fork): a MyOpenFileResult that pre-fills the
// dialog's file name (for example, "profile.bin" so the user picks that
// exact file). CreateDialog is protected virtual in the Gearbox base
// class, so this overrides it without touching the Gearbox submodule —
// the submodule points at upstream Gibbed and cannot take new files.

using Microsoft.Win32;

namespace Gibbed.Borderlands2.SaveEdit
{
    public class ProfileOpenFileResult : Gibbed.Gearbox.WPF.MyOpenFileResult
    {
        private readonly string _DefaultFileName;

        public ProfileOpenFileResult(string title, string defaultFileName)
            : base(title)
        {
            this._DefaultFileName = defaultFileName;
        }

        protected override OpenFileDialog CreateDialog()
        {
            var dialog = base.CreateDialog();
            dialog.FileName = this._DefaultFileName;
            return dialog;
        }
    }
}
