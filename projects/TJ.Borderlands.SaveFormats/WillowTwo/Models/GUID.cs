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
    public struct Guid : INotifyPropertyChanged
    {
        private uint _A;
        private uint _B;
        private uint _C;
        private uint _D;

        public event PropertyChangedEventHandler PropertyChanged;

        [TjProtoMember(1, DataFormat = TjDataFormat.FixedSize, IsRequired = true)]
        public uint A
        {
            get { return this._A; }
            set
            {
                if (EqualityComparer<uint>.Default.Equals(value, this._A) == false)
                {
                    this._A = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(A)));
                }
            }
        }

        [TjProtoMember(2, DataFormat = TjDataFormat.FixedSize, IsRequired = true)]
        public uint B
        {
            get { return this._B; }
            set
            {
                if (EqualityComparer<uint>.Default.Equals(value, this._B) == false)
                {
                    this._B = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(B)));
                }
            }
        }

        [TjProtoMember(3, DataFormat = TjDataFormat.FixedSize, IsRequired = true)]
        public uint C
        {
            get { return this._C; }
            set
            {
                if (EqualityComparer<uint>.Default.Equals(value, this._C) == false)
                {
                    this._C = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(C)));
                }
            }
        }

        [TjProtoMember(4, DataFormat = TjDataFormat.FixedSize, IsRequired = true)]
        public uint D
        {
            get { return this._D; }
            set
            {
                if (EqualityComparer<uint>.Default.Equals(value, this._D) == false)
                {
                    this._D = value;
                    this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(D)));
                }
            }
        }

    public override bool Equals(object obj)
    {
        if (obj == null || obj.GetType() != this.GetType())
        {
            return false;
        }

        return (Guid)obj == this;
    }

    public static bool operator ==(Guid a, Guid b)
    {
        return a._A == b._A &&
               a._B == b._B &&
               a._C == b._C &&
               a._D == b._D;
    }

    public static bool operator !=(Guid a, Guid b)
    {
        return a._A != b._A ||
               a._B != b._B ||
               a._C != b._C ||
               a._D != b._D;
    }

    public override int GetHashCode()
    {
        int hash = 37;
        hash = hash * 23 + this._A.GetHashCode();
        hash = hash * 23 + this._B.GetHashCode();
        hash = hash * 23 + this._C.GetHashCode();
        hash = hash * 23 + this._D.GetHashCode();
        return hash;
    }

    public static explicit operator Guid(System.Guid guid)
    {
        var bytes = guid.ToByteArray();

        return new Guid()
        {
            A = BitConverter.ToUInt32(bytes, 0),
            B = BitConverter.ToUInt32(bytes, 4),
            C = BitConverter.ToUInt32(bytes, 8),
            D = BitConverter.ToUInt32(bytes, 12),
        };
    }

    public static explicit operator System.Guid(Guid guid)
    {
        var a = BitConverter.GetBytes(guid.A);
        var b = BitConverter.GetBytes(guid.B);
        var c = BitConverter.GetBytes(guid.C);
        var d = BitConverter.GetBytes(guid.D);

        var bytes = new byte[16];
        Array.Copy(a, 0, bytes, 0, 4);
        Array.Copy(b, 0, bytes, 4, 4);
        Array.Copy(c, 0, bytes, 8, 4);
        Array.Copy(d, 0, bytes, 12, 4);
        return new System.Guid(bytes);
    }
    }
}
