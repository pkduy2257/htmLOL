import os

obj_path = r"D:\github-code\game test\SummonersRift\SummonersRift\SummonersRift.obj"
mtl_path = r"D:\github-code\game test\SummonersRift\SummonersRift\SummonersRift.mtl"

print(f"OBJ size: {os.path.getsize(obj_path)} bytes")
print(f"MTL size: {os.path.getsize(mtl_path)} bytes")

min_x = min_y = min_z = float('inf')
max_x = max_y = max_z = float('-inf')

v_count = 0
f_count = 0
usemtl_set = set()
objects = set()

with open(obj_path, "r", encoding="utf-8", errors="ignore") as f:
    for line in f:
        if line.startswith("v "):
            parts = line.strip().split()
            x, y, z = float(parts[1]), float(parts[2]), float(parts[3])
            min_x = min(min_x, x); max_x = max(max_x, x)
            min_y = min(min_y, y); max_y = max(max_y, y)
            min_z = min(min_z, z); max_z = max(max_z, z)
            v_count += 1
        elif line.startswith("f "):
            f_count += 1
        elif line.startswith("usemtl "):
            usemtl_set.add(line.strip().split()[1])
        elif line.startswith("o ") or line.startswith("g "):
            objects.add(line.strip())

print(f"Vertices: {v_count}, Faces: {f_count}")
print(f"Bounding Box:")
print(f"  X: [{min_x:.2f}, {max_x:.2f}] (width: {max_x - min_x:.2f})")
print(f"  Y: [{min_y:.2f}, {max_y:.2f}] (height: {max_y - min_y:.2f})")
print(f"  Z: [{min_z:.2f}, {max_z:.2f}] (depth: {max_z - min_z:.2f})")
print(f"Materials used in OBJ: {len(usemtl_set)}")
print(f"Objects/Groups in OBJ: {len(objects)}")
