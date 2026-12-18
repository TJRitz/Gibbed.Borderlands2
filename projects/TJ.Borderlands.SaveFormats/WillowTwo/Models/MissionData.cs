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
    public class MissionData : INotifyPropertyChanged
    {
        private string _Mission;
        private MissionStatus _Status;
        private bool _IsFromDLC;
        private int _DLCPackageId;
        private List<int> _ObjectivesProgress = new List<int>();
        private int _ActiveObjectiveSetIndex;
        private List<int> _SubObjectiveSetIndexes = new List<int>();
        private bool _NeedsRewards;
        private int _Unknown9;
        private bool _HeardKickoff;
        private int _GameStage;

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

        [TjProtoMember(5, IsRequired = true, IsPacked = true)]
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

        [TjProtoMember(6, IsRequired = true)]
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

        [TjProtoMember(7, IsRequired = true, IsPacked = true)]
        public List<int> SubObjectiveSetIndexes
        {
            get { return this._SubObjectiveSetIndexes; }
            set
            {
                if (EqualityComparer<List<int>>.Default.Equals(value, this._SubObjectiveSetIndexes) == false)
                {
                    this._SubObjectiveSetIndexes = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SubObjectiveSetIndexes)));
                }
            }
        }

        [TjProtoMember(8, IsRequired = true)]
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

        [TjProtoMember(9, IsRequired = false)]
        public int Unknown9
        {
            get { return this._Unknown9; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Unknown9) == false)
                {
                    this._Unknown9 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown9)));
                }
            }
        }

        [TjProtoMember(10, IsRequired = true)]
        public bool HeardKickoff
        {
            get { return this._HeardKickoff; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._HeardKickoff) == false)
                {
                    this._HeardKickoff = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeardKickoff)));
                }
            }
        }

        [TjProtoMember(11, IsRequired = true)]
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

    [TjProtoAfterDeserialization]
    private void OnDeserialization()
    {
        this._ObjectivesProgress = this._ObjectivesProgress ?? new List<int>();
        this._SubObjectiveSetIndexes = this._SubObjectiveSetIndexes ?? new List<int>();
    }

    private bool ShouldSerializeObjectivesProgress()
    {
        return this._ObjectivesProgress != null &&
               this._ObjectivesProgress.Count > 0;
    }

    private bool ShouldSerializeSubObjectiveSetIndexes()
    {
        return this._SubObjectiveSetIndexes != null &&
               this._SubObjectiveSetIndexes.Count > 0;
    }

    public override string ToString()
    {
        return this.Mission ?? base.ToString();
    }
    }
}
