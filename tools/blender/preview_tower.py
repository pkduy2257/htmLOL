# Xem nhanh trụ: Blender kết xuất rồi pixelize và phóng ba lần: python preview_tower.py <thư mục tạm> <png ra>
import os
import subprocess
import sys
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pixelize

BLENDER = r'D:\DevTools\Blender\Blender Foundation\Blender 4.5\blender.exe'
tmp = sys.argv[1]
out = sys.argv[2]
os.makedirs(tmp, exist_ok=True)
subprocess.run([BLENDER, '-b', '-P', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'asset_tower.py'), '--', '--out', tmp], check=True, stdout=subprocess.DEVNULL)
frames = [Image.open(os.path.join(tmp, 'tower_blue.png')).convert('RGBA'), Image.open(os.path.join(tmp, 'tower_red.png')).convert('RGBA')]
small = pixelize.pixelize_set(frames, 4, 28)
sheet = Image.new('RGBA', (small[0].width * 2 + 8, small[0].height), (96, 120, 86, 255))
sheet.alpha_composite(small[0], (0, 0))
sheet.alpha_composite(small[1], (small[0].width + 8, 0))
sheet.resize((sheet.width * 3, sheet.height * 3), Image.NEAREST).convert('RGB').save(out)
print(small[0].size)
