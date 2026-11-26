from PIL import Image
import shutil

raw_path = r"D:\github-code\game test\game model\map11\clean\ground_clean_full_raw.png"
final_png = r"D:\github-code\game test\game model\map11\clean\ground_mid_clean.png"
dest_bytes = r"d:\github-code\game test\client\MobaClient\Assets\Resources\PixelArt\ground_mid.bytes"

im = Image.open(raw_path).convert("RGB")
flipped = im.transpose(Image.FLIP_TOP_BOTTOM)
flipped.save(final_png, "PNG", optimize=True)
shutil.copyfile(final_png, dest_bytes)

# Save a smaller preview for visual inspection
preview = flipped.resize((1609, 1184), Image.LANCZOS)
preview.save(r"D:\github-code\game test\game model\map11\clean\ground_mid_clean_preview.png")
print(f"Saved {final_png} ({flipped.size}) and copied to {dest_bytes}")
