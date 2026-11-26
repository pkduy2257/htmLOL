# Xem nhanh một tập khung đã kết xuất: ghép các tệp theo mẫu tên thành lưới pixel hóa phóng lên.
#   python preview_sheet.py <thư mục kết xuất> <tiền tố> <png ra> --rows d0,d1,... --cols idle_0,walk_2,... [--zoom 4]
import argparse
import os
import sys
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pixelize

parser = argparse.ArgumentParser()
parser.add_argument('folder')
parser.add_argument('prefix')
parser.add_argument('out')
parser.add_argument('--rows', default='d0,d2,d4,d6')
parser.add_argument('--cols', default='idle_0,walk_0,walk_2,attack_2,cast_2')
parser.add_argument('--zoom', type=int, default=4)
parser.add_argument('--colors', type=int, default=32)
args = parser.parse_args()
rows = args.rows.split(',')
cols = args.cols.split(',')
names = []
frames = []
for r in rows:
    for c in cols:
        path = os.path.join(args.folder, '%s_%s_%s.png' % (args.prefix, r, c))
        if os.path.exists(path):
            names.append((r, c))
            frames.append(Image.open(path).convert('RGBA'))
small = pixelize.pixelize_set(frames, 4, args.colors)
cell_w = small[0].width
cell_h = small[0].height
sheet = Image.new('RGBA', (len(cols) * (cell_w + 4), len(rows) * (cell_h + 4)), (96, 120, 86, 255))
for i, (r, c) in enumerate(names):
    x = cols.index(c) * (cell_w + 4)
    y = rows.index(r) * (cell_h + 4)
    sheet.alpha_composite(small[i], (x, y))
sheet.resize((sheet.width * args.zoom, sheet.height * args.zoom), Image.NEAREST).convert('RGB').save(args.out)
print(sheet.size, len(frames))
