import json

with open(r"C:\Riot Games\League of Legends\Plugins\plugin-manifest.json", "r", encoding="utf-8") as f:
    data = json.load(f)

print("Keys:", list(data.keys()) if isinstance(data, dict) else len(data))
if isinstance(data, list):
    print("First item:", data[0])
elif isinstance(data, dict):
    for k, v in list(data.items())[:5]:
        print(f"{k}: {type(v)} - {str(v)[:100]}")
