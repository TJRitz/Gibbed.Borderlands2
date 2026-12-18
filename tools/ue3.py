"""TJ UE3 package decompression + table/property parsing.

Used by tools/dump_bl2_gameinfo.py to regenerate the GameInfo
JSON from Terry's own installed Borderlands 2 packages. LZO
decompression is TJ's own tj_lzo.py, ported from TJ's
SaveFormats Lzo1x.cs. Game packages themselves never enter
the repository; only extracted structural JSON ships.
"""
import struct, os, sys
import tj_lzo as _tj
class _Lzo:
    @staticmethod
    def decompress(data, header, expected):
        return _tj.decompress(data, expected)
lzo=_Lzo()

TAG = 0x9E2A83C1

def decompress_package(path):
    d = open(path, 'rb').read()
    tag, ver = struct.unpack_from('<Ii', d, 0)
    assert tag == TAG, f"{path}: bad tag {tag:08X}"
    if ver == 0x00020000:
        # Gearbox seek-free custom header: @8 compressedSize, @12 totalUncompressed, @16 chunk pairs
        csize_total, total = struct.unpack_from('<ii', d, 8)
        nchunks = (total + 131071) // 131072
        pairs = [struct.unpack_from('<ii', d, 16 + 8 * i) for i in range(nchunks)]
        start = 16 + 8 * nchunks
        assert start == len(d) - csize_total, (start, len(d) - csize_total)
        out = bytearray()
        off = start
        for cs, us in pairs:
            if cs == us:
                out += d[off:off + cs]
            else:
                out += lzo.decompress(d[off:off + cs], False, us)
            off += cs
        assert len(out) == total, (len(out), total)
        return bytes(out)
    # standard summary
    s = parse_summary(d)
    if not s['compression_flags']:
        return d
    total = max(c[0] + c[1] for c in s['chunks'])
    out = bytearray(total)
    first_uoff = s['chunks'][0][0]
    out[:first_uoff] = d[:first_uoff]
    for uoff, usize, coff, csize in s['chunks']:
        magic, bsize, cs2, us2 = struct.unpack_from('<4I', d, coff)
        assert magic == TAG, hex(magic)
        nblocks = (usize + bsize - 1) // bsize
        blocks = [struct.unpack_from('<II', d, coff + 16 + 8 * i) for i in range(nblocks)]
        boff = coff + 16 + 8 * nblocks
        pos = uoff
        for bcs, bus in blocks:
            if bcs == bus:
                out[pos:pos + bus] = d[boff:boff + bcs]
            else:
                out[pos:pos + bus] = lzo.decompress(d[boff:boff + bcs], False, bus)
            boff += bcs; pos += bus
        assert pos == uoff + usize
    return bytes(out)

class Reader:
    def __init__(self, d, off=0):
        self.d = d; self.off = off
    def i32(self):
        v = struct.unpack_from('<i', self.d, self.off)[0]; self.off += 4; return v
    def u32(self):
        v = struct.unpack_from('<I', self.d, self.off)[0]; self.off += 4; return v
    def fstr(self):
        n = self.i32()
        if n > 0:
            s = self.d[self.off:self.off + n].decode('latin1'); self.off += n
        elif n < 0:
            s = self.d[self.off:self.off - n * 2].decode('utf-16-le'); self.off += -n * 2
        else:
            s = ''
        return s.rstrip('\x00')

def parse_summary(d):
    r = Reader(d)
    tag = r.u32(); assert tag == TAG
    ver = r.i32()
    s = {'version': ver & 0xffff, 'licensee': ver >> 16, 'header_size': r.i32(),
         'folder': r.fstr(), 'flags': r.u32()}
    s['name_count'] = r.i32(); s['name_offset'] = r.i32()
    s['export_count'] = r.i32(); s['export_offset'] = r.i32()
    s['import_count'] = r.i32(); s['import_offset'] = r.i32()
    s['depends_offset'] = r.i32()
    if s['version'] >= 603:
        s['import_export_guids_offset'] = r.i32()
        s['import_guids_count'] = r.i32(); s['export_guids_count'] = r.i32()
        s['thumbnail_offset'] = r.i32()
    s['guid'] = d[r.off:r.off + 16].hex(); r.off += 16
    gen = r.i32(); s['generations'] = []
    for _ in range(gen):
        ec = r.i32(); nc = r.i32(); noc = r.i32() if s['version'] >= 322 else 0
        s['generations'].append((ec, nc, noc))
    if s['version'] >= 245:
        s['engine_version'] = r.i32()
    if s['version'] >= 277:
        s['cooker_version'] = r.i32()
    s['compression_flags'] = r.u32()
    cc = r.i32(); s['chunks'] = []
    for _ in range(cc):
        s['chunks'].append((r.i32(), r.i32(), r.i32(), r.i32()))
    s['summary_end'] = r.off
    return s

class Package:
    def __init__(self, path):
        self.path = path
        self.data = decompress_package(path)
        self.summary = parse_summary(self.data)
        self._parse_names()
        self._parse_imports()
        self._parse_exports()

    def _parse_names(self):
        d = self.data; s = self.summary
        off = s['name_offset']; self.names = []
        # name entry: FString + hashes (8 bytes BL2/TPS; 4 or 8 BL1). Detect by validation.
        for hashbytes in (8, 4, 0):
            try:
                names = []; o = off
                for _ in range(s['name_count']):
                    r = Reader(d, o); nm = r.fstr(); o = r.off + hashbytes
                    names.append(nm)
                # validate: next section starts at import_offset or export_offset region
                self.names = names; self.name_hashbytes = hashbytes
                if o <= len(d):
                    # check plausibility: names are printable-ish
                    if all(0 < len(n) < 512 for n in names[:50]):
                        break
            except Exception:
                continue
        assert len(self.names) == s['name_count'], f"{self.path} names {len(self.names)}"

    def fname_at(self, off):
        idx, num = struct.unpack_from('<ii', self.data, off)
        return self.dname((idx, num)), off + 8

    def dname(self, nm):
        idx, num = nm
        base = self.names[idx] if 0 <= idx < len(self.names) else f"#{idx}"
        return base + (('_' + str(num - 1)) if num > 0 else '')

    def _parse_imports(self):
        d = self.data; s = self.summary
        self.imports = []
        for i in range(s['import_count']):
            off = s['import_offset'] + 28 * i
            pkg = struct.unpack_from('<ii', d, off)
            cls = struct.unpack_from('<ii', d, off + 8)
            outer = struct.unpack_from('<i', d, off + 16)[0]
            name = struct.unpack_from('<ii', d, off + 20)
            self.imports.append((pkg, cls, outer, name))

    def _parse_exports(self):
        d = self.data; s = self.summary
        self.exports = []
        off = s['export_offset']
        for i in range(s['export_count']):
            cls, sup, outer = struct.unpack_from('<iii', d, off)
            name = struct.unpack_from('<ii', d, off + 12)
            arch = struct.unpack_from('<i', d, off + 20)[0]
            flags = struct.unpack_from('<Q', d, off + 24)[0]
            size, soff = struct.unpack_from('<ii', d, off + 32)
            eflags = struct.unpack_from('<I', d, off + 40)[0]
            o = off + 44
            noc_count = struct.unpack_from('<i', d, o)[0]; o += 4 + 4 * noc_count
            guid = d[o:o + 16].hex(); o += 16
            pkgflags = struct.unpack_from('<I', d, o)[0]; o += 4
            self.exports.append({'class': cls, 'super': sup, 'outer': outer, 'name': name,
                                 'archetype': arch, 'flags': flags, 'size': size, 'offset': soff,
                                 'export_flags': eflags, 'guid': guid, 'pkg_flags': pkgflags})
            off = o
        self.exports_end = off

    def objname(self, ref):
        if ref > 0: return self.dname(self.exports[ref - 1]['name'])
        if ref < 0: return self.dname(self.imports[-ref - 1][3])
        return "None"

    def classname(self, ref):
        # ref is an export index (1-based) whose class path we want.
        if ref > 0: return self.fullpath(self.exports[ref - 1]['class'])
        return "None"

    def fullpath(self, ref):
        parts = []
        seen = 0
        while ref != 0 and seen < 32:
            seen += 1
            if ref > 0:
                e = self.exports[ref - 1]; parts.append(self.dname(e['name'])); ref = e['outer']
            else:
                im = self.imports[-ref - 1]; parts.append(self.dname(im[3])); ref = im[2]
        return '.'.join(reversed(parts))

    # ---- tagged property parsing ----
    NATIVE = {'Vector', 'Rotator', 'Color', 'LinearColor', 'Guid', 'Vector2D', 'Plane', 'Matrix', 'Box',
              'IntPoint', 'Vector4', 'Quat', 'TwoVectors', 'InterpCurveFloat', 'InterpCurveVector',
              'InterpCurveColor', 'InterpCurveVector2D', 'InterpCurveQuat', 'InterpCurveTwoVectors',
              'InterpCurveLinearColor', 'InterpCurvePointFloat', 'InterpCurvePointVector',
              'InterpCurvePointColor', 'InterpCurvePointVector2D', 'InterpCurvePointQuat',
              'InterpCurvePointTwoVectors', 'InterpCurvePointLinearColor'}

    def parse_props(self, off, end):
        props = {}
        d = self.data
        while off < end:
            name, off = self.fname_at(off)
            if name == 'None':
                break
            tname, off = self.fname_at(off)
            size, arr = struct.unpack_from('<ii', d, off); off += 8
            if tname == 'StructProperty':
                sname, off = self.fname_at(off)
                if sname in self.NATIVE:
                    props[name] = ('native', sname, size)
                else:
                    props[name] = ('struct', sname, self.parse_props(off, off + size))
                off += size
            elif tname == 'ArrayProperty':
                cnt = struct.unpack_from('<i', d, off)[0]
                if size == 4 + 4 * cnt:
                    refs = struct.unpack_from(f'<{cnt}i', d, off + 4) if cnt else ()
                    props[name] = ('refs', [self.fullpath(r) for r in refs])
                else:
                    elems = []; eoff = off + 4
                    for _ in range(cnt):
                        sub, eoff = self._parse_props_off(eoff, off + size)
                        elems.append(sub)
                    props[name] = ('structs', elems)
                off += size
            elif tname == 'MapProperty':
                kname, off = self.fname_at(off); vname, off = self.fname_at(off)
                props[name] = ('map', kname, vname, size); off += size
            elif tname == 'BoolProperty':
                props[name] = ('bool', d[off]); off += 1
            elif tname == 'FloatProperty':
                props[name] = ('float', struct.unpack_from('<f', d, off)[0]); off += size
            elif tname == 'IntProperty':
                props[name] = ('int', struct.unpack_from('<i', d, off)[0]); off += size
            elif tname in ('ObjectProperty', 'ClassProperty'):
                ref = struct.unpack_from('<i', d, off)[0]
                props[name] = ('ref', self.fullpath(ref)); off += size
            elif tname == 'ByteProperty':
                ename, off = self.fname_at(off)
                if size == 8:
                    vname, _ = self.fname_at(off); props[name] = ('byte', ename, vname)
                else:
                    props[name] = ('byte', ename, d[off])
                off += size
            elif tname == 'NameProperty':
                vname, _ = self.fname_at(off); props[name] = ('name', vname); off += size
            elif tname == 'StrProperty':
                r = Reader(d, off); props[name] = ('str', r.fstr()); off += size
            else:
                props[name] = (tname, size); off += size
        return props

    def _parse_props_off(self, off, end):
        # parse one tagged struct element; returns (props, new_off)
        start = off
        props = {}
        d = self.data
        while off < end:
            name, off = self.fname_at(off)
            if name == 'None':
                break
            tname, off = self.fname_at(off)
            size, arr = struct.unpack_from('<ii', d, off); off += 8
            if tname == 'StructProperty':
                sname, off = self.fname_at(off)
                if sname in self.NATIVE:
                    props[name] = ('native', sname, size)
                else:
                    props[name] = ('struct', sname, self.parse_props(off, off + size))
                off += size
            elif tname == 'ArrayProperty':
                cnt = struct.unpack_from('<i', d, off)[0]
                if size == 4 + 4 * cnt:
                    refs = struct.unpack_from(f'<{cnt}i', d, off + 4) if cnt else ()
                    props[name] = ('refs', [self.fullpath(r) for r in refs])
                else:
                    elems = []; eoff = off + 4
                    for _ in range(cnt):
                        sub, eoff = self._parse_props_off(eoff, off + size)
                        elems.append(sub)
                    props[name] = ('structs', elems)
                off += size
            elif tname == 'MapProperty':
                kname, off = self.fname_at(off); vname, off = self.fname_at(off)
                props[name] = ('map', kname, vname, size); off += size
            elif tname == 'BoolProperty':
                props[name] = ('bool', d[off]); off += 1
            elif tname == 'FloatProperty':
                props[name] = ('float', struct.unpack_from('<f', d, off)[0]); off += size
            elif tname == 'IntProperty':
                props[name] = ('int', struct.unpack_from('<i', d, off)[0]); off += size
            elif tname in ('ObjectProperty', 'ClassProperty'):
                ref = struct.unpack_from('<i', d, off)[0]
                props[name] = ('ref', self.fullpath(ref)); off += size
            elif tname == 'ByteProperty':
                ename, off = self.fname_at(off)
                if size == 8:
                    vname, _ = self.fname_at(off); props[name] = ('byte', ename, vname)
                else:
                    props[name] = ('byte', ename, d[off])
                off += size
            elif tname == 'NameProperty':
                vname, _ = self.fname_at(off); props[name] = ('name', vname); off += size
            elif tname == 'StrProperty':
                r = Reader(d, off); props[name] = ('str', r.fstr()); off += size
            else:
                props[name] = (tname, size); off += size
        return props, off

    def object_props(self, exp_index, prefix=4):
        e = self.exports[exp_index]
        return self.parse_props(e['offset'] + prefix, e['offset'] + e['size'])

    def resolved_props(self, path, raw_cache):
        """archetype-chain merge for an export path present in raw_cache."""
        chain = []; seen = set(); p = path
        while p and p not in seen:
            chain.append(p); seen.add(p)
            p = self._arch.get(p)
        merged = {}
        for c in reversed(chain):
            if c in raw_cache and 'ERR' not in raw_cache[c]:
                merged.update(raw_cache[c])
        return merged

    def build_arch(self):
        self._arch = {}
        for i, e in enumerate(self.exports):
            self._arch[self.fullpath(i + 1)] = self.fullpath(e['archetype']) if e['archetype'] else None

    def parse_class(self, classnames):
        """Parse all exports whose class is in classnames; returns {path: resolved_props}."""
        self.build_arch()
        raw = {}
        for i, e in enumerate(self.exports):
            if self.classname(i + 1) in classnames:
                path = self.fullpath(i + 1)
                try:
                    raw[path] = self.object_props(i)
                except Exception as ex:
                    raw[path] = {'ERR': str(ex)}
        out = {}
        for path in raw:
            out[path] = self.resolved_props(path, raw) if 'ERR' not in raw[path] else raw[path]
        return out, raw

    def class_histogram(self):
        from collections import Counter
        return Counter(self.classname(i + 1) for i in range(len(self.exports)))

if __name__ == '__main__':
    for p in sys.argv[1:]:
        pkg = Package(p)
        print(p, "ver", pkg.summary['version'], "names", len(pkg.names), "exports", len(pkg.exports), "imports", len(pkg.imports), "hashbytes", pkg.name_hashbytes, "exports_end", pkg.exports_end, "depends", pkg.summary['depends_offset'])
        for cls, n in pkg.class_histogram().most_common(15):
            print("   ", cls, n)
