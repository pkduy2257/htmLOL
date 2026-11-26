import struct
import zstandard as zstd
import re

wad_path = r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets.wad"

with open(wad_path, "rb") as f:
    f.seek(268)
    cnt = struct.unpack("<I", f.read(4))[0]
    print(f"Total entries in default-assets.wad: {cnt}")
    
    dctx = zstd.ZstdDecompressor()
    # Read first 100 entries to inspect any JSON or filenames
    entries = []
    for _ in range(100):
        entry_data = f.read(32)
        h, off, c_sz, u_sz, c_type = struct.unpack("<QIIIB", entry_data[:21])
        entries.append((h, off, c_sz, u_sz, c_type))
        
    for h, off, c_sz, u_sz, c_type in entries[:20]:
        f.seek(off)
        raw = f.read(c_sz)
        decomp = dctx.decompress(raw, max_output_size=u_sz) if c_type == 3 else raw
        sig = decomp[:16]
        # Check if json or text
        if b"plugins/" in decomp or b"assets/" in decomp or b"lol-game-data" in decomp:
            matches = re.findall(b'([a-zA-Z0-9_\\-\\./]+\\.(?:png|jpg|json))', decomp)
            print(f"Entry {h:016x} matches: {matches[:5]}")
            break
        print(f"Entry {h:016x}: sig={sig}")
