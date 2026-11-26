from PIL import Image
import os

tex_dir = r"D:\github-code\game test\SummonersRift\SummonersRift\Textures"
dds_files = [f for f in os.listdir(tex_dir) if f.endswith(".dds")]
print(f"Total DDS files in Textures: {len(dds_files)}")

for f in dds_files[:5]:
    fp = os.path.join(tex_dir, f)
    try:
        im = Image.open(fp)
        print(f"  {f:40s} | size={im.size}, mode={im.mode}, format={im.format}")
    except Exception as e:
        print(f"  {f:40s} | FAILED: {e}")
