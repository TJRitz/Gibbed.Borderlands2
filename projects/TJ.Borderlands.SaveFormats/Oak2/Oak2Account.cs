/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 *
 * Borderlands 4 (Oak2) account identity: a save's AES key
 * is derived from the owning account id, and the game
 * stores saves under SaveGames\<account id>\Profiles\
 * (profile.sav there, numbered characters in client\
 * under it). So the folder a save sits in names its own
 * key — a SteamID64 folder for Steam, a 32-character hex
 * folder for Epic — and the editor derives the id from
 * the path instead of asking. The id is used locally to
 * decrypt and re-encrypt, and nowhere else: it is never
 * logged, never shown in a status line and never sent
 * anywhere. A save copied out of that tree carries no
 * folder id; the editor then asks the player for the id
 * once, in a dialog, and still keeps it to itself.
 */

using System;

namespace TJ.Borderlands.SaveFormats
{
    public enum Oak2AccountKind
    {
        None,
        Steam,
        Epic,
    }

    /// <summary>
    /// The account a Borderlands 4 save belongs to, as a
    /// key source only. Deliberately has no ToString that
    /// could leak the id into a log or a message box.
    /// </summary>
    public sealed class Oak2Account
    {
        private readonly ulong _SteamId;
        private readonly string _EpicId;

        private Oak2Account(Oak2AccountKind kind, ulong steamId, string epicId)
        {
            this.Kind = kind;
            this._SteamId = steamId;
            this._EpicId = epicId;
        }

        public Oak2AccountKind Kind { get; private set; }

        public string StoreName
        {
            get { return this.Kind == Oak2AccountKind.Epic ? "Epic" : "Steam"; }
        }

        public static Oak2Account ForSteam(ulong steamId64)
        {
            return new Oak2Account(Oak2AccountKind.Steam, steamId64, null);
        }

        public static Oak2Account ForEpic(string epicIdHex32)
        {
            // Derive once here so a malformed id fails at
            // entry, with the plain reason, not mid-open.
            Oak2SaveFile.DeriveEpicKey(epicIdHex32);
            return new Oak2Account(Oak2AccountKind.Epic, 0, epicIdHex32);
        }

        /// <summary>Parses an id the player typed: SteamID64 or Epic hex32.</summary>
        public static bool TryParse(string text, out Oak2Account account)
        {
            account = null;
            if (string.IsNullOrEmpty(text) == true)
            {
                return false;
            }
            var trimmed = text.Trim();
            ulong steamId;
            if (IsSteamIdText(trimmed) == true &&
                ulong.TryParse(trimmed, out steamId) == true)
            {
                account = ForSteam(steamId);
                return true;
            }
            try
            {
                account = ForEpic(trimmed);
                return true;
            }
            catch (ArgumentException)
            {
                account = null;
                return false;
            }
        }

        /// <summary>
        /// Derives the account from a save's path: the folder
        /// after SaveGames, or any ancestor folder that is
        /// itself a SteamID64 / Epic hex32. False when the
        /// path carries no account folder (a copied save).
        /// </summary>
        public static bool TryFromPath(string path, out Oak2Account account)
        {
            account = null;
            if (string.IsNullOrEmpty(path) == true)
            {
                return false;
            }
            var segments = path.Split(
                new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i + 1 < segments.Length; i++)
            {
                if (string.Equals(segments[i], "SaveGames",
                        StringComparison.OrdinalIgnoreCase) == true &&
                    TryParseFolder(segments[i + 1], out account) == true)
                {
                    return true;
                }
            }

            // Copied trees sometimes keep the account folder
            // without the SaveGames level above it.
            for (int i = segments.Length - 2; i >= 0; i--)
            {
                if (TryParseFolder(segments[i], out account) == true)
                {
                    return true;
                }
            }
            account = null;
            return false;
        }

        private static bool TryParseFolder(string segment, out Oak2Account account)
        {
            account = null;
            if (string.IsNullOrEmpty(segment) == true)
            {
                return false;
            }
            ulong steamId;
            if (IsSteamIdText(segment) == true &&
                ulong.TryParse(segment, out steamId) == true)
            {
                account = ForSteam(steamId);
                return true;
            }
            if (segment.Length == 32 && IsHex(segment) == true)
            {
                account = ForEpic(segment);
                return true;
            }
            return false;
        }

        private static bool IsSteamIdText(string text)
        {
            // SteamID64s are 17 digits starting 7656. The
            // shape check keeps ordinary numbered folders
            // from being mistaken for an account.
            if (text.Length != 17 ||
                text.StartsWith("7656", StringComparison.Ordinal) == false)
            {
                return false;
            }
            foreach (var c in text)
            {
                if (c < '0' || c > '9')
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsHex(string text)
        {
            foreach (var c in text)
            {
                bool hex = (c >= '0' && c <= '9') ||
                           (c >= 'a' && c <= 'f') ||
                           (c >= 'A' && c <= 'F');
                if (hex == false)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Opens save bytes under this account's key.</summary>
        public Oak2SaveFile Open(byte[] fileBytes)
        {
            return this.Kind == Oak2AccountKind.Epic
                ? Oak2SaveFile.DeserializeEpic(fileBytes, this._EpicId)
                : Oak2SaveFile.Deserialize(fileBytes, this._SteamId);
        }

        /// <summary>
        /// Re-opens written bytes to prove they parse back as
        /// the same kind of file under the same account,
        /// before the original is replaced.
        /// </summary>
        public bool VerifyWritten(byte[] fileBytes, Oak2SaveKind expectedKind)
        {
            try
            {
                var check = this.Open(fileBytes);
                return check.Kind == expectedKind;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// The path with the account folder masked, for any
        /// status line or log that names where a save lives.
        /// The id itself never appears.
        /// </summary>
        public static string MaskPath(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                return path;
            }
            var segments = path.Split('\\');
            for (int i = 0; i < segments.Length; i++)
            {
                Oak2Account ignored;
                if (TryParseFolder(segments[i], out ignored) == true)
                {
                    segments[i] = "<account>";
                }
            }
            return string.Join("\\", segments);
        }

        public override string ToString()
        {
            return "Borderlands 4 " + this.StoreName + " account";
        }
    }
}
