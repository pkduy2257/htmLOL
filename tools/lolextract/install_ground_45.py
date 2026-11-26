from PIL import Image, ImageDraw
import shutil, math

raw_path = r"D:\github-code\game test\game model\map11\clean45\ground45_raw.png"
final_png = r"D:\github-code\game test\game model\map11\clean45\ground_mid_45.png"
dest_bytes = r"d:\github-code\game test\client\MobaClient\Assets\Resources\PixelArt\ground_mid.bytes"

im = Image.open(raw_path).convert("RGB")
flipped = im.transpose(Image.FLIP_TOP_BOTTOM)
flipped.save(final_png, "PNG", optimize=True)
shutil.copyfile(final_png, dest_bytes)

# Draw Mid lane corridor y=0 (from 300 to 14100) + both Mid T1 towers onto preview
prev = flipped.resize((1609, 1184), Image.LANCZOS)
draw = ImageDraw.Draw(prev)
SIN56 = math.sin(math.radians(56.0))
ORIGIN_X = 590.71 / 20.0
ORIGIN_Z = (2369.0 - 2028.8) / (20.0 * SIN56)
C45 = math.cos(math.radians(45.0))

def sim_to_px(along_u, side_u):
    a = along_u / 100.0
    s = side_u / 100.0
    wx = ORIGIN_X + a * C45 - s * C45
    wz = ORIGIN_Z + a * C45 + s * C45
    return wx * 20.0 * 0.5, (2369.0 - wz * 20.0 * SIN56) * 0.5

p0 = sim_to_px(300, 0)
p1 = sim_to_px(14100, 0)
draw.line([p0, p1], fill=(0, 255, 255), width=2)
for label, (ax, sy), col in [
    ("B_FOUNT", (300, 0), (0, 220, 255)),
    ("R_FOUNT", (14100, 0), (255, 100, 100)),
    ("B_T1", (5353.4, 352.0), (255, 255, 0)),
    ("R_T1", (9046.6, -352.0), (255, 255, 0)),
]:
    x, y = sim_to_px(ax, sy)
    draw.ellipse((x-8, y-8, x+8, y+8), outline=col, width=2)
    draw.text((x+10, y-6), label, fill=col)

prev_path = r"D:\github-code\game test\game model\map11\clean45\verify_45_corridor.png"
prev.save(prev_path)
print("Installed clean 45-degree ground_mid.bytes and saved:", prev_path)
