import os, sys
sys.path.insert(0, r"d:\github-code\game test\tools\lolextract")
import mapgeo

MAPGEO = r"D:\github-code\game test\game model\map11\base_srx.mapgeo"
geo = mapgeo.read(MAPGEO)

for mi in [124, 121, 128]:
    m = geo['meshes'][mi]
    pos, uv, _, _, idx = mapgeo.mesh_geometry(geo, m)
    print(f"Mesh {mi}: vis={m['visibility']} pos={len(pos) if pos else None} uv={len(uv) if uv else None} idx={len(idx) if idx else None} subs={m['submeshes']}")

print("\n=== ALL meshes with pos=None or uv=None among vis&1 ===")
skipped = []
for mi, m in enumerate(geo['meshes']):
    if not (m['visibility'] & 1):
        continue
    pos, uv, _, _, idx = mapgeo.mesh_geometry(geo, m)
    if pos is None or uv is None:
        skipped.append((mi, m['visibility'], [s['material'] for s in m['submeshes']], m['bbox']))
print(f"Skipped count: {len(skipped)}")
for item in skipped[:30]:
    print(" ", item)
