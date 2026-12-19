// Phase 1 (unified editor, TJRitz fork): item-code prefixes per
// game. BL1(...) codes are Borderlands 1, BL2(...) codes are
// Borderlands 2, BLOZ(...) codes are The Pre-Sequel and BL3(...)
// codes are Borderlands 3, WL(...) codes are Wonderlands
// and BL4(...) codes are Borderlands 4 (the community
// interchange formats).
// Encoding always writes the active game's prefix; decoding
// accepts only the active game's prefix and can name the other
// game when a foreign code is pasted, instead of a bare
// "no codes found".

using System.Text.RegularExpressions;

namespace TJ.Borderlands.SaveEdit.Games
{
    internal static class GameCodes
    {
        private static Regex Signature(string prefix)
        {
            return new Regex(
                Regex.Escape(prefix) +
                @"(?<data>(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?)\)",
                RegexOptions.CultureInvariant);
        }

        private static readonly System.Collections.Generic.Dictionary<
            TJ.Borderlands.GameInfo.GameKind, Regex> _Signatures =
            new System.Collections.Generic.Dictionary<
                TJ.Borderlands.GameInfo.GameKind, Regex>
            {
                { TJ.Borderlands.GameInfo.GameKind.Borderlands1, Signature("BL1(") },
                { TJ.Borderlands.GameInfo.GameKind.Borderlands2, Signature("BL2(") },
                { TJ.Borderlands.GameInfo.GameKind.PreSequel, Signature("BLOZ(") },
                { TJ.Borderlands.GameInfo.GameKind.Borderlands3, Signature("BL3(") },
                { TJ.Borderlands.GameInfo.GameKind.Wonderlands, Signature("WL(") },
                { TJ.Borderlands.GameInfo.GameKind.Borderlands4, Signature("BL4(") },
            };

        public static Regex SignatureForCurrent()
        {
            Regex signature;
            return _Signatures.TryGetValue(GameModules.Current.Kind, out signature) == true
                       ? signature
                       : _Signatures[TJ.Borderlands.GameInfo.GameKind.Borderlands2];
        }

        // Returns the display name of the other game when the text
        // contains that game's codes but none of the active game's,
        // else null.
        public static string ForeignGameNameIn(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return null;
            }

            var current = GameModules.Current;
            foreach (var module in GameModules.All)
            {
                if (module.Kind == current.Kind)
                {
                    continue;
                }

                Regex signature;
                if (_Signatures.TryGetValue(module.Kind, out signature) == true &&
                    signature.IsMatch(text) == true)
                {
                    return module.DisplayName;
                }
            }

            return null;
        }

        public static string PrefixForCurrent()
        {
            return GameModules.Current.CodePrefix;
        }
    }
}
