# Vẽ trụ kiểu 3D chếch của LMHT bằng pixel art, đặt từng điểm ảnh có chủ đích (không kết xuất mờ rồi lấy mẫu như bản Blender đã bị bác).
#
# Cách làm: dựng trụ bằng các khối lồi (lăng trụ tám cạnh thu nhỏ dần, hộp xoay, tinh thể sáu cạnh nghiêng), rồi cho mỗi điểm ảnh của ảnh cuối
# bắn một tia song song theo đúng camera của game (nghiêng 56 độ, 20 điểm ảnh một mét ngang, 16,6 theo chiều sâu, 11,2 theo chiều cao) tại chính
# tâm điểm ảnh, không lấy trung bình nên mép sắc nét tuyệt đối. Màu chỉ lấy từ vài dải màu cố định (đá, đồng, tinh thể), tô bóng ba đến năm bậc
# theo hướng sáng từ trên trái. Vữa giữa các lớp đá là đường rộng đúng một điểm ảnh (đánh dấu ở chỗ chỉ số lớp đổi giữa hai điểm ảnh kề nhau
# nên không bao giờ đứt đoạn), rồi viền chọn lọc: viền tối quanh hình và giữa các khối ở xa, viền sáng mảnh ở mép trên trái của khối đồng.
#
# Tham chiếu hình dáng: hai ảnh replay LMHT người dùng gửi (trụ đá xám thon dần, đế tròn, dải đồng, vương miện đồng trên đỉnh, cột đồng đỡ tinh thể).
#
# Cách chạy: python draw_tower.py [--out <thư mục>] [--preview <png>] [--install]
#   mặc định chỉ ghi ra --out (tools/art/out/handdrawn); --install chép vào Assets/Resources/PixelArt kèm tower_info.json (pivot).
import argparse
import json
import math
import os
import shutil
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_OUT = os.path.join(HERE, 'out', 'handdrawn')
RESOURCES = os.path.normpath(os.path.join(HERE, '..', '..', 'client', 'MobaClient', 'Assets', 'Resources', 'PixelArt'))

PITCH = math.radians(56.0)
CY = math.cos(PITCH)
SZ = math.sin(PITCH)
PPM = 20.0 * 0.935
SOFT = False
SCALE_K = 1.0
BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]


def set_soft64(factor=1.28):
    """Chế độ mềm cỡ 64: phóng toàn bộ factor lần (tướng 50 lên 64 điểm ảnh), chuyển bậc sáng có dither ở ranh giới và viền màu thay viền đen."""
    global PPM, SOFT, SCALE_K
    PPM = 20.0 * 0.935 * factor
    SOFT = True
    SCALE_K = factor
DIRECTION = (0.0, -SZ, CY)
LIGHT = (-0.52, 0.72, -0.46)

# ----- Bảng màu: mỗi dải là các bậc từ tối tới sáng -----
STONE = [(20, 25, 31), (34, 42, 50), (54, 64, 73), (80, 92, 102), (114, 128, 138)]
STONE_LIGHT = [(50, 59, 68), (78, 90, 100), (108, 121, 131), (146, 160, 169), (192, 204, 211)]
BRONZE = [(46, 32, 16), (82, 58, 28), (120, 88, 44), (162, 126, 64), (208, 172, 100)]
CRYSTAL_BLUE = [(16, 66, 118), (32, 106, 170), (60, 160, 224), (128, 212, 248), (226, 248, 255)]
CRYSTAL_RED = [(84, 12, 24), (138, 22, 40), (204, 50, 60), (246, 118, 108), (255, 226, 214)]
MOSS = [(18, 28, 22), (30, 46, 33), (50, 72, 48), (78, 106, 68), (110, 138, 90)]
DARK = (13, 17, 21)
OUTLINE = (11, 14, 18)


def normalize(v):
    length = math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2])
    return (v[0] / length, v[1] / length, v[2] / length)


LIGHT_N = normalize(LIGHT)


# ----- Khối lồi: tập mặt phẳng n.p <= d -----

class Solid:
    def __init__(self, planes, bounds, material, name):
        self.planes = planes
        self.bounds = bounds
        self.material = material
        self.name = name


def plane(n, d):
    nn = normalize(n)
    length = math.sqrt(n[0] * n[0] + n[1] * n[1] + n[2] * n[2])
    return (nn[0], nn[1], nn[2], d / length)


def frustum(cx, cz, r0, r1, y0, y1, sides, rotation, material, name, extra=0.0):
    """Lăng trụ đều nhiều cạnh thu nhỏ dần: bán kính ngoại tiếp r0 ở đáy y0, r1 ở đỉnh y1, một cạnh hướng theo rotation (radian)."""
    a0 = r0 * math.cos(math.pi / sides)
    a1 = r1 * math.cos(math.pi / sides)
    k = (a1 - a0) / (y1 - y0)
    planes = [plane((0.0, 1.0, 0.0), y1), plane((0.0, -1.0, 0.0), -y0)]
    for i in range(sides):
        theta = rotation + 2.0 * math.pi * i / sides
        c = math.cos(theta)
        s = math.sin(theta)
        n = (c, -k, s)
        d = a0 - k * y0 + cx * c + cz * s
        planes.append(plane(n, d))
    rmax = max(r0, r1) + extra
    bounds = (cx - rmax, cx + rmax, y0, y1, cz - rmax, cz + rmax)
    return Solid(planes, bounds, material, name)


def box(cx, cy, cz, hx, hy, hz, rotation, material, name):
    """Hộp xoay quanh trục đứng một góc rotation: nửa kích thước hx theo trục tiếp tuyến, hy theo chiều cao, hz theo trục xuyên tâm."""
    c = math.cos(rotation)
    s = math.sin(rotation)
    ex = (c, 0.0, s)
    ez = (-s, 0.0, c)
    planes = []
    for sign in (1.0, -1.0):
        n = (ex[0] * sign, 0.0, ex[2] * sign)
        planes.append(plane(n, hx + n[0] * cx + n[2] * cz))
        n = (ez[0] * sign, 0.0, ez[2] * sign)
        planes.append(plane(n, hz + n[0] * cx + n[2] * cz))
    planes.append(plane((0.0, 1.0, 0.0), cy + hy))
    planes.append(plane((0.0, -1.0, 0.0), -(cy - hy)))
    reach = abs(hx * c) + abs(hz * s) + abs(hx * s) + abs(hz * c)
    bounds = (cx - reach, cx + reach, cy - hy, cy + hy, cz - reach, cz + reach)
    return Solid(planes, bounds, material, name)


def tilted_prism(base, tilt, length, radius_mid, radius_tip, sides, material, name):
    """
    Lăng trụ sáu cạnh có hai đầu nhọn nghiêng trong mặt phẳng x-y: base là điểm đáy (x, y, z), tilt là góc so với phương đứng (dương nghiêng sang phải),
    length là chiều dài trục. Mặt cắt giữa có bán kính radius_mid, hai đầu thu về radius_tip.
    """
    ca = math.cos(tilt)
    sa = math.sin(tilt)

    def rot(v):
        return (v[0] * ca + v[1] * sa, -v[0] * sa + v[1] * ca, v[2])

    local_planes = []
    # trục cục bộ là y: đáy y=0 thu về radius_tip, giữa y=length*0.35 phình radius_mid, đỉnh y=length thu về radius_tip
    mid = length * 0.35
    for (y0, y1, r0, r1) in ((0.0, mid, radius_tip, radius_mid), (mid, length, radius_mid, radius_tip)):
        a0 = r0 * math.cos(math.pi / sides)
        a1 = r1 * math.cos(math.pi / sides)
        k = (a1 - a0) / (y1 - y0)
        for i in range(sides):
            theta = 2.0 * math.pi * i / sides
            local_planes.append(((math.cos(theta), -k, math.sin(theta)), a0 - k * y0, y0, y1))
    # Khối lồi hợp lệ khi hai đoạn có chung mặt cắt giữa: mỗi đoạn chỉ giữ các mặt của nó, nên dựng hai khối riêng.
    solids = []
    for part in (0, 1):
        planes = []
        for index, item in enumerate(local_planes):
            seg = 0 if index < sides else 1
            if seg != part:
                continue
            n, d, y0, y1 = item
            rn = rot(n)
            planes.append(plane(rn, d + rn[0] * base[0] + rn[1] * base[1] + rn[2] * base[2]))
        if part == 0:
            top_n = rot((0.0, 1.0, 0.0))
            bottom_n = rot((0.0, -1.0, 0.0))
            planes.append(plane(top_n, mid + top_n[0] * base[0] + top_n[1] * base[1] + top_n[2] * base[2]))
            planes.append(plane(bottom_n, 0.0 + bottom_n[0] * base[0] + bottom_n[1] * base[1] + bottom_n[2] * base[2]))
        else:
            top_n = rot((0.0, 1.0, 0.0))
            bottom_n = rot((0.0, -1.0, 0.0))
            planes.append(plane(top_n, length + top_n[0] * base[0] + top_n[1] * base[1] + top_n[2] * base[2]))
            planes.append(plane(bottom_n, -mid + bottom_n[0] * base[0] + bottom_n[1] * base[1] + bottom_n[2] * base[2]))
        reach = length + radius_mid + 0.3
        bounds = (base[0] - reach, base[0] + reach, base[1] - 0.3, base[1] + reach, base[2] - radius_mid - 0.2, base[2] + radius_mid + 0.2)
        solids.append(Solid(planes, bounds, material, name + str(part)))
    return solids


# ----- Dựng trụ -----

# Bán kính ngoại tiếp của thân theo độ cao (mét): chân loe rồi thon dần như dáng chuông của trụ gốc.
PROFILE = [(0.75, 1.75), (1.60, 1.38), (3.20, 1.16), (5.40, 1.00), (7.80, 0.90)]


def body_radius(y):
    """Bán kính ngoại tiếp của thân tám cạnh tại độ cao y, nội suy tuyến tính giữa các mốc của PROFILE."""
    if y <= PROFILE[0][0]:
        return PROFILE[0][1]
    for i in range(len(PROFILE) - 1):
        y0, r0 = PROFILE[i]
        y1, r1 = PROFILE[i + 1]
        if y <= y1:
            return r0 + (r1 - r0) * (y - y0) / (y1 - y0)
    return PROFILE[-1][1]


def build_tower(crystal):
    solids = []
    octa = math.pi / 8.0
    # Đế hai bậc (12 cạnh), mặt trên chia ô hướng tâm.
    solids.append(frustum(0.0, 0.0, 2.12, 2.06, 0.0, 0.42, 12, math.pi / 12.0, 'stone', 'plinth_outer'))
    solids.append(frustum(0.0, 0.0, 1.82, 1.78, 0.42, 0.75, 12, math.pi / 12.0, 'stone', 'plinth_inner'))
    # Thân tám cạnh dựng từ các đoạn của PROFILE.
    for i in range(len(PROFILE) - 1):
        y0, r0 = PROFILE[i]
        y1, r1 = PROFILE[i + 1]
        name = 'skirt' if i == 0 else 'body'
        solids.append(frustum(0.0, 0.0, r0, r1, y0, y1, 8, octa, 'stone', name))
    # Miệng chén loe ra đỡ vương miện, dải đồng quanh thân và vòng đồng trên miệng chén.
    solids.append(frustum(0.0, 0.0, 0.90, 1.22, 7.8, 8.45, 8, octa, 'stone_dark', 'cup'))
    solids.append(frustum(0.0, 0.0, body_radius(3.85) + 0.06, body_radius(4.2) + 0.05, 3.85, 4.2, 8, octa, 'bronze', 'band'))
    solids.append(frustum(0.0, 0.0, 1.32, 1.30, 8.45, 8.78, 8, octa, 'bronze', 'rim'))
    # Lòng chén tối, thấy qua các khe giữa khối vương miện.
    solids.append(frustum(0.0, 0.0, 1.10, 1.10, 8.70, 8.80, 8, octa, 'dark', 'well'))
    # Vương miện: mười hai khối đồng nhỏ xoay quanh miệng, cao thấp xen kẽ, có khe.
    heights = [0.62, 0.34, 0.50, 0.28, 0.58, 0.40]
    for i in range(12):
        angle = math.radians(30.0 * i + 8.0)
        rx = math.cos(angle) * 1.14
        rz = math.sin(angle) * 1.14
        h = heights[i % len(heights)]
        solids.append(box(rx, 8.78 + h * 0.5, rz, 0.19, h * 0.5, 0.17, -angle, 'bronze', 'crown%d' % i))
    # Tháp pháo đá sáng ở giữa: đỉnh đá phẳng, một vòng đồng mảnh và bốn giá đồng ở góc.
    solids.append(frustum(0.0, 0.0, 0.80, 0.70, 8.7, 10.3, 8, octa, 'stone_light', 'turret'))
    solids.append(frustum(0.0, 0.0, 0.86, 0.84, 9.85, 10.02, 8, octa, 'bronze', 'turret_ring'))
    for i in range(4):
        angle = math.radians(90.0 * i + 45.0)
        solids.append(box(math.cos(angle) * 0.76, 9.65, math.sin(angle) * 0.76, 0.13, 0.50, 0.09, -angle, 'bronze', 'bracket%d' % i))
    # Hai mảnh tinh thể nhỏ phía sau miệng chén.
    for part in tilted_prism((-0.58, 8.65, 0.95), -0.30, 0.95, 0.22, 0.04, 6, crystal, 'back_crystal_a'):
        solids.append(part)
    for part in tilted_prism((0.30, 8.65, 1.00), 0.30, 0.78, 0.18, 0.04, 6, crystal, 'back_crystal_b'):
        solids.append(part)
    # Cột đồng bên phải: thân đồng, hai đai, trục xám nhỏ, bệ đỡ và tinh thể lớn chắc nịch.
    px = 1.62
    pz = -0.20
    solids.append(frustum(px, pz, 0.28, 0.26, 1.45, 7.0, 12, 0.0, 'bronze', 'pole'))
    solids.append(frustum(px, pz, 0.34, 0.34, 2.9, 3.2, 12, 0.0, 'bronze', 'pole_band_a'))
    solids.append(frustum(px, pz, 0.34, 0.34, 6.4, 6.75, 12, 0.0, 'bronze', 'pole_band_b'))
    solids.append(frustum(px, pz, 0.15, 0.14, 7.0, 10.05, 8, 0.0, 'stone_light', 'shaft'))
    solids.append(box(px + 0.05, 10.50, pz, 0.64, 0.42, 0.42, 0.0, 'bronze', 'mount'))
    solids.append(box(px + 0.05, 11.03, pz, 0.48, 0.12, 0.34, 0.0, 'stone_light', 'mount_top'))
    for part in tilted_prism((px + 0.10, 11.05, pz), 0.38, 1.45, 0.62, 0.14, 6, crystal, 'big_crystal'):
        solids.append(part)
    for part in tilted_prism((px - 0.46, 10.55, pz - 0.05), -0.80, 0.90, 0.30, 0.06, 6, crystal, 'side_crystal'):
        solids.append(part)
    return solids


# ----- Kết xuất từng điểm ảnh -----

class Hit:
    __slots__ = ('t', 'solid', 'normal', 'point')


def solid_screen_box(solid, col0, row0):
    xmin, xmax, ymin, ymax, zmin, zmax = solid.bounds
    cols = []
    rows = []
    for x in (xmin, xmax):
        for y in (ymin, ymax):
            for z in (zmin, zmax):
                cols.append(col0 + x * PPM)
                rows.append(row0 - (CY * y + SZ * z) * PPM)
    return (int(math.floor(min(cols))) - 1, int(math.ceil(max(cols))) + 1, int(math.floor(min(rows))) - 1, int(math.ceil(max(rows))) + 1)


def cast(solids_here, p0):
    best = None
    for solid in solids_here:
        t_in = -1e9
        t_out = 1e9
        n_in = None
        ok = True
        for (nx, ny, nz, d) in solid.planes:
            s = nx * DIRECTION[0] + ny * DIRECTION[1] + nz * DIRECTION[2]
            q = d - (nx * p0[0] + ny * p0[1] + nz * p0[2])
            if abs(s) < 1e-9:
                if q < 0.0:
                    ok = False
                    break
                continue
            t = q / s
            if s < 0.0:
                if t > t_in:
                    t_in = t
                    n_in = (nx, ny, nz)
            else:
                if t < t_out:
                    t_out = t
                    if t_out < t_in:
                        ok = False
                        break
        if not ok or t_in > t_out or n_in is None:
            continue
        if best is None or t_in < best.t:
            hit = Hit()
            hit.t = t_in
            hit.solid = solid
            hit.normal = n_in
            hit.point = (p0[0] + DIRECTION[0] * t_in, p0[1] + DIRECTION[1] * t_in, p0[2] + DIRECTION[2] * t_in)
            best = hit
    return best


def tone_for(normal, boost=0.0):
    i = normal[0] * LIGHT_N[0] + normal[1] * LIGHT_N[1] + normal[2] * LIGHT_N[2] + boost
    if i < -0.25:
        return 0
    if i < 0.08:
        return 1
    if i < 0.38:
        return 2
    if i < 0.68:
        return 3
    return 4


SOFT_THRESHOLDS = [-0.25, 0.08, 0.38, 0.68]


def tone_for_soft(normal, boost, col, row):
    """Như tone_for nhưng gần ranh giới hai bậc (trong +-0,07) thì chọn xen kẽ theo ma trận Bayer 4 x 4: chuyển sáng tối mềm mà mặt phẳng vẫn phẳng."""
    i = normal[0] * LIGHT_N[0] + normal[1] * LIGHT_N[1] + normal[2] * LIGHT_N[2] + boost
    tone = 0
    for k in range(4):
        if i >= SOFT_THRESHOLDS[k]:
            tone = k + 1
    width = 0.07
    for k in range(4):
        d = i - SOFT_THRESHOLDS[k]
        if -width < d < width:
            fraction = 0.5 + d / (2.0 * width)
            if fraction > (BAYER[row % 4][col % 4] + 0.5) / 16.0:
                return k + 1
            return k
    return tone


MAX_TONE = {'stone': 4, 'stone_dark': 3, 'stone_light': 4, 'bronze': 3, 'crystal': 4, 'dark': 0}


def ramp_for(material, crystal_ramp):
    if material == 'dark':
        return [DARK] * 5
    if material == 'stone':
        return STONE
    if material == 'stone_dark':
        return STONE
    if material == 'stone_light':
        return STONE_LIGHT
    if material == 'bronze':
        return BRONZE
    return crystal_ramp


def render(solids, width, height, col0, row0, crystal_ramp):
    boxes = []
    for solid in solids:
        boxes.append(solid_screen_box(solid, col0, row0))
    records = [[None] * width for _ in range(height)]
    for row in range(height):
        for col in range(width):
            here = []
            for index, box_ in enumerate(boxes):
                if box_[0] <= col <= box_[1] and box_[2] <= row <= box_[3]:
                    here.append(solids[index])
            if not here:
                continue
            u = (col + 0.5 - col0) / PPM
            v = (row0 - (row + 0.5)) / PPM
            y0 = 40.0
            z0 = (v - CY * y0) / SZ
            hit = cast(here, (u, y0, z0))
            if hit is not None:
                records[row][col] = hit
    return records


OCTA = math.pi / 8.0


def hash01(a, b, c):
    """Băm ổn định ba số nguyên thành số trong [0, 1], để rải rêu và đốm theo ô mà luôn cho cùng một kết quả."""
    n = (a * 73856093) ^ (b * 19349663) ^ (c * 83492791)
    n = (n ^ (n >> 13)) * 1274126177
    return ((n ^ (n >> 16)) & 0xffff) / 65535.0

# Hoa văn đồng khắc trên mặt thân: ô vuông lồng nhau, một bản rộng cho mặt đối diện camera và một bản hẹp cho hai mặt chéo.
GLYPH_WIDE = ['1111111',
              '1.....1',
              '1.111.1',
              '1.1.1.1',
              '1.111.1',
              '1.....1',
              '1111111']
GLYPH_NARROW = ['11111',
                '1...1',
                '1.1.1',
                '1...1',
                '1.1.1',
                '1...1',
                '11111']


def facet_of(hit):
    """Chỉ số mặt (0 tới 7) và toạ độ tiếp tuyến chuẩn hoá (-1 tới 1 trên bề rộng mặt) của một điểm trúng thân tám cạnh."""
    x, y, z = hit.point
    nx, ny, nz = hit.normal
    phi = math.atan2(nz, nx)
    k = int(round((phi - OCTA) / (math.pi / 4.0))) % 8
    theta = OCTA + k * math.pi / 4.0
    tangent = -math.sin(theta) * x + math.cos(theta) * z
    half = body_radius(y) * math.sin(math.pi / 8.0)
    return k, tangent / half


def course_cells(hit):
    """Ô đá của một điểm trúng: (chỉ số lớp theo chiều cao, chỉ số cột theo góc quanh trục), để vạch vữa đúng một điểm ảnh."""
    x, y, z = hit.point
    name = hit.solid.name
    if name.startswith('plinth'):
        row = 0
        stones = 12
    elif name == 'body':
        row = int(math.floor((y - 1.6) / 1.2))
        stones = 8
    elif name == 'skirt':
        row = 0
        stones = 8
    else:
        row = int(math.floor(y / 0.7))
        stones = 8
    angle = math.atan2(z, x)
    col = int(math.floor(angle / (2.0 * math.pi) * stones + 0.5 * (row & 1) + 0.001))
    return row, col


def in_panel(hit):
    """Điểm có nằm trong khung lõm của mặt thân: hai khung trên mỗi mặt, rộng chừng sáu phần mười bề rộng mặt."""
    y = hit.point[1]
    k, tau = facet_of(hit)
    if abs(tau) > 0.60:
        return 0
    if 2.15 <= y <= 3.55:
        return 1
    if 4.55 <= y <= 6.55:
        return 2
    return 0


def finish(records, width, height, crystal_ramp, col0, row0):
    """Biến các lần trúng thành ảnh RGBA: tô bóng bậc, vữa và khung lõm một điểm ảnh, hoa văn đồng, viền chọn lọc."""
    tone = [[0] * width for _ in range(height)]
    cells = [[None] * width for _ in range(height)]
    panels = [[0] * width for _ in range(height)]
    moss = [[False] * width for _ in range(height)]
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is None:
                continue
            material = hit.solid.material
            n = hit.normal
            boost = 0.0
            if material == 'stone_dark':
                boost = -0.12
            if material == 'crystal':
                boost = -0.30
            if SOFT:
                t = tone_for_soft(n, boost, col, row)
            else:
                t = tone_for(n, boost)
            t = min(t, MAX_TONE[material])
            # Chân trụ tối dần về phía đất.
            if hit.point[1] < 0.45 and material.startswith('stone'):
                t = max(0, t - 1)
            tone[row][col] = t
            if hit.solid.name in ('plinth_outer', 'plinth_inner') and n[1] > 0.7:
                pie = int(math.floor((math.atan2(hit.point[2], hit.point[0]) + math.pi) / (2.0 * math.pi) * 24.0))
                if hash01(pie, 1 if hit.solid.name == 'plinth_outer' else 2, 11) < 0.34:
                    moss[row][col] = True
            if material.startswith('stone') and hit.solid.name in ('body', 'skirt', 'plinth_outer', 'plinth_inner'):
                cells[row][col] = (hit.solid.name,) + course_cells(hit)
            if hit.solid.name == 'body' and abs(n[1]) < 0.75:
                panels[row][col] = in_panel(hit)
    line = [[False] * width for _ in range(height)]
    for row in range(height):
        for col in range(width):
            c = cells[row][col]
            if c is None:
                continue
            up = cells[row - 1][col] if row > 0 else None
            left = cells[row][col - 1] if col > 0 else None
            name = c[0]
            if up is not None and up[0] == name and up[1] != c[1]:
                line[row][col] = True
            if name != 'body' and left is not None and left[0] == name and left[2] != c[2]:
                line[row][col] = True
            # Khung lõm trên thân: viền một điểm ảnh ở nơi chỉ số khung đổi so với điểm trên hoặc điểm trái.
            if name == 'body':
                pu = panels[row - 1][col] if row > 0 else 0
                pl = panels[row][col - 1] if col > 0 else 0
                if panels[row][col] != pu and (up is not None and up[0] == 'body'):
                    line[row][col] = True
                if panels[row][col] != pl and (left is not None and left[0] == 'body'):
                    line[row][col] = True
    color = [[None] * width for _ in range(height)]
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is None:
                continue
            ramp = ramp_for(hit.solid.material, crystal_ramp)
            if moss[row][col]:
                ramp = MOSS
            t = tone[row][col]
            if line[row][col]:
                t = max(0, t - 1)
            color[row][col] = ramp[t]
    # Đồng: mép trên sáng lên, mép dưới tối đi (một điểm ảnh) để khối đồng có cạnh rõ.
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is None or hit.solid.material != 'bronze':
                continue
            up = records[row - 1][col] if row > 0 else None
            down = records[row + 1][col] if row + 1 < height else None
            if (up is None or up.solid is not hit.solid) and tone[row][col] >= 2:
                color[row][col] = BRONZE[4]
            elif (down is None or down.solid is not hit.solid) and tone[row][col] >= 1:
                color[row][col] = BRONZE[max(0, tone[row][col] - 1)]
    # Tinh thể: mép trên trái sáng trắng một điểm ảnh.
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is None or hit.solid.material != 'crystal':
                continue
            up = records[row - 1][col] if row > 0 else None
            left = records[row][col - 1] if col > 0 else None
            if (up is None or up.solid.material != 'crystal') and (left is None or left.solid.material != 'crystal'):
                color[row][col] = crystal_ramp[4]
    # Hoa văn đồng: dán bản đồ điểm ảnh vẽ tay lên giữa khung trên của ba mặt quay về camera.
    for k in range(8):
        theta = OCTA + k * math.pi / 4.0
        nx = math.cos(theta)
        nz = math.sin(theta)
        # mặt quay về camera khi pháp tuyến có thành phần z âm (về phía camera)
        if nz > -0.3:
            continue
        y = 5.55
        a = body_radius(y) * math.cos(math.pi / 8.0)
        wx = nx * a
        wz = nz * a
        cx = int(round(col0 + wx * PPM))
        cy = int(round(row0 - (CY * y + SZ * wz) * PPM))
        glyph = GLYPH_WIDE if abs(nx) < 0.5 else GLYPH_NARROW
        gw = len(glyph[0])
        gh = len(glyph)
        for gy in range(gh):
            for gx in range(gw):
                if glyph[gy][gx] != '1':
                    continue
                col = cx - gw // 2 + gx
                row = cy - gh // 2 + gy
                if not (0 <= col < width and 0 <= row < height):
                    continue
                hit = records[row][col]
                if hit is None or hit.solid.name != 'body':
                    continue
                fk, tau = facet_of(hit)
                if fk != k:
                    continue
                color[row][col] = BRONZE[min(3, max(1, tone[row][col]))]
    out = Image.new('RGBA', (width, height), (0, 0, 0, 0))
    px = out.load()
    for row in range(height):
        for col in range(width):
            c = color[row][col]
            if c is not None:
                px[col, row] = (c[0], c[1], c[2], 255)
    # Viền giữa hai khối ở xa nhau: điểm ảnh ở xa đậm xuống gần một nửa.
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
                if other.t - hit.t > 0.9:
                    c = color[ny][nx]
                    px[nx, ny] = (int(c[0] * 0.46), int(c[1] * 0.46), int(c[2] * 0.50), 255)
    shell = out.copy()
    spx = shell.load()
    for row in range(height):
        for col in range(width):
            if px[col, row][3] != 0:
                continue
            edge = False
            for (dx, dy) in ((1, 0), (0, 1), (-1, 0), (0, -1)):
                nx = col + dx
                ny = row + dy
                if 0 <= nx < width and 0 <= ny < height and px[nx, ny][3] != 0:
                    edge = True
            if edge:
                if SOFT:
                    best = None
                    for ddx, ddy in ((1, 0), (0, 1), (-1, 0), (0, -1)):
                        nx2 = col + ddx
                        ny2 = row + ddy
                        if 0 <= nx2 < width and 0 <= ny2 < height and px[nx2, ny2][3] != 0:
                            c2 = px[nx2, ny2]
                            if best is None or c2[0] + c2[1] + c2[2] < best[0] + best[1] + best[2]:
                                best = c2
                    spx[col, row] = (int(best[0] * 0.4), int(best[1] * 0.4), int(best[2] * 0.45), 255)
                else:
                    spx[col, row] = OUTLINE + (255,)
    # Hạt sáng quanh tinh thể lớn: tìm điểm tinh thể cao nhất rồi rải vài điểm ảnh lẻ và một dấu cộng nhỏ sát quanh nó.
    top_col = None
    top_row = None
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is not None and hit.solid.name.startswith('big_crystal'):
                if top_row is None or row < top_row:
                    top_row = row
                    top_col = col
    if top_row is not None:
        sparks = [(9, 3, 3), (12, 12, 2), (-8, 0, 3), (4, -4, 4), (-12, 8, 2)]
        for (dx, dy, level) in sparks:
            col = top_col + dx
            row = top_row + dy
            if 0 <= col < width and 0 <= row < height and spx[col, row][3] == 0:
                c = crystal_ramp[level]
                spx[col, row] = (c[0], c[1], c[2], 255)
        for (dx, dy) in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
            col = top_col + 15 + dx
            row = top_row - 1 + dy
            if 0 <= col < width and 0 <= row < height and spx[col, row][3] == 0:
                c = crystal_ramp[4] if (dx == 0 and dy == 0) else crystal_ramp[3]
                spx[col, row] = (c[0], c[1], c[2], 255)
    return shell


def crop_with_margin(im, origin_col, origin_row, margin):
    box_ = im.getbbox()
    left = max(0, box_[0] - margin)
    top = max(0, box_[1] - margin)
    right = min(im.width, box_[2] + margin)
    bottom = min(im.height, box_[3] + margin)
    cropped = im.crop((left, top, right, bottom))
    pivot = bottom - origin_row
    return cropped, pivot, origin_col - left


def draw(crystal_name):
    ramp = CRYSTAL_BLUE
    if crystal_name == 'red':
        ramp = CRYSTAL_RED
    solids = build_tower(crystal_name)
    for solid in solids:
        if solid.material == crystal_name:
            solid.material = 'crystal'
    width = int(220 * SCALE_K)
    height = int(280 * SCALE_K)
    col0 = int(90 * SCALE_K)
    row0 = int(215 * SCALE_K)
    records = render(solids, width, height, col0, row0, ramp)
    image = finish(records, width, height, ramp, col0, row0)
    # Điểm đạn bay ra: tâm các điểm ảnh của tinh thể lớn, tính bằng điểm ảnh sang phải và lên trên so với chân trụ.
    sum_col = 0
    sum_row = 0
    count = 0
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is not None and hit.solid.name.startswith('big_crystal'):
                sum_col += col
                sum_row += row
                count += 1
    shot_x = int(round(sum_col / float(count))) - col0
    shot_y = row0 - int(round(sum_row / float(count)))
    cropped, pivot, axis_col = crop_with_margin(image, col0, row0, 1)
    return cropped, pivot, axis_col, shot_x, shot_y


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', default=DEFAULT_OUT)
    parser.add_argument('--preview', default='')
    parser.add_argument('--install', action='store_true')
    parser.add_argument('--soft64', type=float, default=0.0, help='chế độ mềm cỡ 64, giá trị là hệ số phóng (1,28)')
    args = parser.parse_args()
    if args.soft64 > 0.0:
        set_soft64(args.soft64)
    os.makedirs(args.out, exist_ok=True)
    results = {}
    for team, name in (('blue', 'blue'), ('red', 'red')):
        image, pivot, axis_col, shot_x, shot_y = draw(name)
        results[team] = (image, pivot, axis_col, shot_x, shot_y)
        image.save(os.path.join(args.out, 'tower_%s.png' % team))
        print('tower_%s: %dx%d, pivot %d, trục ở cột %d, điểm đạn (%d, %d)' % (team, image.width, image.height, pivot, axis_col, shot_x, shot_y))
    info = {'pivot': results['blue'][1], 'shotX': results['blue'][3], 'shotY': results['blue'][4], 'width': results['blue'][0].width, 'height': results['blue'][0].height}
    with open(os.path.join(args.out, 'tower_info.json'), 'w', encoding='utf-8') as f:
        json.dump(info, f)
    if args.preview:
        zoom = 4
        a = results['blue'][0]
        b = results['red'][0]
        sheet = Image.new('RGBA', ((a.width + b.width + 30) * zoom, max(a.height, b.height) * zoom + 10), (96, 120, 86, 255))
        x = 10
        for im in (a, b):
            big = im.resize((im.width * zoom, im.height * zoom), Image.NEAREST)
            sheet.alpha_composite(big, (x, sheet.height - big.height - 5))
            x += big.width + 20
        sheet.save(args.preview)
    if args.install:
        for team in ('blue', 'red'):
            shutil.copyfile(os.path.join(args.out, 'tower_%s.png' % team), os.path.join(RESOURCES, 'tower_%s.bytes' % team))
        shutil.copyfile(os.path.join(args.out, 'tower_info.json'), os.path.join(RESOURCES, 'tower_info.json'))
        print('đã chép vào', RESOURCES)


if __name__ == '__main__':
    main()
