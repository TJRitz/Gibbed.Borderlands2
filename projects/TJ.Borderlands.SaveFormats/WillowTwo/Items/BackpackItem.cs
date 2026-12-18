/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * WillowTwo save-file shell: save/profile orchestration and item
 * packing over TJ's container, models and serializer.
 */

using TJ.Borderlands.SaveFormats.WillowTwo.Models;

namespace TJ.Borderlands.SaveFormats.WillowTwo.Items
{
    public class BackpackItem : BaseItem, IBackpackSlot
    {
        public BackpackItem()
        {
        }

        public BackpackItem(BackpackItem other)
            : base(other)
        {
            this.Quantity = other.Quantity;
            this.Equipped = other.Equipped;
            this.Mark = other.Mark;
        }

        public BackpackItem(BaseItem other)
            : base(other)
        {

        }

        #region Fields
        private int _Quantity = 1;
        private bool _Equipped;
        private PlayerMark _Mark = PlayerMark.Standard;
        #endregion

        #region Properties
        public int Quantity
        {
            get { return this._Quantity; }
            set
            {
                if (value != this._Quantity)
                {
                    this._Quantity = value;
                    this.NotifyOfPropertyChange(nameof(Quantity));
                }
            }
        }

        public bool Equipped
        {
            get { return this._Equipped; }
            set
            {
                if (value != this._Equipped)
                {
                    this._Equipped = value;
                    this.NotifyOfPropertyChange(nameof(Equipped));
                }
            }
        }

        public PlayerMark Mark
        {
            get { return this._Mark; }
            set
            {
                if (value != this._Mark)
                {
                    this._Mark = value;
                    this.NotifyOfPropertyChange(nameof(Mark));
                }
            }
        }
        #endregion

        #region ICloneable Members
        public override object Clone()
        {
            return new BackpackItem()
            {
                Item = this.Item,
                Balance = this.Balance,
                Manufacturer = this.Manufacturer,
                ManufacturerGradeIndex = this.ManufacturerGradeIndex,
                AlphaPart = this.AlphaPart,
                BetaPart = this.BetaPart,
                GammaPart = this.GammaPart,
                DeltaPart = this.DeltaPart,
                EpsilonPart = this.EpsilonPart,
                ZetaPart = this.ZetaPart,
                EtaPart = this.EtaPart,
                ThetaPart = this.ThetaPart,
                MaterialPart = this.MaterialPart,
                PrefixPart = this.PrefixPart,
                TitlePart = this.TitlePart,
                GameStage = this.GameStage,
                UniqueId = this.UniqueId,
                AssetLibrarySetId = this.AssetLibrarySetId,
                Quantity = this.Quantity,
                Equipped = this.Equipped,
                Mark = this.Mark,
            };
        }
        #endregion
    }
}
