import os, sys, struct
sys.path.insert(0, r"d:\github-code\game test\tools\lolextract")
import mapgeo, materials, wadhash

MAPGEO = r"D:\github-code\game test\game model\map11\base_srx.mapgeo"
MATBIN = r"D:\github-code\game test\game model\map11\base_srx.materials.bin"
TEX_DIR = r"D:\github-code\game test\game model\map11\mid\tex"

geo = mapgeo.read(MAPGEO)
objs = materials.objects(MATBIN)

# Check why certain Ground_ or River or MidLane materials failed or produced flat colors!
for m in geo['meshes']:
    if not (m['visibility'] & 1):
        continue
    for s in m['submeshes']:
        name = s['material']
        if any(k in name for k in ['Ground_', 'River', 'MidLane', 'FaeLights', 'Dragon', 'Water', 'Baron']):
            block = objs.get(materials.fnv1a(name))
            if not block:
                print(f"NO_OBJ: {name}")
                continue
            i = block.find(b'DiffuseTexture')
            if i < 0:
                print(f"NO_DIFF: {name} | vis={m['visibility']} | tris={s['count']//3}")
                continue
            j = i + len(b'DiffuseTexture')
            typ = block[j + 4]
            if typ == 0x12:
                h = struct.unpack_from('<Q', block, j + 5)[0]
                p = f"hash:{h:016x}"
            elif typ == 0x10:
                n = struct.unpack_from('<H', block, j + 5)[0]
                p = block[j + 7:j + 7 + n].decode('latin1')
                h = wadhash.xxh64(p)
            else:
                print(f"ODD_TYP: {name} typ=0x{typ:02x}")
                continue
            raw = os.path.join(TEX_DIR, f"{h:016x}.bin")
            if not os.path.exists(raw):
                print(f"MISSING_BIN: {name} | {p} | vis={m['visibility']} | tris={s['count']//3}")
            else:
                d = open(raw, 'rb').read()
                if d[:4] == b'TEX\x00':
                    w, hh = struct.unpack_from('<HH', d, 4)
                    fmt = d[9]
                    print(f"TEX_OK_OR_FAIL: {name} | {w}x{hh} fmt={fmt} len={len(d)} | vis={m['visibility']} | tris={s['count']//3}")
                else:
                    print(f"OTHER_BIN: {name} magic={d[:4]} len={len(d)}")
