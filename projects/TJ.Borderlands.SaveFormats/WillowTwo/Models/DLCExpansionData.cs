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
    public class DLCExpansionData : INotifyPropertyChanged
    {
        private int _Tag;
        private List<byte> _Data = new List<byte>();

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public int Tag
        {
            get { return this._Tag; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Tag) == false)
                {
                    this._Tag = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Tag)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public List<byte> Data
        {
            get { return this._Data; }
            set
            {
                if (EqualityComparer<List<byte>>.Default.Equals(value, this._Data) == false)
                {
                    this._Data = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Data)));
                }
            }
        }
    }
}
