"""
Extract authentic Riot Wwise weapon basic-attack SFX (per-champion, per-target-material,
multi-variation + OnCast swings + Crit + Zed Passive + SRU Minion weapons) and authentic
Riot basic-attack VFX slash/impact/crit textures directly from local League of Legends WADs.
"""
import io
import os
import struct
import sys
import wave
import numpy as np
from PIL import Image
import soundfile as sf
import subprocess
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import extract_wwise_vo as wvo
import extract_riot_sfx_and_foliage as sfx
from extract_riot_vfx_textures import load_tex, black_to_alpha, tint_luma, save_vfx

AUDIO_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Audio"
VFX_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\VfxRiot"
PREVIEW_DIR = r"D:\github-code\game test\artifacts\weapon_vfx_preview"

WAD_LEESIN = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\LeeSin.wad.client"
WAD_YASUO = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\Yasuo.wad.client"
WAD_ZED = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\Zed.wad.client"
WAD_MAP11 = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Map11.wad.client"

MATERIALS = ["flesh", "metal", "stone", "wood"]
MAT_HASHES = {wvo.fnv1_32(m): m for m in MATERIALS}


def collect_wems_under(root_id: int, objs: dict, wems: dict) -> list[int]:
    """Traverse HIRC tree from root_id collecting unique WEM IDs in deterministic order."""
    found = []
    seen = set()
    visited = set()
    stack = [root_id]
    while stack:
        oid = stack.pop(0)
        if oid in visited or oid not in objs:
            continue
        visited.add(oid)
        ot, ob = objs[oid]
        if ot == 2:
            for off in range(4, len(ob) - 3):
                val = struct.unpack_from("<I", ob, off)[0]
                if val in wems and val not in seen:
                    seen.add(val)
                    found.append(val)
                    break
        elif ot in (5, 6):
            for ch in wvo.get_exact_children(oid, ob, objs):
                if ch not in visited:
                    stack.append(ch)
    return found


def resolve_material_wems(event_name: str, objs: dict, wems: dict):
    """
    Resolve a Wwise OnHit event into:
      - base_wems: list of WEM IDs from non-switch (always-played weapon layer) roots
      - by_material: dict[material_name -> list[wem_id]] parsed from CAkSwitchCntr (type 6)
    """
    base_wems = []
    by_material = {m: [] for m in MATERIALS}
    eh = wvo.fnv1_32(event_name)
    if eh not in objs:
        return base_wems, by_material
    ot, ob = objs[eh]
    if ot != 4 or len(ob) < 9:
        return base_wems, by_material
    c1 = ob[4]
    if 5 + c1 * 4 > len(ob):
        return base_wems, by_material
    aids = struct.unpack_from(f"<{c1}I", ob, 5)
    for aid in aids:
        if aid not in objs:
            continue
        at, ab = objs[aid]
        if at != 3 or len(ab) < 10:
            continue
        tid = struct.unpack_from("<I", ab, 6)[0]
        if tid not in objs:
            continue
        tt, tb = objs[tid]
        if tt == 6:
            # Parse switch packages: [u32 switchId][u32 itemCount][itemCount * u32 childId]
            # Locate material hash occurrences followed by plausible count (1..12) and valid child IDs.
            n = len(tb)
            for off in range(0, n - 11):
                sw = struct.unpack_from("<I", tb, off)[0]
                if sw in MAT_HASHES:
                    cnt = struct.unpack_from("<I", tb, off + 4)[0]
                    if 1 <= cnt <= 16 and off + 8 + cnt * 4 <= n:
                        cids = struct.unpack_from(f"<{cnt}I", tb, off + 8)
                        if all(cid in objs for cid in cids):
                            mat = MAT_HASHES[sw]
                            for cid in cids:
                                for wid in collect_wems_under(cid, objs, wems):
                                    if wid not in by_material[mat]:
                                        by_material[mat].append(wid)
        else:
            for wid in collect_wems_under(tid, objs, wems):
                if wid not in base_wems:
                    base_wems.append(wid)
    return base_wems, by_material


def decode_wem_float(wem_bytes: bytes, target_sr: int = 22050, max_seconds: float = 1.6) -> np.ndarray:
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
    if sr != target_sr:
        new_len = max(1, int(round(len(mono) * target_sr / sr)))
        old_idx = np.linspace(0.0, len(mono) - 1, num=len(mono), dtype=np.float64)
        new_idx = np.linspace(0.0, len(mono) - 1, num=new_len, dtype=np.float64)
        mono = np.interp(new_idx, old_idx, mono).astype(np.float32)
    max_samples = int(target_sr * max_seconds)
    if len(mono) > max_samples:
        mono = mono[:max_samples]
    return mono


def encode_wav_bytes(mono: np.ndarray, sr: int = 22050) -> bytes:
    peak = float(np.max(np.abs(mono))) if len(mono) > 0 else 0.0
    if peak > 0.001:
        mono = mono * min(1.0, 0.92 / peak)
    pcm = np.clip(mono * 32767.0, -32768.0, 32767.0).astype("<i2")
    out = io.BytesIO()
    with wave.open(out, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())
    return out.getvalue()


def save_audio_mono(name: str, mono: np.ndarray, sr: int = 22050):
    data = encode_wav_bytes(mono, sr)
    p = os.path.join(AUDIO_OUT, name + ".bytes")
    with open(p, "wb") as f:
        f.write(data)
    dur_ms = int(round(len(mono) * 1000.0 / sr))
    print(f"  [SFX] {name}.bytes ({len(data)//1024} KB, {dur_ms} ms)")


def mix_layers(a: np.ndarray, b: np.ndarray, gain_a: float = 0.85, gain_b: float = 0.80) -> np.ndarray:
    n = max(len(a), len(b))
    out = np.zeros(n, dtype=np.float32)
    out[: len(a)] += a * gain_a
    out[: len(b)] += b * gain_b
    return out


def extract_champion_weapon_sfx(slug: str, wad_path: str, cast_events: list[str], hit_event: str, crit_cast: str, crit_hit: str, extra_events: dict = None):
    print(f"\n=== Extracting Weapon SFX: {slug.upper()} ===")
    wems, objs = sfx.load_wad_wwise_safe(wad_path)

    # 1. OnCast (weapon swing/whoosh) variations
    cast_pool = []
    for ev in cast_events:
        for wid in wvo.resolve_event_wems(ev, objs, wems):
            if wid not in cast_pool:
                cast_pool.append(wid)
    for i, wid in enumerate(cast_pool[:3], start=1):
        save_audio_mono(f"sfx_{slug}_aa_cast_{i}", decode_wem_float(wems[wid], max_seconds=0.9))

    # 2. OnHit per-material (flesh x3, stone, metal, wood) + optional always-on weapon base layer
    base_wems, by_mat = resolve_material_wems(hit_event, objs, wems)
    print(f"  OnHit base={len(base_wems)}, materials={{ {', '.join(f'{k}:{len(v)}' for k,v in by_mat.items())} }}")

    flesh_ids = by_mat["flesh"] or base_wems
    for i in range(min(3, len(flesh_ids))):
        m_wave = decode_wem_float(wems[flesh_ids[i]], max_seconds=1.1)
        if base_wems:
            b_wave = decode_wem_float(wems[base_wems[i % len(base_wems)]], max_seconds=1.1)
            m_wave = mix_layers(b_wave, m_wave, 0.78, 0.82)
        save_audio_mono(f"sfx_{slug}_aa_{i+1}", m_wave)
        if i == 0:
            # Also overwrite legacy sfx_<slug>_aa so fallback always uses true Flesh impact!
            save_audio_mono(f"sfx_{slug}_aa", m_wave)

    for mat in ("stone", "metal", "wood"):
        ids = by_mat[mat]
        if ids:
            m_wave = decode_wem_float(wems[ids[0]], max_seconds=1.1)
            if base_wems:
                b_wave = decode_wem_float(wems[base_wems[0]], max_seconds=1.1)
                m_wave = mix_layers(b_wave, m_wave, 0.65, 0.90)
            save_audio_mono(f"sfx_{slug}_aa_{mat}", m_wave)

    # 3. Critical Strike variations (mix Crit OnCast + Crit OnHit flesh layer for punchy authentic feel)
    c_base, c_mat = resolve_material_wems(crit_hit, objs, wems)
    c_hit_ids = c_mat["flesh"] or c_base or wvo.resolve_event_wems(crit_hit, objs, wems)
    c_cast_ids = wvo.resolve_event_wems(crit_cast, objs, wems)
    for i in range(min(2, len(c_hit_ids))):
        h_wave = decode_wem_float(wems[c_hit_ids[i]], max_seconds=1.3)
        if c_base and c_hit_ids is not c_base:
            b_wave = decode_wem_float(wems[c_base[i % len(c_base)]], max_seconds=1.3)
            h_wave = mix_layers(b_wave, h_wave, 0.80, 0.80)
        if c_cast_ids:
            sw = decode_wem_float(wems[c_cast_ids[i % len(c_cast_ids)]], max_seconds=1.3)
            h_wave = mix_layers(h_wave, sw, 0.88, 0.45)
        save_audio_mono(f"sfx_{slug}_crit_{i+1}", h_wave)
        if i == 0:
            save_audio_mono(f"sfx_{slug}_crit", h_wave)

    # 4. Extra weapon/passive events
    if extra_events:
        for out_name, ev_list in extra_events.items():
            picked = None
            for ev in ev_list:
                ids = wvo.resolve_event_wems(ev, objs, wems)
                if ids:
                    picked = ids[0]
                    break
            if picked is not None:
                save_audio_mono(out_name, decode_wem_float(wems[picked], max_seconds=1.5))
            else:
                print(f"  [MISS] {out_name} <- {ev_list}")


def extract_minion_sfx():
    print("\n=== Extracting Summoner's Rift Minion Weapon SFX (Map11) ===")
    wems, objs = sfx.load_wad_wwise_safe(WAD_MAP11)
    minion_spec = {
        "sfx_minion_melee_cast": [
            "Play_sfx_SRU_OrderMinionMelee_SRU_OrderMinionMeleeBasicAttack_OnCast",
            "Play_sfx_SRU_OrderMinionMelee_SRU_OrderMinionMeleeBasicAttack2_OnCast",
            "Play_sfx_SRU_ChaosMinionMelee_SRU_ChaosMinionMeleeBasicAttack_OnCast",
        ],
        "sfx_minion_melee_hit": [
            "Play_sfx_SRU_OrderMinionMelee_SRU_OrderMinionMeleeBasicAttack_OnHit",
            "Play_sfx_SRU_OrderMinionMelee_SRU_OrderMinionMeleeBasicAttack2_OnHit",
            "Play_sfx_SRU_ChaosMinionMelee_SRU_ChaosMinionMeleeBasicAttack_OnHit",
        ],
        "sfx_minion_caster_cast": [
            "Play_sfx_SRU_OrderMinionRanged_SRU_OrderMinionRangedBasicAttack_OnCast",
            "Play_sfx_SRU_OrderMinionRanged_SRU_OrderMinionRangedBasicAttack2_OnCast",
            "Play_sfx_SRU_ChaosMinionRanged_SRU_ChaosMinionRangedBasicAttack_OnCast",
        ],
        "sfx_minion_caster_hit": [
            "Play_sfx_SRU_OrderMinionRanged_SRU_OrderMinionRangedBasicAttack_OnHit",
            "Play_sfx_SRU_OrderMinionRanged_SRU_OrderMinionRangedBasicAttack2_OnHit",
            "Play_sfx_SRU_ChaosMinionRanged_SRU_ChaosMinionRangedBasicAttack_OnHit",
        ],
        "sfx_minion_cannon_cast": [
            "Play_sfx_SRU_OrderMinionSiege_SRU_OrderMinionSiegeBasicAttack_OnCast",
            "Play_sfx_SRU_ChaosMinionSiege_SRU_ChaosMinionSiegeBasicAttack_OnMissileCast",
        ],
        "sfx_minion_cannon_hit": [
            "Play_sfx_SRU_OrderMinionSiege_SRU_OrderMinionSiegeBasicAttack_OnHit",
            "Play_sfx_SRU_ChaosMinionSiege_SRU_ChaosMinionSiegeBasicAttack_OnHit",
        ],
        "sfx_minion_super_hit": [
            "Play_sfx_SRU_OrderMinionSuper_SRU_OrderMinionSuperBasicAttack_OnHit",
            "Play_sfx_SRU_ChaosMinionSuper_SRU_ChaosMinionSuperBasicAttack_OnHit",
        ],
    }
    for out_name, evs in minion_spec.items():
        picked = None
        for ev in evs:
            base, by_mat = resolve_material_wems(ev, objs, wems)
            ids = by_mat["flesh"] or base or wvo.resolve_event_wems(ev, objs, wems)
            if ids:
                picked = ids[0]
                break
        if picked is not None:
            save_audio_mono(out_name, decode_wem_float(wems[picked], max_seconds=1.0))
        else:
            print(f"  [MISS] {out_name}")


def composite_add(a: Image.Image, b: Image.Image) -> Image.Image:
    aa = np.array(a.convert("RGBA"), dtype=np.float32) / 255.0
    bb = np.array(b.convert("RGBA"), dtype=np.float32) / 255.0
    rgb = np.clip(aa[:, :, :3] + bb[:, :, :3], 0.0, 1.0)
    alp = np.clip(aa[:, :, 3] + bb[:, :, 3] * (1.0 - aa[:, :, 3] * 0.5), 0.0, 1.0)
    out = np.concatenate([rgb, alp[:, :, None]], axis=2)
    return Image.fromarray((out * 255).astype(np.uint8), "RGBA")


def extract_weapon_vfx_textures():
    print("\n=== Extracting Official Riot Weapon Basic-Attack VFX Textures ===")
    os.makedirs(VFX_OUT, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    previews = []

    # 1. LEE SIN: Martial arts impact nova + kick/punch trail + crit shockwave
    ls_hit = load_tex("LeeSin", "ASSETS/Characters/LeeSin/Skins/Base/Particles/LeeSin_Base_BA_hiteffect.tex").resize((192, 192), Image.LANCZOS)
    ls_nova = load_tex("LeeSin", "ASSETS/Characters/LeeSin/Skins/Base/Particles/LeeSin_Base_BA_blast_nova_bunny_04.tex").resize((192, 192), Image.LANCZOS)
    ls_trail = load_tex("LeeSin", "ASSETS/Characters/LeeSin/Skins/Base/Particles/Leesin_Base_R_Kick_Trail.tex").resize((224, 128), Image.LANCZOS)
    ls_bolts = load_tex("LeeSin", "ASSETS/Characters/LeeSin/Skins/Base/Particles/Leesin_Base_R_Hit_Bolts.tex").resize((192, 192), Image.LANCZOS)

    ls_hit_col = tint_luma(ls_hit, (0.95, 0.42, 0.08), (1.0, 0.88, 0.42), white_core=0.65, alpha_boost=1.35)
    ls_nova_col = tint_luma(ls_nova, (0.90, 0.36, 0.06), (1.0, 0.82, 0.35), white_core=0.55, alpha_boost=1.20)
    save_vfx(composite_add(ls_nova_col, ls_hit_col), "riot_leesin_aa_hit", previews)

    ls_swing_col = tint_luma(ls_trail, (0.95, 0.38, 0.05), (1.0, 0.86, 0.45), white_core=0.55, alpha_boost=1.35)
    save_vfx(ls_swing_col, "riot_leesin_aa_swing", previews)

    ls_bolts_col = tint_luma(ls_bolts, (1.0, 0.35, 0.04), (1.0, 0.92, 0.50), white_core=0.72, alpha_boost=1.40)
    save_vfx(composite_add(ls_nova_col, ls_bolts_col), "riot_leesin_crit", previews)

    # 2. YASUO: Katana wind slash swing + crisp steel impact cut + brilliant wind crit blast
    def load_any(champ, candidates, size):
        for p in candidates:
            try:
                return load_tex(champ, p).resize(size, Image.LANCZOS)
            except Exception:
                continue
        return None

    yas_trail = load_any("Yasuo", ["ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_Basic_attack_trail.tex"], (224, 144))
    yas_slash = load_any("Yasuo", ["ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_basic_attack_impact_slash.tex"], (192, 192))
    yas_flash = load_any("Yasuo", [
        "ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_base_Q_hit_spark_tar.tex",
        "ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_base_Q_wind_hit_flash.tex",
        "ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_skin01_basic_attack_flash.tex",
    ], (192, 192))
    yas_crit_b = load_any("Yasuo", ["ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_base_BA_Crit_blast.tex"], (224, 224))
    yas_crit_f = load_any("Yasuo", ["ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_base_BA_Crit_flare.tex", "ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_base_R_hit_flash_tar_2.tex"], (224, 224))
    yas_wring = load_any("Yasuo", ["ASSETS/Characters/Yasuo/Skins/Base/Particles/Yasuo_basic_attack_wind_ring_02.tex"], (224, 224))

    yas_swing_col = tint_luma(yas_trail, (0.28, 0.72, 0.96), (0.88, 0.98, 1.0), white_core=0.70, alpha_boost=1.35)
    save_vfx(yas_swing_col, "riot_yasuo_aa_swing", previews)

    yas_hit_s = tint_luma(yas_slash, (0.32, 0.78, 0.98), (0.92, 0.99, 1.0), white_core=0.72, alpha_boost=1.35)
    if yas_flash is not None:
        yas_hit_f = tint_luma(yas_flash, (0.45, 0.85, 1.0), (1.0, 1.0, 1.0), white_core=0.78, alpha_boost=1.20)
        save_vfx(composite_add(yas_hit_s, yas_hit_f), "riot_yasuo_aa_hit", previews)
    else:
        save_vfx(yas_hit_s, "riot_yasuo_aa_hit", previews)

    yas_c = tint_luma(yas_crit_b if yas_crit_b is not None else yas_slash, (0.20, 0.70, 1.0), (0.86, 0.98, 1.0), white_core=0.75, alpha_boost=1.35)
    if yas_crit_f is not None:
        yas_c = composite_add(yas_c, tint_luma(yas_crit_f, (0.55, 0.90, 1.0), (1.0, 1.0, 1.0), white_core=0.82, alpha_boost=1.30))
    if yas_wring is not None:
        yas_c = composite_add(yas_c, tint_luma(yas_wring, (0.22, 0.68, 0.95), (0.78, 0.96, 1.0), white_core=0.40, alpha_boost=1.05))
    save_vfx(yas_c, "riot_yasuo_crit", previews)

    # 3. ZED: Gauntlet shadow blade slash + crimson impact cut + dual-blade X crit + Contempt for the Weak passive pop
    zed_slash = load_any("Zed", ["ASSETS/Characters/Zed/Skins/Base/Particles/zed_basicatk_slashadd.tex", "ASSETS/Characters/Zed/Skins/Base/Particles/zed_basicatk_slash.tex"], (224, 144))
    zed_hit = load_any("Zed", ["ASSETS/Characters/Zed/Skins/Base/Particles/zed_e_hitslash.tex", "ASSETS/Characters/Zed/Skins/Base/Particles/zed_basicatk_slash.tex"], (192, 192))
    zed_crit_a = load_any("Zed", ["ASSETS/Characters/Zed/Skins/Base/Particles/zed_atk_critadd.tex", "ASSETS/Characters/Zed/Skins/Base/Particles/Zed_atk_crit.tex"], (224, 224))
    zed_crit_b = load_any("Zed", ["ASSETS/Characters/Zed/Skins/Base/Particles/Zed_atk_crit.tex"], (224, 224))
    zed_ult_s = load_any("Zed", ["ASSETS/Characters/Zed/Skins/Base/Particles/zed_basicatk_slashult.tex", "ASSETS/Characters/Zed/Skins/Base/Particles/zed_atk_critadd.tex"], (224, 224))

    zed_swing_col = tint_luma(zed_slash, (0.48, 0.05, 0.14), (1.0, 0.22, 0.28), white_core=0.55, alpha_boost=1.40)
    save_vfx(zed_swing_col, "riot_zed_aa_swing", previews)

    zed_hit_col = tint_luma(zed_hit, (0.55, 0.06, 0.16), (1.0, 0.28, 0.30), white_core=0.60, alpha_boost=1.40)
    save_vfx(zed_hit_col, "riot_zed_aa_hit", previews)

    zed_c1 = tint_luma(zed_crit_a, (0.58, 0.04, 0.14), (1.0, 0.24, 0.26), white_core=0.70, alpha_boost=1.40)
    if zed_crit_b is not None:
        zed_c1 = composite_add(zed_c1, tint_luma(zed_crit_b, (0.35, 0.05, 0.28), (0.95, 0.18, 0.25), white_core=0.45, alpha_boost=1.20))
    save_vfx(zed_c1, "riot_zed_crit", previews)

    zed_p1 = tint_luma(zed_ult_s, (0.36, 0.06, 0.42), (1.0, 0.16, 0.26), white_core=0.62, alpha_boost=1.45)
    save_vfx(composite_add(zed_p1, zed_c1), "riot_zed_passive", previews)

    # Compose visual contact sheet for direct inspection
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
    print(f"  [PREVIEW] Saved contact sheet -> {sheet_path}")


if __name__ == "__main__":
    extract_champion_weapon_sfx(
        slug="leesin",
        wad_path=WAD_LEESIN,
        cast_events=["Play_sfx_LeeSin_LeeSinBasicAttack_OnCast", "Play_sfx_LeeSin_LeeSinBasicAttack2_OnCast"],
        hit_event="Play_sfx_LeeSin_LeeSinBasicAttack_OnHit",
        crit_cast="Play_sfx_LeeSin_LeeSinCritAttack_OnCast",
        crit_hit="Play_sfx_LeeSin_LeeSinCritAttack_OnHit",
    )
    extract_champion_weapon_sfx(
        slug="yasuo",
        wad_path=WAD_YASUO,
        cast_events=[
            "Play_sfx_Yasuo_YasuoBasicAttack_OnCast",
            "Play_sfx_Yasuo_YasuoBasicAttack2_OnCast",
            "Play_sfx_Yasuo_YasuoBasicAttack3_OnCast",
        ],
        hit_event="Play_sfx_Yasuo_YasuoBasicAttack_OnHit",
        crit_cast="Play_sfx_Yasuo_YasuoCritAttack_OnCast",
        crit_hit="Play_sfx_Yasuo_YasuoCritAttack_OnHit",
    )
    extract_champion_weapon_sfx(
        slug="zed",
        wad_path=WAD_ZED,
        cast_events=["Play_sfx_Zed_ZedBasicAttack_OnCast", "Play_sfx_Zed_ZedBasicAttack2_OnCast"],
        hit_event="Play_sfx_Zed_ZedBasicAttack_OnHit",
        crit_cast="Play_sfx_Zed_ZedCritAttack_OnCast",
        crit_hit="Play_sfx_Zed_ZedCritAttack_OnHit",
        extra_events={
            "sfx_zed_passive": ["Play_sfx_Zed_ZedPBAOE_hit", "Play_sfx_Zed_ZedPBAOE_buffactivate"],
        },
    )
    extract_minion_sfx()
    extract_weapon_vfx_textures()
    print("\nALL_WEAPON_SFX_AND_VFX_EXTRACTED_OK")
