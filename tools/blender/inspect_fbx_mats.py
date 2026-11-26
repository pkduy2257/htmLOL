import bpy
import os

models_dir = r"d:\github-code\game test\client\MobaClient\Assets\Resources\Models"
check_list = ["yasuo.fbx", "leesin.fbx", "zed.fbx", "turret_blue.fbx", "turret_red.fbx", "nexus_blue.fbx", "inhibitor_blue.fbx"]

for fname in check_list:
    fp = os.path.join(models_dir, fname)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fp)
    print(f"\n=== {fname} ===")
    for obj in bpy.data.objects:
        if obj.type == 'MESH':
            mats = [m.name if m else "None" for m in obj.data.materials]
            # count polys per mat index
            counts = {}
            for p in obj.data.polygons:
                counts[p.material_index] = counts.get(p.material_index, 0) + 1
            print(f"  Mesh '{obj.name}': verts={len(obj.data.vertices)}, polys={len(obj.data.polygons)}, mat_slots={len(mats)} {mats}, poly_dist={counts}")
