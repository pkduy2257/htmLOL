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
        if b'"id":64' in decomp and b'"name":"Lee Sin"' in decomp:
            print(f"FOUND Lee Sin JSON: entry {h} ({len(decomp)} bytes)")
            data = json.loads(decomp.decode('utf-8'))
            print("Name:", data.get("name"))
            print("Title:", data.get("title"))
            print("Short Bio:", data.get("shortBio")[:150] if data.get("shortBio") else "N/A")
            print("Passive:", data.get("passive", {}).get("name"))
            print("Passive Desc:", data.get("passive", {}).get("description")[:120])
            print("Spells:")
            for sp in data.get("spells", []):
                print(f"  [{sp.get('spellKey')}] {sp.get('name')}: {sp.get('description')[:100]}...")
            
            # Save formatted JSON
            with open(r"d:\github-code\game test\tools\leesin_vi_VN.json", "w", encoding="utf-8") as out:
                json.dump(data, out, ensure_ascii=False, indent=2)
            print("Saved leesin_vi_VN.json successfully!")
            break
