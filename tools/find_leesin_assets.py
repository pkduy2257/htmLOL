import struct
import xxhash
import zstandard as zstd
import os

def find_asset_in_wad(wad_path, paths_to_find, out_dir):
    os.makedirs(out_dir, exist_ok=True)
    print(f"Scanning WAD: {os.path.basename(wad_path)} for {len(paths_to_find)} assets...")
    
    with open(wad_path, "rb") as f:
        f.seek(268)
        cnt = struct.unpack("<I", f.read(4))[0]
        entries = {}
        for _ in range(cnt):
            entry_data = f.read(32)
            h, offset, comp_size, uncomp_size, comp_type = struct.unpack("<QIIIB", entry_data[:21])
            entries[h] = (offset, comp_size, uncomp_size, comp_type)
            
        dctx = zstd.ZstdDecompressor()
        found = 0
        for p in paths_to_find:
            # Generate hash variants
            clean_p = p.lstrip("/").lower()
            prefixes = [
                "",
                "plugins/rcp-be-lol-game-data/global/default/",
                "plugins/rcp-be-lol-game-data/",
                "assets/",
                "data/",
            ]
            for pfx in prefixes:
                cand = (pfx + clean_p).lower()
                h = xxhash.xxh64(cand.encode('utf-8')).intdigest()
                if h in entries:
                    off, c_sz, u_sz, c_type = entries[h]
                    f.seek(off)
                    raw = f.read(c_sz)
                    decomp = dctx.decompress(raw, max_output_size=u_sz) if c_type == 3 else raw
                    out_name = os.path.basename(p)
                    out_path = os.path.join(out_dir, out_name)
                    with open(out_path, "wb") as out_f:
                        out_f.write(decomp)
                    print(f"  FOUND & EXTRACTED: {out_name} ({len(decomp)} bytes) from candidate '{cand}'")
                    found += 1
                    break
        print(f"Total found in {os.path.basename(wad_path)}: {found}/{len(paths_to_find)}")

targets = [
    "/lol-game-data/assets/v1/champion-icons/64.png",
    "/lol-game-data/assets/ASSETS/Characters/LeeSin/HUD/Icons2D/LeeSinP.png",
    "/lol-game-data/assets/ASSETS/Characters/LeeSin/HUD/Icons2D/LeeSinQ1.png",
    "/lol-game-data/assets/ASSETS/Characters/LeeSin/HUD/Icons2D/LeeSinW1.png",
    "/lol-game-data/assets/ASSETS/Characters/LeeSin/HUD/Icons2D/LeeSinE1.png",
    "/lol-game-data/assets/ASSETS/Characters/LeeSin/HUD/Icons2D/LeeSinR.png",
    "/lol-game-data/assets/ASSETS/Characters/LeeSin/Skins/Base/Images/leesin_splash_centered_0.jpg",
    "/lol-game-data/assets/ASSETS/Characters/LeeSin/Skins/Base/LeeSinLoadScreen_0.jpg",
]

out_dir = r"d:\github-code\game test\tools\extracted_riot\leesin_icons"
find_asset_in_wad(r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets.wad", targets, out_dir)
find_asset_in_wad(r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\LeeSin.wad.client", targets, out_dir)
