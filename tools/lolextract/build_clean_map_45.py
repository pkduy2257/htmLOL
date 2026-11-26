# Xuất địa hình Summoner's Rift sạch 100% căn theo ĐÚNG TRỤC ĐƯỜNG CHÉO 45 ĐỘ chuẩn của Riot Games!
# Tâm Đường Giữa (7400.72, 7453.62) đặt tại Sim(7200, 0) => đường thẳng y=0 đi xuyên chính giữa Cổng Căn Cứ Xanh -> Mid -> Cổng Căn Cứ Đỏ!
# 2 Trụ Mid T1 nằm so le tự nhiên đúng vị trí thật: Blue (5354, +352), Red (9046, -352).
import math
import os
import re
import struct
import subprocess
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import mapgeo
import materials
import wadhash

GAME = 'C:/Riot Games/League of Legends/Game/DATA/FINAL/Maps/Shipping/Map11.wad.client'
MAPGEO = r'D:\github-code\game test\game model\map11\base_srx.mapgeo'
MATBIN = r'D:\github-code\game test\game model\map11\base_srx.materials.bin'
OUT_DIR = r'D:\github-code\game test\game model\map11\clean45'
EXISTING_TEX_DIR = r'D:\github-code\game test\game model\map11\mid\tex'

# Tâm thực của đường Mid Summoner's Rift (trung điểm 2 trụ Mid T1):
MID_CENTER = (7400.72, 7453.62)
CENTER_ALONG_M = 72.0  # MapLayout.Length * 0.5 / 100 = 72.0m
Y_REF = 45.0

SIN56 = math.sin(math.radians(56.0))
ORIGIN_X = 590.71 / 20.0
ORIGIN_Z = (2369.0 - 2028.8) / (20.0 * SIN56)
C45 = math.cos(math.radians(45.0))
# Trục đường chéo 45 độ chuẩn tuyệt đối của Summoner's Rift:
UX, UZ = C45, C45

EXCLUDE_RE = re.compile(
    r'FaeLights|Sodapop|Ocean_Puddle|DragonPit_Ocean|Baron_Tunnel|Baron_Upgraded|Baron_Walled|Earth_Order_Gromp|Earth_Chaos_Gromp|Order_Gromp_Earth|Chaos_Gromp_Earth|HoL_Tristana|HoL_Kaisa|HOL2026',
    re.I
)


def to_world(x, y, z):
    rx, rz = x - MID_CENTER[0], z - MID_CENTER[1]
    along = (rx * UX + rz * UZ) / 100.0 + CENTER_ALONG_M
    side = (-rx * UZ + rz * UX) / 100.0
    wx = ORIGIN_X + along * C45 - side * C45
    wz = ORIGIN_Z + along * C45 + side * C45
    return wx, (y - Y_REF) / 100.0, wz, along, side


def material_texture_hashes():
    objs = materials.objects(MATBIN)
    out = {}
    for h, block in objs.items():
        i = block.find(b'DiffuseTexture')
        if i < 0:
            continue
        j = i + len(b'DiffuseTexture')
        typ = block[j + 4]
        if typ == 0x12:
            out[h] = ('hash', struct.unpack_from('<Q', block, j + 5)[0])
        elif typ == 0x10:
            n = struct.unpack_from('<H', block, j + 5)[0]
            out[h] = ('path', block[j + 7:j + 7 + n].decode('latin1'))
    return out


def tex_to_png(data, path):
    if data[:4] == b'DDS ':
        Image.open(__import__('io').BytesIO(data)).save(path)
        return True
    if data[:4] != b'TEX\x00':
        return False
    w, h = struct.unpack_from('<HH', data, 4)
    fmt = data[9]
    block = {10: 8, 12: 16}.get(fmt)
    payload = len(data) - 12

    def level_size(lw, lh):
        if block:
            return max(1, (lw + 3) // 4) * max(1, (lh + 3) // 4) * block
        return lw * lh * 4

    levels = []
    lw, lh = w, h
    while True:
        levels.append((lw, lh, level_size(lw, lh)))
        if lw == 1 and lh == 1:
            break
        lw, lh = max(1, lw // 2), max(1, lh // 2)
    chosen = None
    for k in range(len(levels)):
        tail = sum(sz for _, _, sz in levels[k:])
        if tail <= payload:
            chosen = levels[k]
            break
    if chosen is None:
        return False
    cw, ch, size = chosen
    start = len(data) - size
    if fmt == 10:
        im = Image.frombytes('RGBA', (cw, ch), data[start:], 'bcn', 1)
    elif fmt == 12:
        im = Image.frombytes('RGBA', (cw, ch), data[start:], 'bcn', 3)
    elif fmt == 20:
        im = Image.frombytes('RGBA', (cw, ch), data[start:], 'raw', 'BGRA')
    else:
        return False
    im.save(path)
    return True


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    tex_dir = os.path.join(OUT_DIR, 'tex')
    os.makedirs(tex_dir, exist_ok=True)

    geo = mapgeo.read(MAPGEO)
    texmap = material_texture_hashes()

    keep = []
    for m in geo['meshes']:
        vis = m['visibility']
        mats = [s['material'] for s in m['submeshes']]
        if any(EXCLUDE_RE.search(x) for x in mats):
            continue
        if vis == 1:
            keep.append(m)
        elif (vis & 1) and any(('VertexDeform_inst' in x or 'Plinths_A_MAT' in x) for x in mats):
            keep.append(m)

    needed = {}
    for m in keep:
        for s in m['submeshes']:
            t = texmap.get(materials.fnv1a(s['material']))
            if t is None:
                continue
            h = t[1] if t[0] == 'hash' else wadhash.xxh64(t[1])
            needed[s['material']] = h

    mtl = open(os.path.join(OUT_DIR, 'clean45.mtl'), 'w', encoding='utf-8')
    mat_ok = {}
    for k, (name, h) in enumerate(sorted(needed.items())):
        raw = os.path.join(EXISTING_TEX_DIR, '%016x.bin' % h)
        png = os.path.join(tex_dir, 'm%03d.png' % k)
        if os.path.exists(raw) and (os.path.exists(png) or tex_to_png(open(raw, 'rb').read(), png)):
            mat_ok[name] = 'm%03d' % k
            mtl.write('newmtl m%03d\nKd 1 1 1\nmap_Kd tex/m%03d.png\n\n' % (k, k))
    mtl.close()

    obj = open(os.path.join(OUT_DIR, 'clean45.obj'), 'w', encoding='utf-8')
    obj.write('mtllib clean45.mtl\n')
    vbase = 1
    faces = 0
    for mi, m in enumerate(keep):
        pos, uv, _, _, idx = mapgeo.mesh_geometry(geo, m)
        if pos is None or uv is None:
            continue
        valid_subs = [s for s in m['submeshes'] if s['material'] in mat_ok]
        if not valid_subs:
            continue
        obj.write('o mesh%d\n' % mi)
        for (x, y, z) in pos:
            wx, wy, wz, _, _ = to_world(x, y, z)
            obj.write('v %.4f %.4f %.4f\n' % (wx, wy, wz))
        for (u, v) in uv:
            obj.write('vt %.5f %.5f\n' % (u, 1.0 - v))
        for s in valid_subs:
            obj.write('usemtl %s\n' % mat_ok[s['material']])
            for t in range(s['start'], s['start'] + s['count'], 3):
                a, b2, c = idx[t] + vbase, idx[t + 1] + vbase, idx[t + 2] + vbase
                obj.write('f %d/%d %d/%d %d/%d\n' % (a, a, b2, b2, c, c))
                faces += 1
        vbase += len(pos)
    obj.close()
    print(f"Exported clean45.obj: meshes={len(keep)}, faces={faces}, materials={len(mat_ok)}/{len(needed)}")

    landmarks = [
        ("Blue Nexus",    (1562.0, 1662.0)),
        ("Blue Mid Inhib",(3203.0, 3208.0)),
        ("Blue Mid T3",   (3651.0, 3696.0)),
        ("Blue Mid T2",   (5048.0, 4812.0)),
        ("Blue Mid T1",   (5846.1, 6396.75)),
        ("Mid Center",    (7400.72, 7453.62)),
        ("Red Mid T1",    (8955.34, 8510.48)),
        ("Red Mid T2",    (9767.0, 10113.0)),
        ("Red Mid T3",    (11134.0, 11207.0)),
        ("Red Mid Inhib", (11598.0, 11667.0)),
        ("Red Nexus",     (13177.0, 13207.0)),
    ]
    print("\n=== Aligned 45-degree Mid Lane Coordinates ===")
    for label, (rx, rz) in landmarks:
        wx, _, wz, along, side = to_world(rx, Y_REF, rz)
        px = wx * 20.0
        py = 2369.0 - wz * 20.0 * SIN56
        print(f"  {label:16s} | Sim=({along*100:7.1f}, {side*100:6.1f}) | Pixel=({px:6.1f}, {py:6.1f})")


if __name__ == '__main__':
    main()
