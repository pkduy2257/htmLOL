import os, struct, xxhash, zstandard as zstd

wad2 = r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets2.wad"
icons_out = r"d:\github-code\game test\client\MobaClient\Assets\Resources\Icons"
ui_out = r"d:\github-code\game test\client\MobaClient\Assets\Resources\UI"

prefix = "plugins/rcp-be-lol-game-data/global/default/"
targets = {
    # Classic Red Health Potion + missing items + Splash Arts for Yasuo and Zed too!
    "item_2003.bytes": (icons_out, [
        prefix + "assets/items/icons2d/2003_class_t1_healthpotion.png",
        prefix + "assets/items/icons2d/772003_health_potion.png",
    ]),
    "item_2022.bytes": (icons_out, [prefix + "assets/items/icons2d/2022_glowingmote.png"]),
    "item_1031.bytes": (icons_out, [prefix + "assets/items/icons2d/1031_base_t2_chainvest.png"]),
    "item_3051.bytes": (icons_out, [prefix + "assets/items/icons2d/3051_fighter_t2_axeofavarosa.png"]),
    "splash_Yasuo.bytes": (ui_out, [prefix + "assets/characters/yasuo/skins/base/images/yasuo_splash_centered_0.jpg"]),
    "splash_Zed.bytes": (ui_out, [prefix + "assets/characters/zed/skins/base/images/zed_splash_centered_0.jpg"]),
}

with open(wad2, "rb") as f:
    f.seek(268)
    cnt = struct.unpack("<I", f.read(4))[0]
    entries = {}
    for _ in range(cnt):
        ed = f.read(32)
        h, off, csz, usz, ct = struct.unpack("<QIIIB", ed[:21])
        entries[h] = (off, csz, usz, ct)

    dctx = zstd.ZstdDecompressor()
    for out_name, (folder, cands) in targets.items():
        found = False
        for c in cands:
            h = xxhash.xxh64(c.lower().encode("utf-8")).intdigest()
            if h in entries:
                off, csz, usz, ct = entries[h]
                f.seek(off)
                raw = f.read(csz)
                data = dctx.decompress(raw, max_output_size=usz) if ct == 3 else raw
                with open(os.path.join(folder, out_name), "wb") as out_f:
                    out_f.write(data)
                print(f"[OK] {out_name} ({len(data)} bytes) <- {c}")
                found = True
                break
        if not found:
            print(f"[MISS] {out_name}")
