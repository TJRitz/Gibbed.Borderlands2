// Phase 1 (unified editor, TJRitz fork): item-code prefixes per
// game. BL2(...) codes are Borderlands 2, BLOZ(...) codes are The
// Pre-Sequel. Encoding always writes the active game's prefix;
// decoding accepts only the active game's prefix and can name the
// other game when a foreign code is pasted, instead of a bare
// "no codes found".

using System.Text.RegularExpressions;

namespace Gibbed.Borderlands2.SaveEdit.Games
{
    internal static class GameCodes
    {
        private static readonly Regex _Bl2Signature =
            new Regex(@"BL2\((?<data>(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?)\)",
                      RegexOptions.CultureInvariant);

        private static readonly Regex _BlozSignature =
            new Regex(@"BLOZ\((?<data>(?:[A-Za-z0-9+/]{4})*(?:[A-Za-z0-9+/]{2}==|[A-Za-z0-9+/]{3}=)?)\)",
                      RegexOptions.CultureInvariant);

        public static Regex SignatureForCurrent()
        {
            return GameModules.Current.Kind == TJ.Borderlands.GameInfo.GameKind.PreSequel
                       ? _BlozSignature
                       : _Bl2Signature;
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

                var signature = module.Kind == TJ.Borderlands.GameInfo.GameKind.PreSequel
                                    ? _BlozSignature
                                    : _Bl2Signature;
                if (signature.IsMatch(text) == true)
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
