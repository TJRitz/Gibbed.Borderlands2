# Pure-Python LZO1X decompressor, ported from TJ's SaveFormats
# Lzo1x.cs (Terry's own engine code).
def decompress(data, expected):
    out=bytearray(); ip=0; t=0
    def nxt():
        nonlocal ip
        b=data[ip]; ip+=1; return b
    def literals(n):
        nonlocal ip
        out.extend(data[ip:ip+n]); ip+=n
    def match(mpos,length):
        for _ in range(length): out.append(out[mpos]); mpos+=1
    if data[ip]>17:
        t=data[ip]-17; ip+=1
        if t<4: state=3
        else: literals(t); state=1
    else: state=0
    while True:
        if state==0:
            t=nxt()
            if t>=16: state=2; continue
            if t==0:
                while True:
                    b=nxt()
                    if b: t+=15+b; break
                    t+=255
            literals(t+3); state=1; continue
        if state==1:
            t=nxt()
            if t>=16: state=2; continue
            mpos=len(out)-(1+0x800)-(t>>2)-(nxt()<<2); match(mpos,3); state=4; continue
        if state==3:
            literals(t); t=nxt(); state=2; continue
        if state==4:
            t=data[ip-2]&3; state=0 if t==0 else 3; continue
        if t>=64:
            mpos=len(out)-1-((t>>2)&7)-(nxt()<<3); match(mpos,(t>>5)-1+2)
        elif t>=32:
            tt=t&31
            if tt==0:
                while True:
                    b=nxt()
                    if b: tt+=31+b; break
                    tt+=255
            b0=nxt(); b1=nxt(); match(len(out)-1-(b0>>2)-(b1<<6),tt+2)
        elif t>=16:
            tt=t&7
            if tt==0:
                while True:
                    b=nxt()
                    if b: tt+=7+b; break
                    tt+=255
            b0=nxt(); b1=nxt(); off=((t&8)<<11)+(b0>>2)+(b1<<6)
            if off==0:
                assert len(out)==expected,(len(out),expected)
                return bytes(out)
            match(len(out)-0x4000-off,tt+2)
        else:
            match(len(out)-1-(t>>2)-(nxt()<<2),2)
        state=4
