# Yasuo bản 3D pixel: bộ khung người, tóc búi, khăn xanh, áo choàng, đai cam, kiếm cong; kết xuất 8 hướng x (đứng, đi, đánh, dùng chiêu).
# Cách chạy: blender -b -P asset_yasuo.py -- --out <thư mục> [--dirs 0,2,4] [--anims idle,walk,attack,cast] [--only walk:2]
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pixlib as px
import rig_humanoid as rig

WIDTH = 80
HEIGHT = 80
PIVOT = 14

ANIM_FRAMES = {'idle': 4, 'walk': 8, 'attack': 5, 'cast': 4}


def smooth(u):
    return u * u * (3.0 - 2.0 * u)


def keyframes(keys, u):
    """Nội suy mượt giữa các mốc [(u0, giá trị), ...]."""
    if u <= keys[0][0]:
        return keys[0][1]
    for i in range(len(keys) - 1):
        a, b = keys[i], keys[i + 1]
        if u <= b[0]:
            t = (u - a[0]) / (b[0] - a[0])
            return a[1] + (b[1] - a[1]) * smooth(t)
    return keys[-1][1]


def build_yasuo():
    skin = px.toon_material('skin', '#8a5a3c', '#d9a074', '#f0c298')
    hair = px.toon_material('hair', '#150e0c', '#33241e', '#5a4538')
    scarf = px.toon_material('scarf', '#1d3870', '#3a74c8', '#86b8f6')
    cloak = px.toon_material('cloak', '#1b2b4d', '#2f5496', '#5a8ad0')
    jacket = px.toon_material('jacket', '#1b2638', '#2c4366', '#4d6c9a')
    sash = px.toon_material('sash', '#7d4814', '#cc8528', '#f4bd62')
    pants = px.toon_material('pants', '#18202f', '#2a3a56', '#47607f')
    boot = px.toon_material('boot', '#14161c', '#2f333e', '#566070')
    steel = px.toon_material('steel', '#3e4450', '#838c99', '#d0d8e2')
    blade = px.toon_material('blade', '#555e6b', '#aab5c2', '#f4f8fc', thresholds=(0.3, 0.85))
    bronze = px.toon_material('bronze', '#3f2a0d', '#80622a', '#cfa94f')
    spec = dict(
        leg=1.77, thigh=0.88, shin=0.83, torso=1.0, neck=0.12, head=0.4,
        hip_width=0.82, hip_depth=0.5, hip_x=0.27, shoulder_x=0.56,
        chest_bottom=0.4, chest_top=0.56, chest_depth=0.6, upper_arm=0.6, forearm=0.58,
        materials=dict(skin=skin, torso=jacket, sleeve=cloak, bracer=steel, shoulder=steel, pants=pants, boot=boot))
    h = rig.Humanoid(spec).build_body()
    head = spec['head']

    # Khăn cổ xanh và mũ trùm.
    collar = px.bm_frustum(8, 0.34, 0.4, 0.3, 0.0, rotation=math.radians(22.5), squash=(1.0, 0.85))
    px.new_object('collar', collar, scarf, h.neck, (0.0, 0.0, -0.12))
    scarf_tail = px.bm_tube([Vector((0.0, 0.0, 0.0)), Vector((0.1, 0.12, -0.45)), Vector((0.12, 0.2, -0.9))], [0.14, 0.12, 0.08], sides=4, flatten=(1.6, 0.6))
    tail_joint = px.joint('scarf_tail', h.neck, (0.28, 0.12, -0.05))
    px.new_object('scarf_tail_mesh', scarf_tail, scarf, tail_joint)
    h.extra['scarf'] = tail_joint

    # Tóc: chỏm, khối sau gáy và búi tóc dài ba đốt.
    hair_top = px.bm_sphere(0.44, 0.47, 0.3, segments=8, rings=5, cx=0.0, cy=0.04, cz=head * 0.95 + 0.2)
    px.new_object('hair_top', hair_top, hair, h.head)
    hair_back = px.bm_sphere(0.4, 0.3, 0.42, segments=8, rings=5, cx=0.0, cy=0.2, cz=head * 0.95 + 0.02)
    px.new_object('hair_back', hair_back, hair, h.head)
    base = px.joint('pony0', h.head, (0.0, 0.3, head * 0.95 + 0.28))
    previous = base
    directions = [Vector((0.0, 0.75, 0.66)), Vector((0.0, 0.85, 0.15)), Vector((0.0, 0.55, -0.7))]
    lengths = [0.45, 0.52, 0.58]
    radii = [(0.22, 0.2), (0.2, 0.16), (0.16, 0.06)]
    pony = []
    for index in range(3):
        d = directions[index].normalized() * lengths[index]
        tube = px.bm_tube([Vector((0, 0, 0)), d * 0.5, d], [radii[index][0], (radii[index][0] + radii[index][1]) / 2.0, radii[index][1]], sides=6)
        j = px.joint('pony%d' % index, previous, (0.0, 0.0, 0.0) if index == 0 else tuple(directions[index - 1].normalized() * lengths[index - 1]))
        if index == 0:
            j = base
        px.new_object('pony_mesh%d' % index, tube, hair, j)
        pony.append(j)
        previous = j
    h.extra['pony'] = pony

    # Áo choàng sau lưng, tà trước màu cam và đai lưng.
    back_cape = px.bm_box(1.05, 0.14, 1.55, 0.0, 0.0, 0.0, top_scale=1.0)
    cape_joint = px.joint('cape', h.torso, (0.0, 0.3, 0.88))
    px.bm_transform(back_cape, Matrix.Translation((0.0, 0.0, -0.78)))
    px.new_object('back_cape', back_cape, cloak, cape_joint)
    h.extra['cape'] = cape_joint
    front = px.bm_box(0.55, 0.1, 0.62, 0.0, 0.0, 0.0)
    px.bm_transform(front, Matrix.Translation((0.0, -0.3, -0.3)))
    px.new_object('front_tabard', front, sash, h.hips, (0.0, 0.0, 0.25))
    belt = px.bm_frustum(8, 0.43, 0.43, 0.2, 0.0, rotation=math.radians(22.5), squash=(1.05, 0.7))
    px.new_object('belt', belt, sash, h.torso, (0.0, 0.0, 0.02))

    # Kiếm cong trong tay phải.
    sword_joint = px.joint('sword', h.elbow['R'], (0.0, -0.04, -spec['forearm'] - 0.02))
    grip = px.bm_tube([Vector((0, 0, 0.2)), Vector((0, 0, -0.2))], [0.07, 0.07], sides=6)
    px.new_object('grip', grip, bronze, sword_joint)
    guard = px.bm_box(0.34, 0.1, 0.07, 0.0, 0.0, -0.22)
    px.new_object('guard', guard, bronze, sword_joint)
    blade_path = [Vector((0.0, 0.0, -0.25)), Vector((0.0, -0.1, -0.85)), Vector((0.0, -0.32, -1.4)), Vector((0.0, -0.66, -1.9))]
    blade_mesh = px.bm_tube(blade_path, [0.075, 0.07, 0.06, 0.02], sides=4, flatten=(0.55, 1.0))
    px.new_object('blade', blade_mesh, blade, sword_joint)
    sword_joint.rotation_euler = (math.radians(-42.0), 0.0, 0.0)
    h.extra['sword'] = sword_joint
    h.root.scale = (0.9, 0.9, 0.9)
    return h


def animate_extras(h, phase, strength=1.0):
    a = 2.0 * math.pi * phase
    pony = h.extra['pony']
    pony[0].rotation_euler = (math.radians(-8.0 * math.sin(a) * strength), 0.0, math.radians(5.0 * math.sin(a * 2.0) * strength))
    pony[1].rotation_euler = (math.radians(14.0 * math.sin(a - 0.8) * strength), 0.0, math.radians(8.0 * math.sin(a - 0.5) * strength))
    pony[2].rotation_euler = (math.radians(22.0 * math.sin(a - 1.6) * strength), 0.0, math.radians(10.0 * math.sin(a - 1.2) * strength))
    h.extra['scarf'].rotation_euler = (math.radians(12.0 * math.sin(a - 0.4) * strength), 0.0, math.radians(8.0 * math.sin(a * 2.0) * strength))
    h.extra['cape'].rotation_euler = (math.radians(7.0 + 5.0 * math.sin(a - 0.6) * strength), 0.0, 0.0)


def sword_idle(h):
    # Cầm kiếm hạ thấp chếch ra trước ở tay phải, tay trái buông lỏng hơi đưa ra.
    h.shoulder['R'].rotation_euler[0] = math.radians(-22.0)
    h.shoulder['R'].rotation_euler[1] = math.radians(-8.0)
    h.elbow['R'].rotation_euler[0] = math.radians(-38.0)
    h.shoulder['L'].rotation_euler[1] = math.radians(10.0)


def pose_for(h, anim, index):
    count = ANIM_FRAMES[anim]
    if anim == 'idle':
        phase = index / float(count)
        rig.pose_idle(h, phase)
        sword_idle(h)
        animate_extras(h, phase, 0.6)
    elif anim == 'walk':
        phase = index / float(count)
        rig.pose_walk(h, phase)
        h.shoulder['R'].rotation_euler[0] = math.radians(-26.0 - 10.0 * math.sin(2.0 * math.pi * phase))
        h.elbow['R'].rotation_euler[0] = math.radians(-42.0)
        animate_extras(h, phase * 2.0, 1.0)
    elif anim == 'attack':
        u = index / float(count - 1)
        rig.pose_neutral(h)
        sr = keyframes([(0.0, 40.0), (0.3, 70.0), (0.55, -105.0), (0.8, -75.0), (1.0, -35.0)], u)
        er = keyframes([(0.0, -30.0), (0.3, -70.0), (0.55, -8.0), (0.8, -25.0), (1.0, -35.0)], u)
        twist = keyframes([(0.0, 10.0), (0.3, 32.0), (0.55, -38.0), (0.8, -22.0), (1.0, 0.0)], u)
        lean = keyframes([(0.0, 0.0), (0.3, 6.0), (0.55, -16.0), (0.8, -8.0), (1.0, 0.0)], u)
        h.shoulder['R'].rotation_euler[0] = math.radians(sr)
        h.shoulder['R'].rotation_euler[1] = math.radians(-14.0)
        h.elbow['R'].rotation_euler[0] = math.radians(er)
        h.shoulder['L'].rotation_euler[0] = math.radians(25.0 - 40.0 * u)
        h.shoulder['L'].rotation_euler[1] = math.radians(18.0)
        h.torso.rotation_euler[2] = math.radians(twist)
        h.torso.rotation_euler[0] = math.radians(lean)
        h.hip['L'].rotation_euler[0] = math.radians(-26.0 * smooth(min(1.0, u * 1.6)))
        h.knee['L'].rotation_euler[0] = math.radians(22.0 * smooth(min(1.0, u * 1.6)))
        h.hip['R'].rotation_euler[0] = math.radians(14.0 * smooth(min(1.0, u * 1.6)))
        h.hips.location.z = h.spec['leg'] - 0.1 * smooth(min(1.0, u * 1.6))
        animate_extras(h, 0.3 + u * 0.6, 1.4)
    elif anim == 'cast':
        u = index / float(count - 1)
        rig.pose_neutral(h)
        sr = keyframes([(0.0, -35.0), (0.4, -95.0), (1.0, -80.0)], u)
        er = keyframes([(0.0, -38.0), (0.4, -6.0), (1.0, -12.0)], u)
        h.shoulder['R'].rotation_euler[0] = math.radians(sr)
        h.shoulder['R'].rotation_euler[1] = math.radians(-6.0)
        h.elbow['R'].rotation_euler[0] = math.radians(er)
        h.shoulder['L'].rotation_euler[0] = math.radians(-35.0 * u)
        h.shoulder['L'].rotation_euler[1] = math.radians(35.0 * u)
        h.elbow['L'].rotation_euler[0] = math.radians(-30.0)
        h.torso.rotation_euler[0] = math.radians(-14.0 * u)
        h.hip['L'].rotation_euler[0] = math.radians(-30.0 * u)
        h.knee['L'].rotation_euler[0] = math.radians(28.0 * u)
        h.hip['R'].rotation_euler[0] = math.radians(22.0 * u)
        h.hips.location.z = h.spec['leg'] - 0.14 * u
        animate_extras(h, 0.5 + u * 0.5, 1.6)


def main():
    out_dir = px.option('--out', '.')
    os.makedirs(out_dir, exist_ok=True)
    dirs = [int(x) for x in px.option('--dirs', '0,1,2,3,4,5,6,7').split(',')]
    anims = px.option('--anims', 'idle,walk,attack,cast').split(',')
    only = px.option('--only', '')
    px.reset_scene()
    px.setup_render(WIDTH, HEIGHT)
    px.setup_camera(WIDTH, HEIGHT, PIVOT)
    px.setup_light()
    h = build_yasuo()
    for anim in anims:
        for index in range(ANIM_FRAMES[anim]):
            if only and only != '%s:%d' % (anim, index):
                continue
            pose_for(h, anim, index)
            for d in dirs:
                px.face_direction(h.root, d)
                px.render_png(os.path.join(out_dir, 'yasuo_d%d_%s_%d.png' % (d, anim, index)))


main()
