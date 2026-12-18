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
    public class WorldDiscoveryData : INotifyPropertyChanged
    {
        private string _DiscoveryName;
        private bool _HasBeenUncovered;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string DiscoveryName
        {
            get { return this._DiscoveryName; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._DiscoveryName) == false)
                {
                    this._DiscoveryName = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DiscoveryName)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public bool HasBeenUncovered
        {
            get { return this._HasBeenUncovered; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._HasBeenUncovered) == false)
                {
                    this._HasBeenUncovered = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasBeenUncovered)));
                }
            }
        }
    }
}
