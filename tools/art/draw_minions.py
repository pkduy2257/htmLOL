# Vẽ sáu loại lính (cận chiến, pháp sư, công thành, mỗi loại hai phe) kiểu 3D chếch bằng pixel art, cùng cách với trụ (draw_tower.py): dựng bằng
# các khối lồi, bắn một tia song song theo đúng camera game tại tâm từng điểm ảnh (không lấy trung bình nên mép sắc nét), tô bóng vài bậc theo dải
# màu cố định, viền chọn lọc. Mỗi lính có tám hướng nhìn x (đứng 2, đi 4, đánh 3) khung, xếp thành tờ khung đúng định dạng mã Unity đã đọc được
# (hàng = hướng, cột = khung, kèm tệp thông số cellW, cellH, pivot, directions, idle, walk, attack, cast).
#
# Hướng 0 quay mặt về camera, mỗi bậc 45 độ theo chiều kim đồng hồ trên màn hình (2 sang phải, 4 quay lưng, 6 sang trái).
# Kích thước theo ảnh game gốc: lính cận chiến cao khoảng 31 điểm ảnh, pháp sư 26, công thành 42 (xem scale-world.py).
#
# Cách chạy: python draw_minions.py [--out <thư mục>] [--preview <png>] [--install] [--only melee,caster,cannon]
import argparse
import json
import math
import os
import shutil
import sys
from PIL import Image

import draw_tower as core

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_OUT = os.path.join(HERE, 'out', 'handdrawn')
RESOURCES = core.RESOURCES

# ----- Bảng màu (cùng họ với trụ để đồng bộ) -----
CLOTH = {
    'blue': [(12, 30, 62), (22, 56, 112), (38, 94, 170), (70, 140, 214), (146, 196, 244)],
    'red': [(64, 10, 18), (116, 22, 32), (176, 42, 50), (222, 84, 80), (248, 166, 146)],
}
CLOTH_DARK = {
    'blue': [(8, 18, 40), (16, 36, 76), (28, 64, 122), (50, 100, 172), (104, 150, 212)],
    'red': [(40, 6, 12), (82, 14, 22), (130, 28, 36), (176, 56, 58), (214, 112, 100)],
}
ORB = {'blue': core.CRYSTAL_BLUE, 'red': core.CRYSTAL_RED}
SKIN = [(70, 40, 30), (122, 76, 56), (176, 118, 88), (220, 164, 126), (246, 208, 172)]
IRON = [(24, 28, 36), (44, 52, 64), (72, 84, 98), (110, 124, 140), (168, 182, 194)]
LEATHER = [(34, 22, 14), (62, 40, 24), (96, 64, 36), (134, 94, 56), (178, 134, 86)]
WOOD = [(40, 26, 14), (70, 46, 24), (104, 72, 38), (142, 104, 58), (184, 144, 92)]
STEEL = [(60, 70, 84), (104, 118, 136), (156, 172, 190), (206, 218, 230), (246, 250, 255)]
BLACK = [(10, 12, 16)] * 5
WHITE = [(130, 134, 150), (178, 182, 196), (214, 218, 228), (236, 238, 244), (252, 252, 255)]

MAX_TONE = {'cloth': 4, 'cloth_dark': 4, 'orb': 4, 'skin': 4, 'iron': 4, 'leather': 3, 'wood': 3, 'steel': 4, 'bronze': 3, 'black': 0, 'white': 4}
BOOST = {'orb': -0.25}

OUTLINE = (10, 12, 17)
ANGLE_STEP = math.pi / 4.0


# ----- Biến đổi khối: xoay quanh một khớp rồi tịnh tiến -----

def rotation_matrix(rx, ry, rz):
    cx, sx = math.cos(rx), math.sin(rx)
    cy, sy = math.cos(ry), math.sin(ry)
    cz, sz = math.cos(rz), math.sin(rz)
    mx = [[1, 0, 0], [0, cx, -sx], [0, sx, cx]]
    my = [[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]
    mz = [[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]]

    def mul(a, b):
        return [[sum(a[i][k] * b[k][j] for k in range(3)) for j in range(3)] for i in range(3)]

    return mul(mz, mul(my, mx))


def apply(v, m):
    return (m[0][0] * v[0] + m[0][1] * v[1] + m[0][2] * v[2],
            m[1][0] * v[0] + m[1][1] * v[1] + m[1][2] * v[2],
            m[2][0] * v[0] + m[2][1] * v[1] + m[2][2] * v[2])


def place(solid, rx=0.0, ry=0.0, rz=0.0, pivot=(0.0, 0.0, 0.0), trans=(0.0, 0.0, 0.0)):
    """Xoay khối quanh điểm pivot (thứ tự X rồi Y rồi Z) rồi tịnh tiến; trả về khối mới (khối gốc giữ nguyên)."""
    m = rotation_matrix(rx, ry, rz)
    planes = []
    for (nx, ny, nz, d) in solid.planes:
        rn = apply((nx, ny, nz), m)
        pt = (pivot[0] + trans[0], pivot[1] + trans[1], pivot[2] + trans[2])
        nd = d - (nx * pivot[0] + ny * pivot[1] + nz * pivot[2]) + (rn[0] * pt[0] + rn[1] * pt[1] + rn[2] * pt[2])
        planes.append((rn[0], rn[1], rn[2], nd))
    xmin, xmax, ymin, ymax, zmin, zmax = solid.bounds
    xs = []
    ys = []
    zs = []
    for x in (xmin, xmax):
        for y in (ymin, ymax):
            for z in (zmin, zmax):
                r = apply((x - pivot[0], y - pivot[1], z - pivot[2]), m)
                xs.append(r[0] + pivot[0] + trans[0])
                ys.append(r[1] + pivot[1] + trans[1])
                zs.append(r[2] + pivot[2] + trans[2])
    return core.Solid(planes, (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs)), solid.material, solid.name)


def b(cx, cy, cz, hx, hy, hz, material, name):
    return core.box(cx, cy, cz, hx, hy, hz, 0.0, material, name)


def prism(cx, cz, r0, r1, y0, y1, sides, material, name):
    return core.frustum(cx, cz, r0, r1, y0, y1, sides, math.pi / sides, material, name)


# ----- Mô hình từng loại lính: trả về danh sách khối đã tạo dáng theo (trạng thái, pha) -----

def lerp(a, c, t):
    return a + (c - a) * t


def melee_model(team, state, phase):
    """Lính cận chiến: mũ sắt có mào, áo giáp màu phe, khiên tròn bên trái, kiếm bên phải."""
    solids = []
    bob = 0.0
    swing = 0.0
    arm_swing = 0.0
    lean = 0.0
    sword_raise = 0.0
    if state == 'idle':
        bob = 0.03 * math.sin(phase * math.pi)
    elif state == 'walk':
        swing = math.sin(phase * 2.0 * math.pi) * 0.62
        arm_swing = -swing * 0.7
        bob = abs(math.sin(phase * 2.0 * math.pi)) * 0.07
    elif state == 'attack':
        # ba khung: giơ kiếm ra sau, chém tới, thu về
        table = [(-0.9, 0.0, 0.0), (1.3, 0.22, 0.05), (0.3, 0.08, 0.0)]
        index = min(2, int(phase * 3.0))
        sword_raise, lean, bob = table[index]
    hip_y = 0.84
    # chân: hai hộp, xoay quanh khớp hông theo trục x để đưa tới trước hoặc ra sau
    for side, sign in (('l', -1.0), ('r', 1.0)):
        leg = b(sign * 0.17, 0.42, 0.0, 0.13, 0.42, 0.14, 'leather', 'leg_' + side)
        boot = b(sign * 0.17, 0.08, -0.04, 0.15, 0.08, 0.2, 'iron', 'boot_' + side)
        angle = swing * sign
        solids.append(place(leg, rx=angle, pivot=(sign * 0.17, hip_y, 0.0), trans=(0.0, bob * 0.5, 0.0)))
        solids.append(place(boot, rx=angle, pivot=(sign * 0.17, hip_y, 0.0), trans=(0.0, bob * 0.5, 0.0)))
    # thân: áo màu phe, đai da, giáp ngực sắt
    torso = [b(0.0, 1.20, 0.0, 0.32, 0.38, 0.21, 'cloth', 'torso'),
             b(0.0, 0.92, -0.01, 0.33, 0.06, 0.22, 'leather', 'belt'),
             b(0.0, 1.30, -0.19, 0.25, 0.26, 0.05, 'iron', 'chest')]
    head = [prism(0.0, 0.0, 0.25, 0.24, 1.60, 1.96, 8, 'skin', 'head'),
            prism(0.0, 0.0, 0.30, 0.27, 1.76, 2.10, 8, 'iron', 'helmet'),
            b(0.0, 2.17, 0.0, 0.04, 0.10, 0.20, 'cloth_dark', 'crest'),
            b(-0.09, 1.76, -0.235, 0.045, 0.03, 0.02, 'black', 'eye_l'),
            b(0.09, 1.76, -0.235, 0.045, 0.03, 0.02, 'black', 'eye_r')]
    for s in torso + head:
        solids.append(place(s, rx=lean, pivot=(0.0, 0.84, 0.0), trans=(0.0, bob, 0.0)))
    # tay trái cầm khiên tròn
    l_arm = b(-0.44, 1.12, 0.0, 0.09, 0.30, 0.1, 'cloth', 'arm_l')
    shield = core.frustum(-0.58, -0.12, 0.30, 0.30, 1.07, 1.13, 10, 0.0, 'bronze', 'shield')
    shield = place(shield, rx=math.pi / 2.0, pivot=(-0.58, 1.1, -0.12))
    solids.append(place(l_arm, rx=-arm_swing * 0.5 + lean, pivot=(-0.44, 1.5, 0.0), trans=(0.0, bob, 0.0)))
    solids.append(place(shield, rx=-arm_swing * 0.5 + lean, pivot=(-0.44, 1.5, 0.0), trans=(0.0, bob, 0.0)))
    # tay phải cầm kiếm
    r_arm = b(0.44, 1.12, 0.0, 0.09, 0.30, 0.1, 'cloth', 'arm_r')
    blade = b(0.46, 1.62, -0.06, 0.035, 0.40, 0.02, 'steel', 'blade')
    guard = b(0.46, 1.24, -0.06, 0.12, 0.03, 0.03, 'bronze', 'guard')
    raise_angle = arm_swing * 0.5 - sword_raise
    for s in (r_arm, blade, guard):
        solids.append(place(s, rx=raise_angle + lean, pivot=(0.44, 1.5, 0.0), trans=(0.0, bob, 0.0)))
    return solids


def caster_model(team, state, phase):
    """Lính pháp sư: áo choàng hình nón màu phe, mũ nhọn, gậy có hạt sáng."""
    solids = []
    bob = 0.0
    sway = 0.0
    thrust = 0.0
    if state == 'idle':
        bob = 0.04 * math.sin(phase * math.pi)
    elif state == 'walk':
        bob = abs(math.sin(phase * 2.0 * math.pi)) * 0.06
        sway = math.sin(phase * 2.0 * math.pi) * 0.07
    elif state == 'attack':
        thrust = [-0.5, 0.9, 0.2][min(2, int(phase * 3.0))]
    robe = [prism(0.0, 0.0, 0.46, 0.27, 0.0, 1.30, 8, 'cloth', 'robe'),
            prism(0.0, 0.0, 0.48, 0.46, 0.0, 0.14, 8, 'cloth_dark', 'hem'),
            b(0.0, 0.98, -0.02, 0.27, 0.05, 0.27, 'leather', 'sash')]
    head = [prism(0.0, 0.0, 0.23, 0.22, 1.28, 1.62, 8, 'skin', 'head'),
            prism(0.0, 0.0, 0.50, 0.50, 1.56, 1.62, 8, 'cloth_dark', 'brim'),
            prism(0.0, 0.0, 0.32, 0.03, 1.60, 2.55, 8, 'cloth_dark', 'hat'),
            b(-0.08, 1.46, -0.21, 0.04, 0.03, 0.02, 'black', 'eye_l'),
            b(0.08, 1.46, -0.21, 0.04, 0.03, 0.02, 'black', 'eye_r')]
    for s in robe + head:
        solids.append(place(s, rz=sway, pivot=(0.0, 0.0, 0.0), trans=(0.0, bob, 0.0)))
    # tay và gậy phép bên phải: thọc tới khi đánh
    arm = b(0.36, 1.05, -0.12, 0.07, 0.07, 0.22, 'cloth', 'arm')
    staff = core.frustum(0.46, -0.30, 0.05, 0.05, 0.10, 2.00, 6, 0.0, 'wood', 'staff')
    orb = core.frustum(0.46, -0.30, 0.15, 0.08, 2.00, 2.30, 6, 0.0, 'orb', 'orb')
    for s in (arm, staff, orb):
        solids.append(place(s, rx=-thrust * 0.45, pivot=(0.36, 1.05, 0.0), trans=(0.0, bob, -thrust * 0.12)))
    return solids


def cannon_model(team, state, phase):
    """Lính công thành: xe pháo nhỏ gọn hai bánh, thân kim loại có tấm màu phe, tấm chắn đứng phía sau, nòng pháo ngả lên phía trước."""
    solids = []
    bob = 0.0
    recoil = 0.0
    flash = False
    if state == 'idle':
        bob = 0.02 * math.sin(phase * math.pi)
    elif state == 'walk':
        bob = abs(math.sin(phase * 2.0 * math.pi)) * 0.05
    elif state == 'attack':
        recoil = [-0.12, 0.26, 0.08][min(2, int(phase * 3.0))]
        flash = min(2, int(phase * 3.0)) == 1
    # bánh xe: hình trụ nằm ngang quanh trục x, có nan hoa
    for sign in (-1.0, 1.0):
        wheel = core.frustum(0.0, 0.0, 0.50, 0.50, -0.08, 0.08, 12, 0.0, 'wood', 'wheel')
        solids.append(place(wheel, rz=math.pi / 2.0, trans=(sign * 0.62, 0.50 + bob, 0.05)))
        hub = core.frustum(0.0, 0.0, 0.15, 0.15, -0.11, 0.11, 8, 0.0, 'bronze', 'hub')
        solids.append(place(hub, rz=math.pi / 2.0, trans=(sign * 0.62, 0.50 + bob, 0.05)))
        for k in range(3):
            spoke = b(0.0, 0.0, 0.0, 0.03, 0.44, 0.03, 'leather', 'spoke')
            solids.append(place(spoke, rx=k * math.pi / 3.0, trans=(sign * 0.71, 0.50 + bob, 0.05)))
    # thân xe và tấm chắn đứng phía sau
    solids.append(b(0.0, 0.62 + bob, 0.0, 0.50, 0.22, 0.62, 'iron', 'chassis'))
    solids.append(b(0.0, 0.87 + bob, 0.0, 0.40, 0.06, 0.50, 'cloth', 'plate'))
    solids.append(b(0.0, 1.22 + bob, 0.62, 0.46, 0.42, 0.06, 'iron', 'shield_back'))
    solids.append(b(0.0, 1.30 + bob, 0.67, 0.30, 0.24, 0.03, 'cloth', 'shield_mark'))
    solids.append(b(0.0, 1.70 + bob, 0.62, 0.30, 0.05, 0.07, 'bronze', 'shield_cap'))
    # nòng pháo: hình trụ ngả lên trước (về phía camera, -z) quanh khớp ở phần thân
    barrel = core.frustum(0.0, 0.0, 0.30, 0.25, 0.0, 1.25, 12, 0.0, 'iron', 'barrel')
    ring_a = core.frustum(0.0, 0.0, 0.34, 0.34, 0.20, 0.34, 12, 0.0, 'bronze', 'ring_a')
    ring_b = core.frustum(0.0, 0.0, 0.31, 0.31, 0.90, 1.02, 12, 0.0, 'bronze', 'ring_b')
    muzzle = core.frustum(0.0, 0.0, 0.18, 0.18, 1.25, 1.31, 12, 0.0, 'black', 'muzzle')
    for part in (barrel, ring_a, ring_b, muzzle):
        solids.append(place(part, rx=-0.95, pivot=(0.0, 0.0, 0.0), trans=(0.0, 1.0 + bob, 0.20 + recoil)))
    if flash:
        spark = core.frustum(0.0, 0.0, 0.3, 0.02, 0.0, 0.7, 6, 0.0, 'orb', 'flash')
        solids.append(place(spark, rx=-0.95, pivot=(0.0, 0.0, 0.0),
                            trans=(0.0, 1.0 + bob + math.cos(0.95) * 1.3, 0.20 + recoil - math.sin(0.95) * 1.3)))
    return solids


MODELS = {'melee': melee_model, 'caster': caster_model, 'cannon': cannon_model}
# Chiều cao đích của hình (từ chân tới đỉnh, điểm ảnh trong trận), theo ảnh game gốc: tướng khoảng 47, lính cận chiến 0,65 và pháp sư 0,55 lần tướng,
# lính công thành khoảng 0,85. Hệ số thu phóng của từng loại được dò tự động từ khung đứng hướng 0 để hình đúng chiều cao đích.
TARGET_HEIGHT = {'melee': 31, 'caster': 26, 'cannon': 38}
SCALE = {}
CANVAS = {'melee': (110, 110, 55, 80), 'caster': (110, 120, 55, 88), 'cannon': (110, 120, 55, 90)}
ANIMS = [('idle', 2), ('walk', 4), ('attack', 3)]


# ----- Kết xuất và hoàn thiện -----

def ramp_of(material, team):
    if material == 'cloth':
        return CLOTH[team]
    if material == 'cloth_dark':
        return CLOTH_DARK[team]
    if material == 'orb':
        return ORB[team]
    table = {'skin': SKIN, 'iron': IRON, 'leather': LEATHER, 'wood': WOOD, 'steel': STEEL, 'bronze': core.BRONZE, 'black': BLACK, 'white': WHITE}
    return table[material]


def finish(records, width, height, team):
    color = [[None] * width for _ in range(height)]
    tone = [[0] * width for _ in range(height)]
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is None:
                continue
            material = hit.solid.material
            if core.SOFT:
                t = core.tone_for_soft(hit.normal, BOOST.get(material, 0.0), col, row)
            else:
                t = core.tone_for(hit.normal, BOOST.get(material, 0.0))
            t = min(t, MAX_TONE[material])
            tone[row][col] = t
            color[row][col] = ramp_of(material, team)[t]
    out = Image.new('RGBA', (width, height), (0, 0, 0, 0))
    px = out.load()
    for row in range(height):
        for col in range(width):
            c = color[row][col]
            if c is not None:
                px[col, row] = (c[0], c[1], c[2], 255)
    # Viền trong: điểm ảnh ở xa hơn hẳn giữa hai khối khác nhau đậm xuống gần một nửa (viền chọn lọc, giữ hình khối tách bạch).
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is None:
                continue
            for (dx, dy) in ((1, 0), (0, 1), (-1, 0), (0, -1)):
                nx = col + dx
                ny = row + dy
                if nx < 0 or ny < 0 or nx >= width or ny >= height:
                    continue
                other = records[ny][nx]
                if other is None or other.solid is hit.solid:
                    continue
                if other.t - hit.t > 0.22:
                    c = color[ny][nx]
                    px[nx, ny] = (int(c[0] * 0.5), int(c[1] * 0.5), int(c[2] * 0.55), 255)
    # Mép sáng trên trái cho kim loại và hạt sáng.
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is None or hit.solid.material not in ('steel', 'orb'):
                continue
            up = records[row - 1][col] if row > 0 else None
            left = records[row][col - 1] if col > 0 else None
            if (up is None or up.solid.material != hit.solid.material) and (left is None or left.solid.material != hit.solid.material):
                r = ramp_of(hit.solid.material, team)[4]
                px[col, row] = (r[0], r[1], r[2], 255)
    shell = out.copy()
    spx = shell.load()
    for row in range(height):
        for col in range(width):
            if px[col, row][3] != 0:
                continue
            for (dx, dy) in ((1, 0), (0, 1), (-1, 0), (0, -1)):
                nx = col + dx
                ny = row + dy
                if 0 <= nx < width and 0 <= ny < height and px[nx, ny][3] != 0:
                    if core.SOFT:
                        c2 = px[nx, ny]
                        spx[col, row] = (int(c2[0] * 0.4), int(c2[1] * 0.4), int(c2[2] * 0.45), 255)
                    else:
                        spx[col, row] = OUTLINE + (255,)
                    break
    return shell


def fit_scale(kind):
    """Dò hệ số thu phóng để khung đứng hướng 0 cao đúng TARGET_HEIGHT (đo từ hàng chân tới điểm ảnh cao nhất)."""
    if kind in SCALE:
        return SCALE[kind]
    SCALE[kind] = 1.0
    image, origin = render_frame(kind, 'blue', 'idle', 0.0, 0)
    box_ = image.getbbox()
    measured = origin[1] - box_[1]
    SCALE[kind] = TARGET_HEIGHT[kind] / float(measured)
    return SCALE[kind]


def render_frame(kind, team, state, phase, direction):
    width, height, col0, row0 = CANVAS[kind]
    solids = MODELS[kind](team, state, phase)
    yaw = -direction * ANGLE_STEP
    solids = [place(s, ry=yaw) for s in solids]
    core.PPM = 20.0 * SCALE.get(kind, 1.0)
    records = core.render(solids, width, height, col0, row0, None)
    return finish(records, width, height, team), (col0, row0)


def build_sheet(kind, team):
    fit_scale(kind)
    frames = []
    for direction in range(8):
        for state, count in ANIMS:
            for i in range(count):
                phase = i / float(count)
                if state == 'idle':
                    phase = float(i)
                image, origin = render_frame(kind, team, state, phase, direction)
                frames.append(image)
    # Hộp bao chung của mọi khung, giữ chân đứng đúng một chỗ.
    left = 10 ** 6
    top = 10 ** 6
    right = -1
    bottom = -1
    for im in frames:
        box_ = im.getbbox()
        if box_ is None:
            continue
        left = min(left, box_[0])
        top = min(top, box_[1])
        right = max(right, box_[2])
        bottom = max(bottom, box_[3])
    margin = 1
    left = max(0, left - margin)
    top = max(0, top - margin)
    right = min(frames[0].width, right + margin)
    bottom = min(frames[0].height, bottom + margin)
    col0, row0 = CANVAS[kind][2], CANVAS[kind][3]
    cell_w = right - left
    cell_h = bottom - top
    pivot = bottom - row0
    per_dir = sum(c for _, c in ANIMS)
    sheet = Image.new('RGBA', (cell_w * per_dir, cell_h * 8), (0, 0, 0, 0))
    for index, im in enumerate(frames):
        sheet.paste(im.crop((left, top, right, bottom)), ((index % per_dir) * cell_w, (index // per_dir) * cell_h))
    info = {'cellW': cell_w, 'cellH': cell_h, 'pivot': pivot, 'directions': 8, 'idle': 2, 'walk': 4, 'attack': 3, 'cast': 0}
    return sheet, info


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', default=DEFAULT_OUT)
    parser.add_argument('--preview', default='')
    parser.add_argument('--install', action='store_true')
    parser.add_argument('--only', default='melee,caster,cannon')
    parser.add_argument('--soft64', type=float, default=0.0, help='chế độ mềm cỡ 64: hệ số phóng chiều cao đích (1,28)')
    args = parser.parse_args()
    if args.soft64 > 0.0:
        core.SOFT = True
        for kind in TARGET_HEIGHT:
            TARGET_HEIGHT[kind] = int(round(TARGET_HEIGHT[kind] * args.soft64))
    os.makedirs(args.out, exist_ok=True)
    kinds = args.only.split(',')
    sheets = {}
    for kind in kinds:
        for team in ('blue', 'red'):
            sheet, info = build_sheet(kind, team)
            name = 'minion_%s_%s' % (team, kind)
            sheet.save(os.path.join(args.out, name + '_sheet.png'))
            with open(os.path.join(args.out, name + '_sheetinfo.json'), 'w', encoding='utf-8') as f:
                json.dump(info, f)
            sheets[name] = (sheet, info)
            sys.stdout.write('%s: ô %dx%d, pivot %d\n' % (name, info['cellW'], info['cellH'], info['pivot']))
    if args.preview:
        make_preview(sheets, args.preview)
    if args.install:
        for name in sheets:
            shutil.copyfile(os.path.join(args.out, name + '_sheet.png'), os.path.join(RESOURCES, name + '_sheet.bytes'))
            shutil.copyfile(os.path.join(args.out, name + '_sheetinfo.json'), os.path.join(RESOURCES, name + '_sheetinfo.json'))
        sys.stdout.write('đã chép %d tờ khung vào %s\n' % (len(sheets), RESOURCES))


def make_preview(sheets, path):
    """Ảnh xem trước: mỗi tờ khung một dòng gồm tám hướng của khung đứng đầu, phóng lớn; thêm khung đi và đánh của hướng 0 và 2."""
    zoom = 3
    rows = []
    for name, (sheet, info) in sheets.items():
        cw, ch = info['cellW'], info['cellH']
        per_dir = info['idle'] + info['walk'] + info['attack']
        cells = []
        for d in range(8):
            cells.append(sheet.crop((0, d * ch, cw, d * ch + ch)))
        for d in (0, 2):
            for col in range(info['idle'], per_dir):
                cells.append(sheet.crop((col * cw, d * ch, col * cw + cw, d * ch + ch)))
        rows.append((name, cells, cw, ch))
    width = max(len(cells) * (cw * zoom + 6) + 6 for _, cells, cw, ch in rows)
    height = sum(ch * zoom + 8 for _, _, cw, ch in rows) + 8
    canvas = Image.new('RGBA', (width, height), (84, 112, 80, 255))
    y = 6
    for name, cells, cw, ch in rows:
        x = 6
        for cell in cells:
            big = cell.resize((cw * zoom, ch * zoom), Image.NEAREST)
            canvas.alpha_composite(big, (x, y))
            x += cw * zoom + 6
        y += ch * zoom + 8
    canvas.convert('RGB').save(path)


if __name__ == '__main__':
    main()
