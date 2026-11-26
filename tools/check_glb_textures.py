import json, struct

for name, path in [
    ("yasuo", r"d:\github-code\game test\game model\yasuo.glb"),
    ("turret_order", r"d:\github-code\game test\game model\downloaded_extras\turret_order.glb"),
    ("turret_chaos", r"d:\github-code\game test\game model\downloaded_extras\turret_chaos.glb"),
]:
    with open(path, "rb") as f:
        f.read(12)
        chunk_len = struct.unpack("<I", f.read(4))[0]
        f.read(4)
        gltf = json.loads(f.read(chunk_len).decode("utf-8"))
    print(f"\n=== {name} ===")
    print("  Materials:", [(m.get("name"), m.get("pbrMetallicRoughness", {}).get("baseColorTexture")) for m in gltf.get("materials", [])])
    print("  Textures:", gltf.get("textures", []))
    print("  Images:", [(im.get("name"), im.get("mimeType"), im.get("bufferView")) for im in gltf.get("images", [])])
