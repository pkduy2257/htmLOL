// GHI CHÚ: IMAGES và FRAMES bên dưới trỏ tới thư mục tạm chứa ảnh/video mẫu người dùng đã gửi (ảnh 16-33 và 12 khung video f00-f11).
// Khi chạy lại trên máy khác, đổi hai đường dẫn đó; kết quả ghi vào Assets/Resources/PixelArt (OUT_ROOT).
// Thư viện xử lý ảnh pixel dùng chung cho các tập lệnh trích tranh mẫu. Chạy trong Chromium (canvas) qua Playwright.
import { chromium } from 'file:///D:/github-code/game%20test/tools/smoke/node_modules/playwright-core/index.mjs';
import fs from 'node:fs';
import path from 'node:path';

export const IMAGES = 'C:/Users/pc/AppData/Local/Temp/claude/d988c64fd1fccd56/328b215f-0b77-40d1-b08b-46aec0b00a03/images/';
export const FRAMES = 'C:/Users/pc/AppData/Local/Temp/claude/8e6b32c16f9aab15/328b215f-0b77-40d1-b08b-46aec0b00a03/scratchpad/vfx-frames/';
export const OUT_ROOT = 'D:/github-code/game test/client/MobaClient/Assets/Resources/PixelArt/';
export const PREVIEW = 'C:/Users/pc/AppData/Local/Temp/claude/8e6b32c16f9aab15/328b215f-0b77-40d1-b08b-46aec0b00a03/scratchpad/preview/';

// Mã chạy trong trình duyệt: đặt các hàm vào window.A.
const browserLib = `
window.A = (function () {
    const A = {};

    A.load = async function (dataUrl) {
        const img = new Image();
        img.src = dataUrl;
        await img.decode();
        const canvas = document.createElement('canvas');
        canvas.width = img.width; canvas.height = img.height;
        const ctx = canvas.getContext('2d', { willReadFrequently: true });
        ctx.drawImage(img, 0, 0);
        const id = ctx.getImageData(0, 0, img.width, img.height);
        return { w: img.width, h: img.height, data: id.data };
    };

    A.blank = function (w, h) { return { w: w, h: h, data: new Uint8ClampedArray(w * h * 4) }; };

    A.get = function (im, x, y) {
        const i = (y * im.w + x) * 4;
        return [im.data[i], im.data[i + 1], im.data[i + 2], im.data[i + 3]];
    };

    A.set = function (im, x, y, c) {
        if (x < 0 || y < 0 || x >= im.w || y >= im.h) { return; }
        const i = (y * im.w + x) * 4;
        im.data[i] = c[0]; im.data[i + 1] = c[1]; im.data[i + 2] = c[2]; im.data[i + 3] = c[3];
    };

    // Dựng lại ảnh gốc từ ảnh phóng to: khối thực p, pha (phx, phy) tính từ góc vùng; lấy trung vị 3x3 quanh tâm khối.
    A.recover = function (src, x0, y0, w, h, p, phx, phy) {
        const cols = Math.floor((w - phx) / p), rows = Math.floor((h - phy) / p);
        const out = A.blank(cols, rows);
        const rs = new Array(9), gs = new Array(9), bs = new Array(9), as = new Array(9);
        const byNumber = function (a, b) { return a - b; };
        for (let r = 0; r < rows; r++) {
            for (let c = 0; c < cols; c++) {
                const cx = x0 + phx + (c + 0.5) * p, cy = y0 + phy + (r + 0.5) * p;
                let n = 0;
                for (let dy = -1; dy <= 1; dy++) {
                    for (let dx = -1; dx <= 1; dx++) {
                        const x = Math.min(src.w - 1, Math.max(0, Math.round(cx + dx))), y = Math.min(src.h - 1, Math.max(0, Math.round(cy + dy)));
                        const i = (y * src.w + x) * 4;
                        rs[n] = src.data[i]; gs[n] = src.data[i + 1]; bs[n] = src.data[i + 2]; as[n] = src.data[i + 3]; n++;
                    }
                }
                rs.sort(byNumber); gs.sort(byNumber); bs.sort(byNumber); as.sort(byNumber);
                // Ảnh có kênh trong suốt: nền trong suốt thì bỏ điểm đó (RGB của nó vô nghĩa).
                if (as[4] < 128) { A.set(out, c, r, [0, 0, 0, 0]); } else { A.set(out, c, r, [rs[4], gs[4], bs[4], 255]); }
            }
        }
        return out;
    };

    // Cắt một vùng của ảnh.
    A.crop = function (im, x, y, w, h) {
        const out = A.blank(w, h);
        for (let j = 0; j < h; j++) { for (let i = 0; i < w; i++) {
            if (x + i >= 0 && y + j >= 0 && x + i < im.w && y + j < im.h) { A.set(out, i, j, A.get(im, x + i, y + j)); }
        } }
        return out;
    };

    A.isNearWhite = function (c) {
        const mx = Math.max(c[0], c[1], c[2]), mn = Math.min(c[0], c[1], c[2]);
        return mn >= 226 && mx - mn <= 22;
    };

    // Xóa nền trắng nối với mép bằng loang; điểm sáng lẻ loi cạnh nền cũng bị xóa.
    A.keyWhite = function (im) {
        const w = im.w, h = im.h;
        const seen = new Uint8Array(w * h);
        const stack = [];
        for (let x = 0; x < w; x++) { stack.push(x); stack.push((h - 1) * w + x); }
        for (let y = 0; y < h; y++) { stack.push(y * w); stack.push(y * w + w - 1); }
        while (stack.length) {
            const idx = stack.pop();
            if (seen[idx]) { continue; }
            const x = idx % w, y = (idx - x) / w;
            const c = A.get(im, x, y);
            if (c[3] !== 0 && !A.isNearWhite(c)) { continue; }
            seen[idx] = 1;
            if (x > 0) { stack.push(idx - 1); }
            if (x < w - 1) { stack.push(idx + 1); }
            if (y > 0) { stack.push(idx - w); }
            if (y < h - 1) { stack.push(idx + w); }
        }
        for (let i = 0; i < w * h; i++) { if (seen[i]) { im.data[i * 4 + 3] = 0; } }
        return im;
    };

    // Xóa điểm ảnh lẻ loi (ít hơn 2 láng giềng đặc theo 4 hướng) sau khi xóa nền.
    A.despeckle = function (im, passes) {
        for (let pass = 0; pass < passes; pass++) {
            const kill = [];
            for (let y = 0; y < im.h; y++) { for (let x = 0; x < im.w; x++) {
                if (A.get(im, x, y)[3] === 0) { continue; }
                let n = 0;
                if (x > 0 && A.get(im, x - 1, y)[3] > 0) { n++; }
                if (x < im.w - 1 && A.get(im, x + 1, y)[3] > 0) { n++; }
                if (y > 0 && A.get(im, x, y - 1)[3] > 0) { n++; }
                if (y < im.h - 1 && A.get(im, x, y + 1)[3] > 0) { n++; }
                if (n < 2) { kill.push([x, y]); }
            } }
            for (const k of kill) { im.data[(k[1] * im.w + k[0]) * 4 + 3] = 0; }
        }
        return im;
    };

    A.clearRect = function (im, x, y, w, h) {
        for (let j = y; j < y + h; j++) { for (let i = x; i < x + w; i++) {
            if (i >= 0 && j >= 0 && i < im.w && j < im.h) { im.data[(j * im.w + i) * 4 + 3] = 0; }
        } }
        return im;
    };

    A.bbox = function (im) {
        let minX = im.w, minY = im.h, maxX = -1, maxY = -1;
        for (let y = 0; y < im.h; y++) { for (let x = 0; x < im.w; x++) {
            if (im.data[(y * im.w + x) * 4 + 3] > 0) { if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y; }
        } }
        if (maxX < 0) { return null; }
        return { x: minX, y: minY, w: maxX - minX + 1, h: maxY - minY + 1 };
    };

    A.trim = function (im) {
        const b = A.bbox(im);
        if (!b) { return im; }
        return A.crop(im, b.x, b.y, b.w, b.h);
    };

    // Đặt ảnh vào khung W x H, căn giữa ngang và sát đáy (cộng thêm độ lệch).
    A.place = function (im, W, H, offsetX, offsetY) {
        const out = A.blank(W, H);
        const ox = Math.floor((W - im.w) / 2) + (offsetX || 0), oy = H - im.h + (offsetY || 0);
        for (let y = 0; y < im.h; y++) { for (let x = 0; x < im.w; x++) {
            const c = A.get(im, x, y);
            if (c[3] > 0) { A.set(out, ox + x, oy + y, c); }
        } }
        return out;
    };

    A.lum = function (c) { return c[0] * 0.3 + c[1] * 0.59 + c[2] * 0.11; };

    // Thu nhỏ một nửa kiểu pixel art: khối 2x2 đặc nếu có từ 2 điểm đặc trở lên; màu là màu phổ biến nhất, hòa thì lấy màu tối nhất (giữ viền).
    A.half = function (im, oddX, oddY) {
        const W = Math.ceil((im.w - (oddX || 0)) / 2), H = Math.ceil((im.h - (oddY || 0)) / 2);
        const out = A.blank(W, H);
        for (let by = 0; by < H; by++) { for (let bx = 0; bx < W; bx++) {
            const px = [];
            for (let dy = 0; dy < 2; dy++) { for (let dx = 0; dx < 2; dx++) {
                const x = (oddX || 0) + bx * 2 + dx, y = (oddY || 0) + by * 2 + dy;
                if (x >= 0 && y >= 0 && x < im.w && y < im.h) {
                    const c = A.get(im, x, y);
                    if (c[3] > 0) { px.push(c); }
                }
            } }
            if (px.length < 2) { continue; }
            const counts = new Map();
            for (const c of px) { const k = c[0] + ',' + c[1] + ',' + c[2]; const e = counts.get(k); if (e) { e.n++; } else { counts.set(k, { n: 1, c: c }); } }
            let best = null;
            for (const e of counts.values()) {
                if (best === null || e.n > best.n || (e.n === best.n && A.lum(e.c) < A.lum(best.c))) { best = e; }
            }
            A.set(out, bx, by, [best.c[0], best.c[1], best.c[2], 255]);
        } }
        return out;
    };

    // Thu nhỏ theo trung bình diện tích (màu nhân độ phủ), ngưỡng độ phủ 0,5 cho viền sắc nét. k là hệ số tỉ lệ (có thể lẻ).
    A.resize = function (im, W, H, threshold) {
        const out = A.blank(W, H);
        const sx = im.w / W, sy = im.h / H;
        const limit = threshold === undefined ? 0.5 : threshold;
        for (let y = 0; y < H; y++) { for (let x = 0; x < W; x++) {
            const x0 = x * sx, x1 = (x + 1) * sx, y0 = y * sy, y1 = (y + 1) * sy;
            let r = 0, g = 0, b = 0, cover = 0, total = 0;
            for (let yy = Math.floor(y0); yy < Math.ceil(y1); yy++) { for (let xx = Math.floor(x0); xx < Math.ceil(x1); xx++) {
                if (xx < 0 || yy < 0 || xx >= im.w || yy >= im.h) { continue; }
                const wx = Math.min(xx + 1, x1) - Math.max(xx, x0), wy = Math.min(yy + 1, y1) - Math.max(yy, y0);
                const wgt = wx * wy;
                total += wgt;
                const c = A.get(im, xx, yy);
                if (c[3] > 0) { r += c[0] * wgt; g += c[1] * wgt; b += c[2] * wgt; cover += wgt; }
            } }
            if (total > 0 && cover / total >= limit) { A.set(out, x, y, [Math.round(r / cover), Math.round(g / cover), Math.round(b / cover), 255]); }
        } }
        return out;
    };

    // Tăng tương phản cục bộ nhẹ: kéo màu ra xa trung bình toàn hình theo hệ số k (giữ độ sáng trung bình) để chi tiết đỡ nhòe sau khi thu nhỏ.
    A.contrast = function (im, k) {
        let sr = 0, sg = 0, sb = 0, n = 0;
        for (let i = 0; i < im.w * im.h; i++) { if (im.data[i * 4 + 3] > 0) { sr += im.data[i * 4]; sg += im.data[i * 4 + 1]; sb += im.data[i * 4 + 2]; n++; } }
        if (n === 0) { return im; }
        const mr = sr / n, mg = sg / n, mb = sb / n;
        const clamp = function (v) { return Math.max(0, Math.min(255, Math.round(v))); };
        for (let i = 0; i < im.w * im.h; i++) {
            if (im.data[i * 4 + 3] === 0) { continue; }
            im.data[i * 4] = clamp(mr + (im.data[i * 4] - mr) * k);
            im.data[i * 4 + 1] = clamp(mg + (im.data[i * 4 + 1] - mg) * k);
            im.data[i * 4 + 2] = clamp(mb + (im.data[i * 4 + 2] - mb) * k);
        }
        return im;
    };

    // Dịch ảnh dx, dy (dy dương là xuống). Có thể chỉ dịch các hàng từ y0 đến y1.
    A.shift = function (im, dx, dy, y0, y1) {
        const out = A.blank(im.w, im.h);
        const top = y0 === undefined ? 0 : y0, bottom = y1 === undefined ? im.h : y1;
        for (let y = 0; y < im.h; y++) { for (let x = 0; x < im.w; x++) {
            const c = A.get(im, x, y);
            if (c[3] === 0) { continue; }
            if (y >= top && y < bottom) { A.set(out, x + dx, y + dy, c); } else { A.set(out, x, y, c); }
        } }
        return out;
    };

    // Phóng nguyên k lần theo điểm gần nhất.
    A.scale = function (im, k) {
        const out = A.blank(im.w * k, im.h * k);
        for (let y = 0; y < out.h; y++) { for (let x = 0; x < out.w; x++) { A.set(out, x, y, A.get(im, Math.floor(x / k), Math.floor(y / k))); } }
        return out;
    };

    // Thêm viền một điểm ảnh quanh hình (4 hướng) bằng màu c; mở rộng khung thêm 1 điểm mỗi phía.
    A.outline = function (im, c) {
        const out = A.blank(im.w + 2, im.h + 2);
        for (let y = 0; y < im.h; y++) { for (let x = 0; x < im.w; x++) {
            const v = A.get(im, x, y);
            if (v[3] > 0) { A.set(out, x + 1, y + 1, v); }
        } }
        for (let y = 0; y < out.h; y++) { for (let x = 0; x < out.w; x++) {
            if (A.get(out, x, y)[3] > 0) { continue; }
            const n = [[1, 0], [-1, 0], [0, 1], [0, -1]];
            for (const d of n) {
                const nx = x + d[0], ny = y + d[1];
                if (nx >= 0 && ny >= 0 && nx < out.w && ny < out.h && A.get(out, nx, ny)[3] === 255) { A.set(out, x, y, [c[0], c[1], c[2], 254]); break; }
            }
        } }
        for (let i = 0; i < out.w * out.h; i++) { if (out.data[i * 4 + 3] === 254) { out.data[i * 4 + 3] = 255; } }
        return out;
    };

    // Bảng màu (các màu xuất hiện từ n lần) của một ảnh gốc.
    A.palette = function (im, minCount) {
        const counts = new Map();
        for (let i = 0; i < im.w * im.h; i++) {
            if (im.data[i * 4 + 3] === 0) { continue; }
            const k = im.data[i * 4] + ',' + im.data[i * 4 + 1] + ',' + im.data[i * 4 + 2];
            counts.set(k, (counts.get(k) || 0) + 1);
        }
        const list = [];
        for (const e of counts.entries()) { if (e[1] >= minCount) { list.push(e[0].split(',').map(Number)); } }
        return list;
    };

    // Ép màu về màu bảng gần nhất nếu đủ gần (giảm nhiễu nén của video).
    A.snap = function (im, palette, maxDist) {
        for (let i = 0; i < im.w * im.h; i++) {
            if (im.data[i * 4 + 3] === 0) { continue; }
            const r = im.data[i * 4], g = im.data[i * 4 + 1], b = im.data[i * 4 + 2];
            let best = null, bestD = 1e9;
            for (const p of palette) {
                const d = Math.sqrt((p[0] - r) ** 2 + (p[1] - g) ** 2 + (p[2] - b) ** 2);
                if (d < bestD) { bestD = d; best = p; }
            }
            if (best && bestD <= maxDist) { im.data[i * 4] = best[0]; im.data[i * 4 + 1] = best[1]; im.data[i * 4 + 2] = best[2]; }
        }
        return im;
    };

    A.toUrl = function (im) {
        const c = document.createElement('canvas');
        c.width = im.w; c.height = im.h;
        const ctx = c.getContext('2d');
        const id = ctx.createImageData(im.w, im.h);
        id.data.set(im.data);
        ctx.putImageData(id, 0, 0);
        return c.toDataURL('image/png');
    };

    // Tấm xem trước: các ảnh xếp ngang, phóng k lần trên nền màu.
    A.sheet = function (list, k, bg, gap) {
        let W = gap, H = 0;
        for (const im of list) { W += im.w * k + gap; H = Math.max(H, im.h * k); }
        const c = document.createElement('canvas');
        c.width = W; c.height = H + gap * 2;
        const ctx = c.getContext('2d');
        ctx.fillStyle = bg || '#7fb6d6'; ctx.fillRect(0, 0, c.width, c.height);
        ctx.imageSmoothingEnabled = false;
        let x = gap;
        for (const im of list) {
            const tmp = document.createElement('canvas');
            tmp.width = im.w; tmp.height = im.h;
            const tctx = tmp.getContext('2d');
            const id = tctx.createImageData(im.w, im.h);
            id.data.set(im.data);
            tctx.putImageData(id, 0, 0);
            ctx.drawImage(tmp, x, gap + H - im.h * k, im.w * k, im.h * k);
            x += im.w * k + gap;
        }
        return c.toDataURL('image/png');
    };

    return A;
})();
`;

export async function openLab() {
    const browser = await chromium.launch({ headless: true });
    const page = await browser.newPage();
    await page.setContent('<canvas></canvas>');
    await page.evaluate(browserLib);
    return { browser, page };
}

export function dataUrlOf(file) {
    const mime = file.endsWith('.webp') ? 'image/webp' : 'image/png';
    return 'data:' + mime + ';base64,' + fs.readFileSync(file).toString('base64');
}

export function savePng(url, file) {
    fs.mkdirSync(path.dirname(file), { recursive: true });
    fs.writeFileSync(file, Buffer.from(url.split(',')[1], 'base64'));
}
