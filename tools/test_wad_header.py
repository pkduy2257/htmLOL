import struct
import zstandard as zstd
import zlib

def inspect_wad(path):
    print(f"=== Inspecting: {path} ===")
    with open(path, "rb") as f:
        magic, major, minor = struct.unpack("2sBB", f.read(4))
        print(f"Magic: {magic}, Version: {major}.{minor}")
        
        # Test signature format
        # In WAD v3:
        # Option A: 256 bytes signature (v3.0)
        # Option B: 1 byte sig_len + sig_len bytes (v3.1+)
        # Option C: 256 bytes sig or 0 bytes sig if minor == 4?
        f.seek(4)
        sig_len = struct.unpack("B", f.read(1))[0]
        print(f"Byte at offset 4: {sig_len}")
        
        # Let's inspect bytes 4 to 280
        f.seek(4)
        head_data = f.read(280)
        
        # Try finding file count:
        # Usually file count is uint32 and corresponds to file size ~ count * 32
        for test_offset in [4, 4 + 256, 4 + 256 + 8, 4 + 1 + sig_len, 4 + 1 + sig_len + 8]:
            if test_offset + 4 <= len(head_data) + 4:
                f.seek(test_offset)
                cnt = struct.unpack("<I", f.read(4))[0]
                print(f"Offset {test_offset}: uint32 = {cnt}")

inspect_wad(r"C:\Riot Games\League of Legends\Plugins\rcp-fe-audio\assets.wad")
