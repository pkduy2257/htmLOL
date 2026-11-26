import json, struct, os, xxhash, zstandard as zstd

items_path = r"d:\github-code\game test\tools\extracted_riot\items_vi_VN.json"
items = json.load(open(items_path, encoding="utf-8"))
by_id = {it["id"]: it for it in items}

riot_ids = [2003, 1055, 1083, 1036, 1029, 1028, 1042, 1001, 1033, 1037, 1038, 2022, 1031, 1057, 1011, 1053, 3067, 3133, 3044, 3077, 3123, 1043, 3051, 3006, 3047, 3111, 3009, 3071, 3072]

print("=== Official Riot vi_VN names & icon paths for all 29 items ===")
for rid in riot_ids:
    it = by_id.get(rid)
    if it:
        print(f"  {rid:4d} | {it['name']:28s} | {it['iconPath']}")
    else:
        print(f"  {rid:4d} | NOT FOUND")

# Also search for standard Health Potion icon in default-assets2.wad (in case 2003 is winter cocoa)
print("\n=== Searching HealthPotion variants in items_vi_VN.json ===")
for it in items:
    if "potion" in (it.get("iconPath") or "").lower() or "bình máu" in (it.get("name") or "").lower():
        print(f"  {it['id']:6d} | {it['name']:28s} | {it['iconPath']}")
