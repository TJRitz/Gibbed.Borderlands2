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

// Added 2026-11-30 (TJRitz fork): the Error Log tab. It shows the
// contents of logs/error-log.txt next to the exe, so the user can see
// what went wrong without hunting for the file. Read-only on purpose —
// the log is a record, not something to edit in the app.

using System;
using System.ComponentModel.Composition;
using System.IO;
using Caliburn.Micro;

namespace Gibbed.Borderlands2.SaveEdit
{
    [Export(typeof(ErrorLogViewModel))]
    internal class ErrorLogViewModel : PropertyChangedBase
    {
        private string _LogText = string.Empty;

        [ImportingConstructor]
        public ErrorLogViewModel()
        {
            this.RefreshLog();
        }

        public string LogText
        {
            get { return this._LogText; }
            set
            {
                if (this._LogText != value)
                {
                    this._LogText = value;
                    this.NotifyOfPropertyChange(nameof(LogText));
                }
            }
        }

        public string LogLocation
        {
            get { return ErrorLog.LogPath; }
        }

        public void ClearLog()
        {
            ErrorLog.Clear();
            this.RefreshLog();
        }

        public void RefreshLog()
        {
            try
            {
                if (File.Exists(ErrorLog.LogPath) == false)
                {
                    this.LogText = "No errors logged yet. If something goes wrong, it will show up here.";
                    return;
                }

                this.LogText = File.ReadAllText(ErrorLog.LogPath);
            }
            catch (Exception ex)
            {
                this.LogText = "Could not read the error log: " + ex.Message;
            }
        }
    }
}
