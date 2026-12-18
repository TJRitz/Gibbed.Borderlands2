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
    public struct Color : INotifyPropertyChanged
    {
        private byte _A;
        private byte _R;
        private byte _G;
        private byte _B;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, IsRequired = true)]
        public byte A
        {
            get { return this._A; }
            set
            {
                if (EqualityComparer<byte>.Default.Equals(value, this._A) == false)
                {
                    this._A = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(A)));
                }
            }
        }

        [TjProtoMember(2, IsRequired = true)]
        public byte R
        {
            get { return this._R; }
            set
            {
                if (EqualityComparer<byte>.Default.Equals(value, this._R) == false)
                {
                    this._R = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(R)));
                }
            }
        }

        [TjProtoMember(3, IsRequired = true)]
        public byte G
        {
            get { return this._G; }
            set
            {
                if (EqualityComparer<byte>.Default.Equals(value, this._G) == false)
                {
                    this._G = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(G)));
                }
            }
        }

        [TjProtoMember(4, IsRequired = true)]
        public byte B
        {
            get { return this._B; }
            set
            {
                if (EqualityComparer<byte>.Default.Equals(value, this._B) == false)
                {
                    this._B = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(B)));
                }
            }
        }

    public override bool Equals(object obj)
    {
        if (obj == null || obj.GetType() != this.GetType())
        {
            return false;
        }

        return (Color)obj == this;
    }

    public static bool operator ==(Color a, Color b)
    {
        return a._A == b._A &&
               a._R == b._R &&
               a._G == b._G &&
               a._B == b._B;
    }

    public static bool operator !=(Color a, Color b)
    {
        return a._A != b._A ||
               a._R != b._R ||
               a._G != b._G ||
               a._B != b._B;
    }

    public override int GetHashCode()
    {
        int hash = 37;
        hash = hash * 23 + this._A.GetHashCode();
        hash = hash * 23 + this._R.GetHashCode();
        hash = hash * 23 + this._G.GetHashCode();
        hash = hash * 23 + this._B.GetHashCode();
        return hash;
    }
    }
}
