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
    public class ItemData : INotifyPropertyChanged
    {
        private string _Balance;
        private string _Type;
        private string _AlphaPart;
        private string _BetaPart;
        private string _GammaPart;
        private string _DeltaPart;
        private string _EpsilonPart;
        private string _ZetaPart;
        private string _EtaPart;
        private string _ThetaPart;
        private string _MaterialPart;
        private string _Manufacturer;
        private string _PrefixPart;
        private string _TitlePart;
        private int _Quantity;
        private int _ManufacturerGradeIndex;
        private bool _Equipped;
        private PlayerMark _Mark;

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

        [TjProtoMember(3, IsRequired = true)]
        public string AlphaPart
        {
            get { return this._AlphaPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._AlphaPart) == false)
                {
                    this._AlphaPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AlphaPart)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public string BetaPart
        {
            get { return this._BetaPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._BetaPart) == false)
                {
                    this._BetaPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BetaPart)));
                }
            }
        }

        [TjProtoMember(5, IsRequired = true)]
        public string GammaPart
        {
            get { return this._GammaPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._GammaPart) == false)
                {
                    this._GammaPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(GammaPart)));
                }
            }
        }

        [TjProtoMember(6, IsRequired = true)]
        public string DeltaPart
        {
            get { return this._DeltaPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._DeltaPart) == false)
                {
                    this._DeltaPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DeltaPart)));
                }
            }
        }

        [TjProtoMember(7, IsRequired = true)]
        public string EpsilonPart
        {
            get { return this._EpsilonPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._EpsilonPart) == false)
                {
                    this._EpsilonPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(EpsilonPart)));
                }
            }
        }

        [TjProtoMember(8, IsRequired = true)]
        public string ZetaPart
        {
            get { return this._ZetaPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._ZetaPart) == false)
                {
                    this._ZetaPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ZetaPart)));
                }
            }
        }

        [TjProtoMember(9, IsRequired = true)]
        public string EtaPart
        {
            get { return this._EtaPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._EtaPart) == false)
                {
                    this._EtaPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(EtaPart)));
                }
            }
        }

        [TjProtoMember(10, IsRequired = true)]
        public string ThetaPart
        {
            get { return this._ThetaPart; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._ThetaPart) == false)
                {
                    this._ThetaPart = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ThetaPart)));
                }
            }
        }

        [TjProtoMember(11, IsRequired = true)]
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

        [TjProtoMember(12, IsRequired = true)]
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

        [TjProtoMember(13, IsRequired = true)]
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

        [TjProtoMember(14, IsRequired = true)]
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

        [TjProtoMember(15, IsRequired = true)]
        public int Quantity
        {
            get { return this._Quantity; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Quantity) == false)
                {
                    this._Quantity = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Quantity)));
                }
            }
        }

        [TjProtoMember(16, IsRequired = true)]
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

        [TjProtoMember(17, IsRequired = true)]
        public bool Equipped
        {
            get { return this._Equipped; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._Equipped) == false)
                {
                    this._Equipped = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Equipped)));
                }
            }
        }

        [TjProtoMember(18, IsRequired = true)]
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
    }
}
