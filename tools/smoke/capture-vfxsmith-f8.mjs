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
const outDir = arg('--out', '../../artifacts/review/VFXSMITH-F8');
const timeoutMs = Number(arg('--timeout', '180000'));
const runId = Date.now().toString(36).slice(-6);

fs.mkdirSync(outDir, { recursive: true });

const browser = await chromium.launch({
    headless: true,
    args: ['--use-gl=angle', '--use-angle=d3d11', '--enable-webgl', '--ignore-gpu-blocklist', '--enable-gpu-rasterization', '--disable-frame-rate-limit', '--disable-gpu-vsync', '--autoplay-policy=no-user-gesture-required']
});
const errors = [];

async function waitFor(page, description, source) {
    const deadline = Date.now() + timeoutMs;
    const predicate = new Function('s', 'return ' + source + ';');
    while (Date.now() < deadline) {
        const state = await page.evaluate('window.__moba || null');
        if (state && predicate(state)) {
            return state;
        }
        await page.waitForTimeout(100);
    }
    throw new Error('Timeout waiting for: ' + description);
}

async function send(page, method, value) {
    await page.evaluate((a) => { window.__mobaTest.send(a[0], a[1]); }, [method, value]);
}

async function snap(page, name) {
    const dest = path.join(outDir, name + '.png');
    await page.screenshot({ path: dest });
    console.log('Captured:', dest);
}

async function enterPractice(page, champCode) {
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room ' + champCode, "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', champCode);
    await page.waitForTimeout(300);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game ' + champCode, "s.screen === 'in-game' && s.myUnitId > 0");
    await page.waitForTimeout(350);
    for (let i = 0; i < 5; i++) {
        await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
        await page.waitForTimeout(55);
    }
    for (const slot of ['Q', 'W', 'E', 'R']) {
        await send(page, 'TestLevelUp', slot);
        await page.waitForTimeout(55);
    }
    await send(page, 'TestMove', JSON.stringify({ x: 6920, y: 0 }));
    await waitFor(page, 'mid', "s.myX >= 6800");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(400);
}

async function readPerf(page) {
    return await page.evaluate(() => {
        if (window.__mobaPerf) {
            try { return typeof window.__mobaPerf === 'string' ? JSON.parse(window.__mobaPerf) : window.__mobaPerf; } catch (_) {}
        }
        return null;
    });
}

// Lấy mẫu số liệu telemetry (FPS, GPU ms, SetPass, draw call) trong cửa sổ ngắn rồi lấy trung bình và đỉnh.
async function samplePerf(page, count) {
    const samples = [];
    for (let i = 0; i < count; i++) {
        await page.waitForTimeout(300);
        const p = await readPerf(page);
        if (p) { samples.push(p); }
    }
    const avg = (key) => samples.length ? samples.reduce((a, b) => a + Number(b[key] || 0), 0) / samples.length : null;
    const max = (key) => samples.length ? Math.max(...samples.map((x) => Number(x[key] || 0))) : null;
    return {
        samples: samples.length,
        fps: avg('fps'), avgFps: avg('avgFps'), onePctLowFps: avg('onePctLowFps'),
        gpuMs: avg('gpuMs'), gpuMsMax: max('gpuMs'), render3dMs: avg('render3dMs'),
        setPass: avg('setPass'), setPassMax: max('setPass'), drawCalls: avg('drawCalls'),
        usingWebGlTimerQuery: samples.length ? samples[samples.length - 1].usingWebGlTimerQuery : null
    };
}

// Bắn một loạt ảnh sau nhát cast để chọn được khung impact (vết rạch bung sắc nhất ngay lúc chạm mục tiêu).
async function castAndBurst(page, slot, tag, delays) {
    await send(page, 'TestCastAtEnemy', slot);
    let last = 0;
    for (const d of delays) {
        await page.waitForTimeout(Math.max(0, d - last));
        last = d;
        await snap(page, tag + '-t' + d);
    }
}

const perfResults = {};

async function pair(page, champ, slot, tag, delays) {
    await enterPractice(page, champ);
    if (champ === 'ZED') {
        await send(page, 'TestMove', JSON.stringify({ x: 6680, y: 0 }));
        await waitFor(page, 'zed range', "s.myX <= 6780");
        await page.waitForTimeout(200);
    }
    // F8 OFF (mặc định): pipeline Riot 3D
    perfResults[tag + '-f8-off'] = await samplePerf(page, 10);
    await castAndBurst(page, slot, tag + '-f8-off', delays);
    await page.waitForTimeout(6000);
    // F8 ON: pixel 2.5D + VfxSmith
    await page.mouse.move(640, 360);
    await page.keyboard.press('F8');
    await page.waitForTimeout(500);
    perfResults[tag + '-f8-on'] = await samplePerf(page, 10);
    await castAndBurst(page, slot, tag + '-f8-on', delays);
    await page.keyboard.press('F8');
    await page.waitForTimeout(200);
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'lobby again', "s.screen === 'lobby'");
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => errors.push(e.message));
    page.on('console', (m) => { const t = m.text(); if (t.includes('[VfxSmith]')) { console.log('CONSOLE:', t); } });
    await page.goto(baseUrl + '/?test=1&v=' + Date.now(), { waitUntil: 'load', timeout: timeoutMs });
    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'vfxs_' + runId, password: 'pass_vfxs_' + runId, inviteCode: invite }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    await pair(page, 'YASUO', 'Q', 'yasuo-q', [120, 180, 240, 300, 380]);
    await pair(page, 'ZED', 'E', 'zed-e', [120, 200, 280, 360]);

    fs.writeFileSync(path.join(outDir, 'perf.json'), JSON.stringify(perfResults, null, 2));
    console.log('PERF:', JSON.stringify(perfResults));
    if (errors.length > 0) {
        console.error('Page errors:', errors);
    } else {
        ok = true;
        console.log('VFXSMITH_F8_CAPTURE_OK');
    }
} finally {
    await browser.close();
}
process.exit(ok ? 0 : 1);
