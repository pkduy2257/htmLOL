import struct
import xxhash

wad_path = r"C:\Riot Games\League of Legends\Plugins\rcp-fe-lol-champ-select\assets.wad"

with open(wad_path, "rb") as f:
    f.seek(268)
    cnt = struct.unpack("<I", f.read(4))[0]
    entry_hashes = set()
    for _ in range(cnt):
        entry_data = f.read(32)
        h = struct.unpack("<Q", entry_data[:8])[0]
        entry_hashes.add(h)

path_stem = "fe/lol-champ-select/sounds/music-cs-draft-pick-base-layer-01.ogg"
sub_stem = "sounds/music-cs-draft-pick-base-layer-01.ogg"

prefixes = [
    "",
    "/",
    "plugins/rcp-fe-lol-champ-select/",
    "rcp-fe-lol-champ-select/",
    "global/default/",
    "assets/",
    "plugins/rcp-fe-lol-champ-select/global/default/",
    "plugins/rcp-fe-lol-champ-select/assets/",
    "fe/lol-champ-select/",
    "/fe/lol-champ-select/"
]

for stem in [path_stem, sub_stem]:
    for pfx in prefixes:
        candidate = (pfx + stem).lower()
        h = xxhash.xxh64(candidate.encode('utf-8')).intdigest()
        if h in entry_hashes:
            print(f"MATCH: {candidate} -> {h:016x}")
            break
