# Đưa trụ và lính về đúng tỉ lệ của game gốc so với tướng.
#
# Số đo lấy từ ảnh chụp game gốc (1920 x 1080, camera 56 độ): tướng cao khoảng 100 điểm ảnh, lính cận chiến 65, lính pháp sư 55, trụ ngoài
# (tính cả pha lê trên đỉnh) 330, tức trụ cao 3,2 đến 3,3 lần tướng, lính cận chiến 0,65 và lính pháp sư 0,55 lần tướng. Tướng trong trận cao
# khoảng 47 điểm ảnh (Lee Sin 42 đến Yasuo, Zed 50) nên mục tiêu là: trụ cao khoảng 152, lính cận chiến 31, lính pháp sư 26, lính công thành 42.
# Tranh trụ và lính cắt từ bản đồ pixel của Riot nhưng hai đội lệch nhau (lính cận chiến đỏ 38, xanh 28; pháp sư đỏ 18, xanh 21) nên chuẩn hóa
# theo loại, không theo đội: mỗi loại một chiều cao đích, cả bốn khung của một lính dùng chung một hệ số để không giật khi đổi khung.
#
# Phóng hoặc thu mềm để không lộ khối 1 và 2 điểm ảnh xen kẽ: nhân bốn bằng lọc điểm rồi lấy trung bình theo diện tích về cỡ đích, giới hạn
# bảng màu, cắt độ trong suốt nhị phân và viền tối mảnh. Nguồn gốc nằm ở src/structures nên chạy lại nhiều lần vẫn cho cùng một kết quả.
#
# Cách chạy: python scale-world.py [--out <thư mục>] [--tower-factor 1.75] [--preview <png>] [--no-write]
import argparse
import os
from PIL import Image, ImageEnhance, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, 'src', 'structures')
DEFAULT_OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'client', 'MobaClient', 'Assets', 'Resources', 'PixelArt'))
TRANSPARENT = (0, 0, 0, 0)

# Chiều cao phần có hình của khung đầu tiên, tính bằng điểm ảnh trong trận.
MINION_HEIGHT = {'melee': 31, 'caster': 26, 'cannon': 42}
TEAMS = ('blue', 'red')
FRAMES = 4


def rim_darken(im, factor):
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


def soft_scale(im, factor, colors, rim=0.78):
    big = im.resize((im.width * 4, im.height * 4), Image.NEAREST)
    w = max(1, int(round(im.width * factor)))
    h = max(1, int(round(im.height * factor)))
    scaled = big.convert('RGBa').resize((w, h), Image.BOX).convert('RGBA')
    px = scaled.load()
    alpha = [[px[x, y][3] for y in range(h)] for x in range(w)]
    rgb = Image.new('RGB', (w, h), (30, 24, 34))
    rgb.paste(scaled.convert('RGB'), (0, 0))
    rgb = ImageEnhance.Contrast(rgb).enhance(1.06)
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


def content_height(im):
    box = im.getchannel('A').point(lambda v: 255 if v > 0 else 0).getbbox()
    if box is None:
        return 0
    return box[3] - box[1]


def build(tower_factor):
    """Trả về danh sách (tên tệp, ảnh) của hai trụ và 24 khung lính."""
    results = []
    for team in TEAMS:
        name = 'tower_' + team
        source = Image.open(os.path.join(SRC, name + '_native.png')).convert('RGBA')
        results.append((name, soft_scale(source, tower_factor, 56)))
    for team in TEAMS:
        for kind in ('melee', 'caster', 'cannon'):
            frames = []
            for index in range(FRAMES):
                frames.append(Image.open(os.path.join(SRC, 'minions', 'minion_%s_%s_%d.png' % (team, kind, index))).convert('RGBA'))
            factor = MINION_HEIGHT[kind] / float(content_height(frames[0]))
            for index in range(FRAMES):
                results.append(('minion_%s_%s_%d' % (team, kind, index), soft_scale(frames[index], factor, 40)))
            print('minion %s %s: %dx%d x%.2f -> %dx%d' % (team, kind, frames[0].width, frames[0].height, factor, results[-1][1].width, results[-1][1].height))
    return results


def preview(results, path):
    pick = ['tower_blue', 'tower_red']
    for team in TEAMS:
        for kind in ('melee', 'caster', 'cannon'):
            pick.append('minion_%s_%s_0' % (team, kind))
    images = []
    for name, im in results:
        if name in pick:
            images.append(im)
    scale = 3
    width = sum(i.width for i in images) * scale + 16 * (len(images) + 1)
    height = max(i.height for i in images) * scale + 24
    sheet = Image.new('RGBA', (width, height), (96, 120, 86, 255))
    ground = height - 10
    x = 16
    for im in images:
        big = im.resize((im.width * scale, im.height * scale), Image.NEAREST)
        sheet.alpha_composite(big, (x, ground - big.height))
        x += big.width + 16
    sheet.save(path)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', default=DEFAULT_OUT)
    parser.add_argument('--tower-factor', type=float, default=1.75)
    parser.add_argument('--preview', default='')
    parser.add_argument('--no-write', action='store_true')
    args = parser.parse_args()
    results = build(args.tower_factor)
    for name, im in results:
        if name.startswith('tower_'):
            print('%s: -> %dx%d' % (name, im.width, im.height))
    if args.preview:
        preview(results, args.preview)
    if not args.no_write:
        for name, im in results:
            im.save(os.path.join(args.out, name + '.bytes'), format='PNG')
        print('đã ghi %d tệp vào %s' % (len(results), args.out))


if __name__ == '__main__':
    main()
