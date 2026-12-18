/* Copyright (c) 2019 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

using System.Collections.Generic;
using System.ComponentModel;
using TJ.Borderlands.SaveFormats.Protobuf;

namespace Gibbed.Borderlands2.ProtoBufFormats.WillowTwoSave
{
    [TjProtoContract]
    public class MissionPlaythroughData : INotifyPropertyChanged
    {
        #region Fields
        private int? _PlayThroughNumber;
        private string _ActiveMission;
        private List<MissionData> _MissionData = new List<MissionData>();
        private List<PendingMissionRewards> _PendingMissionRewards = new List<PendingMissionRewards>();
        private List<string> _FilteredMissions = new List<string>();

        // The Pre-Sequel only (Phase 1): fields 6-8. Optional here so
        // Borderlands 2 saves (which never carry them) round-trip
        // byte-identical; TPS saves always carry them.
        private List<SparkMissionData> _SparkMissionList = new List<SparkMissionData>();
        private List<string> _ActivatedTeleportersList = new List<string>();
        private string _LastVisitedTeleporterName;
        #endregion

        #region Serialization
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
        #endregion

        #region Properties
        [TjProtoMember(1, IsRequired = false)]
        public int? PlayThroughNumber
        {
            get { return this._PlayThroughNumber; }
            set
            {
                if (value != this._PlayThroughNumber)
                {
                    this._PlayThroughNumber = value;
                    this.NotifyOfPropertyChange(nameof(PlayThroughNumber));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public string ActiveMission
        {
            get { return this._ActiveMission; }
            set
            {
                if (value != this._ActiveMission)
                {
                    this._ActiveMission = value;
                    this.NotifyOfPropertyChange(nameof(ActiveMission));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public List<MissionData> MissionData
        {
            get { return this._MissionData; }
            set
            {
                if (value != this._MissionData)
                {
                    this._MissionData = value;
                    this.NotifyOfPropertyChange(nameof(MissionData));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public List<PendingMissionRewards> PendingMissionRewards
        {
            get { return this._PendingMissionRewards; }
            set
            {
                if (value != this._PendingMissionRewards)
                {
                    this._PendingMissionRewards = value;
                    this.NotifyOfPropertyChange(nameof(PendingMissionRewards));
                }
            }
        }

        [TjProtoMember(5, IsRequired = true)]
        public List<string> FilteredMissions
        {
            get { return this._FilteredMissions; }
            set
            {
                if (value != this._FilteredMissions)
                {
                    this._FilteredMissions = value;
                    this.NotifyOfPropertyChange(nameof(FilteredMissions));
                }
            }
        }

        [TjProtoMember(6, IsRequired = false)]
        public List<SparkMissionData> SparkMissionList
        {
            get { return this._SparkMissionList; }
            set
            {
                if (value != this._SparkMissionList)
                {
                    this._SparkMissionList = value;
                    this.NotifyOfPropertyChange(nameof(SparkMissionList));
                }
            }
        }

        [TjProtoMember(7, IsRequired = false)]
        public List<string> ActivatedTeleportersList
        {
            get { return this._ActivatedTeleportersList; }
            set
            {
                if (value != this._ActivatedTeleportersList)
                {
                    this._ActivatedTeleportersList = value;
                    this.NotifyOfPropertyChange(nameof(ActivatedTeleportersList));
                }
            }
        }

        [TjProtoMember(8, IsRequired = false)]
        public string LastVisitedTeleporterName
        {
            get { return this._LastVisitedTeleporterName; }
            set
            {
                if (value != this._LastVisitedTeleporterName)
                {
                    this._LastVisitedTeleporterName = value;
                    this.NotifyOfPropertyChange(nameof(LastVisitedTeleporterName));
                }
            }
        }
        #endregion

        #region INotifyPropertyChanged Members
        public event PropertyChangedEventHandler PropertyChanged;

        private void NotifyOfPropertyChange(string propertyName)
        {
            this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
        #endregion
    }
}
