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
    public class NameBasedObjectPath : INotifyPropertyChanged
    {
        private List<string> _PathComponentNames = new List<string>();
        private int _IsSubobjectMask;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public List<string> PathComponentNames
        {
            get { return this._PathComponentNames; }
            set
            {
                if (EqualityComparer<List<string>>.Default.Equals(value, this._PathComponentNames) == false)
                {
                    this._PathComponentNames = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PathComponentNames)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public int IsSubobjectMask
        {
            get { return this._IsSubobjectMask; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._IsSubobjectMask) == false)
                {
                    this._IsSubobjectMask = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSubobjectMask)));
                }
            }
        }
    }
}
