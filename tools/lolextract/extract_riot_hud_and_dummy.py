"""
Extract authentic League of Legends HUD pieces from UI.wad.client (clarity_hudatlas.tex,
statspanel_atlas.tex, goldicon.tex, turret_5plate.tex) AND convert the official Riot
PracticeTool_TargetDummy (.skn + .tex from Map11.wad.client) into a Unity-ready .obj + .png.
"""
import io
import os
import struct
import sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import extract_wwise_vo as wvo
import wadhash

UI_WAD = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\UI.wad.client"
MAP11_WAD = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Map11.wad.client"

HUD_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\UI\RiotHud"
MODEL_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Models"
MTEX_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\ModelTextures"
PREVIEW_OUT = r"D:\github-code\game test\artifacts\riot_hud_pieces"


def decode_riot_tex(data: bytes) -> Image.Image | None:
    if data[:4] == b"DDS ":
        return Image.open(io.BytesIO(data)).convert("RGBA")
    if data[:4] != b"TEX\x00":
        return None
    w, h = struct.unpack_from("<HH", data, 4)
    fmt = data[9]
    block = {10: 8, 12: 16}.get(fmt)

    def lvl_sz(lw, lh):
        if block:
            return max(1, (lw + 3) // 4) * max(1, (lh + 3) // 4) * block
        return lw * lh * 4

    full_sz = lvl_sz(w, h)
    start = len(data) - full_sz
    if start < 12:
        w, h = max(1, w // 2), max(1, h // 2)
        full_sz = lvl_sz(w, h)
        start = len(data) - full_sz
    if start < 12:
        return None
    if fmt == 10:
        return Image.frombytes("RGBA", (w, h), data[start : start + full_sz], "bcn", 1)
    if fmt == 12:
        return Image.frombytes("RGBA", (w, h), data[start : start + full_sz], "bcn", 3)
    if fmt == 20:
        return Image.frombytes("RGBA", (w, h), data[start : start + full_sz], "raw", "BGRA")
    return None


def tight_crop(im: Image.Image, box: tuple[int, int, int, int], alpha_thresh: int = 8) -> Image.Image:
    sub = im.crop(box)
    arr = np.array(sub)
    mask = arr[:, :, 3] > alpha_thresh
    if not np.any(mask):
        return sub
    ys, xs = np.where(mask)
    return sub.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))


def save_piece(im: Image.Image, name: str):
    im.save(os.path.join(HUD_OUT, name + ".bytes"), format="PNG")
    im.save(os.path.join(PREVIEW_OUT, name + ".png"), format="PNG")
    print(f"  [HUD] {name}.bytes -> {im.size}")


def extract_hud_pieces():
    os.makedirs(HUD_OUT, exist_ok=True)
    os.makedirs(PREVIEW_OUT, exist_ok=True)

    atlas = Image.open(r"D:\github-code\game test\artifacts\riot_hud_clean\clarity_hudatlas.png").convert("RGBA")
    stats = Image.open(r"D:\github-code\game test\artifacts\riot_hud_clean\statspanel_atlas.png").convert("RGBA")

    # Exact regions verified from clarity_hudatlas.png (1024x1024):
    # 1. Minimap sculpted brass frame (top-left huge hollow square frame)
    save_piece(tight_crop(atlas, (24, 84, 354, 404)), "hud_minimap_frame")
    # 2. Sculpted round champion portrait ring with level medallion socket (bottom-left)
    save_piece(tight_crop(atlas, (0, 636, 174, 804)), "hud_portrait_ring")
    # 3. Center ability console frame (angled bevels + curved left cutout for portrait ring)
    save_piece(tight_crop(atlas, (186, 634, 774, 814)), "hud_ability_frame")
    # 4. Right inventory panel frame (6 item sockets + ward + recall socket)
    save_piece(tight_crop(atlas, (2, 404, 250, 578)), "hud_inventory_frame")
    # 5. Gold shop bar with official sculpted coins
    save_piece(tight_crop(atlas, (2, 586, 206, 626)), "hud_gold_bar")
    # 6. Stats panel frame (left angled bevel panel)
    save_piece(tight_crop(atlas, (250, 426, 662, 574)), "hud_stats_frame")
    # 7. Official Riot teal-and-gold glowing Level-Up chevron button
    save_piece(tight_crop(atlas, (470, 190, 528, 250)), "hud_levelup_btn")
    # 8. Official curved purple XP arc
    save_piece(tight_crop(atlas, (612, 842, 670, 974)), "hud_xp_arc")
    # 9. Official textured Resource Bars (HP green, Energy yellow, Mana blue, Wind/Flow cyan-silver)
    save_piece(tight_crop(atlas, (0, 896, 462, 916)), "hud_bar_hp")
    save_piece(tight_crop(atlas, (0, 853, 462, 874)), "hud_bar_energy")
    save_piece(tight_crop(atlas, (0, 918, 462, 938)), "hud_bar_mana")
    save_piece(tight_crop(atlas, (0, 960, 462, 980)), "hud_bar_flow")
    save_piece(tight_crop(atlas, (0, 981, 462, 1002)), "hud_bar_cyan")

    # 10. Official Riot Stat Icons from statspanel_atlas.png (512x512, 4x4 grid at bottom-center x=228..338, y=402..512)
    # Find exact 4x4 icons using connected bounding regions inside (228, 404, 342, 512)
    grid_x = [(229, 256), (257, 284), (285, 312), (313, 340)]
    grid_y = [(406, 432), (432, 458), (458, 484), (484, 511)]
    stat_map = {
        "stat_ad": (2, 0),     # Orange axe/sword (Attack Damage)
        "stat_ap": (3, 0),     # Purple comet/staff (Ability Power)
        "stat_ar": (2, 1),     # Gold shield (Armor)
        "stat_mr": (3, 1),     # Cyan ring/shield (Magic Resist)
        "stat_as": (0, 2),     # Yellow crossed swords (Attack Speed)
        "stat_lt": (0, 1),     # Red broken shield (Lethality / Armor Pen)
        "stat_crit": (0, 3),   # Red burst/explosion (Critical Strike)
        "stat_ah": (3, 2),     # Hourglass (Ability Haste)
        "stat_ms": (2, 3),     # White winged boot (Move Speed)
    }
    for name, (col, row) in stat_map.items():
        box = (grid_x[col][0], grid_y[row][0], grid_x[col][1], grid_y[row][1])
        save_piece(tight_crop(stats, box), name)

    # 11. Official gold coin & minimap turret icon
    gold = Image.open(r"D:\github-code\game test\artifacts\riot_hud_clean\goldicon.png").convert("RGBA")
    save_piece(gold, "icon_gold")
    turret_mm = Image.open(r"D:\github-code\game test\artifacts\riot_hud_clean\turret_5plate.png").convert("RGBA")
    save_piece(turret_mm, "icon_minimap_turret")


def parse_skn_to_obj(skn_bytes: bytes, obj_path: str):
    """Parse League of Legends .skn binary mesh (v1/v2/v4) and write a Unity-ready .obj scaled 1:100."""
    magic, major, minor = struct.unpack_from("<IHH", skn_bytes, 0)
    assert magic == 0x00112233, f"Bad SKN magic {hex(magic)}"
    pos = 8
    if major >= 1:
        num_mats = struct.unpack_from("<I", skn_bytes, pos)[0]
        pos += 4 + num_mats * 80  # 64B name + 4*u32 (startVert, numVerts, startIdx, numIdx)
    if major >= 4:
        pos += 4  # flags
    num_idx, num_verts = struct.unpack_from("<II", skn_bytes, pos)
    pos += 8
    vsize = 52
    if major >= 4:
        vsize = struct.unpack_from("<I", skn_bytes, pos)[0]
        pos += 4
        # Skip vertexType (4B) + boundingBox (24B) + boundingSphere (16B) = 44B
        pos += 44
    indices = struct.unpack_from(f"<{num_idx}H", skn_bytes, pos)
    pos += num_idx * 2

    verts = []
    norms = []
    uvs = []
    for i in range(num_verts):
        voff = pos + i * vsize
        px, py, pz = struct.unpack_from("<fff", skn_bytes, voff)
        # Skip 4B bone indices + 16B bone weights -> normals at +32, uv at +44
        nx, ny, nz = struct.unpack_from("<fff", skn_bytes, voff + 32)
        u, v = struct.unpack_from("<ff", skn_bytes, voff + 44)
        # League units -> Unity meters (1/100), mirror X to match Unity left-handed coords
        verts.append((-px / 100.0, py / 100.0, pz / 100.0))
        norms.append((-nx, ny, nz))
        uvs.append((u, 1.0 - v))

    with open(obj_path, "w", encoding="utf-8") as f:
        f.write("# Official League of Legends PracticeTool_TargetDummy mesh\n")
        f.write("o TargetDummy\n")
        for x, y, z in verts:
            f.write(f"v {x:.5f} {y:.5f} {z:.5f}\n")
        for u, v in uvs:
            f.write(f"vt {u:.5f} {v:.5f}\n")
        for nx, ny, nz in norms:
            f.write(f"vn {nx:.5f} {ny:.5f} {nz:.5f}\n")
        for i in range(0, len(indices) - 2, 3):
            a, b, c = indices[i] + 1, indices[i + 1] + 1, indices[i + 2] + 1
            # Flip winding because X was negated
            f.write(f"f {a}/{a}/{a} {c}/{c}/{c} {b}/{b}/{b}\n")
    print(f"  [SKN->OBJ] {obj_path}: verts={num_verts}, tris={num_idx // 3}, major={major}, vsize={vsize}")


def extract_target_dummy():
    os.makedirs(MODEL_OUT, exist_ok=True)
    os.makedirs(MTEX_OUT, exist_ok=True)
    idx = wvo.read_wad_index(MAP11_WAD)
    skn_p = "assets/characters/practicetool_targetdummy/skins/base/practicetool_targetdummy.skn"
    tex_p = "assets/characters/practicetool_targetdummy/skins/base/practicetool_targetdummy_red_tx_cm.tex"
    with open(MAP11_WAD, "rb") as f:
        skn_raw = wvo.extract_entry(f, idx[wadhash.xxh64(skn_p)])
        parse_skn_to_obj(skn_raw, os.path.join(MODEL_OUT, "target_dummy.obj"))
        tex_raw = wvo.extract_entry(f, idx[wadhash.xxh64(tex_p)])
        if tex_raw:
            im = decode_riot_tex(tex_raw)
            if im:
                im.save(os.path.join(MTEX_OUT, "target_dummy.png"))
                im.save(os.path.join(PREVIEW_OUT, "target_dummy_tex.png"))
                print(f"  [DUMMY TEX] target_dummy.png -> {im.size}")
        else:
            print("  [DUMMY TEX] subchunk/unreadable, checking blue tex...")
            tex_p2 = "assets/characters/practicetool_targetdummy/skins/base/practicetool_targetdummy_blue_tx_cm.tex"
            tex_raw2 = wvo.extract_entry(f, idx[wadhash.xxh64(tex_p2)])
            if tex_raw2:
                im = decode_riot_tex(tex_raw2)
                if im:
                    im.save(os.path.join(MTEX_OUT, "target_dummy.png"))
                    print(f"  [DUMMY TEX BLUE] target_dummy.png -> {im.size}")


if __name__ == "__main__":
    extract_hud_pieces()
    extract_target_dummy()
