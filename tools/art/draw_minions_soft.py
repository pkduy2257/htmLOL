# Bản thử "mềm và chi tiết hơn, cỡ 64 x 64" của lính vẽ tay (đề xuất, chưa cài vào game): cùng mô hình khối và cùng camera với draw_minions.py nhưng
#   - lớn hơn khoảng 1,35 lần (lính cận chiến cao 42 điểm ảnh, khung khoảng 64 x 64) nên mỗi chi tiết có nhiều điểm ảnh hơn;
#   - tô bóng 9 bậc (nội suy giữa 5 bậc gốc) kèm ma trận dither Bayer 4 x 4 giữa hai bậc kề nhau nên chuyển sáng tối mềm, không còn vạch cứng;
#   - viền màu: điểm ảnh viền lấy màu của chính hình khối bên cạnh đậm xuống còn 38% (không dùng đen thuần), viền trong giữa hai khối đậm 62%;
#   - điểm sáng một điểm ảnh ở mép trên trái của kim loại và hạt sáng.
# Cách chạy: python draw_minions_soft.py [--out <png>] [--kind melee]
import argparse
import math
import os
from PIL import Image

import draw_minions as dm
import draw_tower as core

HERE = os.path.dirname(os.path.abspath(__file__))
BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]
STEPS = 9


def ramp9(material, team):
    base = dm.ramp_of(material, team)
    out = []
    for i in range(STEPS):
        t = i * (len(base) - 1) / float(STEPS - 1)
        lo = int(math.floor(t))
        hi = min(len(base) - 1, lo + 1)
        f = t - lo
        out.append(tuple(int(base[lo][c] + (base[hi][c] - base[lo][c]) * f) for c in range(3)))
    return out


def finish_soft(records, width, height, team):
    ramps = {}
    color = [[None] * width for _ in range(height)]
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is None:
                continue
            material = hit.solid.material
            if material not in ramps:
                ramps[material] = ramp9(material, team)
            n = hit.normal
            i = n[0] * core.LIGHT_N[0] + n[1] * core.LIGHT_N[1] + n[2] * core.LIGHT_N[2] + dm.BOOST.get(material, 0.0)
            p = max(0.0, min(1.0, (i + 0.3) / 1.15)) * (STEPS - 1)
            lo = int(math.floor(p))
            frac = p - lo
            threshold = (BAYER[row % 4][col % 4] + 0.5) / 16.0
            idx = lo + (1 if frac > threshold else 0)
            limit = dm.MAX_TONE[material] * 2
            idx = max(0, min(min(STEPS - 1, limit), idx))
            color[row][col] = ramps[material][idx]
    out = Image.new('RGBA', (width, height), (0, 0, 0, 0))
    px = out.load()
    for row in range(height):
        for col in range(width):
            c = color[row][col]
            if c is not None:
                px[col, row] = (c[0], c[1], c[2], 255)
    # viền trong giữa hai khối ở xa nhau
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is None:
                continue
            for dx, dy in ((1, 0), (0, 1), (-1, 0), (0, -1)):
                nx = col + dx
                ny = row + dy
                if nx < 0 or ny < 0 or nx >= width or ny >= height:
                    continue
                other = records[ny][nx]
                if other is None or other.solid is hit.solid:
                    continue
                if other.t - hit.t > 0.22:
                    c = color[ny][nx]
                    px[nx, ny] = (int(c[0] * 0.62), int(c[1] * 0.62), int(c[2] * 0.66), 255)
    # điểm sáng mép trên trái của kim loại và hạt sáng
    for row in range(1, height):
        for col in range(1, width):
            hit = records[row][col]
            if hit is None or hit.solid.material not in ('steel', 'orb', 'iron'):
                continue
            if records[row - 1][col] is None or records[row][col - 1] is None:
                r = ramps[hit.solid.material][STEPS - 1]
                px[col, row] = (r[0], r[1], r[2], 255)
    # viền màu quanh hình
    shell = out.copy()
    spx = shell.load()
    for row in range(height):
        for col in range(width):
            if px[col, row][3] != 0:
                continue
            best = None
            for dx, dy in ((1, 0), (0, 1), (-1, 0), (0, -1)):
                nx = col + dx
                ny = row + dy
                if 0 <= nx < width and 0 <= ny < height and px[nx, ny][3] != 0:
                    c = px[nx, ny]
                    if best is None or c[0] + c[1] + c[2] < best[0] + best[1] + best[2]:
                        best = c
            if best is not None:
                spx[col, row] = (int(best[0] * 0.38), int(best[1] * 0.38), int(best[2] * 0.42), 255)
    return shell


def render(kind, team, state, phase, direction, scale_target):
    saved = dm.TARGET_HEIGHT[kind]
    dm.TARGET_HEIGHT[kind] = scale_target
    dm.SCALE.pop(kind, None)
    dm.fit_scale(kind)
    original = dm.finish
    dm.finish = finish_soft
    try:
        image, origin = dm.render_frame(kind, team, state, phase, direction)
    finally:
        dm.finish = original
        dm.TARGET_HEIGHT[kind] = saved
    return image, origin


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--out', default=os.path.join(HERE, 'out', 'proposal', 'minion_soft64.png'))
    args = parser.parse_args()
    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    zoom = 4
    rows = []
    for kind, soft_h, old_h in (('melee', 42, 31), ('caster', 35, 26), ('cannon', 51, 38)):
        cells = []
        for d in (0, 1, 2, 4):
            cells.append(render(kind, 'blue', 'idle', 0.0, d, soft_h)[0])
        cells.append(render(kind, 'blue', 'attack', 0.4, 2, soft_h)[0])
        old = []
        saved = dm.TARGET_HEIGHT[kind]
        dm.TARGET_HEIGHT[kind] = old_h
        dm.SCALE.pop(kind, None)
        dm.fit_scale(kind)
        for d in (0, 2):
            old.append(dm.render_frame(kind, 'blue', 'idle', 0.0, d)[0])
        dm.TARGET_HEIGHT[kind] = saved
        rows.append((kind, old, cells))
    cell = 112
    sheet = Image.new('RGB', (cell * zoom // 2 * 7 + 40, (cell * zoom // 2) * 3 + 40), (86, 112, 82))
    y = 10
    for kind, old, cells in rows:
        x = 10
        for im in old + cells:
            box = im.getbbox()
            crop = im.crop((box[0] - 1, box[1] - 1, box[2] + 1, box[3] + 1))
            big = crop.resize((crop.width * zoom, crop.height * zoom), Image.NEAREST)
            sheet.paste(big, (x, y + (cell * zoom // 2) - big.height - 6), big)
            x += big.width + 14
        y += cell * zoom // 2
    sheet.save(args.out)
    print('đã ghi', args.out, sheet.size)


if __name__ == '__main__':
    main()
