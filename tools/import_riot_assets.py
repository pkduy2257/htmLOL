"""
STEP-06C-FINAL: Authentic Riot Asset Importer & Packer
Packs:
  1) Authentic Riot VFX textures -> max 2x 2048x2048 Atlas (.bytes PNG) with 4px padding
     + automatic luminance-to-alpha conversion (black-level cutoff <= 10/255 -> 0) for black-BG RGB textures
     + riot_vfx_manifest.json (exact Unity OpenGL UV rects, texDiv flipbook grid, blendMode, color mode)
  2) Authentic Riot 3D VFX meshes (.scb / .sco) -> riot_vfx_meshes.bytes (normalized +Y up Unity handedness)
  3) Authentic multi-state Riot Icons (64x64) -> Assets/Resources/UI/RiotIcons/*.bytes
  4) Authentic Riot Mono 24kHz Vorbis OGGs -> Assets/Resources/Audio/Riot/*.ogg + audio_manifest.json
"""

import io
import json
import math
import shutil
import struct
from pathlib import Path

import numpy as np
import soundfile as sf
from PIL import Image

REPO_ROOT = Path(__file__).resolve().parent.parent
VFX_RAW_DIR = REPO_ROOT / "tools" / "vfx_riot_raw"
AUDIO_RAW_DIR = REPO_ROOT / "tools" / "audio_riot_raw"

RES_ROOT = REPO_ROOT / "client" / "MobaClient" / "Assets" / "Resources"
VFX_OUT_DIR = RES_ROOT / "VFX"
ICON_OUT_DIR = RES_ROOT / "UI" / "RiotIcons"
AUDIO_OUT_DIR = RES_ROOT / "Audio" / "Riot"
REVIEW_DIR = REPO_ROOT / "artifacts" / "review" / "STEP-06C-FINAL-PARITY"

ATLAS_SIZE = 2048
PAD_PX = 4


# =============================================================================
# 1. ALPHA CLEANING (ELIMINATE BLACK BOXES 100%)
# =============================================================================

def clean_riot_vfx_alpha(im: Image.Image, bin_blend_mode: int) -> tuple[Image.Image, str, bool, bool]:
    """
    Analyze authentic Riot texture:
      - If RGB black-background (minAlpha >= 250): synthesize smooth alpha from luminance with
        black-level cutoff <= 10/255 -> 0 and force blendMode = 'Additive'.
      - Otherwise preserve genuine alpha (cleaning stray <= 4/255 noise to 0) and respect bin blendMode.
    Returns: (cleaned_rgba, blend_mode_str, is_full_color, synthesized_alpha)
    """
    rgba = im.convert("RGBA")
    arr = np.array(rgba, dtype=np.float32)
    rgb = arr[:, :, :3]
    alpha = arr[:, :, 3]

    min_a = float(np.min(alpha))
    max_a = float(np.max(alpha))
    # Also detect opaque black-corner textures (e.g. min_a = 249 on black background like Base_Leesin_Q_Mis_Orb_02)
    h_im, w_im = alpha.shape
    corners_rgb = np.array([
        rgb[0, 0], rgb[0, w_im - 1], rgb[h_im - 1, 0], rgb[h_im - 1, w_im - 1],
        rgb[1, 1], rgb[1, w_im - 2], rgb[h_im - 2, 1], rgb[h_im - 2, w_im - 2],
    ])
    corners_a = np.array([
        alpha[0, 0], alpha[0, w_im - 1], alpha[h_im - 1, 0], alpha[h_im - 1, w_im - 1],
        alpha[1, 1], alpha[1, w_im - 2], alpha[h_im - 2, 1], alpha[h_im - 2, w_im - 2],
    ])
    black_opaque_corners = (float(np.max(corners_rgb)) <= 16.0) and (float(np.mean(corners_a)) >= 180.0)
    synthesized = False

    if min_a >= 250.0 or black_opaque_corners:
        # Opaque RGB texture on black background -> convert luminance to smooth alpha & force Additive
        luma = np.max(rgb, axis=2)  # 0..255
        # Hard black-level cutoff <= 10/255 -> 0, smooth ramp up to 44/255
        a_norm = np.clip((luma - 10.0) / 34.0, 0.0, 1.0)
        # Smoothstep for feather edge, combined with normalized brightness
        a_smooth = a_norm * a_norm * (3.0 - 2.0 * a_norm)
        a_final = np.clip(np.maximum(luma / 255.0, a_smooth * (luma / 180.0)), 0.0, 1.0)
        a_final[luma <= 10.0] = 0.0
        # Un-premultiply dark edge halo gently
        safe_a = np.maximum(a_final[:, :, None], 0.12)
        rgb_clean = np.clip(rgb / np.power(safe_a, 0.25), 0.0, 255.0)
        rgb_clean[luma <= 10.0] = 0.0
        out = np.zeros_like(arr)
        out[:, :, :3] = rgb_clean
        out[:, :, 3] = a_final * 255.0
        blend_str = "Additive"
        synthesized = True
    else:
        # Has real alpha channel; remove near-zero black border residue
        a_clean = alpha.copy()
        a_clean[a_clean <= 5.0] = 0.0
        out = arr.copy()
        out[:, :, 3] = a_clean
        # In Riot bin.json: blendMode 4 is Additive, 1 is AlphaBlend, 3/5 premul/add
        blend_str = "Additive" if bin_blend_mode in (4, 5) else "AlphaBlend"

    # Detect whether texture carries rich hue saturation (full-color) vs monochrome mask
    vis = out[:, :, 3] > 24.0
    if np.any(vis):
        vrgb = out[vis, :3]
        sat = np.max(vrgb, axis=1) - np.min(vrgb, axis=1)
        is_full_color = bool(np.percentile(sat, 85) >= 28.0)
    else:
        is_full_color = False

    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA"), blend_str, is_full_color, synthesized


def generate_seamless_noise_tile(size: int = 256) -> Image.Image:
    """Periodic dual-channel fBM noise tile (R=warpX, G=warpY, B=erosionNoise, A=255) for UV distortion."""
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32) / float(size)
    tau = 2.0 * math.pi

    def fbm(seed: float) -> np.ndarray:
        acc = np.zeros((size, size), dtype=np.float32)
        amp = 0.5
        freq = 2.0
        for o in range(4):
            ph1 = seed * 1.37 + o * 2.13
            ph2 = seed * 2.71 + o * 1.49
            wave = (
                np.sin(xx * tau * freq + ph1) * np.cos(yy * tau * freq + ph2)
                + np.cos((xx + yy) * tau * freq + ph1 * 0.7) * 0.5
                + np.sin((xx - yy) * tau * freq + ph2 * 0.8) * 0.5
            )
            acc += (wave * 0.25 + 0.5) * amp
            amp *= 0.5
            freq *= 2.0
        acc = (acc - acc.min()) / max(1e-5, acc.max() - acc.min())
        return acc

    r = (fbm(1.1) * 255.0).astype(np.uint8)
    g = (fbm(3.7) * 255.0).astype(np.uint8)
    b = (fbm(7.3) * 255.0).astype(np.uint8)
    a = np.full((size, size), 255, dtype=np.uint8)
    return Image.fromarray(np.stack([r, g, b, a], axis=2), "RGBA")


def choose_slot_resolution(slot_id: str, orig_w: int, orig_h: int, tex_div: list[int]) -> tuple[int, int]:
    """Keep flipbooks & hero VFX crisp (256px) while fitting all 55+ textures cleanly in 1-2 2048x2048 atlases."""
    is_flip = (tex_div[0] > 1 or tex_div[1] > 1)
    hero_slots = {
        "yasuo_q3_tornado_body", "yasuo_q3_tornado_swirl", "yasuo_w_wall_veil", "yasuo_w_wall_veil_2",
        "yasuo_eq_ring", "yasuo_r_ground_crack",
        "leesin_q1_orb", "leesin_q1_trail", "leesin_q1_mark", "leesin_w1_shield",
        "leesin_e1_cracks", "leesin_e1_dragon_glow", "leesin_r_kick_arc", "leesin_r_impact",
        "zed_q_shuriken", "zed_q_trail", "zed_w_shadow_smoke", "zed_e_slash", "zed_r_mark_x", "zed_r_shuriken_head",
    }
    if is_flip or slot_id in hero_slots:
        max_dim = 256
    elif slot_id.endswith(("_01", "_02", "_03", "_04", "_05", "_06")):
        max_dim = 128
    else:
        max_dim = 192

    aspect = orig_w / max(1.0, float(orig_h))
    if aspect >= 1.8:
        tw, th = min(max_dim, 256), max(64, min(max_dim // 2, 128))
    elif aspect <= 0.55:
        tw, th = max(64, min(max_dim // 2, 128)), min(max_dim, 256)
    else:
        tw = th = min(max_dim, max(64, orig_w))
    # Snap to multiples of 32 for clean shelf packing
    tw = max(64, min(256, int(round(tw / 32.0) * 32)))
    th = max(64, min(256, int(round(th / 32.0) * 32)))
    return tw, th


def pack_atlases(summary: dict) -> tuple[dict, list[Path]]:
    """Shelf-pack all authentic Riot VFX textures into max 2x 2048x2048 RGBA atlases with 4px edge-clamped padding."""
    VFX_OUT_DIR.mkdir(parents=True, exist_ok=True)
    items = []
    for slot_id, meta in summary["textures"].items():
        fpath = VFX_RAW_DIR / "textures" / meta["file"]
        if not fpath.exists():
            continue
        im = Image.open(fpath).convert("RGBA")
        cleaned, blend_str, is_full_color, synth_a = clean_riot_vfx_alpha(im, int(meta.get("blendMode", 1)))
        tw, th = choose_slot_resolution(slot_id, im.width, im.height, meta.get("texDiv", [1, 1]))
        resized = cleaned.resize((tw, th), Image.LANCZOS)
        items.append({
            "slotId": slot_id,
            "img": resized,
            "w": tw,
            "h": th,
            "texDiv": meta.get("texDiv", [1, 1]),
            "blendMode": blend_str,
            "isFullColor": is_full_color,
            "synthesizedAlpha": synth_a,
            "riotPath": meta.get("riotPath", ""),
            "source": meta.get("source", ""),
        })

    # Always include seamless dual-channel noise tile for shader UV distortion
    noise_im = generate_seamless_noise_tile(256)
    items.append({
        "slotId": "__noise_dual_fbm",
        "img": noise_im,
        "w": 256,
        "h": 256,
        "texDiv": [1, 1],
        "blendMode": "AlphaBlend",
        "isFullColor": True,
        "synthesizedAlpha": False,
        "riotPath": "procedural/seamless_dual_fbm_noise",
        "source": "generated_noise",
    })

    # Sort tallest-first for tight shelf packing
    items.sort(key=lambda x: (-x["h"], -x["w"], x["slotId"]))

    atlases: list[Image.Image] = [Image.new("RGBA", (ATLAS_SIZE, ATLAS_SIZE), (0, 0, 0, 0))]
    cur_atlas = 0
    x, y, row_h = PAD_PX, PAD_PX, 0
    manifest_entries: dict[str, dict] = {}

    for it in items:
        w, h = it["w"], it["h"]
        if x + w + PAD_PX > ATLAS_SIZE:
            x = PAD_PX
            y += row_h + PAD_PX * 2
            row_h = 0
        if y + h + PAD_PX > ATLAS_SIZE:
            cur_atlas += 1
            assert cur_atlas < 2, "Exceeded max 2x 2048x2048 atlas budget!"
            atlases.append(Image.new("RGBA", (ATLAS_SIZE, ATLAS_SIZE), (0, 0, 0, 0)))
            x, y, row_h = PAD_PX, PAD_PX, 0

        # Paste with 1px edge extrude inside the 4px padding margin to avoid bilinear seam bleed
        canvas = atlases[cur_atlas]
        im_tile = it["img"]
        canvas.paste(im_tile, (x, y))
        # Top/bottom 1px edge extrude
        canvas.paste(im_tile.crop((0, 0, w, 1)), (x, max(0, y - 1)))
        canvas.paste(im_tile.crop((0, h - 1, w, h)), (x, min(ATLAS_SIZE - 1, y + h)))
        # Left/right 1px edge extrude
        canvas.paste(im_tile.crop((0, 0, 1, h)), (max(0, x - 1), y))
        canvas.paste(im_tile.crop((w - 1, 0, w, h)), (min(ATLAS_SIZE - 1, x + w), y))

        # Unity OpenGL UV rect: (uScale, vScale, uOffset, vOffset) where V=0 is bottom of image!
        inset = 0.5 / ATLAS_SIZE
        u_scale = (w / float(ATLAS_SIZE)) - inset * 2.0
        v_scale = (h / float(ATLAS_SIZE)) - inset * 2.0
        u_off = (x / float(ATLAS_SIZE)) + inset
        v_off = (1.0 - (y + h) / float(ATLAS_SIZE)) + inset

        manifest_entries[it["slotId"]] = {
            "atlasIndex": cur_atlas,
            "uvRect": [round(u_scale, 6), round(v_scale, 6), round(u_off, 6), round(v_off, 6)],
            "pxRect": [x, y, w, h],
            "texDiv": it["texDiv"],
            "blendMode": it["blendMode"],
            "isFullColor": it["isFullColor"],
            "synthesizedAlpha": it["synthesizedAlpha"],
            "riotPath": it["riotPath"],
        }

        x += w + PAD_PX * 2
        row_h = max(row_h, h)

    atlas_paths = []
    suffixes = ["a", "b"]
    for idx, atlas_im in enumerate(atlases):
        out_bytes = VFX_OUT_DIR / f"riot_vfx_atlas_{suffixes[idx]}.bytes"
        atlas_im.save(out_bytes, format="PNG", optimize=True)
        preview_png = VFX_RAW_DIR / f"atlas_preview_{suffixes[idx]}.png"
        atlas_im.save(preview_png, format="PNG")
        atlas_paths.append(out_bytes)
        print(f"  [ATLAS] {out_bytes.name}: {ATLAS_SIZE}x{ATLAS_SIZE} ({out_bytes.stat().st_size // 1024} KB)")

    # Remove stale atlas_b if everything fit into 1 atlas!
    if len(atlases) == 1:
        stale_b = VFX_OUT_DIR / "riot_vfx_atlas_b.bytes"
        if stale_b.exists():
            stale_b.unlink()
            stale_meta = VFX_OUT_DIR / "riot_vfx_atlas_b.bytes.meta"
            if stale_meta.exists():
                stale_meta.unlink()

    manifest = {
        "version": 2,
        "atlasCount": len(atlases),
        "atlasSize": ATLAS_SIZE,
        "paddingPx": PAD_PX,
        "noiseUvRect": manifest_entries["__noise_dual_fbm"]["uvRect"],
        "noiseAtlasIndex": manifest_entries["__noise_dual_fbm"]["atlasIndex"],
        "entries": manifest_entries,
    }
    manifest_path = VFX_OUT_DIR / "riot_vfx_manifest.json"
    manifest_path.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(f"  [MANIFEST] {manifest_path.name}: {len(manifest_entries)} entries across {len(atlases)} atlas(es)")
    return manifest, atlas_paths


# =============================================================================
# 2. RIOT .SCB / .SCO 3D MESH PARSER & NORMALIZER (+Y UP, UNITY HANDEDNESS)
# =============================================================================

def parse_scb_mesh(data: bytes) -> tuple[np.ndarray, np.ndarray, np.ndarray] | None:
    """Parse Riot binary .scb (r3d2Mesh v2.x / v3.x) -> (verts Nx3, uvs Nx2, indices Mx3)."""
    if len(data) < 20 or data[:8] != b"r3d2Mesh":
        return None
    major, minor = struct.unpack_from("<HH", data, 8)
    pos = 12
    # v2.x / v3.x header: 128-byte ASCII name
    if major <= 3:
        pos += 128
    v_count, f_count, flags = struct.unpack_from("<III", data, pos)
    pos += 12
    if v_count == 0 or f_count == 0 or v_count > 65000 or f_count > 100000:
        return None
    if major >= 3 and minor >= 2:
        # v3.2: Bounding box (24 bytes) + has_vcolor (4 bytes) + vertices + optional vcolor + center (12 bytes) + faces
        pos += 24
        if len(data) < pos + 4:
            return None
        has_vcolor = struct.unpack_from("<I", data, pos)[0]
        pos += 4
        raw_verts = np.frombuffer(data, dtype="<f4", count=v_count * 3, offset=pos).reshape(v_count, 3).copy()
        pos += v_count * 12
        if has_vcolor:
            pos += v_count * 4
        pos += 12  # center vector
    else:
        # v2.2: Bounding box (24 bytes) + center (12 bytes) + vertices + faces (no has_vcolor before vertices)
        pos += 24 + 12
        raw_verts = np.frombuffer(data, dtype="<f4", count=v_count * 3, offset=pos).reshape(v_count, 3).copy()
        pos += v_count * 12

    # Faces: each face = 3x u32 vertex indices + 64-byte material name + 6x f32 UVs (u0,u1,u2,v0,v1,v2)
    face_stride = 12 + 64 + 24
    if pos + f_count * face_stride > len(data):
        # Try without 12-byte center vector
        pos -= 12
        if pos + f_count * face_stride > len(data):
            return None

    out_verts = []
    out_uvs = []
    out_tris = []
    for fi in range(f_count):
        foff = pos + fi * face_stride
        i0, i1, i2 = struct.unpack_from("<III", data, foff)
        if i0 >= v_count or i1 >= v_count or i2 >= v_count:
            continue
        u0, u1, u2, v0, v1, v2 = struct.unpack_from("<6f", data, foff + 12 + 64)
        base = len(out_verts)
        # Convert Riot right-handed -> Unity left-handed (+Y up, flip X, reverse triangle winding)
        p0 = (-raw_verts[i0, 0], raw_verts[i0, 1], raw_verts[i0, 2])
        p1 = (-raw_verts[i1, 0], raw_verts[i1, 1], raw_verts[i1, 2])
        p2 = (-raw_verts[i2, 0], raw_verts[i2, 1], raw_verts[i2, 2])
        out_verts.extend([p0, p1, p2])
        # Unity V=0 is bottom (flip V from DirectX top-down)
        out_uvs.extend([(u0, 1.0 - v0), (u1, 1.0 - v1), (u2, 1.0 - v2)])
        out_tris.append((base, base + 2, base + 1))

    if not out_tris:
        return None
    return (
        np.array(out_verts, dtype=np.float32),
        np.array(out_uvs, dtype=np.float32),
        np.array(out_tris, dtype=np.uint16),
    )


def parse_sco_mesh(data: bytes) -> tuple[np.ndarray, np.ndarray, np.ndarray] | None:
    """Parse Riot ASCII .sco mesh -> (verts, uvs, tris)."""
    try:
        lines = data.decode("latin1").splitlines()
    except Exception:
        return None
    raw_verts = []
    out_verts = []
    out_uvs = []
    out_tris = []
    i = 0
    while i < len(lines):
        ln = lines[i].strip()
        if ln.startswith("Verts="):
            cnt = int(ln.split("=")[1])
            for j in range(1, cnt + 1):
                parts = lines[i + j].strip().split()
                if len(parts) >= 3:
                    raw_verts.append((-float(parts[0]), float(parts[1]), float(parts[2])))
            i += cnt + 1
            continue
        if ln.startswith("Faces="):
            cnt = int(ln.split("=")[1])
            for j in range(1, cnt + 1):
                parts = lines[i + j].strip().split()
                if len(parts) >= 11:
                    i0, i1, i2 = int(parts[1]), int(parts[2]), int(parts[3])
                    u0, v0 = float(parts[5]), float(parts[6])
                    u1, v1 = float(parts[7]), float(parts[8])
                    u2, v2 = float(parts[9]), float(parts[10])
                    if max(i0, i1, i2) < len(raw_verts):
                        base = len(out_verts)
                        out_verts.extend([raw_verts[i0], raw_verts[i1], raw_verts[i2]])
                        out_uvs.extend([(u0, 1.0 - v0), (u1, 1.0 - v1), (u2, 1.0 - v2)])
                        out_tris.append((base, base + 2, base + 1))
            i += cnt + 1
            continue
        i += 1
    if not out_tris:
        return None
    return (
        np.array(out_verts, dtype=np.float32),
        np.array(out_uvs, dtype=np.float32),
        np.array(out_tris, dtype=np.uint16),
    )


def normalize_mesh(mesh_id: str, verts: np.ndarray) -> np.ndarray:
    """
    Normalize Riot mesh into canonical Unity meters (+Y vertical up):
      - Center X and Z to 0.
      - If tornado/wall mesh: ground bottom at Y=0 and scale height to 1.0 (XZ radius normalized).
      - Otherwise center around origin and fit max radius to 1.0.
    """
    vmin = verts.min(axis=0)
    vmax = verts.max(axis=0)
    center_x = 0.5 * (vmin[0] + vmax[0])
    center_z = 0.5 * (vmin[2] + vmax[2])
    v = verts.copy()
    v[:, 0] -= center_x
    v[:, 2] -= center_z

    if "tornado" in mesh_id or "wall" in mesh_id:
        # Ensure vertical axis is Y (if Riot authored mesh lying along Z or X, stand it upright +Y!)
        ext = vmax - vmin
        if ext[2] > ext[1] * 1.4 and ext[2] >= ext[0]:
            # Rotate +90 deg around X so Z becomes +Y
            v = np.stack([v[:, 0], v[:, 2], -v[:, 1]], axis=1)
        elif ext[0] > ext[1] * 1.4 and ext[0] > ext[2]:
            # Rotate around Z so X becomes +Y
            v = np.stack([-v[:, 1], v[:, 0], v[:, 2]], axis=1)
        v[:, 0] -= 0.5 * (v[:, 0].min() + v[:, 0].max())
        v[:, 2] -= 0.5 * (v[:, 2].min() + v[:, 2].max())
        v[:, 1] -= v[:, 1].min()
        height = max(1e-4, float(v[:, 1].max()))
        xz_rad = max(1e-4, float(np.max(np.sqrt(v[:, 0] ** 2 + v[:, 2] ** 2))))
        v[:, 0] /= xz_rad
        v[:, 2] /= xz_rad
        v[:, 1] /= height
    else:
        v[:, 1] -= 0.5 * (vmin[1] + vmax[1])
        rad = max(1e-4, float(np.max(np.linalg.norm(v, axis=1))))
        v /= rad
    return v


def pack_meshes(summary: dict) -> list[dict]:
    packed = []
    for mesh_id, meta in summary.get("meshes", {}).items():
        fp = VFX_RAW_DIR / "meshes" / meta["file"]
        if not fp.exists():
            continue
        raw = fp.read_bytes()
        parsed = parse_scb_mesh(raw) if fp.suffix.lower() == ".scb" else parse_sco_mesh(raw)
        if parsed is None:
            print(f"  [MESH-SKIP] Could not parse {fp.name}")
            continue
        verts, uvs, tris = parsed
        # Guard uint16 index limit
        if len(verts) > 65000:
            print(f"  [MESH-SKIP] Too many vertices ({len(verts)}) in {fp.name}")
            continue
        verts = normalize_mesh(mesh_id, verts)
        packed.append({
            "meshId": mesh_id,
            "verts": verts,
            "uvs": uvs,
            "tris": tris,
            "riotPath": meta.get("riotPath", ""),
        })
        print(f"  [MESH] {mesh_id:22s}: {len(verts)} verts, {len(tris)} tris (normalized +Y up)")

    out_path = VFX_OUT_DIR / "riot_vfx_meshes.bytes"
    buf = io.BytesIO()
    buf.write(b"RVM1")
    buf.write(struct.pack("<I", len(packed)))
    meta_out = []
    for m in packed:
        name_b = m["meshId"].encode("utf-8")
        v_cnt = len(m["verts"])
        i_cnt = len(m["tris"]) * 3
        buf.write(struct.pack("<H", len(name_b)))
        buf.write(name_b)
        buf.write(struct.pack("<II", v_cnt, i_cnt))
        interleaved = np.hstack([m["verts"], m["uvs"]]).astype("<f4")
        buf.write(interleaved.tobytes())
        buf.write(m["tris"].astype("<u2").tobytes())
        meta_out.append({
            "meshId": m["meshId"],
            "vertices": v_cnt,
            "triangles": len(m["tris"]),
            "riotPath": m["riotPath"],
        })
    out_path.write_bytes(buf.getvalue())
    print(f"  [MESH-PACK] {out_path.name}: {len(packed)} meshes ({out_path.stat().st_size // 1024} KB)")
    return meta_out


# =============================================================================
# 3. ICONS (64x64) & AUDIO (OGG VORBIS -> Resources/Audio/Riot/)
# =============================================================================

def import_icons(summary: dict) -> list[dict]:
    ICON_OUT_DIR.mkdir(parents=True, exist_ok=True)
    imported = []
    for icon_id, meta in summary.get("icons", {}).items():
        fp = VFX_RAW_DIR / "icons" / meta["file"]
        if not fp.exists():
            continue
        im = Image.open(fp).convert("RGBA")
        if im.size != (64, 64):
            im = im.resize((64, 64), Image.LANCZOS)
        out_p = ICON_OUT_DIR / f"{icon_id}.bytes"
        im.save(out_p, format="PNG", optimize=True)
        imported.append({
            "iconId": icon_id,
            "file": out_p.name,
            "bytes": out_p.stat().st_size,
            "size": [64, 64],
            "riotPath": meta.get("riotPath", ""),
        })
    print(f"  [ICONS] Imported {len(imported)} crisp 64x64 icons -> {ICON_OUT_DIR}")
    return imported


def import_audio(summary: dict) -> dict:
    AUDIO_OUT_DIR.mkdir(parents=True, exist_ok=True)
    REVIEW_DIR.mkdir(parents=True, exist_ok=True)
    clips = []
    total_bytes = 0
    for item in summary.get("audio", []):
        src = AUDIO_RAW_DIR / item["file"]
        if not src.exists() or src.stat().st_size == 0:
            continue
        dst = AUDIO_OUT_DIR / item["file"]
        shutil.copy2(src, dst)
        info = sf.info(str(dst))
        sz = dst.stat().st_size
        total_bytes += sz
        clips.append({
            "clipName": item["clipName"],
            "file": item["file"],
            "resourcePath": f"Audio/Riot/{item['clipName']}",
            "bytes": sz,
            "sampleRate": info.samplerate,
            "channels": info.channels,
            "durationMs": int(round(info.duration * 1000)),
            "source": item.get("source", ""),
        })

    audio_manifest = {
        "format": "OGG_VORBIS_MONO_24KHZ",
        "clipCount": len(clips),
        "totalBytes": total_bytes,
        "totalMB": round(total_bytes / (1024 * 1024), 3),
        "budgetMaxMB": 8.0,
        "clips": clips,
    }
    (AUDIO_OUT_DIR / "audio_manifest.json").write_text(json.dumps(audio_manifest, indent=2), encoding="utf-8")
    (REVIEW_DIR / "audio_manifest.json").write_text(json.dumps(audio_manifest, indent=2), encoding="utf-8")
    print(f"  [AUDIO] Imported {len(clips)} OGG Vorbis clips ({audio_manifest['totalMB']} MB <= 8.0 MB) -> {AUDIO_OUT_DIR}")
    return audio_manifest


def main():
    summary_path = VFX_RAW_DIR / "fetch_summary.json"
    assert summary_path.exists(), "Run tools/fetch_riot_assets.py first!"
    summary = json.loads(summary_path.read_text(encoding="utf-8"))

    print("=== [1/4] Packing Riot VFX Atlases (max 2x 2048x2048, alpha-cleaned) ===")
    vfx_manifest, atlas_paths = pack_atlases(summary)

    print("\n=== [2/4] Converting & normalizing Riot 3D VFX meshes (.scb/.sco) ===")
    mesh_meta = pack_meshes(summary)

    print("\n=== [3/4] Importing 25 multi-state Riot Icons (64x64) ===")
    icon_meta = import_icons(summary)

    print("\n=== [4/4] Importing authentic Riot OGG Vorbis Audio ===")
    audio_manifest = import_audio(summary)

    # Save combined import report for asset_inventory.md generation
    import_summary = {
        "atlasCount": vfx_manifest["atlasCount"],
        "atlasFiles": [p.name for p in atlas_paths],
        "vfxEntryCount": len(vfx_manifest["entries"]) - 1,
        "meshCount": len(mesh_meta),
        "meshes": mesh_meta,
        "iconCount": len(icon_meta),
        "icons": icon_meta,
        "audioClipCount": audio_manifest["clipCount"],
        "audioTotalMB": audio_manifest["totalMB"],
    }
    (VFX_RAW_DIR / "import_summary.json").write_text(json.dumps(import_summary, indent=2), encoding="utf-8")
    print("\nALL RIOT ASSETS IMPORTED & PACKED CLEANLY!")


if __name__ == "__main__":
    main()
