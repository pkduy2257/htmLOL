# Cắt lính gốc ra khỏi bản đồ pixel Summoner's Rift do người dùng gửi (19.webp, 1200 x 600): lính cận chiến, pháp sư và lính pháo của hai phe.
#   python -I tools/art/extract-minions.py <ảnh 19 đã đổi sang PNG> <thư mục xuất> [<thư mục xem trước>]
# Mỗi lính lấy một thể hiện rõ nhất trong tranh theo khung chọn tay (SPECS), xóa nền gạch bạc hà bằng loang từ mép khung (dừng ở viền đen của sprite),
# cắt sát, rồi dựng bốn khung cho game: 0 đứng, 1 và 2 đi (nhún lên một điểm ảnh, lật gương xen kẽ), 3 đánh (nhảy lên hai điểm ảnh).
# Đầu ra: minion_<phe>_<loại>_0.png đến _3.png; tất cả các khung của một lính cùng cỡ, chân ở hàng đáy.
import os
import sys
from collections import deque

from PIL import Image

# (tên, khung chọn: trái, trên, phải, dưới) trong ảnh 19.
SPECS = [
    ('blue_melee', (124, 196, 150, 225)),
    ('blue_caster', (343, 400, 371, 421)),
    ('blue_cannon', (99, 264, 142, 316)),
    ('red_melee', (1041, 352, 1070, 392)),
    ('red_caster', (819, 179, 837, 197)),
    ('red_cannon', (1051, 294, 1092, 338)),
]


def border_palette(box_image):
    """Các màu nền của khung: màu xuất hiện từ hai lần trở lên ở vành ngoài rộng hai điểm ảnh (gạch bạc hà, đường kẻ, điểm sáng của gạch)."""
    width, height = box_image.size
    counts = {}
    for x in range(width):
        for y in (0, 1, height - 2, height - 1):
            color = box_image.getpixel((x, y))
            counts[color] = counts.get(color, 0) + 1
    for y in range(height):
        for x in (0, 1, width - 2, width - 1):
            color = box_image.getpixel((x, y))
            counts[color] = counts.get(color, 0) + 1
    palette = []
    for color, count in sorted(counts.items(), key=lambda item: -item[1]):
        if count < 2:
            continue
        # chỉ nhận màu sáng kiểu nền bạc hà; màu đậm ở vành là một phần của sprite bị khung cắt ngang
        if color[1] > 190 and color[1] >= color[0] and color[1] >= color[2] - 12:
            palette.append(color)
    return palette


def make_background_test(palette):
    def is_background(pixel):
        for color in palette:
            dr = pixel[0] - color[0]
            dg = pixel[1] - color[1]
            db = pixel[2] - color[2]
            if dr * dr + dg * dg + db * db <= 16 * 16:
                return True
        return False
    return is_background


def key_out(box_image):
    """Loang nền từ mép khung: điểm nền chạm mép (qua điểm nền khác) thành trong suốt; còn lại giữ nguyên."""
    width, height = box_image.size
    pixels = box_image.load()
    is_background = make_background_test(border_palette(box_image))
    outside = [[False] * width for _ in range(height)]
    queue = deque()
    for x in range(width):
        for y in (0, height - 1):
            if is_background(pixels[x, y]) and not outside[y][x]:
                outside[y][x] = True
                queue.append((x, y))
    for y in range(height):
        for x in (0, width - 1):
            if is_background(pixels[x, y]) and not outside[y][x]:
                outside[y][x] = True
                queue.append((x, y))
    while queue:
        x, y = queue.popleft()
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if 0 <= nx < width and 0 <= ny < height and not outside[ny][nx] and is_background(pixels[nx, ny]):
                outside[ny][nx] = True
                queue.append((nx, ny))
    result = Image.new('RGBA', (width, height), (0, 0, 0, 0))
    out = result.load()
    for y in range(height):
        for x in range(width):
            if not outside[y][x]:
                r, g, b = pixels[x, y]
                out[x, y] = (r, g, b, 255)
    return result


def shadow_cleanup(image):
    """Bỏ bóng đổ nền tranh: điểm bạc hà tối hơn nền sát viền (không phải màu của lính) chuyển thành trong suốt."""
    pixels = image.load()
    for y in range(image.height):
        for x in range(image.width):
            r, g, b, a = pixels[x, y]
            if a == 0:
                continue
            if 140 <= g <= 200 and g - r > 18 and g - b > 4 and r > 110:
                pixels[x, y] = (0, 0, 0, 0)
    return image


def keep_main_parts(image):
    """Chỉ giữ thành phần liên thông lớn nhất của sprite và những mảng từ 20 phần trăm cỡ của nó (đồ cầm, khiên rời); bỏ điểm lạc của lính bên cạnh."""
    width, height = image.size
    pixels = image.load()
    seen = [[False] * width for _ in range(height)]
    components = []
    for y in range(height):
        for x in range(width):
            if pixels[x, y][3] == 0 or seen[y][x]:
                continue
            seen[y][x] = True
            stack = [(x, y)]
            points = []
            while stack:
                cx, cy = stack.pop()
                points.append((cx, cy))
                for dx in (-1, 0, 1):
                    for dy in (-1, 0, 1):
                        nx, ny = cx + dx, cy + dy
                        if 0 <= nx < width and 0 <= ny < height and not seen[ny][nx] and pixels[nx, ny][3] != 0:
                            seen[ny][nx] = True
                            stack.append((nx, ny))
            components.append(points)
    if not components:
        return image
    largest = max(len(points) for points in components)
    for points in components:
        if len(points) < largest * 0.2:
            for px, py in points:
                pixels[px, py] = (0, 0, 0, 0)
    return image


def trim(image):
    box = image.getchannel('A').point(lambda v: 255 if v > 0 else 0).getbbox()
    if box is None:
        return image
    return image.crop(box)


def build_frames(base):
    """Bốn khung cùng cỡ từ một tư thế: 0 đứng, 1 nhún lên, 2 lật gương, 3 nhảy lên."""
    width, height = base.size
    canvas_size = (width + 2, height + 3)
    frames = []

    def place(sprite, lift):
        frame = Image.new('RGBA', canvas_size, (0, 0, 0, 0))
        frame.alpha_composite(sprite, (1, canvas_size[1] - height - lift))
        return frame

    frames.append(place(base, 0))
    frames.append(place(base, 1))
    frames.append(place(base.transpose(Image.FLIP_LEFT_RIGHT), 0))
    frames.append(place(base, 2))
    return frames


def main():
    source = Image.open(sys.argv[1]).convert('RGB')
    out_dir = sys.argv[2]
    preview_dir = sys.argv[3] if len(sys.argv) > 3 else out_dir
    os.makedirs(out_dir, exist_ok=True)
    os.makedirs(preview_dir, exist_ok=True)
    sheet = Image.new('RGBA', (1500, 380), (200, 236, 200, 255))
    x = 8
    for name, box in SPECS:
        cropped = source.crop(box)
        keyed = keep_main_parts(shadow_cleanup(key_out(cropped)))
        base = trim(keyed)
        frames = build_frames(base)
        for index, frame in enumerate(frames):
            frame.save(os.path.join(out_dir, 'minion_' + name + '_' + str(index) + '.png'))
        print(name, base.size)
        zoom = 6
        preview = frames[0].resize((frames[0].width * zoom, frames[0].height * zoom), Image.NEAREST)
        sheet.alpha_composite(preview, (x, 8))
        x += preview.width + 12
    sheet.save(os.path.join(preview_dir, 'minions-sheet.png'))


main()
