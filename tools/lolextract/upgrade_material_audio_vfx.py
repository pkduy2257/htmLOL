"""
Upgrade weapon basic-attack SFX to crisp 44.1 kHz studio fidelity with multi-variations
for every target surface material (Flesh, Stone, Metal, Wood, Shield) directly from local
League of Legends WAD archives, plus generate 4 crisp material-impact VFX textures
(Stone debris/dust, Metal sparks, Wood splinters, Energy Shield ripple) and preview sheet.
"""
import io
import math
import os
import struct
import subprocess
import sys
import tempfile
import wave
import numpy as np
from PIL import Image
import soundfile as sf

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import extract_wwise_vo as wvo
import extract_riot_sfx_and_foliage as sfx
import extract_weapon_sfx_and_vfx as wex
from extract_riot_vfx_textures import save_vfx

AUDIO_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Audio"
VFX_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\VfxRiot"
PREVIEW_DIR = r"D:\github-code\game test\artifacts\weapon_vfx_preview"

TARGET_SR = 44100


def resample_high_quality(mono: np.ndarray, src_sr: int, dst_sr: int) -> np.ndarray:
    """Polyphase / FFT-accurate resampling preserving crisp 10-20 kHz metallic & stone transients."""
    if src_sr == dst_sr or len(mono) < 4:
        return mono.astype(np.float32)
    # Frequency-domain zero-padded / truncated resampling (brickwall anti-aliased, zero linear dulling!)
    n_in = len(mono)
    n_out = max(1, int(round(n_in * dst_sr / src_sr)))
    spec = np.fft.rfft(mono.astype(np.float64))
    out_spec = np.zeros(n_out // 2 + 1, dtype=np.complex128)
    copy_bins = min(len(spec), len(out_spec))
    out_spec[:copy_bins] = spec[:copy_bins] * (n_out / float(n_in))
    return np.fft.irfft(out_spec, n=n_out).astype(np.float32)


def decode_wem_hq(wem_bytes: bytes, max_seconds: float = 1.4) -> np.ndarray:
    with tempfile.TemporaryDirectory() as td:
        in_p = os.path.join(td, "in.wem")
        out_p = os.path.join(td, "out.wav")
        with open(in_p, "wb") as wf:
            wf.write(wem_bytes)
        res = subprocess.run([wvo.VGMSTREAM_EXE, "-o", out_p, in_p], capture_output=True)
        if res.returncode != 0 or not os.path.exists(out_p):
            raise RuntimeError(f"vgmstream failed: {res.stderr.decode(errors='ignore')}")
        samples, sr = sf.read(out_p, dtype="float32", always_2d=True)
    mono = samples.mean(axis=1)
    mono = resample_high_quality(mono, sr, TARGET_SR)
    max_samples = int(TARGET_SR * max_seconds)
    if len(mono) > max_samples:
        mono = mono[:max_samples]
    return mono


def shape_material_clarity(mono: np.ndarray, material: str) -> np.ndarray:
    """
    Subtle acoustic mastering EQ per surface material so players instantly distinguish
    Flesh (punchy low-mid), Stone (heavy crumble + crisp crack), Metal (ringing steel sheen),
    Wood (hollow woody knock), and Shield (crystalline resonant hum) even in dense teamfights.
    """
    if len(mono) < 128:
        return mono
    spec = np.fft.rfft(mono.astype(np.float64))
    freqs = np.fft.rfftfreq(len(mono), 1.0 / TARGET_SR)
    gain = np.ones_like(freqs)

    if material == "flesh":
        # Punchy chest thump (120-350 Hz) + clear transient bite (2.5-6 kHz)
        gain *= 1.0 + 0.22 * np.exp(-((np.log2(np.maximum(freqs, 20.0) / 200.0)) / 0.75) ** 2)
        gain *= 1.0 + 0.16 * np.exp(-((np.log2(np.maximum(freqs, 20.0) / 4200.0)) / 0.85) ** 2)
    elif material == "stone":
        # Heavy rocky thud (70-190 Hz) + dry stone fracture crack (1.8-4.5 kHz)
        gain *= 1.0 + 0.42 * np.exp(-((np.log2(np.maximum(freqs, 20.0) / 115.0)) / 0.65) ** 2)
        gain *= 1.0 + 0.30 * np.exp(-((np.log2(np.maximum(freqs, 20.0) / 2800.0)) / 0.70) ** 2)
    elif material == "metal":
        # Bright steel ring & clang (4.5-14 kHz), slight low trim so metallic clang cuts through
        gain *= 0.86 + 0.14 * np.clip(freqs / 400.0, 0.0, 1.0)
        gain *= 1.0 + 0.55 * np.exp(-((np.log2(np.maximum(freqs, 20.0) / 7200.0)) / 0.90) ** 2)
    elif material == "wood":
        # Hollow wooden body resonance (450-1150 Hz) + crisp dry knock (2.2-3.5 kHz)
        gain *= 1.0 + 0.48 * np.exp(-((np.log2(np.maximum(freqs, 20.0) / 740.0)) / 0.55) ** 2)
        gain *= 1.0 + 0.25 * np.exp(-((np.log2(np.maximum(freqs, 20.0) / 2600.0)) / 0.55) ** 2)
    elif material == "crit":
        # Big punch + razor-sharp high sheen
        gain *= 1.0 + 0.28 * np.exp(-((np.log2(np.maximum(freqs, 20.0) / 140.0)) / 0.75) ** 2)
        gain *= 1.0 + 0.42 * np.exp(-((np.log2(np.maximum(freqs, 20.0) / 6000.0)) / 0.95) ** 2)

    shaped = np.fft.irfft(spec * gain, n=len(mono)).astype(np.float32)
    # Trim leading dead silence so hit sounds trigger with razor-sharp 0ms responsiveness
    peak = float(np.max(np.abs(shaped)))
    if peak > 1e-4:
        above = np.where(np.abs(shaped) >= peak * 0.025)[0]
        if len(above) > 0 and above[0] > 80:
            trim = max(0, int(above[0]) - 64)
            shaped = shaped[trim:]
    return shaped


def save_hq_audio(name: str, mono: np.ndarray):
    data = wex.encode_wav_bytes(mono, TARGET_SR)
    out_path = os.path.join(AUDIO_OUT, name + ".bytes")
    with open(out_path, "wb") as f:
        f.write(data)
    dur_ms = int(round(len(mono) * 1000.0 / TARGET_SR))
    print(f"  [HD 44k] {name}.bytes ({len(data)//1024} KB, {dur_ms} ms)")


def extract_champion_hq(slug: str, wad_path: str, cast_events: list[str], hit_event: str, crit_cast: str, crit_hit: str, shield_events: list[str] = None):
    print(f"\n=== Mastering HD 44.1kHz Material SFX: {slug.upper()} ===")
    wems, objs = sfx.load_wad_wwise_safe(wad_path)

    # 1. Weapon swings (OnCast) x3 at 44.1kHz
    cast_pool = []
    for ev in cast_events:
        for wid in wvo.resolve_event_wems(ev, objs, wems):
            if wid not in cast_pool:
                cast_pool.append(wid)
    for i, wid in enumerate(cast_pool[:3], start=1):
        w = shape_material_clarity(decode_wem_hq(wems[wid], max_seconds=0.85), "flesh")
        save_hq_audio(f"sfx_{slug}_aa_cast_{i}", w)

    # 2. OnHit per material: Flesh x3, Stone x2, Metal x2, Wood x2
    base_wems, by_mat = wex.resolve_material_wems(hit_event, objs, wems)
    flesh_ids = by_mat["flesh"] or base_wems
    for i in range(min(3, len(flesh_ids))):
        m_wave = decode_wem_hq(wems[flesh_ids[i]], max_seconds=1.0)
        if base_wems:
            b_wave = decode_wem_hq(wems[base_wems[i % len(base_wems)]], max_seconds=1.0)
            m_wave = wex.mix_layers(b_wave, m_wave, 0.72, 0.88)
        m_wave = shape_material_clarity(m_wave, "flesh")
        save_hq_audio(f"sfx_{slug}_aa_{i+1}", m_wave)
        if i == 0:
            save_hq_audio(f"sfx_{slug}_aa", m_wave)

    for mat in ("stone", "metal", "wood"):
        ids = by_mat[mat]
        for i in range(min(2, len(ids))):
            m_wave = decode_wem_hq(wems[ids[i]], max_seconds=1.05)
            if base_wems:
                # Keep base weapon layer subtle (0.38) so surface material (stone/metal/wood) dominates cleanly!
                b_wave = decode_wem_hq(wems[base_wems[i % len(base_wems)]], max_seconds=1.05)
                m_wave = wex.mix_layers(b_wave, m_wave, 0.38, 0.96)
            m_wave = shape_material_clarity(m_wave, mat)
            save_hq_audio(f"sfx_{slug}_aa_{mat}_{i+1}", m_wave)
            if i == 0:
                save_hq_audio(f"sfx_{slug}_aa_{mat}", m_wave)

    # 3. Critical strikes x2 at 44.1kHz
    c_base, c_mat = wex.resolve_material_wems(crit_hit, objs, wems)
    c_hit_ids = c_mat["flesh"] or c_base or wvo.resolve_event_wems(crit_hit, objs, wems)
    c_cast_ids = wvo.resolve_event_wems(crit_cast, objs, wems)
    for i in range(min(2, len(c_hit_ids))):
        h_wave = decode_wem_hq(wems[c_hit_ids[i]], max_seconds=1.2)
        if c_base and c_hit_ids is not c_base:
            b_wave = decode_wem_hq(wems[c_base[i % len(c_base)]], max_seconds=1.2)
            h_wave = wex.mix_layers(b_wave, h_wave, 0.75, 0.85)
        if c_cast_ids:
            sw = decode_wem_hq(wems[c_cast_ids[i % len(c_cast_ids)]], max_seconds=1.2)
            h_wave = wex.mix_layers(h_wave, sw, 0.90, 0.42)
        h_wave = shape_material_clarity(h_wave, "crit")
        save_hq_audio(f"sfx_{slug}_crit_{i+1}", h_wave)
        if i == 0:
            save_hq_audio(f"sfx_{slug}_crit", h_wave)

    # 4. Shield absorb hit sound (extracted from Yasuo/LeeSin shield Wwise bank)
    if shield_events:
        for ev in shield_events:
            ids = wvo.resolve_event_wems(ev, objs, wems)
            if ids:
                sw = shape_material_clarity(decode_wem_hq(wems[ids[0]], max_seconds=0.85), "metal")
                save_hq_audio("sfx_shield_hit", sw)
                break


def make_material_vfx_textures():
    """Generate 4 crisp 2x supersampled (768->384) surface-material impact textures for Stone, Metal, Wood, and Shield."""
    print("\n=== Generating 2x Supersampled (384x384) Material-Impact VFX Textures ===")
    os.makedirs(VFX_OUT, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    previews = []
    out_size = 384
    size = out_size * 2  # 768x768 supersampled render -> downscale LANCZOS to 384x384
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    cx = (xx / (size - 1)) * 2.0 - 1.0
    cy = (yy / (size - 1)) * 2.0 - 1.0
    r = np.sqrt(cx * cx + cy * cy)
    ang = np.arctan2(cy, cx)
    edge_fade = np.clip((0.985 - r) / 0.045, 0.0, 1.0)

    # 1. STONE (Petricite rock chunks + radial fracture cracks + pale stone dust cloud)
    dust = np.exp(-((r / 0.58) ** 2)) * 0.55
    cracks = np.zeros_like(r)
    for k in range(7):
        a0 = k * (2.0 * math.pi / 7.0) + 0.25
        da = np.abs(np.arctan2(np.sin(ang - a0), np.cos(ang - a0)))
        wobble = 0.04 * np.sin(r * 16.0 + k * 2.1)
        cracks = np.maximum(cracks, np.exp(-(((da + wobble) * np.maximum(r, 0.12)) / 0.030) ** 2) * np.clip(1.0 - r / 0.92, 0.0, 1.0))
    chips = np.zeros_like(r)
    rng = np.random.default_rng(11)
    for _ in range(14):
        ca = rng.uniform(0, 2 * math.pi)
        cr = rng.uniform(0.30, 0.80)
        px, py = math.cos(ca) * cr, math.sin(ca) * cr
        sx, sy = rng.uniform(0.052, 0.098), rng.uniform(0.038, 0.072)
        rot = rng.uniform(0, math.pi)
        dx, dy = cx - px, cy - py
        rx = dx * math.cos(rot) + dy * math.sin(rot)
        ry = -dx * math.sin(rot) + dy * math.cos(rot)
        d = (np.abs(rx / sx) ** 1.4 + np.abs(ry / sy) ** 1.4)
        chips = np.maximum(chips, np.clip((1.0 - d) * 3.5, 0.0, 1.0))
    stone_val = np.clip(dust + cracks * 0.95 + chips * 1.15, 0.0, 1.0) * edge_fade
    rgb = np.zeros((size, size, 3), dtype=np.float32)
    rgb[:, :, 0] = np.clip(0.58 * dust + 0.92 * cracks + 0.78 * chips, 0.0, 1.0)
    rgb[:, :, 1] = np.clip(0.56 * dust + 0.86 * cracks + 0.74 * chips, 0.0, 1.0)
    rgb[:, :, 2] = np.clip(0.48 * dust + 0.68 * cracks + 0.60 * chips, 0.0, 1.0)
    core = np.clip((cracks - 0.55) / 0.45, 0.0, 1.0)[:, :, None] * 0.85
    rgb = rgb * (1.0 - core) + core
    stone_im = Image.fromarray((np.concatenate([np.clip(rgb, 0.0, 1.0), stone_val[:, :, None]], axis=2) * 255).astype(np.uint8), "RGBA")
    save_vfx(stone_im.resize((out_size, out_size), Image.LANCZOS), "riot_mat_stone_hit", previews)

    # 2. METAL (Razor-sharp white-gold steel spark streaks + blinding metallic glint star)
    sparks = np.zeros((size, size), dtype=np.float32)
    rng = np.random.default_rng(22)
    for k in range(16):
        a0 = k * (2.0 * math.pi / 16.0) + rng.uniform(-0.12, 0.12)
        length = rng.uniform(0.55, 0.92)
        thick = rng.uniform(0.013, 0.025)
        ca, sa = math.cos(a0), math.sin(a0)
        along = cx * ca + cy * sa
        perp = -cx * sa + cy * ca
        in_ray = (along >= 0.04) & (along <= length)
        sin_env = np.maximum(0.0, np.sin(np.clip(along / length, 0.0, 1.0) * math.pi))
        env = np.where(in_ray, sin_env ** 0.7, 0.0)
        sparks = np.maximum(sparks, np.exp(-((perp / thick) ** 2)) * env)
    star = np.exp(-((r / 0.24) ** 2)) * 1.15
    metal_val = np.clip(sparks * 1.25 + star, 0.0, 1.0) * edge_fade
    m_rgb = np.zeros((size, size, 3), dtype=np.float32)
    m_rgb[:, :, 0] = np.clip(0.95 * metal_val + 0.35 * star, 0.0, 1.0)
    m_rgb[:, :, 1] = np.clip(0.84 * metal_val + 0.42 * star, 0.0, 1.0)
    m_rgb[:, :, 2] = np.clip(0.45 * sparks + 0.92 * star, 0.0, 1.0)
    m_core = np.clip((metal_val - 0.50) / 0.50, 0.0, 1.0)[:, :, None] * 0.90
    m_rgb = m_rgb * (1.0 - m_core) + m_core
    metal_im = Image.fromarray((np.concatenate([np.clip(m_rgb, 0.0, 1.0), metal_val[:, :, None]], axis=2) * 255).astype(np.uint8), "RGBA")
    save_vfx(metal_im.resize((out_size, out_size), Image.LANCZOS), "riot_mat_metal_hit", previews)

    # 3. WOOD (Warm amber/brown wooden splinters & sawdust burst for Wards & Target Dummies)
    splinters = np.zeros((size, size), dtype=np.float32)
    rng = np.random.default_rng(33)
    for k in range(14):
        a0 = k * (2.0 * math.pi / 14.0) + rng.uniform(-0.18, 0.18)
        cr = rng.uniform(0.24, 0.76)
        px, py = math.cos(a0) * cr, math.sin(a0) * cr
        rot = a0 + rng.uniform(-0.25, 0.25)
        lx, ly = rng.uniform(0.11, 0.19), rng.uniform(0.022, 0.040)
        dx, dy = cx - px, cy - py
        rx = dx * math.cos(rot) + dy * math.sin(rot)
        ry = -dx * math.sin(rot) + dy * math.cos(rot)
        d = (np.abs(rx / lx) ** 1.2 + np.abs(ry / ly) ** 1.8)
        splinters = np.maximum(splinters, np.clip((1.0 - d) * 3.5, 0.0, 1.0))
    wood_ring = np.exp(-(((r - 0.34) / 0.10) ** 2)) * 0.58
    wood_val = np.clip(splinters * 1.15 + wood_ring, 0.0, 1.0) * edge_fade
    w_rgb = np.zeros((size, size, 3), dtype=np.float32)
    w_rgb[:, :, 0] = np.clip(0.86 * splinters + 0.96 * wood_ring, 0.0, 1.0)
    w_rgb[:, :, 1] = np.clip(0.58 * splinters + 0.72 * wood_ring, 0.0, 1.0)
    w_rgb[:, :, 2] = np.clip(0.24 * splinters + 0.34 * wood_ring, 0.0, 1.0)
    w_core = np.clip((splinters - 0.65) / 0.35, 0.0, 1.0)[:, :, None] * 0.45
    w_rgb = w_rgb * (1.0 - w_core) + np.array([1.0, 0.92, 0.70], dtype=np.float32) * w_core
    wood_im = Image.fromarray((np.concatenate([np.clip(w_rgb, 0.0, 1.0), wood_val[:, :, None]], axis=2) * 255).astype(np.uint8), "RGBA")
    save_vfx(wood_im.resize((out_size, out_size), Image.LANCZOS), "riot_mat_wood_hit", previews)

    # 4. SHIELD (Hexagonal Hextech cyan-silver energy barrier ripple)
    ax, ay = np.abs(cx), np.abs(cy)
    hex_d = np.maximum(ax * 0.8660254 + ay * 0.5, ay)
    outer_hex = np.exp(-(((hex_d - 0.72) / 0.050) ** 2))
    inner_hex = np.exp(-(((hex_d - 0.44) / 0.036) ** 2)) * 0.75
    ripple = np.exp(-(((r - 0.58) / 0.12) ** 2)) * 0.45
    sh_val = np.clip(outer_hex * 1.15 + inner_hex + ripple, 0.0, 1.0) * edge_fade
    s_rgb = np.zeros((size, size, 3), dtype=np.float32)
    s_rgb[:, :, 0] = np.clip(0.35 * sh_val + 0.65 * outer_hex, 0.0, 1.0)
    s_rgb[:, :, 1] = np.clip(0.86 * sh_val + 0.25 * outer_hex, 0.0, 1.0)
    s_rgb[:, :, 2] = np.clip(1.00 * sh_val, 0.0, 1.0)
    sh_im = Image.fromarray((np.concatenate([np.clip(s_rgb, 0.0, 1.0), sh_val[:, :, None]], axis=2) * 255).astype(np.uint8), "RGBA")
    save_vfx(sh_im.resize((out_size, out_size), Image.LANCZOS), "riot_mat_shield_hit", previews)

    # Save contact sheet
    cell = 240
    sheet = Image.new("RGBA", (len(previews) * cell, cell), (18, 22, 28, 255))
    for i, (name, im) in enumerate(previews):
        thumb = im.copy()
        thumb.thumbnail((cell - 16, cell - 16), Image.LANCZOS)
        sheet.alpha_composite(thumb, (i * cell + (cell - thumb.width) // 2, (cell - thumb.height) // 2))
    out_sheet = os.path.join(PREVIEW_DIR, "material_vfx_sheet.png")
    sheet.save(out_sheet)
    print(f"  [PREVIEW] Saved material sheet -> {out_sheet}")


if __name__ == "__main__":
    if "--vfx-only" not in sys.argv:
        extract_champion_hq(
            slug="leesin",
            wad_path=wex.WAD_LEESIN,
            cast_events=["Play_sfx_LeeSin_LeeSinBasicAttack_OnCast", "Play_sfx_LeeSin_LeeSinBasicAttack2_OnCast"],
            hit_event="Play_sfx_LeeSin_LeeSinBasicAttack_OnHit",
            crit_cast="Play_sfx_LeeSin_LeeSinCritAttack_OnCast",
            crit_hit="Play_sfx_LeeSin_LeeSinCritAttack_OnHit",
            shield_events=["Play_sfx_LeeSin_LeeSinWOneShield_OnBuffActivate"],
        )
        extract_champion_hq(
            slug="yasuo",
            wad_path=wex.WAD_YASUO,
            cast_events=[
                "Play_sfx_Yasuo_YasuoBasicAttack_OnCast",
                "Play_sfx_Yasuo_YasuoBasicAttack2_OnCast",
                "Play_sfx_Yasuo_YasuoBasicAttack3_OnCast",
            ],
            hit_event="Play_sfx_Yasuo_YasuoBasicAttack_OnHit",
            crit_cast="Play_sfx_Yasuo_YasuoCritAttack_OnCast",
            crit_hit="Play_sfx_Yasuo_YasuoCritAttack_OnHit",
            shield_events=["Play_sfx_Yasuo_YasuoPassiveShield_OnBuffActivate"],
        )
        extract_champion_hq(
            slug="zed",
            wad_path=wex.WAD_ZED,
            cast_events=["Play_sfx_Zed_ZedBasicAttack_OnCast", "Play_sfx_Zed_ZedBasicAttack2_OnCast"],
            hit_event="Play_sfx_Zed_ZedBasicAttack_OnHit",
            crit_cast="Play_sfx_Zed_ZedCritAttack_OnCast",
            crit_hit="Play_sfx_Zed_ZedCritAttack_OnHit",
        )
    make_material_vfx_textures()
    print("\nMATERIAL_AUDIO_AND_VFX_UPGRADED_OK")
