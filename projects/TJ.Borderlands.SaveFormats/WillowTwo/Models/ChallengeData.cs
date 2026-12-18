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
    public class ChallengeData : INotifyPropertyChanged
    {
        private string _Challenge;
        private bool _IsFromDLC;
        private int _DLCPackageId;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string Challenge
        {
            get { return this._Challenge; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Challenge) == false)
                {
                    this._Challenge = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Challenge)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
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

        [TjProtoMember(3, IsRequired = true)]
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
