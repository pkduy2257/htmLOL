"""
Extracts & composes 100% authentic Riot champion VFX particle textures directly from local
League of Legends WAD archives (LeeSin, Yasuo, Zed) into Resources/VfxRiot/*.bytes,
plus a visual composed_sheet.png for direct inspection.
"""
import io
import math
import os
import struct
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
import zstandard as zstd

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import wadhash
from extract_riot_hud_and_dummy import decode_riot_tex

WAD_DIR = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions"
PREVIEW_DIR = r"D:\github-code\game test\artifacts\riot_vfx_preview"
OUT_DIR = r"D:\github-code\game test\client\MobaClient\Assets\Resources\VfxRiot"

dctx = zstd.ZstdDecompressor()
wad_cache = {}


def load_tex(champ: str, tex_path: str) -> Image.Image:
    wad_path = os.path.join(WAD_DIR, f"{champ}.wad.client")
    if champ not in wad_cache:
        entries = {}
        with open(wad_path, "rb") as f:
            f.seek(268)
            count = struct.unpack("<I", f.read(4))[0]
            for _ in range(count):
                h, off, csz, usz, ctype = struct.unpack("<QIIIB", f.read(21))
                f.seek(11, 1)
                entries[h] = (off, csz, usz, ctype)
        wad_cache[champ] = entries
    info = wad_cache[champ][wadhash.xxh64(tex_path.lower())]
    off, csz, usz, ctype = info
    with open(wad_path, "rb") as f:
        f.seek(off)
        raw = f.read(csz)
    if ctype == 3:
        data = dctx.decompress(raw, max_output_size=max(usz, 64 * 1024 * 1024))
    elif ctype == 52:
        with dctx.stream_reader(io.BytesIO(raw), read_across_frames=True) as r:
            data = r.read()
    else:
        data = raw
    im = decode_riot_tex(data)
    assert im is not None, f"Failed to decode {tex_path}"
    return im.convert("RGBA")


def black_to_alpha(im: Image.Image, gamma: float = 0.85, boost: float = 1.15) -> Image.Image:
    """Convert additive black-background texture into crisp transparent RGBA."""
    arr = np.array(im, dtype=np.float32) / 255.0
    rgb = arr[:, :, :3]
    orig_a = arr[:, :, 3]
    luma = np.max(rgb, axis=2) * orig_a
    a = np.clip((luma ** gamma) * boost, 0.0, 1.0)
    # Brighten color slightly where alpha is small to avoid dark fringes
    safe_a = np.maximum(a[:, :, None], 1e-4)
    out_rgb = np.clip(rgb / np.maximum(safe_a ** 0.35, 0.45), 0.0, 1.0)
    out = np.zeros_like(arr)
    out[:, :, :3] = out_rgb
    out[:, :, 3] = a
    return Image.fromarray((out * 255).astype(np.uint8), "RGBA")


def tint_luma(im: Image.Image, dark_rgb, bright_rgb, white_core: float = 0.45, alpha_boost: float = 1.2) -> Image.Image:
    """Colorize a Riot grayscale/alpha VFX texture into vivid multi-stop RGBA."""
    arr = np.array(im, dtype=np.float32) / 255.0
    val = np.max(arr[:, :, :3], axis=2) * arr[:, :, 3]
    val = np.clip(val * alpha_boost, 0.0, 1.0)
    d = np.array(dark_rgb, dtype=np.float32)
    b = np.array(bright_rgb, dtype=np.float32)
    t = np.clip(val * 1.15, 0.0, 1.0)[:, :, None]
    col = d * (1.0 - t) + b * t
    core = np.clip((val - 0.62) / 0.38, 0.0, 1.0)[:, :, None] * white_core
    col = col * (1.0 - core) + np.array([1.0, 1.0, 1.0], dtype=np.float32) * core
    out = np.zeros_like(arr)
    out[:, :, :3] = np.clip(col, 0.0, 1.0)
    out[:, :, 3] = np.clip(val, 0.0, 1.0)
    return Image.fromarray((out * 255).astype(np.uint8), "RGBA")


def save_vfx(im: Image.Image, name: str, preview_list: list):
    out_path = os.path.join(OUT_DIR, f"{name}.bytes")
    im.save(out_path, format="PNG", optimize=True)
    preview_list.append((name, im))
    print(f"  [VFX] {name}.bytes -> {im.size} ({os.path.getsize(out_path)//1024} KB)")


def build_leesin_q_frames(orb: Image.Image, trail: Image.Image, ring: Image.Image) -> list[Image.Image]:
    """Compose 4 animated Sonic Wave Q frames (256x128) strictly from Riot's authentic Lee Sin Q textures."""
    W, H = 256, 128
    orb_c = black_to_alpha(orb.resize((96, 96), Image.LANCZOS), 0.78, 1.35)
    # Tint orb slightly toward League's iconic bright cyan-gold Sonic Wave core
    o_arr = np.array(orb_c, dtype=np.float32) / 255.0
    o_val = o_arr[:, :, 3:4]
    cyan_tint = np.array([0.45, 0.94, 1.0], dtype=np.float32)
    gold_core = np.array([1.0, 0.96, 0.78], dtype=np.float32)
    o_arr[:, :, :3] = np.clip(o_arr[:, :, :3] * 0.45 + cyan_tint * 0.55 * (1.0 - o_val * 0.5) + gold_core * o_val * 0.55, 0.0, 1.0)
    orb_ready = Image.fromarray((o_arr * 255).astype(np.uint8), "RGBA")

    ring_c = tint_luma(ring.resize((94, 94), Image.LANCZOS), (0.12, 0.62, 1.0), (0.68, 0.96, 1.0), 0.55, 1.25)
    # Keep front leading crescent of the sonic ring
    r_arr = np.array(ring_c, dtype=np.float32)
    xs = np.linspace(-1.0, 1.0, 94)[None, :]
    crescent = np.clip((xs + 0.35) * 1.15, 0.15, 1.0)
    r_arr[:, :, 3] = np.clip(r_arr[:, :, 3] * crescent, 0, 255)
    ring_ready = Image.fromarray(r_arr.astype(np.uint8), "RGBA")

    trail_raw = trail.resize((210, 92), Image.LANCZOS)
    frames = []
    for fi in range(4):
        shift = int(fi * 210 / 4)
        t_arr = np.roll(np.array(trail_raw), shift, axis=1)
        # Taper tail smoothly toward the left (x=0) and merge cleanly into the head orb (x=196)
        x_taper = np.linspace(0.0, 1.0, 210)[None, :] ** 0.85
        x_head_fade = np.clip((210 - np.arange(210)) / 18.0, 0.0, 1.0)[None, :]
        mask = x_taper * x_head_fade
        t_im = tint_luma(Image.fromarray(t_arr, "RGBA"), (0.10, 0.58, 1.0), (0.58, 0.96, 1.0), 0.55, 1.45)
        ta = np.array(t_im, dtype=np.float32)
        ta[:, :, 3] = np.clip(ta[:, :, 3] * mask, 0, 255)
        t_im = Image.fromarray(ta.astype(np.uint8), "RGBA")

        canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        canvas.alpha_composite(t_im, (4, (H - 92) // 2))
        canvas.alpha_composite(ring_ready, (W - 102, (H - 94) // 2))
        canvas.alpha_composite(orb_ready, (W - 104, (H - 96) // 2))
        frames.append(canvas)
    return frames


def build_zed_e_ring(slash_tex: Image.Image) -> Image.Image:
    """Polar-wrap Riot's authentic zed_e_slash.tex strip into a razor-sharp 360-degree crimson Shadow Slash ring."""
    S = 256
    src = np.array(slash_tex.resize((256, 256), Image.LANCZOS), dtype=np.float32) / 255.0
    # Crop active top ribbon (rows 0..96 where the red slash lives)
    ribbon = src[:110, :, :]
    rh, rw, _ = ribbon.shape

    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    cx = cy = (S - 1) * 0.5
    dx, dy = (xx - cx) / (S * 0.5), (yy - cy) / (S * 0.5)
    r = np.sqrt(dx * dx + dy * dy)
    ang = (np.arctan2(dy, dx) + math.pi) / (2.0 * math.pi)  # 0..1

    # Map ring band r in [0.42..0.98] -> ribbon rows
    u = ((ang * 2.0) % 1.0 * (rw - 1)).astype(np.int32)
    v_norm = np.clip((0.98 - r) / 0.56, 0.0, 1.0)
    v = (v_norm * (rh - 1)).astype(np.int32)
    inside = (r >= 0.38) & (r <= 0.99)

    sampled = ribbon[v, u]
    # Add crisp purple-crimson shadow rim
    luma = np.max(sampled[:, :, :3], axis=2) * np.maximum(sampled[:, :, 3], 0.25)
    ring_env = np.exp(-((r - 0.78) / 0.16) ** 2) * inside
    alpha = np.clip((luma * 2.4 + ring_env * 0.55) * inside, 0.0, 1.0)

    out = np.zeros((S, S, 4), dtype=np.float32)
    out[:, :, 0] = np.clip(0.85 + luma * 0.35, 0.0, 1.0)
    out[:, :, 1] = np.clip(0.08 + luma * 0.22, 0.0, 1.0)
    out[:, :, 2] = np.clip(0.18 + (1.0 - luma) * 0.25, 0.0, 1.0)
    out[:, :, 3] = alpha
    return Image.fromarray((out * 255).astype(np.uint8), "RGBA")


def build_yasuo_wall_curtain(wall1: Image.Image, wall2: Image.Image) -> Image.Image:
    """Compose Riot's authentic yasuo_w_windwall_main + main_02 into a seamless vertical flowing wind curtain."""
    w2 = black_to_alpha(wall2.resize((256, 256), Image.LANCZOS), 0.75, 1.35)
    w1 = black_to_alpha(wall1.resize((256, 256), Image.LANCZOS), 0.75, 1.25)
    canvas = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    canvas.alpha_composite(w2, (0, 0))
    canvas.alpha_composite(w1, (0, 0))
    # Feather top & bottom softly so curtain edge blends into air with zero box borders
    arr = np.array(canvas, dtype=np.float32)
    ys = np.linspace(0.0, 1.0, 256)[:, None]
    v_env = np.clip(ys / 0.14, 0.0, 1.0) * np.clip((1.0 - ys) / 0.24, 0.0, 1.0)
    arr[:, :, 3] = np.clip(arr[:, :, 3] * v_env, 0, 255)
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def main():
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    os.makedirs(OUT_DIR, exist_ok=True)
    preview = []

    print("Loading authentic Riot particle textures from champion WADs...")
    ls_orb = load_tex("LeeSin", "assets/characters/leesin/skins/base/particles/base_leesin_q_mis_orb_02.tex")
    ls_trail = load_tex("LeeSin", "assets/characters/leesin/skins/base/particles/base_leesin_q_mis_trail.tex")
    ls_ring = load_tex("LeeSin", "assets/characters/leesin/skins/base/particles/leesin_base_e_shockring.tex")
    ls_mark = load_tex("LeeSin", "assets/characters/leesin/skins/base/particles/base_leesin_q_mark_01.tex")
    ls_dragon = load_tex("LeeSin", "assets/characters/leesin/skins/base/particles/base_leesin_e_magicdragon.tex")
    ls_wfloor = load_tex("LeeSin", "assets/characters/leesin/skins/base/particles/base_leesin_w_cas_floor.tex")

    ya_w1 = load_tex("Yasuo", "assets/characters/yasuo/skins/base/particles/yasuo_w_windwall_main.tex")
    ya_w2 = load_tex("Yasuo", "assets/characters/yasuo/skins/base/particles/yasuo_w_windwall_main_02.tex")
    ya_q = load_tex("Yasuo", "assets/characters/yasuo/skins/base/particles/yasuo_q_sword.tex")
    ya_torn = load_tex("Yasuo", "assets/characters/yasuo/skins/base/particles/yasuo_q_tornado_blast.tex")

    zd_e = load_tex("Zed", "assets/characters/zed/skins/base/particles/zed_e_slash.tex")
    zd_r = load_tex("Zed", "assets/characters/zed/skins/base/particles/zed_r_marker.tex")
    zd_w = load_tex("Zed", "assets/characters/zed/skins/base/particles/zed_shadowswirls.tex")

    # 1. Lee Sin Q Sonic Wave (4 animated frames)
    q_frames = build_leesin_q_frames(ls_orb, ls_trail, ls_ring)
    for i, fr in enumerate(q_frames):
        save_vfx(fr, f"riot_leesin_q_{i}", preview)

    # 2. Lee Sin Q Mark (official eye/crescent mark)
    mark_glow = tint_luma(ls_mark.resize((128, 128), Image.LANCZOS), (0.14, 0.72, 1.0), (0.85, 0.98, 1.0), 0.7, 1.15)
    save_vfx(mark_glow, "riot_leesin_q_mark", preview)

    # 3. Lee Sin E Dragon Tempest ground emblem (512 -> 256 crisp gold-orange dragon circle)
    dragon_im = tint_luma(ls_dragon.resize((256, 256), Image.LANCZOS), (0.85, 0.34, 0.05), (1.0, 0.84, 0.32), 0.55, 1.45)
    save_vfx(dragon_im, "riot_leesin_e_dragon", preview)

    # 4. Universal Riot Shockwave/Aura Ring (white alpha-from-luma so Unity tints to any spell color!)
    ring_clean = tint_luma(ls_wfloor.resize((256, 256), Image.LANCZOS), (0.85, 0.92, 1.0), (1.0, 1.0, 1.0), 0.85, 1.55)
    save_vfx(ring_clean, "riot_ring_aura", preview)

    # 5. Yasuo W Wind Wall curtain (official yasuo_w_windwall_main + main_02)
    wall_im = build_yasuo_wall_curtain(ya_w1, ya_w2)
    save_vfx(wall_im, "riot_yasuo_windwall", preview)

    # 6. Yasuo Q Steel Tempest thrust blade (official yasuo_q_sword)
    q_sword = black_to_alpha(ya_q.resize((256, 128), Image.LANCZOS), 0.72, 1.4)
    save_vfx(q_sword, "riot_yasuo_q_sword", preview)

    # 7. Yasuo Q3 Tornado wind blast burst (official yasuo_q_tornado_blast)
    torn_im = black_to_alpha(ya_torn.resize((192, 192), Image.LANCZOS), 0.75, 1.3)
    save_vfx(torn_im, "riot_yasuo_tornado_blast", preview)

    # 8. Zed E Shadow Slash 360 ring (polar-wrapped from official zed_e_slash)
    zed_e_im = build_zed_e_ring(zd_e)
    save_vfx(zed_e_im, "riot_zed_e_ring", preview)

    # 9. Zed R Death Mark (official zed_r_marker)
    zed_r_im = black_to_alpha(zd_r.resize((128, 128), Image.LANCZOS), 0.78, 1.35)
    save_vfx(zed_r_im, "riot_zed_r_mark", preview)

    # 10. Zed W Shadow Wisp (official zed_shadowswirls tinted deep crimson-violet)
    zed_w_im = tint_luma(zd_w.resize((128, 128), Image.LANCZOS), (0.34, 0.08, 0.45), (0.95, 0.16, 0.26), 0.25, 1.35)
    save_vfx(zed_w_im, "riot_zed_shadow_wisp", preview)

    # Build composed contact sheet for direct visual verification
    cols = 5
    rows = (len(preview) + cols - 1) // cols
    cell = 200
    sheet = Image.new("RGBA", (cols * cell, rows * (cell + 26)), (18, 22, 28, 255))
    draw = ImageDraw.Draw(sheet)
    for idx, (name, im) in enumerate(preview):
        r, c = divmod(idx, cols)
        x0, y0 = c * cell, r * (cell + 26)
        thumb = im.copy()
        thumb.thumbnail((cell - 16, cell - 16), Image.LANCZOS)
        draw.rectangle([x0 + 4, y0 + 4, x0 + cell - 5, y0 + cell - 5], fill=(12, 18, 16, 255), outline=(70, 88, 100, 255))
        tx = x0 + (cell - thumb.width) // 2
        ty = y0 + (cell - thumb.height) // 2
        sheet.alpha_composite(thumb, (tx, ty))
        draw.text((x0 + 8, y0 + cell + 4), f"{name}", fill=(240, 225, 180, 255))
    sheet_path = os.path.join(PREVIEW_DIR, "composed_sheet.png")
    sheet.save(sheet_path)
    print(f"Saved composed sheet: {sheet_path}")


if __name__ == "__main__":
    main()
