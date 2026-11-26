import json

with open(r"d:\github-code\game test\tools\leesin_vi_VN.json", "r", encoding="utf-8") as f:
    d = json.load(f)

print("Square icon path:", d.get("squarePortraitPath"))
print("Passive icon path:", d.get("passive", {}).get("abilityIconPath"))
for sp in d.get("spells", []):
    print(f"Spell {sp.get('spellKey')} icon path: {sp.get('abilityIconPath')}")

for sk in d.get("skins", [])[:3]:
    print(f"Skin: {sk.get('name')}, splash: {sk.get('splashPath')}, loading: {sk.get('loadScreenPath')}")
