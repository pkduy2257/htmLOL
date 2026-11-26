# Đọc lỏng tệp .materials.bin của bản đồ: tìm khối dữ liệu của từng vật liệu theo băm FNV-1a 32 của tên (viết thường), rồi lấy các cặp
# (tên mẫu, đường dẫn ảnh) trong khối đó. Không phân tích đủ kiểu dữ liệu bin, chỉ cần ảnh khuếch tán cho mỗi vật liệu.
import re
import struct


def fnv1a(s):
    h = 0x811C9DC5
    for c in s.lower().encode('utf-8'):
        h = ((h ^ c) * 0x01000193) & 0xFFFFFFFF
    return h


def objects(path):
    d = open(path, 'rb').read()
    p = 0
    magic = d[0:4]
    if magic == b'PTCH':
        p = 16
    assert d[p:p + 4] == b'PROP', d[p:p + 4]
    p += 4
    version = struct.unpack_from('<I', d, p)[0]
    p += 4
    if version >= 2:
        n = struct.unpack_from('<I', d, p)[0]
        p += 4
        for _ in range(n):
            ln = struct.unpack_from('<H', d, p)[0]
            p += 2 + ln
    count = struct.unpack_from('<I', d, p)[0]
    p += 4
    p += 4 * count
    result = {}
    for _ in range(count):
        size = struct.unpack_from('<I', d, p)[0]
        h = struct.unpack_from('<I', d, p + 4)[0]
        result[h] = d[p + 8:p + 4 + size]
        p += 4 + size
    return result


def textures_of(block):
    s = block.decode('latin1')
    found = []
    for m in re.finditer(r'([ -~]{3,})', s):
        found.append(m.group(1))
    pairs = []
    for i, t in enumerate(found):
        if re.search(r'\.(tex|dds)$', t, re.I):
            name = found[i - 1] if i > 0 else ''
            pairs.append((name, t))
    return pairs


def diffuse_map(path, material_names):
    objs = objects(path)
    out = {}
    for name in material_names:
        block = objs.get(fnv1a(name))
        if block is None:
            continue
        pairs = textures_of(block)
        chosen = None
        for sampler, tex in pairs:
            if re.search(r'diffuse|albedo|basecolor|^diffuse', sampler, re.I):
                chosen = tex
                break
        if chosen is None and pairs:
            chosen = pairs[0][1]
        out[name] = {'diffuse': chosen, 'all': pairs}
    return out


if __name__ == '__main__':
    import sys
    sys.path.insert(0, '.')
    import mapgeo
    g = mapgeo.read(sys.argv[1])
    names = sorted({s['material'] for m in g['meshes'] for s in m['submeshes']})
    res = diffuse_map(sys.argv[2], names)
    print('tìm thấy', len(res), '/', len(names))
    for k in names[:8]:
        print(k, '->', res.get(k, {}).get('all'))
