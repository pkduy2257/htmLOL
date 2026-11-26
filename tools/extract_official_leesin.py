import struct
import xxhash
import zstandard as zstd
import os

wad1 = r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets.wad"
wad2 = r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets2.wad"

icon_list = [
    ("64.png", "v1/champion-icons/64.png"),
    ("LeeSinP.png", "assets/characters/leesin/hud/icons2d/leesinp.png"),
    ("LeeSinQ1.png", "assets/characters/leesin/hud/icons2d/leesinq1.png"),
    ("LeeSinW1.png", "assets/characters/leesin/hud/icons2d/leesinw1.png"),
    ("LeeSinE1.png", "assets/characters/leesin/hud/icons2d/leesine1.png"),
    ("LeeSinR.png", "assets/characters/leesin/hud/icons2d/leesinr.png"),
    ("LeeSinSplash.jpg", "assets/characters/leesin/skins/base/images/leesin_splash_centered_0.jpg"),
    ("LeeSinLoadScreen.jpg", "assets/characters/leesin/skins/base/leesinloadscreen_0.jpg")
]

prefix = "plugins/rcp-be-lol-game-data/global/default/"
targets = {}
for name, subpath in icon_list:
    full_path = (prefix + subpath).lower()
    h = xxhash.xxh64(full_path.encode('utf-8')).intdigest()
    targets[h] = (name, full_path)

out_dir = r"d:\github-code\game test\tools\extracted_riot\leesin_official"
os.makedirs(out_dir, exist_ok=True)

dctx = zstd.ZstdDecompressor()

for wp in [wad1, wad2]:
    print(f"Scanning {os.path.basename(wp)}...")
    with open(wp, "rb") as f:
        f.seek(268)
        cnt = struct.unpack("<I", f.read(4))[0]
        for _ in range(cnt):
            entry_data = f.read(32)
            h, off, c_sz, u_sz, c_type = struct.unpack("<QIIIB", entry_data[:21])
            if h in targets:
                name, full_p = targets[h]
                curr_pos = f.tell()
                f.seek(off)
                raw = f.read(c_sz)
                decomp = dctx.decompress(raw, max_output_size=u_sz) if c_type == 3 else raw
                f.seek(curr_pos)
                out_path = os.path.join(out_dir, name)
                with open(out_path, "wb") as out_f:
                    out_f.write(decomp)
                print(f"  EXTRACTED: {name} ({len(decomp)} bytes) from {full_p}")
