# Mô phỏng ngoại tuyến hệ hiệu ứng (VfxSystemDefinitionData) của LMHT từ dữ liệu game, ra chuỗi khung ảnh theo camera 56 độ của game mình
# (20 điểm ảnh một mét, 1 đơn vị Riot = 1 cm). Gần đúng: mọi hạt vẽ như tấm quay về camera; bộ phát kiểu lưới (mesh), vệt (trail), tia (beam)
# tạm bỏ qua. Lấy: ảnh hạt (có texDiv là lưới khung), ảnh màu theo vòng đời (particleColorTexture), color, rate, lifetime, particleLifetime,
# isSingleParticle, timeBeforeFirstEmission, birthScale0 x scale0 (đường cong), emitOffset, birthVelocity, birthRotation0, blendMode.
import glob
import math
import os
import random
import sys

from PIL import Image, ImageChops

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ritobin
import wadhash

PPU = 0.2  # điểm ảnh mỗi đơn vị Riot
SIN = math.sin(math.radians(56.0))
COS = math.cos(math.radians(56.0))
SKIP = ('VfxPrimitiveMesh', 'VfxPrimitiveBeam', 'VfxPrimitiveArbitraryTrail', 'VfxPrimitiveCameraTrail', 'VfxPrimitiveCameraSegmentBeam', 'VfxPrimitiveRay')


def load_systems(champ_dir):
    systems = {}
    for f in glob.glob(os.path.join(champ_dir, 'files', '*.bin')):
        try:
            objs = ritobin.read(f)
        except Exception:
            continue
        for o in objs.values():
            if o.get('__class') == 'VfxSystemDefinitionData' and o.get('particleName'):
                systems[o['particleName']] = o
    return systems


class Textures:
    def __init__(self, champ_dir):
        self.dir = champ_dir
        self.cache = {}

    def get(self, path):
        if not path:
            return None
        if path in self.cache:
            return self.cache[path]
        from export_map import tex_to_png
        f = os.path.join(self.dir, 'files', '%016x' % wadhash.xxh64(path) + '.tex')
        im = None
        if not os.path.exists(f):
            import subprocess, json
            listing = os.path.join(self.dir, '_one.json')
            json.dump([path], open(listing, 'w'))
            game = 'C:/Riot Games/League of Legends/Game/DATA/FINAL/Champions/%s.wad.client' % os.path.basename(self.dir.rstrip('/\\'))
            subprocess.run(['node', os.path.join(HERE, 'get-files.mjs'), game, listing, self.dir], capture_output=True)
        if os.path.exists(f):
            png = f[:-4] + '.png'
            if os.path.exists(png) or tex_to_png(open(f, 'rb').read(), png):
                im = Image.open(png).convert('RGBA')
        self.cache[path] = im
        return im


def const(v, default):
    if v is None:
        return default
    if isinstance(v, dict):
        if 'constantValue' in v:
            return v['constantValue']
        dyn = v.get('dynamics')
        if dyn and dyn.get('values'):
            return dyn['values'][0]
        return default
    return v


def curve(v, t, default):
    """Giá trị của biến hoạt ảnh theo tỉ lệ vòng đời t (0..1): nội suy tuyến tính giữa các mốc times/values; không có thì hằng số."""
    if isinstance(v, dict) and v.get('dynamics') and v['dynamics'].get('times'):
        times = v['dynamics']['times']
        values = v['dynamics']['values']
        if t <= times[0]:
            return values[0]
        for i in range(1, len(times)):
            if t <= times[i]:
                a = (t - times[i - 1]) / max(1e-6, times[i] - times[i - 1])
                p, q = values[i - 1], values[i]
                if isinstance(p, (list, tuple)):
                    return [p[k] + (q[k] - p[k]) * a for k in range(len(p))]
                return p + (q - p) * a
        return values[-1]
    return const(v, default)


def emitters(system):
    out = []
    for key in ('complexEmitterDefinitionData', 'simpleEmitterDefinitionData'):
        for e in system.get(key) or []:
            if isinstance(e, dict) and not e.get('disabled'):
                prim = (e.get('primitive') or {}).get('__class', '')
                if prim in SKIP:
                    continue
                out.append(e)
    return out


def spawn_list(e, duration, rnd):
    start = const(e.get('timeBeforeFirstEmission'), 0.0) or 0.0
    life = const(e.get('lifetime'), None)
    plife = const(e.get('particleLifetime'), 1.0) or 1.0
    if plife < 0:
        plife = duration
    if e.get('isSingleParticle'):
        return [(start, plife)]
    rate = const(e.get('rate'), 0.0) or 0.0
    end = duration if life is None or life < 0 else start + life
    times = []
    if rate <= 0:
        return [(start, plife)]
    t = start
    while t < end and len(times) < 400:
        times.append((t, plife))
        t += 1.0 / rate
    return times


def render(system, textures, frames=16, fps=20.0, size=256, seed=1):
    rnd = random.Random(seed)
    duration = frames / fps
    ems = emitters(system)
    particles = []
    for e in ems:
        tex = textures.get(e.get('texture'))
        if tex is None:
            continue
        ctex = textures.get(e.get('particleColorTexture'))
        div = e.get('texDiv') or [1.0, 1.0]
        offset = (e.get('#3bf0b4ed') or {}).get('emitOffset') or const(e.get('emitOffset'), [0, 0, 0]) or [0, 0, 0]
        if not isinstance(offset, (list, tuple)):
            offset = [0, 0, 0]
        vel = const(e.get('birthVelocity'), [0, 0, 0]) or [0, 0, 0]
        base_color = const(e.get('color'), [1, 1, 1, 1]) or [1, 1, 1, 1]
        for (t0, plife) in spawn_list(e, duration, rnd):
            particles.append({'e': e, 't0': t0, 'life': plife, 'tex': tex, 'ctex': ctex, 'div': div, 'off': list(offset),
                              'vel': list(vel) if isinstance(vel, (list, tuple)) else [0, 0, 0], 'color': base_color,
                              'jitter': (rnd.uniform(-1, 1), rnd.uniform(-1, 1)), 'rot': rnd.uniform(0, 360) if rnd.random() < 0.0 else 0.0})
    out = []
    cx, cy = size // 2, int(size * 0.62)
    for fi in range(frames):
        now = fi / fps
        canvas = Image.new('RGBA', (size, size), (0, 0, 0, 0))
        glow = Image.new('RGB', (size, size), (0, 0, 0))
        for p in particles:
            age = now - p['t0']
            if age < 0 or age > p['life']:
                continue
            u = age / max(1e-6, p['life'])
            e = p['e']
            scale0 = curve(e.get('scale0'), u, [1, 1, 1]) or [1, 1, 1]
            birth = const(e.get('birthScale0'), [100, 100, 100]) or [100, 100, 100]
            if not isinstance(scale0, (list, tuple)):
                scale0 = [scale0, scale0, scale0]
            if not isinstance(birth, (list, tuple)):
                birth = [birth, birth, birth]
            w = abs(birth[0] * scale0[0]) * PPU
            h = abs((birth[1] if birth[1] else birth[0]) * (scale0[1] if len(scale0) > 1 else scale0[0])) * PPU
            if w < 1 or h < 1:
                continue
            x = p['off'][0] + p['vel'][0] * age
            y = p['off'][1] + p['vel'][1] * age
            z = p['off'][2] + p['vel'][2] * age
            sx = cx + x * PPU
            sy = cy - (z * SIN + y * COS) * PPU
            tex = p['tex']
            dx, dy = int(p['div'][0] or 1), int(p['div'][1] or 1)
            if dx * dy > 1:
                n = dx * dy
                k = min(n - 1, int(u * n))
                fw, fh = tex.width // dx, tex.height // dy
                tex = tex.crop(((k % dx) * fw, (k // dx) * fh, (k % dx) * fw + fw, (k // dx) * fh + fh))
            sprite = tex.resize((max(1, int(w)), max(1, int(h))), Image.BILINEAR)
            rot = curve(e.get('birthRotation0'), 0, [0, 0, 0])
            if isinstance(rot, (list, tuple)) and len(rot) >= 3 and rot[2]:
                sprite = sprite.rotate(rot[2], expand=True, resample=Image.BILINEAR)
            col = list(p['color'][:4]) if isinstance(p['color'], (list, tuple)) else [1, 1, 1, 1]
            if p['ctex'] is not None:
                c = p['ctex'].getpixel((min(p['ctex'].width - 1, int(u * (p['ctex'].width - 1))), p['ctex'].height // 2))
                col = [col[0] * c[0] / 255.0, col[1] * c[1] / 255.0, col[2] * c[2] / 255.0, col[3] * c[3] / 255.0]
            r, g, b, a = sprite.split()
            sprite = Image.merge('RGBA', (r.point(lambda v, m=col[0]: int(v * m)), g.point(lambda v, m=col[1]: int(v * m)),
                                          b.point(lambda v, m=col[2]: int(v * m)), a.point(lambda v, m=col[3]: int(v * m))))
            px, py = int(sx - sprite.width / 2), int(sy - sprite.height / 2)
            blend = e.get('blendMode', 4)
            if blend in (1, 2, 3):
                add = Image.new('RGB', (size, size), (0, 0, 0))
                rgb = Image.merge('RGB', sprite.split()[:3])
                alpha = sprite.split()[3]
                rgb = ImageChops.multiply(rgb, Image.merge('RGB', (alpha, alpha, alpha)))
                add.paste(rgb, (px, py))
                glow = ImageChops.add(glow, add)
            else:
                canvas.alpha_composite(sprite, (max(-sprite.width, px), max(-sprite.height, py))) if px >= 0 and py >= 0 else canvas.paste(sprite, (px, py), sprite)
        lum = glow.convert('L')
        glow_rgba = glow.convert('RGBA')
        glow_rgba.putalpha(lum.point(lambda v: min(255, v * 2)))
        frame = Image.new('RGBA', (size, size), (0, 0, 0, 0))
        frame.alpha_composite(canvas)
        frame.alpha_composite(glow_rgba)
        out.append(frame)
    return out


if __name__ == '__main__':
    champ_dir = sys.argv[1]
    names = sys.argv[2].split(',')
    target = sys.argv[3]
    systems = load_systems(champ_dir)
    textures = Textures(champ_dir)
    rows = []
    for n in names:
        key = next((k for k in systems if k.lower() == n.lower()), None)
        if key is None:
            print('không thấy', n, [k for k in systems if n.split('_')[2].lower() in k.lower()][:8])
            continue
        frames = render(systems[key], textures)
        rows.append((key, frames))
    size = 256
    sheet = Image.new('RGBA', (size * 8, size * max(1, len(rows))), (30, 40, 34, 255))
    for r, (key, frames) in enumerate(rows):
        for c, im in enumerate(frames[::2][:8]):
            sheet.alpha_composite(im, (c * size, r * size))
    sheet.save(target)
    print('đã ghi', target, [k for k, _ in rows])
