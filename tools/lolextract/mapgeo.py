# Đọc tệp .mapgeo phiên bản 17 và 18 của LMHT (theo mã league-toolkit, ltk_mapgeo) bằng Python thuần: lưới, bộ đệm đỉnh, chỉ số, vật liệu, ảnh sáng nướng.
import struct

ELEM_SIZE = {0: 4, 1: 8, 2: 12, 3: 16, 4: 4, 5: 4, 6: 4, 7: 4, 8: 8}


class Reader:
    def __init__(self, data):
        self.d = data
        self.p = 0

    def take(self, n):
        b = self.d[self.p:self.p + n]
        self.p += n
        return b

    def u8(self):
        self.p += 1
        return self.d[self.p - 1]

    def u16(self):
        return struct.unpack('<H', self.take(2))[0]

    def u32(self):
        return struct.unpack('<I', self.take(4))[0]

    def f(self, n):
        return struct.unpack('<%df' % n, self.take(4 * n))

    def s(self):
        return self.take(self.u32()).decode('latin1')


def channel(r):
    return {'texture': r.s(), 'scale': r.f(2), 'bias': r.f(2)}


def read(path):
    r = Reader(open(path, 'rb').read())
    assert r.take(4) == b'OEGM'
    version = r.u32()
    assert version in (17, 18), version
    overrides = [(r.u32(), r.s()) for _ in range(r.u32())]
    decls = []
    for _ in range(r.u32()):
        r.u32()
        n = r.u32()
        elems = [(r.u32(), r.u32()) for _ in range(n)]
        r.take(8 * (15 - n))
        decls.append(elems)
    vbufs = []
    for _ in range(r.u32()):
        r.u8()
        size = r.u32()
        vbufs.append((r.p, size))
        r.p += size
    ibufs = []
    for _ in range(r.u32()):
        r.u8()
        size = r.u32()
        ibufs.append(r.take(size))
    meshes = []
    for _ in range(r.u32()):
        m = {}
        m['vcount'] = r.u32()
        dc = r.u32()
        m['decl'] = r.u32()
        m['vbs'] = [r.u32() for _ in range(dc)]
        m['icount'] = r.u32()
        m['ib'] = r.u32()
        m['visibility'] = r.u8()
        if version >= 18:
            r.u32()
        r.u32()
        subs = []
        for _ in range(r.u32()):
            r.u32()
            name = r.s()
            start, count, vmin, vmax = struct.unpack('<4i', r.take(16))
            subs.append({'material': name, 'start': start, 'count': count})
        m['submeshes'] = subs
        r.u8()
        m['bbox'] = r.f(6)
        m['transform'] = r.f(16)
        m['quality'] = r.u8()
        r.u8()
        m['render_flags'] = r.u16()
        m['baked_light'] = channel(r)
        m['stationary_light'] = channel(r)
        m['texture_overrides'] = [(r.u32(), r.s()) for _ in range(r.u32())]
        r.f(4)
        meshes.append(m)
    return {'version': version, 'overrides': overrides, 'decls': decls, 'vbufs': vbufs, 'ibufs': ibufs, 'meshes': meshes, 'data': r.d}


def mesh_geometry(geo, m):
    """Trả về (vị trí, uv0, uv1 ánh sáng nướng, chỉ số) của một lưới, vị trí đã nhân ma trận biến đổi."""
    data = geo['data']
    positions = None
    uv0 = None
    uv_light = None
    colors = None
    for stream, vb in enumerate(m['vbs']):
        elems = geo['decls'][m['decl'] + stream]
        stride = sum(ELEM_SIZE[f] for _, f in elems)
        off0, size = geo['vbufs'][vb]
        offset = 0
        for name, fmt in elems:
            if name == 0 and fmt == 2:
                positions = [struct.unpack_from('<3f', data, off0 + i * stride + offset) for i in range(m['vcount'])]
            elif name == 7 and fmt == 1:
                uv0 = [struct.unpack_from('<2f', data, off0 + i * stride + offset) for i in range(m['vcount'])]
            elif name == 14 and fmt == 1:
                uv_light = [struct.unpack_from('<2f', data, off0 + i * stride + offset) for i in range(m['vcount'])]
            elif name == 4 and fmt in (4, 5):
                colors = [struct.unpack_from('<4B', data, off0 + i * stride + offset) for i in range(m['vcount'])]
            offset += ELEM_SIZE[fmt]
    t = m['transform']
    world = []
    for (x, y, z) in positions:
        world.append((t[0] * x + t[4] * y + t[8] * z + t[12], t[1] * x + t[5] * y + t[9] * z + t[13], t[2] * x + t[6] * y + t[10] * z + t[14]))
    ib = geo['ibufs'][m['ib']]
    indices = struct.unpack('<%dH' % (len(ib) // 2), ib)
    return world, uv0, uv_light, colors, indices


if __name__ == '__main__':
    import sys
    from collections import Counter
    g = read(sys.argv[1])
    print('phiên bản', g['version'], 'lưới', len(g['meshes']), 'khai báo', len(g['decls']))
    elems = Counter(tuple(d) for d in g['decls'])
    for e, n in elems.most_common(6):
        print('  khai báo', e, n)
    mats = Counter(s['material'] for m in g['meshes'] for s in m['submeshes'])
    print('vật liệu khác nhau', len(mats))
    for k, n in mats.most_common(12):
        print('  ', n, k)
    print('ví dụ baked light:', g['meshes'][0]['baked_light'], g['meshes'][0]['texture_overrides'][:3])
    xs = [m['bbox'][0] for m in g['meshes']] + [m['bbox'][3] for m in g['meshes']]
    zs = [m['bbox'][2] for m in g['meshes']] + [m['bbox'][5] for m in g['meshes']]
    print('phạm vi x', min(xs), max(xs), 'z', min(zs), max(zs))
