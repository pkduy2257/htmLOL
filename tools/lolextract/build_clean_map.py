# Xuất địa hình Summoner's Rift sạch 100% (chỉ giữ lớp bản đồ gốc vis==1 + bụi cỏ, loại bỏ hoàn toàn FaeLights/Ocean/Baron biến hình gây mảng be/xám/đen)
# và căn chỉnh độ cao mặt đường Mid (Y_REF = 45 Riot units) về y=0 để mọi lỗ trụ khớp 100.0% với tọa độ WorldScale!
import math
import os
import re
import struct
import subprocess
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import mapgeo
import materials
import wadhash

GAME = 'C:/Riot Games/League of Legends/Game/DATA/FINAL/Maps/Shipping/Map11.wad.client'
MAPGEO = r'D:\github-code\game test\game model\map11\base_srx.mapgeo'
MATBIN = r'D:\github-code\game test\game model\map11\base_srx.materials.bin'
OUT_DIR = r'D:\github-code\game test\game model\map11\clean'
EXISTING_TEX_DIR = r'D:\github-code\game test\game model\map11\mid\tex'

# Tọa độ chuẩn Riot của 2 trụ ngoài Đường Giữa (Mid T1) - đúng tâm lỗ trụ trên Map 11:
ORDER_TURRET = (5846.1, 6396.75)
CHAOS_TURRET = (8955.34, 8510.48)
TOWER_BLUE_M = 53.2
Y_REF = 45.0  # Độ cao mặt đường Mid trong Riot units (~45), đưa về y=0 để chiếu 56 độ không lệch!

SIN56 = math.sin(math.radians(56.0))
ORIGIN_X = 590.71 / 20.0
ORIGIN_Z = (2369.0 - 2028.8) / (20.0 * SIN56)
C45 = math.cos(math.radians(45.0))

dx = CHAOS_TURRET[0] - ORDER_TURRET[0]
dz = CHAOS_TURRET[1] - ORDER_TURRET[1]
L = math.hypot(dx, dz)
UX, UZ = dx / L, dz / L

# Các material cần loại bỏ vì là lớp phủ sự kiện, rồng nguyên tố, baron biến hình, prototype không có diffuse
EXCLUDE_RE = re.compile(
    r'FaeLights|Sodapop|Ocean_Puddle|DragonPit_Ocean|Baron_Tunnel|Baron_Upgraded|Baron_Walled|Earth_Order_Gromp|Earth_Chaos_Gromp|Order_Gromp_Earth|Chaos_Gromp_Earth|HoL_Tristana|HoL_Kaisa|HOL2026',
    re.I
)


def to_world(x, y, z):
    rx, rz = x - ORDER_TURRET[0], z - ORDER_TURRET[1]
    along = (rx * UX + rz * UZ) / 100.0 + TOWER_BLUE_M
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


def read_wad_hashes(hashes, out_dir):
    missing = [h for h in hashes if not os.path.exists(os.path.join(EXISTING_TEX_DIR, '%016x.bin' % h)) and not os.path.exists(os.path.join(out_dir, '%016x.bin' % h))]
    if not missing:
        return
    script = os.path.join(out_dir, '_get.mjs')
    with open(script, 'w', encoding='utf-8') as f:
        f.write("import fs from 'node:fs';\nimport { Wad } from '%s';\n" % ('file:///' + os.path.join(HERE, 'wad.mjs').replace('\\', '/').replace(' ', '%20')))
        f.write("const w = new Wad('%s');\nconst list = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));\n" % GAME)
        f.write("for (const h of list) { const d = w.readHash(BigInt('0x' + h)); if (d) fs.writeFileSync(process.argv[3] + '/' + h + '.bin', d); }\n")
    listing = os.path.join(out_dir, '_list.json')
    with open(listing, 'w') as f:
        f.write('[' + ','.join('"%016x"' % h for h in missing) + ']')
    subprocess.run(['node', script, listing, out_dir], check=True)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    tex_dir = os.path.join(OUT_DIR, 'tex')
    os.makedirs(tex_dir, exist_ok=True)

    geo = mapgeo.read(MAPGEO)
    texmap = material_texture_hashes()

    keep = []
    skipped_mats = set()
    for m in geo['meshes']:
        vis = m['visibility']
        mats = [s['material'] for s in m['submeshes']]
        if any(EXCLUDE_RE.search(x) for x in mats):
            for x in mats: skipped_mats.add(x.split('/')[-1])
            continue
        # Chỉ giữ:
        # 1) vis == 1 (100% bản đồ Summoner's Rift gốc chuẩn)
        # 2) vis == 255 nhưng là bụi cỏ (VertexDeform_inst) hoặc bệ đá Plinths_A_MAT (loại bỏ Ground_C2 trùng)
        if vis == 1:
            keep.append(m)
        elif (vis & 1) and any(('VertexDeform_inst' in x or 'Plinths_A_MAT' in x) for x in mats):
            keep.append(m)

    print(f"Kept meshes: {len(keep)} / {len(geo['meshes'])}, excluded special mats: {sorted(skipped_mats)}")

    needed = {}
    for m in keep:
        for s in m['submeshes']:
            t = texmap.get(materials.fnv1a(s['material']))
            if t is None:
                continue
            h = t[1] if t[0] == 'hash' else wadhash.xxh64(t[1])
            needed[s['material']] = h

    read_wad_hashes(set(needed.values()), tex_dir)

    mtl = open(os.path.join(OUT_DIR, 'clean.mtl'), 'w', encoding='utf-8')
    mat_ok = {}
    for k, (name, h) in enumerate(sorted(needed.items())):
        raw = os.path.join(EXISTING_TEX_DIR, '%016x.bin' % h)
        if not os.path.exists(raw):
            raw = os.path.join(tex_dir, '%016x.bin' % h)
        png = os.path.join(tex_dir, 'm%03d.png' % k)
        if os.path.exists(raw) and tex_to_png(open(raw, 'rb').read(), png):
            mat_ok[name] = 'm%03d' % k
            mtl.write('newmtl m%03d\nKd 1 1 1\nmap_Kd tex/m%03d.png\n\n' % (k, k))
    mtl.close()

    obj = open(os.path.join(OUT_DIR, 'clean.obj'), 'w', encoding='utf-8')
    obj.write('mtllib clean.mtl\n')
    vbase = 1
    faces = 0
    for mi, m in enumerate(keep):
        pos, uv, _, _, idx = mapgeo.mesh_geometry(geo, m)
        if pos is None or uv is None:
            continue
        # Chỉ xuất các submesh có material hợp lệ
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
    print(f"Exported clean.obj: meshes={len(keep)}, faces={faces}, materials={len(mat_ok)}/{len(needed)}")

    # In ra tọa độ game (along*100, side*100) của TẤT CẢ công trình chuẩn trên Map 11 để đối chiếu!
    landmarks = [
        ("Blue Fountain",      (400.0, 400.0)),
        ("Blue Nexus",         (1562.0, 1662.0)),
        ("Blue Nexus T_Top",   (1748.0, 2270.0)),
        ("Blue Nexus T_Bot",   (2177.0, 1807.0)),
        ("Blue Mid Inhib",     (3203.0, 3208.0)),
        ("Blue Mid T3",        (3651.0, 3696.0)),
        ("Blue Mid T2",        (5048.0, 4812.0)),
        ("Blue Mid T1",        (5846.1, 6396.75)),
        ("Red Mid T1",         (8955.34, 8510.48)),
        ("Red Mid T2",         (9767.0, 10113.0)),
        ("Red Mid T3",         (11134.0, 11207.0)),
        ("Red Mid Inhib",      (11598.0, 11667.0)),
        ("Red Nexus T_Top",    (12611.0, 13084.0)),
        ("Red Nexus T_Bot",    (13052.0, 12612.0)),
        ("Red Nexus",          (13177.0, 13207.0)),
        ("Red Fountain",       (14300.0, 14300.0)),
    ]
    print("\n=== Official Map 11 Landmark Coordinates in Game Units (along*100, side*100) ===")
    for label, (rx, rz) in landmarks:
        wx, wy, wz, along, side = to_world(rx, Y_REF, rz)
        px = wx * 20.0
        py = 2369.0 - wz * 20.0 * SIN56
        print(f"  {label:18s} | Sim=({along*100:7.1f}, {side*100:7.1f}) | World=({wx:6.2f}, {wz:6.2f}) | Pixel=({px:6.1f}, {py:6.1f})")


if __name__ == '__main__':
    main()
