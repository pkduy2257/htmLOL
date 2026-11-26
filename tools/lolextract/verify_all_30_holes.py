from PIL import Image, ImageDraw
import math

im = Image.open(r"D:\github-code\game test\game model\map11\clean\ground_mid_clean_preview.png").convert("RGB")
draw = ImageDraw.Draw(im)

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

all_30 = [
    # Blue Base & Lanes
    ("B_NEX",  (1562, 1662), (0, 220, 255)),
    ("B_NT1",  (1748, 2270), (0, 220, 255)),
    ("B_NT2",  (2177, 1807), (0, 220, 255)),
    ("B_IT",   (1171, 3571), (80, 255, 160)),
    ("B_IM",   (3203, 3208), (80, 255, 160)),
    ("B_IB",   (3452, 1236), (80, 255, 160)),
    ("B_MT3",  (3651, 3696), (255, 255, 0)),
    ("B_MT2",  (5048, 4812), (255, 255, 0)),
    ("B_MT1",  (5846.1, 6396.75), (255, 120, 0)),
    ("B_TT3",  (1169, 4287), (255, 255, 0)),
    ("B_TT2",  (1512, 6699), (255, 255, 0)),
    ("B_TT1",  (981, 10441), (255, 255, 0)),
    ("B_BT3",  (4281, 1253), (255, 255, 0)),
    ("B_BT2",  (6919, 1483), (255, 255, 0)),
    ("B_BT1",  (10504, 1029), (255, 255, 0)),
    # Red Base & Lanes
    ("R_NEX",  (13177, 13207), (255, 80, 80)),
    ("R_NT1",  (12611, 13084), (255, 80, 80)),
    ("R_NT2",  (13052, 12612), (255, 80, 80)),
    ("R_IT",   (11261, 13676), (255, 140, 255)),
    ("R_IM",   (11598, 11667), (255, 140, 255)),
    ("R_IB",   (13604, 11316), (255, 140, 255)),
    ("R_MT3",  (11134, 11207), (255, 255, 0)),
    ("R_MT2",  (9767, 10113), (255, 255, 0)),
    ("R_MT1",  (8955.34, 8510.48), (255, 120, 0)),
    ("R_TT3",  (10481, 13650), (255, 255, 0)),
    ("R_TT2",  (7943, 13411), (255, 255, 0)),
    ("R_TT1",  (4318, 13875), (255, 255, 0)),
    ("R_BT3",  (13624, 10572), (255, 255, 0)),
    ("R_BT2",  (13327, 8226), (255, 255, 0)),
    ("R_BT1",  (13866, 4505), (255, 255, 0)),
]

for label, (rx, rz), col in all_30:
    px, py = to_px(rx, rz)
    r = 8
    draw.ellipse((px-r, py-r, px+r, py+r), outline=col, width=2)
    draw.line((px-12, py, px+12, py), fill=col, width=1)
    draw.line((px, py-12, px, py+12), fill=col, width=1)
    draw.text((px+9, py-6), label, fill=col)

out = r"D:\github-code\game test\game model\map11\clean\all_30_holes_verified.png"
im.save(out)
print("Saved:", out)
