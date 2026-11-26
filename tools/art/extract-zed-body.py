# Tách thân Zed (không có phần bóng) ra khỏi video hoạt ảnh zed_ani.mp4 của người dùng.
#
# Video dài 0,6 giây, 448 x 448, là tranh pixel 112 x 112 phóng bốn lần, sáu khung khác nhau ở các thời điểm 0; 0,12; 0,2; 0,32; 0,4; 0,52 giây.
# Thân Zed là một tấm cứng chỉ nghiêng ngang: phần thân trên lệch 0, 2, 4, 4, 2, 0 điểm ảnh, hông và đùi lệch ít dần, cổ chân và bàn chân đứng yên;
# còn các bóng tím (phân thân) thì trôi theo quy luật khác và nằm phía sau. Vì vậy điểm ảnh nào giữ nguyên màu qua cả sáu khung (sau khi bù độ lệch
# từng hàng) là thân thật, điểm ảnh nào đổi là bóng. Kết quả là một ảnh 112 x 112 trong suốt (hệ toạ độ của khung đầu) cùng bảng độ lệch từng khung.
#
# Chuẩn bị khung (Chrome không giao diện, xem tools/vfx-reference/video-frames.mjs):
#   node tools/vfx-reference/video-frames.mjs tools/art/src/champions/zed_ani.mp4 <thư mục khung> --times 0,0.12,0.2,0.32,0.4,0.52 --prefix f
# Cách chạy: python extract-zed-body.py <thư mục khung> [--out src/champions/zed_body_native.png] [--preview <png>]
import argparse
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_OUT = os.path.join(HERE, 'src', 'champions', 'zed_body_native.png')

# Độ nghiêng của phần thân trên theo từng khung (điểm ảnh gốc), cùng thứ tự các thời điểm trong video.
SWAY = [0, 2, 4, 4, 2, 0]
BLOCK = 4
SIZE = 112
TOLERANCE = 16


def row_shift(sway, y):
    """Độ lệch ngang của hàng y khi thân trên lệch sway: thân và hông lệch hết, đùi lệch ba phần tư rồi một phần tư, bàn chân đứng yên."""
    if sway == 0:
        return 0
    if sway >= 4:
        if y <= 76:
            return sway
        if y <= 80:
            return sway - 1
        if y <= 86:
            return 1
        return 0
    if y <= 76:
        return sway
    if y <= 80:
        return 1
    return 0


def to_native(im):
    """Lấy lại lưới 112 x 112 từ khung phóng bốn lần: trung bình hai giá trị giữa của bốn điểm ở tâm khối, để bỏ nhiễu nén của video."""
    px = im.load()
    out = Image.new('RGB', (SIZE, SIZE), (255, 255, 255))
    dst = out.load()
    for by in range(SIZE):
        for bx in range(SIZE):
            vals = []
            for dy in (1, 2):
                for dx in (1, 2):
                    vals.append(px[bx * BLOCK + dx, by * BLOCK + dy])
            vals.sort(key=lambda v: v[0] + v[1] + v[2])
            a = vals[1]
            b = vals[2]
            dst[bx, by] = ((a[0] + b[0]) // 2, (a[1] + b[1]) // 2, (a[2] + b[2]) // 2)
    return out


def close(a, b):
    return abs(a[0] - b[0]) <= TOLERANCE and abs(a[1] - b[1]) <= TOLERANCE and abs(a[2] - b[2]) <= TOLERANCE


def is_white(c):
    return c[0] > 240 and c[1] > 240 and c[2] > 240


def consensus(natives):
    pxs = [n.load() for n in natives]
    body = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0))
    dst = body.load()
    for y in range(SIZE):
        for x in range(SIZE):
            cols = []
            for k in range(len(natives)):
                x2 = x + row_shift(SWAY[k], y)
                if 0 <= x2 < SIZE:
                    cols.append(pxs[k][x2, y])
            if len(cols) < 5:
                continue
            best_n = 0
            best_c = None
            for c in cols:
                n = 0
                for d in cols:
                    if close(c, d):
                        n += 1
                if n > best_n:
                    best_n = n
                    best_c = c
            if best_n >= 5 and not is_white(best_c):
                group = []
                for d in cols:
                    if close(best_c, d):
                        group.append(d)
                r = sum(d[0] for d in group) // len(group)
                g = sum(d[1] for d in group) // len(group)
                b = sum(d[2] for d in group) // len(group)
                dst[x, y] = (r, g, b, 255)
    return body


def components(mask_points):
    """Các thành phần liên thông (8 hướng) của tập điểm, sắp theo kích thước giảm dần."""
    remaining = set(mask_points)
    result = []
    while remaining:
        start = remaining.pop()
        stack = [start]
        comp = [start]
        while stack:
            cx, cy = stack.pop()
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    p = (cx + dx, cy + dy)
                    if p in remaining:
                        remaining.remove(p)
                        stack.append(p)
                        comp.append(p)
        result.append(comp)
    result.sort(key=len, reverse=True)
    return result


def is_shadow_color(c):
    """Màu của bóng: xanh than (30, 29, 55) và tím (62, 39, 77); thân Zed dùng đen (8, 9, 19), xám xanh, đỏ thẫm, vàng, bạc."""
    if abs(c[0] - 30) <= 12 and abs(c[1] - 29) <= 12 and abs(c[2] - 55) <= 14:
        return True
    if abs(c[0] - 63) <= 14 and abs(c[1] - 39) <= 12 and abs(c[2] - 79) <= 16:
        return True
    return False


def peel_shadow(body):
    """
    Gọt điểm màu bóng nằm ở mép hình (kể cả các đốm rời): lặp lại việc xóa điểm màu bóng có láng giềng trong suốt cho tới khi hết; điểm màu bóng nằm lọt
    giữa thân (khe áo giáp) thì đổi thành đen của thân để không thủng lỗ.
    """
    px = body.load()
    changed = True
    while changed:
        changed = False
        for y in range(SIZE):
            for x in range(SIZE):
                c = px[x, y]
                if c[3] == 0 or not is_shadow_color(c):
                    continue
                exposed = False
                for dx in (-1, 0, 1):
                    for dy in (-1, 0, 1):
                        nx = x + dx
                        ny = y + dy
                        if nx < 0 or ny < 0 or nx >= SIZE or ny >= SIZE or px[nx, ny][3] == 0:
                            exposed = True
                if exposed:
                    px[x, y] = (0, 0, 0, 0)
                    changed = True
    for y in range(SIZE):
        for x in range(SIZE):
            c = px[x, y]
            if c[3] > 0 and is_shadow_color(c):
                px[x, y] = (8, 9, 19, 255)
    points = []
    for y in range(SIZE):
        for x in range(SIZE):
            if px[x, y][3] > 0:
                points.append((x, y))
    for comp in components(points):
        if len(comp) < 6:
            for (x, y) in comp:
                px[x, y] = (0, 0, 0, 0)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('frames')
    parser.add_argument('--out', default=DEFAULT_OUT)
    parser.add_argument('--preview', default='')
    args = parser.parse_args()
    names = sorted(f for f in os.listdir(args.frames) if f.endswith('.png'))
    if len(names) != len(SWAY):
        raise SystemExit('cần đúng %d khung .png trong thư mục, thấy %d' % (len(SWAY), len(names)))
    natives = []
    for name in names:
        natives.append(to_native(Image.open(os.path.join(args.frames, name)).convert('RGB')))
    body = consensus(natives)
    # Bỏ các điểm lẻ do bóng trùng màu ngẫu nhiên: giữ thành phần lớn nhất cùng các mảnh nằm trong tầm 2 điểm ảnh quanh nó.
    px = body.load()
    points = []
    for y in range(SIZE):
        for x in range(SIZE):
            if px[x, y][3] > 0:
                points.append((x, y))
    comps = components(points)
    main_set = set(comps[0])
    near = set()
    for (x, y) in main_set:
        for dx in range(-2, 3):
            for dy in range(-2, 3):
                near.add((x + dx, y + dy))
    keep = set(main_set)
    for comp in comps[1:]:
        if len(comp) >= 3:
            inside = 0
            for p in comp:
                if p in near:
                    inside += 1
            if inside * 2 >= len(comp):
                for p in comp:
                    keep.add(p)
    for (x, y) in points:
        if (x, y) not in keep:
            px[x, y] = (0, 0, 0, 0)
    peel_shadow(body)
    body.save(args.out)
    print('đã ghi', args.out, 'hộp bao', body.getchannel('A').getbbox(), 'số điểm', len(keep), 'trên', len(points))
    if args.preview:
        view = Image.new('RGBA', (SIZE, SIZE), (200, 220, 200, 255))
        view.alpha_composite(body)
        view.resize((SIZE * 6, SIZE * 6), Image.NEAREST).save(args.preview)


if __name__ == '__main__':
    main()
