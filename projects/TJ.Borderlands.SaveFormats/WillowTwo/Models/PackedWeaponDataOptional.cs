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
    public class PackedWeaponDataOptional : INotifyPropertyChanged
    {
        private byte[] _InventorySerialNumber;
        private QuickWeaponSlot _QuickSlot;
        private PlayerMark _Mark;
        private int _Unknown4;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = false)]
        public byte[] InventorySerialNumber
        {
            get { return this._InventorySerialNumber; }
            set
            {
                if (EqualityComparer<byte[]>.Default.Equals(value, this._InventorySerialNumber) == false)
                {
                    this._InventorySerialNumber = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InventorySerialNumber)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = false)]
        public QuickWeaponSlot QuickSlot
        {
            get { return this._QuickSlot; }
            set
            {
                if (EqualityComparer<QuickWeaponSlot>.Default.Equals(value, this._QuickSlot) == false)
                {
                    this._QuickSlot = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(QuickSlot)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = false)]
        public PlayerMark Mark
        {
            get { return this._Mark; }
            set
            {
                if (EqualityComparer<PlayerMark>.Default.Equals(value, this._Mark) == false)
                {
                    this._Mark = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Mark)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = false)]
        public int Unknown4
        {
            get { return this._Unknown4; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Unknown4) == false)
                {
                    this._Unknown4 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown4)));
                }
            }
        }
    }
}
