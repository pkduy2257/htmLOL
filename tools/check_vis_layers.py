import os, sys
sys.path.insert(0, r"d:\github-code\game test\tools\lolextract")
import mapgeo

MAPGEO = r"D:\github-code\game test\game model\map11\base_srx.mapgeo"
geo = mapgeo.read(MAPGEO)

print("=== All meshes with vis == 255 or vis == 127 or vis == 253 or vis == 125 (multi-layer) ===")
for mi, m in enumerate(geo['meshes']):
    v = m['visibility']
    if (v & 1) and v != 1:
        mats = [s['material'].split('/')[-1] for s in m['submeshes']]
        b = m['bbox']
        print(f"Mesh {mi:3d} vis={v:3d} bbox=({b[0]:6.0f},{b[1]:5.0f},{b[2]:6.0f})->({b[3]:6.0f},{b[4]:5.0f},{b[5]:6.0f}) mats={mats}")
