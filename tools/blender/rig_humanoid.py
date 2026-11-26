# Bộ khung người dùng chung cho tướng và lính hình người: các bộ phận cứng gắn vào chuỗi khớp (empty), tạo dáng bằng công thức (không cần armature).
# Mô hình quay mặt về -Y ở góc quay 0 (về phía camera); "phải" của nhân vật là -X trên màn hình khi nhìn thẳng. Xoay quanh X: góc dương đưa chi
# về phía sau (+Y), nên "đưa tới trước" là góc âm.
import math
import os
import sys

from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pixlib as px


class Humanoid:
    """Các khớp và vật liệu của một nhân vật hình người; các hàm dựng bộ phận trả về đối tượng để gắn thêm phụ kiện."""

    def __init__(self, spec):
        self.spec = spec
        self.root = px.joint('root')
        self.hips = px.joint('hips', self.root, (0.0, 0.0, spec['leg']))
        self.torso = px.joint('torso', self.hips, (0.0, 0.0, 0.0))
        self.neck = px.joint('neck', self.torso, (0.0, 0.0, spec['torso']))
        self.head = px.joint('head', self.neck, (0.0, 0.0, spec['neck']))
        self.shoulder = {}
        self.elbow = {}
        self.hip = {}
        self.knee = {}
        self.ankle = {}
        self.extra = {}

    # ----- bộ phận cơ bản -----

    def limb(self, parent, name, length, r_top, r_bottom, material, sides=6, flatten=(1.0, 1.0)):
        tube = px.bm_tube([Vector((0.0, 0.0, 0.0)), Vector((0.0, 0.0, -length * 0.5)), Vector((0.0, 0.0, -length))], [r_top, (r_top + r_bottom) * 0.5, r_bottom], sides=sides, flatten=flatten)
        return px.new_object(name, tube, material, parent, smooth=False)

    def sphere(self, parent, name, radius, material, location=(0.0, 0.0, 0.0), squash=(1.0, 1.0, 1.0), segments=8, rings=5):
        bm = px.bm_sphere(radius * squash[0], radius * squash[1], radius * squash[2], segments=segments, rings=rings)
        return px.new_object(name, bm, material, parent, location)

    def build_body(self):
        spec = self.spec
        m = spec['materials']
        # Xương chậu và thân.
        pelvis = px.bm_box(spec['hip_width'], spec['hip_depth'], 0.5, 0.0, 0.0, 0.0)
        px.new_object('pelvis', pelvis, m['pants'], self.hips, (0.0, 0.0, 0.05))
        chest = px.bm_frustum(8, spec['chest_bottom'], spec['chest_top'], spec['torso'], 0.0, rotation=math.radians(22.5), squash=(1.0, spec['chest_depth']))
        px.new_object('chest', chest, m['torso'], self.torso)
        neck = px.bm_frustum(6, 0.16, 0.14, spec['neck'] + 0.05, 0.0)
        px.new_object('neck_mesh', neck, m['skin'], self.neck)
        self.sphere(self.head, 'head_mesh', spec['head'], m['skin'], (0.0, 0.0, spec['head'] * 0.95), squash=(0.9, 0.95, 1.05), segments=10, rings=7)
        # Tay và chân hai bên.
        for sign, side in ((-1.0, 'R'), (1.0, 'L')):
            shoulder = px.joint('shoulder' + side, self.torso, (sign * spec['shoulder_x'], 0.0, spec['torso'] - 0.12))
            elbow = px.joint('elbow' + side, shoulder, (0.0, 0.0, -spec['upper_arm']))
            self.limb(shoulder, 'upper_arm' + side, spec['upper_arm'], 0.2, 0.17, m['sleeve'])
            self.limb(elbow, 'forearm' + side, spec['forearm'], 0.17, 0.14, m['bracer'])
            self.sphere(elbow, 'hand' + side, 0.17, m['skin'], (0.0, 0.0, -spec['forearm'] - 0.06), segments=6, rings=4)
            self.sphere(shoulder, 'pauldron' + side, 0.27, m['shoulder'], (sign * 0.05, 0.0, 0.0), segments=6, rings=4)
            hip = px.joint('hip' + side, self.hips, (sign * spec['hip_x'], 0.0, 0.05))
            knee = px.joint('knee' + side, hip, (0.0, 0.0, -spec['thigh']))
            ankle = px.joint('ankle' + side, knee, (0.0, 0.0, -spec['shin']))
            self.limb(hip, 'thigh' + side, spec['thigh'], 0.25, 0.2, m['pants'])
            self.limb(knee, 'shin' + side, spec['shin'], 0.2, 0.16, m['boot'])
            foot = px.bm_box(0.34, 0.62, 0.22, 0.0, -0.12, 0.08)
            px.new_object('foot' + side, foot, m['boot'], ankle)
            self.shoulder[side] = shoulder
            self.elbow[side] = elbow
            self.hip[side] = hip
            self.knee[side] = knee
            self.ankle[side] = ankle
        return self


def set_rx(obj, degrees):
    """Xoay khớp quanh X (độ): âm đưa chi về phía trước."""
    obj.rotation_euler[0] = math.radians(degrees)


def set_euler(obj, rx=0.0, ry=0.0, rz=0.0):
    obj.rotation_euler = (math.radians(rx), math.radians(ry), math.radians(rz))


def pose_neutral(h):
    for group in (h.shoulder, h.elbow, h.hip, h.knee, h.ankle):
        for obj in group.values():
            obj.rotation_euler = (0.0, 0.0, 0.0)
    h.hips.location.z = h.spec['leg']
    h.torso.rotation_euler = (0.0, 0.0, 0.0)
    h.head.rotation_euler = (0.0, 0.0, 0.0)
    h.hips.rotation_euler = (0.0, 0.0, 0.0)


def pose_walk(h, phase, arm_bias=None):
    """Chu kỳ đi bộ: phase từ 0 tới 1. Chân luân phiên, đầu gối gập khi nhấc chân, tay đối xứng chân, thân nhún hai lần mỗi chu kỳ."""
    pose_neutral(h)
    a = 2.0 * math.pi * phase
    swing = 34.0 * math.sin(a)
    h.hip['L'].rotation_euler[0] = math.radians(-swing)
    h.hip['R'].rotation_euler[0] = math.radians(swing)
    h.knee['L'].rotation_euler[0] = math.radians(max(0.0, math.sin(a + math.pi * 0.5)) * 46.0)
    h.knee['R'].rotation_euler[0] = math.radians(max(0.0, math.sin(a + math.pi * 1.5)) * 46.0)
    h.shoulder['L'].rotation_euler[0] = math.radians(swing * 0.7)
    h.shoulder['R'].rotation_euler[0] = math.radians(-swing * 0.7)
    h.elbow['L'].rotation_euler[0] = math.radians(-14.0 - 8.0 * max(0.0, math.sin(a)))
    h.elbow['R'].rotation_euler[0] = math.radians(-14.0 - 8.0 * max(0.0, -math.sin(a)))
    h.hips.location.z = h.spec['leg'] - 0.06 + 0.05 * abs(math.cos(a))
    h.torso.rotation_euler[2] = math.radians(-6.0 * math.sin(a))
    h.torso.rotation_euler[0] = math.radians(-5.0)
    h.head.rotation_euler[2] = math.radians(5.0 * math.sin(a))
    if arm_bias is not None:
        arm_bias(h, phase)


def pose_idle(h, phase):
    """Đứng yên thở nhẹ: thân nhún lên xuống, vai nhấp, đầu gật rất nhẹ."""
    pose_neutral(h)
    a = 2.0 * math.pi * phase
    h.hips.location.z = h.spec['leg'] - 0.03 + 0.035 * math.sin(a)
    h.torso.rotation_euler[0] = math.radians(-2.0 + 1.5 * math.sin(a))
    h.shoulder['L'].rotation_euler[0] = math.radians(3.0 * math.sin(a + 0.6))
    h.shoulder['R'].rotation_euler[0] = math.radians(3.0 * math.sin(a + 0.3))
    h.elbow['L'].rotation_euler[0] = math.radians(-12.0)
    h.elbow['R'].rotation_euler[0] = math.radians(-12.0)
    h.hip['L'].rotation_euler[1] = math.radians(-3.0)
    h.hip['R'].rotation_euler[1] = math.radians(3.0)
    h.head.rotation_euler[0] = math.radians(1.5 * math.sin(a + 1.0))
