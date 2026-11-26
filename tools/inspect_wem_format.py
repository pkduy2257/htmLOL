import struct
import zstandard as zstd

def inspect_wem_format(wad_path):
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
                magic, ver, count = struct.unpack("<4sII", decomp[:12])
                offsets = struct.unpack(f"<{count}I", decomp[12:12 + count*4])
                for o in offsets[:3]:
                    doff, dsz, nlen = struct.unpack("<III", decomp[o:o+12])
                    name = decomp[o+12:o+12+nlen*2].decode("utf-16le", errors="ignore").rstrip("\x00")
                    sub_data = decomp[doff:doff+dsz]
                    riff, size, wave = struct.unpack("<4sI4s", sub_data[:12])
                    fmt_sig, fmt_sz = struct.unpack("<4sI", sub_data[12:20])
                    fmt_tag, channels, sample_rate = struct.unpack("<HHI", sub_data[20:28])
                    print(f"File {name}: format_tag=0x{fmt_tag:04x}, channels={channels}, rate={sample_rate}")
                break

inspect_wem_format(r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Champions\LeeSin.vi_VN.wad.client")
