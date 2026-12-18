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
    public class BankSlot : INotifyPropertyChanged
    {
        private byte[] _InventorySerialNumber;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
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
    }
}
