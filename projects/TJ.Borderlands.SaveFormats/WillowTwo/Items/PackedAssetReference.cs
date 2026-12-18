/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * WillowTwo save-file shell: save/profile orchestration and item
 * packing over TJ's container, models and serializer.
 */

namespace TJ.Borderlands.SaveFormats.WillowTwo.Items
{
    public struct PackedAssetReference
    {
        public static readonly PackedAssetReference None = new PackedAssetReference(-1, -1, false);

        public readonly int AssetIndex;
        public readonly int SublibraryIndex;
        public readonly bool UseSetId;

        public PackedAssetReference(int assetIndex, int sublibraryIndex, bool useSetId)
        {
            this.AssetIndex = assetIndex;
            this.SublibraryIndex = sublibraryIndex;
            this.UseSetId = useSetId;
        }

        public override bool Equals(object obj)
        {
            if (obj == null || obj.GetType() != this.GetType())
            {
                return false;
            }

            return (PackedAssetReference)obj == this;
        }

        public static bool operator ==(PackedAssetReference a, PackedAssetReference b)
        {
            return a.AssetIndex == b.AssetIndex &&
                   a.SublibraryIndex == b.SublibraryIndex &&
                   a.UseSetId == b.UseSetId;
        }

        public static bool operator !=(PackedAssetReference a, PackedAssetReference b)
        {
            return a.AssetIndex != b.AssetIndex ||
                   a.SublibraryIndex != b.SublibraryIndex ||
                   a.UseSetId != b.UseSetId;
        }

        public override int GetHashCode()
        {
            int hash = 37;
            hash = hash * 23 + this.AssetIndex.GetHashCode();
            hash = hash * 23 + this.SublibraryIndex.GetHashCode();
            hash = hash * 23 + this.UseSetId.GetHashCode();
            return hash;
        }
    }
}
