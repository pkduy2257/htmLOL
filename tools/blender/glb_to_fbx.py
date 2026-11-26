# Đổi mô hình gốc .glb (tướng, trụ, lính tải từ modelviewer.lol) sang FBX để Unity nhập thẳng (giữ xương, mọi hoạt ảnh, ảnh dán nhúng).
# Tuỳ chọn: --pitch <độ> xoay trục X (lính xuất nằm ngang), --cut-below <mét> bỏ mặt có đỉnh dưới mặt đất (trụ chôn sâu).
# Cách chạy: blender -b -P glb_to_fbx.py -- <vào.glb> <ra.fbx> [--pitch -90] [--cut-below 0]
import math
import sys

import bmesh
import bpy

args = sys.argv[sys.argv.index('--') + 1:]
src, dst = args[0], args[1]
pitch = float(args[args.index('--pitch') + 1]) if '--pitch' in args else 0.0
cut = float(args[args.index('--cut-below') + 1]) if '--cut-below' in args else None

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for obj in list(bpy.data.objects):
    if obj.type == 'MESH' and (obj.name.startswith('Icosphere') or any(c.name.startswith('glTF_not_exported') for c in obj.users_collection)):
        bpy.data.objects.remove(obj, do_unlink=True)
if cut is not None:
    for obj in bpy.data.objects:
        if obj.type != 'MESH':
            continue
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        doomed = [f for f in bm.faces if any((obj.matrix_world @ v.co).z < cut for v in f.verts)]
        bmesh.ops.delete(bm, geom=doomed, context='FACES')
        bm.to_mesh(obj.data)
        bm.free()
if pitch:
    for obj in bpy.data.objects:
        if obj.parent is None:
            obj.rotation_euler[0] += math.radians(pitch)
bpy.ops.file.pack_all()
bpy.ops.export_scene.fbx(filepath=dst, use_selection=False, path_mode='COPY', embed_textures=True, bake_anim=True,
                         bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, add_leaf_bones=False, apply_scale_options='FBX_SCALE_ALL',
                         object_types={'ARMATURE', 'MESH'})
print('ĐÃ XUẤT', dst, [a.name for a in bpy.data.actions][:6], len(bpy.data.actions))
