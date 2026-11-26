import struct
import zstandard as zstd
import os

def parse_r3d2_package(decomp):
    # Magic (4s) = r3d2, Version (I) = 1, SubfileCount (I)
    magic, ver, count = struct.unpack("<4sII", decomp[:12])
    print(f"Parsing r3d2: magic={magic}, version={ver}, count={count}")
    
    # Table of offsets to file entries
    # The first count*4 bytes after offset 12 are offsets to file descriptors
    offsets = struct.unpack(f"<{count}I", decomp[12:12 + count*4])
    
    files = []
    for off in offsets:
        # File descriptor format:
        # offset (uint32 or uint64?), size (uint32), name_len (uint32), name (name_len*2 bytes UTF-16)
        data_off, data_sz, name_len = struct.unpack("<III", decomp[off:off+12])
        name_bytes = decomp[off+12:off+12 + name_len*2]
        name = name_bytes.decode("utf-16le", errors="ignore").rstrip("\x00")
        files.append((name, data_off, data_sz))
        
    print(f"Extracted {len(files)} subfile descriptors:")
    for name, doff, dsz in files[:10]:
        sub_data = decomp[doff:doff+dsz]
        sub_head = sub_data[:16]
        print(f"  {name:25s} | offset={doff:8d}, size={dsz:8d} | header={sub_head}")
        
    return files

def test_extract_common():
    wad_path = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Common.vi_VN.wad.client"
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
            if decomp.startswith(b"r3d2"):
                parse_r3d2_package(decomp)
                break

test_extract_common()
