import struct
import zstandard as zstd
import zlib
import json
import os

def extract_wad_info(path, max_entries=50):
    print(f"\n==========================================")
    print(f"Inspecting WAD: {path}")
    print(f"==========================================")
    with open(path, "rb") as f:
        magic, major, minor = struct.unpack("2sBB", f.read(4))
        sig = f.read(256)
        checksum = struct.unpack("<Q", f.read(8))[0]
        entry_count = struct.unpack("<I", f.read(4))[0]
        print(f"Version: {major}.{minor}, Entry Count: {entry_count}")
        
        entries = []
        for i in range(entry_count):
            entry_data = f.read(32)
            path_hash, offset, comp_size, uncomp_size, comp_type = struct.unpack("<QIIIB", entry_data[:21])
            entries.append({
                "index": i,
                "hash": f"{path_hash:016x}",
                "offset": offset,
                "comp_size": comp_size,
                "uncomp_size": uncomp_size,
                "comp_type": comp_type,
            })
            
        dctx = zstd.ZstdDecompressor()
        
        # Sample decompress some entries to identify types
        type_counts = {}
        sample_files = []
        for i, e in enumerate(entries[:max_entries]):
            if e['comp_size'] == 0:
                continue
            f.seek(e['offset'])
            raw = f.read(e['comp_size'])
            decomp = None
            if e['comp_type'] == 0:
                decomp = raw
            elif e['comp_type'] == 1:
                try: decomp = zlib.decompress(raw)
                except: pass
            elif e['comp_type'] == 3:
                try: decomp = dctx.decompress(raw, max_output_size=e['uncomp_size'])
                except Exception as ex: print(f"Error {i}: {ex}")
                
            if decomp:
                header = decomp[:16]
                kind = "unknown"
                if header.startswith(b"{\n") or header.startswith(b"{\"") or header.startswith(b"[\n"):
                    kind = "json"
                elif header.startswith(b"OggS"):
                    kind = "ogg"
                elif header.startswith(b"\x89PNG"):
                    kind = "png"
                elif header.startswith(b"DDS "):
                    kind = "dds"
                elif header.startswith(b"RIFF") and b"WAVE" in header:
                    kind = "wav"
                elif header.startswith(b"BKHD"):
                    kind = "bnk"
                elif header.startswith(b"PROP"):
                    kind = "bin"
                elif header.startswith(b"r3d2"):
                    kind = "r3d2"
                
                type_counts[kind] = type_counts.get(kind, 0) + 1
                if i < 15:
                    sample_files.append((e['hash'], kind, len(decomp), decomp[:60]))
                    
        print(f"Sample type breakdown (first {max_entries}): {type_counts}")
        print("Sample files:")
        for h, k, sz, snip in sample_files:
            print(f"  [{h}] {k:6s} {sz:8d} bytes | {repr(snip)}")

extract_wad_info(r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\vi_VN-assets.wad", max_entries=40)
extract_wad_info(r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Common.vi_VN.wad.client", max_entries=20)
extract_wad_info(r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\LeeSin.vi_VN.wad.client", max_entries=20)
