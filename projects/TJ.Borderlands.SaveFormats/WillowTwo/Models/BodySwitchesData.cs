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
    public class BodySwitchesData : INotifyPropertyChanged
    {
        private string _SwitchName;
        private int _SwitchValue;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string SwitchName
        {
            get { return this._SwitchName; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._SwitchName) == false)
                {
                    this._SwitchName = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SwitchName)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public int SwitchValue
        {
            get { return this._SwitchValue; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._SwitchValue) == false)
                {
                    this._SwitchValue = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SwitchValue)));
                }
            }
        }
    }
}
