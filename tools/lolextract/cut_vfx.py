# Cắt hiệu ứng chiêu từ video kỹ năng chính thức của Riot (camera đứng yên): dựng nền tĩnh bằng trung vị nhiều khung thưa, lấy phần khác nền rõ rệt
# trong một hộp quanh hiệu ứng, làm độ trong suốt theo độ lệch so với nền (hiệu ứng LMHT phần lớn là sáng cộng thêm), rồi thu nhỏ theo tỉ lệ của game
# mình và pixel hóa (bảng màu chung, độ trong suốt cắt bậc, viền màu). Ra tờ khung ngang và ảnh xem trước.
# Cách chạy: python cut_vfx.py <thư mục khung> <thư mục khung nền> <hộp x0,y0,x1,y1> <hệ số thu> <tên ra> <thư mục ra>
import glob
import os
import sys

from PIL import Image, ImageChops, ImageFilter


def median_background(paths):
    ims = [Image.open(p).convert('RGB') for p in paths]
    w, h = ims[0].size
    out = Image.new('RGB', (w, h))
    bands = []
    for c in range(3):
        stack = [im.getchannel(c) for im in ims]
        # trung vị từng điểm ảnh: sắp các lớp bằng phép min/max liên tiếp (đủ nhanh cho ~20 khung)
        data = [list(s.getdata()) for s in stack]
        med = [sorted(vals)[len(vals) // 2] for vals in zip(*data)]
        band = Image.new('L', (w, h))
        band.putdata(med)
        bands.append(band)
    return Image.merge('RGB', bands)


HUE = os.environ.get('VFX_HUE', '')


def hue_mask(f):
    """Mặt nạ theo sắc độ của hiệu ứng (biến môi trường VFX_HUE=lo,hi theo thang 0..255 của Pillow, ví dụ 110,150 cho xanh lam), bỏ lính và tướng."""
    if not HUE:
        return None
    lo, hi = (int(v) for v in HUE.split(','))
    h, sat, val = f.convert('HSV').split()
    hm = h.point(lambda v: 255 if lo <= v <= hi else 0)
    sm = sat.point(lambda v: 255 if v > 50 else 0)
    bright = val.point(lambda v: 255 if v > 200 else 0)
    return ImageChops.lighter(ImageChops.multiply(hm, sm), ImageChops.multiply(bright, hm.filter(ImageFilter.MaxFilter(9))))


def cut(frame, bg, box, threshold=28):
    f = frame.crop(box)
    b = bg.crop(box)
    diff = ImageChops.difference(f, b).convert('L')
    alpha = diff.point(lambda v: 0 if v < threshold else min(255, (v - threshold) * 4))
    hm = hue_mask(f)
    if hm is not None:
        alpha = ImageChops.multiply(alpha, hm.filter(ImageFilter.MaxFilter(3)))
    alpha = alpha.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.MinFilter(3))
    # Màu hiệu ứng: phần sáng hơn nền (cộng thêm) được giữ, còn lại lấy màu khung.
    rgba = f.convert('RGBA')
    rgba.putalpha(alpha)
    return rgba


def largest_blob(im):
    a = im.getchannel('A').point(lambda v: 255 if v > 60 else 0)
    w, h = a.size
    px = a.load()
    seen = set()
    best = []
    for y in range(0, h, 2):
        for x in range(0, w, 2):
            if px[x, y] and (x, y) not in seen:
                stack = [(x, y)]
                comp = []
                seen.add((x, y))
                while stack:
                    cx, cy = stack.pop()
                    comp.append((cx, cy))
                    for nx, ny in ((cx + 2, cy), (cx - 2, cy), (cx, cy + 2), (cx, cy - 2), (cx + 2, cy + 2), (cx - 2, cy - 2), (cx + 2, cy - 2), (cx - 2, cy + 2)):
                        if 0 <= nx < w and 0 <= ny < h and px[nx, ny] and (nx, ny) not in seen:
                            seen.add((nx, ny))
                            stack.append((nx, ny))
                if len(comp) > len(best):
                    best = comp
    if not best:
        return im
    xs = [p[0] for p in best]
    ys = [p[1] for p in best]
    pad = 10
    keep = Image.new('L', (w, h), 0)
    keep.paste(255, (max(0, min(xs) - pad), max(0, min(ys) - pad), min(w, max(xs) + pad), min(h, max(ys) + pad)))
    out = im.copy()
    out.putalpha(ImageChops.multiply(im.getchannel('A'), keep))
    return out


def pixelize(frames, scale, colors=64):
    """
    Thu về cỡ trong trận mà giữ nét: lấy trung bình diện tích trên ảnh nhân sẵn alpha, làm nét nhẹ, một bảng màu chung (64 màu) cho cả tờ để khung
    không nhấp nháy màu, alpha 4 bậc (0, 1/3, 2/3, đặc) cho mép quầng sáng mềm mà không nhòe, rồi bỏ điểm ảnh đứng lẻ (dưới 2 láng giềng đặc) để
    mép không lởm chởm.
    """
    small = []
    frames = [largest_blob(im) for im in frames]
    for im in frames:
        w, h = max(1, int(im.width * scale)), max(1, int(im.height * scale))
        s = im.convert('RGBa').resize((w, h), Image.BOX).convert('RGBA')
        rgb = s.convert('RGB').filter(ImageFilter.UnsharpMask(radius=0.7, percent=60, threshold=2))
        s2 = rgb.convert('RGBA')
        s2.putalpha(s.getchannel('A'))
        small.append(s2)
    strip = Image.new('RGB', (sum(s.width for s in small), max(s.height for s in small)))
    x = 0
    for s in small:
        strip.paste(s.convert('RGB'), (x, 0), s.getchannel('A'))
        x += s.width
    pal = strip.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    out = []
    for s in small:
        q = s.convert('RGB').quantize(palette=pal, dither=Image.Dither.NONE).convert('RGBA')
        a = s.getchannel('A').point(lambda v: 0 if v < 48 else (90 if v < 110 else (175 if v < 180 else 255)))
        px = a.load()
        w, h = a.size
        lone = []
        for y in range(h):
            for x in range(w):
                if px[x, y] == 0:
                    continue
                n = 0
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    nx, ny = x + dx, y + dy
                    if 0 <= nx < w and 0 <= ny < h and px[nx, ny] > 0:
                        n += 1
                if n < 2:
                    lone.append((x, y))
        for (x, y) in lone:
            px[x, y] = 0
        q.putalpha(a)
        out.append(q)
    return out


def main():
    frames_dir, bg_dir, box_s, scale_s, name, out_dir = sys.argv[1:7]
    box = tuple(int(v) for v in box_s.split(','))
    bg = median_background(sorted(glob.glob(os.path.join(bg_dir, '*.png'))))
    paths = sorted(glob.glob(os.path.join(frames_dir, '*.png')))
    rng = os.environ.get('VFX_RANGE', '')
    if rng:
        a, b2 = (int(v) for v in rng.split(','))
        paths = paths[a:b2]
    frames = [Image.open(p).convert('RGB') for p in paths]
    # Hộp dạng x0,y0,x1,y1 cố định; nếu có tham số thứ 7 "track:W,H" thì bám tâm vùng khác nền mạnh nhất trong hộp, cắt khung W x H quanh tâm đó.
    track = sys.argv[7] if len(sys.argv) > 7 else ''
    cut_frames = []
    for f in frames:
        if track.startswith('track:'):
            tw, th = (int(v) for v in track[6:].split(','))
            d = ImageChops.difference(f.crop(box), bg.crop(box)).convert('L').point(lambda v: 255 if v > 45 else 0)
            bb = d.getbbox()
            if bb is None:
                continue
            xs = ys = n = 0
            px = d.load()
            for y in range(bb[1], bb[3], 3):
                for x in range(bb[0], bb[2], 3):
                    if px[x, y]:
                        xs += x
                        ys += y
                        n += 1
            if n < 40:
                continue
            cx, cy = box[0] + xs // n, box[1] + ys // n
            cut_frames.append(cut(f, bg, (cx - tw // 2, cy - th // 2, cx + tw // 2, cy + th // 2)))
        else:
            cut_frames.append(cut(f, bg, box))
    px = pixelize(cut_frames, float(scale_s))
    os.makedirs(out_dir, exist_ok=True)
    w, h = px[0].size
    sheet = Image.new('RGBA', (w * len(px), h), (0, 0, 0, 0))
    for i, im in enumerate(px):
        sheet.paste(im, (i * w, 0))
    sheet.save(os.path.join(out_dir, name + '_sheet.png'))
    prev = Image.new('RGBA', (w * 4 * 8, h * 4 * ((len(px) + 7) // 8)), (40, 60, 40, 255))
    for i, im in enumerate(px):
        big = im.resize((w * 4, h * 4), Image.NEAREST)
        prev.alpha_composite(big, ((i % 8) * w * 4, (i // 8) * h * 4))
    prev.save(os.path.join(out_dir, name + '_preview.png'))
    print('đã ghi', name, len(px), 'khung', w, 'x', h)


if __name__ == '__main__':
    main()
