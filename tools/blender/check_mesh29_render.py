import bpy
import math
from mathutils import Matrix, Vector

bpy.ops.wm.read_factory_settings(use_empty=True)
obj_path = r"D:\github-code\game test\game model\map11\mid\mid.obj"
bpy.ops.wm.obj_import(filepath=obj_path, forward_axis='Y', up_axis='Z')

# Inspect mesh29 polygons, UVs, and material
obj = bpy.data.objects['mesh29']
me = obj.data
print("mesh29 material slots:", [m.name for m in me.materials])
uv_layer = me.uv_layers.active.data if me.uv_layers.active else None
if uv_layer:
    us = [uv_layer[i].uv.x for i in range(len(uv_layer))]
    vs = [uv_layer[i].uv.y for i in range(len(uv_layer))]
    print(f"mesh29 UV range: U=[{min(us):.3f}, {max(us):.3f}] V=[{min(vs):.3f}, {max(vs):.3f}]")
else:
    print("mesh29 HAS NO UV LAYER!")

# Check normals in Y (up in world space since forward_axis='Y', up_axis='Z' imported Y as Y? Wait!)
# Let's check world-space vertex positions and polygon normals!
p0 = me.polygons[0]
v0 = obj.matrix_world @ me.vertices[p0.vertices[0]].co
v1 = obj.matrix_world @ me.vertices[p0.vertices[1]].co
v2 = obj.matrix_world @ me.vertices[p0.vertices[2]].co
n_world = (v1 - v0).cross(v2 - v0).normalized()
print(f"mesh29 world sample v0={v0}, normal={n_world}")

# Check ALL meshes that are Ground_*!
print("\n=== Checking all Ground meshes (X/Y/Z in world space) ===")
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    if any(m and m.name in ['m132', 'm055', 'm056', 'm043', 'none'] for m in o.data.materials):
        bb = [o.matrix_world @ Vector(b) for b in o.bound_box]
        minx = min(v.x for v in bb); maxx = max(v.x for v in bb)
        miny = min(v.y for v in bb); maxy = max(v.y for v in bb)
        minz = min(v.z for v in bb); maxz = max(v.z for v in bb)
        print(f"  {o.name:10s} mats={[m.name for m in o.data.materials]} X=[{minx:6.1f},{maxx:6.1f}] Y=[{miny:6.1f},{maxy:6.1f}] Z=[{minz:6.1f},{maxz:6.1f}]")
