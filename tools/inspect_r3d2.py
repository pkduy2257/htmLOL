import struct
import zstandard as zstd
import zlib
import os

def inspect_r3d2(wad_path):
    print(f"\nInspecting container in: {os.path.basename(wad_path)}")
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
            decomp = None
            if c_type == 0: decomp = raw
            elif c_type == 3: decomp = dctx.decompress(raw, max_output_size=u_sz)
            
            if decomp and decomp.startswith(b"r3d2"):
                print(f"  Found r3d2 file {h} (size {len(decomp)})")
                # Parse r3d2 header
                # magic (4 bytes 'r3d2'), version (4 bytes uint32), count (4 bytes uint32)
                magic, ver, file_cnt = struct.unpack("<4sII", decomp[:12])
                print(f"    Magic: {magic}, Version: {ver}, Subfile Count: {file_cnt}")
                # Let's inspect subfiles
                # In r3d2, each subfile header typically has file size, offset, or name
                # Let's see the first 200 bytes
                print(f"    Header bytes: {decomp[:100]}")
                break

inspect_r3d2(r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\LeeSin.vi_VN.wad.client")
inspect_r3d2(r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Common.vi_VN.wad.client")
