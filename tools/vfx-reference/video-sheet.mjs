// Ghép tờ ảnh nhiều khung hình của một video kỹ năng (Chrome không giao diện, không lưu video xuống đĩa; chỉ lưu ảnh chụp).
//   node video-sheet.mjs <url> <png ra> [--frames 9] [--cols 3] [--crop x,y,w,h] [--cell 400x303] [--from 0.1] [--to 0]
import { chromium } from 'file:///D:/github-code/game%20test/tools/smoke/node_modules/playwright-core/index.mjs';

function arg(name, fallback) {
    const index = process.argv.indexOf(name);
    if (index >= 0 && index + 1 < process.argv.length) {
        return process.argv[index + 1];
    }
    return fallback;
}

const url = process.argv[2];
const out = process.argv[3];
const frames = Number(arg('--frames', '9'));
const cols = Number(arg('--cols', '3'));
const crop = arg('--crop', '200,60,660,500').split(',').map(Number);
const cell = arg('--cell', '400x303').split('x').map(Number);
const from = Number(arg('--from', '0.1'));
const to = Number(arg('--to', '0'));

const browser = await chromium.launch({ headless: true, executablePath: 'C:/Program Files/Google/Chrome/Application/chrome.exe' });
const page = await browser.newPage({ viewport: { width: cols * cell[0], height: Math.ceil(frames / cols) * cell[1] } });
await page.setContent('<body style="margin:0;background:#000"><canvas id="c"></canvas><video id="v" muted preload="auto" style="position:absolute;left:-9999px"></video></body>');
const info = await page.evaluate(async function (a) {
    const v = document.getElementById('v');
    v.src = a.url;
    await new Promise(function (res, rej) {
        v.addEventListener('loadeddata', res, { once: true });
        v.addEventListener('error', function () { rej(new Error('không tải được video')); }, { once: true });
    });
    const end = a.to > 0 ? a.to : v.duration - 0.1;
    const times = [];
    for (let i = 0; i < a.frames; i++) {
        times.push(a.from + (end - a.from) * i / Math.max(1, a.frames - 1));
    }
    const rows = Math.ceil(a.frames / a.cols);
    const c = document.getElementById('c');
    c.width = a.cols * a.cell[0];
    c.height = rows * a.cell[1];
    const g = c.getContext('2d');
    for (let i = 0; i < times.length; i++) {
        await new Promise(function (res) {
            const h = function () { v.removeEventListener('seeked', h); res(); };
            v.addEventListener('seeked', h);
            v.currentTime = times[i];
        });
        await new Promise(function (r) { setTimeout(r, 160); });
        const x = (i % a.cols) * a.cell[0];
        const y = Math.floor(i / a.cols) * a.cell[1];
        g.drawImage(v, a.crop[0], a.crop[1], a.crop[2], a.crop[3], x, y, a.cell[0], a.cell[1]);
        g.fillStyle = '#ff0';
        g.font = 'bold 15px sans-serif';
        g.fillText(times[i].toFixed(2) + 's', x + 6, y + 18);
    }
    return { duration: v.duration, width: v.videoWidth, height: v.videoHeight, times: times.map(function (t) { return Number(t.toFixed(2)); }) };
}, { url: url, frames: frames, cols: cols, crop: crop, cell: cell, from: from, to: to });
await page.locator('#c').screenshot({ path: out });
console.log(JSON.stringify(info));
await browser.close();
