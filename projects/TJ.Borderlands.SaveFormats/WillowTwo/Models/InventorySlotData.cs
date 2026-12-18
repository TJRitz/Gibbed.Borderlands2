// TJ's SaveFormats: typed WillowTwo save model. The property
// surface mirrors the save schema the games write; serialization
// runs through TjProtoSerializer.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using TJ.Borderlands.SaveFormats.Protobuf;

namespace TJ.Borderlands.SaveFormats.WillowTwo.Models
{
    [TjProtoContract]
    public struct InventorySlotData : INotifyPropertyChanged
    {
        private int _InventorySlotMax;
        private int _WeaponReadyMax;
        private int _NumQuickSlotsFlourished;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public int InventorySlotMax
        {
            get { return this._InventorySlotMax; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._InventorySlotMax) == false)
                {
                    this._InventorySlotMax = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InventorySlotMax)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public int WeaponReadyMax
        {
            get { return this._WeaponReadyMax; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._WeaponReadyMax) == false)
                {
                    this._WeaponReadyMax = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WeaponReadyMax)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public int NumQuickSlotsFlourished
        {
            get { return this._NumQuickSlotsFlourished; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._NumQuickSlotsFlourished) == false)
                {
                    this._NumQuickSlotsFlourished = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NumQuickSlotsFlourished)));
                }
            }
        }

    public override bool Equals(object obj)
    {
        if (obj == null || obj.GetType() != this.GetType())
        {
            return false;
        }

        return (InventorySlotData)obj == this;
    }

    public static bool operator ==(InventorySlotData a, InventorySlotData b)
    {
        return a._InventorySlotMax == b._InventorySlotMax &&
               a._WeaponReadyMax == b._WeaponReadyMax &&
               a._NumQuickSlotsFlourished == b._NumQuickSlotsFlourished;
    }

    public static bool operator !=(InventorySlotData a, InventorySlotData b)
    {
        return a._InventorySlotMax != b._InventorySlotMax ||
               a._InventorySlotMax != b._InventorySlotMax ||
               a._NumQuickSlotsFlourished != b._NumQuickSlotsFlourished;
    }

    public override int GetHashCode()
    {
        int hash = 37;
        hash = hash * 23 + this._InventorySlotMax.GetHashCode();
        hash = hash * 23 + this._InventorySlotMax.GetHashCode();
        hash = hash * 23 + this._NumQuickSlotsFlourished.GetHashCode();
        return hash;
    }
    }
}
