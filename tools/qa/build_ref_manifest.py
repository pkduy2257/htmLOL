#!/usr/bin/env python3
"""Sinh tools/ref_lol/ref_manifest.json và _index_preview.png (CHỈ ĐỌC ảnh gốc, không đổi tên/xóa)."""
import json
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path("tools/ref_lol")
# khóa -> (ảnh chính, độ tin cậy, [ảnh thay thế], ghi chú)
M = {
    "yasuo-1-q1-dust": ("01_yasuo/38ae72bf-23ee-4f6b-8ae3-5ee7ca282ae6.jpg", "MEDIUM", ["01_yasuo/a5681912-cddf-4ba3-bfb2-19c5c84b29aa.jpg"], "Q1 đâm kiếm khí xanh mảnh; ảnh nhỏ, bụi/lá khó thấy"),
    "yasuo-2-q2-dust-q3ready": ("01_yasuo/9be79fa3-0383-4642-886b-f833e459c555.jpg", "LOW", ["01_yasuo/a5681912-cddf-4ba3-bfb2-19c5c84b29aa.jpg"], "không có ảnh Q3 Ready rõ; chỉ thấy vòng mờ quanh thân"),
    "yasuo-3-q3-tornado": ("01_yasuo/c23108bb-2c33-483b-b6d8-ce3f983ad667.jpg", "HIGH", ["01_yasuo/49f66df9-3e8a-4cd3-b7f1-0184e7fcc75b.jpg"], "lốc xoáy xanh đang bay"),
    "yasuo-4-w-wall-base": ("01_yasuo/6323ce1b-3587-4bfb-a2d0-8ae0a7838572.jpg", "MEDIUM", [], "vệt tường gió trắng-cyan"),
    "zed-1-w-ink-stain": ("New folder/35f6aa4d-41ac-4028-8de6-90ccec447194.jpg", "MEDIUM", ["New folder/a90aab3d-b183-461c-9c88-84cde6627f81.jpg", "New folder/6b8f6b4b-10c4-44bb-ac06-e9a63e891f0a.jpg"], "bóng đen/phân thân trên sàn"),
    "zed-2-q-clone-resonance": ("New folder/9d5e9226-4a1b-4c7b-b706-d642ff62bed5.jpg", "MEDIUM", ["New folder/6dccc0d4-ef04-4142-baea-78d78140fd6e.jpg", "New folder/110a99a6-8a42-4656-bf36-5d4f61c2371e.jpg"], "Q trúng: nổ đỏ + bóng đen kèm"),
    "zed-3-e-ground-scratch": ("New folder/8ec59948-fa3c-480a-a5c9-0717abe4992e.jpg", "HIGH", ["New folder/e74e9b20-d7d7-4cf4-9ca2-ed7caabfb349.jpg", "New folder/65a9852f-690c-49bc-a212-b20fcf4b7568.jpg"], "vòng E 360 đỏ thẫm quanh tướng"),
    "leesin-1-q1-mark": ("02_leesin/0b11e8da-0322-40d1-b50d-f15736c7211b.jpg", "MEDIUM", ["02_leesin/04b814b8-5ae0-4740-b43c-fd72194835e5.jpg", "02_leesin/35d2809e-88d1-42b2-85ef-987c78499913.jpg"], "Q1 trúng: cầu cyan dính mục tiêu; 35d2809e là đạn Q bay"),
    "leesin-2-q2-land-wave": ("02_leesin/48c6ce35-97a0-4961-ac98-1b94335129a2.jpg", "MEDIUM", ["02_leesin/0b503f6a-0455-4723-a1d7-b4096eea2e10.jpg", "02_leesin/36dd10ad-cef2-457f-8b2a-63332207bd42.jpg"], "Q2 tiếp đất: nổ vàng cam"),
    "leesin-3-e-quake": ("02_leesin/f7c8c5da-2172-46b1-b849-8f4cb1806dd5.jpg", "HIGH", [], "E Địa Chấn: vòng cam-hồng tỏa tròn, nứt đất"),
}
out = {"version": 1, "note": "Ánh xạ khóa chiêu -> ảnh gốc LMHT. Ảnh gốc chỉ đọc.", "skills": {}}
for k, (p, conf, alts, note) in M.items():
    ok = (ROOT / p).exists()
    out["skills"][k] = {"file": p if ok else "MISSING_REF_ASSET", "confidence": conf, "alternates": alts, "notes": note}
json.dump(out, open(ROOT / "ref_manifest.json", "w", encoding="utf-8"), ensure_ascii=False, indent=2)

cw, ch, cols = 512, 288 + 22, 2
rows = (len(M) + cols - 1) // cols
sheet = Image.new("RGB", (cols * cw, rows * ch), (0x12, 0x12, 0x16))
d = ImageDraw.Draw(sheet)
for i, (k, v) in enumerate(out["skills"].items()):
    x, y = (i % cols) * cw, (i // cols) * ch
    if v["file"] != "MISSING_REF_ASSET":
        sheet.paste(Image.open(ROOT / v["file"]).convert("RGB").resize((cw, 288)), (x, y + 22))
    d.text((x + 4, y + 4), "[%s] -> [%s] (Confidence: %s)" % (k, Path(v["file"]).name[:13], v["confidence"]), fill=(255, 255, 0))
sheet.save(ROOT / "_index_preview.png")
print(json.dumps({k: v["confidence"] for k, v in out["skills"].items()}))
