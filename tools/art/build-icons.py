# Dựng biểu tượng pixel cho chiêu thức, phép bổ trợ, đồ và ngọc từ ảnh biểu tượng công khai của Riot (Data Dragon 16.22.1).
# Cách làm giống mẫu pixel người dùng gửi (ảnh 35): thu thật nhỏ bằng trung bình diện tích, giảm còn vài màu, viền đen 1 điểm ảnh,
# bốn góc viền bị khuyết một điểm. Biểu tượng chiêu và đồ là hình vuông; ngọc, hệ ngọc và mảnh ngọc giữ hình tròn của ảnh gốc.
#   python -I tools/art/build-icons.py <thư mục xuất> <thư mục nguồn 1> [<thư mục nguồn 2> ...]
# Tệp nguồn: item_3071.png, spell_LeeSinQOne.png, passive_LeeSin.png, rune_8005.png, tree_8000.png, shard_StatModsAdaptiveForceIcon.png.
# Đầu ra icon_<tên>.png (16 x 16); sau đó chép từng tệp sang client/MobaClient/Assets/Resources/PixelArt/ và đổi đuôi thành .bytes.
# Riêng Tốc Biến (spell_SummonerFlash) và Thiêu Đốt (spell_SummonerDot) dùng nguyên hai biểu tượng pixel người dùng gửi, không dựng từ Riot.
import os
import sys

from PIL import Image, ImageEnhance, ImageOps

ART = 14          # cạnh phần tranh, chưa tính viền
CROP = 3          # cắt bỏ khung mảnh quanh mép ảnh nguồn (biểu tượng vuông)
COLORS = 9        # số màu tối đa mỗi biểu tượng
OUTLINE = (6, 6, 8, 255)

# Mã mảnh ngọc trong mô phỏng (RuneShards) ứng với tên ảnh của Riot.
SHARD_IDS = {
    'StatModsAdaptiveForceIcon': 5008,
    'StatModsAttackSpeedIcon': 5005,
    'StatModsCDRScalingIcon': 5007,
    'StatModsMovementSpeedIcon': 5010,
    'StatModsHealthScalingIcon': 5001,
    'StatModsHealthPlusIcon': 5011,
    'StatModsTenacityIcon': 5013,
}


def tune(rgb):
    # Kéo giãn độ sáng để biểu tượng tối không chìm vào viền đen, rồi tăng bão hòa như mẫu pixel.
    rgb = ImageOps.autocontrast(rgb, cutoff=2)
    rgb = ImageEnhance.Color(rgb).enhance(1.35)
    return ImageEnhance.Contrast(rgb).enhance(1.12)


def quantize(rgb):
    return rgb.quantize(colors=COLORS, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE).convert('RGB')


def pixelate_square(path):
    source = Image.open(path).convert('RGBA')
    background = Image.new('RGBA', source.size, (0, 0, 0, 255))
    background.alpha_composite(source)
    rgb = background.convert('RGB')
    rgb = rgb.crop((CROP, CROP, rgb.width - CROP, rgb.height - CROP))
    small = quantize(tune(rgb.resize((ART, ART), Image.BOX)))

    size = ART + 2
    canvas = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    for y in range(size):
        for x in range(size):
            corner = (x in (0, size - 1)) and (y in (0, size - 1))
            if not corner:
                canvas.putpixel((x, y), OUTLINE)
    canvas.paste(small.convert('RGBA'), (1, 1))
    return canvas


def pixelate_round(path):
    source = Image.open(path).convert('RGBA')
    box = source.getchannel('A').point(lambda v: 255 if v > 24 else 0).getbbox()
    if box is not None:
        source = source.crop(box)
    side = max(source.width, source.height)
    square = Image.new('RGBA', (side, side), (0, 0, 0, 0))
    square.alpha_composite(source, ((side - source.width) // 2, (side - source.height) // 2))

    premultiplied = square.convert('RGBa').resize((ART, ART), Image.BOX).convert('RGBA')
    mask = premultiplied.getchannel('A').point(lambda v: 255 if v >= 110 else 0)
    background = Image.new('RGBA', premultiplied.size, (0, 0, 0, 255))
    background.alpha_composite(premultiplied)
    colors = quantize(tune(background.convert('RGB')))

    size = ART + 2
    canvas = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    mask_pixels = mask.load()
    for y in range(ART):
        for x in range(ART):
            if mask_pixels[x, y] == 0:
                continue
            canvas.putpixel((x + 1, y + 1), colors.getpixel((x, y)) + (255,))
    # Viền đen quanh phần có hình: điểm trong suốt có hàng xóm bốn hướng là điểm có hình.
    ring = []
    for y in range(size):
        for x in range(size):
            if canvas.getpixel((x, y))[3] != 0:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if 0 <= nx < size and 0 <= ny < size and canvas.getpixel((nx, ny))[3] == 255 and (nx, ny) not in ring:
                    ring.append((x, y))
                    break
    for point in ring:
        canvas.putpixel(point, OUTLINE)
    return canvas


def main():
    output_dir = sys.argv[1]
    os.makedirs(output_dir, exist_ok=True)
    count = 0
    for source_dir in sys.argv[2:]:
        for name in sorted(os.listdir(source_dir)):
            if not name.endswith('.png'):
                continue
            key = name[:-4]
            path = os.path.join(source_dir, name)
            if key.startswith('shard_'):
                shard = key[len('shard_'):]
                if shard not in SHARD_IDS:
                    continue
                key = 'shard_' + str(SHARD_IDS[shard])
                icon = pixelate_round(path)
            elif key.startswith('rune_') or key.startswith('tree_'):
                icon = pixelate_round(path)
            else:
                icon = pixelate_square(path)
            icon.save(os.path.join(output_dir, 'icon_' + key + '.png'))
            count += 1
    print('da dung', count, 'bieu tuong ->', output_dir)


main()
