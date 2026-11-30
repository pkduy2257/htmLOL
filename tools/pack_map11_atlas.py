"""
Offline Map11 Texture Atlas Packer, Baked Vertex AO & Spatial Chunk Builder [STEP-06A / STAGE-1].
Reads Resources/Map3D/sr_full_map11.bytes + 114 native Riot textures in Resources/Map3D/Tex/*.bytes,
packs all 113 non-bush materials into 5 zero-downscale atlases with 8px edge-extruded padding
(preventing mipmap color bleeding at 100% original texel density), bakes offline geometric
Wall-Base Contact AO & Crevice/Step Depth AO into Color32 vertex colors (SR3C 30B/vert format),
remaps UVs, spatially buckets triangles into 32m x 32m cells for optimal frustum culling, and writes:
  - client/MobaClient/Assets/Resources/Map3D/sr_full_map11_atlas.bytes (SR3C format)
  - client/MobaClient/Assets/Resources/Map3D/Atlas/atlas_*.bytes
Original sr_full_map11.bytes (SR3G) is preserved untouched as a safe fallback.
"""

import collections
import gzip
import math
import os
import struct
import time
from PIL import Image

ROOT = r"d:\github-code\game test"
MAP_DIR = os.path.join(ROOT, r"client\MobaClient\Assets\Resources\Map3D")
SRC_SR3G = os.path.join(MAP_DIR, "sr_full_map11.bytes")
TEX_DIR = os.path.join(MAP_DIR, "Tex")
ATLAS_DIR = os.path.join(MAP_DIR, "Atlas")
OUT_SR3G = os.path.join(MAP_DIR, "sr_full_map11_atlas.bytes")

PADDING = 8
CELL_SIZE = 32.0
GROUND_GRID_STEP = 1.0
OCCLUDER_GRID_STEP = 1.5
OCCLUDER_QUANT = 0.35
WALL_CONTACT_RADIUS = 2.4
WALL_CONTACT_RADIUS_SQ = WALL_CONTACT_RADIUS * WALL_CONTACT_RADIUS
CREVICE_RADIUS = 1.15
CREVICE_RADIUS_SQ = CREVICE_RADIUS * CREVICE_RADIUS
COOL_TINT_R = 0.86
COOL_TINT_G = 0.92
COOL_TINT_B = 1.00


def _clamp(v, lo, hi):
    return lo if v < lo else (hi if v > hi else v)


def _smoothstep(edge0, edge1, x):
    if edge1 <= edge0:
        return 1.0 if x >= edge1 else 0.0
    t = _clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _ao_to_rgba(ao):
    ao_c = _clamp(ao, 0.55, 1.0)
    # Apply subtle League cool slate-blue tint inside occluded crevices instead of muddy neutral gray
    shadow_t = _clamp((1.0 - ao_c) / 0.36, 0.0, 1.0)
    tr = 1.0 + (COOL_TINT_R - 1.0) * shadow_t
    tg = 1.0 + (COOL_TINT_G - 1.0) * shadow_t
    tb = 1.0 + (COOL_TINT_B - 1.0) * shadow_t
    r = int(_clamp(round(ao_c * tr * 255.0), 0, 255))
    g = int(_clamp(round(ao_c * tg * 255.0), 0, 255))
    b = int(_clamp(round(ao_c * tb * 255.0), 0, 255))
    return r, g, b, 255


def build_ao_acceleration_structures(parsed_chunks):
    """Builds 2D ground heightfield and quantized 3D prop occluder spatial hash for fast offline AO baking."""
    t0 = time.time()
    ground_sum = collections.defaultdict(lambda: [0.0, 0])
    prop_dedup = {}  # (qx, qy, qz) -> (px, py, pz)

    for _, _, flags, vcount, _, vbytes, _ in parsed_chunks:
        is_bush = (flags & 2) != 0
        if is_bush:
            continue
        is_ground = (flags & 1) != 0
        if is_ground:
            for i in range(vcount):
                px, py, pz = struct.unpack_from("<fff", vbytes, i * 26)
                gx = int(math.floor(px / GROUND_GRID_STEP))
                gz = int(math.floor(pz / GROUND_GRID_STEP))
                acc = ground_sum[(gx, gz)]
                acc[0] += py
                acc[1] += 1
        else:
            inv_q = 1.0 / OCCLUDER_QUANT
            for i in range(vcount):
                px, py, pz = struct.unpack_from("<fff", vbytes, i * 26)
                qx = int(math.floor(px * inv_q))
                qy = int(math.floor(py * inv_q))
                qz = int(math.floor(pz * inv_q))
                key = (qx, qy, qz)
                if key not in prop_dedup:
                    prop_dedup[key] = (px, py, pz)

    ground_h = {k: v[0] / v[1] for k, v in ground_sum.items()}

    # Fill 3-ring gaps under walls/cliffs so prop bases can always query nearby ground elevation
    for _ in range(3):
        additions = {}
        for gx, gz in list(ground_h.keys()):
            for ox, oz in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                nk = (gx + ox, gz + oz)
                if nk in ground_h or nk in additions:
                    continue
                s = 0.0
                c = 0
                for dx, dz in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                    v = ground_h.get((nk[0] + dx, nk[1] + dz))
                    if v is not None:
                        s += v
                        c += 1
                if c > 0:
                    additions[nk] = s / c
        ground_h.update(additions)

    # Bucket deduplicated prop occluder points into 1.5m x 1.5m spatial cells
    occluder_grid = collections.defaultdict(list)
    inv_occ = 1.0 / OCCLUDER_GRID_STEP
    for px, py, pz in prop_dedup.values():
        cx = int(math.floor(px * inv_occ))
        cz = int(math.floor(pz * inv_occ))
        occluder_grid[(cx, cz)].append((px, py, pz))

    print(
        f"  Built AO spatial structures in {time.time() - t0:.2f}s "
        f"(groundCells={len(ground_h)}, propOccluders={len(prop_dedup)}, occCells={len(occluder_grid)})"
    )
    return ground_h, occluder_grid


def sample_ground_height(ground_h, px, pz):
    gx = int(math.floor(px / GROUND_GRID_STEP))
    gz = int(math.floor(pz / GROUND_GRID_STEP))
    h = ground_h.get((gx, gz))
    if h is not None:
        return h
    # Fallback 3x3 neighborhood search
    s = 0.0
    c = 0
    for ox in (-1, 0, 1):
        for oz in (-1, 0, 1):
            v = ground_h.get((gx + ox, gz + oz))
            if v is not None:
                s += v
                c += 1
    return (s / c) if c > 0 else 0.0


def compute_ground_vertex_ao(px, py, pz, ny, occluder_grid):
    cx = int(math.floor(px / OCCLUDER_GRID_STEP))
    cz = int(math.floor(pz / OCCLUDER_GRID_STEP))
    best_occ = 0.0
    for ox in (-2, -1, 0, 1, 2):
        for oz in (-2, -1, 0, 1, 2):
            pts = occluder_grid.get((cx + ox, cz + oz))
            if not pts:
                continue
            for qx, qy, qz in pts:
                dy = qy - py
                if dy <= 0.25 or dy > 8.5:
                    continue
                dx = qx - px
                dz = qz - pz
                d2 = dx * dx + dz * dz
                if d2 >= WALL_CONTACT_RADIUS_SQ:
                    continue
                dist = math.sqrt(d2)
                prox = 1.0 - _smoothstep(0.0, WALL_CONTACT_RADIUS, dist)
                h_weight = _clamp((dy - 0.25) / 1.45, 0.38, 1.0)
                occ = prox * h_weight
                if occ > best_occ:
                    best_occ = occ

    contact_ao = 1.0 - best_occ * 0.35
    # Subtle crevice darkening on sloped stair risers & riverbank embankments
    slope_ao = 1.0 - _clamp((0.92 - ny) / 0.45, 0.0, 1.0) * 0.14
    return _clamp(contact_ao * slope_ao, 0.62, 1.0)


def compute_prop_vertex_ao(px, py, pz, ny, ground_h, occluder_grid):
    gy = sample_ground_height(ground_h, px, pz)
    rel_h = py - gy

    # Ground-contact wall/stair base shading (darker near footing, brighter toward sunlit top ridges)
    base_t = _smoothstep(-0.15, 1.85, rel_h)
    base_ao = 0.72 + 0.28 * base_t

    # Architectural normal-based hemisphere occlusion (downward/steep undersides sit deeper in cool shadow)
    norm_t = _clamp((ny + 0.35) / 1.35, 0.0, 1.0)
    norm_ao = 0.76 + 0.24 * norm_t

    # Local overhanging/adjacent geometry crevice darkening for rock ledges, brazier plinths, and stone steps
    cx = int(math.floor(px / OCCLUDER_GRID_STEP))
    cz = int(math.floor(pz / OCCLUDER_GRID_STEP))
    overhang_hits = 0
    for ox in (-1, 0, 1):
        for oz in (-1, 0, 1):
            pts = occluder_grid.get((cx + ox, cz + oz))
            if not pts:
                continue
            for qx, qy, qz in pts:
                dy = qy - py
                if dy <= 0.35 or dy > 3.2:
                    continue
                dx = qx - px
                dz = qz - pz
                if dx * dx + dz * dz <= CREVICE_RADIUS_SQ:
                    overhang_hits += 1
                    if overhang_hits >= 5:
                        break
            if overhang_hits >= 5:
                break
        if overhang_hits >= 5:
            break

    crevice_ao = 1.0 - min(overhang_hits, 5) * 0.022
    ridge_lift = 0.025 if (rel_h > 1.25 and ny > 0.55) else 0.0
    return _clamp(base_ao * norm_ao * crevice_ao + ridge_lift, 0.64, 1.0)


def load_texture(mat_name):
    path = os.path.join(TEX_DIR, mat_name + ".bytes")
    if not os.path.exists(path):
        return None, False
    im = Image.open(path).convert("RGBA")
    has_alpha = im.getextrema()[3][0] < 180
    return im, has_alpha


def paste_with_extruded_padding(atlas, tile, x, y, pad):
    w, h = tile.size
    atlas.paste(tile, (x, y))
    if pad <= 0:
        return
    # Top & bottom strips
    top_strip = tile.crop((0, 0, w, 1)).resize((w, pad), Image.NEAREST)
    bot_strip = tile.crop((0, h - 1, w, h)).resize((w, pad), Image.NEAREST)
    atlas.paste(top_strip, (x, y - pad))
    atlas.paste(bot_strip, (x, y + h))
    # Left & right strips (including corners)
    full_col_left = atlas.crop((x, y - pad, x + 1, y + h + pad)).resize((pad, h + 2 * pad), Image.NEAREST)
    full_col_right = atlas.crop((x + w - 1, y - pad, x + w, y + h + pad)).resize((pad, h + 2 * pad), Image.NEAREST)
    atlas.paste(full_col_left, (x - pad, y - pad))
    atlas.paste(full_col_right, (x + w, y - pad))


def pack_group(group_prefix, mat_images):
    """Shelf-packs (mat_name, Image) items into power-of-two atlases (max 4096x4096) with 8px padding."""
    # Sort descending by height then width for compact shelf packing
    items = sorted(mat_images.items(), key=lambda kv: (-kv[1].size[1], -kv[1].size[0], kv[0]))
    atlases = []  # list of (atlas_name, atlas_img, placements_dict)
    remaining = list(items)
    idx = 0

    while remaining:
        # Choose tight power-of-two size for small groups, up to 4096x4096
        est_area = sum((im.size[0] + 2 * PADDING) * (im.size[1] + 2 * PADDING) for _, im in remaining)
        if est_area <= 1024 * 1024 * 0.85 and len(remaining) <= 3:
            aw, ah = 2048, 1024
        elif est_area <= 2048 * 2048 * 0.85:
            aw, ah = 2048, 2048
        else:
            aw, ah = 4096, 4096

        atlas = Image.new("RGBA", (aw, ah), (0, 0, 0, 0))
        placements = {}
        next_remaining = []
        cursor_x = PADDING
        cursor_y = PADDING
        row_h = 0

        for mat_name, im in remaining:
            w, h = im.size
            if cursor_x + w + PADDING > aw:
                cursor_x = PADDING
                cursor_y += row_h + 2 * PADDING
                row_h = 0
            if cursor_y + h + PADDING > ah:
                next_remaining.append((mat_name, im))
                continue

            paste_with_extruded_padding(atlas, im, cursor_x, cursor_y, PADDING)
            # Half-texel inset protects bilinear filtering from sampling outside padded tile bounds.
            # NOTE: PIL top-left origin vs Unity Texture2D bottom-left origin (v_unity = 1 - y_pil / ah).
            u0 = (cursor_x + 0.5) / aw
            u1 = (cursor_x + w - 0.5) / aw
            v_top_unity = 1.0 - (cursor_y + 0.5) / ah
            v_bot_unity = 1.0 - (cursor_y + h - 0.5) / ah
            placements[mat_name] = (u0, v_bot_unity, u1 - u0, v_top_unity - v_bot_unity)

            cursor_x += w + 2 * PADDING
            if h > row_h:
                row_h = h

        atlas_name = f"{group_prefix}_{idx}"
        atlases.append((atlas_name, atlas, placements))
        idx += 1
        if len(next_remaining) == len(remaining):
            raise RuntimeError(f"Failed to pack remaining textures in {group_prefix}")
        remaining = next_remaining

    return atlases


def main():
    os.makedirs(ATLAS_DIR, exist_ok=True)
    for f in os.listdir(ATLAS_DIR):
        if f.startswith("atlas_") and f.endswith(".bytes"):
            os.remove(os.path.join(ATLAS_DIR, f))

    with gzip.open(SRC_SR3G, "rb") as f:
        raw = f.read()

    if raw[:4] != b"SR3G":
        raise RuntimeError("Invalid SR3G magic")

    off = 4
    chunk_count, = struct.unpack_from("<I", raw, off)
    off += 4

    parsed_chunks = []
    group_mats = collections.defaultdict(dict)  # (is_ground, has_alpha) -> {mat_name: Image}
    tex_cache = {}

    for _ in range(chunk_count):
        nlen, = struct.unpack_from("<H", raw, off); off += 2
        cname = raw[off:off + nlen].decode("utf-8"); off += nlen
        mlen, = struct.unpack_from("<H", raw, off); off += 2
        mname = raw[off:off + mlen].decode("utf-8"); off += mlen
        flags = raw[off]; off += 1
        vcount, icount = struct.unpack_from("<II", raw, off); off += 8

        vbytes = raw[off:off + vcount * 26]; off += vcount * 26
        ibytes = raw[off:off + icount * 4]; off += icount * 4

        is_bush = (flags & 2) != 0
        is_ground = (flags & 1) != 0

        if not is_bush:
            if mname not in tex_cache:
                tex_cache[mname] = load_texture(mname)
            im, has_alpha = tex_cache[mname]
            if im is not None:
                group_mats[(is_ground, has_alpha)][mname] = im

        parsed_chunks.append((cname, mname, flags, vcount, icount, vbytes, ibytes))

    # Pack each (is_ground, has_alpha) group into atlases
    mat_to_atlas = {}  # (is_ground, mname) -> (atlas_name, (u0, v0, du, dv), has_alpha)
    group_prefixes = {
        (True, False): "atlas_g_opaque",
        (True, True): "atlas_g_alpha",
        (False, False): "atlas_p_opaque",
        (False, True): "atlas_p_alpha",
    }

    total_atlases = 0
    total_atlas_bytes = 0
    for key, mats in sorted(group_mats.items()):
        is_ground, has_alpha = key
        prefix = group_prefixes[key]
        packed = pack_group(prefix, mats)
        for atlas_name, atlas_img, placements in packed:
            out_path = os.path.join(ATLAS_DIR, atlas_name + ".bytes")
            # Save PNG with fast/good lossless compression; keep RGB for opaque atlases to cut build size
            save_img = atlas_img.convert("RGB") if not has_alpha else atlas_img
            save_img.save(out_path, format="PNG", optimize=True)
            fsize = os.path.getsize(out_path)
            total_atlas_bytes += fsize
            total_atlases += 1
            print(f"  Wrote {atlas_name}.bytes ({atlas_img.size[0]}x{atlas_img.size[1]}, mats={len(placements)}, {fsize/1024/1024:.2f} MB)")
            for mname, rect in placements.items():
                mat_to_atlas[(is_ground, mname)] = (atlas_name, rect, has_alpha)

    # Build spatial acceleration structures for offline baked Map11 Contact & Crevice Vertex AO
    ground_h, occluder_grid = build_ao_acceleration_structures(parsed_chunks)

    # Spatially bucket non-bush triangles by (atlas_name, flags, cell_x, cell_z)
    # Keep bush chunks with white Color32 (255,255,255,255) for RiftEcology3D.cs (never darken grass roots)
    bush_chunks = []
    # bucket_key -> (verts_list, indices_list, vert_map_bytes_to_idx)
    buckets = {}
    ao_stats = {"ground_sum": 0.0, "ground_cnt": 0, "ground_min": 1.0, "prop_sum": 0.0, "prop_cnt": 0, "prop_min": 1.0}
    t_ao = time.time()
    inv_norm = 1.0 / 32767.0

    for cname, mname, flags, vcount, icount, vbytes, ibytes in parsed_chunks:
        is_bush = (flags & 2) != 0
        is_ground = (flags & 1) != 0

        if is_bush or (is_ground, mname) not in mat_to_atlas:
            # Expand 26B/vert -> 30B/vert with pure white Color32 so SR3C stream stays uniform
            white_verts = bytearray(vcount * 30)
            for i in range(vcount):
                s = i * 26
                d = i * 30
                white_verts[d:d + 26] = vbytes[s:s + 26]
                white_verts[d + 26:d + 30] = b"\xff\xff\xff\xff"
            bush_chunks.append((cname, mname, flags, vcount, icount, bytes(white_verts), ibytes))
            continue

        atlas_name, (u0, v0, du, dv), has_alpha = mat_to_atlas[(is_ground, mname)]
        # Encode has_alpha into bit2 (flags |= 4) so runtime does not need CPU GetPixels32 alpha scan!
        out_flags = flags | (4 if has_alpha else 0)

        # Unpack vertices once, remap UV into atlas rect, and bake Contact/Crevice AO into Color32
        remapped_verts = [None] * vcount
        pos_xz = [None] * vcount
        for i in range(vcount):
            px, py, pz, nx, ny, nz, u, v = struct.unpack_from("<fffhhhff", vbytes, i * 26)
            ny_f = ny * inv_norm
            if is_ground:
                ao = compute_ground_vertex_ao(px, py, pz, ny_f, occluder_grid)
                ao_stats["ground_sum"] += ao
                ao_stats["ground_cnt"] += 1
                if ao < ao_stats["ground_min"]:
                    ao_stats["ground_min"] = ao
            else:
                ao = compute_prop_vertex_ao(px, py, pz, ny_f, ground_h, occluder_grid)
                ao_stats["prop_sum"] += ao
                ao_stats["prop_cnt"] += 1
                if ao < ao_stats["prop_min"]:
                    ao_stats["prop_min"] = ao
            cr, cg, cb, ca = _ao_to_rgba(ao)

            u_clamped = 0.0 if u < 0.0 else (1.0 if u > 1.0 else u)
            v_clamped = 0.0 if v < 0.0 else (1.0 if v > 1.0 else v)
            au = u0 + u_clamped * du
            av = v0 + v_clamped * dv
            remapped_verts[i] = struct.pack("<fffhhhffBBBB", px, py, pz, nx, ny, nz, au, av, cr, cg, cb, ca)
            pos_xz[i] = (px, pz)

        indices = struct.unpack(f"<{icount}I", ibytes)
        for t in range(0, icount - 2, 3):
            i0, i1, i2 = indices[t], indices[t + 1], indices[t + 2]
            cx = (pos_xz[i0][0] + pos_xz[i1][0] + pos_xz[i2][0]) / 3.0
            cz = (pos_xz[i0][1] + pos_xz[i1][1] + pos_xz[i2][1]) / 3.0
            cell_x = int(math.floor(cx / CELL_SIZE))
            cell_z = int(math.floor(cz / CELL_SIZE))
            bkey = (atlas_name, out_flags, cell_x, cell_z)
            b = buckets.get(bkey)
            if b is None:
                b = ([], [], {})
                buckets[bkey] = b
            b_verts, b_inds, b_vmap = b
            for vi in (i0, i1, i2):
                vb = remapped_verts[vi]
                nv = b_vmap.get(vb)
                if nv is None:
                    nv = len(b_verts)
                    b_vmap[vb] = nv
                    b_verts.append(vb)
                b_inds.append(nv)

    g_avg = ao_stats["ground_sum"] / max(1, ao_stats["ground_cnt"])
    p_avg = ao_stats["prop_sum"] / max(1, ao_stats["prop_cnt"])
    print(
        f"  Baked Vertex Color AO in {time.time() - t_ao:.2f}s | "
        f"Ground verts={ao_stats['ground_cnt']} (avg={g_avg:.3f}, min={ao_stats['ground_min']:.3f}) | "
        f"Prop verts={ao_stats['prop_cnt']} (avg={p_avg:.3f}, min={ao_stats['prop_min']:.3f})"
    )

    # Assemble SR3C output (30 bytes/vertex: SR3G 26B + RGBA Color32 4B)
    out_chunks = []
    for (atlas_name, out_flags, cell_x, cell_z), (b_verts, b_inds, _) in sorted(buckets.items()):
        if not b_inds:
            continue
        cname = f"{atlas_name}_c{cell_x}_{cell_z}"
        vbytes = b"".join(b_verts)
        ibytes = struct.pack(f"<{len(b_inds)}I", *b_inds)
        out_chunks.append((cname, atlas_name, out_flags, len(b_verts), len(b_inds), vbytes, ibytes))

    out_chunks.extend(bush_chunks)

    buf = bytearray()
    buf.extend(b"SR3C")
    buf.extend(struct.pack("<I", len(out_chunks)))
    for cname, mname, flags, vcount, icount, vbytes, ibytes in out_chunks:
        cb = cname.encode("utf-8")
        mb = mname.encode("utf-8")
        buf.extend(struct.pack("<H", len(cb)))
        buf.extend(cb)
        buf.extend(struct.pack("<H", len(mb)))
        buf.extend(mb)
        buf.append(flags)
        buf.extend(struct.pack("<II", vcount, icount))
        buf.extend(vbytes)
        buf.extend(ibytes)

    with gzip.open(OUT_SR3G, "wb", compresslevel=6) as f:
        f.write(buf)

    out_mb = os.path.getsize(OUT_SR3G) / 1024 / 1024
    print(f"\nDONE! Packed {total_atlases} atlases ({total_atlas_bytes/1024/1024:.2f} MB total) -> {len(buckets)} spatial non-bush chunks + {len(bush_chunks)} bush chunks.")
    print(f"Wrote {OUT_SR3G} ({out_mb:.2f} MB)")


if __name__ == "__main__":
    main()
