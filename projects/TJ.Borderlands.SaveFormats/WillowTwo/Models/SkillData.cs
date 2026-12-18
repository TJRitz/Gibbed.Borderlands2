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
    public class SkillData : INotifyPropertyChanged
    {
        private string _Skill;
        private int _Grade;
        private int _GradePoints;
        private int _EquippedSlotIndex;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string Skill
        {
            get { return this._Skill; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Skill) == false)
                {
                    this._Skill = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Skill)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public int Grade
        {
            get { return this._Grade; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Grade) == false)
                {
                    this._Grade = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Grade)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public int GradePoints
        {
            get { return this._GradePoints; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._GradePoints) == false)
                {
                    this._GradePoints = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(GradePoints)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public int EquippedSlotIndex
        {
            get { return this._EquippedSlotIndex; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._EquippedSlotIndex) == false)
                {
                    this._EquippedSlotIndex = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(EquippedSlotIndex)));
                }
            }
        }

    public override string ToString()
    {
        return this.Skill ?? base.ToString();
    }
    }
}
