/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * WillowTwo save-file shell: save/profile orchestration and item
 * packing over TJ's container, models and serializer.
 */

using TJ.Borderlands.GameInfo;

namespace TJ.Borderlands.SaveFormats.WillowTwo.Items
{
    public interface IPackableItem : IPackableSlot
    {
        void Unpack(PackedItem packed, Platform platform);
        PackedItem Pack(Platform platform);
    }
}
