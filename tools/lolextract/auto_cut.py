# Cắt tự động hiệu ứng chính của một video kỹ năng: khung thưa 0,25 giây làm nền trung vị, đo "năng lượng" hiệu ứng (điểm ảnh khác nền, đậm màu hoặc
# rất sáng) từng khung để tìm lúc chiêu bung mạnh nhất, trích khung dày quanh đó, rồi gọi cut_vfx.py (bám theo tâm nếu hiệu ứng bay).
# Cách chạy: python auto_cut.py <video> <tên> <thư mục ra> [--hue lo,hi] [--track W,H] [--before 0.4] [--after 0.8] [--scale 0.45] [--peak giây]
import argparse
import glob
import json
import os
import shutil
import subprocess
import sys

from PIL import Image, ImageChops

HERE = os.path.dirname(os.path.abspath(__file__))
FRAMES = os.path.normpath(os.path.join(HERE, '..', 'vfx-reference', 'video-frames.mjs'))
ENV = dict(os.environ, PLAYWRIGHT_BROWSERS_PATH=r'D:\DevTools\ms-playwright', PYTHONIOENCODING='utf-8')


def grab(video, folder, times, prefix):
    if os.path.isdir(folder):
        shutil.rmtree(folder)
    subprocess.run(['node', FRAMES, video, folder, '--times', ','.join('%.2f' % t for t in times), '--prefix', prefix], check=True, env=ENV, capture_output=True)
    return sorted(glob.glob(os.path.join(folder, '*.png')))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('video')
    ap.add_argument('name')
    ap.add_argument('out')
    ap.add_argument('--hue', default='')
    ap.add_argument('--track', default='')
    ap.add_argument('--before', type=float, default=0.4)
    ap.add_argument('--after', type=float, default=0.8)
    ap.add_argument('--scale', type=float, default=0.45)
    ap.add_argument('--peak', type=float, default=-1)
    a = ap.parse_args()
    work = os.path.join(a.out, '_work', a.name)
    sparse = grab(a.video, os.path.join(work, 'bg'), [0.3 + 0.25 * i for i in range(56)], 'b')
    sys.path.insert(0, HERE)
    import cut_vfx
    bg = cut_vfx.median_background(sparse)
    if a.peak < 0:
        best = (0, 0)
        for i, p in enumerate(sparse):
            f = Image.open(p).convert('RGB')
            d = ImageChops.difference(f, bg).convert('L').point(lambda v: 255 if v > 45 else 0)
            hsv = f.convert('HSV')
            if a.hue:
                lo, hi = (int(v) for v in a.hue.split(','))
                m = hsv.getchannel(0).point(lambda v: 255 if lo <= v <= hi else 0)
            else:
                m = ImageChops.lighter(hsv.getchannel(1).point(lambda v: 255 if v > 90 else 0), hsv.getchannel(2).point(lambda v: 255 if v > 215 else 0))
            e = ImageChops.multiply(d, m).histogram()[255]
            if e > best[0]:
                best = (e, 0.3 + 0.25 * i)
        a.peak = best[1]
    dense = grab(a.video, os.path.join(work, 'fx'), [a.peak - a.before + 0.04 * i for i in range(int((a.before + a.after) / 0.04))], 'f')
    bgdir = os.path.join(work, 'bg')
    # hộp: hợp các vùng khác nền mạnh của khung dày (bỏ 5% mép)
    box = None
    for p in dense:
        f = Image.open(p).convert('RGB')
        bb = ImageChops.difference(f, bg).convert('L').point(lambda v: 255 if v > 60 else 0).getbbox()
        if bb:
            box = list(bb) if box is None else [min(box[0], bb[0]), min(box[1], bb[1]), max(box[2], bb[2]), max(box[3], bb[3])]
    box = box or [0, 0, 1056, 720]
    env = dict(ENV)
    if a.hue:
        env['VFX_HUE'] = a.hue
    args = [sys.executable, os.path.join(HERE, 'cut_vfx.py'), os.path.join(work, 'fx'), bgdir, ','.join(str(v) for v in box), str(a.scale), a.name, a.out]
    if a.track:
        args.append('track:' + a.track)
    r = subprocess.run(args, env=env, capture_output=True, text=True, encoding='utf-8', errors='replace')
    print(a.name, 'đỉnh %.2f s' % a.peak, 'hộp', box, r.stdout.strip().splitlines()[-1] if r.stdout.strip() else r.stderr[-300:])


if __name__ == '__main__':
    main()
