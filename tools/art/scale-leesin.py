# Phóng Lee Sin (tranh pixel của người dùng, khung 32 x 52) lên cùng hệ số với Yasuo và Zed cỡ 64 để ba tướng đồng cỡ: nguồn gốc ở
# src/champions/leesin nên chạy lại nhiều lần cho cùng một kết quả. Dùng crisp_scale của build-champions.py (làm nét rồi ép về bảng màu của tranh gốc).
# Cách chạy: python scale-leesin.py [--factor 1.28] [--out <thư mục>]
import argparse
import importlib.util
import os
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location('build_champions', os.path.join(HERE, 'build-champions.py'))
bc = importlib.util.module_from_spec(spec)
spec.loader.exec_module(bc)

NAMES = ['leesin_idle_00', 'leesin_idle_01', 'leesin_walk_0', 'leesin_walk_1', 'leesin_attack', 'leesin_cast']


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--factor', type=float, default=1.28)
    parser.add_argument('--out', default=bc.DEFAULT_OUT)
    args = parser.parse_args()
    for name in NAMES:
        source = Image.open(os.path.join(HERE, 'src', 'champions', 'leesin', name + '.png')).convert('RGBA')
        scaled = bc.crisp_scale(source, args.factor, colors=28, rim=1.0, sharpen=60)
        scaled.save(os.path.join(args.out, name + '.bytes'), format='PNG')
        print(name, source.size, '->', scaled.size)


if __name__ == '__main__':
    main()
