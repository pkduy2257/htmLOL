"""
Extracts the authentic Season 2026 Summoner's Rift Demacia/Petricite structures
(matching official Reference Image #3 1:1) directly from Map11.wad.client:
  - Order & Chaos Nexus:     nexus_skin44.skn (Main + Crystal) + skin44/skin45 textures
  - Order & Chaos Inhibitor: inhibitor_skin40.skn (Inhibitor)  + skin40/skin41 textures
  - Order & Chaos Turret:    turret_skin48.skn (Turret)        + skin48/skin49 textures
Plus missing crisp HUD atlas pieces from clarity_hudatlasupdate.png (bright shop gold bar,
clean teal-gold level-up button, green/teal shop orb).
"""
import io
import os
import struct
import sys
import numpy as np
import zstandard
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import extract_wwise_vo as wvo
import wadhash
from extract_riot_hud_and_dummy import decode_riot_tex, tight_crop

MAP11_WAD = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Map11.wad.client"
MODEL_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Models"
MTEX_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\ModelTextures"
HUD_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\UI\RiotHud"
PREVIEW_OUT = r"D:\github-code\game test\artifacts\riot_hud_pieces"


def extract_full(f, entry):
    off, csize, usize, ctype = entry
    f.seek(off)
    raw = f.read(csize)
    if (ctype & 0x0F) == 0:
        return raw
    dctx = zstandard.ZstdDecompressor()
    chunks = []
    with dctx.stream_reader(io.BytesIO(raw), read_across_frames=True) as r:
        while True:
            c = r.read(65536)
            if not c:
                break
            chunks.append(c)
    return b"".join(chunks)


def skn_to_obj(skn_bytes: bytes, keep_submeshes: set[str], out_obj_path: str, yaw_deg: float = 0.0, y_shift: float = 0.0):
    magic, major, minor = struct.unpack_from("<IHH", skn_bytes, 0)
    assert magic == 0x00112233, f"Bad SKN magic {hex(magic)}"
    pos = 8
    n_sub = struct.unpack_from("<I", skn_bytes, pos)[0]
    pos += 4
    submeshes = []
    for _ in range(n_sub):
        sname = skn_bytes[pos : pos + 64].split(b"\x00", 1)[0].decode("latin1")
        sv, nv, si, ni = struct.unpack_from("<4I", skn_bytes, pos + 64)
        submeshes.append((sname, sv, nv, si, ni))
        pos += 80

    if major >= 4:
        flags, n_indices, n_verts, v_size, v_type = struct.unpack_from("<5I", skn_bytes, pos)
        pos += 20 + 40  # skip bbox + bsphere
    else:
        n_indices, n_verts = struct.unpack_from("<2I", skn_bytes, pos)
        pos += 8
        v_size = 52

    indices = struct.unpack_from(f"<{n_indices}H", skn_bytes, pos)
    pos += n_indices * 2

    # Collect only faces from requested submeshes and compact vertices
    kept_tris = []
    used_verts = set()
    for sname, sv, nv, si, ni in submeshes:
        if sname not in keep_submeshes:
            continue
        for k in range(si, si + ni, 3):
            a, b, c = indices[k], indices[k + 1], indices[k + 2]
            kept_tris.append((a, b, c))
            used_verts.add(a)
            used_verts.add(b)
            used_verts.add(c)

    used_sorted = sorted(used_verts)
    remap = {old_i: new_i + 1 for new_i, old_i in enumerate(used_sorted)}

    import math
    rad = math.radians(yaw_deg)
    ca, sa = math.cos(rad), math.sin(rad)

    verts = []
    norms = []
    uvs = []
    xmin = ymin = zmin = 1e9
    xmax = ymax = zmax = -1e9
    for old_i in used_sorted:
        voff = pos + old_i * v_size
        px, py, pz = struct.unpack_from("<3f", skn_bytes, voff)
        nx, ny, nz = struct.unpack_from("<3f", skn_bytes, voff + 32)
        u, v = struct.unpack_from("<2f", skn_bytes, voff + 44)
        # League units -> Unity meters (1/100); mirror X for Unity left-handed coords
        ux, uy, uz = -px * 0.01, py * 0.01 + y_shift, pz * 0.01
        unx, uny, unz = -nx, ny, nz
        if yaw_deg != 0.0:
            ux, uz = ux * ca + uz * sa, -ux * sa + uz * ca
            unx, unz = unx * ca + unz * sa, -unx * sa + unz * ca
        verts.append((ux, uy, uz))
        norms.append((unx, uny, unz))
        uvs.append((u, 1.0 - v))
        xmin, xmax = min(xmin, ux), max(xmax, ux)
        ymin, ymax = min(ymin, uy), max(ymax, uy)
        zmin, zmax = min(zmin, uz), max(zmax, uz)

    with open(out_obj_path, "w", encoding="utf-8") as f:
        f.write("# Official Riot Map11 Season 2026 Structure Mesh\n")
        for x, y, z in verts:
            f.write(f"v {x:.5f} {y:.5f} {z:.5f}\n")
        for u, v in uvs:
            f.write(f"vt {u:.5f} {v:.5f}\n")
        for nx, ny, nz in norms:
            f.write(f"vn {nx:.5f} {ny:.5f} {nz:.5f}\n")
        f.write("s 1\n")
        for a, b, c in kept_tris:
            ra, rb, rc = remap[a], remap[b], remap[c]
            # Mirror X flips winding -> reverse (ra, rc, rb)
            f.write(f"f {ra}/{ra}/{ra} {rc}/{rc}/{rc} {rb}/{rb}/{rb}\n")

    print(
        f"  [OBJ] {os.path.basename(out_obj_path):22s}: verts={len(verts):5d} tris={len(kept_tris):5d} "
        f"bbox=({xmin:.2f}..{xmax:.2f}, y={ymin:.2f}..{ymax:.2f}, z={zmin:.2f}..{zmax:.2f})"
    )


def shift_blue_crystals_to_red(im: Image.Image) -> Image.Image:
    """For Chaos Inhibitor skin41 whose base texture keeps cyan energy channels (Riot overlays red VFX),
    re-hue strong cyan/blue crystal pixels cleanly to vibrant Chaos crimson while keeping white stone & gold intact."""
    arr = np.array(im).astype(np.float32)
    r, g, b = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2]
    # Detect bright cyan/blue crystal energy pixels
    blue_mask = (b > r + 28.0) & (b > 95.0)
    strength = np.clip((b - r - 20.0) / 110.0, 0.0, 1.0) * blue_mask
    new_r = np.clip(r * (1.0 - strength) + np.maximum(b * 1.05, 190.0) * strength, 0, 255)
    new_g = np.clip(g * (1.0 - strength) + (g * 0.24) * strength, 0, 255)
    new_b = np.clip(b * (1.0 - strength) + (r * 0.35 + 22.0) * strength, 0, 255)
    arr[:, :, 0] = new_r
    arr[:, :, 1] = new_g
    arr[:, :, 2] = new_b
    return Image.fromarray(arr.astype(np.uint8), "RGBA")


def extract_structures():
    idx = wvo.read_wad_index(MAP11_WAD)
    os.makedirs(MODEL_OUT, exist_ok=True)
    os.makedirs(MTEX_OUT, exist_ok=True)

    specs = [
        (
            "sr_nexus_blue",
            "assets/characters/nexus/skins/skin44/nexus_skin44.skn",
            {"Main", "Crystal"},
            "assets/characters/nexus/skins/skin44/nexus_skin44_tx_cm.tex",
            1024,
            False,
            0.0,
        ),
        (
            "sr_nexus_red",
            "assets/characters/nexus/skins/skin44/nexus_skin44.skn",
            {"Main", "Crystal"},
            "assets/characters/nexus/skins/skin45/nexus_skin45_tx_cm.tex",
            1024,
            False,
            0.0,
        ),
        (
            "sr_inhibitor_blue",
            "assets/characters/inhibitor/skins/skin40/inhibitor_skin40.skn",
            {"Inhibitor"},
            "assets/characters/inhibitor/skins/skin40/inhibitor_skin40_tx_cm.tex",
            1024,
            False,
            0.0,
        ),
        (
            "sr_inhibitor_red",
            "assets/characters/inhibitor/skins/skin40/inhibitor_skin40.skn",
            {"Inhibitor"},
            "assets/characters/inhibitor/skins/skin41/inhibitor_skin41_tx_cm.tex",
            1024,
            True,
            0.0,
        ),
        (
            "sr_turret_blue",
            "assets/characters/turret/skins/skin48/turret_skin48.skn",
            {"Turret"},
            "assets/characters/turret/skins/skin48/turret_skin48_tx_cm.tex",
            1024,
            False,
            0.0,
            -0.25,
        ),
        (
            "sr_turret_red",
            "assets/characters/turret/skins/skin48/turret_skin48.skn",
            {"Turret"},
            "assets/characters/turret/skins/skin49/turret_skin49_tx_cm.tex",
            1024,
            False,
            0.0,
            -0.25,
        ),
    ]

    with open(MAP11_WAD, "rb") as f:
        for spec in specs:
            name, skn_p, subs, tex_p, max_sz, red_shift, yaw = spec[:7]
            y_shift = spec[7] if len(spec) > 7 else 0.0
            skn_raw = extract_full(f, idx[wadhash.xxh64(skn_p)])
            skn_to_obj(skn_raw, subs, os.path.join(MODEL_OUT, name + ".obj"), yaw_deg=yaw, y_shift=y_shift)

            tex_raw = extract_full(f, idx[wadhash.xxh64(tex_p)])
            im = decode_riot_tex(tex_raw)
            if red_shift:
                im = shift_blue_crystals_to_red(im)
            if im.width > max_sz:
                im = im.resize((max_sz, max_sz), Image.Resampling.LANCZOS)
            tex_dest = os.path.join(MTEX_OUT, name + ".png")
            im.save(tex_dest, optimize=True)
            print(f"  [TEX] {name}.png -> {im.size}")


def extract_extra_hud_pieces():
    atlas = Image.open(r"D:\github-code\game test\artifacts\riot_hud_clean\clarity_hudatlasupdate.png").convert("RGBA")
    # 1. Official luminous teal-gold shop gold bar (seen in Image #2 bottom-right!)
    # Located at second row of gold bars: x=204..404, y=598..636 in 1024x1024 clarity_hudatlasupdate.png
    gold_bright = tight_crop(atlas, (206, 598, 408, 636))
    gold_bright.save(os.path.join(HUD_OUT, "hud_gold_bar_shop.bytes"), format="PNG")
    gold_bright.save(os.path.join(PREVIEW_OUT, "hud_gold_bar_shop.png"), format="PNG")
    print(f"  [HUD] hud_gold_bar_shop.bytes -> {gold_bright.size}")

    # 2. Official crisp bright Level-Up teal-gold chevron button (middle state: x=540..596, y=195..254)
    lvlup = tight_crop(atlas, (540, 195, 598, 254))
    lvlup.save(os.path.join(HUD_OUT, "hud_levelup_btn.bytes"), format="PNG")
    lvlup.save(os.path.join(PREVIEW_OUT, "hud_levelup_btn.png"), format="PNG")
    print(f"  [HUD] hud_levelup_btn.bytes -> {lvlup.size}")

    # 3. Official blue-teal round Shop bag emblem at top-right of clarity_hudatlasupdate.png
    shop_orb = tight_crop(atlas, (889, 14, 920, 44))
    shop_orb.save(os.path.join(HUD_OUT, "hud_shop_orb.bytes"), format="PNG")
    shop_orb.save(os.path.join(PREVIEW_OUT, "hud_shop_orb.png"), format="PNG")
    print(f"  [HUD] hud_shop_orb.bytes -> {shop_orb.size}")


if __name__ == "__main__":
    print("=== Extracting Season 2026 Demacia/Petricite Map11 Structures ===")
    extract_structures()
    print("=== Extracting Crisp Extra HUD Pieces ===")
    extract_extra_hud_pieces()
    print("DONE!")
