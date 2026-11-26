import os

folder = r"d:\github-code\game test\tools\extracted_riot\champ_select"
for f in os.listdir(folder):
    if f.endswith(".json") or f.endswith(".js"):
        fp = os.path.join(folder, f)
        print(f"File: {f} ({os.path.getsize(fp)} bytes)")
        with open(fp, "r", encoding="utf-8", errors="ignore") as fl:
            content = fl.read()
            # Search for audio paths or .ogg in content
            import re
            matches = re.findall(r'[\w\-\/\.]+\.ogg', content)
            print(f"Found {len(matches)} .ogg references in {f}:")
            for m in matches[:15]:
                print("  ", m)
