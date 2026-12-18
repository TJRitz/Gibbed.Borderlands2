/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * WillowTwo save-file shell: save/profile orchestration and item
 * packing over TJ's container, models and serializer.
 */

using Gibbed.Borderlands2.GameInfo;

namespace TJ.Borderlands.SaveFormats.WillowTwo.Items
{
    public interface IPackableWeapon : IPackableSlot
    {
        void Unpack(PackedWeapon packed, Platform platform);
        PackedWeapon Pack(Platform platform);
    }
}
