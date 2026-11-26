import os, sys, re
sys.path.insert(0, r"d:\github-code\game test\tools\lolextract")
import mapgeo

MAPGEO = r"D:\github-code\game test\game model\map11\base_srx.mapgeo"
geo = mapgeo.read(MAPGEO)

# List all Ground_* meshes across ALL visibility flags to see complete 5x5 grid (A1..E5)!
print("=== ALL Ground_ meshes across ALL visibility flags ===")
grounds = []
for mi, m in enumerate(geo['meshes']):
    mats = [s['material'].split('/')[-1] for s in m['submeshes']]
    if any('Ground_' in x for x in mats):
        b = m['bbox']
        grounds.append((mats[0], m['visibility'], mi, b))

for name, vis, mi, b in sorted(grounds):
    print(f"  {name:42s} vis={vis:3d} mesh={mi:3d} X=[{b[0]:6.0f},{b[3]:6.0f}] Z=[{b[2]:6.0f},{b[5]:6.0f}] Y=[{b[1]:5.0f},{b[4]:5.0f}]")
