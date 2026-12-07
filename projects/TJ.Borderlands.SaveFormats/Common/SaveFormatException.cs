/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Written clean-room from the format spec (engine/spec) and sample
 * save bytes. Format facts (field numbers, constants, layouts) are
 * facts about Gearbox's formats; the code here is TJ's.
 */

using System;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>
    /// The bytes are not a save of the expected kind at all (wrong
    /// magic, unsupported container, truncated header). The message
    /// is written for a person, not a log file.
    /// </summary>
    public class SaveFormatException : Exception
    {
        public SaveFormatException(string message)
            : base(message)
        {
        }

        public SaveFormatException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    /// <summary>
    /// The bytes look like the right kind of save but fail an
    /// integrity check (hash, checksum, decompression, exact
    /// consumption). The save is treated as corrupt and never
    /// half-parsed.
    /// </summary>
    public class SaveCorruptionException : Exception
    {
        public SaveCorruptionException(string message)
            : base(message)
        {
        }

        public SaveCorruptionException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
