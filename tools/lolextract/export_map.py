# Xuất địa hình đường giữa Summoner's Rift thật (base_srx.mapgeo của bản game cài trên máy) thành OBJ + MTL + PNG đã đặt sẵn vào hệ toạ độ của game
# mình, để Blender kết xuất bằng đúng camera 56 độ ra tranh mặt đất ground_mid. Chỉ đọc tệp game.
#
# Căn chỉnh: tỉ lệ giữ nguyên (100 đơn vị Riot = 1 mét = 100 đơn vị luật chơi). Trụ ngoài đường giữa của hai phe trong bản gốc ở
# (5846, 6397) và (8955, 8510), cách nhau 37,6 mét, đúng bằng hai trụ của game mình (5320 và 9080). Bản đồ được xoay quanh trụ xanh để đường nối hai trụ
# trùng trục hành lang, rồi đặt trụ xanh vào điểm 53,2 mét của hành lang. Hành lang trong thế giới Unity chạy chéo 45 độ, gốc ở điểm ảnh (590,71; 2028,8)
# của tranh nền (xem PixelMap, WorldScale).
# Ảnh dán: mỗi vật liệu có mẫu DiffuseTexture trong materials.bin, đường dẫn lưu bằng băm xxh64 (kiểu "file"); tra thẳng băm đó trong Map11.wad.client.
# Cách chạy: python export_map.py <thư mục ra>
import math
import os
import struct
import subprocess
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import mapgeo
import materials
import re

# Chỉ giữ bộ dựng của bản đồ gốc; các bộ của sự kiện (Worlds, Sodapop...) và linh hồn rồng (Chemtech, Hextech...) là lớp phủ theo trận.
# Lớp gốc lấy theo cờ hiển thị (bit 1); chỉ loại thêm đồ trang trí của sự kiện còn gắn cờ mọi lớp.
EVENT_KIT = re.compile(r'Sodapop', re.I)
GRASS = re.compile(r'VertexDeform', re.I)

GAME = 'C:/Riot Games/League of Legends/Game/DATA/FINAL/Maps/Shipping/Map11.wad.client'
MAPGEO = 'D:/game model/map11/base_srx.mapgeo'
MATBIN = 'D:/game model/map11/base_srx.materials.bin'

ORDER_TURRET = (5846.1, 6396.75)
CHAOS_TURRET = (8955.34, 8510.48)
TOWER_BLUE_M = 53.2
SIN56 = math.sin(math.radians(56.0))
ORIGIN_X = 590.71 / 20.0
ORIGIN_Z = (2369.0 - 2028.8) / (20.0 * SIN56)
C45 = math.cos(math.radians(45.0))

dx = CHAOS_TURRET[0] - ORDER_TURRET[0]
dz = CHAOS_TURRET[1] - ORDER_TURRET[1]
L = math.hypot(dx, dz)
UX, UZ = dx / L, dz / L
SIDE = float(os.environ.get('MAP_SIDE', '1'))


def to_world(x, y, z):
    rx, rz = x - ORDER_TURRET[0], z - ORDER_TURRET[1]
    along = (rx * UX + rz * UZ) / 100.0 + TOWER_BLUE_M
    side = SIDE * (-rx * UZ + rz * UX) / 100.0
    wx = ORIGIN_X + along * C45 - side * C45
    wz = ORIGIN_Z + along * C45 + side * C45
    return wx, y / 100.0, wz, along, side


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
    """Giải tệp .tex của Riot (TEX\\0): định dạng 10 = BC1, 12 = BC3, 20 = BGRA8; ảnh lớn nhất nằm cuối nếu có mipmap."""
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

    # Bản game hiện hành chỉ để các mức mipmap nhỏ trong .tex (mức lớn tải riêng khi chạy): tìm mức lớn nhất có đủ dữ liệu.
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
    """Lấy các tệp theo băm từ WAD bằng Node (có zstd sẵn), ghi <băm>.bin."""
    script = os.path.join(out_dir, '_get.mjs')
    with open(script, 'w', encoding='utf-8') as f:
        f.write("import fs from 'node:fs';\nimport { Wad } from '%s';\n" % ('file:///' + os.path.join(HERE, 'wad.mjs').replace('\\', '/').replace(' ', '%20')))
        f.write("const w = new Wad('%s');\nconst list = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));\n" % GAME)
        f.write("for (const h of list) { const d = w.readHash(BigInt('0x' + h)); if (d) fs.writeFileSync(process.argv[3] + '/' + h + '.bin', d); }\n")
    listing = os.path.join(out_dir, '_list.json')
    with open(listing, 'w') as f:
        f.write('[' + ','.join('"%016x"' % h for h in hashes) + ']')
    subprocess.run(['node', script, listing, out_dir], check=True)


def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    geo = mapgeo.read(MAPGEO)
    texmap = material_texture_hashes()
    import wadhash
    keep = []
    for m in geo['meshes']:
        if not (m['visibility'] & 1):
            continue
        b = m['bbox']
        cx, cz = (b[0] + b[3]) / 2.0, (b[2] + b[5]) / 2.0
        _, _, _, along, side = to_world(cx, 0, cz)
        # Tranh nền bao trọn cả bản đồ (rộng 161 mét, bản đồ 148 mét) nên giữ mọi lưới của lớp gốc.
        keep.append(m)
    needed = {}
    for m in keep:
        for s in m['submeshes']:
            t = texmap.get(materials.fnv1a(s['material']))
            if t is None:
                continue
            h = t[1] if t[0] == 'hash' else wadhash.xxh64(t[1])
            needed[s['material']] = h
    tex_dir = os.path.join(out, 'tex')
    os.makedirs(tex_dir, exist_ok=True)
    read_wad_hashes(set(needed.values()), tex_dir)
    mtl = open(os.path.join(out, 'mid.mtl'), 'w', encoding='utf-8')
    mat_ok = {}
    for k, (name, h) in enumerate(sorted(needed.items())):
        raw = os.path.join(tex_dir, '%016x.bin' % h)
        png = os.path.join(tex_dir, 'm%03d.png' % k)
        if os.path.exists(raw) and tex_to_png(open(raw, 'rb').read(), png):
            mat_ok[name] = 'm%03d' % k
            mtl.write('newmtl m%03d\nKd 1 1 1\nmap_Kd tex/m%03d.png\n\n' % (k, k))
    mtl.write('newmtl none\nKd 0.4 0.45 0.4\n\n')
    mtl.close()
    obj = open(os.path.join(out, 'mid.obj'), 'w', encoding='utf-8')
    obj.write('mtllib mid.mtl\n')
    vbase = 1
    faces = 0
    for mi, m in enumerate(keep):
        pos, uv, _, _, idx = mapgeo.mesh_geometry(geo, m)
        if pos is None or uv is None:
            continue
        obj.write('o mesh%d\n' % mi)
        for (x, y, z) in pos:
            wx, wy, wz, _, _ = to_world(x, y, z)
            obj.write('v %.4f %.4f %.4f\n' % (wx, wy, wz))
        for (u, v) in uv:
            obj.write('vt %.5f %.5f\n' % (u, 1.0 - v))
        for s in m['submeshes']:
            obj.write('usemtl %s\n' % mat_ok.get(s['material'], 'none'))
            for t in range(s['start'], s['start'] + s['count'], 3):
                a, b2, c = idx[t] + vbase, idx[t + 1] + vbase, idx[t + 2] + vbase
                obj.write('f %d/%d %d/%d %d/%d\n' % (a, a, b2, b2, c, c))
                faces += 1
        vbase += len(pos)
    obj.close()
    print('lưới giữ lại %d / %d, mặt %d, ảnh %d / %d' % (len(keep), len(geo['meshes']), faces, len(mat_ok), len(needed)))


if __name__ == '__main__':
    main()
