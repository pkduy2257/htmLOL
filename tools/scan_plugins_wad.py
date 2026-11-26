import struct
import zstandard as zstd
import zlib
import json
import os

plugin_dir = r"C:\Riot Games\League of Legends\Plugins"

def scan_plugins():
    summary = []
    for root, dirs, files in os.walk(plugin_dir):
        for f in files:
            if f.endswith(".wad"):
                fp = os.path.join(root, f)
                rel = os.path.relpath(fp, plugin_dir)
                try:
                    with open(fp, "rb") as fl:
                        magic, major, minor = struct.unpack("2sBB", fl.read(4))
                        fl.seek(268)
                        entry_count = struct.unpack("<I", fl.read(4))[0]
                        summary.append({
                            "rel": rel,
                            "size_mb": round(os.path.getsize(fp) / (1024*1024), 2),
                            "entries": entry_count,
                            "version": f"{major}.{minor}"
                        })
                except Exception as e:
                    summary.append({
                        "rel": rel,
                        "size_mb": round(os.path.getsize(fp) / (1024*1024), 2),
                        "error": str(e)
                    })
    return summary

res = scan_plugins()
print(f"Total WAD files in Plugins: {len(res)}")
for r in sorted(res, key=lambda x: x.get("size_mb", 0), reverse=True)[:25]:
    print(f"  {r['size_mb']:8.2f} MB | {r.get('entries', 'N/A'):6} entries | {r['rel']}")
