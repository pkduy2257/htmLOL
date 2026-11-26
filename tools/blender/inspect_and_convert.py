import os
import sys
import bpy

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
src = args[0]
dst_fbx = args[1]
dst_tex = args[2]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)

print(f"Loaded {src}: Objects={len(bpy.data.objects)}, Images={len(bpy.data.images)}, Actions={len(bpy.data.actions)}")

for i, img in enumerate(bpy.data.images):
    print(f"Image {i}: name={img.name}, size={img.size}, filepath={img.filepath}")
    if img.size[0] > 0 and img.size[1] > 0:
        # Save image
        img.filepath_raw = dst_tex
        img.file_format = 'PNG'
        img.save()
        print(f"Saved texture to {dst_tex}")
        # Also copy as .bytes for Unity TextAsset fallback
        try:
            with open(dst_tex, 'rb') as f_in:
                data = f_in.read()
            bytes_path = os.path.splitext(dst_tex)[0] + '.bytes'
            with open(bytes_path, 'wb') as f_out:
                f_out.write(data)
            print(f"Saved bytes to {bytes_path}")
        except Exception as e:
            print("Error writing bytes:", e)
        break

bpy.ops.file.pack_all()
bpy.ops.export_scene.fbx(
    filepath=dst_fbx,
    use_selection=False,
    path_mode='COPY',
    embed_textures=True,
    bake_anim=True,
    bake_anim_use_all_actions=True,
    bake_anim_use_nla_strips=False,
    add_leaf_bones=False,
    apply_scale_options='FBX_SCALE_ALL',
    object_types={'ARMATURE', 'MESH'}
)
print(f"Exported FBX to {dst_fbx}")
