import os, sys, struct
sys.path.insert(0, r"d:\github-code\game test\tools\lolextract")
import mapgeo, materials, wadhash

MAPGEO = r"D:\github-code\game test\game model\map11\base_srx.mapgeo"
MATBIN = r"D:\github-code\game test\game model\map11\base_srx.materials.bin"
TEX_DIR = r"D:\github-code\game test\game model\map11\tex"

geo = mapgeo.read(MAPGEO)
objs = materials.objects(MATBIN)

all_mats = set()
vis1_mats = {}
for m in geo['meshes']:
    if not (m['visibility'] & 1):
        continue
    for s in m['submeshes']:
        name = s['material']
        all_mats.add(name)
        vis1_mats[name] = vis1_mats.get(name, 0) + s['count'] // 3

print(f"Total visible (bit 1) unique materials: {len(all_mats)}")

# Check what export_map.py did vs what materials.bin actually contains
missing_diffuse = []
bad_tex = []
ok_count = 0

for name, tris in sorted(vis1_mats.items(), key=lambda x: -x[1]):
    h = materials.fnv1a(name)
    block = objs.get(h)
    if block is None:
        missing_diffuse.append((name, tris, "NO_BIN_OBJECT"))
        continue
    pairs = materials.textures_of(block)
    # Check if DiffuseTexture exists in block
    has_diff = b'DiffuseTexture' in block
    if not has_diff:
        missing_diffuse.append((name, tris, f"NO_DiffuseTexture, pairs={pairs[:3]}"))
    else:
        i = block.find(b'DiffuseTexture')
        j = i + len(b'DiffuseTexture')
        typ = block[j + 4]
        tex_h = None
        tex_p = None
        if typ == 0x12:
            tex_h = struct.unpack_from('<Q', block, j + 5)[0]
        elif typ == 0x10:
            n = struct.unpack_from('<H', block, j + 5)[0]
            tex_p = block[j + 7:j + 7 + n].decode('latin1')
            tex_h = wadhash.xxh64(tex_p)
        else:
            missing_diffuse.append((name, tris, f"UNKNOWN_TYP=0x{typ:02x}, pairs={pairs[:3]}"))
            continue
        raw = os.path.join(TEX_DIR, f"{tex_h:016x}.bin")
        if not os.path.exists(raw):
            bad_tex.append((name, tris, f"NOT_IN_WAD hash={tex_h:016x} path={tex_p}"))
        else:
            d = open(raw, 'rb').read()
            if d[:4] == b'TEX\x00':
                w, hh = struct.unpack_from('<HH', d, 4)
                fmt = d[9]
                if fmt not in (10, 12, 20):
                    bad_tex.append((name, tris, f"UNSUPPORTED_TEX_FMT={fmt} size={w}x{hh} path={tex_p}"))
                else:
                    ok_count += 1
            elif d[:4] == b'DDS ':
                ok_count += 1
            else:
                bad_tex.append((name, tris, f"UNKNOWN_MAGIC={d[:4]} path={tex_p}"))

print(f"OK materials: {ok_count}/{len(all_mats)}")
print(f"\n--- Missing DiffuseTexture ({len(missing_diffuse)}) ---")
for item in missing_diffuse[:25]:
    print(" ", item)
print(f"\n--- Bad/Unsupported Textures ({len(bad_tex)}) ---")
for item in bad_tex[:25]:
    print(" ", item)
