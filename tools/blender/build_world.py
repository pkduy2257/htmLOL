# Dựng toàn bộ tranh 3D pixel art của game: gọi Blender kết xuất các mô hình (asset_*.py), pixel hóa bằng pixelize.py, cắt lề, rồi ghi PNG đuôi .bytes
# vào client/MobaClient/Assets/Resources/PixelArt cùng tệp thông số .json của từng tờ khung.
#
#   python build_world.py tower                  trụ xanh và trụ đỏ (một khung mỗi trụ)
#   python build_world.py yasuo|zed|leesin       tướng: 8 hướng x (đứng 4, đi 8, đánh 5, dùng chiêu 4), gom thành một tờ <tên>_sheet.bytes
#   python build_world.py minions                sáu loại lính
#   python build_world.py all
# Tuỳ chọn: --out <thư mục>, --work <thư mục kết xuất tạm>, --no-render (dùng lại khung đã kết xuất), --colors 40.
#
# Tờ khung của tướng: mỗi hàng một hướng (0 quay mặt về camera, tăng dần theo chiều kim đồng hồ trên màn hình: 1 chếch phải gần, 2 sang phải,
# 3 chếch phải xa, 4 quay lưng, 5 chếch trái xa, 6 sang trái, 7 chếch trái gần), mỗi cột một khung theo thứ tự đứng, đi, đánh, dùng chiêu.
# Mọi khung cùng cỡ; pivot là số điểm ảnh từ hàng đáy lên tới điểm chân (gốc toạ độ mô hình), C# dùng để đặt sprite cho chân khớp vị trí đơn vị.
import argparse
import json
import os
import subprocess
import sys
import tempfile

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import pixelize

BLENDER = os.environ.get('BLENDER_EXE', r'D:\DevTools\Blender\Blender Foundation\Blender 4.5\blender.exe')
DEFAULT_OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'client', 'MobaClient', 'Assets', 'Resources', 'PixelArt'))
SCALE = 4

CHAMPION_ANIMS = [('idle', 4), ('walk', 8), ('attack', 5), ('cast', 4)]
CHAMPION_CANVAS = {'yasuo': (80, 80, 14), 'zed': (88, 80, 14), 'leesin': (80, 80, 14)}


def run_blender(script, work, extra=None):
    args = [BLENDER, '-b', '-P', os.path.join(HERE, script), '--', '--out', work]
    if extra:
        args += extra
    result = subprocess.run(args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding='utf-8', errors='replace')
    if result.returncode != 0 or 'Traceback' in result.stdout:
        sys.stdout.write(result.stdout[-4000:])
        raise SystemExit('Blender báo lỗi khi chạy ' + script)


def union_box(frames):
    box = None
    for im in frames:
        b = im.getchannel('A').getbbox()
        if b is None:
            continue
        if box is None:
            box = list(b)
        else:
            box = [min(box[0], b[0]), min(box[1], b[1]), max(box[2], b[2]), max(box[3], b[3])]
    return box


def crop_all(frames, pivot, margin=1):
    """Cắt chung mọi khung theo hộp bao hợp của cả bộ (chừa lề), trả về khung mới và pivot mới (điểm ảnh từ đáy lên điểm chân)."""
    box = union_box(frames)
    left = max(0, box[0] - margin)
    top = max(0, box[1] - margin)
    right = min(frames[0].width, box[2] + margin)
    bottom = min(frames[0].height, box[3] + margin)
    cropped = [im.crop((left, top, right, bottom)) for im in frames]
    new_pivot = pivot - (frames[0].height - bottom)
    return cropped, new_pivot


def write_png(im, name, out):
    path = os.path.join(out, name + '.bytes')
    im.save(path, format='PNG')
    return path


def build_tower(args):
    import asset_tower_info as info
    work = os.path.join(args.work, 'tower')
    os.makedirs(work, exist_ok=True)
    if not args.no_render:
        run_blender('asset_tower.py', work)
    names = ['blue', 'red']
    frames = [Image.open(os.path.join(work, 'tower_%s.png' % n)).convert('RGBA') for n in names]
    small = pixelize.pixelize_set(frames, SCALE, args.colors)
    small, pivot = crop_all(small, info.PIVOT)
    for n, im in zip(names, small):
        write_png(im, 'tower_' + n, args.out)
    with open(os.path.join(args.out, 'tower_info.json'), 'w', encoding='utf-8') as f:
        json.dump({'pivot': pivot, 'width': small[0].width, 'height': small[0].height}, f)
    sys.stdout.write('trụ: %dx%d pivot %d\n' % (small[0].width, small[0].height, pivot))


def build_champion(name, args):
    width, height, pivot = CHAMPION_CANVAS[name]
    work = os.path.join(args.work, name)
    os.makedirs(work, exist_ok=True)
    if not args.no_render:
        run_blender('asset_%s.py' % name, work)
    frames = []
    order = []
    for d in range(8):
        for anim, count in CHAMPION_ANIMS:
            for i in range(count):
                frames.append(Image.open(os.path.join(work, '%s_d%d_%s_%d.png' % (name, d, anim, i))).convert('RGBA'))
                order.append((d, anim, i))
    small = pixelize.pixelize_set(frames, SCALE, args.colors)
    small, pivot = crop_all(small, pivot)
    cell_w, cell_h = small[0].width, small[0].height
    per_dir = sum(c for _, c in CHAMPION_ANIMS)
    sheet = Image.new('RGBA', (cell_w * per_dir, cell_h * 8), (0, 0, 0, 0))
    for index, im in enumerate(small):
        sheet.paste(im, ((index % per_dir) * cell_w, (index // per_dir) * cell_h))
    write_png(sheet, name + '_sheet', args.out)
    info = {'cellW': cell_w, 'cellH': cell_h, 'pivot': pivot, 'directions': 8}
    for anim, count in CHAMPION_ANIMS:
        info[anim] = count
    with open(os.path.join(args.out, name + '_sheetinfo.json'), 'w', encoding='utf-8') as f:
        json.dump(info, f)
    sys.stdout.write('%s: %d khung %dx%d, pivot %d\n' % (name, len(small), cell_w, cell_h, pivot))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('target')
    parser.add_argument('--out', default=DEFAULT_OUT)
    parser.add_argument('--work', default=os.path.join(tempfile.gettempdir(), 'moba-blender'))
    parser.add_argument('--no-render', action='store_true')
    parser.add_argument('--colors', type=int, default=40)
    args = parser.parse_args()
    os.makedirs(args.out, exist_ok=True)
    targets = [args.target]
    if args.target == 'all':
        targets = ['tower', 'yasuo', 'zed', 'leesin', 'minions']
    for t in targets:
        if t == 'tower':
            build_tower(args)
        elif t in CHAMPION_CANVAS:
            build_champion(t, args)
        elif t == 'minions':
            import build_minions
            build_minions.build(args, run_blender, pixelize, crop_all, write_png)
        else:
            raise SystemExit('không biết mục tiêu: ' + t)


if __name__ == '__main__':
    main()
