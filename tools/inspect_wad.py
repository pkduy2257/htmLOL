import os
import struct

sample_paths = [
    r"C:\Riot Games\League of Legends\Plugins\rcp-fe-audio\assets.wad",
    r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\vi_VN-assets.wad",
    r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\LeeSin.wad.client",
    r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping"
]

for p in sample_paths:
    if os.path.isdir(p):
        print(f"\n--- Directory: {p} ---")
        for f in os.listdir(p)[:5]:
            fp = os.path.join(p, f)
            print(f"  {f} ({os.path.getsize(fp)} bytes)")
        continue
        
    if not os.path.exists(p):
        print(f"Not found: {p}")
        continue
    size = os.path.getsize(p)
    print(f"\n--- File: {p} ({size} bytes) ---")
    with open(p, "rb") as f:
        magic = f.read(4)
        print("Magic:", magic)
        f.seek(0)
        data = f.read(64)
        print("First 32 bytes hex:", data[:32].hex())
