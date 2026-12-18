/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * WillowTwo save-file shell: save/profile orchestration and item
 * packing over TJ's container, models and serializer.
 */

namespace TJ.Borderlands.SaveFormats.WillowTwo
{
    internal enum CompressionScheme
    {
        None = 0,
        LZO = 1,
        Zlib = 2,
    }
}
