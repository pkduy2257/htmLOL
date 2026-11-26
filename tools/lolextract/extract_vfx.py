# Gom hiệu ứng (VFX) của trang phục gốc một tướng từ dữ liệu game cài trên máy: đọc skin0.bin và mọi bin liên kết, tách từng đối tượng, lấy tên hệ hiệu ứng
# (<Tướng>_Base_...) cùng các ảnh hạt (.tex) mà đối tượng dùng, rồi trích ảnh ra PNG. Ghi vfx.json: {tên hệ: [đường dẫn ảnh...]}. Chỉ đọc tệp game.
# Cách chạy: python extract_vfx.py <Tướng> <thư mục ra>
import json
import os
import re
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import materials
import wadhash


def local(out, p):
    return os.path.join(out, 'files', '%016x' % wadhash.xxh64(p) + os.path.splitext(p)[1].lower())
from export_map import tex_to_png

GAME = 'C:/Riot Games/League of Legends/Game/DATA/FINAL/Champions/'


def get(wad, paths, out):
    listing = os.path.join(out, '_list.json')
    with open(listing, 'w', encoding='utf-8') as f:
        json.dump(paths, f)
    subprocess.run(['node', os.path.join(HERE, 'get-files.mjs'), wad, listing, out], check=True)


def strings(block):
    return [s.decode('latin1') for s in re.findall(rb'[ -~]{4,}', block)]


def main():
    champ = sys.argv[1]
    out = sys.argv[2]
    os.makedirs(out, exist_ok=True)
    wad = GAME + champ + '.wad.client'
    low = champ.lower()
    skin = 'data/characters/%s/skins/skin0.bin' % low
    get(wad, [skin], out)
    skin_data = open(local(out, skin), 'rb').read()
    links = [s for s in strings(skin_data) if s.lower().endswith('.bin')]
    get(wad, links, out)
    systems = {}
    for p in [skin] + links:
        f = local(out, p)
        if not os.path.exists(f):
            continue
        try:
            objs = materials.objects(f)
        except Exception:
            continue
        for block in objs.values():
            ss = strings(block)
            names = [s for s in ss if re.match(r'^%s_Base_' % champ, s, re.I) and not s.lower().endswith('.tex')]
            texs = [s for s in ss if s.lower().endswith('.tex') or s.lower().endswith('.dds')]
            if names and texs:
                key = names[0]
                systems.setdefault(key, [])
                for t in texs:
                    if t not in systems[key]:
                        systems[key].append(t)
    all_tex = sorted({t for v in systems.values() for t in v})
    get(wad, all_tex, out)
    png_dir = os.path.join(out, 'png')
    os.makedirs(png_dir, exist_ok=True)
    ok = 0
    for t in all_tex:
        f = local(out, t)
        if os.path.exists(f):
            name = os.path.splitext(os.path.basename(t))[0]
            if tex_to_png(open(f, 'rb').read(), os.path.join(png_dir, name + '.png')):
                ok += 1
    with open(os.path.join(out, 'vfx.json'), 'w', encoding='utf-8') as f:
        json.dump(systems, f, indent=1)
    print('%s: %d hệ hiệu ứng, %d ảnh, chuyển PNG %d' % (champ, len(systems), len(all_tex), ok))


if __name__ == '__main__':
    main()
