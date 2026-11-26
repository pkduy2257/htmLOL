import bpy
import mathutils

bpy.ops.wm.read_factory_settings(use_empty=True)
obj_path = r"D:\github-code\game test\game model\map11\mid\mid.obj"
bpy.ops.wm.obj_import(filepath=obj_path, forward_axis='Y', up_axis='Z')

print("=== Objects covering center X=80, Z=70 ===")
for obj in bpy.data.objects:
    if obj.type != 'MESH': continue
    bb = [obj.matrix_world @ mathutils.Vector(b) for b in obj.bound_box]
    minx = min(v.x for v in bb); maxx = max(v.x for v in bb)
    miny = min(v.y for v in bb); maxy = max(v.y for v in bb)
    minz = min(v.z for v in bb); maxz = max(v.z for v in bb)
    if minx <= 80 <= maxx and minz <= 70 <= maxz:
        mats = []
        for m in obj.data.materials:
            if not m: continue
            img_name = "NO_IMG"
            if m.use_nodes:
                for n in m.node_tree.nodes:
                    if n.type == 'TEX_IMAGE' and n.image:
                        img_name = f"{n.image.name}({n.image.size[0]}x{n.image.size[1]})"
            mats.append(f"{m.name}:{img_name}")
        print(f"  {obj.name:12s} X=[{minx:6.1f},{maxx:6.1f}] Y=[{miny:6.1f},{maxy:6.1f}] Z=[{minz:6.1f},{maxz:6.1f}] mats={mats}")

# Also check how many materials failed to load image in Blender!
no_img_mats = []
zero_size_mats = []
for m in bpy.data.materials:
    found = None
    if m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image:
                found = n.image
    if found is None:
        no_img_mats.append(m.name)
    elif found.size[0] == 0:
        zero_size_mats.append((m.name, found.filepath))

print(f"\nTotal materials: {len(bpy.data.materials)}, no_img: {len(no_img_mats)} {no_img_mats}, zero_size: {len(zero_size_mats)} {zero_size_mats[:10]}")
