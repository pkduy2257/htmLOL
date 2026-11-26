import os
import struct

def analyze_oggs(folder):
    files = []
    for f in os.listdir(folder):
        if f.endswith(".ogg"):
            fp = os.path.join(folder, f)
            sz = os.path.getsize(fp)
            files.append((f, sz))
    files.sort(key=lambda x: x[1], reverse=True)
    print(f"\nFolder: {os.path.basename(folder)} (Total {len(files)} oggs)")
    for f, sz in files[:15]:
        print(f"  {f:25s}: {sz:9d} bytes ({sz/1024:.1f} KB)")

analyze_oggs(r"d:\github-code\game test\tools\extracted_riot\champ_select")
analyze_oggs(r"d:\github-code\game test\tools\extracted_riot\uikit")
