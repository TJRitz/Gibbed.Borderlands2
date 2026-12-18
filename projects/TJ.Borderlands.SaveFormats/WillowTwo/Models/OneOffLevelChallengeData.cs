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
    public class OneOffLevelChallengeData : INotifyPropertyChanged
    {
        private int _PackageId;
        private int _ContentId;
        private List<uint> _Completion = new List<uint>();

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public int PackageId
        {
            get { return this._PackageId; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._PackageId) == false)
                {
                    this._PackageId = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PackageId)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public int ContentId
        {
            get { return this._ContentId; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._ContentId) == false)
                {
                    this._ContentId = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ContentId)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public List<uint> Completion
        {
            get { return this._Completion; }
            set
            {
                if (EqualityComparer<List<uint>>.Default.Equals(value, this._Completion) == false)
                {
                    this._Completion = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Completion)));
                }
            }
        }

    [TjProtoAfterDeserialization]
    private void OnDeserialization()
    {
        this._Completion = this._Completion ?? new List<uint>();
    }

    private bool ShouldSerializeCompletion()
    {
        return this._Completion != null &&
               this._Completion.Count > 0;
    }
    }
}
