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
    public class ResourceData : INotifyPropertyChanged
    {
        private string _Resource;
        private string _Pool;
        private float _Amount;
        private int _UpgradeLevel;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string Resource
        {
            get { return this._Resource; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Resource) == false)
                {
                    this._Resource = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Resource)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public string Pool
        {
            get { return this._Pool; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Pool) == false)
                {
                    this._Pool = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Pool)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public float Amount
        {
            get { return this._Amount; }
            set
            {
                if (EqualityComparer<float>.Default.Equals(value, this._Amount) == false)
                {
                    this._Amount = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Amount)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public int UpgradeLevel
        {
            get { return this._UpgradeLevel; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._UpgradeLevel) == false)
                {
                    this._UpgradeLevel = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UpgradeLevel)));
                }
            }
        }

    public override string ToString()
    {
        return this.Resource ?? base.ToString();
    }
    }
}
