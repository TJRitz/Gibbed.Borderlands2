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
    public class PackedItemDataOptional : INotifyPropertyChanged
    {
        private byte[] _InventorySerialNumber;
        private int _Quantity;
        private bool _Equipped;
        private PlayerMark _Mark;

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
        public int Quantity
        {
            get { return this._Quantity; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Quantity) == false)
                {
                    this._Quantity = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Quantity)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = false)]
        public bool Equipped
        {
            get { return this._Equipped; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._Equipped) == false)
                {
                    this._Equipped = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Equipped)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = false)]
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
    }
}
