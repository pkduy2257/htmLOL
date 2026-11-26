import bpy
import mathutils
import os

bpy.ops.wm.read_factory_settings(use_empty=True)

obj_path = r"D:\github-code\game test\SummonersRift\SummonersRift\SummonersRift.obj"
bpy.ops.wm.obj_import(filepath=obj_path)

mesh_obj = bpy.data.objects[0]
print(f"Loaded mesh: {mesh_obj.name}, vertices: {len(mesh_obj.data.vertices)}")

# Let's inspect materials to find turret or lane materials
turret_mats = []
for i, m in enumerate(mesh_obj.data.materials):
    name = m.name.lower()
    # Find materials related to turret, platform, lane, etc.
    turret_mats.append((i, m.name))

print(f"Total materials: {len(turret_mats)}")

# Let's inspect the bounding box of vertices belonging to each material!
import collections
mat_vert_coords = collections.defaultdict(list)

# We can sample polygons
for p in mesh_obj.data.polygons:
    mat_idx = p.material_index
    for v_idx in p.vertices:
        # sample some vertices
        mat_vert_coords[mat_idx].append(mesh_obj.data.vertices[v_idx].co)

print(f"Polygons mapped to materials.")
for mat_idx, coords in sorted(mat_vert_coords.items(), key=lambda x: len(x[1]), reverse=True)[:25]:
    mat_name = mesh_obj.data.materials[mat_idx].name
    xs = [c.x for c in coords]
    ys = [c.y for c in coords]
    zs = [c.z for c in coords]
    print(f"Mat {mat_idx:3d} ({mat_name:30s}): {len(coords):6d} verts | X=[{min(xs):.1f}, {max(xs):.1f}], Y=[{min(ys):.1f}, {max(ys):.1f}], Z=[{min(zs):.1f}, {max(zs):.1f}]")
