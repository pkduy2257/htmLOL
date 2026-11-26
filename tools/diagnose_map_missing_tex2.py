import os, sys, struct
sys.path.insert(0, r"d:\github-code\game test\tools\lolextract")
import mapgeo, materials, wadhash

MAPGEO = r"D:\github-code\game test\game model\map11\base_srx.mapgeo"
MATBIN = r"D:\github-code\game test\game model\map11\base_srx.materials.bin"
TEX_DIR = r"D:\github-code\game test\game model\map11\mid\tex"
if not os.path.exists(TEX_DIR):
    TEX_DIR = r"D:\github-code\game test\game model\map11\tex"
print("Using TEX_DIR:", TEX_DIR, "count:", len(os.listdir(TEX_DIR)) if os.path.exists(TEX_DIR) else 0)

# Read mid.mtl to see which materials succeeded
mtl_path = r"D:\github-code\game test\game model\map11\mid\mid.mtl"
with open(mtl_path) as f:
    mtl_text = f.read()
print("mid.mtl newmtl count:", mtl_text.count("newmtl "))

# Parse base_srx.materials.bin properly
geo = mapgeo.read(MAPGEO)
objs = materials.objects(MATBIN)

# Check ALL visibility flags in mapgeo!
vis_counts = {}
for m in geo['meshes']:
    v = m['visibility']
    vis_counts[v] = vis_counts.get(v, 0) + 1
print("Visibility bitmask counts:", sorted(vis_counts.items(), key=lambda x: -x[1])[:15])

# Check all materials in bit-1 meshes against actual textures in TEX_DIR and in Map11.wad.client
import zstandard as zstd
WAD_PATH = r"C:\Riot Games\League of Legends\Game\DATA\FINAL\Maps\Shipping\Map11.wad.client"
with open(WAD_PATH, "rb") as wf:
    wf.seek(268)
    cnt = struct.unpack("<I", wf.read(4))[0]
    wad_hashes = {}
    for _ in range(cnt):
        ed = wf.read(32)
        h, off, csz, usz, ct = struct.unpack("<QIIIB", ed[:21])
        wad_hashes[h] = (off, csz, usz, ct)

print("Map11.wad.client entries:", len(wad_hashes))

vis1_mats = {}
for m in geo['meshes']:
    if not (m['visibility'] & 1):
        continue
    for s in m['submeshes']:
        name = s['material']
        vis1_mats[name] = vis1_mats.get(name, 0) + s['count'] // 3

found_in_wad = 0
missing_list = []
for name, tris in sorted(vis1_mats.items(), key=lambda x: -x[1]):
    block = objs.get(materials.fnv1a(name))
    if block is None:
        missing_list.append((name, tris, "NO_OBJ"))
        continue
    i = block.find(b'DiffuseTexture')
    if i < 0:
        missing_list.append((name, tris, "NO_DIFFUSE", materials.textures_of(block)[:3]))
        continue
    j = i + len(b'DiffuseTexture')
    typ = block[j + 4]
    if typ == 0x12:
        h = struct.unpack_from('<Q', block, j + 5)[0]
        p = None
    elif typ == 0x10:
        n = struct.unpack_from('<H', block, j + 5)[0]
        p = block[j + 7:j + 7 + n].decode('latin1')
        h = wadhash.xxh64(p)
    else:
        missing_list.append((name, tris, f"TYP=0x{typ:02x}", materials.textures_of(block)[:3]))
        continue
    if h in wad_hashes:
        # check format
        off, csz, usz, ct = wad_hashes[h]
        with open(WAD_PATH, "rb") as wf:
            wf.seek(off)
            raw = wf.read(csz)
            data = zstd.ZstdDecompressor().decompress(raw, max_output_size=usz) if ct == 3 else raw
        if data[:4] == b'TEX\x00':
            w, hh = struct.unpack_from('<HH', data, 4)
            fmt = data[9]
            if fmt not in (10, 12, 20):
                missing_list.append((name, tris, f"TEX_FMT={fmt} {w}x{hh} path={p}"))
            else:
                found_in_wad += 1
        elif data[:4] == b'DDS ':
            found_in_wad += 1
        else:
            missing_list.append((name, tris, f"MAGIC={data[:4]} path={p}"))
    else:
        missing_list.append((name, tris, f"HASH_MISS {h:016x} path={p}", materials.textures_of(block)[:3]))

print(f"Found & supported in Map11.wad.client: {found_in_wad}/{len(vis1_mats)}")
print(f"Missing/unsupported ({len(missing_list)}):")
for item in missing_list:
    print(" ", item)
