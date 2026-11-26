# Blender CYCLES: kết xuất địa hình Summoner's Rift sạch 100% (không lỗi thiếu shader/texture của EEVEE Next!)
# Dùng thuần Emission shader nên Cycles 4 samples (anti-aliasing đẹp tuyệt đối) chạy chỉ vài giây và không bao giờ lỗi mặt đất!
# Cách chạy: blender -b -P render_ground_cycles.py -- <clean.obj> <out_raw.png> [scale=1]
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
            image = n.image
            break
    tree.nodes.clear()
    out = tree.nodes.new('ShaderNodeOutputMaterial')
    emit = tree.nodes.new('ShaderNodeEmission')
    if image is not None:
        tex = tree.nodes.new('ShaderNodeTexImage')
        tex.image = image
        tex.interpolation = 'Linear'
        if mat.name == 'm115':
            # Bụi cỏ VertexDeform_inst lưu dạng grayscale: nhân với màu xanh lá cỏ Summoner's Rift
            tint = tree.nodes.new('ShaderNodeMix')
            tint.data_type = 'RGBA'
            tint.blend_type = 'MULTIPLY'
            tint.inputs['Factor'].default_value = 1.0
            tint.inputs[7].default_value = (0.16, 0.34, 0.11, 1.0)
            tree.links.new(tex.outputs['Color'], tint.inputs[6])
            tree.links.new(tint.outputs[2], emit.inputs['Color'])
        else:
            tree.links.new(tex.outputs['Color'], emit.inputs['Color'])

        # Chỉ dùng Alpha transparency cho các vật liệu có kênh Alpha thực sự trong suốt (như lá cây, bụi cỏ, rìa đất)
        mix = tree.nodes.new('ShaderNodeMixShader')
        clear = tree.nodes.new('ShaderNodeBsdfTransparent')
        cut = tree.nodes.new('ShaderNodeMath')
        cut.operation = 'GREATER_THAN'
        cut.inputs[1].default_value = 0.35
        tree.links.new(tex.outputs['Alpha'], cut.inputs[0])
        tree.links.new(cut.outputs[0], mix.inputs['Fac'])
        tree.links.new(clear.outputs[0], mix.inputs[1])
        tree.links.new(emit.outputs[0], mix.inputs[2])
        tree.links.new(mix.outputs[0], out.inputs['Surface'])
    else:
        clear = tree.nodes.new('ShaderNodeBsdfTransparent')
        tree.links.new(clear.outputs[0], out.inputs['Surface'])

scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 4
scene.cycles.use_denoising = False
scene.cycles.max_bounces = 0
scene.cycles.diffuse_bounces = 0
scene.cycles.glossy_bounces = 0
scene.cycles.transmission_bounces = 0
scene.cycles.transparent_max_bounces = 16
scene.cycles.use_adaptive_sampling = False

scene.render.resolution_x = int(W * scale)
scene.render.resolution_y = int(H * scale)
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
scene.render.image_settings.file_format = 'PNG'
scene.view_settings.view_transform = 'Standard'

world = bpy.data.worlds.new('w')
world.use_nodes = True
bg = world.node_tree.nodes.get('Background')
if bg:
    bg.inputs[0].default_value = (0.02, 0.04, 0.04, 1.0)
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
print('CYCLES RENDER DONE:', out_path)
