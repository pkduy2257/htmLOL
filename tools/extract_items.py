import struct
import zstandard as zstd
import json

wad_path = r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\vi_VN-assets.wad"

with open(wad_path, "rb") as f:
    f.seek(268)
    cnt = struct.unpack("<I", f.read(4))[0]
    entries = []
    for _ in range(cnt):
        entry_data = f.read(32)
        path_hash, offset, comp_size, uncomp_size, comp_type = struct.unpack("<QIIIB", entry_data[:21])
        entries.append((f"{path_hash:016x}", offset, comp_size, uncomp_size, comp_type))
        
    dctx = zstd.ZstdDecompressor()
    for h, off, c_sz, u_sz, c_type in entries:
        f.seek(off)
        raw = f.read(c_sz)
        decomp = dctx.decompress(raw, max_output_size=u_sz) if c_type == 3 else raw
        if b'"categories"' in decomp and b'"from"' in decomp and b'"priceTotal"' in decomp:
            print(f"FOUND items.json: entry {h} ({len(decomp)} bytes)")
            items = json.loads(decomp.decode('utf-8'))
            print(f"Total items in League of Legends: {len(items)}")
            for it in items[:8]:
                print(f"  [{it.get('id')}] {it.get('name')}: {it.get('priceTotal')} Vàng | {it.get('iconPath')}")
                
            with open(r"d:\github-code\game test\tools\extracted_riot\items_vi_VN.json", "w", encoding="utf-8") as out:
                json.dump(items, out, ensure_ascii=False, indent=2)
            print("Saved items_vi_VN.json successfully!")
            break
