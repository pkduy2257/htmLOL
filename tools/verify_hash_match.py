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

test_paths = [
    "/fe/lol-champ-select/sounds/music-cs-draft-pick-base-layer-01.ogg",
    "/fe/lol-champ-select/sounds/music-cs-draft-finalization-60sec-01.ogg",
    "/fe/lol-champ-select/sounds/sfx-cs-draft-10ban-intro.ogg",
    "/fe/lol-champ-select/sounds/sfx-champstinger-bravery.ogg",
    # Try with prefix "plugins/rcp-fe-lol-champ-select" or without leading slash
]

for p in test_paths:
    for variant in [p, p.lstrip("/"), f"plugins/rcp-fe-lol-champ-select{p}"]:
        h = xxhash.xxh64(variant.lower().encode('ascii')).intdigest()
        if h in entry_hashes:
            print(f"MATCH: {variant} -> {h:016x}")
