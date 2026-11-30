import { chromium } from 'playwright-core';
import fs from 'node:fs';
import path from 'node:path';

function arg(name, fallback) {
    const index = process.argv.indexOf(name);
    if (index >= 0 && index + 1 < process.argv.length) {
        return process.argv[index + 1];
    }
    return fallback;
}

const baseUrl = arg('--url', 'http://localhost:8080');
const invite = arg('--invite', 'MOBA-LOCAL-DEV');
const outDir = arg('--out', '../../artifacts/review/PHASE3-ENV');
const timeoutMs = Number(arg('--timeout', '180000'));
const runId = Date.now().toString(36).slice(-6);
fs.mkdirSync(outDir, { recursive: true });

const browser = await chromium.launch({
    headless: true,
    args: ['--use-gl=angle', '--use-angle=d3d11', '--enable-webgl', '--ignore-gpu-blocklist', '--enable-gpu-rasterization',
        '--disable-frame-rate-limit', '--disable-gpu-vsync', '--autoplay-policy=no-user-gesture-required']
});
const errors = [];
const consoleIssues = [];
const httpErrors = [];
let soundLengthWarningCount = 0;

async function waitFor(page, description, source) {
    const deadline = Date.now() + timeoutMs;
    const predicate = new Function('s', 'return ' + source + ';');
    while (Date.now() < deadline) {
        const state = await page.evaluate('window.__moba || null');
        if (state && predicate(state)) { return state; }
        await page.waitForTimeout(100);
    }
    throw new Error('Timeout waiting for: ' + description);
}
async function send(page, method, value) {
    await page.evaluate((a) => { window.__mobaTest.send(a[0], a[1]); }, [method, value]);
}
async function snap(page, name) {
    await page.screenshot({ path: path.join(outDir, name + '.png') });
    await page.screenshot({ path: path.join(outDir, name + '-crop.png'), clip: { x: 440, y: 120, width: 400, height: 300 } });
    console.log('Captured:', name);
}
async function readPerf(page) {
    return await page.evaluate(() => {
        if (window.__mobaPerf) {
            try { return typeof window.__mobaPerf === 'string' ? JSON.parse(window.__mobaPerf) : window.__mobaPerf; } catch (_) {}
        }
        return null;
    });
}
async function samplePerf(page, count) {
    const samples = [];
    for (let i = 0; i < count; i++) {
        await page.waitForTimeout(300);
        const p = await readPerf(page);
        if (p) { samples.push(p); }
    }
    const avg = (k) => samples.length ? samples.reduce((a, b) => a + Number(b[k] || 0), 0) / samples.length : null;
    const max = (k) => samples.length ? Math.max(...samples.map((x) => Number(x[k] || 0))) : null;
    const last = samples.length ? samples[samples.length - 1] : {};
    return { samples: samples.length, fps: avg('fps'), avgFps: avg('avgFps'), onePctLowFps: avg('onePctLowFps'),
        gpuMs: avg('gpuMs'), gpuMsMax: max('gpuMs'), setPass: avg('setPass'), setPassMax: max('setPass'),
        govScale: last.govScale, vfxCulled: last.vfxCulled, vfxThrottled: last.vfxThrottled, usingWebGlTimerQuery: last.usingWebGlTimerQuery };
}
async function enterPractice(page, champ) {
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', champ);
    await page.waitForTimeout(300);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game', "s.screen === 'in-game' && s.myUnitId > 0");
    await page.waitForTimeout(350);
    for (let i = 0; i < 5; i++) { await send(page, 'TestPracticeCommand', 'PracticeLevelUp'); await page.waitForTimeout(55); }
    for (const slot of ['Q', 'W', 'E', 'R']) { await send(page, 'TestLevelUp', slot); await page.waitForTimeout(55); }
    await send(page, 'TestMove', JSON.stringify({ x: 6920, y: 0 }));
    await waitFor(page, 'mid', "s.myX >= 6800");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(400);
}
const frameTimings = [];
async function cast(page, slot, tag, delays) {
    await send(page, 'TestCastAtEnemy', slot);
    const t0 = Date.now();
    for (const d of delays) {
        // Mốc d tính từ lúc gửi lệnh, bù thời gian chụp ảnh trước đó để khung không trôi muộn
        const wait = d - (Date.now() - t0);
        if (wait > 0) { await page.waitForTimeout(wait); }
        const startMs = Date.now() - t0;
        await snap(page, tag + '-t' + d);
        frameTimings.push({ tag: tag, nominalMs: d, actualStartMs: startMs, actualEndMs: Date.now() - t0 });
    }
}
async function leave(page) {
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'lobby', "s.screen === 'lobby'");
}

const perf = {};
let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => errors.push(e.message));
    page.on('response', (r) => { if (r.status() >= 400) { httpErrors.push(r.status() + ' ' + r.request().method() + ' ' + r.url().slice(0, 160)); } });
    page.on('requestfailed', (r) => { httpErrors.push('FAILED ' + r.method() + ' ' + r.url().slice(0, 160) + ' ' + (r.failure() ? r.failure().errorText : '')); });
    page.on('console', (m) => {
        const t = m.text();
        if (t.includes('[EnvVfx]')) { console.log('CONSOLE:', t); }
        if (t.includes('Trying to get length of sound')) { soundLengthWarningCount++; }
        if (m.type() === 'error' || (m.type() === 'warning' && /Thiáº¿u Ă¢m thanh|\[VfxSmith\]|VFX|Audio/i.test(t))) { consoleIssues.push(m.type() + ': ' + t.slice(0, 200)); }
    });
    await page.goto(baseUrl + '/?test=1&v=' + Date.now(), { waitUntil: 'load', timeout: timeoutMs });
    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'p3_' + runId, password: 'pass_p3_' + runId, inviteCode: invite }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // ---- Yasuo: Q1 -> Q2 (hai cá»™ng dá»“n, Q3 Ready) -> Q3 -> W
    await enterPractice(page, 'YASUO');
    perf['yasuo-idle'] = await samplePerf(page, 6);
    await cast(page, 'Q', 'yasuo-1-q1-dust', [60, 120, 200, 320]);
    await page.waitForTimeout(3500);
    await cast(page, 'Q', 'yasuo-2-q2-dust-q3ready', [90, 200, 420]);
    await page.waitForTimeout(3500);
    await cast(page, 'Q', 'yasuo-3-q3-tornado', [150, 350, 600]);
    perf['yasuo-q3-combat'] = await samplePerf(page, 6);
    await page.waitForTimeout(3000);
    await cast(page, 'W', 'yasuo-4-w-wall-base', [120, 300, 600]);
    await leave(page);

    // ---- Zed: W (vá»‡t má»±c phĂ¢n thĂ¢n) -> Q (báº£n thá»ƒ + phĂ¢n thĂ¢n) -> E
    await enterPractice(page, 'ZED');
    await send(page, 'TestMove', JSON.stringify({ x: 6680, y: 0 }));
    await waitFor(page, 'zed range', "s.myX <= 6780");
    await page.waitForTimeout(200);
    await cast(page, 'W', 'zed-1-w-ink-stain', [120, 260, 450]);
    await page.waitForTimeout(600);
    await cast(page, 'Q', 'zed-2-q-clone-resonance', [150, 300, 500]);
    perf['zed-combat'] = await samplePerf(page, 6);
    await page.waitForTimeout(4000);
    await cast(page, 'E', 'zed-3-e-ground-scratch', [60, 140, 220, 320]);
    await leave(page);

    // ---- Lee Sin: Q1 (mark pulse) -> Q2 (landing) -> E
    await enterPractice(page, 'LEE_SIN');
    await cast(page, 'Q', 'leesin-1-q1-mark-pulse', [350, 650, 950]);
    await page.waitForTimeout(500);
    await cast(page, 'Q', 'leesin-2-q2-land-wave', [250, 400, 650]);
    perf['leesin-combat'] = await samplePerf(page, 6);
    await page.waitForTimeout(4000);
    await cast(page, 'E', 'leesin-3-e-quake', [60, 140, 220, 320]);
    await leave(page);

    fs.writeFileSync(path.join(outDir, 'perf.json'), JSON.stringify({ perf, soundLengthWarningCount, consoleIssues, httpErrors, pageErrors: errors, frameTimings }, null, 2));
    console.log('PERF:', JSON.stringify(perf));
    console.log('soundLengthWarningCount=', soundLengthWarningCount, 'consoleIssues=', consoleIssues.length, 'pageErrors=', errors.length);
    for (const h of httpErrors.slice(0, 15)) { console.log('HTTP:', h); }
    for (const c of consoleIssues.slice(0, 15)) { console.log('ISSUE:', c); }
    ok = errors.length === 0;
    if (ok) { console.log('PHASE3_CAPTURE_OK'); }
} finally {
    await browser.close();
}
process.exit(ok ? 0 : 1);

