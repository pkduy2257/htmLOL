# Dựng mặt đất đường giữa Summoner's Rift thật thành tranh pixel 2.5D từ ảnh bản đồ gốc người dùng gửi (ảnh 44: đoạn giữa bản đồ có hai trụ
# Order và Chaos, sông hai bên, bệ đá nứt ở giữa).
#   python -I tools/art/bake-midlane.py <ảnh nguồn 44> <thư mục xuất> [<thư mục xem trước>]
# Các bước: (1) xóa hai trụ khỏi ảnh gốc (trụ trong trận là sprite pixel của người dùng), (2) lát gương ảnh ra 3 x 3 để lấy được vùng ngoài mép,
# (3) xoay + co ảnh sao cho trục nối hai trụ thành đường giữa chạy chéo 45 độ trên mặt đất với 20 điểm ảnh mỗi mét (khoảng cách hai trụ 28 mét như luật chơi),
# (4) làm tối dần vùng ngoài ảnh gốc và ngoài hành lang, vẽ hai bệ căn cứ, (5) ép dọc theo sin góc camera rồi chuyển sang kiểu pixel art: sắc nét, gom còn ít màu,
# viền tối ở chỗ đổi vật liệu. Đầu ra: ground_mid.png (tranh nền theo điểm ảnh màn hình), minimap_mid.png (nhìn từ trên xuống) và các hằng số cho PixelMap/Minimap.
import json
import math
import os
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter

# ----- Hình học -----
PX_PER_M = 20.0                      # điểm ảnh mỗi mét theo chiều ngang màn hình
PITCH_DEGREES = 56.0                 # góc nghiêng camera (camera gốc của game ~56 độ)
SIN_PITCH = math.sin(math.radians(PITCH_DEGREES))
LANE_ANGLE = 45.0                    # đường giữa chạy chéo 45 độ trên mặt đất (khớp WorldScale.LaneAngleDegrees)
LANE_LENGTH_M = 144.0                # hành lang 14400 đơn vị (khớp MapLayout.Length): dài như đường giữa Summoner's Rift thật
TOWER_BLUE_M = 53.2                  # trụ xanh cách đầu hành lang 53,2 mét (MapLayout.TowerOffset 5320)
TOWER_RED_M = 90.8                   # trụ đỏ ở 9080 đơn vị: hai trụ cách nhau 37,6 mét như bản gốc
HALF_WIDTH_M = 5.0                   # hành lang rộng 10 mét
FOUNTAIN_M = 3.0                     # bệ hồi máu cách đầu hành lang 3 mét
FOUNTAIN_RADIUS_M = 4.5

# Hai trụ trong ảnh nguồn 44 (điểm ảnh), đo từ ảnh gốc.
BLUE_TURRET = (215.0, 500.0)
RED_TURRET = (750.0, 180.0)
LATERAL_SHIFT_M = 0.8                # dịch trục sang phải hướng chạy cho hành lang nằm giữa khoảng đất giữa hai khúc sông

# Vùng xóa trụ (hộp chữ nhật trong ảnh nguồn: trái, trên, phải, dưới).
TURRET_BOXES = [(168, 432, 280, 552), (712, 126, 800, 236)]

COS = math.cos(math.radians(LANE_ANGLE))
SIN = math.sin(math.radians(LANE_ANGLE))

random.seed(20261114)


def remove_turrets(picture):
    """Xóa trụ bằng lấp khuếch tán (mỗi vòng thay điểm trong vùng xóa bằng trung bình hàng xóm), rồi cộng lại hạt cỏ từ vùng sạch kế bên."""
    result = picture.copy()
    for left, top, right, bottom in TURRET_BOXES:
        box = (left, top, right, bottom)
        region = result.crop(box)
        mask = Image.new('L', region.size, 0)
        ImageDraw.Draw(mask).ellipse((6, 4, region.width - 6, region.height - 4), fill=255)
        mask = mask.filter(ImageFilter.GaussianBlur(5))
        hard = mask.point(lambda v: 255 if v > 24 else 0)
        work = region.copy()
        for _ in range(260):
            blurred = work.filter(ImageFilter.BoxBlur(4))
            work.paste(blurred, (0, 0), hard)
        # hạt cỏ: lấy phần tần số cao của một mảnh sạch ngay phía dưới vùng xóa
        grain_top = min(bottom, picture.height - region.height)
        grain = result.crop((left, grain_top, right, grain_top + region.height))
        grain_low = grain.filter(ImageFilter.GaussianBlur(3))
        grain_high = ImageChops.subtract(grain, grain_low, 1.0, 128)
        textured = ImageChops.add(work, grain_high, 1.0, -128)
        work = Image.composite(textured, work, mask.point(lambda v: v // 2))
        result.paste(work, (left, top), mask)
    return result


def mirror_tile(picture):
    """Lát ảnh ra 3 x 3 bằng các bản lật gương để lấy mẫu được cả vùng ngoài mép ảnh."""
    w, h = picture.size
    sheet = Image.new('RGB', (w * 3, h * 3))
    flipped_h = picture.transpose(Image.FLIP_LEFT_RIGHT)
    flipped_v = picture.transpose(Image.FLIP_TOP_BOTTOM)
    flipped_hv = flipped_h.transpose(Image.FLIP_TOP_BOTTOM)
    tiles = [[flipped_hv, flipped_v, flipped_hv], [flipped_h, picture, flipped_h], [flipped_hv, flipped_v, flipped_hv]]
    for row in range(3):
        for column in range(3):
            sheet.paste(tiles[row][column], (column * w, row * h))
    return sheet


class Frame:
    """Khung tọa độ: mét của thế giới (X phải, Z lên) <-> điểm ảnh của tranh nền top-down W (isotropic, 20 điểm ảnh mỗi mét)."""

    def __init__(self):
        margin_x = 26.0
        margin_z = 17.0
        span = LANE_LENGTH_M * COS
        side = HALF_WIDTH_M * SIN
        self.x_min = -side - margin_x
        self.x_max = span + side + margin_x
        self.z_min = -side - margin_z
        self.z_max = span + side + margin_z
        self.width = int(round((self.x_max - self.x_min) * PX_PER_M))
        self.height = int(round((self.z_max - self.z_min) * PX_PER_M))

    def world_to_w(self, x, z):
        return ((x - self.x_min) * PX_PER_M, (self.z_max - z) * PX_PER_M)

    def sim_to_world(self, along, sideways):
        return (along * COS - sideways * SIN, along * SIN + sideways * COS)

    def sim_to_w(self, along, sideways):
        x, z = self.sim_to_world(along, sideways)
        return self.world_to_w(x, z)


class Source:
    """Phép biến đổi giữa ảnh nguồn 44 và hệ luật chơi (dọc, ngang) tính bằng mét."""

    def __init__(self):
        ux = RED_TURRET[0] - BLUE_TURRET[0]
        uy = RED_TURRET[1] - BLUE_TURRET[1]
        length = math.hypot(ux, uy)
        self.scale = length / (TOWER_RED_M - TOWER_BLUE_M)        # điểm ảnh nguồn mỗi mét dọc trục
        self.ux, self.uy = ux / length, uy / length               # hướng chạy (xanh -> đỏ) trong ảnh nguồn
        self.nx, self.ny = self.uy, -self.ux                      # bên trái hướng chạy (trục y của ảnh hướng xuống)

    def of(self, along, sideways):
        sx = BLUE_TURRET[0] + (along - TOWER_BLUE_M) * self.scale * self.ux + (sideways - LATERAL_SHIFT_M) * self.scale * self.nx
        sy = BLUE_TURRET[1] + (along - TOWER_BLUE_M) * self.scale * self.uy + (sideways - LATERAL_SHIFT_M) * self.scale * self.ny
        return sx, sy


def affine_coefficients(frame, source, tile_offset):
    """Hệ số affine PIL: điểm ảnh W (x, y) -> điểm ảnh của ảnh lát gương."""
    def source_of(x, y):
        world_x = frame.x_min + x / PX_PER_M
        world_z = frame.z_max - y / PX_PER_M
        along = world_x * COS + world_z * SIN
        sideways = -world_x * SIN + world_z * COS
        sx, sy = source.of(along, sideways)
        return sx + tile_offset[0], sy + tile_offset[1]

    o = source_of(0, 0)
    px = source_of(1, 0)
    py = source_of(0, 1)
    return (px[0] - o[0], py[0] - o[0], o[0], px[1] - o[1], py[1] - o[1], o[1])


def lane_band_mask(frame, narrow, wide, inside_value, outside_value):
    """Mặt nạ xám: bằng inside_value ở dải hành lang rộng narrow (mét mỗi bên), giảm dần tới outside_value ở dải wide."""
    mask = Image.new('L', (frame.width, frame.height), outside_value)
    draw = ImageDraw.Draw(mask)
    steps = 20
    for step in range(steps + 1):
        half = wide + (narrow - wide) * step / steps
        value = int(round(outside_value + (inside_value - outside_value) * step / steps))
        corners = [frame.sim_to_w(-10.0, half), frame.sim_to_w(LANE_LENGTH_M + 10.0, half),
                   frame.sim_to_w(LANE_LENGTH_M + 10.0, -half), frame.sim_to_w(-10.0, -half)]
        draw.polygon(corners, fill=value)
    return mask.filter(ImageFilter.GaussianBlur(10))


def circle(draw, center, radius_m, fill=None, outline=None, width=1):
    cx, cy = center
    r = radius_m * PX_PER_M
    draw.ellipse((cx - r, cy - r, cx + r, cy + r), fill=fill, outline=outline, width=width)


def draw_base(top_down, frame, team):
    """Bệ căn cứ nhìn từ trên xuống: nền đá lát theo vòng và nan, hồ hồi máu phát sáng ở giữa, vài vạch rune. team: 'blue' hoặc 'red'."""
    along = FOUNTAIN_M if team == 'blue' else LANE_LENGTH_M - FOUNTAIN_M
    center = frame.sim_to_w(along, 0.0)
    if team == 'blue':
        stone = (76, 84, 98)
        glow_edge, glow_mid, glow_core = (16, 70, 128), (46, 132, 196), (170, 226, 250)
        trim = (140, 122, 80)
    else:
        stone = (92, 78, 84)
        glow_edge, glow_mid, glow_core = (92, 18, 44), (170, 46, 72), (244, 150, 160)
        trim = (136, 118, 92)
    layer = top_down.copy()
    draw = ImageDraw.Draw(layer)

    # Bóng đổ quanh bệ rồi nền đá.
    circle(draw, center, 8.4, fill=(18, 22, 26))
    circle(draw, center, 7.6, fill=tuple(int(c * 0.62) for c in stone))
    # Các vòng đá: mỗi vòng chia thành các nan với sắc xám lệch nhẹ, rãnh tối ở giữa các viên.
    rings = [(7.4, 6.1, 20), (6.1, 4.9, 16), (4.9, 4.2, 12)]
    for outer, inner, count in rings:
        for index in range(count):
            a0 = 360.0 * index / count
            a1 = 360.0 * (index + 1) / count
            shade = random.randint(-14, 14)
            color = tuple(max(0, min(255, c + shade)) for c in stone)
            cx, cy = center
            ro = outer * PX_PER_M
            ri = inner * PX_PER_M
            draw.pieslice((cx - ro, cy - ro, cx + ro, cy + ro), a0 + 1.2, a1 - 1.2, fill=color)
            draw.pieslice((cx - ri, cy - ri, cx + ri, cy + ri), a0 - 1, a1 + 1, fill=tuple(int(c * 0.62) for c in stone))
        circle(draw, center, inner, fill=tuple(int(c * 0.62) for c in stone))
        circle(draw, center, outer, outline=trim, width=2)
    # Hồ hồi máu: ba vòng sáng dần vào tâm.
    circle(draw, center, FOUNTAIN_RADIUS_M - 0.4, fill=glow_edge)
    circle(draw, center, 3.0, fill=glow_mid)
    circle(draw, center, 1.5, fill=glow_core)
    # Vành quanh hồ và tám nan rune mờ.
    circle(draw, center, FOUNTAIN_RADIUS_M - 0.4, outline=trim, width=3)
    cx, cy = center
    for index in range(8):
        angle = math.radians(22.5 + 45.0 * index)
        x0 = cx + math.cos(angle) * 1.8 * PX_PER_M
        y0 = cy + math.sin(angle) * 1.8 * PX_PER_M
        x1 = cx + math.cos(angle) * 3.4 * PX_PER_M
        y1 = cy + math.sin(angle) * 3.4 * PX_PER_M
        draw.line((x0, y0, x1, y1), fill=glow_mid, width=2)

    # Đá cũ: đốm sáng tối, vết nứt và rêu ở mép bệ để bệ ăn nhập với cỏ và đá của bản đồ.
    for _ in range(3200):
        angle = random.uniform(0, math.tau)
        radius = random.uniform(FOUNTAIN_RADIUS_M, 7.4) * PX_PER_M
        x = cx + math.cos(angle) * radius
        y = cy + math.sin(angle) * radius
        shade = random.randint(-26, 22)
        color = tuple(max(0, min(255, c + shade)) for c in stone)
        draw.rectangle((x, y, x + random.randint(1, 3), y + random.randint(1, 2)), fill=color)
    for _ in range(46):
        angle = random.uniform(0, math.tau)
        radius = random.uniform(FOUNTAIN_RADIUS_M + 0.2, 7.2) * PX_PER_M
        x = cx + math.cos(angle) * radius
        y = cy + math.sin(angle) * radius
        points = [(x, y)]
        for _ in range(random.randint(3, 6)):
            x += random.uniform(-9, 9)
            y += random.uniform(-9, 9)
            points.append((x, y))
        draw.line(points, fill=tuple(int(c * 0.42) for c in stone), width=1)
    # Rêu: nhiều đốm nhỏ lệch tâm dày dần về mép bệ, chỉ vài mảng lớn.
    for index in range(420):
        angle = random.uniform(0, math.tau)
        radius = (6.0 + random.random() ** 0.5 * 1.7) * PX_PER_M
        x = cx + math.cos(angle) * radius
        y = cy + math.sin(angle) * radius
        size = random.uniform(1.5, 5.5) if index > 14 else random.uniform(7, 11)
        draw.ellipse((x - size, y - size * 0.7, x + size, y + size * 0.7), fill=(36 + random.randint(-6, 8), 62 + random.randint(-10, 14), 34 + random.randint(-4, 6)))
    layer = layer.filter(ImageFilter.GaussianBlur(0.8))

    # Chỉ nhận phần đã vẽ trong bán kính bệ (mềm mép) để không làm hỏng phần còn lại của tranh.
    mask = Image.new('L', top_down.size, 0)
    mdraw = ImageDraw.Draw(mask)
    circle(mdraw, center, 8.2, fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(6))
    top_down.paste(layer, (0, 0), mask)


# Dải màu thêm vào bảng màu cho hai bệ căn cứ (xanh lam: đá xám lam và hồ; đỏ: đá xám đỏ và hồ). Giá trị sau khi tranh được nâng sáng 1,25 lần.
BASE_RAMPS = [
    (14, 24, 40), (26, 40, 62), (40, 56, 82), (58, 76, 104), (80, 100, 128), (108, 128, 154), (140, 158, 180),
    (18, 70, 130), (30, 104, 170), (60, 142, 206), (118, 194, 238), (196, 236, 252),
    (40, 30, 36), (62, 46, 52), (86, 66, 72), (112, 90, 96), (140, 118, 122), (170, 146, 148),
    (104, 24, 52), (150, 40, 70), (196, 70, 94), (232, 130, 140), (252, 196, 198),
]

BAYER4 = [
    [0, 8, 2, 10],
    [12, 4, 14, 6],
    [3, 11, 1, 9],
    [15, 7, 13, 5],
]


def bayer_layer(size, amplitude):
    """Ảnh xám lát ô Bayer 4 x 4 quanh mức 128, biên độ ± amplitude: cộng vào tranh trước khi ánh xạ màu để có dither có thứ tự."""
    tile = Image.new('L', (4, 4))
    for y in range(4):
        for x in range(4):
            tile.putpixel((x, y), int(128 + (BAYER4[y][x] / 15.0 - 0.5) * 2 * amplitude))
    layer = Image.new('L', size)
    for ty in range(0, size[1], 4):
        for tx in range(0, size[0], 4):
            layer.paste(tile, (tx, ty))
    return Image.merge('RGB', (layer, layer, layer))


def pixel_art(smooth, colors=192, dither=0):
    """
    Chuyển tranh mượt sang kiểu pixel art: nâng sắc và sáng, viền tối ở chỗ đổi vật liệu (đá, bờ nước), làm nét, gom về bảng màu ít màu
    lấy từ chính tranh, dither Bayer nhẹ để chuyển sắc có hạt thay vì vệt. Không dùng bộ lọc làm mịn cụm vì nó xóa vết nứt đá và cỏ.
    """
    # Làm sạch hạt nhiễu trước (trung vị 3 x 3 giữ cạnh), rồi chỉnh màu nhẹ để gần ảnh bản đồ gốc thay vì đậm và tối.
    image = smooth.filter(ImageFilter.MedianFilter(3))
    image = ImageEnhance.Color(image).enhance(1.12)
    image = ImageEnhance.Brightness(image).enhance(1.12)
    image = ImageEnhance.Contrast(image).enhance(1.08)

    # Viền mảnh và nhạt ở chỗ đổi vật liệu (đá, bờ nước), vừa đủ tách lớp, không còn viền đen gắt.
    gray = image.convert('L')
    fine = gray.filter(ImageFilter.GaussianBlur(0.8))
    coarse = gray.filter(ImageFilter.GaussianBlur(2.6))
    edge = ImageChops.difference(fine, coarse).point(lambda v: 255 if v > 14 else 0).filter(ImageFilter.GaussianBlur(0.5))
    outlined = ImageChops.multiply(image, Image.new('RGB', image.size, (206, 208, 214)))
    image = Image.composite(outlined, image, edge)

    image = image.filter(ImageFilter.UnsharpMask(radius=1.2, percent=90, threshold=3))
    base = image.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    # Thêm dải màu xanh lam và đỏ cho hai bệ căn cứ: các màu này quá hiếm trong ảnh nên phép gom màu sẽ bỏ qua và bệ bị ngả xanh lá.
    palette = base.getpalette()[:colors * 3]
    palette += [c for color in BASE_RAMPS for c in color]
    palette_image = Image.new('P', (1, 1))
    palette_image.putpalette(palette + [0] * (768 - len(palette)))
    if dither > 0:
        shifted = ImageChops.add(image, bayer_layer(image.size, dither), 1.0, -128)
        mapped = shifted.quantize(palette=palette_image, dither=Image.Dither.NONE)
    else:
        mapped = image.quantize(palette=palette_image, dither=Image.Dither.NONE)
    return mapped.convert('RGB')


def main():
    source_path = sys.argv[1]
    out_dir = sys.argv[2]
    preview_dir = sys.argv[3] if len(sys.argv) > 3 else out_dir
    os.makedirs(out_dir, exist_ok=True)
    os.makedirs(preview_dir, exist_ok=True)

    picture = Image.open(source_path).convert('RGB')
    clean = remove_turrets(picture)
    extended = mirror_tile(clean)
    frame = Frame()
    source = Source()
    tile_offset = (picture.width, picture.height)
    coefficients = affine_coefficients(frame, source, tile_offset)
    size = (frame.width, frame.height)
    top_down = extended.transform(size, Image.AFFINE, coefficients, resample=Image.BICUBIC)

    # Vùng phủ của ảnh gốc (không lật gương): ngoài vùng này ảnh bị mờ và tối như sương mù chiến trường.
    footprint_source = Image.new('L', extended.size, 0)
    ImageDraw.Draw(footprint_source).rectangle((picture.width + 18, picture.height + 18, picture.width * 2 - 19, picture.height * 2 - 19), fill=255)
    footprint = footprint_source.transform(size, Image.AFFINE, coefficients, resample=Image.BILINEAR).filter(ImageFilter.GaussianBlur(26))
    # Dải quanh hành lang cũng được coi là sáng (kể cả hai đầu) để phần lật gương sát đầu hành lang không bị tối đen.
    lit = ImageChops.lighter(footprint, lane_band_mask(frame, 11.0, 19.0, 255, 0))
    fog = ImageEnhance.Brightness(top_down.filter(ImageFilter.GaussianBlur(4))).enhance(0.72)
    fog = ImageEnhance.Color(fog).enhance(0.85)
    top_down = Image.composite(top_down, fog, lit)

    # Làm tối dần ngoài hành lang để người chơi thấy ranh giới đi được.
    band = lane_band_mask(frame, 5.6, 9.5, 255, 190)
    dim = ImageChops.multiply(top_down, Image.merge('RGB', (band, band, band)))
    dim = Image.composite(top_down, dim, band.point(lambda v: 255 if v >= 254 else 0).filter(ImageFilter.GaussianBlur(2)))
    top_down = Image.blend(top_down, dim, 0.8)

    draw_base(top_down, frame, 'blue')
    draw_base(top_down, frame, 'red')
    top_down.save(os.path.join(preview_dir, 'step3-topdown.png'))

    # Ép dọc theo sin góc camera rồi chuyển sang pixel art ở độ phân giải màn hình thật.
    ground_height = int(round(frame.height * SIN_PITCH))
    squashed = top_down.resize((frame.width, ground_height), Image.BOX)
    squashed.save(os.path.join(preview_dir, 'squashed.png'))
    ground = pixel_art(squashed)
    ground.save(os.path.join(out_dir, 'ground_mid.png'))
    ground.crop((600, 400, 1240, 760)).resize((1280, 720), Image.NEAREST).save(os.path.join(preview_dir, 'step4-crop-center.png'))
    ground.crop((220, 700, 860, 1060)).resize((1280, 720), Image.NEAREST).save(os.path.join(preview_dir, 'step4-crop-blue.png'))
    ground.resize((ground.width // 2, ground.height // 2), Image.NEAREST).save(os.path.join(preview_dir, 'step4-ground-half.png'))

    # Bản đồ nhỏ nhìn từ trên xuống: hình vuông 112 mét phủ cả làn (làn chéo dài 144 mét), thu về 248 điểm ảnh rồi pixel hóa nhẹ, sáng hơn tranh nền.
    minimap_side_m = 112.0
    center_x, center_z = frame.sim_to_world(LANE_LENGTH_M / 2.0, 0.0)
    left, top = frame.world_to_w(center_x - minimap_side_m / 2.0, center_z + minimap_side_m / 2.0)
    side_px = minimap_side_m * PX_PER_M
    minimap = top_down.crop((int(round(left)), int(round(top)), int(round(left + side_px)), int(round(top + side_px))))
    minimap = minimap.resize((248, 248), Image.LANCZOS)
    minimap = ImageEnhance.Brightness(ImageEnhance.Color(minimap).enhance(1.2)).enhance(1.5)
    minimap = ImageEnhance.Contrast(minimap).enhance(1.1)
    minimap = minimap.quantize(colors=80, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')
    minimap.save(os.path.join(out_dir, 'minimap_mid.png'))

    origin_x, origin_y = frame.sim_to_w(0.0, 0.0)
    constants = {
        'minimapSizePixels': 248,
        'minimapWorldMinX': round(center_x - minimap_side_m / 2.0, 3),
        'minimapWorldMaxZ': round(center_z + minimap_side_m / 2.0, 3),
        'minimapSideMeters': minimap_side_m,
        'groundWidth': frame.width,
        'groundHeight': ground_height,
        'pxPerMeter': PX_PER_M,
        'pitchDegrees': PITCH_DEGREES,
        'laneOriginPixelX': round(origin_x, 2),
        'laneOriginPixelY': round(origin_y * SIN_PITCH, 2),
        'worldXMin': frame.x_min,
        'worldZMin': frame.z_min,
        'worldXMax': frame.x_max,
        'worldZMax': frame.z_max,
    }
    with open(os.path.join(out_dir, 'ground_mid.json'), 'w', encoding='utf-8') as handle:
        json.dump(constants, handle, indent=2)
    print(json.dumps(constants))


if __name__ == '__main__':
    main()
