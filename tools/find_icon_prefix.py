import struct
import xxhash

wad_path = r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets.wad"
wad2_path = r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets2.wad"

def check_wad_for_icon(wp):
    with open(wp, "rb") as f:
        f.seek(268)
        cnt = struct.unpack("<I", f.read(4))[0]
        entries = set()
        for _ in range(cnt):
            entry_data = f.read(32)
            h = struct.unpack("<Q", entry_data[:8])[0]
            entries.add(h)
            
    print(f"Loaded {len(entries)} hashes from {os.path.basename(wp)}")
    
    stem = "v1/champion-icons/64.png"
    stem2 = "assets/characters/leesin/hud/icons2d/leesinp.png"
    
    prefixes = [
        "",
        "plugins/rcp-be-lol-game-data/",
        "plugins/rcp-be-lol-game-data/global/default/",
        "plugins/rcp-be-lol-game-data/global/default/assets/",
        "plugins/rcp-be-lol-game-data/assets/",
        "global/default/",
        "assets/",
        "v1/",
        "lol-game-data/",
        "lol-game-data/assets/",
    ]
    
    for s in [stem, stem2, "characters/leesin/hud/icons2d/leesinp.png", "leesinp.png", "64.png"]:
        for pfx in prefixes:
            cand = (pfx + s).lower()
            h = xxhash.xxh64(cand.encode('utf-8')).intdigest()
            if h in entries:
                print(f"  FOUND MATCH in {os.path.basename(wp)}: '{cand}' -> {h:016x}")
                return cand

import os
check_wad_for_icon(wad_path)
check_wad_for_icon(wad2_path)
