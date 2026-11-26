# Biến các khung kết xuất của Blender (gấp SCALE lần, nền trong suốt) thành khung pixel art sắc nét bằng Pillow:
#   1. thu về đúng cỡ: mỗi khối SCALE x SCALE lấy màu xuất hiện nhiều nhất (không trộn màu nên không nhoè, không bể nét);
#   2. độ trong suốt nhị phân (khối có từ nửa số điểm ảnh đặc trở lên là đặc);
#   3. giới hạn bảng màu chung cho cả bộ khung (các khung của một mô hình dùng cùng bảng màu nên không nhấp nháy màu giữa các khung);
#   4. viền tối một điểm ảnh quanh hình (ngoài mép), màu viền là màu của điểm ảnh sát mép hạ sáng.
# Cách dùng (trong code khác): from pixelize import ...; hoặc chạy trực tiếp để thử một ảnh:
#   python pixelize.py <ảnh kết xuất> <ảnh ra> [--scale 4] [--colors 32]
import argparse
import os
import sys
from collections import Counter

from PIL import Image

OUTLINE_FACTOR = 0.42


def block_mode_downscale(im, scale):
    """Thu ảnh RGBA gấp scale lần về cỡ gốc: màu phổ biến nhất của khối, độ đặc theo đa số."""
    w = im.width // scale
    h = im.height // scale
    out = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    src = im.load()
    dst = out.load()
    half = (scale * scale) // 2
    for by in range(h):
        for bx in range(w):
            counts = Counter()
            solid = 0
            for dy in range(scale):
                for dx in range(scale):
                    r, g, b, a = src[bx * scale + dx, by * scale + dy]
                    if a >= 128:
                        solid += 1
                        counts[(r, g, b)] += 1
            if solid > half and counts:
                color = counts.most_common(1)[0][0]
                dst[bx, by] = (color[0], color[1], color[2], 255)
    return out


def quantize_set(frames, colors):
    """Bảng màu chung cho cả bộ khung: ghép mọi điểm ảnh đặc vào một ảnh, lượng tử hóa, rồi ánh xạ từng khung theo bảng đó."""
    total = 0
    for im in frames:
        px = im.load()
        for y in range(im.height):
            for x in range(im.width):
                if px[x, y][3] > 0:
                    total += 1
    side = max(8, int(total ** 0.5) + 2)
    strip = Image.new('RGB', (side, side), (0, 0, 0))
    sp = strip.load()
    index = 0
    for im in frames:
        px = im.load()
        for y in range(im.height):
            for x in range(im.width):
                if px[x, y][3] > 0:
                    sp[index % side, index // side] = px[x, y][:3]
                    index += 1
    palette_image = strip.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    palette = palette_image.getpalette()[:colors * 3]
    entries = []
    for i in range(len(palette) // 3):
        entries.append((palette[i * 3], palette[i * 3 + 1], palette[i * 3 + 2]))
    cache = {}

    def nearest(c):
        if c in cache:
            return cache[c]
        best = None
        best_d = None
        for e in entries:
            d = (e[0] - c[0]) ** 2 + (e[1] - c[1]) ** 2 + (e[2] - c[2]) ** 2
            if best_d is None or d < best_d:
                best = e
                best_d = d
        cache[c] = best
        return best

    result = []
    for im in frames:
        out = im.copy()
        px = out.load()
        for y in range(out.height):
            for x in range(out.width):
                r, g, b, a = px[x, y]
                if a > 0:
                    n = nearest((r, g, b))
                    px[x, y] = (n[0], n[1], n[2], 255)
        result.append(out)
    return result


def add_outline(im, factor=OUTLINE_FACTOR):
    """Viền một điểm ảnh ngoài mép hình, màu = màu điểm ảnh sát mép hạ sáng; ảnh được nới thêm 1 điểm ảnh mỗi cạnh nên đã chừa lề sẵn."""
    w, h = im.size
    out = im.copy()
    src = im.load()
    dst = out.load()
    for y in range(h):
        for x in range(w):
            if src[x, y][3] > 0:
                continue
            best = None
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < w and 0 <= ny < h and src[nx, ny][3] > 0:
                    c = src[nx, ny]
                    if best is None or (c[0] + c[1] + c[2]) < (best[0] + best[1] + best[2]):
                        best = c
            if best is not None:
                dst[x, y] = (int(best[0] * factor), int(best[1] * factor), int(best[2] * factor), 255)
    return out


def pixelize_set(frames, scale=4, colors=32, outline=True):
    small = [block_mode_downscale(im, scale) for im in frames]
    small = quantize_set(small, colors)
    if outline:
        small = [add_outline(im) for im in small]
    return small


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('input')
    parser.add_argument('output')
    parser.add_argument('--scale', type=int, default=4)
    parser.add_argument('--colors', type=int, default=32)
    args = parser.parse_args()
    im = Image.open(args.input).convert('RGBA')
    result = pixelize_set([im], args.scale, args.colors)[0]
    result.save(args.output)
    sys.stdout.write('%dx%d -> %dx%d\n' % (im.width, im.height, result.width, result.height))


if __name__ == '__main__':
    main()
