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
    public class PendingMissionRewards : INotifyPropertyChanged
    {
        private string _Mission;
        private List<WeaponData> _WeaponRewards = new List<WeaponData>();
        private List<ItemData> _ItemRewards = new List<ItemData>();
        private List<PackedWeaponDataOptional> _PackedWeaponRewards = new List<PackedWeaponDataOptional>();
        private List<PackedItemDataOptional> _PackedItemRewards = new List<PackedItemDataOptional>();
        private bool _IsFromDLC;
        private int _DLCPackageId;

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

        [TjProtoMember(2, IsRequired = false)]
        public List<WeaponData> WeaponRewards
        {
            get { return this._WeaponRewards; }
            set
            {
                if (EqualityComparer<List<WeaponData>>.Default.Equals(value, this._WeaponRewards) == false)
                {
                    this._WeaponRewards = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(WeaponRewards)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = false)]
        public List<ItemData> ItemRewards
        {
            get { return this._ItemRewards; }
            set
            {
                if (EqualityComparer<List<ItemData>>.Default.Equals(value, this._ItemRewards) == false)
                {
                    this._ItemRewards = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ItemRewards)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public List<PackedWeaponDataOptional> PackedWeaponRewards
        {
            get { return this._PackedWeaponRewards; }
            set
            {
                if (EqualityComparer<List<PackedWeaponDataOptional>>.Default.Equals(value, this._PackedWeaponRewards) == false)
                {
                    this._PackedWeaponRewards = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PackedWeaponRewards)));
                }
            }
        }

        [TjProtoMember(5, IsRequired = true)]
        public List<PackedItemDataOptional> PackedItemRewards
        {
            get { return this._PackedItemRewards; }
            set
            {
                if (EqualityComparer<List<PackedItemDataOptional>>.Default.Equals(value, this._PackedItemRewards) == false)
                {
                    this._PackedItemRewards = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PackedItemRewards)));
                }
            }
        }

        [TjProtoMember(6, IsRequired = true)]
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

        [TjProtoMember(7, IsRequired = true)]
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

    [TjProtoAfterDeserialization]
    private void OnDeserialization()
    {
        this._WeaponRewards = this._WeaponRewards ?? new List<WeaponData>();
        this._ItemRewards = this._ItemRewards ?? new List<ItemData>();
        this._PackedWeaponRewards = this._PackedWeaponRewards ?? new List<PackedWeaponDataOptional>();
        this._PackedItemRewards = this._PackedItemRewards ?? new List<PackedItemDataOptional>();
    }

    private bool ShouldSerializeWeaponRewards()
    {
        return this._WeaponRewards != null &&
               this._WeaponRewards.Count > 0;
    }

    private bool ShouldSerializeItemRewards()
    {
        return this._ItemRewards != null &&
               this._ItemRewards.Count > 0;
    }

    private bool ShouldSerializePackedWeaponRewards()
    {
        return this._PackedWeaponRewards != null &&
               this._PackedWeaponRewards.Count > 0;
    }

    private bool ShouldSerializePackedItemRewards()
    {
        return this._PackedItemRewards != null &&
               this._PackedItemRewards.Count > 0;
    }
    }
}
