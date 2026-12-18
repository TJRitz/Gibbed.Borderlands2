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
    public class LockoutData : INotifyPropertyChanged
    {
        private string _Lockout;
        private int _Time;
        private bool _IsFromDLC;
        private int _DLCPackageId;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string Lockout
        {
            get { return this._Lockout; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Lockout) == false)
                {
                    this._Lockout = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Lockout)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public int Time
        {
            get { return this._Time; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Time) == false)
                {
                    this._Time = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Time)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public bool IsFromDLC
        {
            get { return this._IsFromDLC; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._IsFromDLC) == false)
                {
                    this._IsFromDLC = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsFromDLC)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public int DLCPackageId
        {
            get { return this._DLCPackageId; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._DLCPackageId) == false)
                {
                    this._DLCPackageId = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DLCPackageId)));
                }
            }
        }
    }
}
