// Dựng mặt đất của trận từ bản đồ pixel Summoner's Rift: giữ nguyên tranh, vẽ lại một dải đường giữa thẳng dọc đường chéo của tranh
// (đúng bố cục game gốc: căn cứ xanh góc dưới trái, căn cứ đỏ góc trên phải), rộng 10 mét, dài 64 mét, có sông cắt ngang ở giữa.
// Quy ước hình học (khớp mã Unity trong PixelMap.cs):
//   - Tranh 1200 x 600 điểm ảnh là mặt đất nhìn xiên: ngang 20 điểm ảnh mỗi mét, dọc 10 điểm ảnh mỗi mét (góc nghiêng 30 độ).
//   - Đường giữa chạy theo hướng 45 độ trên mặt đất, gốc A (luật chơi x = 0, y = 0) ở điểm ảnh (152, 536).
//   - Trục Y của luật chơi quay sang trái hướng chạy (lên-trái trên màn hình).
import { openLab, dataUrlOf, savePng, IMAGES, OUT_ROOT, PREVIEW } from './artlib.mjs';
import fs from 'node:fs';
import path from 'node:path';

const { browser, page } = await openLab();
const mapUrl = dataUrlOf(IMAGES + '19.webp');

const result = await page.evaluate(async (a) => {
    const src = await A.load(a.map);
    const w = src.w, h = src.h;
    const ground = A.crop(src, 0, 0, w, h);

    const AX = 152, AY = 536;                       // gốc đường giữa trên tranh
    const COS = Math.SQRT1_2, SIN = Math.SQRT1_2;   // 45 độ
    function toLane(px, py) {
        const gx = px + 0.5 - AX, gz = (AY - (py + 0.5)) * 2;     // điểm ảnh mặt đất (20 mỗi mét)
        return { u: (gx * COS + gz * SIN) / 20, v: (-gx * SIN + gz * COS) / 20 };
    }
    function toScreen(u, v) {
        const gx = (u * COS - v * SIN) * 20, gz = (u * SIN + v * COS) * 20;
        return [AX + gx, AY - gz / 2];
    }

    const HALF = 5.0;                 // nửa bề rộng đường (mét) = MapLayout.HalfWidth
    const WALL = 0.75;                // bề dày tường ngoài mép đường (nằm ngoài vùng đi được)
    const U0 = 12.0, U1 = 52.0;        // đoạn đường được vẽ (hai đầu là bệ căn cứ giữ nguyên tranh)
    const RIVER = 32.0, RIVER_HALF = 2.2, BANK = 0.55;

    const FLOOR_A = [192, 236, 196], FLOOR_B = [184, 228, 190], FLOOR_LIGHT = [214, 246, 216], SEAM = [148, 198, 160];
    const WALL_TOP = [170, 174, 216], WALL_HIGH = [218, 222, 250], WALL_DARK = [118, 120, 170], WALL_FACE = [104, 108, 152];
    const WATER_MID = [0, 132, 244], WATER_LIGHT = [92, 192, 255], WATER_DEEP = [0, 100, 210], FOAM = [238, 248, 255], SAND = [224, 244, 184];

    function hash(a1, b1, c1) {
        let n = (a1 * 374761393 + b1 * 668265263 + c1 * 1274126177) | 0;
        n = (n ^ (n >>> 13)) * 1274126177 | 0;
        return ((n ^ (n >>> 16)) >>> 0);
    }
    function dither(x, y, coverage) {
        const bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
        return (bayer[(y & 3) * 4 + (x & 3)] + 0.5) / 16 < coverage;
    }

    const wallNear = [];
    for (let py = 0; py < h; py++) {
        for (let px = 0; px < w; px++) {
            const p = toLane(px, py);
            const av = Math.abs(p.v);
            if (p.u < U0 || p.u > U1 || av > HALF + WALL) { continue; }
            const inRiver = Math.abs(p.u - RIVER) <= RIVER_HALF + BANK;
            let c;
            if (av > HALF) {
                // Tường ngoài mép: ba lớp (sáng, mặt, tối); không có tường ở chỗ sông.
                if (inRiver) { continue; }
                const wv = av - HALF;
                c = WALL_TOP;
                if (wv < 0.22) { c = WALL_HIGH; } else if (wv > WALL - 0.16) { c = WALL_DARK; }
                if (p.v < 0) { wallNear.push([px, py]); }
            } else if (inRiver) {
                const du = Math.abs(p.u - RIVER);
                if (du > RIVER_HALF) {
                    c = (hash(px, py, 19) % 7 === 0) ? FLOOR_LIGHT : SAND;
                } else if (du > RIVER_HALF - 0.4) {
                    c = dither(px, py, 0.7) ? FOAM : WATER_LIGHT;
                } else {
                    c = WATER_LIGHT;
                    if (du < 0.9) { c = WATER_MID; }
                    const ripple = (Math.floor(px / 5) + Math.floor(py / 2) * 3 + Math.floor(py / 6)) % 9;
                    if (ripple === 0) { c = FOAM; } else if (ripple === 1 && du < 0.9) { c = WATER_DEEP; }
                }
            } else {
                // Đá lát: gạch dài 1,8 m x rộng 0,9 m xếp so le, đường ghép tối ở cạnh sau mỗi viên, mép trước sáng.
                const row = Math.floor((p.v + HALF) / 0.9);
                const shifted = p.u + (row & 1) * 0.9;
                const col = Math.floor(shifted / 1.8);
                const fu = (shifted / 1.8 - col) * 1.8;          // vị trí trong viên theo u (mét)
                const fv = ((p.v + HALF) / 0.9 - row) * 0.9;      // vị trí trong viên theo v (mét)
                if (fu < 0.06 || fv < 0.06) { c = SEAM; }
                else if (fv > 0.78) { c = FLOOR_LIGHT; }
                else { c = (hash(col, row, 3) % 3 === 0) ? FLOOR_B : FLOOR_A; }
            }
            A.set(ground, px, py, [c[0], c[1], c[2], 255]);
        }
    }
    // Mặt đứng của tường gần camera: kéo xuống 6 điểm ảnh (phần ngoài tường).
    for (const q of wallNear) {
        for (let k = 1; k <= 6; k++) {
            const p2 = toLane(q[0], q[1] + k);
            if (p2.v < -(HALF + WALL) && p2.u >= U0 && p2.u <= U1 && Math.abs(p2.u - RIVER) > RIVER_HALF + BANK) {
                A.set(ground, q[0], q[1] + k, [WALL_FACE[0], WALL_FACE[1], WALL_FACE[2], 255]);
            }
        }
    }

    // Ảnh xem trước có mốc: bệ hồi máu, trụ, sông, vị trí xuất hiện.
    const preview = A.crop(ground, 0, 0, w, h);
    const c = document.createElement('canvas');
    c.width = w; c.height = h;
    const ctx = c.getContext('2d');
    const id = ctx.createImageData(w, h);
    id.data.set(preview.data);
    ctx.putImageData(id, 0, 0);
    function mark(u, v, label, color) {
        const s = toScreen(u, v);
        ctx.fillStyle = color; ctx.strokeStyle = '#000'; ctx.lineWidth = 1.5;
        ctx.beginPath(); ctx.arc(s[0], s[1], 5, 0, 7); ctx.fill(); ctx.stroke();
        ctx.fillStyle = '#000'; ctx.font = 'bold 12px sans-serif'; ctx.fillText(label, s[0] + 7, s[1] - 6);
    }
    function pad(u, color) {
        ctx.strokeStyle = color; ctx.lineWidth = 2; ctx.beginPath();
        for (let a2 = 0; a2 <= Math.PI * 2 + 0.01; a2 += 0.1) {
            const s = toScreen(u + Math.cos(a2) * 4.5, Math.sin(a2) * 4.5);
            if (a2 === 0) { ctx.moveTo(s[0], s[1]); } else { ctx.lineTo(s[0], s[1]); }
        }
        ctx.stroke();
    }
    pad(3, '#2060ff'); pad(61, '#ff2020');
    mark(3, 0, 'F xanh', '#4aa0ff'); mark(61, 0, 'F do', '#ff6060');
    mark(18, 0, 'T xanh', '#4aa0ff'); mark(46, 0, 'T do', '#ff6060');
    mark(32, 0, 'song', '#ffffff'); mark(0, 0, 'A', '#ffff00'); mark(64, 0, 'B', '#ffff00');
    return { ground: A.toUrl(ground), preview: c.toDataURL('image/png') };
}, { map: mapUrl });

fs.mkdirSync(PREVIEW, { recursive: true });
savePng(result.preview, PREVIEW + 'ground-preview.png');
savePng(result.ground, PREVIEW + 'ground-map.png');
fs.mkdirSync(OUT_ROOT, { recursive: true });
fs.writeFileSync(path.join(OUT_ROOT, 'ground_map.bytes'), Buffer.from(result.ground.split(',')[1], 'base64'));
console.log('ok');
await browser.close();
