import bpy
import os

bpy.ops.wm.read_factory_settings(use_empty=True)
obj_path = r"D:\github-code\game test\game model\map11\mid\mid.obj"
bpy.ops.wm.obj_import(filepath=obj_path, forward_axis='Y', up_axis='Z')

for name in ['mesh29', 'mesh189']:
    obj = bpy.data.objects.get(name)
    if not obj:
        print(f"{name} NOT FOUND")
        continue
    me = obj.data
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zs = [v.co.z for v in me.vertices]
    mats = [m.name if m else None for m in me.materials]
    print(f"{name}: verts={len(me.vertices)}, polys={len(me.polygons)}, mats={mats}")
    print(f"  X=[{min(xs):.2f}, {max(xs):.2f}] Y=[{min(ys):.2f}, {max(ys):.2f}] Z=[{min(zs):.2f}, {max(zs):.2f}]")
    if me.polygons:
        nz = [p.normal.z for p in me.polygons]
        print(f"  Normal Z min={min(nz):.3f}, max={max(nz):.3f}")

# Check ALL objects whose center is near (80, 80) in world space
print("\n=== Objects covering center (75..85, 75..85) ===")
for obj in bpy.data.objects:
    if obj.type != 'MESH': continue
    bb = [obj.matrix_world @ __import__('mathutils').Vector(b) for b in obj.bound_box]
    minx = min(v.x for v in bb); maxx = max(v.x for v in bb)
    miny = min(v.y for v in bb); maxy = max(v.y for v in bb)
    minz = min(v.z for v in bb); maxz = max(v.z for v in bb)
    if minx <= 82 <= maxx and miny <= 78 <= maxy:
        mats = [m.name if m else None for m in obj.data.materials]
        print(f"  {obj.name:12s} X=[{minx:6.1f},{maxx:6.1f}] Y=[{miny:6.1f},{maxy:6.1f}] Z=[{minz:6.1f},{maxz:6.1f}] mats={mats}")
