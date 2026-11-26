"""
Extracts elevated 3D environment geometry (walls, pine trees, stone braziers, base gates,
river cliffs, arches) along the Summoner's Rift Mid Lane & Bases directly from Riot's
aligned 45-degree clean45.obj into a compact single-draw-call Unity binary mesh + 2048x2048 atlas.

Clean-up rules:
  - True transparent atlas background (0,0,0,0) so foliage/flowers/pine silhouettes cut cleanly via alpha cutoff
  - Per-triangle unified UV wrapping (prevents dark stretched streaks across tile edges)
  - Excludes stray socket geometry around Mid Inhibitors & Nexuses (prevents dark spikes near structures)
  - Reports exact 3D stone bowl top height (max_y) at all 6 brazier coordinates for pixel-accurate flames
"""
import math
import os
import struct
from collections import defaultdict
from PIL import Image

OBJ_PATH = r"D:\github-code\game test\game model\map11\clean45\clean45.obj"
TEX_DIR = r"D:\github-code\game test\game model\map11\clean45\tex"
OUT_DIR = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Map3D"

ORIGIN_X = 590.71 / 20.0
SIN56 = math.sin(math.radians(56.0))
ORIGIN_Z = (2369.0 - 2028.8) / (20.0 * SIN56)
INV_SQRT2 = math.sqrt(0.5)
MID_CENTER = (7400.72, 7453.62)

SKIP_MATS = {"m115"}


def riot_to_world(rx, rz):
    dx, dz = rx - MID_CENTER[0], rz - MID_CENTER[1]
    along = (dx * INV_SQRT2 + dz * INV_SQRT2) / 100.0 + 72.0
    side = (-dx * INV_SQRT2 + dz * INV_SQRT2) / 100.0
    wx = ORIGIN_X + along * INV_SQRT2 - side * INV_SQRT2
    wz = ORIGIN_Z + along * INV_SQRT2 + side * INV_SQRT2
    return wx, wz


# Exclude socket rims around live 3D structures so no stray dark shards poke out around Inhibitors/Nexuses/Turrets
EXCLUSION_ZONES = [
    (*riot_to_world(1562.0, 1662.0), 7.2),   # Blue Nexus
    (*riot_to_world(13177.0, 13207.0), 7.2), # Red Nexus
    (*riot_to_world(3203.0, 3208.0), 5.6),   # Blue Mid Inhib
    (*riot_to_world(11598.0, 11667.0), 5.6), # Red Mid Inhib
    (*riot_to_world(1171.0, 3571.0), 5.2),   # Blue Top Inhib
    (*riot_to_world(3452.0, 1236.0), 5.2),   # Blue Bot Inhib
    (*riot_to_world(11261.0, 13676.0), 5.2), # Red Top Inhib
    (*riot_to_world(13604.0, 11316.0), 5.2), # Red Bot Inhib
]

BRAZIER_PROBES = [
    ("MidTop", 1600.0 / 20.0, (2369.0 - 1042.0) / (20.0 * SIN56)),
    ("MidBot", 1635.0 / 20.0, (2369.0 - 1348.0) / (20.0 * SIN56)),
    ("BlueGate1", *riot_to_world(4400.0, 3450.0)),
    ("BlueGate2", *riot_to_world(3500.0, 4350.0)),
    ("RedGate1", *riot_to_world(10400.0, 11400.0)),
    ("RedGate2", *riot_to_world(11350.0, 10450.0)),
]


def in_exclusion(cx, cz):
    for ex, ez, r in EXCLUSION_ZONES:
        if (cx - ex) ** 2 + (cz - ez) ** 2 <= r * r:
            return True
    return False


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    verts = []
    uvs = []
    faces_by_mat = defaultdict(list)
    cur_mat = ""
    brazier_heights = {name: 0.75 for name, _, _ in BRAZIER_PROBES}

    print("Reading clean45.obj...")
    with open(OBJ_PATH, "r", encoding="utf-8", errors="ignore") as f:
        for line in f:
            if line.startswith("v "):
                p = line.split()
                verts.append((float(p[1]), float(p[2]), float(p[3])))
            elif line.startswith("vt "):
                p = line.split()
                uvs.append((float(p[1]), float(p[2])))
            elif line.startswith("usemtl "):
                cur_mat = line.split()[1].strip()
            elif line.startswith("f "):
                if cur_mat in SKIP_MATS or not cur_mat:
                    continue
                parts = line.split()[1:]
                if len(parts) < 3:
                    continue
                tri = []
                for tok in parts[:3]:
                    sp = tok.split("/")
                    vi = int(sp[0]) - 1
                    ti = int(sp[1]) - 1 if len(sp) > 1 and sp[1] else vi
                    tri.append((vi, ti))
                p0, p1, p2 = verts[tri[0][0]], verts[tri[1][0]], verts[tri[2][0]]
                max_y = max(p0[1], p1[1], p2[1])
                min_y = min(p0[1], p1[1], p2[1])
                if max_y < 0.45 or min_y > 14.0 or max_y > 16.0:
                    continue
                # Skip degenerate huge spanning triangles (e.g. skybox / outer void skirt shards)
                span_x = max(p0[0], p1[0], p2[0]) - min(p0[0], p1[0], p2[0])
                span_z = max(p0[2], p1[2], p2[2]) - min(p0[2], p1[2], p2[2])
                if span_x > 12.0 or span_z > 12.0:
                    continue

                cx = (p0[0] + p1[0] + p2[0]) / 3.0
                cz = (p0[2] + p1[2] + p2[2]) / 3.0
                if in_exclusion(cx, cz):
                    continue

                dx = cx - ORIGIN_X
                dz = cz - ORIGIN_Z
                along = (dx + dz) * INV_SQRT2
                side = (-dx + dz) * INV_SQRT2
                if -8.0 <= along <= 152.0 and abs(side) <= 27.0:
                    if abs(side) < 6.2 and 18.0 < along < 126.0 and max_y < 0.85:
                        continue
                    faces_by_mat[cur_mat].append(tri)
                    for bname, bx, bz in BRAZIER_PROBES:
                        if (cx - bx) ** 2 + (cz - bz) ** 2 <= 2.4 * 2.4 and max_y < 5.0:
                            if max_y > brazier_heights[bname]:
                                brazier_heights[bname] = max_y

    print("=== Exact 3D Stone Brazier Top Heights (meters) ===")
    for bname, bx, bz in BRAZIER_PROBES:
        print(f"  {bname:10s}: pos=({bx:.2f}, {brazier_heights[bname]:.2f}, {bz:.2f})")

    used_mats = []
    for m, flist in sorted(faces_by_mat.items(), key=lambda kv: -len(kv[1])):
        if len(flist) < 8:
            continue
        tp = os.path.join(TEX_DIR, m + ".png")
        if os.path.exists(tp):
            used_mats.append(m)
    used_mats = used_mats[:64]

    # Build 2048x2048 RGBA texture atlas with TRUE TRANSPARENT BACKGROUND (0,0,0,0) so foliage alpha-cutout is spotless!
    grid = 8
    tile = 256
    atlas_size = grid * tile
    atlas = Image.new("RGBA", (atlas_size, atlas_size), (0, 0, 0, 0))
    mat_tile = {}
    for idx, m in enumerate(used_mats):
        im = Image.open(os.path.join(TEX_DIR, m + ".png")).convert("RGBA")
        inner = im.resize((tile - 4, tile - 4), Image.LANCZOS)
        padded = Image.new("RGBA", (tile, tile), (0, 0, 0, 0))
        padded.paste(inner, (2, 2))
        padded.paste(inner.crop((0, 0, tile - 4, 1)).resize((tile - 4, 2)), (2, 0))
        padded.paste(inner.crop((0, tile - 5, tile - 4, tile - 4)).resize((tile - 4, 2)), (2, tile - 2))
        padded.paste(padded.crop((2, 0, 3, tile)).resize((2, tile)), (0, 0))
        padded.paste(padded.crop((tile - 3, 0, tile - 2, tile)).resize((2, tile)), (tile - 2, 0))

        gx = idx % grid
        gy = idx // grid
        atlas.paste(padded, (gx * tile, gy * tile))
        u0 = (gx * tile + 2.5) / atlas_size
        u1 = ((gx + 1) * tile - 2.5) / atlas_size
        v1 = 1.0 - (gy * tile + 2.5) / atlas_size
        v0 = 1.0 - ((gy + 1) * tile - 2.5) / atlas_size
        mat_tile[m] = (u0, v0, u1, v1)

    atlas_path = os.path.join(OUT_DIR, "sr_mid_atlas.bytes")
    atlas.save(atlas_path, format="PNG", optimize=True)

    out_verts = []
    out_uvs = []
    out_tris = []
    vmap = {}

    up_dot_normal = 0.0
    for m in used_mats:
        for tri in faces_by_mat[m]:
            p0, p1, p2 = verts[tri[0][0]], verts[tri[1][0]], verts[tri[2][0]]
            e1 = (p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2])
            e2 = (p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2])
            up_dot_normal += e1[2] * e2[0] - e1[0] * e2[2]

    flip_winding = up_dot_normal < 0.0
    skipped_uv = 0

    for m in used_mats:
        u0, v0, u1, v1 = mat_tile[m]
        du, dv = u1 - u0, v1 - v0
        for tri in faces_by_mat[m]:
            raw_uvs = [uvs[ti] if ti < len(uvs) else (0.5, 0.5) for _, ti in tri]
            us = [p[0] for p in raw_uvs]
            vs = [p[1] for p in raw_uvs]
            # Per-triangle unified floor shift prevents seam-stretching dark streaks!
            base_u = math.floor(min(us))
            base_v = math.floor(min(vs))
            if (max(us) - min(us)) > 1.08 or (max(vs) - min(vs)) > 1.08:
                skipped_uv += 1
                continue

            t_idx = []
            for k, (vi, ti) in enumerate(tri):
                wu = max(0.0, min(1.0, us[k] - base_u))
                wv = max(0.0, min(1.0, vs[k] - base_v))
                # Quantize UV slightly in dedup key so shared vertices merge cleanly
                key = (m, vi, round(wu * 2048), round(wv * 2048))
                nv = vmap.get(key)
                if nv is None:
                    nv = len(out_verts)
                    vmap[key] = nv
                    out_verts.append(verts[vi])
                    out_uvs.append((u0 + wu * du, v0 + wv * dv))
                t_idx.append(nv)
            if flip_winding:
                out_tris.append((t_idx[0], t_idx[2], t_idx[1]))
            else:
                out_tris.append((t_idx[0], t_idx[1], t_idx[2]))

    nx = [0.0] * len(out_verts)
    ny = [0.0] * len(out_verts)
    nz = [0.0] * len(out_verts)
    for a, b, c in out_tris:
        p0, p1, p2 = out_verts[a], out_verts[b], out_verts[c]
        e1x, e1y, e1z = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        e2x, e2y, e2z = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
        fx = e1y * e2z - e1z * e2y
        fy = e1z * e2x - e1x * e2z
        fz = e1x * e2y - e1y * e2x
        for k in (a, b, c):
            nx[k] += fx
            ny[k] += fy
            nz[k] += fz

    bin_path = os.path.join(OUT_DIR, "sr_mid_props.bytes")
    with open(bin_path, "wb") as bf:
        bf.write(struct.pack("<4sII", b"SR3D", len(out_verts), len(out_tris) * 3))
        for i in range(len(out_verts)):
            vx, vy, vz = out_verts[i]
            x, y, z = nx[i], ny[i], nz[i]
            ln = math.sqrt(x * x + y * y + z * z)
            if ln > 1e-6:
                x /= ln; y /= ln; z /= ln
            else:
                x, y, z = 0.0, 1.0, 0.0
            u, v = out_uvs[i]
            bf.write(struct.pack("<8f", vx, vy, vz, x, y, z, u, v))
        for a, b, c in out_tris:
            bf.write(struct.pack("<3I", a, b, c))

    print(f"Exported clean sr_mid_props.bytes: {len(out_verts)} verts, {len(out_tris)} tris (skipped {skipped_uv} wrapped tris), {os.path.getsize(bin_path)/(1024*1024):.2f} MB")
    print(f"Exported transparent sr_mid_atlas.bytes: {len(used_mats)} materials, {os.path.getsize(atlas_path)/(1024*1024):.2f} MB")


if __name__ == "__main__":
    main()
