# Kết xuất ba tướng từ mô hình gốc (.glb tải từ modelviewer.lol, lưu ở D:\game model) bằng Blender theo plans/<tướng>.json rồi biến thành tờ khung pixel art
# mềm cỡ 64, cùng phong cách với trụ và lính vẽ tay: mỗi khung kết xuất gấp 4 lần, thu bằng trung bình diện tích (mềm, giữ chi tiết ảnh dán gốc),
# làm nét nhẹ, ép về một bảng màu chung của cả bộ khung (không nhấp nháy màu giữa các khung), độ trong suốt cắt nhị phân, viền màu một điểm ảnh.
# Tờ khung: hàng = 8 hướng, cột = đứng 4, đi 8, đánh 5, dùng chiêu 4; tệp thông số <tướng>_sheetinfo.json đúng định dạng PixelSheets của Unity.
# Cách chạy: python build_champions3d.py yasuo|zed|leesin|all [--no-render] [--colors 56] [--install]
import argparse
import json
import os
import shutil
import subprocess
import sys

from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
BLENDER = os.environ.get('BLENDER_EXE', r'D:\DevTools\Blender\Blender Foundation\Blender 4.5\blender.exe')
RESOURCES = os.path.normpath(os.path.join(HERE, '..', '..', 'client', 'MobaClient', 'Assets', 'Resources', 'PixelArt'))
OUT = os.path.normpath(os.path.join(HERE, '..', 'art', 'out', 'champions3d'))
WORK = os.path.join(os.environ.get('TEMP', HERE), 'moba-champions3d')
ANIMS = [('idle', 4), ('walk', 8), ('attack', 5), ('cast', 4)]
SCALE = 4


def render(name, dirs=8):
    work = os.path.join(WORK, name)
    os.makedirs(work, exist_ok=True)
    args = [BLENDER, '-b', '-P', os.path.join(HERE, 'import_champion.py'), '--', '--plan', os.path.join(HERE, 'plans', name + '.json'), '--out', work,
            '--dirs', ','.join(str(d) for d in range(dirs))]
    result = subprocess.run(args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding='utf-8', errors='replace')
    if result.returncode != 0 or 'Traceback' in result.stdout:
        sys.stdout.write(result.stdout[-3000:])
        raise SystemExit('Blender báo lỗi khi kết xuất ' + name)
    return work


def soft_down(im):
    """Thu gấp SCALE lần: trung bình trên ảnh nhân sẵn độ trong suốt, làm nét nhẹ, độ đặc theo nửa diện tích."""
    w = im.width // SCALE
    h = im.height // SCALE
    small = im.convert('RGBa').resize((w, h), Image.BOX).convert('RGBA')
    alpha = small.getchannel('A').point(lambda v: 255 if v >= 120 else 0)
    rgb = small.convert('RGB').filter(ImageFilter.UnsharpMask(radius=0.8, percent=70, threshold=1))
    out = rgb.convert('RGBA')
    out.putalpha(alpha)
    return out


def shared_palette(frames, colors):
    total = sum(sum(1 for a in im.getchannel('A').getdata() if a) for im in frames)
    side = int(total ** 0.5) + 2
    strip = Image.new('RGB', (side, side))
    pixels = []
    for im in frames:
        for p in im.getdata():
            if p[3]:
                pixels.append(p[:3])
    strip.putdata(pixels + [(0, 0, 0)] * (side * side - len(pixels)))
    return strip.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)


def apply_palette(im, palette_image):
    rgb = Image.new('RGB', im.size, (0, 0, 0))
    rgb.paste(im.convert('RGB'))
    q = rgb.quantize(palette=palette_image, dither=Image.Dither.NONE).convert('RGBA')
    q.putalpha(im.getchannel('A'))
    return q


def outline(im):
    w, h = im.size
    src = im.load()
    out = im.copy()
    dst = out.load()
    for y in range(h):
        for x in range(w):
            if src[x, y][3]:
                continue
            best = None
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and src[nx, ny][3]:
                    c = src[nx, ny]
                    if best is None or sum(c[:3]) < sum(best[:3]):
                        best = c
            if best is not None:
                dst[x, y] = (int(best[0] * 0.38), int(best[1] * 0.38), int(best[2] * 0.44), 255)
    return out


def build(name, args):
    plan = json.load(open(os.path.join(HERE, 'plans', name + '.json'), encoding='utf-8'))
    pivot = plan['canvas'][2]
    # Kế hoạch có thể tự khai số khung từng hoạt ảnh (lính: đứng 2, đi 4, đánh 3) và số hướng (trụ: 1).
    anims = [(k, v['frames']) for k, v in plan['anims'].items()]
    dirs = plan.get('directions', 8)
    work = os.path.join(WORK, name) if args.no_render else render(name, dirs)
    frames = []
    for d in range(dirs):
        for anim, count in anims:
            for i in range(count):
                frames.append(soft_down(Image.open(os.path.join(work, '%s_d%d_%s_%d.png' % (name, d, anim, i))).convert('RGBA')))
    palette = shared_palette(frames, args.colors)
    frames = [outline(apply_palette(im, palette)) for im in frames]
    box = None
    for im in frames:
        b = im.getbbox()
        if b:
            box = list(b) if box is None else [min(box[0], b[0]), min(box[1], b[1]), max(box[2], b[2]), max(box[3], b[3])]
    left, top, right, bottom = max(0, box[0] - 1), max(0, box[1] - 1), min(frames[0].width, box[2] + 1), min(frames[0].height, box[3] + 1)
    cell_w, cell_h = right - left, bottom - top
    per_dir = sum(c for _, c in anims)
    sheet = Image.new('RGBA', (cell_w * per_dir, cell_h * dirs), (0, 0, 0, 0))
    for index, im in enumerate(frames):
        sheet.paste(im.crop((left, top, right, bottom)), ((index % per_dir) * cell_w, (index // per_dir) * cell_h))
    info = {'cellW': cell_w, 'cellH': cell_h, 'pivot': pivot - (frames[0].height - bottom), 'directions': dirs, 'idle': 0, 'walk': 0, 'attack': 0, 'cast': 0}
    for anim, count in anims:
        info[anim] = count
    os.makedirs(OUT, exist_ok=True)
    sheet.save(os.path.join(OUT, name + '_sheet.png'))
    with open(os.path.join(OUT, name + '_sheetinfo.json'), 'w', encoding='utf-8') as f:
        json.dump(info, f)
    sys.stdout.write('%s: ô %dx%d, pivot %d\n' % (name, cell_w, cell_h, info['pivot']))
    if args.install:
        shutil.copyfile(os.path.join(OUT, name + '_sheet.png'), os.path.join(RESOURCES, name + '_sheet.bytes'))
        shutil.copyfile(os.path.join(OUT, name + '_sheetinfo.json'), os.path.join(RESOURCES, name + '_sheetinfo.json'))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('target')
    parser.add_argument('--no-render', action='store_true')
    parser.add_argument('--colors', type=int, default=56)
    parser.add_argument('--install', action='store_true')
    args = parser.parse_args()
    names = ['yasuo', 'zed', 'leesin'] if args.target == 'all' else args.target.split(',')
    for name in names:
        build(name, args)


if __name__ == '__main__':
    main()
