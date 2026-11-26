# Gom khung lính (asset_minion.py) thành sáu tờ khung minion_<phe>_<loại>_sheet.bytes cùng tệp thông số (đứng 2, đi 4, đánh 3, không có dùng chiêu).
import json
import os
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ANIMS = [('idle', 2), ('walk', 4), ('attack', 3)]
# Cỡ khung (rộng, cao, pivot) của từng loại, khớp CANVAS trong asset_minion.py (tệp đó chạy trong Blender nên không nhập được ở đây).
CANVAS = {'melee': (56, 60, 10), 'caster': (52, 64, 10), 'cannon': (72, 60, 10)}


def build(args, run_blender, pixelize, crop_all, write_png):
    work = os.path.join(args.work, 'minions')
    os.makedirs(work, exist_ok=True)
    if not args.no_render:
        run_blender('asset_minion.py', work)
    for team in ('blue', 'red'):
        for kind in ('melee', 'caster', 'cannon'):
            width, height, pivot = CANVAS[kind]
            frames = []
            for d in range(8):
                for anim, count in ANIMS:
                    for i in range(count):
                        frames.append(Image.open(os.path.join(work, 'minion_%s_%s_d%d_%s_%d.png' % (team, kind, d, anim, i))).convert('RGBA'))
            small = pixelize.pixelize_set(frames, 4, args.colors)
            small, new_pivot = crop_all(small, pivot)
            cell_w, cell_h = small[0].width, small[0].height
            per_dir = sum(c for _, c in ANIMS)
            sheet = Image.new('RGBA', (cell_w * per_dir, cell_h * 8), (0, 0, 0, 0))
            for index, im in enumerate(small):
                sheet.paste(im, ((index % per_dir) * cell_w, (index // per_dir) * cell_h))
            name = 'minion_%s_%s' % (team, kind)
            write_png(sheet, name + '_sheet', args.out)
            info = {'cellW': cell_w, 'cellH': cell_h, 'pivot': new_pivot, 'directions': 8, 'idle': 2, 'walk': 4, 'attack': 3, 'cast': 0}
            with open(os.path.join(args.out, name + '_sheetinfo.json'), 'w', encoding='utf-8') as f:
                json.dump(info, f)
            sys.stdout.write('%s: %dx%d pivot %d\n' % (name, cell_w, cell_h, new_pivot))
