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
    public class MissionPlaythroughData : INotifyPropertyChanged
    {
        private int? _PlayThroughNumber;
        private string _ActiveMission;
        private List<MissionData> _MissionData = new List<MissionData>();
        private List<PendingMissionRewards> _PendingMissionRewards = new List<PendingMissionRewards>();
        private List<string> _FilteredMissions = new List<string>();
        private List<SparkMissionData> _SparkMissionList = new List<SparkMissionData>();
        private List<string> _ActivatedTeleportersList = new List<string>();
        private string _LastVisitedTeleporterName;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = false)]
        public int? PlayThroughNumber
        {
            get { return this._PlayThroughNumber; }
            set
            {
                if (EqualityComparer<int?>.Default.Equals(value, this._PlayThroughNumber) == false)
                {
                    this._PlayThroughNumber = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PlayThroughNumber)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public string ActiveMission
        {
            get { return this._ActiveMission; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._ActiveMission) == false)
                {
                    this._ActiveMission = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ActiveMission)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public List<MissionData> MissionData
        {
            get { return this._MissionData; }
            set
            {
                if (EqualityComparer<List<MissionData>>.Default.Equals(value, this._MissionData) == false)
                {
                    this._MissionData = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MissionData)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public List<PendingMissionRewards> PendingMissionRewards
        {
            get { return this._PendingMissionRewards; }
            set
            {
                if (EqualityComparer<List<PendingMissionRewards>>.Default.Equals(value, this._PendingMissionRewards) == false)
                {
                    this._PendingMissionRewards = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PendingMissionRewards)));
                }
            }
        }

        [TjProtoMember(5, IsRequired = true)]
        public List<string> FilteredMissions
        {
            get { return this._FilteredMissions; }
            set
            {
                if (EqualityComparer<List<string>>.Default.Equals(value, this._FilteredMissions) == false)
                {
                    this._FilteredMissions = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FilteredMissions)));
                }
            }
        }

        [TjProtoMember(6, IsRequired = false)]
        public List<SparkMissionData> SparkMissionList
        {
            get { return this._SparkMissionList; }
            set
            {
                if (EqualityComparer<List<SparkMissionData>>.Default.Equals(value, this._SparkMissionList) == false)
                {
                    this._SparkMissionList = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SparkMissionList)));
                }
            }
        }

        [TjProtoMember(7, IsRequired = false)]
        public List<string> ActivatedTeleportersList
        {
            get { return this._ActivatedTeleportersList; }
            set
            {
                if (EqualityComparer<List<string>>.Default.Equals(value, this._ActivatedTeleportersList) == false)
                {
                    this._ActivatedTeleportersList = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ActivatedTeleportersList)));
                }
            }
        }

        [TjProtoMember(8, IsRequired = false)]
        public string LastVisitedTeleporterName
        {
            get { return this._LastVisitedTeleporterName; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._LastVisitedTeleporterName) == false)
                {
                    this._LastVisitedTeleporterName = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LastVisitedTeleporterName)));
                }
            }
        }

    [TjProtoAfterDeserialization]
    private void OnDeserialization()
    {
        this._MissionData = this._MissionData ?? new List<MissionData>();
        this._PendingMissionRewards = this._PendingMissionRewards ?? new List<PendingMissionRewards>();
        this._FilteredMissions = this._FilteredMissions ?? new List<string>();
        this._SparkMissionList = this._SparkMissionList ?? new List<SparkMissionData>();
        this._ActivatedTeleportersList = this._ActivatedTeleportersList ?? new List<string>();
    }

    private bool ShouldSerializeMissionData()
    {
        return this._MissionData != null &&
               this._MissionData.Count > 0;
    }

    private bool ShouldSerializePendingMissionRewards()
    {
        return this._PendingMissionRewards != null &&
               this._PendingMissionRewards.Count > 0;
    }

    private bool ShouldSerializeFilteredMissions()
    {
        return this._FilteredMissions != null &&
               this._FilteredMissions.Count > 0;
    }
    }
}
