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
    public class ChosenVehicleCustomization : INotifyPropertyChanged
    {
        private string _Family;
        private List<string> _Customizations = new List<string>();

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string Family
        {
            get { return this._Family; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Family) == false)
                {
                    this._Family = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Family)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public List<string> Customizations
        {
            get { return this._Customizations; }
            set
            {
                if (EqualityComparer<List<string>>.Default.Equals(value, this._Customizations) == false)
                {
                    this._Customizations = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Customizations)));
                }
            }
        }

    [TjProtoAfterDeserialization]
    private void OnDeserialization()
    {
        this._Customizations = this._Customizations ?? new List<string>();
    }

    private bool ShouldSerializeCustomizations()
    {
        return this._Customizations != null &&
               this._Customizations.Count > 0;
    }
    }
}
