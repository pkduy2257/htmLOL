#!/usr/bin/env python3
"""Pixel Forensic Inspector - soi vi-pixel VFX theo 4 tầng phóng (Nearest-Neighbor) so với ảnh gốc LMHT.

Ví dụ:
  python tools/qa/pixel_forensic_inspector.py --input artifacts/review/PHASE3-ENV-FINAL \
      --ref tools/ref_lol --out artifacts/review/forensic_zoom/round_1 --roi auto \
      --tiers 2,4,8,16 --filters raw,diff_heatmap,luma_contrast,edge_alpha,blowout_mask,hsv_swatch

Quy ước tệp đầu vào: <skill>-t<ms>.png (ảnh toàn khung, không phải *-crop). Mỗi nhóm <skill> chọn khung "đỉnh"
(nhiều pixel tín hiệu VFX nhất). Ảnh gốc ghép theo bảng REF_MAP (hoặc --refmap file.json).
"""
import argparse
import colorsys
import json
import math
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ALL_FILTERS = ["raw", "diff_heatmap", "luma_contrast", "edge_alpha", "blowout_mask", "hsv_swatch"]
BOARD_FILTERS = ["diff_heatmap", "luma_contrast", "edge_alpha", "blowout_mask"]
THRESH = {"max_delta_e": 25.0, "min_ground_contrast": 0.08, "max_blowout_pct": 10.0}
BOARD_BG = (0x12, 0x12, 0x16)  # nền tối #121216, tránh pixel trắng giả
BLOWOUT_LEVEL = 237  # ngưỡng cháy trắng (SoftToneClamp <= 237/255)
ROI_FRACTION = 112.0 / 1280.0  # cạnh ROI theo chiều rộng khung
SAMPLE_NAMES = ["Core", "Mid", "Rim", "Ground"]
SAMPLE_COLORS = [(255, 64, 64), (255, 200, 0), (64, 220, 255), (80, 255, 80)]

# Ánh xạ tiền tố chiêu -> ảnh gốc (đồng bộ với tools/gemini_reviewer_mcp.py)
REF_MAP = {
    "yasuo-1-q1": ["01_yasuo/38ae72bf-23ee-4f6b-8ae3-5ee7ca282ae6.jpg"],
    "yasuo-2-q2": ["01_yasuo/38ae72bf-23ee-4f6b-8ae3-5ee7ca282ae6.jpg"],
    "yasuo-3-q3": ["01_yasuo/c23108bb-2c33-483b-b6d8-ce3f983ad667.jpg", "01_yasuo/49f66df9-3e8a-4cd3-b7f1-0184e7fcc75b.jpg"],
    "yasuo-4-w": ["01_yasuo/6323ce1b-3587-4bfb-a2d0-8ae0a7838572.jpg"],
    "yasuo-5-e": ["01_yasuo/1b493ee3-24a1-4cea-82b6-8a27f307dd62.jpg"],
    "zed-1-w": ["New folder/a77eb9b0-b732-417e-95cc-eaec7b0f4f74.jpg"],
    "zed-2-q": ["New folder/110a99a6-8a42-4656-bf36-5d4f61c2371e.jpg"],
    "zed-3-e": ["New folder/65a9852f-690c-49bc-a212-b20fcf4b7568.jpg"],
    "leesin-1-q1": ["02_leesin/04b814b8-5ae0-4740-b43c-fd72194835e5.jpg"],
    "leesin-2-q2": ["02_leesin/48c6ce35-97a0-4961-ac98-1b94335129a2.jpg"],
    "leesin-3-e": ["02_leesin/c9df0b31-4627-477f-8c8d-3cb3010ffe9e.jpg"],
}

_FONT_CACHE = {}


def font(size):
    if size not in _FONT_CACHE:
        try:
            _FONT_CACHE[size] = ImageFont.load_default(size=size)
        except TypeError:
            _FONT_CACHE[size] = ImageFont.load_default()
    return _FONT_CACHE[size]


# ---------------------------------------------------------------- màu sắc
def srgb_to_lab(rgb):
    c = np.asarray(rgb, dtype=np.float64) / 255.0
    lin = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    m = np.array([[0.4124564, 0.3575761, 0.1804375],
                  [0.2126729, 0.7151522, 0.0721750],
                  [0.0193339, 0.1191920, 0.9503041]])
    xyz = lin @ m.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 216 / 24389, np.cbrt(xyz), (24389 / 27 * xyz + 16) / 116)
    return np.array([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])])


def delta_e(a, b):
    return float(np.linalg.norm(srgb_to_lab(a) - srgb_to_lab(b)))


def to_hex(rgb):
    return "#%02X%02X%02X" % tuple(int(round(v)) for v in rgb)


def to_hsv(rgb):
    h, s, v = colorsys.rgb_to_hsv(*(float(x) / 255.0 for x in rgb))
    return [round(h * 360, 1), round(s * 100, 1), round(v * 100, 1)]


def luma(arr):
    return arr[..., 0] * 0.2126 + arr[..., 1] * 0.7152 + arr[..., 2] * 0.0722


# ---------------------------------------------------------------- tín hiệu VFX & ROI
def signal_map(arr):
    """Pixel VFX = lệch sáng khỏi nền cục bộ hoặc bão hòa+sáng cao; loại viền HUD (trên 12%, dưới 25%)."""
    img = Image.fromarray(arr.astype(np.uint8))
    blur = np.asarray(img.filter(ImageFilter.GaussianBlur(max(6, arr.shape[1] // 50))), dtype=np.float64)
    dev = np.abs(luma(arr) - luma(blur))
    mx = arr.max(axis=2)
    mn = arr.min(axis=2)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1), 0)
    sig = dev + 60.0 * sat * (mx / 255.0)
    h, w = sig.shape
    sig[: int(h * 0.12), :] = 0
    sig[int(h * 0.75):, :] = 0
    sig[:, : int(w * 0.03)] = 0
    sig[:, int(w * 0.97):] = 0
    return sig


def auto_roi(sig, side):
    """Cửa sổ vuông có tổng tín hiệu lớn nhất (tích phân ảnh)."""
    h, w = sig.shape
    side = min(side, h, w)
    ii = np.pad(np.cumsum(np.cumsum(sig, axis=0), axis=1), ((1, 0), (1, 0)))
    best, bx, by = -1.0, 0, 0
    step = max(2, side // 8)
    for y in range(0, h - side + 1, step):
        for x in range(0, w - side + 1, step):
            s = ii[y + side, x + side] - ii[y, x + side] - ii[y + side, x] + ii[y, x]
            if s > best:
                best, bx, by = s, x, y
    return bx, by, side, side


PRESET_FILE = Path(__file__).with_name("roi_presets.json")


def load_presets():
    if PRESET_FILE.exists():
        return json.load(open(PRESET_FILE, encoding="utf-8"))
    return {"build": {}, "ref": {}, "build_canvas": [1280, 720], "ref_canvas": [1024, 576]}


def centered_roi(center, canvas, size):
    """Cửa sổ vuông tâm (cx,cy) theo toạ độ canvas chuẩn, quy đổi sang kích thước ảnh thật."""
    w, h = size
    side = max(16, int(round(w * ROI_FRACTION)))
    cx = center[0] * w / canvas[0]
    cy = center[1] * h / canvas[1]
    x = int(round(min(max(cx - side / 2, 0), w - side)))
    y = int(round(min(max(cy - side / 2, 0), h - side)))
    return x, y, side, side


def preset_for(table, name):
    for k, v in table.items():
        if name == k or name.startswith(k):
            return v
    return None


def pick_roi(roi_arg, arr, sig, skill=None, presets=None):
    h, w = sig.shape
    side = max(16, int(round(w * ROI_FRACTION)))
    if roi_arg == "auto":
        pc = preset_for(presets["build"], skill) if presets and skill else None
        if pc is not None:
            return centered_roi(pc, presets["build_canvas"], (w, h))
        return auto_roi(sig, side)
    x, y, rw, rh = [int(v) for v in roi_arg.split(",")]
    return x, y, rw, rh


def scale_roi(roi, src_size, dst_size):
    x, y, w, h = roi
    sx = dst_size[0] / src_size[0]
    sy = dst_size[1] / src_size[1]
    return int(round(x * sx)), int(round(y * sy)), max(8, int(round(w * sx))), max(8, int(round(h * sy)))


def crop(arr, roi):
    x, y, w, h = roi
    H, W = arr.shape[:2]
    x = max(0, min(x, W - w))
    y = max(0, min(y, H - h))
    return arr[y:y + h, x:x + w]


def mean3(arr, p):
    x, y = p
    h, w = arr.shape[:2]
    patch = arr[max(0, y - 1):min(h, y + 2), max(0, x - 1):min(w, x + 2)]
    return patch.reshape(-1, 3).mean(axis=0)


def sample_points(roi_arr):
    """Core = tín hiệu cực đại; Ground = góc ít tín hiệu nhất; Mid/Rim nằm trên đoạn Core->Ground."""
    sig = signal_map_roi(roi_arr)
    # bỏ chữ/HUD trắng bão hòa thấp khỏi việc chọn điểm mẫu (chỉ ảnh hưởng điểm mẫu, không ảnh hưởng đo blowout)
    mx = roi_arr.max(axis=2)
    mn = roi_arr.min(axis=2)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1), 0)
    sig = np.where((mx > 170) & (sat < 0.3), 0, sig)
    sig = np.where(hud_bar_mask(roi_arr), 0, sig)
    h, w = sig.shape
    cy, cx = np.unravel_index(int(np.argmax(sig)), sig.shape)
    corners = [(1, 1), (w - 2, 1), (1, h - 2), (w - 2, h - 2)]
    gx, gy = min(corners, key=lambda p: float(sig[max(0, p[1] - 1):p[1] + 2, max(0, p[0] - 1):p[0] + 2].mean()))
    pts = [(int(cx), int(cy))]
    for t in (0.35, 0.7):
        pts.append((int(round(cx + (gx - cx) * t)), int(round(cy + (gy - cy) * t))))
    pts.append((int(gx), int(gy)))
    return pts


def hud_bar_mask(arr, min_run=20, tol=14.0):
    """Thanh máu/tài nguyên HUD = chuỗi ngang >= min_run pixel gần như cùng màu, bão hòa cao. Giãn 1 hàng trên/dưới."""
    h, w = arr.shape[:2]
    mx = arr.max(axis=2)
    mn = arr.min(axis=2)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1), 0)
    same = np.zeros((h, w - 1), dtype=bool)
    same[:] = (np.abs(arr[:, 1:] - arr[:, :-1]).max(axis=2) < tol) & (sat[:, 1:] > 0.45)
    mask = np.zeros((h, w), dtype=bool)
    for y in range(h):
        run = 0
        for x in range(w - 1):
            if same[y, x]:
                run += 1
            else:
                if run + 1 >= min_run:
                    mask[y, x - run:x + 1] = True
                run = 0
        if run + 1 >= min_run:
            mask[y, w - 1 - run:w] = True
    grown = mask.copy()
    grown[1:] |= mask[:-1]
    grown[:-1] |= mask[1:]
    return grown


def signal_map_roi(roi_arr):
    luma_roi = luma(roi_arr)
    mx = roi_arr.max(axis=2)
    mn = roi_arr.min(axis=2)
    sat = np.where(mx > 0, (mx - mn) / np.maximum(mx, 1), 0)
    return np.abs(luma_roi - np.median(luma_roi)) + 60.0 * sat * (mx / 255.0)


# ---------------------------------------------------------------- phóng & filter
def nn_up(arr_or_img, k):
    img = arr_or_img if isinstance(arr_or_img, Image.Image) else Image.fromarray(np.clip(arr_or_img, 0, 255).astype(np.uint8))
    return img.resize((img.width * k, img.height * k), Image.NEAREST)


def heat(v):
    """v in [0,1] -> màu nhiệt (xanh đậm -> cyan -> vàng -> đỏ -> trắng)."""
    stops = np.array([[0, 0, 40], [0, 90, 200], [0, 220, 200], [250, 230, 0], [240, 40, 0], [255, 255, 255]], dtype=np.float64)
    pos = np.clip(v, 0, 1) * (len(stops) - 1)
    i = np.minimum(pos.astype(int), len(stops) - 2)
    f = (pos - i)[..., None]
    return stops[i] * (1 - f) + stops[i + 1] * f


def filter_image(name, build, ref, pts):
    if name == "raw":
        return build
    if name == "diff_heatmap":
        if ref is None:
            return np.zeros_like(build)
        d = np.abs(luma(build) - luma(ref)) / 255.0
        return heat(np.clip(d * 2.0, 0, 1))
    if name == "luma_contrast":
        l = luma(build)
        lo, hi = np.percentile(l, 2), np.percentile(l, 98)
        return heat((l - lo) / max(hi - lo, 1e-6))
    if name == "edge_alpha":
        l = luma(build)
        p = np.pad(l, 1, mode="edge")
        gx = (p[:-2, 2:] + 2 * p[1:-1, 2:] + p[2:, 2:]) - (p[:-2, :-2] + 2 * p[1:-1, :-2] + p[2:, :-2])
        gy = (p[2:, :-2] + 2 * p[2:, 1:-1] + p[2:, 2:]) - (p[:-2, :-2] + 2 * p[:-2, 1:-1] + p[:-2, 2:])
        m = np.sqrt(gx * gx + gy * gy)
        m = m / max(m.max(), 1e-6)
        return np.stack([m * 255] * 3, axis=-1)
    if name == "blowout_mask":
        out = build * 0.25
        mask = blowout_mask(build)
        out[mask] = [255, 0, 60]
        return out
    if name == "hsv_swatch":
        return swatch_panel(build, ref, pts)
    raise ValueError(name)


def blowout_mask(arr):
    return (arr.min(axis=2) >= BLOWOUT_LEVEL)


def swatch_panel(build, ref, pts):
    """Bảng swatch Core/Mid/Rim/Ground: Ref ở trên, Build ở dưới (kích thước = ROI gốc để phóng cùng tầng)."""
    h, w = build.shape[:2]
    img = Image.new("RGB", (w, h), (20, 20, 24))
    d = ImageDraw.Draw(img)
    cw = max(1, w // 4)
    for i, p in enumerate(pts):
        b = mean3(build, p)
        d.rectangle([i * cw, h // 2, (i + 1) * cw - 1, h - 1], fill=tuple(int(v) for v in b))
        if ref is not None:
            r = mean3(ref, p)
            d.rectangle([i * cw, 0, (i + 1) * cw - 1, h // 2 - 1], fill=tuple(int(v) for v in r))
    return np.asarray(img, dtype=np.float64)


def draw_overlay(img, k, pts, grid):
    """Lưới pixel (tầng 16x) và marker Core/Mid/Rim/Ground."""
    d = ImageDraw.Draw(img, "RGBA")
    if grid:
        for gx in range(0, img.width + 1, k):
            d.line([(gx, 0), (gx, img.height)], fill=(0, 0, 0, 90), width=1)
        for gy in range(0, img.height + 1, k):
            d.line([(0, gy), (img.width, gy)], fill=(0, 0, 0, 90), width=1)
    for name, col, p in zip(SAMPLE_NAMES, SAMPLE_COLORS, pts):
        cx, cy = p[0] * k + k // 2, p[1] * k + k // 2
        d.rectangle([p[0] * k, p[1] * k, p[0] * k + k - 1, p[1] * k + k - 1], outline=col + (255,), width=2)
        d.text((cx + k, cy - k), name, fill=col + (255,), font=font(max(12, k)), stroke_width=1, stroke_fill=(0, 0, 0, 255))
    return img


def label(img, text):
    d = ImageDraw.Draw(img)
    d.rectangle([0, 0, img.width, 16], fill=(0, 0, 0))
    d.text((3, 1), text, fill=(255, 255, 255), font=font(13))
    return img


# ---------------------------------------------------------------- tìm ảnh
def load_rgb(p):
    return np.asarray(Image.open(p).convert("RGB"), dtype=np.float64)


def group_builds(inp):
    p = Path(inp)
    files = [p] if p.is_file() else sorted(p.glob("*.png"))
    groups = {}
    for f in files:
        m = re.match(r"^(.*?)-t\d+(-crop)?\.png$", f.name)
        if not m:
            continue
        if m.group(2):  # bỏ *-crop: crop sẵn làm mất ngữ cảnh ROI/mặt đất
            continue
        groups.setdefault(m.group(1), []).append(f)
    return groups


def manifest_to_refmap(path):
    """ref_manifest.json -> {khóa: [ảnh chính, ...ảnh thay thế]}; MISSING_REF_ASSET bị bỏ qua."""
    data = json.load(open(path, encoding="utf-8"))
    out = {}
    for k, v in data.get("skills", {}).items():
        if v.get("file") and v["file"] != "MISSING_REF_ASSET":
            out[k] = [v["file"]] + list(v.get("alternates", []))
        else:
            out[k] = []
    return out


def find_ref(skill, ref_dir, refmap):
    key = None
    for k in refmap:
        if skill == k or skill.startswith(k):
            key = k
            break
    if key is None:
        return None, []
    found = []
    for rel in refmap[key]:
        fp = Path(ref_dir) / rel
        if fp.exists():
            found.append(fp)
    return found, refmap[key]


def process_skill(skill, frames, args, refmap, out_root):
    out = out_root / skill
    out.mkdir(parents=True, exist_ok=True)
    # chọn khung đỉnh
    best = None
    presets = load_presets()
    for f in frames:
        arr = load_rgb(f)
        sig = signal_map(arr)
        froi = pick_roi(args.roi, arr, sig, skill, presets)
        roi_crop = crop(arr, froi)
        score = float(((signal_map_roi(roi_crop) > 40) & ~hud_bar_mask(roi_crop)).sum())
        if best is None or score > best[0]:
            best = (score, f, arr, sig, froi)
    _, bframe, barr, bsig, roi = best
    broi = crop(barr, roi)
    result = {"skill": skill, "build_frame": bframe.name, "roi": list(roi), "tiers": args.tiers, "filters": args.filters}

    refs, wanted = find_ref(skill, args.ref, refmap)
    rarr = rroi = ref_name = None
    if refs:
        ref_name = str(refs[0].relative_to(args.ref)).replace("\\", "/")
        rimg = load_rgb(refs[0])
        rsig = signal_map(rimg)
        rroi_box = auto_roi(rsig, max(16, int(round(rimg.shape[1] * ROI_FRACTION)))) if args.roi == "auto" \
            else scale_roi(roi, (barr.shape[1], barr.shape[0]), (rimg.shape[1], rimg.shape[0]))
        rroi = crop(rimg, rroi_box)
        # đưa về cùng kích thước ROI build (NN) để diff theo pixel
        rroi = np.asarray(Image.fromarray(rroi.astype(np.uint8)).resize((broi.shape[1], broi.shape[0]), Image.NEAREST), dtype=np.float64)
        result["ref_file"] = ref_name
        result["ref_roi"] = list(rroi_box)

    bpts = sample_points(broi)
    rpts = sample_points(rroi) if rroi is not None else None

    # xuất ảnh từng tầng & filter
    files = []
    for k in args.tiers:
        for fl in args.filters:
            fimg = filter_image(fl, broi, rroi, bpts)
            img = nn_up(fimg, k)
            if fl == "raw":
                img = draw_overlay(img, k, bpts, grid=(k >= 16))
            elif k >= 16:
                img = draw_overlay(img, k, bpts, grid=True)
            fn = "build_%s_%dx.png" % (fl, k)
            label(img, "%s %s %dx" % (skill, fl, k)).save(out / fn)
            files.append(fn)
        if rroi is not None:
            img = nn_up(rroi, k)
            img = draw_overlay(img, k, rpts, grid=(k >= 16))
            fn = "ref_raw_%dx.png" % k
            label(img, "REF %s %dx" % (ref_name, k)).save(out / fn)
            files.append(fn)
    result["files"] = files

    # số liệu
    samples = []
    des = []
    for i, nm in enumerate(SAMPLE_NAMES):
        b = mean3(broi, bpts[i])
        s = {"name": nm, "build_xy": list(bpts[i]), "build_hex": to_hex(b), "build_hsv": to_hsv(b)}
        if rroi is not None:
            r = mean3(rroi, rpts[i])
            s.update({"ref_xy": list(rpts[i]), "ref_hex": to_hex(r), "ref_hsv": to_hsv(r), "delta_e": round(delta_e(b, r), 2)})
            des.append(s["delta_e"])
        samples.append(s)
    result["samples"] = samples
    lab_core = srgb_to_lab(mean3(broi, bpts[0]))[0]
    lab_gnd = srgb_to_lab(mean3(broi, bpts[3]))[0]
    result["local_ground_contrast"] = round(abs(float(lab_core) - float(lab_gnd)) / 100.0, 3)
    vmask = (signal_map_roi(broi) > 40) & ~hud_bar_mask(broi)
    npx = max(1, int(vmask.sum()))
    result["highlight_blowout_pct"] = round(100.0 * float((blowout_mask(broi) & vmask).sum()) / npx, 2)
    result["vfx_signal_pixels"] = int(vmask.sum())
    if des:
        result["delta_e_mean"] = round(float(np.mean(des)), 2)
        result["delta_e_max"] = round(float(np.max(des)), 2)

    reasons = []
    if rroi is None:
        result["verdict"] = "MISSING_REF_ASSET"
        result["need_ref_files"] = wanted if wanted else ["tools/ref_lol/<champion>/%s.jpg" % skill]
    else:
        if result["delta_e_mean"] > THRESH["max_delta_e"]:
            reasons.append("delta_e_mean %.1f > %.1f" % (result["delta_e_mean"], THRESH["max_delta_e"]))
        if result["local_ground_contrast"] < THRESH["min_ground_contrast"]:
            reasons.append("ground_contrast %.3f < %.2f" % (result["local_ground_contrast"], THRESH["min_ground_contrast"]))
        if result["highlight_blowout_pct"] > THRESH["max_blowout_pct"]:
            reasons.append("blowout %.1f%% > %.1f%%" % (result["highlight_blowout_pct"], THRESH["max_blowout_pct"]))
        result["verdict"] = "FAIL" if reasons else "PASS"
        result["fail_reasons"] = reasons

    board = make_board(skill, out, broi, rroi, bpts, rpts, samples, result, args)
    result["board"] = board
    return result


# ---------------------------------------------------------------- bảng ghép
def make_board(skill, out, broi, rroi, bpts, rpts, samples, result, args):
    tiers = [t for t in (2, 4, 8, 16) if t in args.tiers] or args.tiers
    pad = 6
    cells = []  # (rows of (refimg, buildimg))
    for k in tiers:
        if k >= 16:
            # tầng 16x: cắt 32x32 quanh Core để bảng không quá lớn nhưng vẫn thấy lưới pixel
            half = 16
            def cut(arr, p):
                h, w = arr.shape[:2]
                x0 = int(min(max(p[0] - half, 0), max(0, w - 2 * half)))
                y0 = int(min(max(p[1] - half, 0), max(0, h - 2 * half)))
                sub = arr[y0:y0 + 2 * half, x0:x0 + 2 * half]
                return sub, [(q[0] - x0, q[1] - y0) for q in (bpts if arr is broi else rpts)]
            bsub, bp = cut(broi, bpts[0])
            bimg = draw_overlay(nn_up(bsub, k), k, [(max(0, min(31, a)), max(0, min(31, b))) for a, b in bp], True)
            if rroi is not None:
                rsub, rp = cut(rroi, rpts[0])
                rimg = draw_overlay(nn_up(rsub, k), k, [(max(0, min(31, a)), max(0, min(31, b))) for a, b in rp], True)
            else:
                rimg = None
        else:
            bimg = nn_up(broi, k)
            rimg = nn_up(rroi, k) if rroi is not None else None
        cells.append((k, rimg, bimg))
    side = max(c[2].width for c in cells)
    filt = [f for f in BOARD_FILTERS if f in args.filters]
    fk = 4
    fw = broi.shape[1] * fk
    fh = broi.shape[0] * fk
    width = max(2 * side + 3 * pad, len(filt) * (fw + pad) + pad, 1100)
    rows_h = sum(max(c[2].height, 1) + 20 + pad for c in cells)
    swatch_h = 20 + 22 * 6
    height = 24 + rows_h + fh + 20 + 2 * pad + swatch_h + pad
    board = Image.new("RGB", (width, height), BOARD_BG)
    d = ImageDraw.Draw(board)
    d.text((pad, 4), "%s | frame %s | verdict %s" % (skill, result["build_frame"], result["verdict"]), fill=(255, 255, 255), font=font(15))
    y = 24
    for k, rimg, bimg in cells:
        d.text((pad, y), "%dx REF (trái)  |  BUILD (phải)  - Nearest-Neighbor" % k, fill=(200, 200, 200), font=font(12))
        y += 16
        if rimg is not None:
            board.paste(rimg, (pad, y))
        else:
            d.rectangle([pad, y, pad + bimg.width, y + bimg.height], outline=(255, 60, 60))
            d.text((pad + 6, y + 6), "MISSING_REF_ASSET", fill=(255, 60, 60), font=font(14))
        board.paste(bimg, (side + 2 * pad, y))
        y += bimg.height + pad
    x = pad
    d.text((pad, y), "Filter: " + ", ".join(filt) + " (4x)", fill=(200, 200, 200), font=font(12))
    y += 16
    for fl in filt:
        board.paste(nn_up(filter_image(fl, broi, rroi, bpts), fk), (x, y))
        x += fw + pad
    y += fh + pad
    d.text((pad, y), "Điểm   BuildHex  HSV(h,s,v)         RefHex   dE      | GroundContrast=%.3f  Blowout=%.2f%%  dE_mean=%s" % (
        result["local_ground_contrast"], result["highlight_blowout_pct"], result.get("delta_e_mean", "n/a")), fill=(255, 255, 255), font=font(12))
    y += 20
    for s in samples:
        col = tuple(int(s["build_hex"][i:i + 2], 16) for i in (1, 3, 5))
        d.rectangle([pad, y, pad + 18, y + 16], fill=col)
        if "ref_hex" in s:
            rc = tuple(int(s["ref_hex"][i:i + 2], 16) for i in (1, 3, 5))
            d.rectangle([pad + 22, y, pad + 40, y + 16], fill=rc)
        txt = "%-7s %s  %s  %s  %s" % (s["name"], s["build_hex"], tuple(s["build_hsv"]), s.get("ref_hex", "-"), s.get("delta_e", "-"))
        d.text((pad + 48, y + 1), txt, fill=(235, 235, 235), font=font(12))
        y += 22
    if result.get("fail_reasons"):
        d.text((pad, y), "FAIL: " + "; ".join(result["fail_reasons"]), fill=(255, 90, 90), font=font(12))
    fn = out.parent / ("forensic_4tier_%s.png" % skill)
    board.crop((0, 0, width, min(height, y + 20))).save(fn)
    return fn.name


# ---------------------------------------------------------------- main
def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--input", required=True, help="ảnh hoặc thư mục ảnh build")
    ap.add_argument("--ref", default="tools/ref_lol", help="thư mục ảnh gốc LMHT")
    ap.add_argument("--out", required=True, help="thư mục xuất (vd artifacts/review/forensic_zoom/round_1)")
    ap.add_argument("--roi", default="auto", help="auto hoặc x,y,w,h (toạ độ ảnh build)")
    ap.add_argument("--tiers", default="2,4,8,16")
    ap.add_argument("--filters", default=",".join(ALL_FILTERS))
    ap.add_argument("--manifest", default="tools/ref_lol/ref_manifest.json", help="ref_manifest.json (ưu tiên hơn REF_MAP nội bộ)")
    ap.add_argument("--refmap", help="JSON {tiền_tố_chiêu: [đường dẫn tương đối trong --ref]} ghi đè/bổ sung REF_MAP")
    ap.add_argument("--skill", help="chỉ xử lý các chiêu có tên chứa chuỗi này")
    args = ap.parse_args(argv)
    args.tiers = [int(t) for t in args.tiers.split(",")]
    args.filters = [f.strip() for f in args.filters.split(",")]
    bad = [f for f in args.filters if f not in ALL_FILTERS]
    if bad or any(t not in (1, 2, 3, 4, 6, 8, 12, 16, 24, 32) for t in args.tiers):
        ap.error("filter hoặc tầng không hợp lệ: %s" % (bad or args.tiers))
    refmap = dict(REF_MAP)
    if args.manifest and Path(args.manifest).exists():
        refmap = manifest_to_refmap(args.manifest)
    if args.refmap:
        refmap.update(json.load(open(args.refmap, encoding="utf-8")))

    out_root = Path(args.out)
    out_root.mkdir(parents=True, exist_ok=True)
    groups = group_builds(args.input)
    if args.skill:
        groups = {k: v for k, v in groups.items() if args.skill in k}
    if not groups:
        print("Không tìm thấy ảnh <skill>-t<ms>.png trong %s" % args.input, file=sys.stderr)
        return 2
    audit = {"tool": "pixel_forensic_inspector", "thresholds": THRESH, "tiers": args.tiers, "filters": args.filters, "skills": []}
    for skill, frames in sorted(groups.items()):
        r = process_skill(skill, frames, args, refmap, out_root)
        audit["skills"].append(r)
        print("%-28s %-18s dE=%s contrast=%s blowout=%s%%" % (
            skill, r["verdict"], r.get("delta_e_mean", "n/a"), r["local_ground_contrast"], r["highlight_blowout_pct"]))
    audit["summary"] = {v: sum(1 for s in audit["skills"] if s["verdict"] == v) for v in ("PASS", "FAIL", "MISSING_REF_ASSET")}
    audit["missing_ref_assets"] = sorted({n for s in audit["skills"] if s["verdict"] == "MISSING_REF_ASSET" for n in s["need_ref_files"]})
    with open(out_root / "pixel_audit.json", "w", encoding="utf-8") as fh:
        json.dump(audit, fh, ensure_ascii=False, indent=2)
    print("pixel_audit.json ->", out_root / "pixel_audit.json", audit["summary"])
    return 0


if __name__ == "__main__":
    sys.exit(main())
