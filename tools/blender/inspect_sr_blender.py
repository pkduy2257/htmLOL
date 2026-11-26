import bpy
import mathutils
import os

bpy.ops.wm.read_factory_settings(use_empty=True)

obj_path = r"D:\github-code\game test\SummonersRift\SummonersRift\SummonersRift.obj"
print(f"Loading OBJ into Blender: {obj_path}...")
bpy.ops.wm.obj_import(filepath=obj_path)

print(f"Imported objects count: {len(bpy.data.objects)}")
for obj in bpy.data.objects[:20]:
    print(f"  Object: {obj.name}, type={obj.type}, verts={len(obj.data.vertices) if obj.type == 'MESH' else 0}")

# Check bounding box in Blender
min_coord = [float('inf')]*3
max_coord = [float('-inf')]*3
total_verts = 0
for obj in bpy.data.objects:
    if obj.type == 'MESH':
        total_verts += len(obj.data.vertices)
        for b in obj.bound_box:
            world_b = obj.matrix_world @ mathutils.Vector(b)
            for i in range(3):
                min_coord[i] = min(min_coord[i], world_b[i])
                max_coord[i] = max(max_coord[i], world_b[i])

print(f"Total Mesh Vertices: {total_verts}")
print(f"Blender World Bounds: X=[{min_coord[0]:.1f}, {max_coord[0]:.1f}], Y=[{min_coord[1]:.1f}, {max_coord[1]:.1f}], Z=[{min_coord[2]:.1f}, {max_coord[2]:.1f}]")
