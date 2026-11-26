# Tự dựng mô hình 3D của Yasuo, Zed, Lee Sin bằng khối lồi rồi vẽ thành pixel art mềm cỡ 64, cùng bộ bắn tia và cùng phong cách với trụ và lính
# (draw_tower.py, draw_minions.py): mỗi điểm ảnh lấy một màu tại tâm, tô bóng vài bậc có dither ở ranh giới, viền màu. Hình dáng dựng theo mô hình
# gốc trên modelviewer.lol (Yasuo 157000, Zed 238000, Lee Sin 64000): chỉ nhìn làm mẫu, không tải tệp mô hình.
#
# Mỗi tướng một tờ khung tám hướng: đứng 4, đi 8, đánh 5, dùng chiêu 4 (đúng định dạng PixelSheets của Unity), tên <tướng>_sheet + <tướng>_sheetinfo.json.
# Hướng 0 quay mặt về camera, mỗi bậc 45 độ theo chiều kim đồng hồ trên màn hình.
#
# Cách chạy: python draw_champions3d.py [--only yasuo,zed,leesin] [--height 64] [--out <thư mục>] [--preview <png>] [--install]
import argparse
import json
import math
import os
import shutil
import sys
from PIL import Image

import draw_tower as core
import draw_minions as dm

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_OUT = os.path.join(HERE, 'out', 'handdrawn')
RESOURCES = core.RESOURCES
ANIMS = [('idle', 4), ('walk', 8), ('attack', 5), ('cast', 4)]
CANVAS = (170, 170, 85, 125)

# ----- Bảng màu: 5 bậc từ tối tới sáng -----
RAMPS = {
    'skin': [(88, 52, 40), (140, 90, 66), (190, 132, 98), (226, 174, 134), (248, 214, 178)],
    'hair_brown': [(30, 18, 16), (56, 34, 30), (86, 54, 46), (118, 78, 66), (156, 110, 92)],
    'hair_black': [(12, 12, 16), (26, 26, 34), (44, 44, 56), (66, 66, 82), (98, 98, 118)],
    'blue': [(18, 40, 78), (30, 68, 124), (48, 104, 172), (84, 146, 210), (150, 196, 240)],
    'navy': [(12, 18, 36), (22, 32, 60), (36, 52, 90), (56, 78, 124), (92, 116, 160)],
    'steel': [(52, 60, 74), (92, 104, 122), (140, 154, 172), (192, 204, 218), (240, 246, 252)],
    'iron': [(22, 26, 34), (40, 46, 58), (64, 74, 90), (98, 110, 128), (148, 160, 176)],
    'leather': [(36, 24, 16), (66, 44, 26), (100, 68, 40), (138, 98, 60), (182, 138, 92)],
    'cloth_white': [(110, 106, 98), (156, 150, 138), (198, 192, 178), (228, 224, 212), (250, 248, 240)],
    'red': [(64, 10, 16), (112, 20, 28), (166, 36, 42), (212, 70, 66), (242, 140, 124)],
    'dark': [(10, 10, 14), (20, 20, 28), (34, 34, 46), (52, 54, 70), (80, 84, 104)],
    'gold': [(70, 46, 14), (122, 86, 24), (176, 132, 40), (222, 180, 70), (250, 226, 140)],
    'wood': [(40, 26, 14), (70, 46, 24), (104, 72, 38), (142, 104, 58), (184, 144, 92)],
    'black': [(8, 8, 12)] * 5,
    'glow_red': [(120, 10, 16), (190, 20, 26), (240, 50, 44), (255, 120, 100), (255, 220, 200)],
}
MAX_TONE = {'black': 0, 'dark': 4, 'leather': 4}


def box(cx, cy, cz, hx, hy, hz, material, name):
    return core.box(cx, cy, cz, hx, hy, hz, 0.0, material, name)


def prism(cx, cz, r0, r1, y0, y1, sides, material, name):
    return core.frustum(cx, cz, r0, r1, y0, y1, sides, math.pi / sides, material, name)


class Pose:
    """Tư thế khung người: các góc tính bằng radian, dương là đưa tới trước (về hướng mặt, trục -z)."""

    def __init__(self):
        self.leg_l = 0.0
        self.leg_r = 0.0
        self.arm_l = 0.0
        self.arm_r = 0.0
        self.spread_l = 0.12
        self.spread_r = 0.12
        self.lean = 0.0
        self.twist = 0.0
        self.bob = 0.0
        self.crouch = 0.0
        self.weapon = 0.0


def pose_for(state, phase, style):
    p = Pose()
    if state == 'idle':
        p.bob = 0.03 * math.sin(phase * 2.0 * math.pi)
        p.arm_l = 0.06 * math.sin(phase * 2.0 * math.pi)
        p.arm_r = -0.06 * math.sin(phase * 2.0 * math.pi)
        if style == 'zed':
            p.crouch = 0.12
            p.lean = 0.14
            p.spread_l = 0.5
            p.spread_r = 0.5
        if style == 'leesin':
            p.arm_l = 0.7
            p.arm_r = 0.9
            p.crouch = 0.06
    elif state == 'walk':
        s = math.sin(phase * 2.0 * math.pi)
        p.leg_l = s * 0.75
        p.leg_r = -s * 0.75
        p.arm_l = -s * 0.6
        p.arm_r = s * 0.6
        p.bob = abs(math.cos(phase * 2.0 * math.pi)) * 0.07
        p.lean = 0.16
    elif state == 'attack':
        # năm khung: lấy đà, vung, chém tới, theo đà, thu về
        table = [(-1.1, -0.25, -0.1), (-0.3, 0.1, 0.1), (1.5, 0.45, 0.3), (1.9, 0.3, 0.25), (0.6, 0.05, 0.05)]
        index = min(4, int(phase * 5.0))
        arm, twist, lean = table[index]
        p.arm_r = arm
        p.twist = twist
        p.lean = lean
        p.leg_l = 0.35 * lean / 0.3
        p.leg_r = -0.3 * lean / 0.3
        p.weapon = arm
        if style == 'leesin':
            # Lee Sin đá: chân phải vung lên thay cho tay
            p.arm_r = 0.5
            p.arm_l = -0.6
            p.leg_r = [0.0, -0.5, 1.5, 1.7, 0.5][index]
            p.leg_l = -0.1
            p.lean = [-0.0, 0.1, -0.25, -0.3, -0.05][index]
    elif state == 'cast':
        table = [(0.6, 0.6, 0.05), (1.8, 1.8, -0.1), (2.3, 2.3, -0.15), (1.2, 1.2, 0.0)]
        index = min(3, int(phase * 4.0))
        p.arm_l, p.arm_r, p.lean = table[index]
        p.spread_l = 0.4
        p.spread_r = 0.4
        p.crouch = 0.1
        p.weapon = table[index][1]
    return p


def humanoid(style, p):
    """Khung người chung: chân, hông, thân, đầu, hai tay; mỗi tướng thêm trang phục và vũ khí riêng. Mặt quay về -z."""
    cfg = STYLES[style]
    solids = []
    hip_y = 0.95 - p.crouch
    lift = p.bob - 0.0
    place = dm.place

    def torso_part(solid):
        s1 = place(solid, ry=p.twist, pivot=(0.0, hip_y, 0.0))
        return place(s1, rx=-p.lean, pivot=(0.0, hip_y, 0.0), trans=(0.0, lift, 0.0))

    # Chân: đùi cộng ống, bàn chân; xoay quanh hông.
    for side, sign, angle in (('l', -1.0, p.leg_l), ('r', 1.0, p.leg_r)):
        parts = [box(sign * 0.19, hip_y - 0.24, 0.0, 0.15, 0.26, 0.16, cfg['pants'], 'thigh_' + side),
                 box(sign * 0.19, hip_y - 0.68, 0.0, 0.13, 0.22, 0.14, cfg['shin'], 'shin_' + side),
                 box(sign * 0.19, 0.07 + p.crouch * 0.0, -0.06, 0.14, 0.07, 0.22, cfg['boot'], 'foot_' + side)]
        for part in parts:
            solids.append(place(part, rx=-angle, pivot=(sign * 0.19, hip_y, 0.0), trans=(0.0, lift * 0.5, 0.0)))
    # Hông và thân.
    solids.append(torso_part(box(0.0, hip_y + 0.05, 0.0, 0.34, 0.12, 0.2, cfg['belt'], 'hips')))
    solids.append(torso_part(prism(0.0, 0.0, 0.34, 0.42, hip_y + 0.15, hip_y + 0.78, 8, cfg['torso'], 'torso')))
    # Cổ và đầu.
    head_y = hip_y + 0.86
    solids.append(torso_part(prism(0.0, 0.0, 0.11, 0.11, hip_y + 0.76, head_y + 0.04, 6, cfg['neck'], 'neck')))
    solids.append(torso_part(prism(0.0, 0.0, 0.24, 0.26, head_y, head_y + 0.42, 8, cfg['head'], 'head')))
    # Tay: bắp cộng cẳng, bàn tay; xoay quanh vai.
    shoulder_y = hip_y + 0.70
    hands = {}
    for side, sign, angle, spread in (('l', -1.0, p.arm_l, p.spread_l), ('r', 1.0, p.arm_r, p.spread_r)):
        sx = sign * 0.50
        parts = [box(sx, shoulder_y - 0.20, 0.0, 0.11, 0.22, 0.12, cfg['upper_arm'], 'upper_' + side),
                 box(sx, shoulder_y - 0.56, 0.0, 0.10, 0.18, 0.11, cfg['fore_arm'], 'fore_' + side),
                 box(sx, shoulder_y - 0.80, 0.0, 0.10, 0.08, 0.10, cfg['hand'], 'hand_' + side)]
        for part in parts:
            a = place(part, rz=sign * spread, pivot=(sx, shoulder_y, 0.0))
            a = place(a, rx=-angle, pivot=(sx, shoulder_y, 0.0))
            solids.append(torso_part(a))
        hands[side] = (sx, shoulder_y, sign * spread, angle)
    for extra in cfg['extras'](p, hip_y, head_y, shoulder_y, hands, torso_part):
        solids.append(extra)
    return solids


def arm_attached(solid, hand, torso_part):
    """Gắn một khối vào cánh tay (theo cùng phép xoay vai) rồi theo thân."""
    sx, shoulder_y, spread, angle = hand
    a = dm.place(solid, rz=spread, pivot=(sx, shoulder_y, 0.0))
    a = dm.place(a, rx=-angle, pivot=(sx, shoulder_y, 0.0))
    return torso_part(a)


def yasuo_extras(p, hip_y, head_y, shoulder_y, hands, torso_part):
    out = []
    # Khăn choàng cổ xanh và ngực áo hở, giáp vai trái bằng thép.
    out.append(torso_part(prism(0.0, 0.0, 0.30, 0.22, hip_y + 0.68, hip_y + 0.92, 8, 'blue', 'scarf')))
    out.append(torso_part(box(0.0, hip_y + 0.48, -0.36, 0.13, 0.22, 0.03, 'skin', 'chest_open')))
    out.append(torso_part(box(-0.56, shoulder_y + 0.10, 0.0, 0.20, 0.10, 0.22, 'steel', 'pauldron')))
    out.append(torso_part(box(-0.62, shoulder_y + 0.22, 0.0, 0.12, 0.05, 0.18, 'steel', 'pauldron_top')))
    # Đai lưng vải vàng nâu và vạt váy hakama.
    out.append(torso_part(box(0.0, hip_y + 0.14, 0.0, 0.37, 0.07, 0.23, 'leather', 'sash')))
    out.append(torso_part(box(0.30, hip_y - 0.12, -0.06, 0.07, 0.22, 0.05, 'leather', 'sash_tail')))
    # Tóc: phủ đầu và búi đuôi ngựa lớn chĩa ra sau lên trên.
    out.append(torso_part(prism(0.0, 0.03, 0.27, 0.22, head_y + 0.22, head_y + 0.48, 8, 'hair_brown', 'hair_cap')))
    out.append(torso_part(box(0.0, head_y + 0.14, -0.245, 0.15, 0.04, 0.02, 'black', 'eyes')))
    tail_a = prism(0.0, 0.0, 0.10, 0.26, 0.0, 0.55, 6, 'hair_brown', 'tail_a')
    tail_b = prism(0.0, 0.0, 0.26, 0.05, 0.55, 1.25, 6, 'hair_brown', 'tail_b')
    for part in (tail_a, tail_b):
        out.append(torso_part(dm.place(part, rx=0.95, pivot=(0.0, 0.0, 0.0), trans=(0.0, head_y + 0.38, 0.14))))
    # Kiếm katana trong tay phải: chuôi, chắn, lưỡi dài; khi đứng thì chúc xuống, khi chém thì vung theo tay.
    hand = hands['r']
    sx = hand[0]
    out.append(arm_attached(box(sx, shoulder_y - 0.82, -0.10, 0.03, 0.03, 0.16, 'leather', 'hilt'), hand, torso_part))
    out.append(arm_attached(box(sx, shoulder_y - 0.82, -0.27, 0.08, 0.06, 0.02, 'gold', 'guard'), hand, torso_part))
    out.append(arm_attached(box(sx, shoulder_y - 0.82, -0.95, 0.025, 0.045, 0.68, 'steel', 'blade'), hand, torso_part))
    # Băng tay trắng ở cẳng tay trái.
    out.append(arm_attached(box(hands['l'][0], shoulder_y - 0.56, 0.0, 0.115, 0.12, 0.125, 'cloth_white', 'wrap_l'), hands['l'], torso_part))
    return out


def zed_extras(p, hip_y, head_y, shoulder_y, hands, torso_part):
    out = []
    # Mũ giáp: mặt nạ thép có khe mắt đỏ, hai mào nhọn.
    out.append(torso_part(prism(0.0, 0.0, 0.28, 0.25, head_y + 0.02, head_y + 0.46, 8, 'iron', 'helmet')))
    out.append(torso_part(box(0.0, head_y + 0.22, -0.265, 0.17, 0.035, 0.02, 'glow_red', 'visor')))
    out.append(torso_part(box(0.0, head_y + 0.10, -0.26, 0.06, 0.10, 0.03, 'steel', 'mask')))
    for sign in (-1.0, 1.0):
        crest = prism(0.0, 0.0, 0.07, 0.01, 0.0, 0.45, 4, 'steel', 'crest')
        out.append(torso_part(dm.place(crest, rz=-sign * 0.45, trans=(sign * 0.16, head_y + 0.40, 0.02))))
    # Giáp ngực thép, khăn đỏ quanh cổ bay ra sau, gai vai.
    out.append(torso_part(box(0.0, hip_y + 0.52, -0.36, 0.26, 0.20, 0.05, 'steel', 'chest_plate')))
    out.append(torso_part(prism(0.0, 0.0, 0.31, 0.24, hip_y + 0.70, hip_y + 0.90, 8, 'red', 'scarf')))
    out.append(torso_part(dm.place(box(0.0, 0.0, 0.0, 0.12, 0.34, 0.03, 'red', 'scarf_tail'), rx=0.5, trans=(0.10, hip_y + 0.48, 0.36))))
    for sign in (-1.0, 1.0):
        out.append(torso_part(box(sign * 0.56, shoulder_y + 0.10, 0.0, 0.19, 0.10, 0.20, 'iron', 'pauldron')))
        spike = prism(0.0, 0.0, 0.09, 0.01, 0.0, 0.42, 4, 'steel', 'spike')
        out.append(torso_part(dm.place(spike, rz=-sign * 0.9, trans=(sign * 0.66, shoulder_y + 0.16, 0.0))))
    # Đai đỏ, giáp hông.
    out.append(torso_part(box(0.0, hip_y + 0.14, 0.0, 0.37, 0.06, 0.23, 'red', 'belt')))
    out.append(torso_part(box(0.0, hip_y - 0.10, -0.20, 0.14, 0.16, 0.03, 'red', 'tabard')))
    # Lưỡi dao gắn cẳng tay: hai lưỡi thép dài chĩa tới trước mỗi tay.
    for side in ('l', 'r'):
        hand = hands[side]
        sx = hand[0]
        sign = -1.0 if side == 'l' else 1.0
        out.append(arm_attached(box(sx + sign * 0.10, shoulder_y - 0.62, -0.08, 0.03, 0.16, 0.14, 'iron', 'bracer_' + side), hand, torso_part))
        out.append(arm_attached(box(sx + sign * 0.13, shoulder_y - 0.95, -0.14, 0.02, 0.34, 0.07, 'steel', 'blade_a_' + side), hand, torso_part))
        out.append(arm_attached(box(sx + sign * 0.13, shoulder_y - 0.88, 0.04, 0.02, 0.26, 0.05, 'steel', 'blade_b_' + side), hand, torso_part))
    return out


def leesin_extras(p, hip_y, head_y, shoulder_y, hands, torso_part):
    out = []
    # Băng bịt mắt đỏ có đuôi bay, tóc đen búi sau đầu.
    out.append(torso_part(prism(0.0, 0.0, 0.265, 0.265, head_y + 0.20, head_y + 0.31, 8, 'red', 'blindfold')))
    out.append(torso_part(dm.place(box(0.0, 0.0, 0.0, 0.05, 0.03, 0.26, 'red', 'blind_tail'), rx=0.5, trans=(0.10, head_y + 0.20, 0.42))))
    out.append(torso_part(prism(0.0, 0.02, 0.25, 0.20, head_y + 0.30, head_y + 0.47, 8, 'hair_black', 'hair')))
    tail = prism(0.0, 0.0, 0.10, 0.03, 0.0, 0.50, 6, 'hair_black', 'tail')
    out.append(torso_part(dm.place(tail, rx=1.9, trans=(0.0, head_y + 0.36, 0.20))))
    # Dây chuỗi vai chéo và đai đỏ, vạt đai phía trước.
    out.append(torso_part(box(0.0, hip_y + 0.14, 0.0, 0.37, 0.08, 0.23, 'red', 'sash')))
    out.append(torso_part(box(0.0, hip_y - 0.14, -0.20, 0.12, 0.22, 0.03, 'red', 'sash_front')))
    out.append(torso_part(box(0.0, hip_y - 0.14, -0.225, 0.08, 0.16, 0.01, 'gold', 'sash_mark')))
    for sign in (-1.0, 1.0):
        out.append(torso_part(box(sign * 0.52, shoulder_y + 0.06, 0.0, 0.14, 0.07, 0.16, 'leather', 'shoulder_pad')))
    # Băng quấn trắng ở cẳng tay và nắm tay.
    for side in ('l', 'r'):
        hand = hands[side]
        out.append(arm_attached(box(hand[0], shoulder_y - 0.60, 0.0, 0.112, 0.17, 0.122, 'cloth_white', 'wrap_' + side), hand, torso_part))
    return out


STYLES = {
    'yasuo': {'pants': 'navy', 'shin': 'navy', 'boot': 'iron', 'belt': 'navy', 'torso': 'blue', 'neck': 'skin', 'head': 'skin',
              'upper_arm': 'blue', 'fore_arm': 'skin', 'hand': 'skin', 'extras': yasuo_extras},
    'zed': {'pants': 'dark', 'shin': 'iron', 'boot': 'iron', 'belt': 'dark', 'torso': 'dark', 'neck': 'dark', 'head': 'dark',
            'upper_arm': 'dark', 'fore_arm': 'iron', 'hand': 'dark', 'extras': zed_extras},
    'leesin': {'pants': 'cloth_white', 'shin': 'cloth_white', 'boot': 'leather', 'belt': 'red', 'torso': 'skin', 'neck': 'skin', 'head': 'skin',
               'upper_arm': 'skin', 'fore_arm': 'skin', 'hand': 'cloth_white', 'extras': leesin_extras},
}


def finish(records, width, height):
    """Tô bóng mềm (dither ở ranh giới bậc), viền trong giữa các khối, mép sáng kim loại, viền màu quanh hình."""
    color = [[None] * width for _ in range(height)]
    for row in range(height):
        for col in range(width):
            hit = records[row][col]
            if hit is None:
                continue
            material = hit.solid.material
            t = core.tone_for_soft(hit.normal, 0.0, col, row)
            t = min(t, MAX_TONE.get(material, 4))
            color[row][col] = RAMPS[material][t]
    out = Image.new('RGBA', (width, height), (0, 0, 0, 0))
    px = out.load()
    for row in range(height):
        for col in range(width):
            c = color[row][col]
            if c is not None:
                px[col, row] = (c[0], c[1], c[2], 255)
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
                if other.t - hit.t > 0.16:
                    c = color[ny][nx]
                    px[nx, ny] = (int(c[0] * 0.55), int(c[1] * 0.55), int(c[2] * 0.6), 255)
    for row in range(1, height):
        for col in range(1, width):
            hit = records[row][col]
            if hit is None or hit.solid.material not in ('steel', 'gold', 'glow_red'):
                continue
            up = records[row - 1][col]
            if up is None or up.solid is not hit.solid:
                r = RAMPS[hit.solid.material][4]
                px[col, row] = (r[0], r[1], r[2], 255)
    shell = out.copy()
    spx = shell.load()
    for row in range(height):
        for col in range(width):
            if px[col, row][3] != 0:
                continue
            for dx, dy in ((1, 0), (0, 1), (-1, 0), (0, -1)):
                nx = col + dx
                ny = row + dy
                if 0 <= nx < width and 0 <= ny < height and px[nx, ny][3] != 0:
                    c = px[nx, ny]
                    spx[col, row] = (int(c[0] * 0.38), int(c[1] * 0.38), int(c[2] * 0.44), 255)
                    break
    return shell


def render_frame(style, state, phase, direction, scale):
    width, height, col0, row0 = CANVAS
    solids = humanoid(style, pose_for(state, phase, style))
    yaw = -direction * math.pi / 4.0
    solids = [dm.place(s, ry=yaw) for s in solids]
    core.PPM = 20.0 * scale
    core.SOFT = True
    records = core.render(solids, width, height, col0, row0, None)
    return finish(records, width, height)


def fit_scale(style, target):
    image = render_frame(style, 'idle', 0.0, 0, 1.0)
    measured = CANVAS[3] - image.getbbox()[1]
    return target / float(measured)


def build_sheet(style, target, directions=8):
    scale = fit_scale(style, target)
    frames = []
    for direction in range(directions):
        for state, count in ANIMS:
            for i in range(count):
                frames.append(render_frame(style, state, i / float(count), direction, scale))
    left = top = 10 ** 6
    right = bottom = -1
    for im in frames:
        b = im.getbbox()
        left = min(left, b[0])
        top = min(top, b[1])
        right = max(right, b[2])
        bottom = max(bottom, b[3])
    left = max(0, left - 1)
    top = max(0, top - 1)
    right = min(CANVAS[0], right + 1)
    bottom = min(CANVAS[1], bottom + 1)
    cell_w = right - left
    cell_h = bottom - top
    per_dir = sum(c for _, c in ANIMS)
    sheet = Image.new('RGBA', (cell_w * per_dir, cell_h * directions), (0, 0, 0, 0))
    for index, im in enumerate(frames):
        sheet.paste(im.crop((left, top, right, bottom)), ((index % per_dir) * cell_w, (index // per_dir) * cell_h))
    info = {'cellW': cell_w, 'cellH': cell_h, 'pivot': bottom - CANVAS[3], 'directions': directions, 'idle': 4, 'walk': 8, 'attack': 5, 'cast': 4}
    return sheet, info


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--only', default='yasuo,zed,leesin')
    parser.add_argument('--height', type=float, default=64.0)
    parser.add_argument('--out', default=DEFAULT_OUT)
    parser.add_argument('--preview', default='')
    parser.add_argument('--quick', action='store_true', help='chỉ vẽ ảnh xem trước (tám hướng đứng và vài khung động), không dựng tờ khung')
    parser.add_argument('--install', action='store_true')
    args = parser.parse_args()
    os.makedirs(args.out, exist_ok=True)
    names = args.only.split(',')
    if args.quick:
        zoom = 4
        cells = []
        for style in names:
            scale = fit_scale(style, args.height)
            row = [render_frame(style, 'idle', 0.0, d, scale) for d in range(8)]
            row += [render_frame(style, 'walk', 0.25, 2, scale), render_frame(style, 'attack', 0.5, 2, scale),
                    render_frame(style, 'attack', 0.5, 0, scale), render_frame(style, 'cast', 0.5, 0, scale)]
            cells.append(row)
        cw = 96
        ch = 112
        sheet = Image.new('RGB', (cw * zoom * 12 // 2, ch * zoom * len(cells) // 1 // 1), (86, 112, 82))
        sheet = Image.new('RGB', (12 * cw * 2, len(cells) * ch * 2), (86, 112, 82))
        for r, row in enumerate(cells):
            for c, im in enumerate(row):
                crop = im.crop((CANVAS[2] - 48, CANVAS[3] - 96, CANVAS[2] + 48, CANVAS[3] + 16)).resize((cw * 2, ch * 2), Image.NEAREST)
                sheet.paste(crop, (c * cw * 2, r * ch * 2), crop)
        sheet.save(args.preview)
        return
    for style in names:
        sheet, info = build_sheet(style, args.height)
        sheet.save(os.path.join(args.out, style + '_sheet.png'))
        with open(os.path.join(args.out, style + '_sheetinfo.json'), 'w', encoding='utf-8') as f:
            json.dump(info, f)
        sys.stdout.write('%s: ô %dx%d, pivot %d\n' % (style, info['cellW'], info['cellH'], info['pivot']))
        if args.install:
            shutil.copyfile(os.path.join(args.out, style + '_sheet.png'), os.path.join(RESOURCES, style + '_sheet.bytes'))
            shutil.copyfile(os.path.join(args.out, style + '_sheetinfo.json'), os.path.join(RESOURCES, style + '_sheetinfo.json'))


if __name__ == '__main__':
    main()
