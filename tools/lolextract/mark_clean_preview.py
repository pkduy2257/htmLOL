from PIL import Image, ImageDraw
import math

raw = Image.open(r"D:\github-code\game test\game model\map11\clean\ground_clean_raw.png")
flipped = raw.transpose(Image.FLIP_TOP_BOTTOM)
flipped.save(r"D:\github-code\game test\game model\map11\clean\ground_clean_preview.png")

# Draw crosshairs at official coordinates (scaled 0.5)
draw = ImageDraw.Draw(flipped)
SIN56 = math.sin(math.radians(56.0))
ORIGIN_X = 590.71 / 20.0
ORIGIN_Z = (2369.0 - 2028.8) / (20.0 * SIN56)
C45 = math.cos(math.radians(45.0))
ORDER_TURRET = (5846.1, 6396.75)
CHAOS_TURRET = (8955.34, 8510.48)
dx = CHAOS_TURRET[0] - ORDER_TURRET[0]
dz = CHAOS_TURRET[1] - ORDER_TURRET[1]
L = math.hypot(dx, dz)
UX, UZ = dx / L, dz / L

def to_px(rx, rz):
    ax, az = rx - ORDER_TURRET[0], rz - ORDER_TURRET[1]
    along = (ax * UX + az * UZ) / 100.0 + 53.2
    side = (-ax * UZ + az * UX) / 100.0
    wx = ORIGIN_X + along * C45 - side * C45
    wz = ORIGIN_Z + along * C45 + side * C45
    px = wx * 20.0 * 0.5
    py = (2369.0 - wz * 20.0 * SIN56) * 0.5
    return px, py

landmarks = [
    ("B_NEX", (1562.0, 1662.0)),
    ("B_NT1", (1748.0, 2270.0)),
    ("B_NT2", (2177.0, 1807.0)),
    ("B_INH", (3203.0, 3208.0)),
    ("B_T3",  (3651.0, 3696.0)),
    ("B_T2",  (5048.0, 4812.0)),
    ("B_T1",  (5846.1, 6396.75)),
    ("R_T1",  (8955.34, 8510.48)),
    ("R_T2",  (9767.0, 10113.0)),
    ("R_T3",  (11134.0, 11207.0)),
    ("R_INH", (11598.0, 11667.0)),
    ("R_NT1", (12611.0, 13084.0)),
    ("R_NT2", (13052.0, 12612.0)),
    ("R_NEX", (13177.0, 13207.0)),
]

for name, (rx, rz) in landmarks:
    px, py = to_px(rx, rz)
    r = 10
    draw.ellipse((px-r, py-r, px+r, py+r), outline=(255, 40, 40), width=2)
    draw.line((px-16, py, px+16, py), fill=(255, 255, 0), width=2)
    draw.line((px, py-16, px, py+16), fill=(255, 255, 0), width=2)
    draw.text((px+12, py-8), name, fill=(255, 255, 0))

flipped.save(r"D:\github-code\game test\game model\map11\clean\ground_clean_marked.png")
print("Saved preview & marked images!")
