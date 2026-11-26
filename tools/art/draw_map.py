# Vẽ toàn bộ bản đồ MOBA tự thiết kế bằng pixel art (thay cho dải đường giữa trơ trọi của draw_ground.py). Bản đồ vuông, hai nhà ở hai góc đối nhau,
# ba đường (trên, giữa, dưới), sông chạy chéo từ góc trên trái xuống góc dưới phải, rừng có vách đá phủ cây, khoảng trống trại quái, bụi cỏ và hai hồ suối
# trên sông. Bố cục do dự án tự thiết kế: chỉ cần vẽ một phần tám bản đồ (tam giác giữa đường trên, đường giữa, sông và nhà xanh) rồi lấy đối xứng
# qua đường giữa và qua sông, nên hai phe công bằng tuyệt đối.
#
# Toạ độ mặt đất (x, z) tính bằng mét, cùng hệ với luật chơi: đường giữa là đường chéo từ (0, 0) tới (L, L) với L = 144 / căn 2 (khớp MapLayout.Length),
# chiếu sang điểm ảnh bằng px = Ox + 20 x, py = Oy - 20 sin56 z (khớp draw_ground.project). Chất liệu, bảng màu, bụi cây, đá, bệ hồi máu dùng lại từ draw_ground.
#
# Cách chạy: python -I -X utf8 draw_map.py [--out <png>] [--install] [--seed 20261117]
import argparse
import math
import os
import random
import shutil
import sys

from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import draw_ground as dg  # noqa: E402

L = dg.LANE_LENGTH / math.sqrt(2.0)
LANE_HALF = 4.5
PATH_HALF = 2.0
RIVER_HALF = 4.6
MAP_MIN = -12.0
MAP_MAX = L + 12.0
BASE_EDGE = 20.0
DEFAULT_OUT = os.path.join(HERE, 'out', 'handdrawn', 'map_full.png')
dg.PALETTE['ember'] = [(96, 20, 24), (156, 36, 34), (212, 72, 52), (250, 160, 110)]
dg.TILE_KIND['ember'] = 'water'


def pw(x, z):
    """Toạ độ mặt đất (mét) sang điểm ảnh của tranh."""
    return (dg.ORIGIN_X + dg.PPM * x, dg.ORIGIN_Y - dg.DEEP * z)


def symmetric(x, z):
    """Bốn ảnh của một điểm thuộc phần tám cơ sở: chính nó, đối xứng qua đường giữa, qua tâm bản đồ, qua sông."""
    return [(x, z), (z, x), (L - x, L - z), (L - z, L - x)]


def band(points, half):
    """Đa giác (điểm ảnh) phủ dải rộng 2*half mét quanh đường gấp khúc points (mét); các khớp nối được bo bằng đa giác tròn."""
    polys = []
    for k in range(len(points) - 1):
        (x0, z0), (x1, z1) = points[k], points[k + 1]
        length = math.hypot(x1 - x0, z1 - z0)
        nx = -(z1 - z0) / length * half
        nz = (x1 - x0) / length * half
        polys.append([pw(x0 + nx, z0 + nz), pw(x1 + nx, z1 + nz), pw(x1 - nx, z1 - nz), pw(x0 - nx, z0 - nz)])
    for (x, z) in points:
        polys.append([pw(x + half * math.cos(t * math.pi / 12), z + half * math.sin(t * math.pi / 12)) for t in range(24)])
    return polys


def blob_world(rnd, cx, cz, rx, rz, wobble=0.22, sides=26):
    """Đường viền bầu dục nhấp nhô quanh (cx, cz), trả về toạ độ mét."""
    phases = [rnd.uniform(0, 6.28) for _ in range(3)]
    pts = []
    for k in range(sides):
        t = 2.0 * math.pi * k / sides
        r = 1.0 + wobble * (math.sin(2 * t + phases[0]) * 0.5 + math.sin(3 * t + phases[1]) * 0.3 + math.sin(5 * t + phases[2]) * 0.2)
        pts.append((cx + rx * r * math.cos(t), cz + rz * r * math.sin(t)))
    return pts


def draw_prism(g, world_pts, height_m, seed, top='leaf', face='wall_face'):
    """Khối đứng có đáy là đa giác world_pts (mét): mặt trước đá tối, mặt trên là top (tán cây hoặc đá), viền tối quanh mép trên và chân."""
    lift = height_m * dg.PPM * math.cos(math.radians(56.0))
    base = [pw(x, z) for (x, z) in world_pts]
    xs = [p[0] for p in base]
    ys = [p[1] for p in base]
    box = (int(min(xs)) - 3, int(min(ys) - lift) - 3, int(max(xs)) + 4, int(max(ys)) + 4)
    w = box[2] - box[0]
    h = box[3] - box[1]
    if w <= 0 or h <= 0:
        return
    local = [(x - box[0], y - box[1]) for (x, y) in base]
    face_mask = Image.new('L', (w, h), 0)
    fd = ImageDraw.Draw(face_mask)
    for k in range(0, int(lift) + 1):
        fd.polygon([(x, y - k) for (x, y) in local], fill=255)
    dg.crop_paste(g, face, 128, seed, face_mask, box, 'wall')
    top_mask = Image.new('L', (w, h), 0)
    ImageDraw.Draw(top_mask).polygon([(x, y - lift) for (x, y) in local], fill=255)
    dg.crop_paste(g, top, 96, seed + 3, top_mask, box, 'wall')
    d = ImageDraw.Draw(g.canvas)
    top_pts = [(x, y - lift) for (x, y) in base]
    d.line(top_pts + [top_pts[0]], fill=dg.INK, width=1)
    # Chân vách: chỉ nửa dưới (phía camera) của đường viền đáy là thấy được.
    cy = sum(ys) / len(ys)
    for k in range(len(base)):
        p0 = base[k]
        p1 = base[(k + 1) % len(base)]
        if p0[1] >= cy - 1 and p1[1] >= cy - 1:
            d.line([p0, p1], fill=dg.INK, width=1)
    # Vệt sáng mép trên phía trên trái cho khối có chiều sâu.
    hi = dg.PALETTE[top][3]
    for k in range(len(top_pts)):
        p0 = top_pts[k]
        p1 = top_pts[(k + 1) % len(top_pts)]
        if p0[1] < cy - lift and p1[1] < cy - lift:
            d.line([(p0[0], p0[1] + 1), (p1[0], p1[1] + 1)], fill=hi, width=1)
    return lift


def band_world(points, half):
    """Đa giác (mét) quanh đường gấp khúc points, bề dày 2*half, pháp tuyến ở khớp lấy trung bình hai đoạn kề."""
    left = []
    right = []
    count = len(points)
    for k in range(count):
        normals = []
        if k > 0:
            normals.append((points[k][0] - points[k - 1][0], points[k][1] - points[k - 1][1]))
        if k < count - 1:
            normals.append((points[k + 1][0] - points[k][0], points[k + 1][1] - points[k][1]))
        dx = 0.0
        dz = 0.0
        for (vx, vz) in normals:
            length = math.hypot(vx, vz)
            dx += vx / length
            dz += vz / length
        length = math.hypot(dx, dz)
        nx = -dz / length * half
        nz = dx / length * half
        left.append((points[k][0] + nx, points[k][1] + nz))
        right.append((points[k][0] - nx, points[k][1] - nz))
    return left + list(reversed(right))


def arc_points(cx, cz, radius, a0, a1):
    pts = []
    steps = max(3, int((a1 - a0) / 15.0))
    for k in range(steps + 1):
        t = math.radians(a0 + (a1 - a0) * k / steps)
        pts.append((cx + radius * math.cos(t), cz + radius * math.sin(t)))
    return pts


def mirror_path(path, index):
    out = []
    for (x, z) in path:
        out.append(symmetric(x, z)[index])
    return out


def near_path(x, z, path, dist):
    for k in range(len(path) - 1):
        (x0, z0), (x1, z1) = path[k], path[k + 1]
        vx = x1 - x0
        vz = z1 - z0
        t = ((x - x0) * vx + (z - z0) * vz) / (vx * vx + vz * vz)
        t = max(0.0, min(1.0, t))
        if math.hypot(x - (x0 + vx * t), z - (z0 + vz * t)) < dist:
            return True
    return False


class Props:
    """Vật thể đứng (vách, cây, đá) gom lại rồi vẽ từ xa tới gần (điểm ảnh y tăng dần) để vật gần che vật xa."""

    def __init__(self):
        self.items = []

    def add(self, sort_y, fn):
        self.items.append((sort_y, len(self.items), fn))

    def draw(self):
        for _, _, fn in sorted(self.items):
            fn()


def tree(g, props, x, z, radius):
    a = (x + z) / math.sqrt(2.0)
    b = (z - x) / math.sqrt(2.0)
    props.add(pw(x, z)[1], lambda: dg.draw_bush(g, a, b, radius))


def rock(g, props, x, z, size):
    a = (x + z) / math.sqrt(2.0)
    b = (z - x) / math.sqrt(2.0)
    props.add(pw(x, z)[1], lambda: dg.draw_rock(g, a, b, size))


def cliff(g, props, pts, height, seed, top='leaf', bias=0.0):
    ys = [pw(x, z)[1] for (x, z) in pts]
    props.add(max(ys) - 6 + bias, lambda: draw_prism(g, pts, height, seed, top=top))


# ----- Phần tám cơ sở: tam giác giữa đường trên (x ~ -4), đường giữa (z = x), sông (x + z = L) và nhà xanh -----
# Khối vách phủ cây: (tâm x, tâm z, bán kính x, bán kính z, cao)
CLIFFS = [
    (16.5, 45.0, 3.0, 2.6, 2.0),
    (5.5, 81.0, 2.4, 3.0, 1.8),
    (30.0, 58.0, 2.2, 2.0, 1.6),
]
# Dải vách dài (đường gấp khúc, nửa bề dày, chiều cao): vách ven đường giữa và đường trên có khe làm cửa rừng, vách trong rừng chia lối đi.
RIDGES = [
    ([(15.0, 25.5), (23.0, 33.5)], 0.9, 1.6),
    ([(27.5, 38.0), (35.5, 46.0)], 0.9, 1.6),
    ([(39.5, 50.0), (43.0, 52.5)], 0.9, 1.5),
    ([(3.6, 27.0), (3.6, 39.0)], 0.9, 1.6),
    ([(3.6, 45.0), (3.6, 56.0)], 0.9, 1.6),
    ([(3.6, 69.0), (3.6, 76.0), (6.0, 79.0)], 0.9, 1.6),
    ([(12.0, 30.0), (16.0, 33.0), (16.5, 38.0)], 1.1, 1.9),
    ([(12.5, 50.5), (13.5, 56.0), (18.0, 58.5)], 1.1, 1.9),
    ([(14.0, 74.0), (20.0, 70.0), (26.0, 66.0)], 1.2, 2.0),
    ([(23.0, 43.0), (29.0, 46.5)], 1.0, 1.7),
]
# Vách ôm trại quái: (x, z, bán kính, góc bắt đầu, góc kết thúc) theo độ, phần hở hướng về lối vào.
CAMP_ARCS = [(9.0, 38.0, 4.6, 70.0, 300.0), (24.0, 52.0, 5.0, 10.0, 260.0), (9.0, 62.0, 4.6, 110.0, 350.0)]
# Khoảng trống trại quái: (x, z, bán kính)
CAMPS = [(9.0, 38.0, 3.0), (24.0, 52.0, 3.4), (9.0, 62.0, 3.0)]
# Bụi cỏ (cụm vài bụi): (x, z)
BRUSHES = [(2.6, 58.0), (2.6, 66.0), (27.0, 39.5), (38.0, 52.5), (24.5, 67.0), (12.0, 52.0)]
# Hồ suối trên sông: đặt riêng hai cái (không nhân đối xứng 4 lần).
SPRINGS = [(19.0, L - 19.0), (L - 19.0, 19.0)]


def lane_paths():
    """Ba đường của bản đồ, toạ độ mét. Đường trên và dưới đi sát mép, rẽ ở hai góc còn lại."""
    edge = -4.0
    far = L + 4.0
    top = [(edge, BASE_EDGE - 2.0), (edge, far - 6.0), (edge + 6.0, far), (L - BASE_EDGE + 2.0, far)]
    bot = [(z, x) for (x, z) in top]
    mid = [(BASE_EDGE - 6.0, BASE_EDGE - 6.0), (L - BASE_EDGE + 6.0, L - BASE_EDGE + 6.0)]
    return top, mid, bot


def river_polygon(g, half):
    wob_l = dg.Wobble(g.rnd, 0.9, 6.0)
    wob_r = dg.Wobble(g.rnd, 0.9, 6.0)
    left = []
    right = []
    steps = 160
    for k in range(steps + 1):
        t = -80.0 + 160.0 * k / steps
        cx = L / 2.0 + t / math.sqrt(2.0)
        cz = L / 2.0 - t / math.sqrt(2.0)
        nl = half + wob_l.at(t)
        nr = half + wob_r.at(t + 30)
        left.append(pw(cx - nl / math.sqrt(2.0), cz - nl / math.sqrt(2.0)))
        right.append(pw(cx + nr / math.sqrt(2.0), cz + nr / math.sqrt(2.0)))
    return left + list(reversed(right))


def square(x0, z0, x1, z1):
    return [pw(x0, z0), pw(x1, z0), pw(x1, z1), pw(x0, z1)]


def build(seed):
    g = dg.Ground(seed)
    rnd = g.rnd
    props = Props()
    W, H = dg.WIDTH, dg.HEIGHT

    # 1. Ngoài bản đồ: rừng sâu tối; trong bản đồ: nền cỏ rừng, lốm đốm mảng cỏ sáng và đất.
    g.region([[(0, 0), (W, 0), (W, H), (0, H)]], 'forest', size=96, seed=11)
    g.region([square(MAP_MIN, MAP_MIN, MAP_MAX, MAP_MAX)], 'grass', size=96, seed=21)
    for _ in range(40):
        x = rnd.uniform(0.0, L)
        z = rnd.uniform(x + 7.0, L)
        if x + z < L - 6.0:
            for (sx, sz) in symmetric(x, z):
                pts = blob_world(rnd, sx, sz, rnd.uniform(1.2, 3.0), rnd.uniform(0.8, 2.0))
                g.region([[pw(px, pz) for (px, pz) in pts]], 'dirt', size=96, seed=31, cls_name='dirt')

    # 2. Ba đường: dải đất rộng, giữa là đường lát đá đứt quãng.
    top, mid, bot = lane_paths()
    for path in (top, mid, bot):
        g.region(band(path, LANE_HALF), 'dirt', size=96, seed=33, cls_name='dirt')
    for path in (top, mid, bot):
        for k in range(len(path) - 1):
            (x0, z0), (x1, z1) = path[k], path[k + 1]
            length = math.hypot(x1 - x0, z1 - z0)
            t = 2.0
            while t < length - 2.0:
                seg = min(rnd.uniform(8.0, 15.0), length - 2.0 - t)
                p0 = (x0 + (x1 - x0) * t / length, z0 + (z1 - z0) * t / length)
                p1 = (x0 + (x1 - x0) * (t + seg) / length, z0 + (z1 - z0) * (t + seg) / length)
                g.region(band([p0, p1], PATH_HALF), 'stone', size=128, seed=41 + k, cls_name='stone')
                t += seg + rnd.uniform(2.0, 4.5)

    # 3. Sông chéo: bờ đất, nước; hai hồ suối tròn có bờ đá.
    g.region([river_polygon(g, RIVER_HALF + 1.2)], 'dirt', size=96, seed=71, cls_name='bank')
    g.region([river_polygon(g, RIVER_HALF)], 'water', size=96, seed=72, cls_name='water')
    for (sx, sz) in SPRINGS:
        g.region([[pw(sx + 8.2 * math.cos(t * math.pi / 20), sz + 8.2 * math.sin(t * math.pi / 20)) for t in range(40)]], 'stone', size=128, seed=73, cls_name='ring')
        g.region([[pw(sx + 6.8 * math.cos(t * math.pi / 20), sz + 6.8 * math.sin(t * math.pi / 20)) for t in range(40)]], 'water', size=96, seed=74, cls_name='water')
    # đá bước qua sông ở chỗ ba đường cắt sông
    for (cx, cz) in ((L / 2.0, L / 2.0), (-4.0, L + 4.0), (L + 4.0, -4.0)):
        for k in range(6):
            t = -4.0 + k * 1.6
            sx = cx + t / math.sqrt(2.0) + rnd.uniform(-0.4, 0.4)
            sz = cz + t / math.sqrt(2.0) + rnd.uniform(-0.4, 0.4)
            a = (sx + sz) / math.sqrt(2.0)
            b = (sz - sx) / math.sqrt(2.0)
            dg.blob(g, a, b, 0.55, 0.45, 'stone', size=128, seed=81 + k, cls_name='step', wobble=0.15)

    # 4. Khoảng trống trại quái: nền đất, vòng đá nhỏ.
    for (cx, cz, r) in CAMPS:
        for (sx, sz) in symmetric(cx, cz):
            pts = blob_world(rnd, sx, sz, r, r * 0.85, wobble=0.15)
            g.region([[pw(px, pz) for (px, pz) in pts]], 'dirt', size=96, seed=35, cls_name='camp')

    # 5. Hai nhà: sân lát đá vuông ở hai góc.
    for flip in (False, True):
        x0, z0, x1, z1 = MAP_MIN + 2.0, MAP_MIN + 2.0, BASE_EDGE, BASE_EDGE
        if flip:
            x0, z0, x1, z1 = L - BASE_EDGE, L - BASE_EDGE, MAP_MAX - 2.0, MAP_MAX - 2.0
        g.region([square(x0, z0, x1, z1)], 'stone', size=64, seed=51 + int(flip), cls_name='plaza')
        # dải cỏ chéo trong sân và vòng lát đá sẫm quanh bệ hồi máu
        def T(x, z, flip=flip):
            if flip:
                return (L - x, L - z)
            return (x, z)
        for (gx, gz, r) in ((-6.0, 12.0, 2.6), (12.0, -6.0, 2.6), (-2.0, 16.0, 1.8), (16.0, -2.0, 1.8)):
            cx, cz = T(gx, gz)
            g.region([[pw(px, pz) for (px, pz) in blob_world(rnd, cx, cz, r, r * 0.8)]], 'grass', size=96, seed=22, cls_name='grass')
        for (gx, gz) in ((-4.0, 16.0), (16.0, -4.0), (15.0, 15.0)):
            cx, cz = T(gx, gz)
            ring = [pw(cx + 2.6 * math.cos(t * math.pi / 12), cz + 2.6 * math.sin(t * math.pi / 12)) for t in range(24)]
            g.region([ring], 'wall_top', size=128, seed=57, cls_name='pad')
            dpad = ImageDraw.Draw(g.canvas)
            dpad.polygon(ring, outline=dg.PALETTE['bronze'][3])
            inner = [pw(cx + 1.6 * math.cos(t * math.pi / 12), cz + 1.6 * math.sin(t * math.pi / 12)) for t in range(24)]
            dpad.polygon(inner, fill=dg.PALETTE['bronze'][2], outline=dg.INK)
            gem = dg.PALETTE['pool' if not flip else 'ember']
            core_gem = [pw(cx + 0.8 * math.cos(t * math.pi / 6), cz + 0.8 * math.sin(t * math.pi / 6)) for t in range(12)]
            dpad.polygon(core_gem, fill=gem[2], outline=dg.INK)

    dg.finish(g)
    dg.draw_fountain(g, 3.0, 101)
    dg.draw_fountain(g, dg.LANE_LENGTH - 3.0, 111)

    # 6. Vật đứng: vách phủ cây, cây, bụi, đá.
    seed_k = 0
    for (cx, cz, rx, rz, hgt) in CLIFFS:
        for index, (sx, sz) in enumerate(symmetric(cx, cz)):
            seed_k += 1
            # Ảnh thứ 2 và 4 hoán vị x và z nên bán kính cũng đổi trục.
            rrx, rrz = (rx, rz)
            if index % 2 == 1:
                rrx, rrz = (rz, rx)
            pts = blob_world(rnd, sx, sz, rrx, rrz, wobble=0.25)
            cliff(g, props, pts, hgt, 200 + seed_k)
            for _ in range(3):
                tx = sx + rnd.uniform(-0.6, 0.6) * rrx
                tz = sz + rnd.uniform(-0.6, 0.6) * rrz
                lift_m = hgt * math.cos(math.radians(56.0)) / math.sin(math.radians(56.0))
                tree(g, props, tx, tz + lift_m, rnd.uniform(1.1, 1.6))
    ridge_paths = []
    for (path, half, hgt) in RIDGES:
        ridge_paths.append((path, half))
    for (cx, cz, r, a0, a1) in CAMP_ARCS:
        ridge_paths.append((arc_points(cx, cz, r, a0, a1), 0.8))
    for (path, half) in ridge_paths:
        hgt = 1.8
        for (rp, rh, rhgt) in RIDGES:
            if rp is path:
                hgt = rhgt
        for index in range(4):
            seed_k += 1
            mp = mirror_path(path, index)
            cliff(g, props, band_world(mp, half), hgt * 1.5, 200 + seed_k)
            # vài tán cây mọc trên đỉnh vách cho giống rừng trên núi đá
            lift_m = hgt * 1.5 * math.cos(math.radians(56.0)) / math.sin(math.radians(56.0))
            for k in range(len(mp) - 1):
                (x0, z0), (x1, z1) = mp[k], mp[k + 1]
                n = max(1, int(math.hypot(x1 - x0, z1 - z0) / 1.9))
                for j in range(n):
                    if rnd.random() < 0.85:
                        t = (j + 0.5) / n
                        tree(g, props, x0 + (x1 - x0) * t, z0 + (z1 - z0) * t + lift_m, rnd.uniform(1.0, 1.4))
    for (cx, cz) in BRUSHES:
        for (sx, sz) in symmetric(cx, cz):
            for _ in range(4):
                tree(g, props, sx + rnd.uniform(-1.2, 1.2), sz + rnd.uniform(-1.2, 1.2), rnd.uniform(0.75, 1.0))
    # Cây rải trong rừng, tránh đường, sông, trại và nhà.
    placed = 0
    tries = 0
    while placed < 26 and tries < 4000:
        tries += 1
        x = rnd.uniform(1.0, L / 2.0 - 8.0)
        if x + 8.5 > L - x - 7.5:
            continue
        z = rnd.uniform(x + 8.5, L - x - 7.5)
        if x < 1.5 or (x < BASE_EDGE + 3.0 and z < BASE_EDGE + 3.0):
            continue
        near_camp = False
        for (cx, cz, r) in CAMPS:
            if math.hypot(x - cx, z - cz) < r + 1.5:
                near_camp = True
        for (cx, cz, rx, rz, hgt) in CLIFFS:
            if ((x - cx) / (rx + 1.0)) ** 2 + ((z - cz) / (rz + 1.0)) ** 2 < 1.0:
                near_camp = True
        for (path, half) in ridge_paths:
            if near_path(x, z, path, half + 1.6):
                near_camp = True
        if near_camp:
            continue
        placed += 1
        radius = rnd.uniform(1.0, 1.6)
        for (sx, sz) in symmetric(x, z):
            tree(g, props, sx, sz, radius)
    for _ in range(16):
        x = rnd.uniform(1.0, L / 2.0 - 7.0)
        z = rnd.uniform(x + 7.0, L - x - 7.0)
        size = rnd.uniform(0.35, 0.7)
        for (sx, sz) in symmetric(x, z):
            rock(g, props, sx, sz, size)

    # Đá và bụi lau dọc hai bờ sông (bỏ qua chỗ ba đường cắt sông).
    t = -70.0
    while t < 70.0:
        t += rnd.uniform(2.5, 5.0)
        cx = L / 2.0 + t / math.sqrt(2.0)
        cz = L / 2.0 - t / math.sqrt(2.0)
        if abs(t) < 9.0 or abs(abs(t) - 76.0) < 9.0:
            continue
        side = rnd.choice([-1.0, 1.0])
        off = side * (RIVER_HALF + rnd.uniform(0.3, 1.1))
        bx = cx + off / math.sqrt(2.0)
        bz = cz + off / math.sqrt(2.0)
        if MAP_MIN + 3.0 < bx < MAP_MAX - 3.0 and MAP_MIN + 3.0 < bz < MAP_MAX - 3.0:
            if rnd.random() < 0.5:
                rock(g, props, bx, bz, rnd.uniform(0.35, 0.6))
            else:
                tree(g, props, bx, bz, rnd.uniform(0.6, 0.8))

    # 7. Sân nhà: tường thấp hai mặt trong có cổng cho ba đường, cột đá hai bên mỗi cổng, bệ lõi lục giác giữa sân, ba bệ cổng có viền đồng.
    for team in (0, 1):
        def T(x, z):
            if team == 0:
                return (x, z)
            return (L - x, L - z)

        def box(x0, z0, x1, z1):
            return [T(x0, z0), T(x1, z0), T(x1, z1), T(x0, z1)]

        wall_top = 'wall_top'
        for (x0, z0, x1, z1) in ((BASE_EDGE, 2.0, BASE_EDGE + 1.4, BASE_EDGE - 7.5), (2.0, BASE_EDGE, BASE_EDGE - 7.5, BASE_EDGE + 1.4)):
            cliff(g, props, box(x0, z0, x1, z1), 1.3, 300 + team * 7 + int(x0), top=wall_top)
        for (px_, pz_) in ((BASE_EDGE + 0.7, 1.4), (BASE_EDGE + 0.7, BASE_EDGE - 6.9), (1.4, BASE_EDGE + 0.7), (BASE_EDGE - 6.9, BASE_EDGE + 0.7),
                           (BASE_EDGE + 0.7, -9.6), (-9.6, BASE_EDGE + 0.7)):
            cliff(g, props, box(px_ - 0.9, pz_ - 0.9, px_ + 0.9, pz_ + 0.9), 2.6, 320 + team, top='bronze')
        core = T(10.5, 10.5)
        hexagon = [(core[0] + 3.0 * math.cos(math.radians(60 * k)), core[1] + 3.0 * math.sin(math.radians(60 * k))) for k in range(6)]
        cliff(g, props, hexagon, 0.9, 330 + team, top='wall_top')
        crystal = [(core[0] + 1.3 * math.cos(math.radians(60 * k + 30)), core[1] + 1.3 * math.sin(math.radians(60 * k + 30))) for k in range(6)]
        cliff(g, props, crystal, 3.2, 340 + team, top='pool' if team == 0 else 'ember', bias=40.0)
    # 8. Viền bản đồ: vách cao phủ rừng bốn phía, ngoài nữa là vực rừng tối.
    edge_t = 5.0
    for (x0, z0, x1, z1) in ((MAP_MIN - edge_t, MAP_MAX, MAP_MAX + edge_t, MAP_MAX + edge_t), (MAP_MIN - edge_t, MAP_MIN - edge_t, MAP_MAX + edge_t, MAP_MIN),
                             (MAP_MIN - edge_t, MAP_MIN, MAP_MIN, MAP_MAX), (MAP_MAX, MAP_MIN, MAP_MAX + edge_t, MAP_MAX)):
        x = x0
        while x < x1:
            step = min(rnd.uniform(6.0, 10.0), x1 - x)
            z = z0
            while z < z1:
                stepz = min(rnd.uniform(6.0, 10.0), z1 - z)
                pts = blob_world(rnd, x + step / 2.0, z + stepz / 2.0, step * 0.62, stepz * 0.62, wobble=0.2)
                cliff(g, props, pts, rnd.uniform(2.4, 3.2), 400 + int(x * 7 + z))
                tree(g, props, x + step / 2.0, z + stepz / 2.0 + 2.0, rnd.uniform(1.6, 2.2))
                z += stepz
            x += step

    props.draw()
    return g


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', default=DEFAULT_OUT)
    parser.add_argument('--install', action='store_true')
    parser.add_argument('--seed', type=int, default=20261117)
    args = parser.parse_args()
    g = build(args.seed)
    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    g.canvas.save(args.out)
    print('đã ghi', args.out, g.canvas.size)
    mini = dg.make_minimap(g.canvas)
    mini_path = os.path.join(os.path.dirname(args.out), 'minimap_full.png')
    mini.save(mini_path)
    if args.install:
        shutil.copyfile(args.out, os.path.join(dg.RESOURCES, 'ground_mid.bytes'))
        shutil.copyfile(mini_path, os.path.join(dg.RESOURCES, 'minimap_mid.bytes'))
        print('đã chép ground_mid và minimap_mid vào Resources/PixelArt')


if __name__ == '__main__':
    main()
