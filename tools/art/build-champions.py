# Dựng khung hình Yasuo và Zed từ tranh pixel người dùng gửi (thư mục src/champions), ghi PNG đuôi .bytes vào Assets/Resources/PixelArt.
# Không tự vẽ: hình thân lấy nguyên từ tranh mẫu, chỉ thu nhỏ về đúng tỉ lệ trong trận, làm mềm và dựng các khung chuyển động từ tư thế có sẵn.
#
#   Yasuo  : bản lớn đã khôi phục lưới gốc (yasuo_large_native.png, 60 x 110) cho các khung đứng và chạy;
#            tư thế lao tới của yasuo_dash.png (đã tách khỏi nền xanh và vòng chém trăng khuyết) cho khung đánh và dùng chiêu.
#   Zed    : zed_body_native.png, thân Zed không có phần bóng, tách bằng extract-zed-body.py từ video hoạt ảnh zed_ani.mp4 của người dùng
#            (phần bóng là hiệu ứng trôi phía sau nên bỏ). Đứng yên là vòng lặp sáu khung của video: thân trên nghiêng ngang 0, 2, 4, 4, 2, 0
#            điểm ảnh gốc, hông nghiêng ít dần, bàn chân đứng yên; chạy, đánh, dùng chiêu dựng từ cùng thân đó.
#
# Tỉ lệ trong trận: 20 điểm ảnh một mét (PixelView), tướng cao khoảng 47 điểm ảnh như Lee Sin (tranh gốc 24 x 42 phóng 1,2),
# nên Yasuo (cả búi tóc) cao 50 và Zed (cả gai mũ giáp) cao 50 trong khung chung của từng tướng, chân chạm hàng đáy.
#
# Cách chạy: python build-champions.py [--out <thư mục>] [--preview <ảnh xem trước>]
# Chỉ cần Pillow (không cần numpy).
import argparse
import math
import os
import sys
from PIL import Image, ImageEnhance, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, 'src', 'champions')
DEFAULT_OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'client', 'MobaClient', 'Assets', 'Resources', 'PixelArt'))

TRANSPARENT = (0, 0, 0, 0)
TARGET = 50.0


# ----- Tiện ích ảnh -----

def load(name):
    return Image.open(os.path.join(SRC, name)).convert('RGBA')


def trim(im):
    box = im.getbbox()
    if box is None:
        return im
    return im.crop(box)


def key_white(im, tolerance=14):
    """Bỏ nền trắng nối với mép ảnh (loang từ mép), giữ điểm trắng nằm trong thân như ánh kiếm."""
    px = im.load()
    w, h = im.size
    seen = [[False] * h for _ in range(w)]
    stack = []
    for x in range(w):
        stack.append((x, 0))
        stack.append((x, h - 1))
    for y in range(h):
        stack.append((0, y))
        stack.append((w - 1, y))
    limit = 255 - tolerance
    while stack:
        x, y = stack.pop()
        if x < 0 or y < 0 or x >= w or y >= h or seen[x][y]:
            continue
        r, g, b, a = px[x, y]
        if a != 0 and (r < limit or g < limit or b < limit):
            continue
        seen[x][y] = True
        px[x, y] = TRANSPARENT
        stack.append((x + 1, y))
        stack.append((x - 1, y))
        stack.append((x, y + 1))
        stack.append((x, y - 1))
    return im


def despeckle(im, max_size):
    """Xóa các cụm điểm ảnh (nối theo tám hướng) nhỏ hơn hoặc bằng max_size: bụi do nén ảnh."""
    px = im.load()
    w, h = im.size
    seen = [[False] * h for _ in range(w)]
    for sx in range(w):
        for sy in range(h):
            if seen[sx][sy] or px[sx, sy][3] == 0:
                continue
            cluster = []
            stack = [(sx, sy)]
            seen[sx][sy] = True
            while stack:
                x, y = stack.pop()
                cluster.append((x, y))
                for dx in (-1, 0, 1):
                    for dy in (-1, 0, 1):
                        nx, ny = x + dx, y + dy
                        if 0 <= nx < w and 0 <= ny < h and not seen[nx][ny] and px[nx, ny][3] != 0:
                            seen[nx][ny] = True
                            stack.append((nx, ny))
            if len(cluster) <= max_size:
                for x, y in cluster:
                    px[x, y] = TRANSPARENT
    return im


def native_from_blocks(im, block_w, block_h, phase_x, phase_y):
    """Khôi phục lưới điểm ảnh gốc của ảnh đã phóng: lấy trung vị 3 x 3 quanh tâm mỗi khối."""
    src = im.load()
    cols = int((im.width - phase_x) // block_w)
    rows = int((im.height - phase_y) // block_h)
    out = Image.new('RGBA', (cols, rows))
    dst = out.load()
    for row in range(rows):
        for col in range(cols):
            cx = int(round(phase_x + (col + 0.5) * block_w))
            cy = int(round(phase_y + (row + 0.5) * block_h))
            samples = []
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    x = min(im.width - 1, max(0, cx + dx))
                    y = min(im.height - 1, max(0, cy + dy))
                    samples.append(src[x, y])
            channels = []
            for index in range(4):
                values = sorted(s[index] for s in samples)
                channels.append(values[4])
            dst[col, row] = tuple(channels)
    return out


def rim_darken(im, factor):
    """Viền tối mảnh quanh hình: điểm ảnh sát nền trong suốt được nhân tối factor, để hình thu nhỏ vẫn rõ nét."""
    px = im.load()
    w, h = im.size
    edge = []
    for x in range(w):
        for y in range(h):
            if px[x, y][3] == 0:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if nx < 0 or ny < 0 or nx >= w or ny >= h or px[nx, ny][3] == 0:
                    edge.append((x, y))
                    break
    for x, y in edge:
        r, g, b, a = px[x, y]
        px[x, y] = (int(r * factor), int(g * factor), int(b * factor), a)
    return im


def soft_scale(im, scale, colors=44, rim=0.7, boost=1.07):
    """
    Thu hoặc phóng mềm: lấy trung bình theo diện tích trên ảnh nhân sẵn độ trong suốt (không hào quang), độ trong suốt cắt nhị phân,
    giới hạn bảng màu cho đúng chất pixel art, tăng nhẹ sắc và tương phản bù phần màu bị trung bình làm nhạt, rồi viền tối mảnh.
    """
    w = max(1, int(round(im.width * scale)))
    h = max(1, int(round(im.height * scale)))
    method = Image.BOX
    if scale > 1.0:
        method = Image.LANCZOS
    scaled = im.convert('RGBa').resize((w, h), method).convert('RGBA')
    px = scaled.load()
    alpha = [[px[x, y][3] for y in range(h)] for x in range(w)]
    rgb = Image.new('RGB', (w, h), (30, 24, 34))
    rgb.paste(scaled.convert('RGB'), (0, 0))
    rgb = ImageEnhance.Color(rgb).enhance(boost)
    rgb = ImageEnhance.Contrast(rgb).enhance(boost)
    # Chỉ lượng tử hóa phần có hình: nền trong suốt tô bằng màu đang có trong hình để không chiếm ô bảng màu.
    quant = rgb.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')
    out = Image.new('RGBA', (w, h))
    dst = out.load()
    qpx = quant.load()
    for x in range(w):
        for y in range(h):
            if alpha[x][y] >= 118:
                r, g, b = qpx[x, y]
                dst[x, y] = (r, g, b, 255)
            else:
                dst[x, y] = TRANSPARENT
    return rim_darken(out, rim)


def crisp_scale(im, scale, colors=34, rim=0.62, sharpen=85):
    """
    Thu nhỏ sắc nét: lấy trung bình theo diện tích trên ảnh nhân sẵn độ trong suốt, làm nét lại bằng unsharp mask rồi ép MỖI điểm ảnh về màu gần nhất
    trong bảng màu rút từ chính tranh gốc (cụm màu của tranh pixel nên chỉ vài chục màu thuần, không có màu trung gian pha trộn), độ trong suốt
    cắt nhị phân, viền tối mảnh. Khác soft_scale ở chỗ không tăng sắc hay tương phản và bảng màu lấy từ nguồn, nên mép sắc và màu không loang.
    """
    w = max(1, int(round(im.width * scale)))
    h = max(1, int(round(im.height * scale)))
    # Bảng màu từ nguồn: chỉ các điểm ảnh đặc.
    source_rgb = Image.new('RGB', im.size, (30, 24, 34))
    source_rgb.paste(im.convert('RGB'), (0, 0), im.getchannel('A'))
    palette_image = source_rgb.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    raw = palette_image.getpalette()[:colors * 3]
    palette = []
    for i in range(0, len(raw), 3):
        palette.append((raw[i], raw[i + 1], raw[i + 2]))
    scaled = im.convert('RGBa').resize((w, h), Image.BOX).convert('RGBA')
    alpha = scaled.getchannel('A')
    rgb = Image.new('RGB', (w, h), (30, 24, 34))
    rgb.paste(scaled.convert('RGB'), (0, 0))
    rgb = rgb.filter(ImageFilter.UnsharpMask(radius=0.9, percent=sharpen, threshold=0))
    px = rgb.load()
    apx = alpha.load()
    out = Image.new('RGBA', (w, h), TRANSPARENT)
    dst = out.load()
    for y in range(h):
        for x in range(w):
            if apx[x, y] < 110:
                continue
            c = px[x, y]
            best = None
            for p in palette:
                d = (c[0] - p[0]) ** 2 + (c[1] - p[1]) ** 2 + (c[2] - p[2]) ** 2
                if best is None or d < best[0]:
                    best = (d, p)
            dst[x, y] = (best[1][0], best[1][1], best[1][2], 255)
    return rim_darken(out, rim)


def on_canvas(im, width, height, dx=0, dy=0, mirror=False):
    """Đặt ảnh vào khung width x height: căn giữa ngang, chân chạm hàng đáy; mirror lật gương trước khi đặt."""
    if mirror:
        im = im.transpose(Image.FLIP_LEFT_RIGHT)
    canvas = Image.new('RGBA', (width, height), TRANSPARENT)
    x = (width - im.width) // 2 + dx
    y = height - im.height + dy
    paste_clipped(canvas, im, x, y)
    return canvas


def paste_clipped(canvas, im, x, y):
    """Dán có cắt phần tràn khung (khung nhảy lên cao hoặc lệch ngang)."""
    src = im.load()
    dst = canvas.load()
    for sy in range(im.height):
        for sx in range(im.width):
            tx, ty = x + sx, y + sy
            if 0 <= tx < canvas.width and 0 <= ty < canvas.height and src[sx, sy][3] != 0:
                dst[tx, ty] = src[sx, sy]


def shift_rows(im, dx, dy, y0, y1):
    """Dịch các hàng [y0, y1) của khung dx, dy (dy âm là lên); phần còn lại giữ nguyên. Phần dịch ra ngoài khung bị cắt."""
    src = im.load()
    out = im.copy()
    dst = out.load()
    for y in range(max(0, y0), min(im.height, y1)):
        for x in range(im.width):
            dst[x, y] = TRANSPARENT
    for y in range(max(0, y0), min(im.height, y1)):
        for x in range(im.width):
            if src[x, y][3] == 0:
                continue
            tx, ty = x + dx, y + dy
            if 0 <= tx < im.width and 0 <= ty < im.height:
                dst[tx, ty] = src[x, y]
    return out


def shift_columns(im, dx, dy, x0, x1, y0, y1):
    """Dịch riêng một dải cột trong các hàng [y0, y1): dùng để đổi chân trái chân phải khi chạy."""
    src = im.load()
    out = im.copy()
    dst = out.load()
    for y in range(max(0, y0), min(im.height, y1)):
        for x in range(max(0, x0), min(im.width, x1)):
            dst[x, y] = TRANSPARENT
    for y in range(max(0, y0), min(im.height, y1)):
        for x in range(max(0, x0), min(im.width, x1)):
            if src[x, y][3] == 0:
                continue
            tx, ty = x + dx, y + dy
            if 0 <= tx < im.width and 0 <= ty < im.height:
                dst[tx, ty] = src[x, y]
    return out


def bob_up(im, split):
    """Nâng phần thân trên (các hàng trước split) lên một điểm ảnh mà không để khe: hàng sát chỗ cắt được nhân đôi."""
    out = shift_rows(im, 0, -1, 0, split)
    src = im.load()
    dst = out.load()
    for x in range(im.width):
        if dst[x, split - 1][3] == 0 and src[x, split - 1][3] != 0:
            dst[x, split - 1] = src[x, split - 1]
    return out


def walk_pair(base, split, x_mid, sway_rows):
    """
    Hai khung chạy: mỗi khung nhấc một bàn chân lên một điểm ảnh (chân trái ở khung đầu, chân phải ở khung sau), nhún thân và
    đưa phần trên (búi tóc, vai) lắc một điểm ảnh theo nhịp bước. sway_rows là số hàng trên cùng được lắc.
    """
    height = base.height
    first = bob_up(base, split)
    first = shift_columns(first, 0, -1, 0, x_mid, split, height)
    first = shift_rows(first, -1, 0, 0, sway_rows)
    second = bob_up(base, split)
    second = shift_columns(second, 0, -1, x_mid, base.width, split, height)
    second = shift_rows(second, 1, 0, 0, sway_rows)
    return first, second


def save(im, name, out_dir):
    path = os.path.join(out_dir, name + '.bytes')
    im.save(path, format='PNG')
    return path


# ----- Yasuo -----

def build_yasuo():
    """Trả về khung 36 x 50 (đứng 2, chạy 2, đánh, dùng chiêu cùng hai bản lật gương) cho Yasuo."""
    large = load('yasuo_large_native.png')
    key_white(large)
    despeckle(large, 2)
    large = trim(large)

    # Bản lớn cao 110 điểm ảnh gốc: thu 0,455 còn 50 cả búi tóc.
    scale = TARGET / large.height
    body = crisp_scale(large, scale)
    body = trim(body)

    # Tư thế lao tới: khôi phục lưới 4,3 điểm ảnh của ảnh 387 x 516, tách thân khỏi nền xanh dốc và khỏi vòng chém trăng khuyết.
    raw = load('yasuo_dash.png')
    native = native_from_blocks(raw, 4.3, 4.3, 3.9, 4.0)
    px = native.load()
    backgrounds = []
    for y in range(native.height):
        left = px[0, y]
        right = px[native.width - 1, y]
        backgrounds.append(((left[0] + right[0]) / 2.0, (left[1] + right[1]) / 2.0, (left[2] + right[2]) / 2.0))

    def distance(c, b):
        return ((c[0] - b[0]) ** 2 + (c[1] - b[1]) ** 2 + (c[2] - b[2]) ** 2) ** 0.5

    def is_slash(c):
        return c[2] >= 220 and c[0] >= 120 and c[1] >= 130 and c[2] - c[0] <= 90

    figure = Image.new('RGBA', native.size, TRANSPARENT)
    fpx = figure.load()
    for y in range(native.height):
        for x in range(native.width):
            c = px[x, y]
            if distance(c, backgrounds[y]) < 28 or is_slash(c):
                continue
            fpx[x, y] = (c[0], c[1], c[2], 255)
    # Vùng thân nằm giữa ảnh; bỏ các mảnh vụn nhỏ của vòng chém.
    figure = figure.crop((8, 30, 78, 92))
    despeckle(figure, 3)
    figure = trim(figure)
    # Hai tranh khác độ phóng: bản vừa của ảnh xếp thang 81 điểm ảnh gốc ứng với 50 trong trận, nên tư thế lao tới thu 50/81.
    dash = crisp_scale(figure, TARGET / 81.0)
    dash = trim(dash)

    width = int(round(36 * TARGET / 50.0))
    height = int(round(TARGET))
    base = on_canvas(body, width, height)
    legs_top = int(height * 0.76)
    frames = {}
    frames['idle_00'] = base
    # Thở: thân trên nhấp một điểm ảnh, búi tóc lắc theo.
    frames['idle_01'] = shift_rows(base, 0, 1, 0, int(height * 0.58))
    # Chạy: nhấc chân luân phiên, nhún thân, lắc búi tóc.
    frames['walk_0'], frames['walk_1'] = walk_pair(base, legs_top, width // 2, int(round(22 * TARGET / 50.0)))
    # Đánh và dùng chiêu: tư thế lao tới (hướng sang trái trong tranh), dùng chiêu thì nhấc lên khỏi mặt đất.
    frames['attack'] = on_canvas(dash, width, height, dx=-1)
    frames['cast'] = on_canvas(dash, width, height, dx=-1, dy=-int(round(9 * TARGET / 50.0)))
    # Bản lật gương của khung đánh và dùng chiêu cho lúc quay mặt sang phải.
    frames['attack_mirror'] = on_canvas(dash, width, height, dx=1, mirror=True)
    frames['cast_mirror'] = on_canvas(dash, width, height, dx=1, dy=-int(round(9 * TARGET / 50.0)), mirror=True)
    return frames


# ----- Zed -----

# Mức nghiêng ngang của thân trên theo từng khung đứng yên (điểm ảnh trong trận), lấy từ vòng lặp 0, 2, 4, 4, 2, 0 điểm ảnh gốc của video
# (nhân 0,625 rồi làm tròn thành 0, 1, 3, 3, 1, 0).
ZED_SWAY = [0, 1, 3, 3, 1, 0]  # nhân với TARGET / 50 khi dựng


def zed_row_fraction(row):
    """
    Phần độ nghiêng áp cho một hàng của thân Zed cao 50: thân và hông nghiêng hết, đùi ba phần tư rồi một phần tư, cổ chân và bàn chân
    đứng yên (các mốc đo trên video: hàng gốc 76, 80, 86 ứng với hàng 37, 39, 43 sau khi thu 0,625).
    """
    k = TARGET / 50.0
    if row <= 37 * k:
        return 1.0
    if row <= 39 * k:
        return 0.75
    if row <= 43 * k:
        return 0.25
    return 0.0


def shear(im, amount):
    """Nghiêng ngang cả thân theo mức amount ở thân trên, giảm dần xuống đùi, bàn chân đứng yên; mỗi hàng dịch nguyên hàng."""
    src = im.load()
    out = Image.new('RGBA', im.size, TRANSPARENT)
    dst = out.load()
    for y in range(im.height):
        dx = int(round(amount * zed_row_fraction(y)))
        for x in range(im.width):
            if src[x, y][3] == 0:
                continue
            tx = x + dx
            if 0 <= tx < im.width:
                dst[tx, y] = src[x, y]
    return out


def build_zed():
    """Trả về khung cho Zed (không có phần bóng): sáu khung đứng nghiêng ngang như video, hai khung chạy, đánh, dùng chiêu."""
    native = trim(load('zed_body_native.png'))

    # Thân cao 80 điểm ảnh gốc (cả gai mũ giáp): thu 0,625 còn 50.
    scale = TARGET / native.height
    body = crisp_scale(native, scale)
    body = trim(body)

    # Lề hai bên cho thân nghiêng ngang tới 5 điểm ảnh khi lao tới đánh.
    height = int(round(TARGET))
    width = body.width + int(round(12 * TARGET / 50.0))
    base = on_canvas(body, width, height)

    frames = {}
    for index in range(len(ZED_SWAY)):
        frames['idle_%02d' % index] = shear(base, ZED_SWAY[index] * TARGET / 50.0)
    legs_top = int(height * 0.72)
    frames['walk_0'], frames['walk_1'] = walk_pair(base, legs_top, width // 2, int(round(16 * TARGET / 50.0)))
    # Đánh: thân trên lao tới nghiêng sang phải năm điểm ảnh, bàn chân đứng yên; dùng chiêu: bật cả người lên ba điểm ảnh.
    attack = shear(base, 5 * TARGET / 50.0)
    cast = shift_rows(base, 0, -int(round(3 * TARGET / 50.0)), 0, height)
    frames['attack'] = attack
    frames['cast'] = cast
    frames['attack_mirror'] = attack.transpose(Image.FLIP_LEFT_RIGHT)
    frames['cast_mirror'] = cast.transpose(Image.FLIP_LEFT_RIGHT)
    return frames


# ----- Xuất -----

def preview(sheets, path, zoom=8):
    """Ảnh xem trước: mỗi tướng một hàng, các khung xếp ngang phóng lớn trên nền xanh."""
    rows = []
    for name, frames in sheets:
        rows.append((name, frames))
    width = 8
    height = 8
    for _, frames in rows:
        row_w = 8
        row_h = 0
        for im in frames.values():
            row_w += im.width * zoom + 8
            row_h = max(row_h, im.height * zoom)
        width = max(width, row_w)
        height += row_h + 8
    sheet = Image.new('RGBA', (width, height), (127, 182, 214, 255))
    y = 8
    for _, frames in rows:
        x = 8
        row_h = max(im.height * zoom for im in frames.values())
        for im in frames.values():
            big = im.resize((im.width * zoom, im.height * zoom), Image.NEAREST)
            sheet.alpha_composite(big, (x, y + row_h - big.height))
            x += big.width + 8
        y += row_h + 8
    sheet.save(path)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', default=DEFAULT_OUT)
    parser.add_argument('--preview', default='')
    parser.add_argument('--no-write', action='store_true')
    parser.add_argument('--height', type=float, default=50.0, help='chiều cao đích của tướng, điểm ảnh (cỡ 64 dùng 64)')
    args = parser.parse_args()
    global TARGET
    TARGET = args.height

    yasuo = build_yasuo()
    zed = build_zed()
    if not args.no_write:
        for key, im in yasuo.items():
            save(im, 'yasuo_' + key, args.out)
        for key, im in zed.items():
            save(im, 'zed_' + key, args.out)
    if args.preview:
        preview([('yasuo', yasuo), ('zed', zed)], args.preview)
    sys.stdout.write('Yasuo %dx%d, %d khung; Zed %dx%d, %d khung\n' % (
        yasuo['idle_00'].width, yasuo['idle_00'].height, len(yasuo), zed['idle_00'].width, zed['idle_00'].height, len(zed)))


if __name__ == '__main__':
    main()
