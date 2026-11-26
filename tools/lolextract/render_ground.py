# Blender: kết xuất địa hình thật (mid.obj do export_map.py xuất, toạ độ đã là mét của game, trục y là chiều cao) bằng camera trực giao nghiêng
# 56 độ, 20 điểm ảnh một mét, đúng khung của tranh nền ground_mid (3218 x 2369, xem PixelMap). Không gian của game là tay trái nên ảnh kết xuất
# bị lật dọc; bước hậu kỳ (bake_ground.py) lật lại.
# Cách chạy: blender -b -P render_ground.py -- <mid.obj> <ảnh ra.png> [hệ số phóng=1]
import math
import sys

import bpy
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index('--') + 1:]
obj_path, out_path = args[0], args[1]
scale = float(args[2]) if len(args) > 2 else 1.0
W, H = 3218, 2369
PPM = 20.0
P = math.radians(56.0)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.obj_import(filepath=obj_path, forward_axis='Y', up_axis='Z')

for mat in bpy.data.materials:
    if not mat.use_nodes:
        continue
    tree = mat.node_tree
    image = None
    for n in tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image is not None:
            image = n
    tree.nodes.clear()
    out = tree.nodes.new('ShaderNodeOutputMaterial')
    emit = tree.nodes.new('ShaderNodeEmission')
    if image is not None:
        tex = tree.nodes.new('ShaderNodeTexImage')
        tex.image = image.image
        tex.interpolation = 'Linear'
        if False:
            tint = tree.nodes.new('ShaderNodeMix')
            tint.data_type = 'RGBA'
            tint.blend_type = 'MULTIPLY'
            tint.inputs['Factor'].default_value = 1.0
            tint.inputs[7].default_value = (0.20, 0.42, 0.14, 1.0)
            tree.links.new(tex.outputs['Color'], tint.inputs[6])
            tree.links.new(tint.outputs[2], emit.inputs['Color'])
        else:
            tree.links.new(tex.outputs['Color'], emit.inputs['Color'])
        mix = tree.nodes.new('ShaderNodeMixShader')
        clear = tree.nodes.new('ShaderNodeBsdfTransparent')
        cut = tree.nodes.new('ShaderNodeMath')
        cut.operation = 'GREATER_THAN'
        cut.inputs[1].default_value = 0.4
        tree.links.new(tex.outputs['Alpha'], cut.inputs[0])
        tree.links.new(cut.outputs[0], mix.inputs['Fac'])
        tree.links.new(clear.outputs[0], mix.inputs[1])
        tree.links.new(emit.outputs[0], mix.inputs[2])
        tree.links.new(mix.outputs[0], out.inputs['Surface'])
        mat.blend_method = 'CLIP' if hasattr(mat, 'blend_method') else None
    else:
        emit.inputs['Color'].default_value = (0.25, 0.3, 0.22, 1.0)
        tree.links.new(emit.outputs[0], out.inputs['Surface'])

scene = bpy.context.scene
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
scene.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in engines else 'BLENDER_EEVEE'
scene.render.resolution_x = int(W * scale)
scene.render.resolution_y = int(H * scale)
scene.render.film_transparent = False
scene.view_settings.view_transform = 'Standard'
world = bpy.data.worlds.new('w')
world.color = (0.02, 0.04, 0.04)
scene.world = world

cam_data = bpy.data.cameras.new('cam')
cam_data.type = 'ORTHO'
cam_data.ortho_scale = W / PPM
cam_data.clip_start = 0.1
cam_data.clip_end = 1000.0
cam = bpy.data.objects.new('cam', cam_data)
scene.collection.objects.link(cam)
scene.camera = cam
d = Vector((0.0, -math.sin(P), math.cos(P)))
right = Vector((1.0, 0.0, 0.0))
z_axis = -d
up = z_axis.cross(right)
centre_v = H / 2.0 / PPM
target = Vector((W / 2.0 / PPM, 0.0, centre_v / math.sin(P)))
position = target - d * 300.0
m = Matrix.Identity(4)
for i in range(3):
    m[i][0] = right[i]
    m[i][1] = up[i]
    m[i][2] = z_axis[i]
    m[i][3] = position[i]
cam.matrix_world = m
scene.render.filepath = out_path
bpy.ops.render.render(write_still=True)
print('ĐÃ KẾT XUẤT', out_path)
