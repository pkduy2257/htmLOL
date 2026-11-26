# Xem trước bản 3D gốc: bản đồ thật (mid.obj từ export_map.py) cùng trụ, lính, tướng gốc (.glb) đặt quanh trụ xanh, camera phối cảnh như LMHT.
# Cách chạy: blender -b -P preview_3d.py -- <ảnh ra.png>
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

# Ưu tiên thư mục game model chuẩn trong repo root, fallback sang D:/game model
REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
MODEL_DIR = os.path.join(REPO_ROOT, 'game model')
if not os.path.exists(MODEL_DIR):
    MODEL_DIR = 'D:/game model'

def model_path(rel):
    primary = os.path.join(MODEL_DIR, rel)
    if os.path.exists(primary):
        return primary
    fallback = os.path.join('D:/game model', rel)
    return fallback if os.path.exists(fallback) else primary

out = sys.argv[sys.argv.index('--') + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.obj_import(filepath=model_path('map11/mid/mid.obj'), forward_axis='Y', up_axis='Z')
for mat in bpy.data.materials:
    if not mat.use_nodes:
        continue
    tree = mat.node_tree
    image = None
    for n in tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image is not None:
            image = n.image
    tree.nodes.clear()
    o = tree.nodes.new('ShaderNodeOutputMaterial')
    e = tree.nodes.new('ShaderNodeEmission')
    if image is not None:
        t = tree.nodes.new('ShaderNodeTexImage')
        t.image = image
        tree.links.new(t.outputs['Color'], e.inputs['Color'])
        mix = tree.nodes.new('ShaderNodeMixShader')
        clear = tree.nodes.new('ShaderNodeBsdfTransparent')
        cut = tree.nodes.new('ShaderNodeMath')
        cut.operation = 'GREATER_THAN'
        cut.inputs[1].default_value = 0.4
        tree.links.new(t.outputs['Alpha'], cut.inputs[0])
        tree.links.new(cut.outputs[0], mix.inputs['Fac'])
        tree.links.new(clear.outputs[0], mix.inputs[1])
        tree.links.new(e.outputs[0], mix.inputs[2])
        tree.links.new(mix.outputs[0], o.inputs['Surface'])
    else:
        e.inputs['Color'].default_value = (0.2, 0.25, 0.18, 1)
        tree.links.new(e.outputs[0], o.inputs['Surface'])

OX, OZ, C = 590.71 / 20.0, (2369.0 - 2028.8) / (20.0 * math.sin(math.radians(56.0))), math.cos(math.radians(45.0))


def lane(a, b):
    return (OX + a * C - b * C, OZ + a * C + b * C)


def ground_y(x, z):
    hit, loc, n, i, ob, m = bpy.context.scene.ray_cast(bpy.context.view_layer.depsgraph, Vector((x, 50.0, z)), Vector((0, -1, 0)))
    return loc.y if hit else 0.0


def place(glb, a, b, yaw, pitch=0.0, cut=False):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=glb)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.type == 'MESH' and o.name.startswith('Icosphere'):
            o.hide_render = True
    x, z = lane(a, b)
    bpy.context.view_layer.update()
    y = ground_y(x, z)
    for o in new:
        if o.parent is None:
            o.rotation_euler = (math.radians(-90.0 + pitch), 0.0, 0.0)
            o.rotation_euler.rotate_axis('Y', 0)
            o.location = (x, y - (4.0 if cut else 0.0) * 0, z)
            o.rotation_mode = 'XYZ'
            o.rotation_euler = (math.radians(-90.0 + pitch), math.radians(yaw), 0.0)
    return new


place(model_path('extras/turret_2.glb'), 53.2, 0.0, 225.0)
place(model_path('extras/minion_order_melee.glb'), 58.0, -1.2, 225.0, pitch=-90.0)
place(model_path('extras/minion_order_ranged.glb'), 56.5, 1.5, 225.0, pitch=-90.0)
place(model_path('yasuo.glb'), 60.0, 0.5, 225.0)
place(model_path('zed.glb'), 63.5, -0.5, 45.0)
place(model_path('leesin.glb'), 57.0, 3.0, 225.0)

scene = bpy.context.scene
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
scene.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in engines else 'BLENDER_EEVEE'
scene.render.resolution_x, scene.render.resolution_y = 1600, 900
scene.view_settings.view_transform = 'Standard'
world = bpy.data.worlds.new('w')
world.color = (0.05, 0.07, 0.07)
scene.world = world
cam_data = bpy.data.cameras.new('cam')
cam_data.lens_unit = 'FOV'
cam_data.angle = math.radians(40.0)
cam = bpy.data.objects.new('cam', cam_data)
scene.collection.objects.link(cam)
scene.camera = cam
tx, tz = lane(58.0, 0.0)
target = Vector((tx, ground_y(tx, tz), tz))
pitch = math.radians(56.0)
d = Vector((0.0, -math.sin(pitch), math.cos(pitch)))
cam.location = target - d * 24.0
cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = out
bpy.ops.render.render(write_still=True)
print('ĐÃ KẾT XUẤT', out)
