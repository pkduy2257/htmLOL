# Lính 3D pixel: cận chiến (giáp, khiên, kiếm ngắn), pháp sư (áo choàng, mũ nhọn, gậy phát sáng) và pháo (xe pháo hai bánh), hai phe xanh và đỏ;
# kết xuất 8 hướng x (đứng 2, đi 4, đánh 3) cho từng loại. Hình dựng bằng mã vì không có mô hình gốc của lính; đúng tỉ lệ so với tướng đo từ ảnh game gốc
# (cận chiến 0,65, pháp sư 0,55, pháo 0,9 chiều cao tướng).
# Cách chạy: blender -b -P asset_minion.py -- --out <thư mục> [--types melee,caster,cannon] [--teams blue,red] [--dirs 0,2,4]
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pixlib as px
import rig_humanoid as rig

CANVAS = {'melee': (56, 60, 10), 'caster': (52, 64, 10), 'cannon': (72, 60, 10)}
ANIMS = {'idle': 2, 'walk': 4, 'attack': 3}

TEAM = {
    'blue': dict(main=('#173a86', '#2c68d0', '#74a8f4'), trim=('#59698a', '#9aaac6', '#dfe8f6'), glow=('#1a78c4', '#46bdff', '#d4f4ff')),
    'red': dict(main=('#6e1210', '#c02e2a', '#f2785e'), trim=('#2c2a31', '#625f6b', '#a5a2b0'), glow=('#9c1420', '#ff4545', '#ffd9cf')),
}


def materials(team):
    t = TEAM[team]
    return dict(
        main=px.toon_material('main', *t['main']),
        trim=px.toon_material('trim', *t['trim']),
        glow=px.toon_material('glow', t['glow'][0], t['glow'][1], t['glow'][2], thresholds=(0.3, 0.95)),
        skin=px.toon_material('skin', '#7a4e32', '#c98a5e', '#e8b088'),
        dark=px.toon_material('dark', '#15171d', '#2a2e38', '#464c5a'),
        steel=px.toon_material('steel', '#3e4450', '#838c99', '#d0d8e2'),
        bronze=px.toon_material('bronze', '#3f2a0d', '#80622a', '#cfa94f'),
        wood=px.toon_material('wood', '#2e1c0e', '#5e3d1e', '#8f6234'))


def smooth(u):
    return u * u * (3.0 - 2.0 * u)


def build_melee(team):
    m = materials(team)
    spec = dict(leg=1.02, thigh=0.52, shin=0.46, torso=0.66, neck=0.08, head=0.3,
                hip_width=0.56, hip_depth=0.4, hip_x=0.17, shoulder_x=0.4,
                chest_bottom=0.3, chest_top=0.42, chest_depth=0.68, upper_arm=0.4, forearm=0.38,
                materials=dict(skin=m['skin'], torso=m['main'], sleeve=m['main'], bracer=m['trim'], shoulder=m['trim'], pants=m['dark'], boot=m['dark']))
    h = rig.Humanoid(spec).build_body()
    head = spec['head']
    # Mũ sắt có vành, đỏ thêm hai sừng.
    helmet = px.bm_sphere(head * 1.12, head * 1.12, head * 0.95, segments=10, rings=5, cz=head * 1.1)
    px.new_object('helmet', helmet, m['main'], h.head)
    crest = px.bm_box(0.08, 0.5, 0.16, 0.0, 0.0, 0.0)
    px.bm_transform(crest, Matrix.Translation((0.0, 0.0, head * 1.1 + head * 0.95)))
    px.new_object('crest', crest, m['trim'], h.head)
    if team == 'red':
        for sign in (-1.0, 1.0):
            horn = px.bm_tube([Vector((sign * head * 1.0, 0.0, head * 1.2)), Vector((sign * head * 1.45, 0.0, head * 1.55)), Vector((sign * head * 1.6, 0.0, head * 2.05))], [0.07, 0.06, 0.02], sides=4)
            px.new_object('horn', horn, m['trim'], h.head)
    # Áo giáp ngực và váy giáp.
    plate = px.bm_box(0.62, 0.1, 0.42, 0.0, -0.22, 0.4)
    px.new_object('plate', plate, m['trim'], h.torso)
    skirt = px.bm_frustum(8, 0.34, 0.46, 0.34, 0.0, rotation=math.radians(22.5), squash=(1.05, 0.75))
    px.new_object('skirt', skirt, m['main'], h.hips, (0.0, 0.0, -0.2))
    # Khiên tròn ở tay trái, kiếm ngắn ở tay phải.
    shield_joint = px.joint('shield', h.elbow['L'], (0.12, -0.12, -spec['forearm'] * 0.5))
    shield = px.bm_frustum(10, 0.38, 0.38, 0.09, 0.0)
    px.bm_transform(shield, Matrix.Rotation(math.radians(90.0), 4, 'X'))
    px.new_object('shield', shield, m['main'], shield_joint)
    rim = px.bm_frustum(10, 0.4, 0.4, 0.05, 0.0)
    px.bm_transform(rim, Matrix.Rotation(math.radians(90.0), 4, 'X') @ Matrix.Translation((0.0, -0.05, 0.0)))
    px.new_object('rim', rim, m['trim'], shield_joint)
    sword = px.joint('sword', h.elbow['R'], (0.0, -0.05, -spec['forearm'] - 0.02))
    blade = px.bm_tube([Vector((0, 0, -0.1)), Vector((0, -0.05, -0.55)), Vector((0, -0.12, -1.0))], [0.06, 0.055, 0.02], sides=4, flatten=(0.5, 1.0))
    px.new_object('blade', blade, m['steel'], sword)
    guard = px.bm_box(0.26, 0.08, 0.06, 0.0, 0.0, -0.1)
    px.new_object('guard', guard, m['bronze'], sword)
    sword.rotation_euler = (math.radians(-35.0), 0.0, 0.0)
    h.root.scale = (1.0, 1.0, 1.0)
    return h


def pose_melee(h, anim, index):
    if anim == 'idle':
        rig.pose_idle(h, index / 2.0)
        h.shoulder['R'].rotation_euler[0] = math.radians(-20.0)
        h.elbow['R'].rotation_euler[0] = math.radians(-35.0)
        h.shoulder['L'].rotation_euler[0] = math.radians(-12.0)
        h.shoulder['L'].rotation_euler[1] = math.radians(12.0)
        h.elbow['L'].rotation_euler[0] = math.radians(-55.0)
    elif anim == 'walk':
        rig.pose_walk(h, index / 4.0)
        h.shoulder['R'].rotation_euler[0] = math.radians(-24.0)
        h.elbow['R'].rotation_euler[0] = math.radians(-45.0)
        h.shoulder['L'].rotation_euler[0] = math.radians(-14.0)
        h.shoulder['L'].rotation_euler[1] = math.radians(12.0)
        h.elbow['L'].rotation_euler[0] = math.radians(-60.0)
    else:
        u = index / 2.0
        rig.pose_neutral(h)
        sr = [60.0, -95.0, -45.0][index]
        er = [-60.0, -8.0, -30.0][index]
        h.shoulder['R'].rotation_euler[0] = math.radians(sr)
        h.elbow['R'].rotation_euler[0] = math.radians(er)
        h.shoulder['L'].rotation_euler[0] = math.radians(-15.0)
        h.shoulder['L'].rotation_euler[1] = math.radians(14.0)
        h.elbow['L'].rotation_euler[0] = math.radians(-60.0)
        h.torso.rotation_euler[2] = math.radians([20.0, -25.0, -8.0][index])
        h.torso.rotation_euler[0] = math.radians([4.0, -12.0, -5.0][index])
        h.hip['L'].rotation_euler[0] = math.radians(-18.0 * min(1.0, u * 2.0))
        h.knee['L'].rotation_euler[0] = math.radians(14.0 * min(1.0, u * 2.0))


def build_caster(team):
    m = materials(team)
    spec = dict(leg=0.8, thigh=0.42, shin=0.34, torso=0.62, neck=0.08, head=0.28,
                hip_width=0.5, hip_depth=0.38, hip_x=0.15, shoulder_x=0.36,
                chest_bottom=0.26, chest_top=0.36, chest_depth=0.66, upper_arm=0.36, forearm=0.34,
                materials=dict(skin=m['skin'], torso=m['main'], sleeve=m['main'], bracer=m['main'], shoulder=m['main'], pants=m['main'], boot=m['dark']))
    h = rig.Humanoid(spec).build_body()
    head = spec['head']
    # Áo choàng dài che chân, mũ phù thủy nhọn.
    robe = px.bm_frustum(10, 0.5, 0.3, 1.1, 0.02, squash=(1.0, 0.85))
    px.new_object('robe', robe, m['main'], h.root, (0.0, 0.0, 0.0))
    sash = px.bm_frustum(10, 0.32, 0.32, 0.12, 0.72, squash=(1.0, 0.85))
    px.new_object('sash', sash, m['trim'], h.root)
    brim = px.bm_frustum(10, head * 1.7, head * 1.5, 0.06, 0.0)
    px.new_object('brim', brim, m['main'], h.head, (0.0, 0.0, head * 1.35))
    cone = px.bm_frustum(8, head * 1.05, 0.0, head * 2.1, 0.0, cap_top=False)
    px.new_object('hat', cone, m['main'], h.head, (0.0, 0.0, head * 1.38))
    band = px.bm_frustum(8, head * 1.1, head * 1.0, 0.1, 0.0)
    px.new_object('hat_band', band, m['trim'], h.head, (0.0, 0.0, head * 1.4))
    # Gậy có quả cầu phát sáng ở tay phải.
    staff = px.joint('staff', h.elbow['R'], (0.0, -0.04, -spec['forearm'] - 0.02))
    pole = px.bm_tube([Vector((0, 0, 0.7)), Vector((0, 0, -0.9))], [0.05, 0.05], sides=6)
    px.new_object('pole', pole, m['wood'], staff)
    orb = px.bm_sphere(0.17, 0.17, 0.17, segments=8, rings=5, cz=0.85)
    px.new_object('orb', orb, m['glow'], staff)
    claw = px.bm_frustum(6, 0.13, 0.08, 0.1, 0.62)
    px.new_object('claw', claw, m['bronze'], staff)
    staff.rotation_euler = (math.radians(-15.0), 0.0, 0.0)
    h.extra['staff'] = staff
    return h


def pose_caster(h, anim, index):
    if anim == 'idle':
        rig.pose_idle(h, index / 2.0)
        h.shoulder['R'].rotation_euler[0] = math.radians(-18.0)
        h.elbow['R'].rotation_euler[0] = math.radians(-35.0)
        h.shoulder['L'].rotation_euler[0] = math.radians(-8.0)
    elif anim == 'walk':
        rig.pose_walk(h, index / 4.0)
        h.shoulder['R'].rotation_euler[0] = math.radians(-20.0)
        h.elbow['R'].rotation_euler[0] = math.radians(-40.0)
        # chân bị áo choàng che, nên chỉ nhún nhẹ thân
        h.hips.location.z = h.spec['leg'] - 0.03 + 0.06 * abs(math.sin(math.pi * index / 4.0))
    else:
        rig.pose_neutral(h)
        sr = [-30.0, -95.0, -60.0][index]
        h.shoulder['R'].rotation_euler[0] = math.radians(sr)
        h.elbow['R'].rotation_euler[0] = math.radians([-50.0, -10.0, -25.0][index])
        h.shoulder['L'].rotation_euler[0] = math.radians([-20.0, -70.0, -40.0][index])
        h.shoulder['L'].rotation_euler[1] = math.radians(20.0)
        h.torso.rotation_euler[0] = math.radians([-4.0, -14.0, -8.0][index])


def build_cannon(team):
    m = materials(team)
    root = px.joint('root')
    base = px.bm_box(1.3, 2.0, 0.32, 0.0, 0.0, 0.0)
    px.bm_transform(base, Matrix.Translation((0.0, 0.0, 0.62)))
    px.new_object('base', base, m['wood'], root)
    side_l = px.bm_box(0.14, 1.9, 0.5, 0.0, 0.0, 0.0)
    px.bm_transform(side_l, Matrix.Translation((0.7, 0.0, 0.8)))
    px.new_object('side_l', side_l, m['main'], root)
    side_r = px.bm_box(0.14, 1.9, 0.5, 0.0, 0.0, 0.0)
    px.bm_transform(side_r, Matrix.Translation((-0.7, 0.0, 0.8)))
    px.new_object('side_r', side_r, m['main'], root)
    wheels = []
    for sign in (-1.0, 1.0):
        wheel_joint = px.joint('wheel', root, (sign * 0.86, -0.1, 0.5))
        rim = px.bm_frustum(12, 0.5, 0.5, 0.2, -0.1)
        px.bm_transform(rim, Matrix.Rotation(math.radians(90.0), 4, 'Y'))
        px.new_object('rim', rim, m['wood'], wheel_joint)
        hub = px.bm_frustum(8, 0.14, 0.14, 0.3, -0.15)
        px.bm_transform(hub, Matrix.Rotation(math.radians(90.0), 4, 'Y'))
        px.new_object('hub', hub, m['bronze'], wheel_joint)
        for k in range(4):
            spoke = px.bm_box(0.06, 0.08, 1.0, 0.0, 0.0, 0.0)
            px.bm_transform(spoke, Matrix.Rotation(math.radians(45.0 * k), 4, 'X'))
            px.new_object('spoke', spoke, m['dark'], wheel_joint)
        wheels.append(wheel_joint)
    barrel_joint = px.joint('barrel', root, (0.0, 0.0, 1.05))
    barrel = px.bm_tube([Vector((0.0, 0.55, -0.1)), Vector((0.0, -0.4, 0.2)), Vector((0.0, -1.2, 0.5))], [0.34, 0.3, 0.26], sides=10)
    px.new_object('barrel', barrel, m['steel'], barrel_joint, smooth=False)
    ring = px.bm_tube([Vector((0.0, -1.0, 0.43)), Vector((0.0, -1.3, 0.55))], [0.31, 0.31], sides=10)
    px.new_object('muzzle', ring, m['dark'], barrel_joint)
    breech = px.bm_sphere(0.36, 0.36, 0.36, segments=8, rings=5, cx=0.0, cy=0.62, cz=-0.12)
    px.new_object('breech', breech, m['bronze'], barrel_joint)
    # Cờ hiệu phe và một người điều khiển nhỏ phía sau.
    pole = px.bm_tube([Vector((0.55, 0.8, 0.9)), Vector((0.55, 0.8, 2.3))], [0.04, 0.04], sides=4)
    px.new_object('flagpole', pole, m['wood'], root)
    flag = px.bm_box(0.04, 0.6, 0.45, 0.0, 0.0, 0.0)
    px.bm_transform(flag, Matrix.Translation((0.55, 0.52, 2.05)))
    px.new_object('flag', flag, m['main'], root)
    crew = px.bm_sphere(0.28, 0.28, 0.3, segments=8, rings=5, cx=-0.3, cy=0.95, cz=1.2)
    px.new_object('crew_head', crew, m['skin'], root)
    helm = px.bm_sphere(0.31, 0.31, 0.26, segments=8, rings=4, cx=-0.3, cy=0.95, cz=1.3)
    px.new_object('crew_helm', helm, m['main'], root)
    root_data = dict(root=root, wheels=wheels, barrel=barrel_joint)
    return root_data


def pose_cannon(data, anim, index):
    wheels = data['wheels']
    barrel = data['barrel']
    barrel.location = (0.0, 0.0, 1.05)
    root = data['root']
    root.location.z = 0.0
    for wheel in wheels:
        wheel.rotation_euler = (0.0, 0.0, 0.0)
    if anim == 'idle':
        root.location.z = 0.02 * math.sin(math.pi * index)
    elif anim == 'walk':
        for wheel in wheels:
            wheel.rotation_euler[0] = math.radians(-45.0 * index)
        root.location.z = 0.05 * abs(math.sin(math.pi * index / 2.0))
    else:
        recoil = [0.0, 0.4, 0.15][index]
        barrel.location = (0.0, recoil, 1.05)
        root.location.z = [0.0, 0.07, 0.02][index]


BUILDERS = {'melee': (build_melee, pose_melee), 'caster': (build_caster, pose_caster), 'cannon': (build_cannon, pose_cannon)}


def main():
    out_dir = px.option('--out', '.')
    os.makedirs(out_dir, exist_ok=True)
    types = px.option('--types', 'melee,caster,cannon').split(',')
    teams = px.option('--teams', 'blue,red').split(',')
    dirs = [int(x) for x in px.option('--dirs', '0,1,2,3,4,5,6,7').split(',')]
    for team in teams:
        for kind in types:
            width, height, pivot = CANVAS[kind]
            px.reset_scene()
            px.setup_render(width, height)
            px.setup_camera(width, height, pivot)
            px.setup_light()
            build, pose = BUILDERS[kind]
            subject = build(team)
            root = subject['root'] if isinstance(subject, dict) else subject.root
            for anim, count in ANIMS.items():
                for index in range(count):
                    pose(subject, anim, index)
                    for d in dirs:
                        px.face_direction(root, d)
                        px.render_png(os.path.join(out_dir, 'minion_%s_%s_d%d_%s_%d.png' % (team, kind, d, anim, index)))


main()
