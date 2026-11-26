import os, sys, math
sys.path.insert(0, r"d:\github-code\game test\tools\lolextract")
import mapgeo

MAPGEO = r"D:\github-code\game test\game model\map11\base_srx.mapgeo"
geo = mapgeo.read(MAPGEO)

m = geo['meshes'][128]
pos, uv, _, _, idx = mapgeo.mesh_geometry(geo, m)
print(f"Plinths Mesh 128: verts={len(pos)}, tris={len(idx)//3}")

# Find connected components of Plinths mesh! Each component is one turret/inhibitor/nexus hole!
n = len(pos)
adj = [[] for _ in range(n)]
for t in range(0, len(idx), 3):
    a, b, c = idx[t], idx[t+1], idx[t+2]
    adj[a].extend([b, c])
    adj[b].extend([a, c])
    adj[c].extend([a, b])

# Also group vertices that are very close (within 50 units) in case plinth has sub-parts
visited = [False] * n
comps = []
for i in range(n):
    if visited[i]: continue
    stack = [i]
    visited[i] = True
    pts = []
    while stack:
        u = stack.pop()
        pts.append(pos[u])
        for v in adj[u]:
            if not visited[v]:
                visited[v] = True
                stack.append(v)
    cx = sum(p[0] for p in pts) / len(pts)
    cy = sum(p[1] for p in pts) / len(pts)
    cz = sum(p[2] for p in pts) / len(pts)
    rx = max(p[0] for p in pts) - min(p[0] for p in pts)
    rz = max(p[2] for p in pts) - min(p[2] for p in pts)
    comps.append((cx, cy, cz, rx, rz, len(pts)))

# Merge nearby components within 400 units (each plinth has a rim + inner ring)
clusters = []
for c in comps:
    merged = False
    for cl in clusters:
        if math.hypot(c[0] - cl[0], c[2] - cl[2]) < 450:
            w1, w2 = cl[5], c[5]
            cl[0] = (cl[0]*w1 + c[0]*w2) / (w1+w2)
            cl[1] = (cl[1]*w1 + c[1]*w2) / (w1+w2)
            cl[2] = (cl[2]*w1 + c[2]*w2) / (w1+w2)
            cl[3] = max(cl[3], c[3])
            cl[4] = max(cl[4], c[4])
            cl[5] += w2
            merged = True
            break
    if not merged:
        clusters.append(list(c))

clusters.sort(key=lambda c: c[0] + c[2])
print(f"\nFound {len(clusters)} Plinth (Hole) clusters on Summoner's Rift:")
for i, (cx, cy, cz, rx, rz, cnt) in enumerate(clusters):
    # Check if near mid diagonal (|x - z| < 1800)
    near_mid = "MID" if abs(cx - cz) < 1800 else ("TOP" if cz > cx else "BOT")
    print(f"  #{i:2d} [{near_mid}] Riot=({cx:8.1f}, y={cy:6.1f}, {cz:8.1f}) size=({rx:5.0f}x{rz:5.0f}) verts={cnt}")
