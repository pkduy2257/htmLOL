import struct
import zstandard as zstd
import zlib
import os

def analyze_wad_types(wad_path):
    print(f"\nAnalyzing: {os.path.basename(os.path.dirname(wad_path))}/{os.path.basename(wad_path)}")
    with open(wad_path, "rb") as f:
        magic, major, minor = struct.unpack("2sBB", f.read(4))
        f.seek(268)
        entry_count = struct.unpack("<I", f.read(4))[0]
        
        entries = []
        for _ in range(entry_count):
            entry_data = f.read(32)
            path_hash, offset, comp_size, uncomp_size, comp_type = struct.unpack("<QIIIB", entry_data[:21])
            entries.append((f"{path_hash:016x}", offset, comp_size, uncomp_size, comp_type))
            
        dctx = zstd.ZstdDecompressor()
        type_dist = {}
        detected = []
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
                
            if not decomp:
                continue
                
            sig = decomp[:16]
            ext = "unknown"
            if sig.startswith(b"OggS"): ext = "ogg"
            elif sig.startswith(b"\x89PNG"): ext = "png"
            elif sig.startswith(b"RIFF") and b"WEBP" in sig: ext = "webp"
            elif sig.startswith(b"RIFF") and b"WAVE" in sig: ext = "wav"
            elif sig.startswith(b"DDS "): ext = "dds"
            elif sig.startswith(b"{\n") or sig.startswith(b"{\"") or sig.startswith(b"[\n"): ext = "json"
            elif sig.startswith(b"<svg") or b"<svg" in sig: ext = "svg"
            elif sig.startswith(b"BKHD"): ext = "bnk"
            elif sig.startswith(b"r3d2"): ext = "r3d2"
            elif b"function" in sig or b"var " in sig or b"const " in sig: ext = "js"
            elif b"/*" in sig or b"@charset" in sig or b".css" in sig: ext = "css"
            
            type_dist[ext] = type_dist.get(ext, 0) + 1
            if ext in ["ogg", "wav", "png", "webp", "json"] and len(detected) < 15:
                detected.append((h, ext, len(decomp), decomp[:40]))
                
        print(f"  Total Entries: {entry_count}, Breakdown: {type_dist}")
        print("  First samples:")
        for h, ext, sz, head in detected[:8]:
            print(f"    [{h}] .{ext:4s} ({sz:7d} bytes) - {head}")

analyze_wad_types(r"C:\Riot Games\League of Legends\Plugins\rcp-fe-lol-champ-select\assets.wad")
analyze_wad_types(r"C:\Riot Games\League of Legends\Plugins\rcp-fe-lol-uikit\assets.wad")
analyze_wad_types(r"C:\Riot Games\League of Legends\Plugins\rcp-fe-audio\assets.wad")
