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
    public class RegionGameStageData : INotifyPropertyChanged
    {
        private string _Region;
        private int _GameStage;
        private bool _IsFromDLC;
        private int _DLCPackageId;
        private int _PlaythroughIndex;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string Region
        {
            get { return this._Region; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Region) == false)
                {
                    this._Region = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Region)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public int GameStage
        {
            get { return this._GameStage; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._GameStage) == false)
                {
                    this._GameStage = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(GameStage)));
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

        [TjProtoMember(5, IsRequired = true)]
        public int PlaythroughIndex
        {
            get { return this._PlaythroughIndex; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._PlaythroughIndex) == false)
                {
                    this._PlaythroughIndex = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PlaythroughIndex)));
                }
            }
        }
    }
}
