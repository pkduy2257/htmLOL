import json
import os
import struct
import xxhash
import zstandard as zstd

WAD_PATHS = [
    r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets.wad",
    r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\default-assets2.wad",
]
LOCALE_WAD_PATH = r"C:\Riot Games\League of Legends\Plugins\rcp-be-lol-game-data\vi_vn-assets.wad"
UI_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\UI"
ICON_OUT = r"D:\github-code\game test\client\MobaClient\Assets\Resources\Icons"

PREFIX = "plugins/rcp-be-lol-game-data/global/default/"
LOCALE_PREFIX = "plugins/rcp-be-lol-game-data/global/vi_vn/"


def hash_path(rel_path: str, prefix: str = PREFIX) -> int:
    full = (prefix + rel_path.lstrip("/")).lower()
    return xxhash.xxh64(full.encode("utf-8"), seed=0).intdigest()


def read_wad_index(wad_path: str):
    with open(wad_path, "rb") as f:
        header = f.read(272)
        assert header[:2] == b"RW", f"Not WAD: {wad_path}"
        count = struct.unpack_from("<I", header, 268)[0]
        raw = f.read(count * 32)
    index = {}
    for i in range(count):
        h, off, csize, usize, ctype = struct.unpack_from("<QIIIB", raw, i * 32)
        index[h] = (off, csize, usize, ctype)
    return index


def extract_entry(f, entry):
    off, csize, usize, ctype = entry
    f.seek(off)
    data = f.read(csize)
    if ctype == 0:
        return data
    if ctype == 3:
        return zstd.ZstdDecompressor().decompress(data, max_output_size=usize)
    if ctype == 1:
        import gzip
        return gzip.decompress(data)
    raise RuntimeError(f"Unsupported compression {ctype}")


def convert_to_unity_bytes(data: bytes) -> bytes:
    if data[:8] == b"\x89PNG\r\n\x1a\n" or data[:2] == b"\xff\xd8":
        return data
    from io import BytesIO
    from PIL import Image
    img = Image.open(BytesIO(data)).convert("RGBA")
    buf = BytesIO()
    img.save(buf, format="PNG")
    return buf.getvalue()


def main():
    indices = [(p, read_wad_index(p)) for p in WAD_PATHS]
    loc_index = read_wad_index(LOCALE_WAD_PATH)
    files = {p: open(p, "rb") for p in WAD_PATHS}

    def find_default(rel_path: str):
        clean = rel_path.replace("/lol-game-data/assets/", "").lstrip("/")
        h = hash_path(clean, PREFIX)
        for p, idx in indices:
            if h in idx:
                return extract_entry(files[p], idx[h]), clean
        return None, clean

    try:
        with open(LOCALE_WAD_PATH, "rb") as lf:
            champs = {
                "LeeSin": 64,
                "Yasuo": 157,
                "Zed": 238,
            }

            for name, cid in champs.items():
                h = hash_path(f"v1/champions/{cid}.json", LOCALE_PREFIX)
                info = json.loads(extract_entry(lf, loc_index[h]).decode("utf-8"))

                # 1. Loadscreen vertical card
                base_skin = info["skins"][0]
                raw, clean = find_default(base_skin.get("loadScreenPath", ""))
                if raw:
                    out = os.path.join(UI_OUT, f"loadscreen_{name}.bytes")
                    with open(out, "wb") as wf:
                        wf.write(convert_to_unity_bytes(raw))
                    print(f"[OK] loadscreen_{name}.bytes ({len(raw)} bytes) <- {clean}")
                else:
                    print(f"[MISS] loadscreen_{name}: {clean}")

                # 2. Passive icon
                raw, clean = find_default(info["passive"]["abilityIconPath"])
                if raw:
                    out = os.path.join(ICON_OUT, f"passive_{name}.bytes")
                    with open(out, "wb") as wf:
                        wf.write(convert_to_unity_bytes(raw))
                    print(f"[OK] passive_{name}.bytes ({len(raw)} bytes) <- {clean}")

                # 3. Q, W, E, R icons
                spell_names = {
                    "LeeSin": ["spell_LeeSinQOne", "spell_LeeSinWOne", "spell_LeeSinEOne", "spell_LeeSinR"],
                    "Yasuo": ["spell_YasuoQ1Wrapper", "spell_YasuoW", "spell_YasuoE", "spell_YasuoR"],
                    "Zed": ["spell_ZedQ", "spell_ZedW", "spell_ZedE", "spell_ZedR"],
                }[name]
                for idx, sp in enumerate(info["spells"][:4]):
                    raw, clean = find_default(sp["abilityIconPath"])
                    if raw:
                        out = os.path.join(ICON_OUT, f"{spell_names[idx]}.bytes")
                        with open(out, "wb") as wf:
                            wf.write(convert_to_unity_bytes(raw))
                        print(f"[OK] {spell_names[idx]}.bytes ({len(raw)} bytes) <- {clean}")

            # 4. Recall icon
            for cand in [
                "data/spells/icons2d/recallhome.png",
                "data/spells/icons2d/summoner_recall.png",
                "assets/spells/icons2d/recallhome.png",
            ]:
                raw, clean = find_default(cand)
                if raw:
                    out = os.path.join(ICON_OUT, "spell_Recall.bytes")
                    with open(out, "wb") as wf:
                        wf.write(convert_to_unity_bytes(raw))
                    print(f"[OK] spell_Recall.bytes ({len(raw)} bytes) <- {clean}")
                    break
    finally:
        for f in files.values():
            f.close()


if __name__ == "__main__":
    main()
