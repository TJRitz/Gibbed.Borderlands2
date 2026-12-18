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
    public class WillowTwoPlayerSaveGameTps : INotifyPropertyChanged
    {
        private string _PlayerClass;
        private int _ExpLevel = 1;
        private int _ExpPoints;
        private int _GeneralSkillPoints;
        private int _SpecialistSkillPoints;
        private List<int> _CurrencyOnHand = new List<int>();
        private int _PlaythroughsCompleted;
        private List<SkillData> _SkillData = new List<SkillData>();
        private List<int> _Unknown9 = new List<int>();
        private List<int> _Unknown10 = new List<int>();
        private List<ResourceData> _ResourceData = new List<ResourceData>();
        private List<ItemData> _ItemData = new List<ItemData>();
        private InventorySlotData _InventorySlotData;
        private List<WeaponData> _WeaponData = new List<WeaponData>();
        private byte[] _StatsData;
        private List<string> _VisitedTeleporters = new List<string>();
        private string _LastVisitedTeleporter;
        private List<MissionPlaythroughData> _MissionPlaythroughs = new List<MissionPlaythroughData>();
        private UIPreferencesData _UIPreferences;
        private int _SaveGameId;
        private int _PlotMissionNumber;
        private int _Unknown22;
        private List<int> _UsedMarketingCodes = new List<int>();
        private List<int> _MarketingCodesNeedingNotification = new List<int>();
        private int _TotalPlayTime;
        private string _LastSavedDate;
        private List<DLCExpansionData> _DLCExpansionData = new List<DLCExpansionData>();
        private List<string> _Unknown28 = new List<string>();
        private List<RegionGameStageData> _RegionGameStages = new List<RegionGameStageData>();
        private List<WorldDiscoveryData> _WorldDiscoveryList = new List<WorldDiscoveryData>();
        private bool _IsBadassModeSaveGame;
        private List<WeaponMemento> _WeaponMementos = new List<WeaponMemento>();
        private List<ItemMemento> _ItemMementos = new List<ItemMemento>();
        private Guid _SaveGuid;
        private List<string> _AppliedCustomizations = new List<string>();
        private List<int> _BlackMarketUpgrades = new List<int>();
        private int _ActiveMissionNumber;
        private List<ChallengeData> _ChallengeList = new List<ChallengeData>();
        private List<int> _LevelChallengeUnlocks = new List<int>();
        private List<OneOffLevelChallengeData> _OneOffLevelChallengeCompletion = new List<OneOffLevelChallengeData>();
        private List<BankSlot> _BankSlots = new List<BankSlot>();
        private int _NumChallengePrestiges;
        private List<LockoutData> _LockoutList = new List<LockoutData>();
        private bool _IsDLCPlayerClass;
        private int _DLCPlayerClassPackageId;
        private List<string> _FullyExploredAreas = new List<string>();
        private List<GoldenKeys> _Unknown47 = new List<GoldenKeys>();
        private int _NumGoldenKeysNotified;
        private int _LastPlaythroughNumber;
        private bool _ShowNewPlaythroughNotification;
        private bool _ReceivedDefaultWeapon;
        private List<string> _QueuedTrainingMessages = new List<string>();
        private List<PackedItemData> _PackedItemData = new List<PackedItemData>();
        private List<PackedWeaponData> _PackedWeaponData = new List<PackedWeaponData>();
        private bool _AwesomeSkillDisabled;
        private int _MaxBankSlots;
        private List<ChosenVehicleCustomization> _ChosenVehicleCustomizations = new List<ChosenVehicleCustomization>();
        private List<BodySwitchesData> _BodySwitches = new List<BodySwitchesData>();
        private List<int> _PlayerFlags = new List<int>();
        private int _VehicleSteeringMode;
        private List<NameBasedObjectPath> _DiscoveredInteractiveObjectCompassIcons =
            new List<NameBasedObjectPath>();
        private bool? _SuppressAtmosphereNotifications;
        private int? _PlayerHasPlayedInPlaythroughThree;
        private int? _NumOverpowerLevelsUnlocked;
        private int? _LastOverpowerChoice;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string PlayerClass
        {
            get { return this._PlayerClass; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._PlayerClass) == false)
                {
                    this._PlayerClass = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PlayerClass)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public int ExpLevel
        {
            get { return this._ExpLevel; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._ExpLevel) == false)
                {
                    this._ExpLevel = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ExpLevel)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public int ExpPoints
        {
            get { return this._ExpPoints; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._ExpPoints) == false)
                {
                    this._ExpPoints = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ExpPoints)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public int GeneralSkillPoints
        {
            get { return this._GeneralSkillPoints; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._GeneralSkillPoints) == false)
                {
                    this._GeneralSkillPoints = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(GeneralSkillPoints)));
                }
            }
        }

        [TjProtoMember(5, IsRequired = true)]
        public int SpecialistSkillPoints
        {
            get { return this._SpecialistSkillPoints; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._SpecialistSkillPoints) == false)
                {
                    this._SpecialistSkillPoints = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SpecialistSkillPoints)));
                }
            }
        }

        [TjProtoMember(6, IsRequired = true, IsPacked = true)]
        public List<int> CurrencyOnHand
        {
            get { return this._CurrencyOnHand; }
            set
            {
                if (EqualityComparer<List<int>>.Default.Equals(value, this._CurrencyOnHand) == false)
                {
                    this._CurrencyOnHand = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrencyOnHand)));
                }
            }
        }

        [TjProtoMember(7, IsRequired = true)]
        public int PlaythroughsCompleted
        {
            get { return this._PlaythroughsCompleted; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._PlaythroughsCompleted) == false)
                {
                    this._PlaythroughsCompleted = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PlaythroughsCompleted)));
                }
            }
        }

        [TjProtoMember(8, IsRequired = true)]
        public List<SkillData> SkillData
        {
            get { return this._SkillData; }
            set
            {
                if (EqualityComparer<List<SkillData>>.Default.Equals(value, this._SkillData) == false)
                {
                    this._SkillData = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SkillData)));
                }
            }
        }

        [TjProtoMember(9, IsRequired = true)]
        public List<int> Unknown9
        {
            get { return this._Unknown9; }
            set
            {
                if (EqualityComparer<List<int>>.Default.Equals(value, this._Unknown9) == false)
                {
                    this._Unknown9 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown9)));
                }
            }
        }

        [TjProtoMember(10, IsRequired = true)]
        public List<int> Unknown10
        {
            get { return this._Unknown10; }
            set
            {
                if (EqualityComparer<List<int>>.Default.Equals(value, this._Unknown10) == false)
                {
                    this._Unknown10 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown10)));
                }
            }
        }

        [TjProtoMember(11, IsRequired = true)]
        public List<ResourceData> ResourceData
        {
            get { return this._ResourceData; }
            set
            {
                if (EqualityComparer<List<ResourceData>>.Default.Equals(value, this._ResourceData) == false)
                {
                    this._ResourceData = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ResourceData)));
                }
            }
        }

        [TjProtoMember(12, IsRequired = true)]
        public List<ItemData> ItemData
        {
            get { return this._ItemData; }
            set
            {
                if (EqualityComparer<List<ItemData>>.Default.Equals(value, this._ItemData) == false)
                {
                    this._ItemData = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ItemData)));
                }
            }
        }

        [TjProtoMember(13, IsRequired = true)]
        public InventorySlotData InventorySlotData
        {
            get { return this._InventorySlotData; }
            set
            {
                if (EqualityComparer<InventorySlotData>.Default.Equals(value, this._InventorySlotData) == false)
                {
                    this._InventorySlotData = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InventorySlotData)));
                }
            }
        }

        [TjProtoMember(14, IsRequired = true)]
        public List<WeaponData> WeaponData
        {
            get { return this._WeaponData; }
            set
            {
                if (EqualityComparer<List<WeaponData>>.Default.Equals(value, this._WeaponData) == false)
                {
                    this._WeaponData = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WeaponData)));
                }
            }
        }

        [TjProtoMember(15, IsRequired = true)]
        public byte[] StatsData
        {
            get { return this._StatsData; }
            set
            {
                if (EqualityComparer<byte[]>.Default.Equals(value, this._StatsData) == false)
                {
                    this._StatsData = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatsData)));
                }
            }
        }

        [TjProtoMember(16, IsRequired = true)]
        public List<string> VisitedTeleporters
        {
            get { return this._VisitedTeleporters; }
            set
            {
                if (EqualityComparer<List<string>>.Default.Equals(value, this._VisitedTeleporters) == false)
                {
                    this._VisitedTeleporters = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(VisitedTeleporters)));
                }
            }
        }

        [TjProtoMember(17, IsRequired = true)]
        public string LastVisitedTeleporter
        {
            get { return this._LastVisitedTeleporter; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._LastVisitedTeleporter) == false)
                {
                    this._LastVisitedTeleporter = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LastVisitedTeleporter)));
                }
            }
        }

        [TjProtoMember(18, IsRequired = true)]
        public List<MissionPlaythroughData> MissionPlaythroughs
        {
            get { return this._MissionPlaythroughs; }
            set
            {
                if (EqualityComparer<List<MissionPlaythroughData>>.Default.Equals(value, this._MissionPlaythroughs) == false)
                {
                    this._MissionPlaythroughs = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MissionPlaythroughs)));
                }
            }
        }

        [TjProtoMember(19, IsRequired = true)]
        public UIPreferencesData UIPreferences
        {
            get { return this._UIPreferences; }
            set
            {
                if (EqualityComparer<UIPreferencesData>.Default.Equals(value, this._UIPreferences) == false)
                {
                    this._UIPreferences = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UIPreferences)));
                }
            }
        }

        [TjProtoMember(20, IsRequired = true)]
        public int SaveGameId
        {
            get { return this._SaveGameId; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._SaveGameId) == false)
                {
                    this._SaveGameId = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SaveGameId)));
                }
            }
        }

        [TjProtoMember(21, IsRequired = true)]
        public int PlotMissionNumber
        {
            get { return this._PlotMissionNumber; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._PlotMissionNumber) == false)
                {
                    this._PlotMissionNumber = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PlotMissionNumber)));
                }
            }
        }

        [TjProtoMember(22, IsRequired = false)]
        public int Unknown22
        {
            get { return this._Unknown22; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Unknown22) == false)
                {
                    this._Unknown22 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown22)));
                }
            }
        }

        [TjProtoMember(23, IsRequired = false, IsPacked = true)]
        public List<int> UsedMarketingCodes
        {
            get { return this._UsedMarketingCodes; }
            set
            {
                if (EqualityComparer<List<int>>.Default.Equals(value, this._UsedMarketingCodes) == false)
                {
                    this._UsedMarketingCodes = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UsedMarketingCodes)));
                }
            }
        }

        [TjProtoMember(24, IsRequired = false, IsPacked = true)]
        public List<int> MarketingCodesNeedingNotification
        {
            get { return this._MarketingCodesNeedingNotification; }
            set
            {
                if (EqualityComparer<List<int>>.Default.Equals(value, this._MarketingCodesNeedingNotification) == false)
                {
                    this._MarketingCodesNeedingNotification = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MarketingCodesNeedingNotification)));
                }
            }
        }

        [TjProtoMember(25, IsRequired = true)]
        public int TotalPlayTime
        {
            get { return this._TotalPlayTime; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._TotalPlayTime) == false)
                {
                    this._TotalPlayTime = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TotalPlayTime)));
                }
            }
        }

        [TjProtoMember(26, IsRequired = true)]
        public string LastSavedDate
        {
            get { return this._LastSavedDate; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._LastSavedDate) == false)
                {
                    this._LastSavedDate = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LastSavedDate)));
                }
            }
        }

        [TjProtoMember(27, IsRequired = true)]
        public List<DLCExpansionData> DLCExpansionData
        {
            get { return this._DLCExpansionData; }
            set
            {
                if (EqualityComparer<List<DLCExpansionData>>.Default.Equals(value, this._DLCExpansionData) == false)
                {
                    this._DLCExpansionData = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DLCExpansionData)));
                }
            }
        }

        [TjProtoMember(28, IsRequired = true)]
        public List<string> Unknown28
        {
            get { return this._Unknown28; }
            set
            {
                if (EqualityComparer<List<string>>.Default.Equals(value, this._Unknown28) == false)
                {
                    this._Unknown28 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown28)));
                }
            }
        }

        [TjProtoMember(29, IsRequired = true)]
        public List<RegionGameStageData> RegionGameStages
        {
            get { return this._RegionGameStages; }
            set
            {
                if (EqualityComparer<List<RegionGameStageData>>.Default.Equals(value, this._RegionGameStages) == false)
                {
                    this._RegionGameStages = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RegionGameStages)));
                }
            }
        }

        [TjProtoMember(30, IsRequired = true)]
        public List<WorldDiscoveryData> WorldDiscoveryList
        {
            get { return this._WorldDiscoveryList; }
            set
            {
                if (EqualityComparer<List<WorldDiscoveryData>>.Default.Equals(value, this._WorldDiscoveryList) == false)
                {
                    this._WorldDiscoveryList = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WorldDiscoveryList)));
                }
            }
        }

        [TjProtoMember(31, IsRequired = true)]
        public bool IsBadassModeSaveGame
        {
            get { return this._IsBadassModeSaveGame; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._IsBadassModeSaveGame) == false)
                {
                    this._IsBadassModeSaveGame = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsBadassModeSaveGame)));
                }
            }
        }

        [TjProtoMember(32, IsRequired = true)]
        public List<WeaponMemento> WeaponMementos
        {
            get { return this._WeaponMementos; }
            set
            {
                if (EqualityComparer<List<WeaponMemento>>.Default.Equals(value, this._WeaponMementos) == false)
                {
                    this._WeaponMementos = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WeaponMementos)));
                }
            }
        }

        [TjProtoMember(33, IsRequired = true)]
        public List<ItemMemento> ItemMementos
        {
            get { return this._ItemMementos; }
            set
            {
                if (EqualityComparer<List<ItemMemento>>.Default.Equals(value, this._ItemMementos) == false)
                {
                    this._ItemMementos = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ItemMementos)));
                }
            }
        }

        [TjProtoMember(34, IsRequired = true)]
        public Guid SaveGuid
        {
            get { return this._SaveGuid; }
            set
            {
                if (EqualityComparer<Guid>.Default.Equals(value, this._SaveGuid) == false)
                {
                    this._SaveGuid = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SaveGuid)));
                }
            }
        }

        [TjProtoMember(35, IsRequired = true)]
        public List<string> AppliedCustomizations
        {
            get { return this._AppliedCustomizations; }
            set
            {
                if (EqualityComparer<List<string>>.Default.Equals(value, this._AppliedCustomizations) == false)
                {
                    this._AppliedCustomizations = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AppliedCustomizations)));
                }
            }
        }

        [TjProtoMember(36, IsRequired = true, IsPacked = true)]
        public List<int> BlackMarketUpgrades
        {
            get { return this._BlackMarketUpgrades; }
            set
            {
                if (EqualityComparer<List<int>>.Default.Equals(value, this._BlackMarketUpgrades) == false)
                {
                    this._BlackMarketUpgrades = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BlackMarketUpgrades)));
                }
            }
        }

        [TjProtoMember(37, IsRequired = true)]
        public int ActiveMissionNumber
        {
            get { return this._ActiveMissionNumber; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._ActiveMissionNumber) == false)
                {
                    this._ActiveMissionNumber = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ActiveMissionNumber)));
                }
            }
        }

        [TjProtoMember(38, IsRequired = true)]
        public List<ChallengeData> ChallengeList
        {
            get { return this._ChallengeList; }
            set
            {
                if (EqualityComparer<List<ChallengeData>>.Default.Equals(value, this._ChallengeList) == false)
                {
                    this._ChallengeList = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ChallengeList)));
                }
            }
        }

        [TjProtoMember(39, IsRequired = true, IsPacked = true)]
        public List<int> LevelChallengeUnlocks
        {
            get { return this._LevelChallengeUnlocks; }
            set
            {
                if (EqualityComparer<List<int>>.Default.Equals(value, this._LevelChallengeUnlocks) == false)
                {
                    this._LevelChallengeUnlocks = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LevelChallengeUnlocks)));
                }
            }
        }

        [TjProtoMember(40, IsRequired = true)]
        public List<OneOffLevelChallengeData> OneOffLevelChallengeCompletion
        {
            get { return this._OneOffLevelChallengeCompletion; }
            set
            {
                if (EqualityComparer<List<OneOffLevelChallengeData>>.Default.Equals(value, this._OneOffLevelChallengeCompletion) == false)
                {
                    this._OneOffLevelChallengeCompletion = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(OneOffLevelChallengeCompletion)));
                }
            }
        }

        [TjProtoMember(41, IsRequired = true)]
        public List<BankSlot> BankSlots
        {
            get { return this._BankSlots; }
            set
            {
                if (EqualityComparer<List<BankSlot>>.Default.Equals(value, this._BankSlots) == false)
                {
                    this._BankSlots = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BankSlots)));
                }
            }
        }

        [TjProtoMember(42, IsRequired = true)]
        public int NumChallengePrestiges
        {
            get { return this._NumChallengePrestiges; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._NumChallengePrestiges) == false)
                {
                    this._NumChallengePrestiges = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NumChallengePrestiges)));
                }
            }
        }

        [TjProtoMember(43, IsRequired = true)]
        public List<LockoutData> LockoutList
        {
            get { return this._LockoutList; }
            set
            {
                if (EqualityComparer<List<LockoutData>>.Default.Equals(value, this._LockoutList) == false)
                {
                    this._LockoutList = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LockoutList)));
                }
            }
        }

        [TjProtoMember(44, IsRequired = false)]
        public bool IsDLCPlayerClass
        {
            get { return this._IsDLCPlayerClass; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._IsDLCPlayerClass) == false)
                {
                    this._IsDLCPlayerClass = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsDLCPlayerClass)));
                }
            }
        }

        [TjProtoMember(45, IsRequired = false)]
        public int DLCPlayerClassPackageId
        {
            get { return this._DLCPlayerClassPackageId; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._DLCPlayerClassPackageId) == false)
                {
                    this._DLCPlayerClassPackageId = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DLCPlayerClassPackageId)));
                }
            }
        }

        [TjProtoMember(46, IsRequired = false)]
        public List<string> FullyExploredAreas
        {
            get { return this._FullyExploredAreas; }
            set
            {
                if (EqualityComparer<List<string>>.Default.Equals(value, this._FullyExploredAreas) == false)
                {
                    this._FullyExploredAreas = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FullyExploredAreas)));
                }
            }
        }

        [TjProtoMember(47, IsRequired = false)]
        public List<GoldenKeys> Unknown47
        {
            get { return this._Unknown47; }
            set
            {
                if (EqualityComparer<List<GoldenKeys>>.Default.Equals(value, this._Unknown47) == false)
                {
                    this._Unknown47 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown47)));
                }
            }
        }

        [TjProtoMember(48, IsRequired = true)]
        public int NumGoldenKeysNotified
        {
            get { return this._NumGoldenKeysNotified; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._NumGoldenKeysNotified) == false)
                {
                    this._NumGoldenKeysNotified = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NumGoldenKeysNotified)));
                }
            }
        }

        [TjProtoMember(49, IsRequired = true)]
        public int LastPlaythroughNumber
        {
            get { return this._LastPlaythroughNumber; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._LastPlaythroughNumber) == false)
                {
                    this._LastPlaythroughNumber = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LastPlaythroughNumber)));
                }
            }
        }

        [TjProtoMember(50, IsRequired = true)]
        public bool ShowNewPlaythroughNotification
        {
            get { return this._ShowNewPlaythroughNotification; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._ShowNewPlaythroughNotification) == false)
                {
                    this._ShowNewPlaythroughNotification = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowNewPlaythroughNotification)));
                }
            }
        }

        [TjProtoMember(51, IsRequired = true)]
        public bool ReceivedDefaultWeapon
        {
            get { return this._ReceivedDefaultWeapon; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._ReceivedDefaultWeapon) == false)
                {
                    this._ReceivedDefaultWeapon = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ReceivedDefaultWeapon)));
                }
            }
        }

        [TjProtoMember(52, IsRequired = true)]
        public List<string> QueuedTrainingMessages
        {
            get { return this._QueuedTrainingMessages; }
            set
            {
                if (EqualityComparer<List<string>>.Default.Equals(value, this._QueuedTrainingMessages) == false)
                {
                    this._QueuedTrainingMessages = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(QueuedTrainingMessages)));
                }
            }
        }

        [TjProtoMember(53, IsRequired = true)]
        public List<PackedItemData> PackedItemData
        {
            get { return this._PackedItemData; }
            set
            {
                if (EqualityComparer<List<PackedItemData>>.Default.Equals(value, this._PackedItemData) == false)
                {
                    this._PackedItemData = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PackedItemData)));
                }
            }
        }

        [TjProtoMember(54, IsRequired = true)]
        public List<PackedWeaponData> PackedWeaponData
        {
            get { return this._PackedWeaponData; }
            set
            {
                if (EqualityComparer<List<PackedWeaponData>>.Default.Equals(value, this._PackedWeaponData) == false)
                {
                    this._PackedWeaponData = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PackedWeaponData)));
                }
            }
        }

        [TjProtoMember(55, IsRequired = true)]
        public bool AwesomeSkillDisabled
        {
            get { return this._AwesomeSkillDisabled; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._AwesomeSkillDisabled) == false)
                {
                    this._AwesomeSkillDisabled = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AwesomeSkillDisabled)));
                }
            }
        }

        [TjProtoMember(56, IsRequired = true)]
        public int MaxBankSlots
        {
            get { return this._MaxBankSlots; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._MaxBankSlots) == false)
                {
                    this._MaxBankSlots = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MaxBankSlots)));
                }
            }
        }

        [TjProtoMember(57, IsRequired = false)]
        public List<ChosenVehicleCustomization> ChosenVehicleCustomizations
        {
            get { return this._ChosenVehicleCustomizations; }
            set
            {
                if (EqualityComparer<List<ChosenVehicleCustomization>>.Default.Equals(value, this._ChosenVehicleCustomizations) == false)
                {
                    this._ChosenVehicleCustomizations = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ChosenVehicleCustomizations)));
                }
            }
        }

        [TjProtoMember(58, IsRequired = false)]
        public List<BodySwitchesData> BodySwitches
        {
            get { return this._BodySwitches; }
            set
            {
                if (EqualityComparer<List<BodySwitchesData>>.Default.Equals(value, this._BodySwitches) == false)
                {
                    this._BodySwitches = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BodySwitches)));
                }
            }
        }

        [TjProtoMember(59, IsRequired = false, IsPacked = true)]
        public List<int> PlayerFlags
        {
            get { return this._PlayerFlags; }
            set
            {
                if (EqualityComparer<List<int>>.Default.Equals(value, this._PlayerFlags) == false)
                {
                    this._PlayerFlags = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PlayerFlags)));
                }
            }
        }

        [TjProtoMember(60, IsRequired = true)]
        public int VehicleSteeringMode
        {
            get { return this._VehicleSteeringMode; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._VehicleSteeringMode) == false)
                {
                    this._VehicleSteeringMode = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(VehicleSteeringMode)));
                }
            }
        }

        [TjProtoMember(61, IsRequired = false)]
        public List<NameBasedObjectPath> DiscoveredInteractiveObjectCompassIcons
        {
            get { return this._DiscoveredInteractiveObjectCompassIcons; }
            set
            {
                if (EqualityComparer<List<NameBasedObjectPath>>.Default.Equals(value, this._DiscoveredInteractiveObjectCompassIcons) == false)
                {
                    this._DiscoveredInteractiveObjectCompassIcons = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DiscoveredInteractiveObjectCompassIcons)));
                }
            }
        }

        [TjProtoMember(62, IsRequired = false)]
        public bool? SuppressAtmosphereNotifications
        {
            get { return this._SuppressAtmosphereNotifications; }
            set
            {
                if (EqualityComparer<bool?>.Default.Equals(value, this._SuppressAtmosphereNotifications) == false)
                {
                    this._SuppressAtmosphereNotifications = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SuppressAtmosphereNotifications)));
                }
            }
        }

        public int? PlayerHasPlayedInPlaythroughThree
        {
            get { return this._PlayerHasPlayedInPlaythroughThree; }
            set
            {
                if (EqualityComparer<int?>.Default.Equals(value, this._PlayerHasPlayedInPlaythroughThree) == false)
                {
                    this._PlayerHasPlayedInPlaythroughThree = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PlayerHasPlayedInPlaythroughThree)));
                }
            }
        }

        public int? NumOverpowerLevelsUnlocked
        {
            get { return this._NumOverpowerLevelsUnlocked; }
            set
            {
                if (EqualityComparer<int?>.Default.Equals(value, this._NumOverpowerLevelsUnlocked) == false)
                {
                    this._NumOverpowerLevelsUnlocked = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NumOverpowerLevelsUnlocked)));
                }
            }
        }

        public int? LastOverpowerChoice
        {
            get { return this._LastOverpowerChoice; }
            set
            {
                if (EqualityComparer<int?>.Default.Equals(value, this._LastOverpowerChoice) == false)
                {
                    this._LastOverpowerChoice = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LastOverpowerChoice)));
                }
            }
        }

        public string Name
        {
            get { return nameof(WillowTwoPlayerSaveGameTps); }
        }

    [TjProtoAfterDeserialization]
    private void OnDeserialization()
    {
        this._CurrencyOnHand = this._CurrencyOnHand ?? new List<int>();
        this._SkillData = this._SkillData ?? new List<SkillData>();
        this._Unknown9 = this._Unknown9 ?? new List<int>();
        this._Unknown10 = this._Unknown10 ?? new List<int>();
        this._ResourceData = this._ResourceData ?? new List<ResourceData>();
        this._ItemData = this._ItemData ?? new List<ItemData>();
        this._WeaponData = this._WeaponData ?? new List<WeaponData>();
        this._VisitedTeleporters = this._VisitedTeleporters ?? new List<string>();
        this._MissionPlaythroughs = this._MissionPlaythroughs ?? new List<MissionPlaythroughData>();
        this._UsedMarketingCodes = this._UsedMarketingCodes ?? new List<int>();
        this._MarketingCodesNeedingNotification = this._MarketingCodesNeedingNotification ?? new List<int>();
        this._DLCExpansionData = this._DLCExpansionData ?? new List<DLCExpansionData>();
        this._Unknown28 = this._Unknown28 ?? new List<string>();
        this._RegionGameStages = this._RegionGameStages ?? new List<RegionGameStageData>();
        this._WorldDiscoveryList = this._WorldDiscoveryList ?? new List<WorldDiscoveryData>();
        this._WeaponMementos = this._WeaponMementos ?? new List<WeaponMemento>();
        this._ItemMementos = this._ItemMementos ?? new List<ItemMemento>();
        this._AppliedCustomizations = this._AppliedCustomizations ?? new List<string>();
        this._BlackMarketUpgrades = this._BlackMarketUpgrades ?? new List<int>();
        this._ChallengeList = this._ChallengeList ?? new List<ChallengeData>();
        this._LevelChallengeUnlocks = this._LevelChallengeUnlocks ?? new List<int>();
        this._OneOffLevelChallengeCompletion =
            this._OneOffLevelChallengeCompletion ?? new List<OneOffLevelChallengeData>();
        this._BankSlots = this._BankSlots ?? new List<BankSlot>();
        this._LockoutList = this._LockoutList ?? new List<LockoutData>();
        this._FullyExploredAreas = this._FullyExploredAreas ?? new List<string>();
        this._Unknown47 = this._Unknown47 ?? new List<GoldenKeys>();
        this._QueuedTrainingMessages = this._QueuedTrainingMessages ?? new List<string>();
        this._PackedItemData = this._PackedItemData ?? new List<PackedItemData>();
        this._PackedWeaponData = this._PackedWeaponData ?? new List<PackedWeaponData>();
        this._ChosenVehicleCustomizations =
            this._ChosenVehicleCustomizations ?? new List<ChosenVehicleCustomization>();
        this._BodySwitches = this._BodySwitches ?? new List<BodySwitchesData>();
        this._PlayerFlags = this._PlayerFlags ?? new List<int>();
        this._DiscoveredInteractiveObjectCompassIcons =
            this._DiscoveredInteractiveObjectCompassIcons ?? new List<NameBasedObjectPath>();
    }

    private bool ShouldSerializeBodySwitches()
    {
        return this._BodySwitches != null &&
               this._BodySwitches.Count > 0;
    }

    private bool ShouldSerializePlayerFlags()
    {
        return this._PlayerFlags != null &&
               this._PlayerFlags.Count > 0;
    }

    private bool ShouldSerializeDiscoveredInteractiveObjectCompassIcons()
    {
        return this._DiscoveredInteractiveObjectCompassIcons != null &&
               this._DiscoveredInteractiveObjectCompassIcons.Count > 0;
    }

    private bool ShouldSerializeCurrencyOnHand()
    {
        return this._CurrencyOnHand != null &&
               this._CurrencyOnHand.Count > 0;
    }

    private bool ShouldSerializeSkillData()
    {
        return this._SkillData != null &&
               this._SkillData.Count > 0;
    }

    private bool ShouldSerializeUnknown9()
    {
        return this._Unknown9 != null &&
               this._Unknown9.Count > 0;
    }

    private bool ShouldSerializeUnknown10()
    {
        return this._Unknown10 != null &&
               this._Unknown10.Count > 0;
    }

    private bool ShouldSerializeResourceData()
    {
        return this._ResourceData != null &&
               this._ResourceData.Count > 0;
    }

    private bool ShouldSerializeItemData()
    {
        return this._ItemData != null &&
               this._ItemData.Count > 0;
    }

    private bool ShouldSerializeWeaponData()
    {
        return this._WeaponData != null &&
               this._WeaponData.Count > 0;
    }

    private bool ShouldSerializeVisitedTeleporters()
    {
        return this._VisitedTeleporters != null &&
               this._VisitedTeleporters.Count > 0;
    }

    private bool ShouldSerializeMissionPlaythroughs()
    {
        return this._MissionPlaythroughs != null &&
               this._MissionPlaythroughs.Count > 0;
    }

    private bool ShouldSerializeUsedMarketingCodes()
    {
        return this._UsedMarketingCodes != null &&
               this._UsedMarketingCodes.Count > 0;
    }

    private bool ShouldSerializeMarketingCodesNeedingNotification()
    {
        return this._MarketingCodesNeedingNotification != null &&
               this._MarketingCodesNeedingNotification.Count > 0;
    }

    private bool ShouldSerializeDLCExpansionData()
    {
        return this._DLCExpansionData != null &&
               this._DLCExpansionData.Count > 0;
    }

    private bool ShouldSerializeUnknown28()
    {
        return this._Unknown28 != null &&
               this._Unknown28.Count > 0;
    }

    private bool ShouldSerializeRegionGameStages()
    {
        return this._RegionGameStages != null &&
               this._RegionGameStages.Count > 0;
    }

    private bool ShouldSerializeWorldDiscoveryList()
    {
        return this._WorldDiscoveryList != null &&
               this._WorldDiscoveryList.Count > 0;
    }

    private bool ShouldSerializeWeaponMementos()
    {
        return this._WeaponMementos != null &&
               this._WeaponMementos.Count > 0;
    }

    private bool ShouldSerializeItemMementos()
    {
        return this._ItemMementos != null &&
               this._ItemMementos.Count > 0;
    }

    private bool ShouldSerializeAppliedCustomizations()
    {
        return this._AppliedCustomizations != null &&
               this._AppliedCustomizations.Count > 0;
    }

    private bool ShouldSerializeBlackMarketUpgrades()
    {
        return this._BlackMarketUpgrades != null &&
               this._BlackMarketUpgrades.Count > 0;
    }

    private bool ShouldSerializeChallengeList()
    {
        return this._ChallengeList != null &&
               this._ChallengeList.Count > 0;
    }

    private bool ShouldSerializeLevelChallengeUnlocks()
    {
        return this._LevelChallengeUnlocks != null &&
               this._LevelChallengeUnlocks.Count > 0;
    }

    private bool ShouldSerializeOneOffLevelChallengeCompletion()
    {
        return this._OneOffLevelChallengeCompletion != null &&
               this._OneOffLevelChallengeCompletion.Count > 0;
    }

    private bool ShouldSerializeBankSlots()
    {
        return this._BankSlots != null &&
               this._BankSlots.Count > 0;
    }

    private bool ShouldSerializeLockoutList()
    {
        return this._LockoutList != null &&
               this._LockoutList.Count > 0;
    }

    private bool ShouldSerializeFullyExploredAreas()
    {
        return this._FullyExploredAreas != null &&
               this._FullyExploredAreas.Count > 0;
    }

    private bool ShouldSerializeUnknown47()
    {
        return this._Unknown47 != null &&
               this._Unknown47.Count > 0;
    }

    private bool ShouldSerializeQueuedTrainingMessages()
    {
        return this._QueuedTrainingMessages != null &&
               this._QueuedTrainingMessages.Count > 0;
    }

    private bool ShouldSerializePackedItemData()
    {
        return this._PackedItemData != null &&
               this._PackedItemData.Count > 0;
    }

    private bool ShouldSerializePackedWeaponData()
    {
        return this._PackedWeaponData != null &&
               this._PackedWeaponData.Count > 0;
    }

    private bool ShouldSerializeChosenVehicleCustomizations()
    {
        return this._ChosenVehicleCustomizations != null &&
               this._ChosenVehicleCustomizations.Count > 0;
    }
    }
}
