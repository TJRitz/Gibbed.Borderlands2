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
    public class WeaponMemento : INotifyPropertyChanged
    {
        private string _Unknown1;
        private string _Unknown2;
        private string _Unknown3;
        private int _Unknown4;
        private string _Unknown5;
        private string _Unknown6;
        private string _Unknown7;
        private string _Unknown8;
        private string _Unknown9;
        private string _Unknown10;
        private string _Unknown11;
        private string _Unknown12;
        private string _Unknown13;
        private string _Unknown14;
        private string _Unknown15;
        private string _Unknown16;
        private int _Unknown17;
        private int _Unknown18;
        private bool _Unknown19;
        private bool _Unknown20;
        private int _Unknown21;
        private string _Unknown22;
        private string _Unknown23;
        private string _Unknown24;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public string Unknown1
        {
            get { return this._Unknown1; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown1) == false)
                {
                    this._Unknown1 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown1)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public string Unknown2
        {
            get { return this._Unknown2; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown2) == false)
                {
                    this._Unknown2 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown2)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public string Unknown3
        {
            get { return this._Unknown3; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown3) == false)
                {
                    this._Unknown3 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown3)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public int Unknown4
        {
            get { return this._Unknown4; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Unknown4) == false)
                {
                    this._Unknown4 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown4)));
                }
            }
        }

        [TjProtoMember(5, IsRequired = true)]
        public string Unknown5
        {
            get { return this._Unknown5; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown5) == false)
                {
                    this._Unknown5 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown5)));
                }
            }
        }

        [TjProtoMember(6, IsRequired = true)]
        public string Unknown6
        {
            get { return this._Unknown6; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown6) == false)
                {
                    this._Unknown6 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown6)));
                }
            }
        }

        [TjProtoMember(7, IsRequired = true)]
        public string Unknown7
        {
            get { return this._Unknown7; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown7) == false)
                {
                    this._Unknown7 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown7)));
                }
            }
        }

        [TjProtoMember(8, IsRequired = true)]
        public string Unknown8
        {
            get { return this._Unknown8; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown8) == false)
                {
                    this._Unknown8 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown8)));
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
        public string Unknown13
        {
            get { return this._Unknown13; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown13) == false)
                {
                    this._Unknown13 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown13)));
                }
            }
        }

        [TjProtoMember(14, IsRequired = true)]
        public string Unknown14
        {
            get { return this._Unknown14; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown14) == false)
                {
                    this._Unknown14 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown14)));
                }
            }
        }

        [TjProtoMember(15, IsRequired = true)]
        public string Unknown15
        {
            get { return this._Unknown15; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown15) == false)
                {
                    this._Unknown15 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown15)));
                }
            }
        }

        [TjProtoMember(16, IsRequired = true)]
        public string Unknown16
        {
            get { return this._Unknown16; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown16) == false)
                {
                    this._Unknown16 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown16)));
                }
            }
        }

        [TjProtoMember(17, IsRequired = true)]
        public int Unknown17
        {
            get { return this._Unknown17; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Unknown17) == false)
                {
                    this._Unknown17 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown17)));
                }
            }
        }

        [TjProtoMember(18, IsRequired = true)]
        public int Unknown18
        {
            get { return this._Unknown18; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Unknown18) == false)
                {
                    this._Unknown18 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown18)));
                }
            }
        }

        [TjProtoMember(19, IsRequired = true)]
        public bool Unknown19
        {
            get { return this._Unknown19; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._Unknown19) == false)
                {
                    this._Unknown19 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown19)));
                }
            }
        }

        [TjProtoMember(20, IsRequired = true)]
        public bool Unknown20
        {
            get { return this._Unknown20; }
            set
            {
                if (EqualityComparer<bool>.Default.Equals(value, this._Unknown20) == false)
                {
                    this._Unknown20 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown20)));
                }
            }
        }

        [TjProtoMember(21, IsRequired = true)]
        public int Unknown21
        {
            get { return this._Unknown21; }
            set
            {
                if (EqualityComparer<int>.Default.Equals(value, this._Unknown21) == false)
                {
                    this._Unknown21 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown21)));
                }
            }
        }

        [TjProtoMember(22, IsRequired = true)]
        public string Unknown22
        {
            get { return this._Unknown22; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown22) == false)
                {
                    this._Unknown22 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown22)));
                }
            }
        }

        [TjProtoMember(23, IsRequired = true)]
        public string Unknown23
        {
            get { return this._Unknown23; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown23) == false)
                {
                    this._Unknown23 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown23)));
                }
            }
        }

        [TjProtoMember(24, IsRequired = true)]
        public string Unknown24
        {
            get { return this._Unknown24; }
            set
            {
                if (EqualityComparer<string>.Default.Equals(value, this._Unknown24) == false)
                {
                    this._Unknown24 = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Unknown24)));
                }
            }
        }
    }
}
