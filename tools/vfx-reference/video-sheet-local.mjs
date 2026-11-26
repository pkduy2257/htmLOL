// Ghép tờ ảnh nhiều khung hình của một video lưu trên máy (không cần ffmpeg): Chrome không giao diện mở trang HTML cục bộ chứa thẻ video trỏ
// tới tệp file://, tua tới từng thời điểm, vẽ lên canvas rồi chụp phần tử canvas thành PNG. Video nhiều gigabyte vẫn đọc được vì Chrome chỉ tải đoạn cần.
//   node tools/vfx-reference/video-sheet-local.mjs <tệp video> <png ra> [--frames 12] [--cols 4] [--cell 480x270] [--from 0] [--to 0] [--times 1,5,9]
//   --info chỉ in độ dài và kích thước video, không dựng ảnh.
import { chromium } from 'file:///D:/github-code/game%20test/tools/smoke/node_modules/playwright-core/index.mjs';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

function arg(name, fallback) {
    const index = process.argv.indexOf(name);
    if (index >= 0 && index + 1 < process.argv.length) {
        return process.argv[index + 1];
    }
    return fallback;
}

const input = path.resolve(process.argv[2]);
const out = process.argv[3];
const infoOnly = process.argv.includes('--info');
const frames = Number(arg('--frames', '12'));
const cols = Number(arg('--cols', '4'));
const cell = arg('--cell', '480x270').split('x').map(Number);
const from = Number(arg('--from', '0'));
const to = Number(arg('--to', '0'));
const explicitTimes = arg('--times', '');
const chromePath = arg('--chrome', 'C:/Program Files/Google/Chrome/Application/chrome.exe');

const pageFile = path.join(os.tmpdir(), 'video-sheet-local-' + process.pid + '.html');
fs.writeFileSync(pageFile, '<!doctype html><body style="margin:0;background:#000"><canvas id="c"></canvas><video id="v" muted preload="metadata" style="position:absolute;left:-9999px"></video></body>');

const browser = await chromium.launch({ headless: true, executablePath: chromePath, args: ['--allow-file-access-from-files', '--autoplay-policy=no-user-gesture-required'] });
const rows = Math.ceil(frames / cols);
const page = await browser.newPage({ viewport: { width: Math.max(200, cols * cell[0]), height: Math.max(200, rows * cell[1]) } });
await page.goto(pathToFileURL(pageFile).href);

const info = await page.evaluate(async function (a) {
    const v = document.getElementById('v');
    v.src = a.url;
    await new Promise(function (res, rej) {
        v.addEventListener('loadedmetadata', res, { once: true });
        v.addEventListener('error', function () { rej(new Error('không mở được video: ' + (v.error ? v.error.message : ''))); }, { once: true });
    });
    return { duration: v.duration, width: v.videoWidth, height: v.videoHeight };
}, { url: pathToFileURL(input).href });
console.log(JSON.stringify(info));

if (!infoOnly) {
    const times = [];
    if (explicitTimes !== '') {
        for (const text of explicitTimes.split(',')) {
            times.push(Number(text));
        }
    } else {
        const end = to > 0 ? to : info.duration - 0.5;
        for (let i = 0; i < frames; i++) {
            times.push(from + (end - from) * i / Math.max(1, frames - 1));
        }
    }
    const count = times.length;
    const rowCount = Math.ceil(count / cols);
    await page.setViewportSize({ width: cols * cell[0], height: rowCount * cell[1] });
    await page.evaluate(async function (a) {
        const v = document.getElementById('v');
        const c = document.getElementById('c');
        c.width = a.cols * a.cell[0];
        c.height = Math.ceil(a.times.length / a.cols) * a.cell[1];
        const g = c.getContext('2d');
        for (let i = 0; i < a.times.length; i++) {
            await new Promise(function (res) {
                const h = function () { v.removeEventListener('seeked', h); res(); };
                v.addEventListener('seeked', h);
                v.currentTime = a.times[i];
            });
            await new Promise(function (r) { setTimeout(r, 250); });
            const x = (i % a.cols) * a.cell[0];
            const y = Math.floor(i / a.cols) * a.cell[1];
            g.drawImage(v, x, y, a.cell[0], a.cell[1]);
            g.fillStyle = '#ff0';
            g.font = 'bold 15px sans-serif';
            g.fillText(a.times[i].toFixed(1) + 's', x + 6, y + 18);
        }
    }, { cols: cols, cell: cell, times: times });
    await page.locator('#c').screenshot({ path: out });
    console.log('đã ghi', out, times.map(function (t) { return Number(t.toFixed(1)); }).join(' '));
}
await browser.close();
fs.unlinkSync(pageFile);
