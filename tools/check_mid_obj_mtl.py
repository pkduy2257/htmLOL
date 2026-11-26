import os

mtl_path = r"D:\github-code\game test\game model\map11\mid\mid.mtl"
obj_path = r"D:\github-code\game test\game model\map11\mid\mid.obj"

with open(mtl_path) as f:
    mtl = f.read()
print("Is m132 in mid.mtl?", "m132" in mtl)
print("Total newmtl:", mtl.count("newmtl "))

# Check which mesh in mid.obj uses none or m132
with open(obj_path) as f:
    cur_o = None
    none_objs = []
    m132_objs = []
    for line in f:
        if line.startswith("o "):
            cur_o = line.strip()
        elif line.startswith("usemtl none"):
            none_objs.append(cur_o)
        elif line.startswith("usemtl m132"):
            m132_objs.append(cur_o)

print("Objects using none:", len(none_objs), none_objs[:15])
print("Objects using m132:", m132_objs)
