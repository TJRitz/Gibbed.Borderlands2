/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * WillowTwo save-file shell: save/profile orchestration and item
 * packing over TJ's container, models and serializer.
 */

using System;

namespace TJ.Borderlands.SaveFormats.WillowTwo.Items
{
    public interface IPackableSlot : ICloneable
    {
        int UniqueId { get; set; }
        int AssetLibrarySetId { get; set; }
    }
}
