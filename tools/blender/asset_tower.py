# Dựng trụ canh kiểu LMHT (thân đá bát giác xanh than, vành vàng, mão có răng cưa, cần vàng đỡ tinh thể) và kết xuất hai phe ra khung gấp SCALE lần.
# Cách chạy: blender -b -P asset_tower.py -- --out <thư mục>
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pixlib as px

WIDTH = 124
HEIGHT = 190
PIVOT = 48


def ring(name, root, material, segments, r_bottom, r_top, height, z0, rotation=0.0):
    return px.new_object(name, px.bm_frustum(segments, r_bottom, r_top, height, z0, rotation=rotation), material, root)


def build_tower(crystal):
    """Trả về gốc (empty) của trụ; crystal là bộ ba màu (tối, thường, sáng) của tinh thể theo phe."""
    stone_dark = px.toon_material('stone_dark', '#12171e', '#1f2630', '#323d49')
    stone_mid = px.toon_material('stone_mid', '#1b222d', '#303a47', '#4b5766')
    stone_light = px.toon_material('stone_light', '#252d39', '#3e4a58', '#5f6c7a')
    bronze = px.toon_material('bronze', '#3f2a0d', '#80622a', '#cfa94f')
    glow = px.toon_material('crystal', crystal[0], crystal[1], crystal[2], thresholds=(0.3, 0.95))
    root = px.joint('tower')
    oct_turn = math.radians(22.5)

    # Trống nền tròn, bậc đá.
    ring('drum', root, stone_dark, 12, 2.4, 2.25, 0.45, 0.0)
    ring('drum_rim', root, stone_mid, 12, 2.15, 2.1, 0.15, 0.45)
    ring('step', root, stone_mid, 8, 1.7, 1.55, 0.45, 0.6, oct_turn)

    # Thân tháp bát giác cao, thon dần; đai đá ngang và bốn gờ ở các góc chéo.
    ring('shaft', root, stone_dark, 8, 1.28, 0.98, 5.45, 1.05, oct_turn)
    for index, z in enumerate((2.3, 3.6, 4.9)):
        radius = 1.28 - (1.28 - 0.98) * (z - 1.05) / 5.45 + 0.05
        ring('seam%d' % index, root, stone_light, 8, radius, radius, 0.12, z, oct_turn)
    for i in range(4):
        a = math.radians(45.0 + 90.0 * i)
        rib = px.bm_box(0.26, 0.18, 4.6, 0.0, 0.0, 0.0, top_scale=0.7)
        px.bm_transform(rib, Matrix.Translation((math.cos(a) * 1.12, math.sin(a) * 1.12, 1.1 + 2.3)) @ Matrix.Rotation(a, 4, 'Z'))
        px.new_object('rib%d' % i, rib, stone_mid, root)

    # Đai đồng, mão loe và tám răng đá.
    ring('collar', root, bronze, 8, 1.0, 1.0, 0.22, 6.5, oct_turn)
    ring('crown', root, stone_mid, 8, 0.98, 1.5, 0.68, 6.72, oct_turn)
    ring('crown_top', root, stone_light, 8, 1.5, 1.42, 0.15, 7.4, oct_turn)
    for i in range(8):
        a = math.radians(45.0 * i)
        tooth = px.bm_box(0.5, 0.4, 0.55, 0.0, 0.0, 0.0, top_scale=0.8)
        px.bm_transform(tooth, Matrix.Translation((math.cos(a) * 1.28, math.sin(a) * 1.28, 7.55 + 0.27)) @ Matrix.Rotation(a, 4, 'Z'))
        px.new_object('tooth%d' % i, tooth, stone_light, root)
        cap = px.bm_box(0.5, 0.4, 0.1, 0.0, 0.0, 0.0)
        px.bm_transform(cap, Matrix.Translation((math.cos(a) * 1.28, math.sin(a) * 1.28, 8.15)) @ Matrix.Rotation(a, 4, 'Z'))
        px.new_object('cap%d' % i, cap, bronze, root)
    ring('core', root, stone_dark, 8, 1.15, 1.05, 0.18, 7.45, oct_turn)

    # Giá đồng, cần nghiêng, búa đồng và tinh thể phát sáng ở phía phải.
    mount = px.bm_box(0.55, 0.5, 0.45, 0.0, 0.0, 0.0)
    px.bm_transform(mount, Matrix.Translation((1.15, 0.0, 7.9)))
    px.new_object('mount', mount, bronze, root)
    pole = px.bm_tube([Vector((1.15, 0.0, 8.0)), Vector((1.85, 0.0, 9.4)), Vector((2.15, 0.0, 10.2))], [0.16, 0.14, 0.12], sides=6)
    px.new_object('pole', pole, bronze, root)
    head = px.bm_box(0.8, 0.5, 0.45, 0.0, 0.0, 0.0)
    px.bm_transform(head, Matrix.Translation((2.25, 0.0, 10.25)) @ Matrix.Rotation(math.radians(-18.0), 4, 'Y'))
    px.new_object('hammer', head, bronze, root)
    jewel = px.bm_sphere(0.45, 0.45, 0.8, segments=6, rings=4, cx=2.35, cy=0.0, cz=11.0)
    px.new_object('jewel', jewel, glow, root)
    return root


def main():
    out_dir = px.option('--out', '.')
    os.makedirs(out_dir, exist_ok=True)
    side = px.option('--side', 'both')
    sides = [('blue', ('#1a78c4', '#46bdff', '#d4f4ff')), ('red', ('#9c1420', '#ff4545', '#ffd9cf'))]
    for name, crystal in sides:
        if side != 'both' and side != name:
            continue
        px.reset_scene()
        px.setup_render(WIDTH, HEIGHT)
        px.setup_camera(WIDTH, HEIGHT, PIVOT)
        px.setup_light()
        build_tower(crystal)
        px.render_png(os.path.join(out_dir, 'tower_%s.png' % name))


main()
