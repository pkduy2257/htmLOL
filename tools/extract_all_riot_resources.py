import os
import struct
import json
import xxhash
import zstandard as zstd
import zlib
import soundfile as sf
import numpy as np

RIOT_ROOT = r"C:\Riot Games\League of Legends"
PLUGINS_DIR = os.path.join(RIOT_ROOT, "Plugins")
GAME_DIR = os.path.join(RIOT_ROOT, "Game")
CLIENT_RESOURCES = r"d:\github-code\game test\client\MobaClient\Assets\Resources"

def get_wad_entries(wad_path):
    with open(wad_path, "rb") as f:
        magic, major, minor = struct.unpack("2sBB", f.read(4))
        f.seek(268)
        cnt = struct.unpack("<I", f.read(4))[0]
        entries = {}
        for _ in range(cnt):
            entry_data = f.read(32)
            h, off, c_sz, u_sz, c_type = struct.unpack("<QIIIB", entry_data[:21])
            entries[h] = (off, c_sz, u_sz, c_type)
    return entries

def read_wad_entry(f, entry_info, dctx):
    off, c_sz, u_sz, c_type = entry_info
    if c_sz == 0:
        return b""
    f.seek(off)
    raw = f.read(c_sz)
    if c_type == 0:
        return raw
    elif c_type == 1:
        return zlib.decompress(raw)
    elif c_type == 3:
        return dctx.decompress(raw, max_output_size=u_sz)
    return raw

def convert_ogg_bytes_to_wav_bytes(ogg_bytes):
    import io
    bio = io.BytesIO(ogg_bytes)
    data, samplerate = sf.read(bio)
    if len(data.shape) > 1 and data.shape[1] > 1:
        mono = data.mean(axis=1)
    else:
        mono = data
    out_bio = io.BytesIO()
    sf.write(out_bio, mono, samplerate, format='WAV', subtype='PCM_16')
    return out_bio.getvalue()

def run_extraction():
    print("==================================================")
    print("EXTRACTING OFFICIAL RIOT ASSETS INTO UNITY CLIENT")
    print("==================================================")
    
    dctx = zstd.ZstdDecompressor()
    audio_out = os.path.join(CLIENT_RESOURCES, "Audio")
    icons_out = os.path.join(CLIENT_RESOURCES, "Icons")
    ui_out = os.path.join(CLIENT_RESOURCES, "UI")
    os.makedirs(audio_out, exist_ok=True)
    os.makedirs(icons_out, exist_ok=True)
    os.makedirs(ui_out, exist_ok=True)
    
    # 1. Champ Select Audio from rcp-fe-lol-champ-select/assets.wad
    champ_select_wad = os.path.join(PLUGINS_DIR, "rcp-fe-lol-champ-select", "assets.wad")
    audio_map = {
        "champ_select_draft": "plugins/rcp-fe-lol-champ-select/global/default/sounds/music-cs-draft-pick-base-layer-01.ogg",
        "champ_select_final_60s": "plugins/rcp-fe-lol-champ-select/global/default/sounds/music-cs-draft-finalization-60sec-01.ogg",
        "champ_select_intro": "plugins/rcp-fe-lol-champ-select/global/default/sounds/sfx-cs-draft-10ban-intro.ogg",
        "champ_select_lock_in": "plugins/rcp-fe-lol-champ-select/global/default/sounds/sfx-cs-draft-10ban-team-bans-locked.ogg",
        "champ_select_stinger": "plugins/rcp-fe-lol-champ-select/global/default/sounds/sfx-champstinger-bravery.ogg",
        "champ_select_pick": "plugins/rcp-fe-lol-champ-select/global/default/sounds/sfx-cs-aram-card-select.ogg",
        "button_click": "plugins/rcp-fe-lol-champ-select/global/default/sounds/sfx-cs-draft-ban-button-click.ogg",
        "button_hover": "plugins/rcp-fe-lol-champ-select/global/default/sounds/sfx-cs-draft-ban-button-hover.ogg",
    }
    
    print("\n--- 1. Processing Champ Select Audio ---")
    cs_entries = get_wad_entries(champ_select_wad)
    with open(champ_select_wad, "rb") as f:
        for out_name, full_path in audio_map.items():
            h = xxhash.xxh64(full_path.lower().encode('utf-8')).intdigest()
            if h in cs_entries:
                ogg_data = read_wad_entry(f, cs_entries[h], dctx)
                wav_data = convert_ogg_bytes_to_wav_bytes(ogg_data)
                dest = os.path.join(audio_out, f"{out_name}.bytes")
                with open(dest, "wb") as out_f:
                    out_f.write(wav_data)
                print(f"  [OK] Extracted {out_name}.bytes ({len(wav_data)} bytes) from {full_path}")
            else:
                print(f"  [FAIL] Hash not found for {full_path}")

    # 2. Lee Sin HD Icons and Splash from rcp-be-lol-game-data
    print("\n--- 2. Processing Lee Sin HD Icons & Splash ---")
    be_wad = os.path.join(PLUGINS_DIR, "rcp-be-lol-game-data", "default-assets2.wad")
    be_entries = get_wad_entries(be_wad)
    
    icon_map = {
        "champion_LeeSin.bytes": "plugins/rcp-be-lol-game-data/global/default/v1/champion-icons/64.png",
        "passive_LeeSin.bytes": "plugins/rcp-be-lol-game-data/global/default/assets/characters/leesin/hud/icons2d/leesinp.png",
        "spell_LeeSinQOne.bytes": "plugins/rcp-be-lol-game-data/global/default/assets/characters/leesin/hud/icons2d/leesinq1.png",
        "spell_LeeSinWOne.bytes": "plugins/rcp-be-lol-game-data/global/default/assets/characters/leesin/hud/icons2d/leesinw1.png",
        "spell_LeeSinEOne.bytes": "plugins/rcp-be-lol-game-data/global/default/assets/characters/leesin/hud/icons2d/leesine1.png",
        "spell_LeeSinR.bytes": "plugins/rcp-be-lol-game-data/global/default/assets/characters/leesin/hud/icons2d/leesinr.png",
        "splash_LeeSin.bytes": "plugins/rcp-be-lol-game-data/global/default/assets/characters/leesin/skins/base/images/leesin_splash_centered_0.jpg",
        "loadscreen_LeeSin.bytes": "plugins/rcp-be-lol-game-data/global/default/assets/characters/leesin/skins/base/leesinloadscreen_0.jpg",
    }
    
    with open(be_wad, "rb") as f:
        for out_name, full_path in icon_map.items():
            h = xxhash.xxh64(full_path.lower().encode('utf-8')).intdigest()
            if h in be_entries:
                img_data = read_wad_entry(f, be_entries[h], dctx)
                target_folder = icons_out if "splash" not in out_name and "loadscreen" not in out_name else ui_out
                dest = os.path.join(target_folder, out_name)
                with open(dest, "wb") as out_f:
                    out_f.write(img_data)
                print(f"  [OK] Extracted {out_name} ({len(img_data)} bytes)")
            else:
                print(f"  [FAIL] Hash not found for {full_path}")

    # 3. Item Icons from rcp-be-lol-game-data
    print("\n--- 3. Processing Core Item Icons ---")
    items_json_path = r"d:\github-code\game test\tools\extracted_riot\items_vi_VN.json"
    if os.path.exists(items_json_path):
        with open(items_json_path, "r", encoding="utf-8") as f:
            items_data = json.load(f)
        
        # Key item IDs
        key_ids = [1001, 1004, 1006, 1011, 1028, 1029, 1033, 1036, 1037, 1038, 1042, 1043, 1053, 1055, 1057, 1083, 2003, 3006, 3009, 3031, 3044, 3046, 3047, 3053, 3065, 3067, 3071, 3072, 3077, 3111, 3123, 3133, 3143, 3157, 3340, 3742]
        with open(be_wad, "rb") as f:
            for it in items_data:
                iid = it.get("id")
                if iid in key_ids:
                    icon_rel = it.get("iconPath")
                    if icon_rel:
                        # e.g. /lol-game-data/assets/ASSETS/Items/Icons2D/1001_Class_T1_BootsofSpeed.png
                        # prefix is plugins/rcp-be-lol-game-data/global/default/ + subpath
                        sub = icon_rel.replace("/lol-game-data/assets/", "").lower()
                        full_p = f"plugins/rcp-be-lol-game-data/global/default/{sub}"
                        h = xxhash.xxh64(full_p.encode('utf-8')).intdigest()
                        if h in be_entries:
                            it_bytes = read_wad_entry(f, be_entries[h], dctx)
                            dest = os.path.join(icons_out, f"item_{iid}.bytes")
                            with open(dest, "wb") as out_f:
                                out_f.write(it_bytes)
                            print(f"  [OK] Extracted item_{iid}.bytes ({len(it_bytes)} bytes) - {it.get('name')}")

    print("\n==================================================")
    print("ALL RIOT ASSETS SUCCESSFULLY EXTRACTED & INTEGRATED!")
    print("==================================================")

if __name__ == "__main__":
    run_extraction()
