"""
Generate & compose 10 crisp Riot-derived weapon basic-attack VFX textures
into client/MobaClient/Assets/Resources/VfxRiot/*.bytes and a visual contact sheet.
"""
import os
import sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from extract_riot_vfx_textures import load_tex, tint_luma, save_vfx

VFX_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\VfxRiot"
PREVIEW_DIR = r"D:\github-code\game test\artifacts\weapon_vfx_preview"


def feather_edges(im: Image.Image, start_r: float = 0.82, end_r: float = 0.98) -> Image.Image:
    """Applies a smooth radial alpha feather near the quad boundary so no rectangular cutoff ever shows."""
    arr = np.array(im.convert("RGBA"), dtype=np.float32) / 255.0
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    cx = (xx / (w - 1)) * 2.0 - 1.0
    cy = (yy / (h - 1)) * 2.0 - 1.0
    r = np.sqrt(cx * cx + cy * cy)
    fade = np.clip((end_r - r) / max(1e-4, end_r - start_r), 0.0, 1.0)
    fade = fade * fade * (3.0 - 2.0 * fade)  # smoothstep
    arr[:, :, 3] *= fade
    return Image.fromarray((np.clip(arr, 0.0, 1.0) * 255).astype(np.uint8), "RGBA")


def composite_add(a: Image.Image, b: Image.Image) -> Image.Image:
    aa = np.array(a.convert("RGBA"), dtype=np.float32) / 255.0
    bb = np.array(b.convert("RGBA"), dtype=np.float32) / 255.0
    rgb = np.clip(aa[:, :, :3] + bb[:, :, :3], 0.0, 1.0)
    alp = np.clip(aa[:, :, 3] + bb[:, :, 3] * (1.0 - aa[:, :, 3] * 0.45), 0.0, 1.0)
    out = np.concatenate([rgb, alp[:, :, None]], axis=2)
    return feather_edges(Image.fromarray((out * 255).astype(np.uint8), "RGBA"), 0.84, 0.985)


def make_crescent_slash(
    size: int,
    inner_r: float,
    outer_r: float,
    arc_deg: float,
    dark_rgb,
    bright_rgb,
    white_core: float = 0.72,
    double_blade: bool = False,
    noise_im: Image.Image = None,
) -> Image.Image:
    """2x supersampled League-style 3D weapon swing crescent arc with silky anti-aliased cutting edge."""
    ss = size * 2
    yy, xx = np.mgrid[0:ss, 0:ss].astype(np.float32)
    cx = (xx / (ss - 1)) * 2.0 - 1.0
    cy = (yy / (ss - 1)) * 2.0 - 1.0
    r = np.sqrt(cx * cx + cy * cy)
    ang = np.arctan2(cy, cx)  # 0 = +X forward

    half_rad = np.deg2rad(arc_deg * 0.5)
    u = (ang + half_rad) / (2.0 * half_rad)
    in_arc = (u >= 0.0) & (u <= 1.0)
    u_c = np.clip(u, 0.0, 1.0)
    ang_env = np.where(in_arc, (u_c ** 0.72) * np.clip((1.0 - u_c) * 6.5, 0.0, 1.0), 0.0)

    taper_inner = inner_r + (outer_r - inner_r) * (0.48 * (1.0 - u_c) ** 1.35)
    rad_u = (r - taper_inner) / np.maximum(1e-4, outer_r - taper_inner)
    in_rad = (rad_u >= 0.0) & (rad_u <= 1.0)
    rad_c = np.clip(rad_u, 0.0, 1.0)
    rad_env = np.where(in_rad, (rad_c ** 1.35) * np.clip((1.0 - rad_c) * 5.2, 0.0, 1.0), 0.0)
    edge_ridge = np.where(in_rad, np.exp(-((rad_c - 0.84) / 0.085) ** 2), 0.0)

    val = ang_env * (rad_env * 0.95 + edge_ridge * 0.78)

    if double_blade:
        r2_in = inner_r * 0.68
        r2_out = inner_r * 1.06
        rad2 = (r - r2_in) / max(1e-4, (r2_out - r2_in))
        in2 = (rad2 >= 0.0) & (rad2 <= 1.0)
        rad2_c = np.clip(rad2, 0.0, 1.0)
        env2 = np.where(in2, (rad2_c ** 1.2) * np.clip((1.0 - rad2_c) * 4.5, 0.0, 1.0), 0.0)
        ridge2 = np.where(in2, np.exp(-((rad2_c - 0.82) / 0.09) ** 2), 0.0)
        val = np.clip(val + ang_env * (env2 * 0.78 + ridge2 * 0.60), 0.0, 1.0)

    if noise_im is not None:
        n_arr = np.array(noise_im.convert("RGBA").resize((ss, ss), Image.LANCZOS), dtype=np.float32) / 255.0
        n_luma = np.max(n_arr[:, :, :3], axis=2)
        if float(np.max(n_luma)) > 0.05:
            val = np.clip(val * (0.80 + 0.36 * n_luma), 0.0, 1.0)

    # Smooth circular edge feathering so quad borders are never visible
    border_fade = np.clip((0.985 - r) / 0.045, 0.0, 1.0)
    val = np.clip(val * 1.32, 0.0, 1.0) * border_fade
    d = np.array(dark_rgb, dtype=np.float32)
    b = np.array(bright_rgb, dtype=np.float32)
    t = np.clip(val * 1.15, 0.0, 1.0)[:, :, None]
    col = d * (1.0 - t) + b * t
    core = np.clip((val - 0.52) / 0.48, 0.0, 1.0)[:, :, None] * white_core
    col = col * (1.0 - core) + np.array([1.0, 1.0, 1.0], dtype=np.float32) * core
    out = np.concatenate([np.clip(col, 0.0, 1.0), val[:, :, None]], axis=2)
    hi = Image.fromarray((out * 255).astype(np.uint8), "RGBA")
    return hi.resize((size, size), Image.LANCZOS)


def make_cross_slash(size: int, angles_deg: list[float], dark_rgb, bright_rgb, white_core: float = 0.78, thickness: float = 0.085) -> Image.Image:
    """2x supersampled diagonal sword/blade impact slash lines with silky anti-aliased hot core."""
    ss = size * 2
    yy, xx = np.mgrid[0:ss, 0:ss].astype(np.float32)
    cx = (xx / (ss - 1)) * 2.0 - 1.0
    cy = (yy / (ss - 1)) * 2.0 - 1.0
    r = np.sqrt(cx * cx + cy * cy)
    val = np.zeros((ss, ss), dtype=np.float32)
    for deg in angles_deg:
        rad = np.deg2rad(deg)
        ca, sa = np.cos(rad), np.sin(rad)
        along = cx * ca + cy * sa
        perp = -cx * sa + cy * ca
        len_env = np.clip(1.0 - (along / 0.90) ** 2, 0.0, 1.0) ** 1.1
        w = thickness * (0.28 + 0.72 * len_env)
        line = np.exp(-((perp / np.maximum(w, 1e-4)) ** 2)) * len_env
        val = np.maximum(val, line)
    border_fade = np.clip((0.985 - r) / 0.045, 0.0, 1.0)
    val = np.clip(val * 1.30, 0.0, 1.0) * border_fade
    d = np.array(dark_rgb, dtype=np.float32)
    b = np.array(bright_rgb, dtype=np.float32)
    t = np.clip(val * 1.15, 0.0, 1.0)[:, :, None]
    col = d * (1.0 - t) + b * t
    core = np.clip((val - 0.48) / 0.52, 0.0, 1.0)[:, :, None] * white_core
    col = col * (1.0 - core) + np.array([1.0, 1.0, 1.0], dtype=np.float32) * core
    out = np.concatenate([np.clip(col, 0.0, 1.0), val[:, :, None]], axis=2)
    hi = Image.fromarray((out * 255).astype(np.uint8), "RGBA")
    return hi.resize((size, size), Image.LANCZOS)


def load_any(champ: str, candidates: list[str], size):
    for p in candidates:
        try:
            return load_tex(champ, p).resize(size, Image.LANCZOS)
        except Exception:
            continue
    return None


def main():
    os.makedirs(VFX_OUT, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    previews = []
    TEX_SIZE = 384

    # 1. LEE SIN (Martial arts punch/kick golden-amber shockwaves)
    ls_hit = load_any("LeeSin", ["ASSETS/Characters/LeeSin/Skins/Base/Particles/LeeSin_Base_BA_hiteffect.tex"], (TEX_SIZE, TEX_SIZE))
    ls_nova = load_any("LeeSin", ["ASSETS/Characters/LeeSin/Skins/Base/Particles/LeeSin_Base_BA_blast_nova_bunny_04.tex"], (TEX_SIZE, TEX_SIZE))
    ls_trail = load_any("LeeSin", ["ASSETS/Characters/LeeSin/Skins/Base/Particles/Leesin_Base_R_Kick_Trail.tex"], (TEX_SIZE, TEX_SIZE))
    ls_bolts = load_any("LeeSin", ["ASSETS/Characters/LeeSin/Skins/Base/Particles/Leesin_Base_R_Hit_Bolts.tex"], (TEX_SIZE, TEX_SIZE))

    ls_hit_col = tint_luma(ls_hit, (0.95, 0.42, 0.08), (1.0, 0.88, 0.42), white_core=0.65, alpha_boost=1.35)
    ls_nova_col = tint_luma(ls_nova, (0.90, 0.36, 0.06), (1.0, 0.82, 0.35), white_core=0.55, alpha_boost=1.20)
    save_vfx(composite_add(ls_nova_col, ls_hit_col), "riot_leesin_aa_hit", previews)

    ls_swing_col = make_crescent_slash(
        TEX_SIZE, inner_r=0.38, outer_r=0.88, arc_deg=128.0,
        dark_rgb=(0.95, 0.34, 0.05), bright_rgb=(1.0, 0.84, 0.36), white_core=0.68,
        double_blade=False, noise_im=ls_trail,
    )
    save_vfx(ls_swing_col, "riot_leesin_aa_swing", previews)

    ls_bolts_col = tint_luma(ls_bolts, (1.0, 0.35, 0.04), (1.0, 0.92, 0.50), white_core=0.72, alpha_boost=1.40)
    save_vfx(composite_add(ls_nova_col, ls_bolts_col), "riot_leesin_crit", previews)

    # 2. YASUO (Katana steel-wind cyan/silver crescent & diagonal slashes)
    yas_trail = load_any("Yasuo", ["ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_Basic_attack_trail.tex"], (TEX_SIZE, TEX_SIZE))
    yas_slash = load_any("Yasuo", ["ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_basic_attack_impact_slash.tex"], (TEX_SIZE, TEX_SIZE))
    yas_crit_b = load_any("Yasuo", ["ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_base_BA_Crit_blast.tex"], (TEX_SIZE, TEX_SIZE))
    yas_crit_f = load_any("Yasuo", ["ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_base_BA_Crit_flare.tex"], (TEX_SIZE, TEX_SIZE))
    yas_wring = load_any("Yasuo", ["ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_basic_attack_wind_ring_02.tex"], (TEX_SIZE, TEX_SIZE))

    yas_swing_col = make_crescent_slash(
        TEX_SIZE, inner_r=0.44, outer_r=0.92, arc_deg=158.0,
        dark_rgb=(0.16, 0.66, 0.98), bright_rgb=(0.82, 0.96, 1.0), white_core=0.82,
        double_blade=False, noise_im=yas_trail,
    )
    save_vfx(yas_swing_col, "riot_yasuo_aa_swing", previews)

    yas_hit_ring = tint_luma(yas_slash, (0.18, 0.70, 1.0), (0.85, 0.98, 1.0), white_core=0.65, alpha_boost=1.35)
    yas_hit_cut = make_cross_slash(TEX_SIZE, [34.0], (0.20, 0.72, 1.0), (0.90, 0.99, 1.0), white_core=0.85, thickness=0.072)
    save_vfx(composite_add(yas_hit_ring, yas_hit_cut), "riot_yasuo_aa_hit", previews)

    yas_c = tint_luma(yas_crit_b if yas_crit_b is not None else yas_slash, (0.14, 0.66, 1.0), (0.86, 0.98, 1.0), white_core=0.78, alpha_boost=1.35)
    if yas_crit_f is not None:
        yas_c = composite_add(yas_c, tint_luma(yas_crit_f, (0.42, 0.86, 1.0), (1.0, 1.0, 1.0), white_core=0.82, alpha_boost=1.30))
    if yas_wring is not None:
        yas_c = composite_add(yas_c, tint_luma(yas_wring, (0.18, 0.68, 0.96), (0.78, 0.96, 1.0), white_core=0.40, alpha_boost=1.10))
    yas_c_cut = make_cross_slash(TEX_SIZE, [32.0, -28.0], (0.20, 0.74, 1.0), (0.95, 1.0, 1.0), white_core=0.88, thickness=0.066)
    save_vfx(composite_add(yas_c, yas_c_cut), "riot_yasuo_crit", previews)

    # 3. ZED (Twin gauntlet blades crimson/shadow slashes & Contempt for the Weak passive)
    zed_slash = load_any("Zed", ["ASSETS/Characters/Zed/Skins/Base/Particles/zed_basicatk_slashadd.tex"], (TEX_SIZE, TEX_SIZE))
    zed_crit_a = load_any("Zed", ["ASSETS/Characters/Zed/Skins/Base/Particles/zed_atk_critadd.tex"], (TEX_SIZE, TEX_SIZE))
    zed_ult_s = load_any("Zed", ["ASSETS/Characters/Zed/Skins/Base/Particles/zed_basicatk_slashult.tex"], (TEX_SIZE, TEX_SIZE))

    zed_swing_col = make_crescent_slash(
        TEX_SIZE, inner_r=0.46, outer_r=0.90, arc_deg=142.0,
        dark_rgb=(0.45, 0.04, 0.16), bright_rgb=(1.0, 0.20, 0.26), white_core=0.68,
        double_blade=True, noise_im=zed_slash,
    )
    save_vfx(zed_swing_col, "riot_zed_aa_swing", previews)

    zed_hit_col = make_cross_slash(TEX_SIZE, [38.0, -32.0], (0.48, 0.04, 0.18), (1.0, 0.24, 0.28), white_core=0.72, thickness=0.070)
    save_vfx(zed_hit_col, "riot_zed_aa_hit", previews)

    zed_c_base = tint_luma(zed_crit_a, (0.52, 0.04, 0.16), (1.0, 0.22, 0.28), white_core=0.68, alpha_boost=1.35) if zed_crit_a else None
    zed_c_x = make_cross_slash(TEX_SIZE, [42.0, -42.0], (0.58, 0.04, 0.16), (1.0, 0.24, 0.26), white_core=0.84, thickness=0.084)
    save_vfx(composite_add(zed_c_base, zed_c_x) if zed_c_base else zed_c_x, "riot_zed_crit", previews)

    zed_p_base = tint_luma(zed_ult_s, (0.34, 0.06, 0.44), (1.0, 0.16, 0.28), white_core=0.62, alpha_boost=1.40) if zed_ult_s else None
    zed_p_star = make_cross_slash(TEX_SIZE, [0.0, 45.0, 90.0, -45.0], (0.38, 0.06, 0.46), (1.0, 0.22, 0.34), white_core=0.80, thickness=0.074)
    save_vfx(composite_add(zed_p_base, zed_p_star) if zed_p_base else zed_p_star, "riot_zed_passive", previews)

    cols = 5
    rows = (len(previews) + cols - 1) // cols
    cell = 200
    sheet = Image.new("RGBA", (cols * cell, rows * cell), (18, 22, 28, 255))
    for i, (name, im) in enumerate(previews):
        r, c = divmod(i, cols)
        thumb = im.copy()
        thumb.thumbnail((cell - 16, cell - 16), Image.LANCZOS)
        ox = c * cell + (cell - thumb.width) // 2
        oy = r * cell + (cell - thumb.height) // 2
        sheet.alpha_composite(thumb, (ox, oy))
    sheet_path = os.path.join(PREVIEW_DIR, "weapon_vfx_sheet.png")
    sheet.save(sheet_path)
    print(f"Saved -> {sheet_path}")


if __name__ == "__main__":
    main()
