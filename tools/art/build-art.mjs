// Dựng toàn bộ tranh pixel dùng trong trò chơi từ ảnh mẫu của người dùng, ghi PNG (đuôi .bytes) vào Assets/Resources/PixelArt.
// Nguồn: tranh pixel do người dùng cung cấp (các nhân vật trong tấm bốn tướng ký "PZ"; chữ ký được cắt đi khi dùng trong trận).
import { openLab, dataUrlOf, savePng, IMAGES, FRAMES, OUT_ROOT, PREVIEW } from './artlib.mjs';
import fs from 'node:fs';
import path from 'node:path';

const { browser, page } = await openLab();
const sheetUrl = dataUrlOf(IMAGES + '17.png');
const yasuoUrl = dataUrlOf(IMAGES + '22.png');
const slashUrl = dataUrlOf(IMAGES + '23.png');
const loginUrl = dataUrlOf(IMAGES + '26.png');
const leeBigUrl = dataUrlOf(IMAGES + '31.png');
const leeKneeUrl = dataUrlOf(IMAGES + '28.png');
const leePortraitUrl = dataUrlOf(IMAGES + '33.png');
const mapUrl = dataUrlOf(IMAGES + '19.webp');
const frameUrls = [];
for (let i = 0; i < 12; i++) { frameUrls.push(dataUrlOf(FRAMES + 'f' + String(i).padStart(2, '0') + '.png')); }

const result = await page.evaluate(async (a) => {
    const files = {};      // tên tệp -> data URL
    const info = {};
    const previewRows = {};

    // ---------- tiện ích ----------
    function fixHoles(im) {
        const seen = new Uint8Array(im.w * im.h);
        for (let start = 0; start < im.w * im.h; start++) {
            if (seen[start]) { continue; }
            if (im.data[start * 4 + 3] === 0 || Math.min(im.data[start * 4], im.data[start * 4 + 1], im.data[start * 4 + 2]) < 248) { continue; }
            const comp = [], stack = [start];
            seen[start] = 1;
            while (stack.length) {
                const idx = stack.pop();
                comp.push(idx);
                const x = idx % im.w, y = (idx - x) / im.w;
                const nb = [];
                if (x > 0) nb.push(idx - 1);
                if (x < im.w - 1) nb.push(idx + 1);
                if (y > 0) nb.push(idx - im.w);
                if (y < im.h - 1) nb.push(idx + im.w);
                for (const n of nb) {
                    if (seen[n]) { continue; }
                    if (im.data[n * 4 + 3] !== 0 && Math.min(im.data[n * 4], im.data[n * 4 + 1], im.data[n * 4 + 2]) >= 248) { seen[n] = 1; stack.push(n); }
                }
            }
            if (comp.length >= 3) { for (const i of comp) { im.data[i * 4 + 3] = 0; } }
        }
        return im;
    }
    function isFloorColor(c) {
        const floors = [[206, 235, 218], [225, 244, 187], [241, 244, 188], [214, 235, 178]];
        for (const f of floors) { if (Math.sqrt((c[0] - f[0]) ** 2 + (c[1] - f[1]) ** 2 + (c[2] - f[2]) ** 2) <= 30) { return true; } }
        return false;
    }
    function paste(canvas, im, ox, oy) {
        for (let y = 0; y < im.h; y++) { for (let x = 0; x < im.w; x++) {
            const c = A.get(im, x, y);
            if (c[3] > 0) { A.set(canvas, ox + x, oy + y, c); }
        } }
        return canvas;
    }
    // Ảnh vào khung W x H, căn giữa ngang, sát đáy, cộng độ lệch.
    function onCanvas(im, W, H, dx, dy) {
        const c = A.blank(W, H);
        return paste(c, im, Math.floor((W - im.w) / 2) + (dx || 0), H - im.h + (dy || 0));
    }
    // Dịch các hàng [y0, y1) của ảnh dx, dy.
    function shiftRows(im, dx, dy, y0, y1) { return A.shift(im, dx, dy, y0, y1); }
    const SCALE_NUM = 7, SCALE_DEN = 12;
    function finalize(im) {
        return A.resize(im, im.w * SCALE_NUM / SCALE_DEN, im.h * SCALE_NUM / SCALE_DEN);
    }

    // ---------- Yasuo (lưới 4,09 điểm ảnh, bản vừa trong ảnh 22) ----------
    const yasuoSrc = await A.load(a.yasuo);
    let yasuo = A.recover(yasuoSrc, 396, 336, 196, 336, 4.09, 1.25, 2.25);
    A.keyWhite(yasuo); A.despeckle(yasuo, 2); yasuo = A.trim(yasuo);
    info.yasuo = yasuo.w + 'x' + yasuo.h;

    // Tư thế lao tới (ảnh 23) làm khung đánh/dùng chiêu; vệt chém trăng khuyết làm hiệu ứng.
    const slashSrc = await A.load(a.slash);
    const slashNative = A.recover(slashSrc, 0, 0, slashSrc.w, slashSrc.h, 4.3, 3.9, 4.0);
    const bg = [];
    for (let y = 0; y < slashNative.h; y++) {
        const l = A.get(slashNative, 0, y), r = A.get(slashNative, slashNative.w - 1, y);
        bg.push([(l[0] + r[0]) / 2, (l[1] + r[1]) / 2, (l[2] + r[2]) / 2]);
    }
    function dist(c, b) { return Math.sqrt((c[0] - b[0]) ** 2 + (c[1] - b[1]) ** 2 + (c[2] - b[2]) ** 2); }
    function isSlash(c) { return c[2] >= 220 && c[0] >= 120 && c[1] >= 130 && c[2] - c[0] <= 90; }
    const slashOnly = A.blank(slashNative.w, slashNative.h), figure = A.blank(slashNative.w, slashNative.h);
    for (let y = 0; y < slashNative.h; y++) { for (let x = 0; x < slashNative.w; x++) {
        const c = A.get(slashNative, x, y);
        if (dist(c, bg[y]) < 28) { continue; }
        if (isSlash(c)) { A.set(slashOnly, x, y, [c[0], c[1], c[2], 255]); } else { A.set(figure, x, y, [c[0], c[1], c[2], 255]); }
    } }
    // Phần dày của vệt chém (loại vòng mảnh).
    const thick = A.blank(slashNative.w, slashNative.h);
    for (let y = 1; y < slashNative.h - 1; y++) { for (let x = 1; x < slashNative.w - 1; x++) {
        if (A.get(slashOnly, x, y)[3] === 0) { continue; }
        let n = 0;
        for (let dy = -1; dy <= 1; dy++) { for (let dx = -1; dx <= 1; dx++) { if (A.get(slashOnly, x + dx, y + dy)[3] > 0) { n++; } } }
        if (n >= 6) { A.set(thick, x, y, A.get(slashOnly, x, y)); }
    } }
    const crescent = A.blank(slashNative.w, slashNative.h);
    for (let y = 1; y < slashNative.h - 1; y++) { for (let x = 1; x < slashNative.w - 1; x++) {
        if (A.get(slashOnly, x, y)[3] === 0) { continue; }
        let near = false;
        for (let dy = -1; dy <= 1 && !near; dy++) { for (let dx = -1; dx <= 1; dx++) { if (A.get(thick, x + dx, y + dy)[3] > 0) { near = true; break; } } }
        if (near) { A.set(crescent, x, y, A.get(slashOnly, x, y)); }
    } }
    const crescentTrim = A.trim(crescent);
    info.crescent = crescentTrim.w + 'x' + crescentTrim.h;
    // Đạn Q: thu nhỏ vừa tầm đòn; vệt chém cận chiến lớn hơn một chút. Ngưỡng độ phủ thấp để đầu nhọn mảnh không mất.
    const waveSmall = A.resize(crescentTrim, Math.round(crescentTrim.w * 0.4), Math.round(crescentTrim.h * 0.4), 0.35);
    const waveMelee = A.resize(crescentTrim, Math.round(crescentTrim.w * 0.58), Math.round(crescentTrim.h * 0.58), 0.35);
    files['slash_wave'] = A.toUrl(waveSmall);
    info.wave = waveSmall.w + 'x' + waveSmall.h + ' / ' + waveMelee.w + 'x' + waveMelee.h;

    let dash = A.crop(figure, 8, 30, 70, 62);
    A.despeckle(dash, 2); dash = A.trim(dash);
    info.dash = dash.w + 'x' + dash.h;

    // Khung Yasuo trên khung gốc 60 x 84 rồi thu 7/12 thành 35 x 49.
    const YW = 60, YH = 84;
    // Chân luôn chạm hàng đáy của khung (gốc sprite ở giữa đáy); khung nhảy mới nhấc lên.
    const yBase = onCanvas(yasuo, YW, YH, 0, 0);
    const yasuoFrames = {
        idle_00: yBase,
        idle_01: shiftRows(yBase, 0, 1, 0, 56),
        walk_0: shiftRows(shiftRows(yBase, 0, -1, 0, YH), -2, 0, 72, YH),
        walk_1: shiftRows(yBase, 2, 0, 72, YH),
        attack: onCanvas(dash, YW, YH, 2, 0),
        cast: onCanvas(dash, YW, YH, 2, -16)
    };
    const yasuoOut = [];
    for (const key of Object.keys(yasuoFrames)) {
        const fin = finalize(yasuoFrames[key]);
        yasuoOut.push(fin);
    }
    previewRows.yasuo = A.sheet(yasuoOut, 6, '#7fb6d6', 8);

    // ---------- Tấm bốn nhân vật và video ----------
    const sheetSrc = await A.load(a.sheet);
    const sheetNative = A.recover(sheetSrc, 0, 0, 1472, 448, 4, 0, 0);
    const palette = A.palette(sheetNative, 3);
    const signatures = [[86, 90, 12, 8], [182, 90, 12, 8], [278, 90, 12, 8], [342, 90, 12, 8]];
    function characters(native) {
        const clean = A.crop(native, 0, 0, native.w, native.h);
        A.keyWhite(clean);
        for (const s of signatures) { A.clearRect(clean, s[0], s[1], s[2], s[3]); }
        A.despeckle(clean, 1);
        return clean;
    }
    const boxes = { shen: [24, 0, 54, 96], zed: [96, 12, 100, 84], akali: [216, 0, 68, 96], kennen: [288, 40, 66, 56] };
    const stillClean = characters(sheetNative);
    const portraits = { yasuo: yasuo };
    for (const name of Object.keys(boxes)) { portraits[name] = A.trim(A.crop(stillClean, boxes[name][0], boxes[name][1], boxes[name][2], boxes[name][3])); }

    // Khung video: Zed (12 khung) và vòng xoáy hồng quanh chân Shen.
    const zedRaw = [], swirlRaw = [];
    for (let i = 0; i < a.frames.length; i++) {
        const src = await A.load(a.frames[i]);
        const native = A.recover(src, 0, 0, 1472, 448, 4, 0, 0);
        A.snap(native, palette, 34);
        const clean = characters(native);
        zedRaw.push(fixHoles(A.crop(clean, boxes.zed[0], boxes.zed[1], boxes.zed[2], boxes.zed[3])));
        swirlRaw.push(native);
    }
    let ux0 = 1e9, uy0 = 1e9, ux1 = -1, uy1 = -1;
    for (const f of zedRaw) {
        const b = A.bbox(f);
        if (b) { ux0 = Math.min(ux0, b.x); uy0 = Math.min(uy0, b.y); ux1 = Math.max(ux1, b.x + b.w); uy1 = Math.max(uy1, b.y + b.h); }
    }
    const zedUnionW = ux1 - ux0, zedUnionH = uy1 - uy0;
    info.zedUnion = zedUnionW + 'x' + zedUnionH;
    const zedAligned = zedRaw.map(function (f) { return A.despeckle(A.crop(f, ux0, uy0, zedUnionW, zedUnionH), 1); });
    portraits.zed = A.trim(zedAligned[0]);

    const ZW = 108, ZH = 84;
    const zedBase = zedAligned.map(function (f) { return onCanvas(f, ZW, ZH, 0, 0); });
    const zedOut = [];
    for (let i = 0; i < zedBase.length; i++) {
        const fin = finalize(zedBase[i]);
        zedOut.push(fin);
    }
    const zedExtra = {
        walk_0: shiftRows(zedBase[0], 0, -1, 0, ZH),
        walk_1: shiftRows(zedBase[6], 0, 0, 0, ZH),
        attack: shiftRows(shiftRows(zedBase[3], 4, 1, 0, ZH), 3, 0, 0, 52),
        cast: shiftRows(zedBase[9], 0, -6, 0, ZH)
    };
    for (const key of Object.keys(zedExtra)) {
        const fin = finalize(zedExtra[key]);
        zedOut.push(fin);
    }
    previewRows.zed = A.sheet(zedOut, 3, '#7fb6d6', 6);

    // Chân dung giữ nguyên cỡ gốc.
    for (const name of Object.keys(portraits)) { files['portrait_' + name] = A.toUrl(portraits[name]); }
    previewRows.portraits = A.sheet([portraits.yasuo, portraits.zed, portraits.shen, portraits.akali, portraits.kennen], 3, '#7fb6d6', 8);

    // ---------- Lee Sin: ảnh 31 (bản cổ điển, lưới 5), ảnh 28 (tư thế gối làm khung chiêu), ảnh 33 (chân dung, lưới 3,48) ----------
    function bgKey(im) {
        const key = A.get(im, 0, 0);
        const w2 = im.w, h2 = im.h, seen2 = new Uint8Array(w2 * h2), stack2 = [];
        for (let x = 0; x < w2; x++) { stack2.push(x); stack2.push((h2 - 1) * w2 + x); }
        for (let y = 0; y < h2; y++) { stack2.push(y * w2); stack2.push(y * w2 + w2 - 1); }
        function same(c) { return Math.abs(c[0] - key[0]) + Math.abs(c[1] - key[1]) + Math.abs(c[2] - key[2]) <= 24; }
        while (stack2.length) {
            const idx = stack2.pop();
            if (seen2[idx]) { continue; }
            const x = idx % w2, y = (idx - x) / w2;
            const c = A.get(im, x, y);
            if (c[3] !== 0 && !same(c)) { continue; }
            seen2[idx] = 1;
            if (x > 0) stack2.push(idx - 1);
            if (x < w2 - 1) stack2.push(idx + 1);
            if (y > 0) stack2.push(idx - w2);
            if (y < h2 - 1) stack2.push(idx + w2);
        }
        for (let i = 0; i < w2 * h2; i++) { if (seen2[i]) { im.data[i * 4 + 3] = 0; } }
        return im;
    }
    const leeSrc = await A.load(a.leeBig);
    let lee = A.recover(leeSrc, 30, 80, 180, 300, 5.0, 4.0, 3.5);
    bgKey(lee); A.despeckle(lee, 1); lee = A.trim(lee);
    const kneeSrc = await A.load(a.leeKnee);
    let knee = A.recover(kneeSrc, 200, 140, 240, 420, 6.4, 4.25, 0.25);
    bgKey(knee);
    // Bỏ các nét bóng nâu dưới chân (hàng đáy), rồi viền đen một điểm ảnh như bản cổ điển.
    for (let y = knee.h - 5; y < knee.h; y++) { for (let x = 0; x < knee.w; x++) {
        const c = A.get(knee, x, y);
        if (c[3] > 0 && c[0] < 175 && c[1] < 125 && c[2] < 115) { A.set(knee, x, y, [0, 0, 0, 0]); }
    } }
    A.despeckle(knee, 1); knee = A.trim(knee);
    knee = A.outline(knee, [24, 20, 32]);
    info.lee = lee.w + 'x' + lee.h; info.knee = knee.w + 'x' + knee.h;
    // Khung 40 x 65, chân chạm hàng đáy; thu 4/5 thành 32 x 52. Khung chiêu là tư thế đá gối.
    const LW = 40, LH = 65;
    const leeBase = onCanvas(lee, LW, LH, 0, 0);
    const leeFrames = {
        idle_00: leeBase,
        idle_01: shiftRows(leeBase, 0, 1, 0, 44),
        walk_0: shiftRows(shiftRows(leeBase, 0, -1, 0, LH), -2, 0, 54, LH),
        walk_1: shiftRows(leeBase, 2, 0, 54, LH),
        attack: shiftRows(shiftRows(leeBase, 3, 1, 0, LH), 2, 0, 0, 40),
        cast: onCanvas(knee, LW, LH, 0, 0)
    };
    const leeOut = [];
    for (const key of Object.keys(leeFrames)) {
        const fin = A.resize(leeFrames[key], 32, 52, 0.5);
        files['leesin_' + key] = A.toUrl(fin);
        leeOut.push(fin);
    }
    previewRows.leesin = A.sheet(leeOut, 6, '#7fb6d6', 8);
    const portraitSrc = await A.load(a.leePortrait);
    const leePortrait = A.recover(portraitSrc, 0, 0, 348, 347, 3.48, 3.25, 2.25);
    files['portrait_leesin'] = A.toUrl(leePortrait);
    info.leePortrait = leePortrait.w + 'x' + leePortrait.h;

    // ---------- Vòng xoáy hồng (chân Shen) ----------
    function hsv(c) {
        const r = c[0] / 255, g = c[1] / 255, b = c[2] / 255;
        const mx = Math.max(r, g, b), mn = Math.min(r, g, b), d = mx - mn;
        let h = 0;
        if (d > 0) {
            if (mx === r) { h = ((g - b) / d) % 6; } else if (mx === g) { h = (b - r) / d + 2; } else { h = (r - g) / d + 4; }
            h *= 60; if (h < 0) { h += 360; }
        }
        return [h, mx === 0 ? 0 : d / mx, mx];
    }
    const swirlFrames = [];
    for (const native of swirlRaw) {
        const region = A.crop(native, 20, 62, 62, 36);
        const mask = A.blank(region.w, region.h);
        for (let y = 0; y < region.h; y++) { for (let x = 0; x < region.w; x++) {
            const c = A.get(region, x, y);
            if (c[3] === 0) { continue; }
            const v = hsv(c);
            if (v[0] >= 300 && v[0] <= 355 && v[1] >= 0.18 && v[2] >= 0.55) { A.set(mask, x, y, [c[0], c[1], c[2], 255]); }
        } }
        swirlFrames.push(mask);
    }
    let sx0 = 1e9, sy0 = 1e9, sx1 = -1, sy1 = -1;
    for (const f of swirlFrames) {
        const b = A.bbox(f);
        if (b) { sx0 = Math.min(sx0, b.x); sy0 = Math.min(sy0, b.y); sx1 = Math.max(sx1, b.x + b.w); sy1 = Math.max(sy1, b.y + b.h); }
    }
    info.swirl = (sx1 - sx0) + 'x' + (sy1 - sy0);
    const swirlOut = [];
    for (let i = 0; i < swirlFrames.length; i++) {
        const cropped = A.crop(swirlFrames[i], sx0, sy0, sx1 - sx0, sy1 - sy0);
        // Thu 7/12 như các tướng; nét mảnh một điểm nên dùng ngưỡng độ phủ thấp.
        const scaled = A.resize(cropped, Math.round(cropped.w * 7 / 12), Math.round(cropped.h * 7 / 12), 0.3);
        files['swirl_' + String(i).padStart(2, '0')] = A.toUrl(scaled);
        swirlOut.push(scaled);
    }
    previewRows.swirl = A.sheet(swirlOut, 4, '#35405a', 6);

    // ---------- Ảnh đăng nhập và minimap ----------
    const loginSrc = await A.load(a.login);
    files['login_bg'] = A.toUrl(loginSrc);
    const mapSrc = await A.load(a.map);
    // Bản đồ nhỏ: bỏ dải đáy có logo trong tranh (1200 x 560).
    files['minimap'] = A.toUrl(A.crop(mapSrc, 0, 0, 1200, 560));
    info.login = loginSrc.w + 'x' + loginSrc.h;
    info.map = mapSrc.w + 'x' + mapSrc.h;

    // ---------- Vật cảnh cắt từ bản đồ ----------
    const jobs = [
        { name: 'tower_blue', box: [164, 398, 58, 92], erase: [[0, 0, 58, 2]], tol: 40 },
        { name: 'tower_red', box: [866, 64, 56, 92], erase: [[0, 0, 56, 7], [44, 80, 12, 12], [46, 38, 10, 30]], tol: 40 },
    ];
    const objectOut = [];
    const trimmedByName = {};
    for (const job of jobs) {
        const im = A.crop(mapSrc, job.box[0], job.box[1], job.box[2], job.box[3]);
        const clusters = new Map();
        function addEdge(x, y) {
            const c = A.get(im, x, y);
            const k = (c[0] >> 3) + ',' + (c[1] >> 3) + ',' + (c[2] >> 3);
            const e = clusters.get(k) || { n: 0, r: 0, g: 0, b: 0 };
            e.n++; e.r += c[0]; e.g += c[1]; e.b += c[2];
            clusters.set(k, e);
        }
        for (let x = 0; x < im.w; x++) { addEdge(x, 0); addEdge(x, im.h - 1); }
        for (let y = 0; y < im.h; y++) { addEdge(0, y); addEdge(im.w - 1, y); }
        const floor = [...clusters.values()].sort(function (p, q) { return q.n - p.n; }).slice(0, 3).map(function (e) { return [e.r / e.n, e.g / e.n, e.b / e.n]; });
        function isFloor(c, tol) { for (const f of floor) { if (dist(c, f) <= tol) { return true; } } return false; }
        const w = im.w, h = im.h;
        const seen = new Uint8Array(w * h);
        const stack = [];
        for (let x = 0; x < w; x++) { stack.push(x); stack.push((h - 1) * w + x); }
        for (let y = 0; y < h; y++) { stack.push(y * w); stack.push(y * w + w - 1); }
        while (stack.length) {
            const idx = stack.pop();
            if (seen[idx]) { continue; }
            const x = idx % w, y = (idx - x) / w;
            if (!isFloor(A.get(im, x, y), job.tol)) { continue; }
            seen[idx] = 1;
            if (x > 0) stack.push(idx - 1);
            if (x < w - 1) stack.push(idx + 1);
            if (y > 0) stack.push(idx - w);
            if (y < h - 1) stack.push(idx + w);
        }
        for (let i = 0; i < w * h; i++) { if (seen[i]) { im.data[i * 4 + 3] = 0; } }
        // Điểm nền kẹt bên trong (khe giữa các phần của vật) cũng xóa, dung sai chặt hơn.
        for (let i = 0; i < w * h; i++) { if (im.data[i * 4 + 3] !== 0 && isFloor([im.data[i * 4], im.data[i * 4 + 1], im.data[i * 4 + 2]], 24)) { im.data[i * 4 + 3] = 0; } }
        for (const r of job.erase) { A.clearRect(im, r[0], r[1], r[2], r[3]); }
        const label = new Int32Array(w * h);
        let best = 0, bestSize = 0, next = 1;
        for (let start = 0; start < w * h; start++) {
            if (label[start] || im.data[start * 4 + 3] === 0) { continue; }
            const st = [start]; label[start] = next; let size = 0;
            while (st.length) {
                const idx = st.pop(); size++;
                const x = idx % w, y = (idx - x) / w;
                for (let dy = -1; dy <= 1; dy++) { for (let dx = -1; dx <= 1; dx++) {
                    const nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) { continue; }
                    const n = ny * w + nx;
                    if (!label[n] && im.data[n * 4 + 3] !== 0) { label[n] = next; st.push(n); }
                } }
            }
            if (size > bestSize) { bestSize = size; best = next; }
            next++;
        }
        for (let i = 0; i < w * h; i++) { if (label[i] !== best) { im.data[i * 4 + 3] = 0; } }
        const trimmed = A.trim(im);
        files[job.name] = A.toUrl(trimmed);
        info[job.name] = trimmed.w + 'x' + trimmed.h;
        objectOut.push(trimmed);
        trimmedByName[job.name] = trimmed;
    }
    previewRows.objects = A.sheet(objectOut, 5, '#ff00ff', 10);

    return { files: files, info: info, previews: previewRows };
}, { yasuo: yasuoUrl, sheet: sheetUrl, slash: slashUrl, login: loginUrl, map: mapUrl, frames: frameUrls, leeBig: leeBigUrl, leeKnee: leeKneeUrl, leePortrait: leePortraitUrl });

console.log(JSON.stringify(result.info, null, 1));
fs.mkdirSync(OUT_ROOT, { recursive: true });
fs.mkdirSync(PREVIEW, { recursive: true });
for (const name of Object.keys(result.files)) {
    const bytes = Buffer.from(result.files[name].split(',')[1], 'base64');
    fs.writeFileSync(path.join(OUT_ROOT, name + '.bytes'), bytes);
}
for (const name of Object.keys(result.previews)) { savePng(result.previews[name], PREVIEW + 'build-' + name + '.png'); }
console.log('đã ghi ' + Object.keys(result.files).length + ' tệp vào ' + OUT_ROOT);
await browser.close();
