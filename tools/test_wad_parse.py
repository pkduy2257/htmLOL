import struct
import zstandard as zstd
import zlib
import os

def parse_wad(path):
    print(f"=== Parsing WAD: {path} ===")
    with open(path, "rb") as f:
        magic, major, minor = struct.unpack("2sBB", f.read(4))
        sig = f.read(256)
        checksum = struct.unpack("<Q", f.read(8))[0]
        entry_count = struct.unpack("<I", f.read(4))[0]
        print(f"Version: {major}.{minor}, Entries: {entry_count}")
        
        entries = []
        for i in range(entry_count):
            entry_data = f.read(32)
            path_hash, offset, comp_size, uncomp_size, comp_type = struct.unpack("<QIIIB", entry_data[:21])
            # Remaining 11 bytes of entry
            entries.append({
                "hash": f"{path_hash:016x}",
                "offset": offset,
                "comp_size": comp_size,
                "uncomp_size": uncomp_size,
                "comp_type": comp_type,
            })
            
        for i, e in enumerate(entries[:10]):
            print(f"Entry {i}: hash={e['hash']}, offset={e['offset']}, comp={e['comp_size']}, uncomp={e['uncomp_size']}, type={e['comp_type']}")
            
        # Test decompressing first entry
        if entries:
            e0 = entries[0]
            f.seek(e0['offset'])
            raw = f.read(e0['comp_size'])
            print(f"Raw first 16 bytes: {raw[:16].hex()}")
            
            decomp = None
            if e0['comp_type'] == 0: # uncompressed
                decomp = raw
            elif e0['comp_type'] == 1: # gzip
                decomp = zlib.decompress(raw, zlib.MAX_WBITS | 16)
            elif e0['comp_type'] == 3: # zstd
                dctx = zstd.ZstdDecompressor()
                decomp = dctx.decompress(raw, max_output_size=e0['uncomp_size'])
            else:
                try:
                    dctx = zstd.ZstdDecompressor()
                    decomp = dctx.decompress(raw, max_output_size=e0['uncomp_size'])
                    print("Zstd succeeded!")
                except Exception as ex:
                    print(f"Zstd failed: {ex}")
                    try:
                        decomp = zlib.decompress(raw)
                        print("Zlib succeeded!")
                    except Exception as ez:
                        print(f"Zlib failed: {ez}")
                        
            if decomp:
                print(f"Decompressed size: {len(decomp)} (expected {e0['uncomp_size']})")
                print(f"First 64 bytes: {decomp[:64]}")

parse_wad(r"C:\Riot Games\League of Legends\Plugins\rcp-fe-audio\assets.wad")
