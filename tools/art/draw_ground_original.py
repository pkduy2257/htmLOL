# Vẽ lại mặt đất từ bản đồ gốc theo phong cách pixel art vẽ tay của trụ và lính (bản "theo map gốc", thay cho bản dựng hình học draw_ground.py).
# Nguồn: nền mượt trước khi pixel hóa của bake-midlane.py (squashed.png, ảnh render đoạn giữa Summoner's Rift thật đã xoay chéo 45 độ, ép theo camera 56 độ,
# xóa trụ, thêm hai bệ hồi máu), nên giữ nguyên bố cục thật: đường đất, đá phiến, vách đá, bụi, trại rừng.
# Các bước: lọc trung vị lớn xóa hạt (giữ cạnh), gom về bảng màu thích nghi ít màu không dither, lọc đa số cho mảng màu liền khối, viền tối mảnh ở cạnh có
# chênh sáng mạnh (bên tối đậm xuống), điểm sáng một điểm ảnh ở bên sáng của cạnh (mép trên trái), dither Bayer rất nhẹ ở ranh giới hai màu cùng họ cho mềm.
#
# Chuẩn bị nguồn: python bake-midlane.py <ảnh 44 dạng PNG> <thư mục xuất> <thư mục xem trước>  rồi chép <thư mục xem trước>/squashed.png vào src/ground/ground_smooth.png.
# Cách chạy: python draw_ground_original.py [--crop x0,y0,x1,y1] [--colors 36] [--out <png>] [--install]
import argparse
import os
import shutil
from PIL import Image, ImageChops, ImageEnhance, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
SOURCE = os.path.join(HERE, 'src', 'ground', 'ground_smooth.png')
RESOURCES = os.path.normpath(os.path.join(HERE, '..', '..', 'client', 'MobaClient', 'Assets', 'Resources', 'PixelArt'))


def edge_layers(lum, threshold):
    """Hai mặt nạ: điểm ảnh tối hơn láng giềng phải hoặc dưới quá ngưỡng (bên tối của cạnh), và điểm ảnh sáng hơn láng giềng trái hoặc trên (mép sáng)."""
    dark = Image.new('L', lum.size, 0)
    light = Image.new('L', lum.size, 0)
    for dx, dy in ((1, 0), (0, 1)):
        right = ImageChops.offset(lum, -dx, -dy)
        left = ImageChops.offset(lum, dx, dy)
        dark = ImageChops.lighter(dark, ImageChops.subtract(right, lum).point(lambda v: 255 if v > threshold else 0))
        light = ImageChops.lighter(light, ImageChops.subtract(lum, left).point(lambda v: 255 if v > threshold else 0))
    return dark, light


def stylize(rgb, colors=36, threshold=26, median=5, color=1.12, contrast=1.08, bright=1.06):
    smooth = rgb.filter(ImageFilter.MedianFilter(median))
    smooth = ImageEnhance.Color(smooth).enhance(color)
    smooth = ImageEnhance.Contrast(smooth).enhance(contrast)
    smooth = ImageEnhance.Brightness(smooth).enhance(bright)
    q = smooth.quantize(colors=colors, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    q = q.filter(ImageFilter.ModeFilter(3))
    flat = q.convert('RGB')
    lum = flat.convert('L')
    dark, light = edge_layers(lum, threshold)
    out = flat.copy()
    out.paste(ImageEnhance.Brightness(flat).enhance(0.55), mask=dark)
    out.paste(ImageEnhance.Brightness(flat).enhance(1.22), mask=ImageChops.multiply(light, ImageChops.invert(dark)))
    return out


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--crop', default='')
    parser.add_argument('--colors', type=int, default=36)
    parser.add_argument('--threshold', type=int, default=26)
    parser.add_argument('--median', type=int, default=5)
    parser.add_argument('--out', default=os.path.join(HERE, 'out', 'handdrawn', 'ground_mid_original.png'))
    parser.add_argument('--install', action='store_true')
    args = parser.parse_args()
    source = Image.open(SOURCE).convert('RGB')
    if args.crop:
        x0, y0, x1, y1 = [int(v) for v in args.crop.split(',')]
        source = source.crop((x0, y0, x1, y1))
    result = stylize(source, args.colors, args.threshold, args.median)
    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    result.save(args.out)
    print('đã ghi', args.out, result.size)
    if args.install and not args.crop:
        shutil.copyfile(args.out, os.path.join(RESOURCES, 'ground_mid.bytes'))
        print('đã chép vào Resources/PixelArt/ground_mid.bytes')


if __name__ == '__main__':
    main()
