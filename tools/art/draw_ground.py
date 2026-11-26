# Vẽ mặt đất đường giữa bằng pixel art từng vùng có chủ đích, cùng phong cách với trụ và lính vẽ tay (bảng màu ít bậc, mép dứt khoát, vữa và viền
# một điểm ảnh). Thay cho bản nền dựng từ ảnh chụp (bake-midlane.py) vốn loang và nhiễu hạt, không thể làm sắc nét bằng xử lý hậu kỳ.
#
# Hình học khớp luật chơi và PixelMap: toạ độ hành lang (a dọc theo đường giữa, b ngang) đổi sang điểm ảnh bằng
#   px = Ox + 20 * (a cos45 - b sin45),  py = Oy - 20 sin56 * (a sin45 + b cos45)   (a, b tính bằng mét, gốc (Ox, Oy) = (590,71; 2028,8)).
# Mọi hình vẽ trong toạ độ hành lang rồi chiếu sang điểm ảnh, nên đường giữa chạy chéo 45 độ như bản gốc.
#
# Các lớp (vẽ từ dưới lên): rừng rậm ngoài hành lang -> cỏ -> viền đất -> đường lát đá giữa làn -> sông cắt ngang giữa làn -> vách đá dọc hai mép làn
# (có cửa vào rừng) -> bụi cây và đá tảng -> hai bệ hồi máu ở hai đầu. Mỗi chất liệu lát một ô hoa văn dựng sẵn (đá phiến có vữa một điểm ảnh, cỏ có
# chồi, đất có sỏi, nước có sóng, tán lá) và được lốm đốm sáng tối bằng vài vùng nhiễu lớn; viền tối một điểm ảnh ở chỗ các chất liệu giáp nhau.
#
# Cách chạy: python draw_ground.py [--out <png>] [--install] [--seed 20261116]
import argparse
import math
import os
import random
import shutil
from PIL import Image, ImageChops, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
RESOURCES = os.path.normpath(os.path.join(HERE, '..', '..', 'client', 'MobaClient', 'Assets', 'Resources', 'PixelArt'))
DEFAULT_OUT = os.path.join(HERE, 'out', 'handdrawn', 'ground_mid.png')

WIDTH = 3218
HEIGHT = 2369
ORIGIN_X = 590.71
ORIGIN_Y = 2028.8
PPM = 20.0
DEEP = PPM * math.sin(math.radians(56.0))
C45 = math.cos(math.radians(45.0))
S45 = math.sin(math.radians(45.0))
LANE_LENGTH = 144.0

# ----- Bảng màu: 4 bậc mỗi chất liệu, từ tối tới sáng -----
PALETTE = {
    'forest': [(13, 27, 21), (21, 44, 30), (33, 66, 40), (50, 92, 52)],
    'grass': [(34, 66, 36), (52, 94, 44), (76, 124, 56), (108, 154, 72)],
    'dirt': [(78, 58, 38), (108, 82, 52), (140, 108, 68), (172, 136, 88)],
    'stone': [(40, 48, 56), (66, 78, 88), (98, 112, 122), (134, 148, 156)],
    'wall_top': [(70, 80, 90), (102, 114, 124), (138, 150, 158), (176, 186, 190)],
    'wall_face': [(24, 30, 38), (38, 46, 56), (54, 64, 76), (74, 86, 98)],
    'water': [(16, 50, 64), (24, 76, 92), (38, 108, 122), (84, 160, 172)],
    'bronze': [(60, 42, 20), (104, 76, 36), (150, 112, 54), (204, 164, 92)],
    'pool': [(24, 96, 128), (44, 146, 178), (96, 202, 224), (190, 240, 250)],
    'leaf': [(22, 52, 30), (36, 82, 42), (58, 116, 54), (92, 156, 74)],
}
INK = (11, 15, 18)
TILE_KIND = {'wall_top': 'stone', 'wall_face': 'stone', 'forest': 'leaf', 'pool': 'water', 'bronze': 'stone'}


def project(a, b):
    """Toạ độ hành lang (mét) sang điểm ảnh của tranh."""
    x = ORIGIN_X + PPM * (a * C45 - b * S45)
    y = ORIGIN_Y - DEEP * (a * S45 + b * C45)
    return (x, y)


class Wobble:
    """Dao động trơn một chiều dựng từ vài sóng sin có pha ngẫu nhiên, để mép vùng không thẳng như thước."""

    def __init__(self, rnd, amplitude, scale):
        self.amplitude = amplitude
        self.waves = [(rnd.uniform(0.6, 1.6) / scale * (k + 1), rnd.uniform(0, 6.28), 1.0 / (k + 1)) for k in range(4)]

    def at(self, t):
        total = 0.0
        norm = 0.0
        for freq, phase, weight in self.waves:
            total += math.sin(t * freq + phase) * weight
            norm += weight
        return self.amplitude * total / norm


# ----- Ô hoa văn -----

def tone_tile(kind, size, seed):
    """Ô L giá trị 0 tới 4: 0 viền tối, 1 lệch tối, 2 trung tính, 3 lệch sáng, 4 nhấn sáng."""
    rnd = random.Random(seed)
    tile = Image.new('L', (size, size), 2)
    px = tile.load()
    if kind == 'stone':
        # Phiến đá không đều (ô Voronoi lát được): vữa một điểm ảnh giữa hai phiến, mép trên trái sáng, vài vết nứt.
        count = 18
        seeds = [(rnd.uniform(0, size), rnd.uniform(0, size)) for _ in range(count)]
        shades = [rnd.choice([1, 2, 2, 2, 3]) for _ in range(count)]
        for y in range(size):
            for x in range(size):
                best = None
                second = None
                for index, (sx, sy) in enumerate(seeds):
                    dx = abs(x - sx)
                    dy = abs(y - sy)
                    if dx > size / 2.0:
                        dx = size - dx
                    if dy > size / 2.0:
                        dy = size - dy
                    d = math.sqrt(dx * dx + dy * dy * 1.25)
                    if best is None or d < best[0]:
                        second = best
                        best = (d, index, x - sx, y - sy)
                    elif second is None or d < second[0]:
                        second = (d, index, 0, 0)
                gap = second[0] - best[0]
                if gap < 1.5:
                    px[x, y] = 0
                elif gap < 2.7 and best[2] + best[3] < 0:
                    px[x, y] = 4
                elif gap < 2.7:
                    px[x, y] = 1
                else:
                    px[x, y] = shades[best[1]]
        for _ in range(size * size // 220):
            tx = rnd.randrange(size)
            ty = rnd.randrange(size)
            if px[tx, ty] in (2, 3):
                px[tx, ty] = 1
    elif kind == 'grass':
        for _ in range(int(size * size * 0.04)):
            tx = rnd.randrange(size)
            ty = rnd.randrange(size)
            px[tx, ty] = 3
            px[tx, (ty + 1) % size] = 3
            px[tx, (ty - 1) % size] = 4
        for _ in range(int(size * size * 0.03)):
            px[rnd.randrange(size), rnd.randrange(size)] = 1
    elif kind == 'dirt':
        for _ in range(int(size * size * 0.05)):
            px[rnd.randrange(size), rnd.randrange(size)] = rnd.choice([1, 3])
        for _ in range(size // 3):
            tx = rnd.randrange(size)
            ty = rnd.randrange(size)
            px[tx, ty] = 4
            px[(tx + 1) % size, ty] = 3
            px[tx, (ty + 1) % size] = 1
    elif kind == 'water':
        for ty in range(0, size, 6):
            for _ in range(3):
                tx = rnd.randrange(size)
                for k in range(rnd.randint(4, 9)):
                    px[(tx + k) % size, (ty + rnd.randint(0, 1)) % size] = 3
                    px[(tx + k + 2) % size, (ty + 2) % size] = 1
    elif kind == 'leaf':
        for _ in range(int(size * size * 0.014)):
            cx = rnd.randrange(size)
            cy = rnd.randrange(size)
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    px[(cx + dx) % size, (cy + dy) % size] = 3
            px[(cx + 2) % size, (cy + 1) % size] = 1
            px[(cx + 1) % size, (cy + 2) % size] = 1
            px[(cx - 1) % size, (cy - 1) % size] = 4
    return tile


def colorize(tone, palette, shift=0):
    """Ô L (0 tới 4) sang ô RGB: 0 là viền tối, 1 tới 3 là bậc tương ứng cộng shift, 4 là bậc sáng nhất."""
    chan = []
    for c in range(3):
        lut = []
        for v in range(256):
            if v == 0:
                lut.append(int(palette[0][c] * 0.6))
            elif v >= 4:
                lut.append(palette[3][c])
            else:
                lut.append(palette[max(0, min(3, v - 1 + shift))][c])
        chan.append(tone.point(lut))
    return Image.merge('RGB', chan)


def texture(name, size, seed, shift=0):
    tile = colorize(tone_tile(TILE_KIND.get(name, name), size, seed), PALETTE[name], shift)
    full = Image.new('RGB', (WIDTH, HEIGHT))
    for y in range(0, HEIGHT, size):
        for x in range(0, WIDTH, size):
            full.paste(tile, (x, y))
    return full


class Ground:
    def __init__(self, seed):
        self.rnd = random.Random(seed)
        self.canvas = Image.new('RGB', (WIDTH, HEIGHT), PALETTE['forest'][0])
        self.cls = Image.new('L', (WIDTH, HEIGHT), 0)
        self.textures = {}
        self.mottle = self.make_mottle()
        self.class_ids = {}

    def make_mottle(self):
        """Mặt nạ lốm đốm lớn: vùng sáng hơn một bậc rải rác để mảng chất liệu không đều màu."""
        noise = Image.effect_noise((WIDTH // 4, HEIGHT // 4), 64)
        noise = noise.filter(ImageFilter.GaussianBlur(7)).resize((WIDTH, HEIGHT), Image.BILINEAR)
        low, high = noise.getextrema()
        mid = (low + high) // 2
        return noise.point(lambda v: 255 if v > mid + 1 else 0)

    def tex(self, name, size=96, seed=1):
        key = (name, size, seed)
        if key not in self.textures:
            base = texture(name, size, seed, 0)
            light = texture(name, size, seed + 17, 1)
            base.paste(light, mask=self.mottle)
            self.textures[key] = base
        return self.textures[key]

    def class_id(self, name):
        if name not in self.class_ids:
            self.class_ids[name] = len(self.class_ids) + 1
        return self.class_ids[name]

    def region(self, polygons, name, size=96, seed=1, cls_name=None):
        """Tô các đa giác (toạ độ điểm ảnh) bằng ô hoa văn của chất liệu name."""
        mask = Image.new('L', (WIDTH, HEIGHT), 0)
        draw = ImageDraw.Draw(mask)
        for poly in polygons:
            draw.polygon(poly, fill=255)
        self.canvas.paste(self.tex(name, size, seed), mask=mask)
        self.cls.paste(self.class_id(cls_name or name), mask=mask)
        return mask

    def strip(self, a0, a1, b_of, name, size=96, seed=1, step=0.5, cls_name=None):
        """Dải dọc hành lang giữa a0 và a1: b_of(a) trả về (b dưới, b trên) tại a."""
        upper = []
        lower = []
        a = a0
        while a <= a1 + 1e-6:
            lo, hi = b_of(a)
            upper.append(project(a, hi))
            lower.append(project(a, lo))
            a += step
        return self.region([upper + list(reversed(lower))], name, size=size, seed=seed, cls_name=cls_name)


def crop_paste(g, name, size, seed, mask, box, cls_name=None):
    """Dán ô hoa văn của chất liệu name vào hộp box (trái, trên, phải, dưới) theo mặt nạ mask nhỏ có cùng kích thước hộp."""
    box = (max(0, box[0]), max(0, box[1]), min(WIDTH, box[2]), min(HEIGHT, box[3]))
    g.canvas.paste(g.tex(name, size, seed).crop(box), (box[0], box[1]), mask)
    if cls_name is not None:
        g.cls.paste(g.class_id(cls_name), (box[0], box[1]), mask)


def blob(g, a, b, ra, rb, name, size=96, seed=1, cls_name=None, wobble=0.25, angle=0.0):
    """Mảng chất liệu hình bầu dục nhấp nhô quanh (a, b) trên mặt đất, bán kính ra theo trục a và rb theo trục b."""
    rnd = g.rnd
    pts = []
    sides = 22
    phases = [rnd.uniform(0, 6.28) for _ in range(3)]
    for k in range(sides):
        t = 2.0 * math.pi * k / sides
        r = 1.0 + wobble * (math.sin(2 * t + phases[0]) * 0.5 + math.sin(3 * t + phases[1]) * 0.3 + math.sin(5 * t + phases[2]) * 0.2)
        la = ra * r * math.cos(t)
        lb = rb * r * math.sin(t)
        pts.append(project(a + la * math.cos(angle) - lb * math.sin(angle), b + la * math.sin(angle) + lb * math.cos(angle)))
    xs = [p[0] for p in pts]
    ys = [p[1] for p in pts]
    box = (int(min(xs)) - 2, int(min(ys)) - 2, int(max(xs)) + 3, int(max(ys)) + 3)
    mask = Image.new('L', (box[2] - box[0], box[3] - box[1]), 0)
    ImageDraw.Draw(mask).polygon([(x - box[0], y - box[1]) for (x, y) in pts], fill=255)
    crop_paste(g, name, size, seed, mask, box, cls_name or name)


def draw_wall(g, a0, a1, b0, b1, height_m, seed):
    """Vách đá: hộp dài a0..a1, dày b0..b1, cao height_m. Mặt trước (quay về camera) tối, mặt trên sáng, viền tối quanh."""
    lift = height_m * PPM * math.cos(math.radians(56.0))
    corners = [project(a0, b0), project(a1, b0), project(a1, b1), project(a0, b1)]
    xs = [c[0] for c in corners]
    ys = [c[1] for c in corners]
    box = (int(min(xs)) - 3, int(min(ys) - lift) - 3, int(max(xs)) + 4, int(max(ys)) + 4)
    w = box[2] - box[0]
    h = box[3] - box[1]

    def local(pts, dy=0.0):
        return [(x - box[0], y - dy - box[1]) for (x, y) in pts]

    face = Image.new('L', (w, h), 0)
    fd = ImageDraw.Draw(face)
    for k in range(0, int(lift) + 1):
        fd.polygon(local(corners, k), fill=255)
    crop_paste(g, 'wall_face', 128, seed, face, box, 'wall')
    top = Image.new('L', (w, h), 0)
    ImageDraw.Draw(top).polygon(local(corners, lift), fill=255)
    crop_paste(g, 'wall_top', 128, seed + 3, top, box, 'wall')
    outline = ImageDraw.Draw(g.canvas)
    top_pts = [(x, y - lift) for (x, y) in corners]
    outline.line(top_pts + [top_pts[0]], fill=INK, width=1)
    outline.line([corners[0], corners[1]], fill=INK, width=1)
    outline.line([corners[0], top_pts[0]], fill=INK, width=1)
    outline.line([corners[1], top_pts[1]], fill=INK, width=1)


def draw_bush(g, a, b, radius):
    """Bụi cây: các vòng tròn lá chồng nhau có điểm sáng phía trên trái và bóng tối phía dưới phải, viền tối quanh."""
    rnd = g.rnd
    d = ImageDraw.Draw(g.canvas)
    leaf = PALETTE['leaf']
    x0, y0 = project(a, b)
    rx = radius * PPM
    ry = radius * DEEP
    puffs = []
    for _ in range(5):
        puffs.append((x0 + rnd.uniform(-0.55, 0.55) * rx, y0 + rnd.uniform(-0.7, 0.4) * ry, rnd.uniform(0.55, 0.9)))
    for (cx, cy, s) in puffs:
        d.ellipse((cx - rx * s - 1, cy - ry * s - 1 - ry * 0.3, cx + rx * s + 1, cy + ry * s + 1 - ry * 0.3), fill=INK)
    for (cx, cy, s) in puffs:
        d.ellipse((cx - rx * s, cy - ry * s - ry * 0.3, cx + rx * s, cy + ry * s - ry * 0.3), fill=leaf[1])
    for (cx, cy, s) in puffs:
        d.ellipse((cx - rx * s * 0.8, cy - ry * s * 0.85 - ry * 0.3, cx + rx * s * 0.55, cy + ry * s * 0.45 - ry * 0.3), fill=leaf[2])
    for (cx, cy, s) in puffs:
        d.ellipse((cx - rx * s * 0.55, cy - ry * s * 0.7 - ry * 0.3, cx + rx * s * 0.1, cy - ry * s * 0.05 - ry * 0.3), fill=leaf[3])
    for _ in range(6):
        px_ = x0 + rnd.uniform(-0.8, 0.5) * rx
        py_ = y0 + rnd.uniform(-1.0, 0.0) * ry
        d.point((px_, py_), fill=PALETTE['leaf'][3])


def draw_rock(g, a, b, size_m):
    """Đá tảng: đa giác bốn đến sáu cạnh với mặt trên sáng, mặt trước tối, viền tối."""
    rnd = g.rnd
    d = ImageDraw.Draw(g.canvas)
    x0, y0 = project(a, b)
    rx = size_m * PPM
    ry = size_m * DEEP * 0.8
    height = size_m * 11.0
    pts = []
    for k in range(6):
        t = 2.0 * math.pi * k / 6 + rnd.uniform(-0.2, 0.2)
        pts.append((x0 + math.cos(t) * rx * rnd.uniform(0.75, 1.0), y0 + math.sin(t) * ry * rnd.uniform(0.75, 1.0)))
    front = pts
    top = [(x, y - height) for (x, y) in pts]
    face = PALETTE['wall_face']
    topc = PALETTE['wall_top']
    for k in range(0, int(height) + 1):
        d.polygon([(x, y - k) for (x, y) in pts], fill=face[1] if k < height * 0.6 else face[2])
    d.polygon(top, fill=topc[1])
    inner = [(x0 + (x - x0) * 0.62, y0 - height + (y - y0) * 0.62) for (x, y) in pts]
    d.polygon(inner, fill=topc[2])
    d.line(top + [top[0]], fill=INK, width=1)
    d.line([front[0], front[1], front[2], front[3]], fill=INK, width=1)


def draw_fountain(g, a, seed):
    """Bệ hồi máu bát giác: nền đá, vòng đồng phẳng có viền sáng tối, hồ nước xanh có sóng, bốn khối đồng ở góc."""
    b = 0.0

    def octagon(radius):
        return [project(a + radius * math.cos(math.radians(22.5 + 45 * k)), b + radius * math.sin(math.radians(22.5 + 45 * k))) for k in range(8)]

    def circle(radius):
        return [project(a + radius * math.cos(2.0 * math.pi * k / 40), b + radius * math.sin(2.0 * math.pi * k / 40)) for k in range(40)]

    g.region([octagon(4.7)], 'stone', size=128, seed=seed, cls_name='plinth')
    d = ImageDraw.Draw(g.canvas)
    bronze = PALETTE['bronze']
    d.polygon(octagon(4.7), outline=INK)
    d.polygon(octagon(4.35), fill=bronze[2], outline=INK)
    d.polygon(octagon(3.95), fill=bronze[1], outline=INK)
    g.region([octagon(3.75)], 'stone', size=128, seed=seed + 2, cls_name='plinth')
    d = ImageDraw.Draw(g.canvas)
    d.polygon(circle(3.2), fill=bronze[2], outline=INK)
    d.polygon(circle(3.0), fill=bronze[0], outline=INK)
    g.region([circle(2.85)], 'pool', size=96, seed=seed + 4, cls_name='pool')
    d = ImageDraw.Draw(g.canvas)
    for k in range(8):
        ang = math.radians(22.5 + 45 * k)
        cx, cy = project(a + 4.5 * math.cos(ang), b + 4.5 * math.sin(ang))
        d.rectangle((cx - 4, cy - 3, cx + 4, cy + 3), fill=bronze[3], outline=INK)
        d.line((cx - 3, cy - 2, cx + 3, cy - 2), fill=bronze[3])
        d.rectangle((cx - 3, cy - 1, cx + 3, cy + 2), fill=bronze[2])


def build(seed):
    g = Ground(seed)
    rnd = g.rnd
    edge_a = Wobble(rnd, 0.8, 9.0)
    edge_b = Wobble(rnd, 0.9, 7.0)
    path_a = Wobble(rnd, 0.9, 5.0)
    path_b = Wobble(rnd, 0.95, 6.0)

    # 1. Rừng rậm phủ toàn tranh.
    g.region([[(0, 0), (WIDTH, 0), (WIDTH, HEIGHT), (0, HEIGHT)]], 'forest', size=96, seed=11)
    # 2. Cỏ: hành lang rộng 8 mét mỗi bên có mép nhấp nhô.
    g.strip(-6.0, LANE_LENGTH + 6.0, lambda a: (-8.0 + edge_a.at(a), 8.0 + edge_b.at(a + 40)), 'grass', seed=21)
    # 3. Đất: dải rộng giữa làn, đứt quãng bằng các mảng cỏ.
    g.strip(2.0, LANE_LENGTH - 2.0, lambda a: (-4.2 + path_a.at(a), 4.2 + path_b.at(a + 17)), 'dirt', seed=31)
    # 4. Đường lát đá: hẹp rộng theo nhịp, đứt thành các đoạn.
    a = 4.0
    seg = 0
    while a < LANE_LENGTH - 4.0:
        length = rnd.uniform(9.0, 17.0)
        gap = rnd.uniform(1.5, 4.5)
        a1 = min(a + length, LANE_LENGTH - 4.0)
        wa = Wobble(rnd, 0.8, 4.0)
        wb = Wobble(rnd, 0.8, 4.0)
        g.strip(a, a1, lambda t, a=a, wa=wa, wb=wb: (-2.1 + wa.at(t) - 0.0, 2.1 + wb.at(t)), 'stone', size=128, seed=41 + seg, step=0.4)
        a = a1 + gap
        seg += 1
    # 5. Mảng đất, mảng cỏ lẻ ở rìa.
    for _ in range(46):
        ca = rnd.uniform(4.0, LANE_LENGTH - 4.0)
        cb = rnd.choice([-1, 1]) * rnd.uniform(3.2, 6.8)
        blob(g, ca, cb, rnd.uniform(0.8, 2.2), rnd.uniform(0.6, 1.4), 'dirt', seed=61, angle=rnd.uniform(0, 3.14))
    # 6. Sông cắt ngang giữa làn quanh a = 72: bờ đất ngoài, nước trong.
    for half, name, sd in ((5.4, 'dirt', 71), (4.2, 'water', 72)):
        # Sông chạy suốt bề ngang tranh (vuông góc với đường giữa), không cụt ở mép hành lang.
        left = [project(72.0 - half + 1.1 * edge_a.at(bb * 3.0), bb) for bb in [x * 0.5 - 60.0 for x in range(0, 241)]]
        right = [project(72.0 + half + 1.1 * edge_b.at(bb * 3.0), bb) for bb in [x * 0.5 - 60.0 for x in range(240, -1, -1)]]
        g.region([left + right], name, size=96, seed=sd, cls_name=name)
    # đá bước qua sông
    for k in range(7):
        sa = 72.0 + rnd.uniform(-2.2, 2.2)
        sb = -4.5 + k * 1.5 + rnd.uniform(-0.3, 0.3)
        blob(g, sa, sb, 0.55, 0.45, 'stone', size=128, seed=81 + k, cls_name='step', wobble=0.15)
    # Viền giữa các chất liệu phẳng trước khi vẽ vật thể đứng (vách, bụi, đá), để viền không cắt ngang chúng.
    finish(g)
    # 7. Vách đá dọc hai mép làn, đối xứng tâm qua giữa sông (a = 72, b = 0) như bản đồ MOBA chuẩn: nửa xanh vẽ theo danh sách,
    # nửa đỏ là ảnh xoay 180 độ (a -> 144 - a, b -> -b). Khe giữa các đoạn vách là cửa vào rừng.
    walls = [(1, 9.0, 21.0), (1, 27.0, 41.0), (1, 47.0, 63.0), (-1, 11.0, 24.0), (-1, 30.0, 44.0), (-1, 50.0, 63.5)]
    for side, a0, a1 in walls:
        for mirrored in (False, True):
            s_side = -side if mirrored else side
            b_lo, b_hi = sorted((s_side * 5.6, s_side * 7.4))
            if mirrored:
                draw_wall(g, LANE_LENGTH - a1, LANE_LENGTH - a0, b_lo, b_hi, 1.4, 191 + int(a0))
            else:
                draw_wall(g, a0, a1, b_lo, b_hi, 1.4, 91 + int(a0))

    def both(fn, a, b, *rest):
        fn(g, a, b, *rest)
        fn(g, LANE_LENGTH - a, -b, *rest)

    # 8. Bụi cỏ hai bên bờ sông (chỗ phục kích giữa đường), tán cây rừng ngoài vách, bụi lẻ ven làn; tất cả đối xứng tâm.
    for da, db in ((-0.9, 0.0), (0.0, 0.8), (0.9, 0.1), (0.2, -0.7)):
        both(draw_bush, 63.0 + da, 7.4 + db, 1.0)
        both(draw_bush, 64.5 + da, -7.6 + db, 1.0)
    for _ in range(90):
        ca = rnd.uniform(0.0, 72.0)
        cb = rnd.choice([-1, 1]) * rnd.uniform(8.6, 22.0)
        if abs(ca - 72.0) > 7.0:
            both(draw_bush, ca, cb, rnd.uniform(1.2, 2.2))
    for _ in range(18):
        ca = rnd.uniform(4.0, 70.0)
        cb = rnd.choice([-1, 1]) * rnd.uniform(4.6, 5.4)
        both(draw_bush, ca, cb, rnd.uniform(0.6, 0.9))
    for _ in range(14):
        ca = rnd.uniform(4.0, 70.0)
        cb = rnd.choice([-1, 1]) * rnd.uniform(3.4, 5.0)
        both(draw_rock, ca, cb, rnd.uniform(0.35, 0.7))
    # Hoa nhỏ rải trên cỏ: chấm hai điểm ảnh màu hồng, trắng, vàng.
    dflower = ImageDraw.Draw(g.canvas)
    for _ in range(420):
        fa = rnd.uniform(0.0, LANE_LENGTH)
        fb = rnd.choice([-1, 1]) * rnd.uniform(4.0, 8.0)
        fx, fy = project(fa, fb)
        if g.cls.getpixel((int(fx), int(fy))) == g.class_id('grass'):
            colour = rnd.choice([(232, 120, 170), (240, 240, 230), (236, 208, 90)])
            dflower.point((fx, fy), fill=colour)
            dflower.point((fx + 1, fy), fill=colour)
    # 9. Hai bệ hồi máu ở hai đầu hành lang.
    draw_fountain(g, 3.0, 101)
    draw_fountain(g, LANE_LENGTH - 3.0, 111)
    return g


def finish(g):
    """Viền tối một điểm ảnh ở chỗ chất liệu đổi."""
    cls = g.cls
    edge = Image.new('L', cls.size, 0)
    for dx, dy in ((1, 0), (0, 1)):
        diff = ImageChops.difference(cls, ImageChops.offset(cls, dx, dy)).point(lambda v: 255 if v else 0)
        edge = ImageChops.lighter(edge, diff)
    dark = Image.new('RGB', cls.size, INK)
    g.canvas.paste(Image.blend(g.canvas, dark, 0.55), mask=edge)
    return g.canvas


def make_minimap(canvas):
    """Bản đồ nhỏ 248 x 248 nhìn từ trên xuống: cửa sổ 112 mét khớp hằng số của Minimap.cs (WorldMinX -5,088; WorldMaxZ 106,912)."""
    world_min_x = -5.088
    world_max_z = 106.912
    side = 112.0
    # Hằng số của Minimap.cs tính so với gốc hành lang (luật chơi 0, 0), nên cộng thêm điểm ảnh gốc của hành lang.
    x0 = ORIGIN_X + world_min_x * PPM
    y0 = ORIGIN_Y - world_max_z * DEEP
    x1 = x0 + side * PPM
    y1 = y0 + side * DEEP
    padded = Image.new('RGB', (int(x1 - x0) + 4, int(y1 - y0) + 4), PALETTE['forest'][0])
    padded.paste(canvas, (int(-x0), int(-y0)))
    window = padded.crop((0, 0, int(x1 - x0), int(y1 - y0)))
    mini = window.resize((248, 248), Image.BOX)
    return mini.quantize(colors=64, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', default=DEFAULT_OUT)
    parser.add_argument('--install', action='store_true')
    parser.add_argument('--seed', type=int, default=20261116)
    args = parser.parse_args()
    ground = build(args.seed)
    image = ground.canvas
    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    image.save(args.out)
    print('đã ghi', args.out, image.size)
    mini = make_minimap(image)
    mini_path = os.path.join(os.path.dirname(args.out), 'minimap_mid.png')
    mini.save(mini_path)
    if args.install:
        shutil.copyfile(args.out, os.path.join(RESOURCES, 'ground_mid.bytes'))
        shutil.copyfile(mini_path, os.path.join(RESOURCES, 'minimap_mid.bytes'))
        print('đã chép ground_mid và minimap_mid vào Resources/PixelArt')


if __name__ == '__main__':
    main()
