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
    public class SparkMissionData : INotifyPropertyChanged
    {
        private string _Mission;
        private int _SparkMissionNumber;
        private List<int> _ObjectivesProgress = new List<int>();
        private int _ActiveObjectiveSetIndex;
        private MissionStatus _Status;
        private bool _NeedsRewards;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string Mission
        {
            get { return this._Mission; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Mission) == false)
                {
                    this._Mission = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Mission)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public int SparkMissionNumber
        {
            get { return this._SparkMissionNumber; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._SparkMissionNumber) == false)
                {
                    this._SparkMissionNumber = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SparkMissionNumber)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true, IsPacked = true)]
        public List<int> ObjectivesProgress
        {
            get { return this._ObjectivesProgress; }
            set
            {
                if (EqualityComparer<List<int>>.Default.Equals(value, this._ObjectivesProgress) == false)
                {
                    this._ObjectivesProgress = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ObjectivesProgress)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public int ActiveObjectiveSetIndex
        {
            get { return this._ActiveObjectiveSetIndex; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._ActiveObjectiveSetIndex) == false)
                {
                    this._ActiveObjectiveSetIndex = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ActiveObjectiveSetIndex)));
                }
            }
        }

        [TjProtoMember(5, IsRequired = true)]
        public MissionStatus Status
        {
            get { return this._Status; }
            set
            {
                if (EqualityComparer<MissionStatus>.Default.Equals(value, this._Status) == false)
                {
                    this._Status = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
                }
            }
        }

        [TjProtoMember(6, IsRequired = true)]
        public bool NeedsRewards
        {
            get { return this._NeedsRewards; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._NeedsRewards) == false)
                {
                    this._NeedsRewards = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NeedsRewards)));
                }
            }
        }
    }
}
