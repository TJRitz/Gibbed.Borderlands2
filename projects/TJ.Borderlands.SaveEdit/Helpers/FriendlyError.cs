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

// Plain-words failure messages for the open/save/profile paths.
// A raw stack trace in a message box tells the person nothing
// they can act on; the box now says what I was doing, the real
// reason it failed, and where the full details went. Callers
// log the exception to the Error Log first (LoggedMessage
// below does both), so nothing is hidden — the details just
// live in the log instead of the popup.

using System;
using System.Reflection;

namespace TJ.Borderlands.SaveEdit
{
    internal static class FriendlyError
    {
        // "I could not open that save.\n\n<real reason>\n\nI put
        // the full details in the Error Log section..."
        // what is the plain action phrase: "open that save",
        // "save your profile", and so on.
        internal static string Message(string what, Exception ex)
        {
            return "I could not " + what + ".\n\n" +
                   Reason(ex) + "\n\n" +
                   "I put the full details in the Error Log section " +
                   "so we can see exactly what happened.";
        }

        // Logs the full exception, then returns the plain-words
        // message for the box. The log callback keeps this
        // helper free of the WPF-side ErrorLog so the test
        // harness can prove the logging happens.
        internal static string LoggedMessage(
            string what, Exception ex, Action<string, Exception> log)
        {
            if (log != null)
            {
                log("Could not " + what + ".", ex);
            }
            return Message(what, ex);
        }

        // The real reason, in one plain sentence: the innermost
        // exception's message, unwrapped from the reflection /
        // aggregate shells that say nothing on their own. An
        // exception with no message names its type instead of
        // showing a blank.
        internal static string Reason(Exception ex)
        {
            if (ex == null)
            {
                return "Something went wrong and I do not have a reason for it.";
            }

            var root = ex;
            while (root.InnerException != null &&
                   (root is TargetInvocationException ||
                    root is AggregateException))
            {
                root = root.InnerException;
            }

            var message = (root.Message ?? string.Empty).Trim();
            if (message.Length == 0)
            {
                return "The editor hit a " + root.GetType().Name +
                       " with no message attached.";
            }
            if (message.EndsWith(".", StringComparison.Ordinal) == false &&
                message.EndsWith("!", StringComparison.Ordinal) == false &&
                message.EndsWith("?", StringComparison.Ordinal) == false)
            {
                message += ".";
            }
            return message;
        }
    }
}
