import os
import sys
import bpy

base_dir = r"D:\github-code\game test"
extras_dir = os.path.join(base_dir, "game model", "downloaded_extras")
models_dir = os.path.join(base_dir, "client", "MobaClient", "Assets", "Resources", "Models")
textures_dir = os.path.join(base_dir, "client", "MobaClient", "Assets", "Resources", "ModelTextures")

tasks = [
    ("nexus_order.glb", "nexus_blue.fbx", "nexus_blue.png"),
    ("nexus_chaos.glb", "nexus_red.fbx", "nexus_red.png"),
    ("inhibitor_order.glb", "inhibitor_blue.fbx", "inhibitor_blue.png"),
    ("inhibitor_chaos.glb", "inhibitor_red.fbx", "inhibitor_red.png"),
    ("turretrubble_order.glb", "turretrubble_blue.fbx", "turretrubble_blue.png"),
    ("turretrubble_chaos.glb", "turretrubble_red.fbx", "turretrubble_red.png")
]

for src_name, fbx_name, tex_name in tasks:
    src_path = os.path.join(extras_dir, src_name)
    fbx_path = os.path.join(models_dir, fbx_name)
    tex_path = os.path.join(textures_dir, tex_name)
    bytes_path = os.path.join(textures_dir, os.path.splitext(tex_name)[0] + ".bytes")

    if not os.path.exists(src_path):
        print(f"Skipping {src_name}, file not found")
        continue

    print(f"\n>>> Converting {src_name} -> {fbx_name} & {tex_name}")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=src_path)

    # Extract texture
    for img in bpy.data.images:
        if img.size[0] > 0 and img.size[1] > 0:
            img.filepath_raw = tex_path
            img.file_format = 'PNG'
            img.save()
            print(f"Saved texture: {tex_path}")
            try:
                with open(tex_path, 'rb') as f_in:
                    data = f_in.read()
                with open(bytes_path, 'wb') as f_out:
                    f_out.write(data)
                print(f"Saved bytes: {bytes_path}")
            except Exception as e:
                print("Error saving bytes:", e)
            break

    bpy.ops.file.pack_all()
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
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
    print(f"Saved FBX: {fbx_path}")

print("\nBATCH CONVERSION FINISHED!")
