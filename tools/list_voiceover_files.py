import struct
import zstandard as zstd
import os

def list_all_subfiles(wad_path):
    print(f"\nListing all subfiles in: {os.path.basename(wad_path)}")
    with open(wad_path, "rb") as f:
        f.seek(268)
        cnt = struct.unpack("<I", f.read(4))[0]
        entries = []
        for _ in range(cnt):
            entry_data = f.read(32)
            path_hash, offset, comp_size, uncomp_size, comp_type = struct.unpack("<QIIIB", entry_data[:21])
            entries.append((f"{path_hash:016x}", offset, comp_size, uncomp_size, comp_type))
            
        dctx = zstd.ZstdDecompressor()
        all_wem = []
        for h, off, c_sz, u_sz, c_type in entries:
            f.seek(off)
            raw = f.read(c_sz)
            decomp = dctx.decompress(raw, max_output_size=u_sz) if c_type == 3 else raw
            if decomp.startswith(b"r3d2"):
                magic, ver, count = struct.unpack("<4sII", decomp[:12])
                offsets = struct.unpack(f"<{count}I", decomp[12:12 + count*4])
                for o in offsets:
                    doff, dsz, nlen = struct.unpack("<III", decomp[o:o+12])
                    name = decomp[o+12:o+12+nlen*2].decode("utf-16le", errors="ignore").rstrip("\x00")
                    head = decomp[doff:doff+16]
                    all_wem.append((name, dsz, head))
                    
        print(f"Total WEM files: {len(all_wem)}")
        for name, sz, head in all_wem[:15]:
            print(f"  {name:25s} ({sz:7d} bytes) | {head}")

list_all_subfiles(r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\LeeSin.vi_VN.wad.client")
list_all_subfiles(r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Map11.vi_VN.wad.client")
list_all_subfiles(r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Common.vi_VN.wad.client")
