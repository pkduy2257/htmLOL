// Lưu từng khung hình đầy độ phân giải của một video (địa chỉ https hoặc tệp trên máy) thành PNG, để cắt nhân vật làm sprite hoặc đo hiệu ứng.
//   node tools/vfx-reference/video-frames.mjs <địa chỉ hoặc đường dẫn video> <thư mục ra> --times 1.0,2.5,4 [--prefix yasuoQ]
// Canvas vẽ video đúng kích thước gốc rồi chụp phần tử canvas, nên không vướng giới hạn đọc ngược điểm ảnh của video khác nguồn.
import { chromium } from 'file:///D:/github-code/game%20test/tools/smoke/node_modules/playwright-core/index.mjs';
import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';
import os from 'node:os';

function arg(name, fallback) {
    const index = process.argv.indexOf(name);
    if (index >= 0 && index + 1 < process.argv.length) {
        return process.argv[index + 1];
    }
    return fallback;
}

const input = process.argv[2];
const outDir = process.argv[3];
const times = arg('--times', '0').split(',').map(Number);
const prefix = arg('--prefix', 'frame');
fs.mkdirSync(outDir, { recursive: true });

let url = input;
if (!/^https?:/i.test(input)) {
    url = pathToFileURL(path.resolve(input)).href;
}
const pageFile = path.join(os.tmpdir(), 'video-frames-' + process.pid + '.html');
fs.writeFileSync(pageFile, '<!doctype html><body style="margin:0;background:#000"><canvas id="c"></canvas><video id="v" muted preload="auto" style="position:absolute;left:-9999px"></video></body>');

const browser = await chromium.launch({
    headless: true,
    executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe',
    args: ['--allow-file-access-from-files', '--autoplay-policy=no-user-gesture-required']
});
const page = await browser.newPage({ viewport: { width: 1920, height: 1080 } });
await page.goto(pathToFileURL(pageFile).href);
const info = await page.evaluate(async function (address) {
    const v = document.getElementById('v');
    v.src = address;
    await new Promise(function (res, rej) {
        v.addEventListener('loadeddata', res, { once: true });
        v.addEventListener('error', function () { rej(new Error('không mở được video')); }, { once: true });
    });
    const c = document.getElementById('c');
    c.width = v.videoWidth;
    c.height = v.videoHeight;
    return { width: v.videoWidth, height: v.videoHeight, duration: v.duration };
}, url);
await page.setViewportSize({ width: info.width, height: info.height });
for (const time of times) {
    await page.evaluate(async function (t) {
        const v = document.getElementById('v');
        const c = document.getElementById('c');
        await new Promise(function (res) {
            const h = function () { v.removeEventListener('seeked', h); res(); };
            v.addEventListener('seeked', h);
            v.currentTime = t;
        });
        await new Promise(function (r) { setTimeout(r, 300); });
        c.getContext('2d').drawImage(v, 0, 0, c.width, c.height);
    }, time);
    const file = path.join(outDir, prefix + '_' + time.toFixed(2).replace('.', '_') + '.png');
    await page.locator('#c').screenshot({ path: file });
}
console.log(JSON.stringify(info), times.length + ' khung');
await browser.close();
fs.unlinkSync(pageFile);
