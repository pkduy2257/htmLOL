"""
Extract official Riot Wwise SFX for Lee Sin, Yasuo, Zed, and Summoner's Rift Turrets,
plus authentic Summoner's Rift foliage/bush and brazier flame textures directly from
local League of Legends WAD archives.
"""
import io
import os
import struct
import sys
import numpy as np
from PIL import Image
import zstandard as zstd

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import extract_wwise_vo as wvo
import wadhash
from build_clean_map_45 import tex_to_png

AUDIO_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Audio"
TEX_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\ModelTextures"
PREVIEW_OUT = r"D:\github-code\game test\artifacts\foliage_preview"

SFX_SPEC = {
    r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\LeeSin.wad.client": {
        "sfx_leesin_aa": ["Play_sfx_LeeSin_LeeSinBasicAttack_OnHit", "Play_sfx_LeeSin_LeeSinBasicAttack_OnCast"],
        "sfx_leesin_crit": ["Play_sfx_LeeSin_LeeSinCritAttack_OnHit", "Play_sfx_LeeSin_LeeSinCritAttack_OnCast"],
        "sfx_leesin_q1": ["Play_sfx_LeeSin_LeeSinQOne_OnCast", "Play_sfx_LeeSin_LeeSinQOne_OnMissileLaunch"],
        "sfx_leesin_q1_hit": ["Play_sfx_LeeSin_LeeSinQOne_OnHit"],
        "sfx_leesin_q2": ["Play_sfx_LeeSin_LeeSinQTwo_OnCast", "Play_sfx_LeeSin_LeeSinQTwoDash_buffactivate"],
        "sfx_leesin_w": ["Play_sfx_LeeSin_LeeSinWOne_OnCast", "Play_sfx_LeeSin_LeeSinWOneShield_OnBuffActivate"],
        "sfx_leesin_e": ["Play_sfx_LeeSin_LeeSinEOne_OnCast", "Play_sfx_LeeSin_LeeSinEOne_OnHitLocation"],
        "sfx_leesin_r": ["Play_sfx_LeeSin_LeeSinR_OnCast"],
        "sfx_leesin_r_hit": ["Play_sfx_LeeSin_LeeSinR_OnHit"],
    },
    r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\Yasuo.wad.client": {
        "sfx_yasuo_aa": ["Play_sfx_Yasuo_YasuoBasicAttack_OnHit", "Play_sfx_Yasuo_YasuoBasicAttack_OnCast"],
        "sfx_yasuo_crit": ["Play_sfx_Yasuo_YasuoCritAttack_OnHit", "Play_sfx_Yasuo_YasuoCritAttack_OnCast"],
        "sfx_yasuo_q": ["Play_sfx_Yasuo_YasuoQW_OnCast", "Play_sfx_Yasuo_YasuoQ2_OnCast"],
        "sfx_yasuo_q_hit": ["Play_sfx_Yasuo_YasuoQ_hit"],
        "sfx_yasuo_q3": ["Play_sfx_Yasuo_YasuoQ3W_OnCast", "Play_sfx_Yasuo_YasuoQ3W_missilelaunch"],
        "sfx_yasuo_w": ["Play_sfx_Yasuo_YasuoWMovingWall_OnCast", "Play_sfx_Yasuo_YasuoWMovingWall_buffactivate"],
        "sfx_yasuo_w_hit": ["Play_sfx_Yasuo_YasuoWMovingWall_hit"],
        "sfx_yasuo_e": ["Play_sfx_Yasuo_YasuoDashWrapper_cast", "Play_sfx_Yasuo_YasuoDashWrapper_hit"],
        "sfx_yasuo_r": ["Play_sfx_Yasuo_YasuoRDummySpell_OnCast", "Play_sfx_Yasuo_YasuoRKnockUpCombo_OnBuffActivate"],
    },
    r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\Zed.wad.client": {
        "sfx_zed_aa": ["Play_sfx_Zed_ZedBasicAttack_OnHit", "Play_sfx_Zed_ZedBasicAttack_OnCast"],
        "sfx_zed_crit": ["Play_sfx_Zed_ZedCritAttack_OnHit", "Play_sfx_Zed_ZedCritAttack_OnCast"],
        "sfx_zed_q": ["Play_sfx_Zed_ZedQ_OnCast", "Play_sfx_Zed_ZedQMissile_OnMissileLaunch"],
        "sfx_zed_q_hit": ["Play_sfx_Zed_ZedShurikenMisOne_hit", "Play_sfx_Zed_ZedShurikenMisTwo_hit"],
        "sfx_zed_w": ["Play_sfx_Zed_ZedShadowDash_OnCast1", "Play_sfx_Zed_ZedShadowDashMissile_OnMissileLaunch"],
        "sfx_zed_w2": ["Play_sfx_Zed_ZedW2_OnCast"],
        "sfx_zed_e": ["Play_sfx_Zed_ZedE_cast", "Play_sfx_Zed_ZedE_hit"],
        "sfx_zed_r": ["Play_sfx_Zed_ZedR_OnCast", "Play_sfx_Zed_ZedR_cast"],
        "sfx_zed_r_pop": ["Play_sfx_Zed_ZedUltExecute_buffdeactivate", "Play_sfx_Zed_ZedUlt_hit"],
    },
    r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Map11.wad.client": {
        "sfx_turret_shot": [
            "Play_sfx_Env_Bloom_Blue_TurretChampionBasicAttack_missilelaunch",
            "Play_sfx_Env_BlackRose_TurretChampionBasicAttack_missilelaunch",
            "Play_sfx_Env_Bloom_Blue_TurretBasicAttack_missilelaunch6",
        ],
        "sfx_turret_hit": [
            "Play_sfx_Env_Bloom_Blue_TurretChampionBasicAttack_hit",
            "Play_sfx_Env_BlackRose_TurretChampionBasicAttack_hit",
        ],
        "sfx_turret_destroy": [
            "Play_sfx_ENV_OrderTurret_break01",
            "Play_sfx_Env_Bloom_Turret_death",
            "Play_sfx_Env_BlackRose_Turret_death",
        ],
    },
}

MAP11_WAD = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Map11.wad.client"
FOLIAGE_TEX_CANDIDATES = {
    "ivern_grass": "ASSETS/Characters/Ivern/Skins/Base/Particles/Ivern_Base_Q_mis_Grass.tex",
    "rengar_grass": "ASSETS/Characters/Rengar/Skins/Base/Particles/Rengar_Base_P_Leap_Grass.tex",
    "ward_grass": "ASSETS/Characters/SightWard/Skins/Skin237/Particles/SightWard_Skin237_Z_GrassTxt.tex",
    "common_leaf": "ASSETS/Characters/Fizz/Skins/Base/Particles/common_leaf_01.tex",
    "brazier_glow": "ASSETS/Characters/DoomBots_Cauldron/Skins/Base/Particles/SRU_brazierFire_glow.tex",
    "brazier_flame": "ASSETS/Characters/SightWard/Skins/Skin73/Particles/common_SRU_Brazier_Flame_Temp_01.tex",
}


def load_wad_wwise_safe(wad_path: str):
    """Load WEMs from both .wpk and .bnk (DIDX+DATA) + HIRC objects from .bnk."""
    idx = wvo.read_wad_index(wad_path)
    wems = {}
    objs = {}
    with open(wad_path, "rb") as f:
        for h, ent in idx.items():
            if ent[3] not in (0, 1, 3):
                continue
            d = wvo.extract_entry(f, ent)
            if not d or len(d) < 16:
                continue
            if d[:4] == b"r3d2":
                ver, count = struct.unpack_from("<II", d, 4)
                if ver == 1 and 1 <= count <= 50000 and 12 + count * 4 <= len(d):
                    try:
                        wems.update(wvo.parse_wpk(d))
                    except Exception:
                        pass
            elif d[:4] == b"BKHD":
                # Parse HIRC, DIDX, DATA sections
                pos = 0
                didx = []
                data_body = None
                while pos + 8 <= len(d):
                    tag = d[pos : pos + 4]
                    sz = struct.unpack_from("<I", d, pos + 4)[0]
                    body = d[pos + 8 : pos + 8 + sz]
                    pos += 8 + sz
                    if tag == b"HIRC" and len(body) >= 4:
                        cnt = struct.unpack_from("<I", body, 0)[0]
                        p = 4
                        for _ in range(cnt):
                            if p + 9 > len(body):
                                break
                            otype = body[p]
                            osz = struct.unpack_from("<I", body, p + 1)[0]
                            obody = body[p + 5 : p + 5 + osz]
                            if len(obody) >= 4:
                                oid = struct.unpack_from("<I", obody, 0)[0]
                                objs[oid] = (otype, obody)
                            p += 5 + osz
                    elif tag == b"DIDX":
                        for off in range(0, len(body) - 11, 12):
                            wid, woff, wsz = struct.unpack_from("<III", body, off)
                            didx.append((wid, woff, wsz))
                    elif tag == b"DATA":
                        data_body = body
                if didx and data_body is not None:
                    for wid, woff, wsz in didx:
                        if woff + wsz <= len(data_body) and wsz > 64:
                            wems[wid] = data_body[woff : woff + wsz]
    return wems, objs


def extract_all_sfx():
    os.makedirs(AUDIO_OUT, exist_ok=True)
    ok = 0
    missing = []
    for wad_path, mapping in SFX_SPEC.items():
        print(f"\n[WAD] {os.path.basename(wad_path)}")
        wems, objs = load_wad_wwise_safe(wad_path)
        print(f"  Loaded WEMs={len(wems)}, HIRC={len(objs)}")
        for out_name, events in mapping.items():
            chosen_wem = None
            chosen_evt = None
            for ev in events:
                ids = wvo.resolve_event_wems(ev, objs, wems)
                if ids:
                    chosen_wem = ids[0]
                    chosen_evt = ev
                    break
            if chosen_wem is None:
                print(f"  [MISS] {out_name} <- {events}")
                missing.append(out_name)
                continue
            wav_bytes = wvo.decode_wem_to_unity_wav(wems[chosen_wem], target_sr=22050, max_seconds=2.4)
            out_path = os.path.join(AUDIO_OUT, out_name + ".bytes")
            with open(out_path, "wb") as f:
                f.write(wav_bytes)
            print(f"  [OK] {out_name}.bytes ({len(wav_bytes)//1024} KB) <- {chosen_evt} (wem={chosen_wem})")
            ok += 1
    print(f"\nSFX Summary: {ok} extracted, {len(missing)} missing: {missing}")


def extract_foliage_and_torch_textures():
    os.makedirs(TEX_OUT, exist_ok=True)
    os.makedirs(PREVIEW_OUT, exist_ok=True)
    idx = wvo.read_wad_index(MAP11_WAD)
    with open(MAP11_WAD, "rb") as f:
        for key, asset_path in FOLIAGE_TEX_CANDIDATES.items():
            h = wadhash.xxh64(asset_path)
            ent = idx.get(h)
            if ent is None:
                print(f"  [TEX MISS] {key}: {asset_path}")
                continue
            raw = wvo.extract_entry(f, ent)
            out_png = os.path.join(PREVIEW_OUT, key + ".png")
            if raw and tex_to_png(raw, out_png):
                im = Image.open(out_png)
                print(f"  [TEX OK] {key}: {im.size} {im.mode} -> {out_png}")
            else:
                print(f"  [TEX FAIL] {key}")

    # Also convert 4x_base_south_foliage.dds from SummonersRift export for inspection
    sr_fol = r"D:\github-code\game test\SummonersRift\SummonersRift\Textures\4x_base_south_foliage.dds"
    if os.path.exists(sr_fol):
        im = Image.open(sr_fol).convert("RGBA")
        out_png = os.path.join(PREVIEW_OUT, "sr_base_south_foliage.png")
        im.save(out_png)
        print(f"  [SR OK] sr_base_south_foliage: {im.size} -> {out_png}")


if __name__ == "__main__":
    extract_all_sfx()
    extract_foliage_and_torch_textures()
