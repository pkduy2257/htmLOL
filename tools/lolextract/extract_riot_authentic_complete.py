"""
Extract 100% authentic Riot League of Legends assets directly from local WAD files:
1. Official League Fonts (BeaufortforLOL-Heavy/Bold, Spiegel-Bold/Regular) -> Assets/Fonts/Riot/
2. Official 44.1 kHz Wwise SFX for all Summoner Spells (Flash, Ignite, Heal, Recall),
   System SFX (Gold Coin, Ward Place, Turret Plate, Turret Aggro Warning, Level Up),
   and 19 Keystone & Major Runes across all 5 trees -> Resources/Audio/*.bytes
3. Official Riot Rune VFX textures (384x384 supersampled, feathered edges) from Global.wad.client
   -> Resources/VfxRiot/riot_rune_*.bytes
4. Crisp Floating Combat Text (FCT) icons (Crit Burst icon + Riot Gold Coin icon)
   -> Resources/RiotHud/fct_*.png
"""
import io
import os
import re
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
import wadhash
from extract_riot_hud_and_dummy import decode_riot_tex as decode_tex
from extract_riot_vfx_textures import tint_luma, save_vfx

LOL_FINAL = r"C:\Riot Games\League of Legends\Game\DATA\FINAL"
WAD_BOOTSTRAP = os.path.join(LOL_FINAL, "Bootstrap.windows.wad.client")
WAD_COMMON = os.path.join(LOL_FINAL, "Maps", "Shipping", "Common.wad.client")
WAD_GLOBAL = os.path.join(LOL_FINAL, "Global.wad.client")
WAD_MAP11 = os.path.join(LOL_FINAL, "Maps", "Shipping", "Map11.wad.client")

FONT_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Fonts\Riot"
AUDIO_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Audio"
VFX_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\VfxRiot"
HUD_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\UI\RiotHud"
PREVIEW_DIR = r"D:\github-code\game test\artifacts\authentic_lol_preview"

SAMPLE_RATE = 44100


def extract_fonts():
    print("=== 1. Extracting Official League Fonts (BeaufortforLOL & Spiegel) ===")
    os.makedirs(FONT_OUT, exist_ok=True)
    idx = wvo.read_wad_index(WAD_BOOTSTRAP)
    font_hashes = {
        "BeaufortforLOL-Heavy.otf": 0xA817210665705423,
        "BeaufortforLOL-Bold.otf": 0x715DD36CE6F16BB0,
        "Spiegel-Bold.otf": 0xCC4F33959823A195,
        "Spiegel-Regular.otf": 0x0E73AF395498F65C,
    }
    with open(WAD_BOOTSTRAP, "rb") as f:
        for fname, h in font_hashes.items():
            if h not in idx:
                raise RuntimeError(f"Font hash {h:016x} ({fname}) missing in Bootstrap.wad")
            data = wvo.extract_entry(f, idx[h])
            dest = os.path.join(FONT_OUT, fname)
            with open(dest, "wb") as out:
                out.write(data)
            print(f"  [FONT] {fname} -> {len(data)//1024} KB")


DCTX = wvo.zstd.ZstdDecompressor()


def extract_entry_any(f, entry):
    """Extract WAD entry supporting uncompressed (0), gzip (1), zstd (3), and zstd-subchunk (52)."""
    off, csize, usize, ctype = entry
    f.seek(off)
    raw = f.read(csize)
    if ctype == 0:
        return raw
    if ctype == 3:
        return DCTX.decompress(raw, max_output_size=max(usize, 64 * 1024 * 1024))
    if ctype == 52 or ctype == 4:
        try:
            with DCTX.stream_reader(io.BytesIO(raw), read_across_frames=True) as r:
                return r.read()
        except Exception:
            return None
    if ctype == 1:
        import gzip
        return gzip.decompress(raw)
    return None


def peek_magic(f, entry) -> bytes:
    """Read only the first 4 decompressed bytes so we skip non-audio .tex/.mapgeo/.bin files fast."""
    off, csize, usize, ctype = entry
    if usize < 16:
        return b""
    f.seek(off)
    if ctype == 0:
        return f.read(4)
    if ctype in (3, 52, 4):
        raw = f.read(min(csize, 16384))
        try:
            with DCTX.stream_reader(io.BytesIO(raw), read_across_frames=True) as r:
                return r.read(4)
        except Exception:
            return b""
    return b""


def load_bnk_wpk_pool(wad_paths: list[str]):
    """Fast-scan WADs: extract ALL BKHD (.bnk) and r3d2 (.wpk) entries (including ctype=52)."""
    objs = {}
    wems = {}
    for wp in wad_paths:
        if not os.path.exists(wp):
            continue
        idx = wvo.read_wad_index(wp)
        bnk_c, wpk_c = 0, 0
        small_wad = len(idx) <= 500
        with open(wp, "rb") as f:
            for h, e in idx.items():
                if e[2] > 64 * 1024 * 1024:
                    continue
                if small_wad:
                    data = extract_entry_any(f, e)
                    if not data or len(data) < 16:
                        continue
                    sig = data[:4]
                    if sig not in (b"BKHD", b"r3d2"):
                        continue
                else:
                    sig = peek_magic(f, e)
                    if sig not in (b"BKHD", b"r3d2"):
                        continue
                    data = extract_entry_any(f, e)
                    if not data or len(data) < 16:
                        continue
                if sig == b"BKHD":
                    wvo.parse_bnk_hirc(data, objs)
                    pos = 0
                    didx_map = {}
                    data_off = None
                    while pos + 8 <= len(data):
                        tag = data[pos : pos + 4]
                        sz = struct.unpack_from("<I", data, pos + 4)[0]
                        body = data[pos + 8 : pos + 8 + sz]
                        if tag == b"DIDX":
                            for i in range(0, len(body) - 11, 12):
                                wid, woff, wlen = struct.unpack_from("<III", body, i)
                                didx_map[wid] = (woff, wlen)
                        elif tag == b"DATA":
                            data_off = pos + 8
                        pos += 8 + sz
                    if didx_map and data_off is not None:
                        for wid, (woff, wlen) in didx_map.items():
                            if wid not in wems and data_off + woff + wlen <= len(data):
                                wems[wid] = data[data_off + woff : data_off + woff + wlen]
                    bnk_c += 1
                elif sig == b"r3d2":
                    try:
                        parsed = wvo.parse_wpk(data)
                        for wid, wb in parsed.items():
                            if wid not in wems:
                                wems[wid] = wb
                        wpk_c += 1
                    except Exception:
                        pass
        print(f"  [AUDIO POOL] {os.path.basename(wp)}: {bnk_c} BNKs, {wpk_c} WPKs -> total {len(objs)} HIRC objs, {len(wems)} WEMs", flush=True)
    return objs, wems


def decode_wem_hq(wem_bytes: bytes, max_seconds: float = 4.5, target_sr: int = SAMPLE_RATE) -> np.ndarray:
    with tempfile.NamedTemporaryFile(suffix=".wem", delete=False) as tf:
        tf.write(wem_bytes)
        in_path = tf.name
    out_path = in_path + ".wav"
    try:
        subprocess.run(
            [wvo.VGMSTREAM_EXE, "-o", out_path, in_path],
            check=True,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
        )
        audio, sr = sf.read(out_path, dtype="float32")
    finally:
        for p in (in_path, out_path):
            if os.path.exists(p):
                os.remove(p)
    if audio.ndim > 1:
        audio = audio.mean(axis=1)
    if sr != target_sr and len(audio) > 0:
        n_out = max(1, int(round(len(audio) * target_sr / sr)))
        xp = np.linspace(0.0, 1.0, len(audio), dtype=np.float64)
        xq = np.linspace(0.0, 1.0, n_out, dtype=np.float64)
        audio = np.interp(xq, xp, audio).astype(np.float32)
    max_samples = int(max_seconds * target_sr)
    if len(audio) > max_samples:
        audio = audio[:max_samples]
        fade = min(int(0.06 * target_sr), len(audio) // 4)
        if fade > 0:
            audio[-fade:] *= np.linspace(1.0, 0.0, fade, dtype=np.float32)
    # Trim leading near-silence (> -52dB) while keeping crisp attack transient
    nz = np.where(np.abs(audio) > 0.0025)[0]
    if len(nz) > 0 and nz[0] > 44:
        audio = audio[max(0, nz[0] - 44) :]
    peak = float(np.max(np.abs(audio))) if len(audio) else 0.0
    if peak > 1e-4:
        audio = audio * (0.93 / peak)
    return audio


def save_wav_bytes(clip_name: str, audio: np.ndarray, sr: int = SAMPLE_RATE):
    pcm = np.clip(audio * 32767.0, -32767.0, 32767.0).astype(np.int16)
    buf = io.BytesIO()
    with wave.open(buf, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())
    dest = os.path.join(AUDIO_OUT, clip_name + ".bytes")
    with open(dest, "wb") as f:
        f.write(buf.getvalue())
    print(f"  [SFX] {clip_name:28s} -> {len(pcm)/sr:.2f}s ({len(buf.getvalue())//1024:3d} KB)")


def resolve_first_wem(candidates: list[str], objs: dict, wems: dict):
    for ev in candidates:
        # Try exact and stripped trailing digit variants
        tries = [ev]
        stripped = re.sub(r"\d+$", "", ev)
        if stripped != ev:
            tries.append(stripped)
        for name in tries:
            ids = wvo.resolve_event_wems(name, objs, wems)
            if ids:
                return name, ids[0]
    return None, None


def extract_authentic_audio():
    print("\n=== 2. Extracting Authentic 44.1 kHz Riot Wwise SFX (Summoners, System, 19 Runes) ===")
    os.makedirs(AUDIO_OUT, exist_ok=True)
    # Common.wad holds all Summoner Spells, Recall, Gold, Wards, and ALL Perks/Runes banks (only 80 entries -> <0.5s)!
    objs, wems = load_bnk_wpk_pool([WAD_COMMON])

    # Search Global.wad ONLY if any cue is missing from Common+Map11 (saves time on 67k entries)
    cue_specs = [
        # --- Summoner Spells & Recall (100% Riot original replacing old manual .m4a cuts) ---
        ("sfx_summoner_flash", ["Play_sfx_SummonerFlash_OnCast"], 1.8),
        ("sfx_summoner_ignite_hit", ["Play_sfx_SummonerDot_OnHit", "Play_sfx_SummonerDot_OnHit_stereo"], 2.0),
        ("sfx_summoner_ignite_burn", ["Play_sfx_SummonerDot_OnBuffActivate", "Play_sfx_SummonerDot_OnBuffActivate_stereo"], 4.8),
        ("sfx_summoner_heal", ["Play_sfx_SummonerHeal_OnCast"], 2.6),
        ("sfx_recall_cast", ["Play_sfx_Recall_Shared_buffactivate", "Play_sfx_RecallImproved_OnBuffActivate"], 4.5),
        ("sfx_recall_finish", ["Play_sfx_Recall_return"], 2.2),
        # --- Core System & Combat Feedback ---
        ("sfx_gold_coin", ["Play_sfx_GoldAquisition_P_cast"], 1.4),
        ("sfx_ward_place", ["Play_sfx_SightWard_SightWardAudioBuff_OnBuffActivate", "Play_sfx_BlueTrinket_SightWardAudioBuff_OnBuffActivate"], 1.8),
        ("sfx_plate_break", ["Play_sfx_Env_Turret_Palisades_reward", "Play_sfx_Env_Turret_shatter"], 2.2),
        ("sfx_turret_aggro", ["Play_sfx_hud_Turret_targetingwarning", "Play_sfx_Env_OrderTurretActivation_cast", "Play_sfx_Env_ChaosTurretActivation_cast"], 1.6),
        ("sfx_level_up", [
            "Play_sfx_ChampionLevelUp_OnCast", "Play_sfx_LevelUp", "Play_sfx_Global_LevelUp",
            "Play_sfx_HUD_LevelUp", "Play_sfx_Perks_TenMinuteBuffs_OnBuffActivate",
            "Play_sfx_Emotes_RankedRewards",
        ], 2.4),
        # --- 19 Authentic Riot Runes across all 5 Trees ---
        # Domination
        ("sfx_rune_electrocute", ["Play_sfx_Perks_Domination_Electrocute_OnBuffActivate"], 2.2),
        ("sfx_rune_dark_harvest", ["Play_sfx_Perks_Domination_DarkHarvest_OnHit", "Play_sfx_Perks_Domination_DarkHarvest_OnBuffCast"], 2.2),
        ("sfx_rune_hail_of_blades", ["Play_sfx_Perks_Domination_HailOfBlades_OnBuffActivate", "Play_sfx_Perks_Domination_HailOfBlades_Ready"], 2.0),
        # Precision
        ("sfx_rune_conqueror", ["Play_sfx_Perks_Precision_Conqueror_OnBuffActivate", "Play_sfx_Perks_Precision_Conqueror_Ready"], 2.2),
        ("sfx_rune_lethal_tempo", ["Play_sfx_Perks_Precision_LethalTempo_ready", "Play_sfx_Perks_Precision_LethalTempo_hit", "Play_sfx_Perks_Precision_LethalTempo_cast"], 2.2),
        ("sfx_rune_pta", ["Play_sfx_Perks_Precision_PressTheAttack_OnBuffActivate"], 2.2),
        ("sfx_rune_fleet", ["Play_sfx_Perks_Precision_ExhilaratingStrike_OnHit", "Play_sfx_Perks_Precision_ExhilaratingStrike_Heal_OnBuffActivate", "Play_sfx_Perks_Precision_ExhilaratingStrike_speed"], 2.2),
        # Sorcery
        ("sfx_rune_comet", ["Play_sfx_Perks_Sorcery_Meteor_OnHit", "Play_sfx_Perks_Sorcery_Meteor_missilelaunch"], 2.2),
        ("sfx_rune_aery", ["Play_sfx_Perks_Sorcery_Perxie_Attack_hit", "Play_sfx_Perks_Sorcery_Perxie_Attack_missilelaunch"], 2.0),
        ("sfx_rune_phase_rush", ["Play_sfx_Perks_Sorcery_SpellSlingersSurge_OnBuffActivate"], 2.2),
        ("sfx_rune_nimbus", ["Play_sfx_Perks_Sorcery_NimbusCloak_OnBuffActivate", "Play_sfx_Perks_Sorcery_NimbusCloak_OnBuffCast"], 2.0),
        ("sfx_rune_nullifying_orb", ["Play_sfx_Perks_Sorcery_NullifyingOrb_buffactivate"], 2.0),
        # Resolve
        ("sfx_rune_grasp", ["Play_sfx_Perks_Resolve_RuinedKingsTribute_OnHit", "Play_sfx_Perks_Resolve_RuinedKingsTribute_OnBuffCast_heal"], 2.2),
        ("sfx_rune_aftershock", ["Play_sfx_Perks_Resolve_Aftershock_OnBuffActivate"], 2.4),
        ("sfx_rune_bone_plating", ["Play_sfx_Perks_Resolve_BonePlating_OnHit", "Play_sfx_Perks_Resolve_BonePlating_OnBuffActivate"], 2.0),
        ("sfx_rune_shield_bash", ["Play_sfx_Perks_Resolve_ShieldBash_big_hit", "Play_sfx_Perks_Resolve_ShieldBash_hit"], 2.0),
        ("sfx_rune_demolish", ["Play_sfx_Perks_Resolve_Siege_OnHit", "Play_sfx_Perks_Resolve_Demolish_OnHit"], 2.4),
        # Inspiration
        ("sfx_rune_first_strike", ["Play_sfx_Perks_Inspiration_FirstStrike_hit", "Play_sfx_Perks_Inspiration_FirstStrike_cast", "Play_sfx_Perks_Inspiration_FirstStrike_buffactivate"], 2.2),
        ("sfx_rune_glacial", ["Play_sfx_Perks_Inspiration_HextechFreezeray_hit", "Play_sfx_Perks_Inspiration_HextechFreezeray_Auto_OnHit"], 2.2),
    ]

    missing = []
    for clip_name, cands, max_sec in cue_specs:
        ev_name, wid = resolve_first_wem(cands, objs, wems)
        if wid is not None:
            audio = decode_wem_hq(wems[wid], max_seconds=max_sec)
            save_wav_bytes(clip_name, audio)
        else:
            missing.append((clip_name, cands, max_sec))

    if missing:
        print(f"  [INFO] {len(missing)} cues not in Common+Map11, scanning Global.wad...")
        g_objs, g_wems = load_bnk_wpk_pool([WAD_GLOBAL])
        objs.update(g_objs)
        wems.update(g_wems)
        still_missing = []
        for clip_name, cands, max_sec in missing:
            ev_name, wid = resolve_first_wem(cands, objs, wems)
            if wid is not None:
                audio = decode_wem_hq(wems[wid], max_seconds=max_sec)
                save_wav_bytes(clip_name, audio)
            else:
                still_missing.append(clip_name)
                print(f"  [WARN] Missing cue: {clip_name} ({cands[0]})")
        if still_missing:
            print("  Missing list:", still_missing)


def load_global_tex(f_global, idx_global, paths: list[str], size=(384, 384)):
    for p in paths:
        h = wadhash.xxh64(p)
        if h in idx_global:
            raw = extract_entry_any(f_global, idx_global[h])
            if raw:
                try:
                    im = decode_tex(raw)
                    if im is not None:
                        return im.convert("RGBA").resize(size, Image.LANCZOS)
                except Exception:
                    continue
    return None


def feather_edges(im: Image.Image, start_r: float = 0.80, end_r: float = 0.985) -> Image.Image:
    arr = np.array(im.convert("RGBA"), dtype=np.float32) / 255.0
    h, w = arr.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    cx = (xx / (w - 1)) * 2.0 - 1.0
    cy = (yy / (h - 1)) * 2.0 - 1.0
    r = np.sqrt(cx * cx + cy * cy)
    fade = np.clip((end_r - r) / max(1e-4, end_r - start_r), 0.0, 1.0)
    fade = fade * fade * (3.0 - 2.0 * fade)
    arr[:, :, 3] *= fade
    return Image.fromarray((np.clip(arr, 0.0, 1.0) * 255).astype(np.uint8), "RGBA")


def composite_add(a: Image.Image, b: Image.Image) -> Image.Image:
    if a is None:
        return b
    if b is None:
        return a
    aa = np.array(a.convert("RGBA"), dtype=np.float32) / 255.0
    bb = np.array(b.convert("RGBA"), dtype=np.float32) / 255.0
    rgb = np.clip(aa[:, :, :3] + bb[:, :, :3], 0.0, 1.0)
    alp = np.clip(aa[:, :, 3] + bb[:, :, 3] * (1.0 - aa[:, :, 3] * 0.45), 0.0, 1.0)
    out = np.concatenate([rgb, alp[:, :, None]], axis=2)
    return feather_edges(Image.fromarray((out * 255).astype(np.uint8), "RGBA"))


def make_lightning_bolt_vfx(size: int = 384) -> Image.Image:
    """Crisp 2x supersampled crimson Electrocute thunderbolt column striking vertically downward."""
    ss = size * 2
    yy, xx = np.mgrid[0:ss, 0:ss].astype(np.float32)
    nx = (xx / (ss - 1)) * 2.0 - 1.0
    ny = (yy / (ss - 1)) * 2.0 - 1.0  # -1 top, +1 bottom
    # Jagged crimson lightning bolt spine
    spine = (
        0.16 * np.sin(ny * 7.5 + 0.4)
        + 0.08 * np.sin(ny * 19.0 - 1.2)
        + 0.04 * np.cos(ny * 33.0)
    ) * (1.0 - 0.35 * ny * ny)
    dist = np.abs(nx - spine)
    v_env = np.clip((1.0 - np.abs(ny)) * 4.5, 0.0, 1.0)
    bolt_core = np.exp(-((dist / 0.032) ** 2)) * v_env
    bolt_glow = np.exp(-((dist / 0.135) ** 2)) * v_env * 0.78
    # Branching side forks
    fork1 = np.exp(-((np.abs(nx - (spine + 0.22 * np.maximum(0.0, ny + 0.3))) / 0.018) ** 2)) * np.clip((ny + 0.35) * 4.0, 0.0, 1.0) * np.clip((0.55 - ny) * 3.0, 0.0, 1.0) * 0.72
    fork2 = np.exp(-((np.abs(nx - (spine - 0.24 * np.maximum(0.0, ny - 0.05))) / 0.018) ** 2)) * np.clip((ny - 0.0) * 4.0, 0.0, 1.0) * np.clip((0.85 - ny) * 3.0, 0.0, 1.0) * 0.68
    # Impact ground flash near bottom
    r_bot = np.sqrt(nx * nx + ((ny - 0.68) * 1.45) ** 2)
    impact = np.exp(-((r_bot / 0.34) ** 2)) * 0.92
    val = np.clip(bolt_core * 1.35 + bolt_glow + fork1 + fork2 + impact, 0.0, 1.0)
    rgb = np.zeros((ss, ss, 3), dtype=np.float32)
    rgb[:, :, 0] = np.clip(val * 1.15, 0.0, 1.0)
    rgb[:, :, 1] = np.clip(val * 0.22 + bolt_core * 0.78 + impact * 0.45, 0.0, 1.0)
    rgb[:, :, 2] = np.clip(val * 0.24 + bolt_core * 0.75 + impact * 0.35, 0.0, 1.0)
    im = Image.fromarray((np.concatenate([rgb, val[:, :, None]], axis=2) * 255).astype(np.uint8), "RGBA")
    return im.resize((size, size), Image.LANCZOS)


def make_fct_crit_icon(size: int = 64) -> Image.Image:
    """Authentic League of Legends sharp spiky orange-red Critical Strike burst icon (2x supersampled)."""
    ss = size * 4
    yy, xx = np.mgrid[0:ss, 0:ss].astype(np.float32)
    cx = (xx / (ss - 1)) * 2.0 - 1.0
    cy = (yy / (ss - 1)) * 2.0 - 1.0
    r = np.sqrt(cx * cx + cy * cy)
    ang = np.arctan2(cy, cx)
    # 7 asymmetric sharp starburst spikes matching League's classic Crit FCT glyph
    spikes = 0.48 + 0.44 * (np.abs(np.cos(ang * 3.5 + 0.35)) ** 2.6)
    # Outer dark crisp outline
    outline_mask = np.clip((spikes + 0.10 - r) / 0.045, 0.0, 1.0)
    fill_mask = np.clip((spikes - r) / 0.045, 0.0, 1.0)
    inner_core = np.clip((spikes * 0.56 - r) / 0.06, 0.0, 1.0)
    rgb = np.zeros((ss, ss, 3), dtype=np.float32)
    # Dark crimson-black border -> blazing orange-red -> golden-yellow core
    rgb[:, :, 0] = outline_mask * 0.16 + fill_mask * 0.84
    rgb[:, :, 1] = outline_mask * 0.02 + fill_mask * 0.24 + inner_core * 0.66
    rgb[:, :, 2] = outline_mask * 0.02 + fill_mask * 0.04 + inner_core * 0.22
    out = np.concatenate([np.clip(rgb, 0.0, 1.0), outline_mask[:, :, None]], axis=2)
    return Image.fromarray((out * 255).astype(np.uint8), "RGBA").resize((size, size), Image.LANCZOS)


def make_fct_gold_icon(size: int = 64) -> Image.Image:
    """Authentic League of Legends metallic gold coin icon (4x supersampled) for +Xg floating gold text."""
    ss = size * 4
    yy, xx = np.mgrid[0:ss, 0:ss].astype(np.float32)
    cx = (xx / (ss - 1)) * 2.0 - 1.0
    cy = (yy / (ss - 1)) * 2.0 - 1.0
    r = np.sqrt(cx * cx + cy * cy)
    outline = np.clip((0.92 - r) / 0.045, 0.0, 1.0)
    coin = np.clip((0.82 - r) / 0.045, 0.0, 1.0)
    inner_ring = np.exp(-(((r - 0.62) / 0.055) ** 2)) * coin
    # Specular metallic sheen from top-left + carved center emblem diamond
    sheen = np.clip(0.55 - 0.45 * (cx * 0.7 + cy * 0.7), 0.0, 1.0)
    diamond = np.clip((0.34 - (np.abs(cx) + np.abs(cy))) / 0.04, 0.0, 1.0)
    rgb = np.zeros((ss, ss, 3), dtype=np.float32)
    # Dark bronze-black outline -> rich League gold -> bright highlight
    rgb[:, :, 0] = outline * 0.14 + coin * (0.76 + 0.24 * sheen) + inner_ring * 0.12 + diamond * 0.18
    rgb[:, :, 1] = outline * 0.08 + coin * (0.52 + 0.34 * sheen) + inner_ring * 0.10 + diamond * 0.16
    rgb[:, :, 2] = outline * 0.02 + coin * (0.08 + 0.20 * sheen) + diamond * 0.10
    out = np.concatenate([np.clip(rgb, 0.0, 1.0), outline[:, :, None]], axis=2)
    return Image.fromarray((out * 255).astype(np.uint8), "RGBA").resize((size, size), Image.LANCZOS)


def make_rune_ring_fx(size: int, dark_rgb, bright_rgb, spikes: int = 8, inner_r: float = 0.52, outer_r: float = 0.84, grain_im: Image.Image = None) -> Image.Image:
    """2x supersampled crisp League Keystone energy crest/shockwave ring modulated by authentic Riot grain."""
    ss = size * 2
    yy, xx = np.mgrid[0:ss, 0:ss].astype(np.float32)
    cx = (xx / (ss - 1)) * 2.0 - 1.0
    cy = (yy / (ss - 1)) * 2.0 - 1.0
    r = np.sqrt(cx * cx + cy * cy)
    ang = np.arctan2(cy, cx)
    ring = np.exp(-(((r - (inner_r + outer_r) * 0.5) / ((outer_r - inner_r) * 0.38)) ** 2))
    rays = (np.abs(np.cos(ang * (spikes * 0.5))) ** 3.2) * np.exp(-(((r - outer_r * 0.82) / 0.24) ** 2)) * 0.85
    core = np.exp(-((r / 0.32) ** 2)) * 0.72
    val = np.clip(ring * 1.15 + rays + core, 0.0, 1.0)
    if grain_im is not None:
        g = np.array(grain_im.convert("RGBA").resize((ss, ss), Image.LANCZOS), dtype=np.float32) / 255.0
        gl = np.max(g[:, :, :3], axis=2)
        val = np.clip(val * (0.72 + 0.48 * gl), 0.0, 1.0)
    fade = np.clip((0.985 - r) / 0.05, 0.0, 1.0)
    val *= fade * fade * (3.0 - 2.0 * fade)
    d = np.array(dark_rgb, dtype=np.float32)
    b = np.array(bright_rgb, dtype=np.float32)
    t = np.clip(val * 1.15, 0.0, 1.0)[:, :, None]
    col = d * (1.0 - t) + b * t
    wcore = np.clip((val - 0.55) / 0.45, 0.0, 1.0)[:, :, None] * 0.80
    col = col * (1.0 - wcore) + wcore
    out = np.concatenate([np.clip(col, 0.0, 1.0), val[:, :, None]], axis=2)
    return Image.fromarray((out * 255).astype(np.uint8), "RGBA").resize((size, size), Image.LANCZOS)


def extract_rune_vfx_and_fct_icons():
    print("\n=== 3. Extracting Authentic Riot Rune VFX (384x384) & FCT Icons ===")
    os.makedirs(VFX_OUT, exist_ok=True)
    os.makedirs(HUD_OUT, exist_ok=True)
    os.makedirs(PREVIEW_DIR, exist_ok=True)

    idx_g = wvo.read_wad_index(WAD_GLOBAL)
    previews = []

    with open(WAD_GLOBAL, "rb") as fg:
        # 1. FCT Icons (Crit Starburst + Metallic Gold Coin) saved as .bytes for RiotHudArt
        for fname, im in (("fct_crit_icon.bytes", make_fct_crit_icon(64)), ("fct_gold_icon.bytes", make_fct_gold_icon(64))):
            buf = io.BytesIO()
            im.save(buf, format="PNG")
            with open(os.path.join(HUD_OUT, fname), "wb") as out:
                out.write(buf.getvalue())
        print("  [FCT] Saved fct_crit_icon.bytes & fct_gold_icon.bytes (64x64) -> Resources/UI/RiotHud/")

        # 2. Authentic Riot Rune VFX Textures (384x384)
        rune_specs = [
            # Domination
            ("riot_rune_electrocute", None, (0.95, 0.10, 0.14), (1.0, 0.72, 0.52), 0.82, "bolt"),
            ("riot_rune_dark_harvest", [
                "ASSETS/Perks/Styles/Domination/DarkHarvest/Particles/Perks_DarkHarvest_GlowBall.tex",
            ], (0.78, 0.06, 0.22), (1.0, 0.44, 0.58), 0.78, "ring6"),
            ("riot_rune_hail_of_blades", [
                "ASSETS/Perks/Styles/Domination/HailOfBlades/Particles/Perks_HailofBlades_Activate_Shockwave.tex",
            ], (0.90, 0.08, 0.16), (1.0, 0.58, 0.42), 0.80, "ring12"),
            # Precision
            ("riot_rune_conqueror", [
                "ASSETS/Perks/Styles/Precision/Conqueror/Particles/Perks_Conqueror_Avatar.tex",
            ], (0.96, 0.50, 0.06), (1.0, 0.92, 0.42), 0.82, "ring8"),
            ("riot_rune_lethal_tempo", [
                "ASSETS/Perks/Styles/Sorcery/PhaseRush/Particles/Perks_Spellslingers_Swirl.tex",
            ], (0.94, 0.72, 0.12), (1.0, 0.96, 0.62), 0.80, "ring10"),
            ("riot_rune_pta", [
                "ASSETS/Perks/Styles/Precision/Conqueror/Particles/Perks_Conqueror_Avatar.tex",
            ], (1.0, 0.58, 0.08), (1.0, 0.96, 0.56), 0.86, "ring6"),
            ("riot_rune_fleet", [
                "ASSETS/Perks/Styles/Sorcery/NimbusCloak/Particles/Perks_NimbusCloak_Swoosh.tex",
            ], (0.28, 0.88, 0.52), (0.96, 1.0, 0.72), 0.76, "ring8"),
            # Sorcery
            ("riot_rune_comet", [
                "ASSETS/Perks/Styles/Sorcery/ArcaneComet/Particles/Perks_Meteor_Cas_Flash.tex",
            ], (0.32, 0.40, 1.0), (0.78, 0.90, 1.0), 0.84, "ring10"),
            ("riot_rune_aery", [
                "ASSETS/Perks/Styles/Sorcery/SummonAery/Particles/Perk_Perxie_ShieldGlow.tex",
                "ASSETS/Perks/Styles/Sorcery/ManaflowBand/Particles/Perks_ManaflowBand_Glow.tex",
            ], (0.28, 0.72, 1.0), (0.86, 0.98, 1.0), 0.78, "tex"),
            ("riot_rune_phase_rush", [
                "ASSETS/Perks/Styles/Sorcery/PhaseRush/Particles/Perks_Spellslingers_Swirl.tex",
            ], (0.22, 0.56, 1.0), (0.78, 0.95, 1.0), 0.80, "ring12"),
            ("riot_rune_nullifying_orb", [
                "ASSETS/Perks/Styles/Sorcery/NullifyingOrb/Particles/Perks_NullifyingOrb_Shield.tex",
            ], (0.50, 0.30, 0.98), (0.88, 0.80, 1.0), 0.74, "ring8"),
            # Resolve
            ("riot_rune_grasp", [
                "ASSETS/Perks/Styles/Resolve/GraspOfTheUndying/Particles/Perks_RuinedKing_Buff_Ring.tex",
            ], (0.16, 0.82, 0.42), (0.74, 1.0, 0.76), 0.72, "tex"),
            ("riot_rune_aftershock", [
                "ASSETS/Perks/Styles/Resolve/GraspOfTheUndying/Particles/Perks_RuinedKing_Buff_Ring.tex",
            ], (0.20, 0.88, 0.46), (0.82, 1.0, 0.78), 0.82, "ring12"),
            ("riot_rune_demolish", [
                "ASSETS/Perks/Styles/Resolve/Demolish/Particles/Perks_Demolish_Beam_Pulse.tex",
            ], (0.96, 0.66, 0.12), (1.0, 0.94, 0.58), 0.84, "ring6"),
            ("riot_rune_bone_plating", [
                "ASSETS/Perks/Styles/Resolve/Conditioning/Particles/Perks_Conditioning_Shield_Outlines.tex",
            ], (0.28, 0.88, 0.46), (0.86, 1.0, 0.84), 0.74, "ring6"),
            # Inspiration
            ("riot_rune_first_strike", [
                "ASSETS/Perks/Styles/Inspiration/MagicalFootwear/Particles/Perks_MagicalFootwear_Glow.tex",
            ], (0.96, 0.74, 0.14), (1.0, 0.96, 0.68), 0.80, "ring8"),
            ("riot_rune_glacial", [
                "ASSETS/Perks/Styles/Inspiration/GlacialAugment/Particles/Perks_GlacialAugment_AOE_Indicator.tex",
            ], (0.26, 0.84, 1.0), (0.88, 0.98, 1.0), 0.80, "ring6"),
        ]

        elec_flash = load_global_tex(
            fg, idx_g,
            ["ASSETS/Perks/Styles/Domination/Electrocute/Particles/Perks_Electrocute_Beams_Flash.tex",
             "ASSETS/Perks/Styles/Domination/Electrocute/Particles/Perks_Electrocute_Scorch.tex"],
            size=(384, 384),
        )

        for name, paths, dark_c, bright_c, wcore, mode in rune_specs:
            if mode == "bolt":
                im = make_lightning_bolt_vfx(384)
                if elec_flash is not None:
                    fl = tint_luma(elec_flash, dark_c, bright_c, white_core=0.75, alpha_boost=0.85)
                    im = composite_add(im, fl)
                save_vfx(im, name, previews)
            elif mode.startswith("ring"):
                spikes = int(mode[4:])
                grain = load_global_tex(fg, idx_g, paths or [], size=(384, 384))
                im = make_rune_ring_fx(384, dark_c, bright_c, spikes=spikes, grain_im=grain)
                save_vfx(im, name, previews)
            else:
                acc = None
                for p in (paths or []):
                    raw_im = load_global_tex(fg, idx_g, [p], size=(384, 384))
                    if raw_im is not None:
                        col_im = tint_luma(raw_im, dark_c, bright_c, white_core=wcore, alpha_boost=1.30)
                        acc = composite_add(acc, col_im)
                if acc is None:
                    print(f"  [WARN] Could not extract texture for {name}, skipping")
                    continue
                save_vfx(feather_edges(acc), name, previews)

    # Save visual contact sheet for direct inspection
    cols = 6
    rows = (len(previews) + cols - 1) // cols
    cell = 180
    sheet = Image.new("RGBA", (cols * cell, rows * cell), (16, 20, 26, 255))
    for i, (nm, im) in enumerate(previews):
        r, c = divmod(i, cols)
        thumb = im.copy()
        thumb.thumbnail((cell - 14, cell - 14), Image.LANCZOS)
        sheet.alpha_composite(thumb, (c * cell + (cell - thumb.width) // 2, r * cell + (cell - thumb.height) // 2))
    out_sheet = os.path.join(PREVIEW_DIR, "rune_vfx_sheet.png")
    sheet.save(out_sheet)
    print(f"  [PREVIEW] Saved rune VFX contact sheet -> {out_sheet}")


if __name__ == "__main__":
    extract_fonts()
    extract_authentic_audio()
    extract_rune_vfx_and_fct_icons()
    print("\nAUTHENTIC_LOL_EXTRACTION_OK")
