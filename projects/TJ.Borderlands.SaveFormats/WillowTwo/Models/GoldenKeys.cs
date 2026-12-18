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
    public class GoldenKeys : INotifyPropertyChanged
    {
        private int _Unknown1;
        private int _Unknown2;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public int Unknown1
        {
            get { return this._Unknown1; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Unknown1) == false)
                {
                    this._Unknown1 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown1)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public int Unknown2
        {
            get { return this._Unknown2; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Unknown2) == false)
                {
                    this._Unknown2 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown2)));
                }
            }
        }
    }
}
