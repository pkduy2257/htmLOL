import os, sys, struct
sys.path.insert(0, r"d:\github-code\game test\tools\lolextract")
import mapgeo, materials, wadhash
from PIL import Image
import numpy as np

MAPGEO = r"D:\github-code\game test\game model\map11\base_srx.mapgeo"
MATBIN = r"D:\github-code\game test\game model\map11\base_srx.materials.bin"
TEX_DIR = r"D:\github-code\game test\game model\map11\mid\tex"

geo = mapgeo.read(MAPGEO)
objs = materials.objects(MATBIN)

# Check ALL meshes in mapgeo whose bbox overlaps MidLane center (7400, 7450)
print("=== ALL meshes overlapping MidLane center (7400, 7450) across ALL visibility flags ===")
for mi, m in enumerate(geo['meshes']):
    b = m['bbox']
    if b[0] <= 7500 <= b[3] and b[2] <= 7500 <= b[5]:
        mats = [(s['material'], s['count']//3) for s in m['submeshes']]
        print(f"Mesh {mi:3d} vis={m['visibility']:3d} bbox=({b[0]:.0f},{b[1]:.0f},{b[2]:.0f})->({b[3]:.0f},{b[4]:.0f},{b[5]:.0f}) mats={mats}")

# Also inspect the actual extracted PNGs for Ground_C3 and Ground_D4
mtl_path = r"D:\github-code\game test\game model\map11\mid\mid.mtl"
# Rebuild the exact sorted needed map from export_map.py to find mXXX.png
needed = {}
for m in geo['meshes']:
    if not (m['visibility'] & 1):
        continue
    for s in m['submeshes']:
        block = objs.get(materials.fnv1a(s['material']))
        if not block: continue
        i = block.find(b'DiffuseTexture')
        if i < 0: continue
        j = i + len(b'DiffuseTexture')
        typ = block[j + 4]
        if typ == 0x12: h = struct.unpack_from('<Q', block, j + 5)[0]
        elif typ == 0x10:
            n = struct.unpack_from('<H', block, j + 5)[0]
            h = wadhash.xxh64(block[j + 7:j + 7 + n].decode('latin1'))
        else: continue
        needed[s['material']] = h

print("\n=== Checking PNG pixel stats for Ground_C3, DragonPit, Ocean ===")
for k, (name, h) in enumerate(sorted(needed.items())):
    if any(w in name for w in ['C3_MidLane', 'DragonPit', 'Baron', 'FaeLights']):
        png = os.path.join(TEX_DIR, f"m{k:03d}.png")
        if os.path.exists(png):
            im = Image.open(png).convert('RGBA')
            arr = np.array(im)
            print(f"m{k:03d}.png ({name}): size={im.size}, RGB mean={arr[:,:,:3].mean(axis=(0,1)).round(1)}, RGB std={arr[:,:,:3].std(axis=(0,1)).round(1)}, Alpha min/max={arr[:,:,3].min()}/{arr[:,:,3].max()}")
        else:
            print(f"m{k:03d}.png ({name}): NOT FOUND")
