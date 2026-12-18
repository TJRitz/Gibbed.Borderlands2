/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * WillowTwo save-file shell: save/profile orchestration and item
 * packing over TJ's container, models and serializer.
 */

using System;
using Gibbed.Borderlands2.GameInfo;
using TjBitReader = TJ.Borderlands.SaveFormats.TjBitReader;
using TjBitWriter = TJ.Borderlands.SaveFormats.TjBitWriter;

namespace TJ.Borderlands.SaveFormats.WillowTwo.Items
{
    internal interface IPackedSlot : ICloneable
    {
        void Read(TjBitReader reader, Platform platform);
        void Write(TjBitWriter writer, Platform platform);
    }
}
