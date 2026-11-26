import os
import re

mtl_path = r"D:\github-code\game test\SummonersRift\SummonersRift\SummonersRift.mtl"
tex_dir = r"D:\github-code\game test\SummonersRift\SummonersRift\Textures"

mat_to_tex = {}
curr_mat = None

with open(mtl_path, "r", encoding="utf-8", errors="ignore") as f:
    for line in f:
        line = line.strip()
        if line.startswith("newmtl "):
            curr_mat = line.split()[1]
        elif line.startswith("map_Kd ") and curr_mat:
            tex_path = line[7:].strip()
            tex_name = os.path.basename(tex_path)
            mat_to_tex[curr_mat] = tex_name

print(f"Total materials with texture: {len(mat_to_tex)}")
unique_textures = set(mat_to_tex.values())
print(f"Total unique texture names: {len(unique_textures)}")

# Check how many textures actually exist in tex_dir
existing = 0
missing = []
for t in unique_textures:
    # check exact name or with 2x_ prefix
    p1 = os.path.join(tex_dir, t)
    p2 = os.path.join(tex_dir, "2x_" + t)
    if os.path.exists(p1) or os.path.exists(p2):
        existing += 1
    else:
        missing.append(t)

print(f"Existing textures in Textures folder: {existing}/{len(unique_textures)}")
if missing:
    print(f"Missing sample: {missing[:10]}")
