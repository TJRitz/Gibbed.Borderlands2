/* TJ.Borderlands.SaveFormats - TJ's own Borderlands save engine.
 * WillowTwo save-file shell: save/profile orchestration and item
 * packing over TJ's container, models and serializer.
 */

using TJ.Borderlands.SaveFormats.WillowTwo.Models;

namespace TJ.Borderlands.SaveFormats.WillowTwo.Items
{
    public sealed class BackpackWeapon : BaseWeapon, IBackpackSlot
    {
        public BackpackWeapon()
        {
        }

        public BackpackWeapon(BackpackWeapon other)
            : base(other)
        {
            this.QuickSlot = other.QuickSlot;
            this.Mark = other.Mark;
        }

        public BackpackWeapon(BaseWeapon other)
            : base(other)
        {
        }

        #region Fields
        private QuickWeaponSlot _QuickSlot = QuickWeaponSlot.None;
        private PlayerMark _Mark = PlayerMark.Standard;
        #endregion

        #region Properties
        public QuickWeaponSlot QuickSlot
        {
            get { return this._QuickSlot; }
            set
            {
                if (value != this._QuickSlot)
                {
                    this._QuickSlot = value;
                    this.NotifyOfPropertyChange(nameof(QuickSlot));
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
            return new BackpackWeapon()
            {
                WeaponType = this.WeaponType,
                Balance = this.Balance,
                Manufacturer = this.Manufacturer,
                ManufacturerGradeIndex = this.ManufacturerGradeIndex,
                BodyPart = this.BodyPart,
                GripPart = this.GripPart,
                BarrelPart = this.BarrelPart,
                SightPart = this.SightPart,
                StockPart = this.StockPart,
                ElementalPart = this.ElementalPart,
                Accessory1Part = this.Accessory1Part,
                Accessory2Part = this.Accessory2Part,
                MaterialPart = this.MaterialPart,
                PrefixPart = this.PrefixPart,
                TitlePart = this.TitlePart,
                GameStage = this.GameStage,
                UniqueId = this.UniqueId,
                AssetLibrarySetId = this.AssetLibrarySetId,
                QuickSlot = this.QuickSlot,
                Mark = this.Mark,
            };
        }
        #endregion
    }
}
