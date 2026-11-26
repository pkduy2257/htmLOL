import os
import bpy
import mathutils

models_dir = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Models"
files = ["leesin.fbx", "turret_blue.fbx", "nexus_blue.fbx", "inhibitor_blue.fbx", "turretrubble_blue.fbx"]

for f in files:
    path = os.path.join(models_dir, f)
    if not os.path.exists(path):
        print("Missing:", f)
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    
    # Calculate bounding box
    min_co = [float('inf')]*3
    max_co = [float('-inf')]*3
    for obj in bpy.data.objects:
        if obj.type == 'MESH':
            for corner in obj.bound_box:
                w_co = obj.matrix_world @ mathutils.Vector(corner)
                for i in range(3):
                    min_co[i] = min(min_co[i], w_co[i])
                    max_co[i] = max(max_co[i], w_co[i])
    
    size = [max_co[i] - min_co[i] for i in range(3)]
    print(f"[{f}] Size (X, Y, Z): {size[0]:.2f}m x {size[1]:.2f}m x {size[2]:.2f}m, Actions: {[a.name for a in bpy.data.actions]}")
