import bpy
import mathutils

bpy.ops.wm.read_factory_settings(use_empty=True)

obj_path = r"D:\github-code\game test\SummonersRift\SummonersRift\SummonersRift.obj"
bpy.ops.wm.obj_import(filepath=obj_path)

mesh_obj = bpy.data.objects[0]

# Search for vertices near the expected turret positions
# Riot game coordinates:
# Origin (0,0) is at bottom-left (near blue nexus).
# Center of map is ~ (7500, 7500).
# Top-right (red nexus) is ~ (15000, 15000).
# Let's check how OBJ coordinates map to Riot coordinates!
# Notice: In Blender, X=[-30748, 13334], Y=[-33164, 1078], Z=[-11754, 1341]
# Let's see vertices with material names containing 'base', 'midlane', 'ftc', 'grnd', 'turret'

import os
mtl_path = r"D:\github-code\game test\SummonersRift\SummonersRift\SummonersRift.mtl"
mat_names = [m.name for m in mesh_obj.data.materials]

# Find materials that use midlane or base textures
mat_to_tex = {}
curr_mat = None
with open(mtl_path, "r", encoding="utf-8", errors="ignore") as f:
    for line in f:
        line = line.strip()
        if line.startswith("newmtl "):
            curr_mat = line.split()[1]
        elif line.startswith("map_Kd ") and curr_mat:
            mat_to_tex[curr_mat] = os.path.basename(line[7:].strip())

print(f"Checking midlane and platform materials:")
for idx, m in enumerate(mesh_obj.data.materials):
    tex = mat_to_tex.get(m.name, "").lower()
    if any(k in tex for k in ['midlane', 'chaos_platform', 'pally_platform', 'south_platform', 'poi']):
        # calculate center of this material's polygons
        verts = []
        for p in mesh_obj.data.polygons:
            if p.material_index == idx:
                for v in p.vertices:
                    verts.append(mesh_obj.data.vertices[v].co)
        if verts:
            avg_x = sum(v.x for v in verts) / len(verts)
            avg_y = sum(v.y for v in verts) / len(verts)
            avg_z = sum(v.z for v in verts) / len(verts)
            print(f"  Mat {idx:3d} ({m.name:25s}) tex={tex:30s} | center=({avg_x:8.1f}, {avg_y:8.1f}, {avg_z:8.1f}) count={len(verts)}")
