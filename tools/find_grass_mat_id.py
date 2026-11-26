import os, sys
sys.path.insert(0, r"d:\github-code\game test\tools\lolextract")
import mapgeo, materials, wadhash

MAPGEO = r"D:\github-code\game test\game model\map11\base_srx.mapgeo"
MATBIN = r"D:\github-code\game test\game model\map11\base_srx.materials.bin"
geo = mapgeo.read(MAPGEO)
objs = materials.objects(MATBIN)

# Same filter as build_clean_map.py
import re
EXCLUDE_RE = re.compile(
    r'FaeLights|Sodapop|Ocean_Puddle|DragonPit_Ocean|Baron_Tunnel|Baron_Upgraded|Baron_Walled|Earth_Order_Gromp|Earth_Chaos_Gromp|Order_Gromp_Earth|Chaos_Gromp_Earth|HoL_Tristana|HoL_Kaisa|HOL2026',
    re.I
)
needed = set()
for m in geo['meshes']:
    vis = m['visibility']
    mats = [s['material'] for s in m['submeshes']]
    if any(EXCLUDE_RE.search(x) for x in mats): continue
    if vis == 1 or ((vis & 1) and any(('VertexDeform_inst' in x or 'Plinths_A_MAT' in x) for x in mats)):
        for x in mats:
            if objs.get(materials.fnv1a(x)) and b'DiffuseTexture' in objs[materials.fnv1a(x)]:
                needed.add(x)

for k, name in enumerate(sorted(needed)):
    if 'VertexDeform' in name or 'Grass' in name or 'Bush' in name or 'Brush' in name:
        print(f"Grass material: m{k:03d} -> {name}")
