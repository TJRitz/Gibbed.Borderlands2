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
    public class WeaponData : INotifyPropertyChanged
    {
        private string _Balance;
        private string _Manufacturer;
        private string _Type;
        private string _BodyPart;
        private string _GripPart;
        private string _BarrelPart;
        private string _SightPart;
        private string _StockPart;
        private string _Unknown9;
        private string _Unknown10;
        private string _Unknown11;
        private string _Unknown12;
        private string _MaterialPart;
        private string _PrefixPart;
        private string _TitlePart;
        private int _Unknown16;
        private int _ManufacturerGradeIndex;
        private QuickWeaponSlot _QuickSlot;
        private PlayerMark _Mark;
        private string _ElementalPart;
        private string _Accessory1Part;
        private string _Accessory2Part;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string Balance
        {
            get { return this._Balance; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Balance) == false)
                {
                    this._Balance = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Balance)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public string Manufacturer
        {
            get { return this._Manufacturer; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Manufacturer) == false)
                {
                    this._Manufacturer = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Manufacturer)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public string Type
        {
            get { return this._Type; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Type) == false)
                {
                    this._Type = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Type)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public string BodyPart
        {
            get { return this._BodyPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._BodyPart) == false)
                {
                    this._BodyPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BodyPart)));
                }
            }
        }

        [TjProtoMember(5, IsRequired = true)]
        public string GripPart
        {
            get { return this._GripPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._GripPart) == false)
                {
                    this._GripPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(GripPart)));
                }
            }
        }

        [TjProtoMember(6, IsRequired = true)]
        public string BarrelPart
        {
            get { return this._BarrelPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._BarrelPart) == false)
                {
                    this._BarrelPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BarrelPart)));
                }
            }
        }

        [TjProtoMember(7, IsRequired = true)]
        public string SightPart
        {
            get { return this._SightPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._SightPart) == false)
                {
                    this._SightPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SightPart)));
                }
            }
        }

        [TjProtoMember(8, IsRequired = true)]
        public string StockPart
        {
            get { return this._StockPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._StockPart) == false)
                {
                    this._StockPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StockPart)));
                }
            }
        }

        [TjProtoMember(9, IsRequired = true)]
        public string Unknown9
        {
            get { return this._Unknown9; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown9) == false)
                {
                    this._Unknown9 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown9)));
                }
            }
        }

        [TjProtoMember(10, IsRequired = true)]
        public string Unknown10
        {
            get { return this._Unknown10; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown10) == false)
                {
                    this._Unknown10 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown10)));
                }
            }
        }

        [TjProtoMember(11, IsRequired = true)]
        public string Unknown11
        {
            get { return this._Unknown11; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown11) == false)
                {
                    this._Unknown11 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown11)));
                }
            }
        }

        [TjProtoMember(12, IsRequired = true)]
        public string Unknown12
        {
            get { return this._Unknown12; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown12) == false)
                {
                    this._Unknown12 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown12)));
                }
            }
        }

        [TjProtoMember(13, IsRequired = true)]
        public string MaterialPart
        {
            get { return this._MaterialPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._MaterialPart) == false)
                {
                    this._MaterialPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MaterialPart)));
                }
            }
        }

        [TjProtoMember(14, IsRequired = true)]
        public string PrefixPart
        {
            get { return this._PrefixPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._PrefixPart) == false)
                {
                    this._PrefixPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PrefixPart)));
                }
            }
        }

        [TjProtoMember(15, IsRequired = true)]
        public string TitlePart
        {
            get { return this._TitlePart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._TitlePart) == false)
                {
                    this._TitlePart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TitlePart)));
                }
            }
        }

        [TjProtoMember(16, IsRequired = true)]
        public int Unknown16
        {
            get { return this._Unknown16; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Unknown16) == false)
                {
                    this._Unknown16 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown16)));
                }
            }
        }

        [TjProtoMember(17, IsRequired = true)]
        public int ManufacturerGradeIndex
        {
            get { return this._ManufacturerGradeIndex; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._ManufacturerGradeIndex) == false)
                {
                    this._ManufacturerGradeIndex = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ManufacturerGradeIndex)));
                }
            }
        }

        [TjProtoMember(18, IsRequired = true)]
        public QuickWeaponSlot QuickSlot
        {
            get { return this._QuickSlot; }
            set
            {
                if (EqualityComparer<QuickWeaponSlot>.Default.Equals(value, this._QuickSlot) == false)
                {
                    this._QuickSlot = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(QuickSlot)));
                }
            }
        }

        [TjProtoMember(19, IsRequired = true)]
        public PlayerMark Mark
        {
            get { return this._Mark; }
            set
            {
                if (EqualityComparer<PlayerMark>.Default.Equals(value, this._Mark) == false)
                {
                    this._Mark = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Mark)));
                }
            }
        }

        [TjProtoMember(20, IsRequired = true)]
        public string ElementalPart
        {
            get { return this._ElementalPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._ElementalPart) == false)
                {
                    this._ElementalPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ElementalPart)));
                }
            }
        }

        [TjProtoMember(21, IsRequired = true)]
        public string Accessory1Part
        {
            get { return this._Accessory1Part; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Accessory1Part) == false)
                {
                    this._Accessory1Part = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Accessory1Part)));
                }
            }
        }

        [TjProtoMember(22, IsRequired = true)]
        public string Accessory2Part
        {
            get { return this._Accessory2Part; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Accessory2Part) == false)
                {
                    this._Accessory2Part = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Accessory2Part)));
                }
            }
        }
    }
}
