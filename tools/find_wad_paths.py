import struct
import zstandard as zstd
import zlib
import re
import xxhash

wad_path = r"C:\Riot Games\League of Legends\Plugins\rcp-fe-lol-champ-select\assets.wad"

with open(wad_path, "rb") as f:
    f.seek(268)
    cnt = struct.unpack("<I", f.read(4))[0]
    entries = []
    for _ in range(cnt):
        entry_data = f.read(32)
        path_hash, offset, comp_size, uncomp_size, comp_type = struct.unpack("<QIIIB", entry_data[:21])
        entries.append((path_hash, offset, comp_size, uncomp_size, comp_type))
        
    dctx = zstd.ZstdDecompressor()
    all_strings = set()
    for phash, off, c_sz, u_sz, c_type in entries:
        if c_sz == 0: continue
        f.seek(off)
        raw = f.read(c_sz)
        decomp = None
        if c_type == 0: decomp = raw
        elif c_type == 1:
            try: decomp = zlib.decompress(raw)
            except: pass
        elif c_type == 3:
            try: decomp = dctx.decompress(raw, max_output_size=u_sz)
            except: pass
            
        if decomp:
            # find all paths or sound names
            matches = re.findall(b'([a-zA-Z0-9_\\-\\./]+\\.(?:ogg|png|svg|json|wav|mp3))', decomp)
            for m in matches:
                try:
                    s = m.decode('ascii')
                    all_strings.add(s)
                except:
                    pass

print(f"Found {len(all_strings)} filenames inside decompressed files!")
ogg_strings = [s for s in all_strings if s.endswith('.ogg')]
print(f"OGG paths ({len(ogg_strings)}):")
for s in sorted(ogg_strings)[:30]:
    print("  ", s)
