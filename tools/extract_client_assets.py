import struct
import zstandard as zstd
import zlib
import os

def extract_named_assets(wad_path, out_dir):
    os.makedirs(out_dir, exist_ok=True)
    print(f"Extracting assets from {os.path.basename(wad_path)} -> {out_dir}")
    with open(wad_path, "rb") as f:
        f.seek(268)
        cnt = struct.unpack("<I", f.read(4))[0]
        entries = []
        for _ in range(cnt):
            entry_data = f.read(32)
            path_hash, offset, comp_size, uncomp_size, comp_type = struct.unpack("<QIIIB", entry_data[:21])
            entries.append((f"{path_hash:016x}", offset, comp_size, uncomp_size, comp_type))
            
        dctx = zstd.ZstdDecompressor()
        extracted = {}
        for h, off, c_sz, u_sz, c_type in entries:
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
                
            if not decomp: continue
            
            sig = decomp[:16]
            ext = None
            if sig.startswith(b"OggS"): ext = "ogg"
            elif sig.startswith(b"\x89PNG"): ext = "png"
            elif sig.startswith(b"RIFF") and b"WEBP" in sig: ext = "webp"
            elif sig.startswith(b"{\n") or sig.startswith(b"{\"") or sig.startswith(b"[\n"): ext = "json"
            
            if ext:
                out_path = os.path.join(out_dir, f"{h}.{ext}")
                with open(out_path, "wb") as out_f:
                    out_f.write(decomp)
                extracted[ext] = extracted.get(ext, 0) + 1
                
        print(f"Extracted summary: {extracted}")

out_base = r"d:\github-code\game test\tools\extracted_riot"
extract_named_assets(r"C:\Riot Games\League of Legends\Plugins\rcp-fe-lol-champ-select\assets.wad", os.path.join(out_base, "champ_select"))
extract_named_assets(r"C:\Riot Games\League of Legends\Plugins\rcp-fe-lol-uikit\assets.wad", os.path.join(out_base, "uikit"))
extract_named_assets(r"C:\Riot Games\League of Legends\Plugins\rcp-fe-audio\assets.wad", os.path.join(out_base, "audio"))
