/* TJ.Borderlands.SaveFormats — TJ's own Borderlands save engine.
 * Written clean-room from the format spec and sample save bytes.
 */
using System;
using System.IO;

namespace TJ.Borderlands.SaveFormats
{
    /// <summary>LSB-first bit reader for packed item serials.</summary>
    public sealed class TjBitReader
    {
        private readonly byte[] _Buffer;
        public int Length { get; private set; }
        public int Position { get; set; }
        public TjBitReader(byte[] buffer) : this(buffer,0,buffer==null?0:buffer.Length) {}
        public TjBitReader(byte[] buffer,int offset,int length)
        {
            if(buffer==null) throw new ArgumentNullException(nameof(buffer));
            if(offset<0||offset>buffer.Length) throw new ArgumentOutOfRangeException(nameof(offset));
            if(length<0||offset+length<0||offset+length>buffer.Length) throw new ArgumentOutOfRangeException(nameof(length));
            _Buffer=new byte[length]; Array.Copy(buffer,offset,_Buffer,0,length);
            Length=length*8; Position=0;
        }
        public short ReadInt16(int bits){Check(bits,16);return (short)ReadUInt32(bits);}
        public ushort ReadUInt16(int bits){Check(bits,16);return (ushort)ReadUInt32(bits);}
        public int ReadInt32(int bits){return (int)ReadUInt32(bits);}
        public uint ReadUInt32(int bits)
        {
            Check(bits,32); uint result=0; int shift=0;
            while(bits>0){
                if(Position>=Length) throw new EndOfStreamException();
                int offset=Position%8; int take=Math.Min(8-offset,bits);
                uint mask=(1u<<take)-1;
                result|=(((uint)_Buffer[Position>>3]>>offset)&mask)<<shift;
                bits-=take; shift+=take; Position+=take;
            }
            return result;
        }
        public long ReadInt64(int bits){return (long)ReadUInt64(bits);}
        public ulong ReadUInt64(int bits)
        {
            Check(bits,64); if(bits<=32) return ReadUInt32(bits);
            ulong result=0; int shift=0;
            while(bits>0){
                if(Position>=Length) throw new EndOfStreamException();
                int offset=Position%8; int take=Math.Min(8-offset,bits);
                ulong mask=(1ul<<take)-1;
                result|=(((ulong)_Buffer[Position>>3]>>offset)&mask)<<shift;
                bits-=take; shift+=take; Position+=take;
            }
            return result;
        }
        public bool ReadBoolean(){return ReadUInt32(1)!=0;}
        private static void Check(int bits,int max){if(bits<0||bits>max)throw new ArgumentOutOfRangeException(nameof(bits));}
    }

    /// <summary>LSB-first bit writer. Fresh bytes start at 0xFF,
    /// matching packed-serial padding: unwritten trailing bits
    /// read back as ones, exactly as existing serials carry.</summary>
    public sealed class TjBitWriter
    {
        private byte[] _Buffer=new byte[0];
        public int AllocatedLength{get{return _Buffer.Length*8;}}
        public int Position{get;set;}
        public byte[] GetBuffer(){int n=(Position+7)>>3;var b=new byte[n];Array.Copy(_Buffer,b,n);return b;}
        private void Ensure(int bitPosition){
            if(bitPosition<AllocatedLength)return;
            int old=_Buffer.Length; int size=Math.Max(128,old+128);
            Array.Resize(ref _Buffer,size);
            for(int i=old;i<size;i++)_Buffer[i]=0xFF;
        }
        public void WriteInt16(short v,int bits){Check(bits,16);WriteUInt32((uint)v,bits);}
        public void WriteUInt16(ushort v,int bits){Check(bits,16);WriteUInt32(v,bits);}
        public void WriteInt32(int v,int bits){WriteUInt32((uint)v,bits);}
        public void WriteUInt32(uint value,int bits)
        {
            Check(bits,32);
            while(bits>0){
                Ensure(Position); int offset=Position%8; int take=Math.Min(8-offset,bits);
                uint mask=(1u<<take)-1;
                _Buffer[Position>>3]=(byte)((_Buffer[Position>>3]&~(mask<<offset))|((value&mask)<<offset));
                bits-=take; value>>=take; Position+=take;
            }
        }
        public void WriteInt64(long v,int bits){WriteUInt64((ulong)v,bits);}
        public void WriteUInt64(ulong value,int bits)
        {
            Check(bits,64);
            while(bits>0){
                Ensure(Position); int offset=Position%8; int take=Math.Min(8-offset,bits);
                ulong mask=(1ul<<take)-1;
                _Buffer[Position>>3]=(byte)((_Buffer[Position>>3]&~(mask<<offset))|((value&mask)<<offset));
                bits-=take; value>>=take; Position+=take;
            }
        }
        public void WriteBoolean(bool v){WriteUInt32(v?1u:0u,1);}
        private static void Check(int bits,int max){if(bits<0||bits>max)throw new ArgumentOutOfRangeException(nameof(bits));}
    }
}
