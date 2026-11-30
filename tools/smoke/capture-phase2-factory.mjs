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
const outDir = arg('--out', '../../artifacts/review/PHASE2-SOUL-UI');
const stepName = arg('--step', 'PHASE2-WO011');
const timeoutMs = Number(arg('--timeout', '180000'));
const runId = Date.now().toString(36).slice(-6);
const cacheBust = Date.now();

fs.mkdirSync(outDir, { recursive: true });

const browser = await chromium.launch({
    headless: true,
    args: [
        '--use-gl=angle',
        '--use-angle=d3d11',
        '--enable-webgl',
        '--ignore-gpu-blocklist',
        '--disable-frame-rate-limit',
        '--disable-gpu-vsync',
        '--autoplay-policy=no-user-gesture-required'
    ]
});

const browserErrors = [];
const consoleLogs = [];
const shaderErrors = [];
let soundLengthWarningCount = 0;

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

async function snap(page, filename) {
    const dest = path.join(outDir, filename);
    await page.screenshot({ path: dest });
    console.log('Captured:', dest);
    return filename;
}

async function enterPractice(page, champCode) {
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room ' + champCode, "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', champCode);
    await page.waitForTimeout(250);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game ' + champCode, "s.screen === 'in-game' && s.myUnitId > 0");
    await page.waitForTimeout(450);

    // Level up to 7 & learn Q/W/E/R + enable Zero Cooldown + collapse practice drawer
    for (let i = 0; i < 6; i++) {
        await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
        await page.waitForTimeout(55);
    }
    for (const slot of ['Q', 'W', 'E', 'R']) {
        await send(page, 'TestLevelUp', slot);
        await page.waitForTimeout(55);
    }
    await send(page, 'TestPracticeCommand', 'PracticeToggleZeroCooldowns');
    await page.waitForTimeout(80);
    await send(page, 'TestPracticeCommand', 'PracticeToggleMinions');
    await page.waitForTimeout(120);
    // Collapse Practice Tool panel so screen is clean
    await page.mouse.click(175, 224).catch(() => {});
    await page.waitForTimeout(150);
}

let ok = false;
const screenshots = {};
let perfCombat = null;

try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();

    page.on('pageerror', (e) => {
        const msg = `[${new Date().toISOString()}] [PAGEERROR] ${e.message}`;
        browserErrors.push(msg);
        consoleLogs.push(msg);
    });
    page.on('console', (msg) => {
        const text = msg.text();
        const line = `[${new Date().toISOString()}] [BROWSER:${msg.type().toUpperCase()}] ${text}`;
        consoleLogs.push(line);
        if (msg.type() === 'error') {
            browserErrors.push(line);
        }
        if (/shader|INVALID_ENUM|Physics::Module/i.test(text)) {
            shaderErrors.push(line);
        }
        if (/Trying to get length of sound/i.test(text)) {
            soundLengthWarningCount++;
        }
    });

    const url = `${baseUrl}/?test=1&v=${cacheBust}`;
    console.log('Navigating to:', url);
    await page.goto(url, { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({
        userName: 'p2_' + runId,
        password: 'pass_p2_' + runId,
        inviteCode: invite
    }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // ================= 1. YASUO: Q1 On-Hit (Katana + Blood Slash), Q3 Ready Aura + HUD Glow, Q3 Tornado, W/E =================
    await enterPractice(page, 'YASUO');
    await send(page, 'TestMove', JSON.stringify({ x: 6950, y: 0 }));
    await waitFor(page, 'yasuo mid', "s.myX >= 6820");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(350);
    await send(page, 'TestMove', JSON.stringify({ x: 6760, y: 0 }));
    await waitFor(page, 'yasuo combat range', "s.myX <= 6840");
    await page.waitForTimeout(400);

    // Q1 3-phase capture (start -> peak on-hit with blood slash + damage numbers -> fade)
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(55);
    screenshots.yasuoQ1Start = await snap(page, '01a_yasuo_q1_start.png');
    await page.waitForTimeout(135);
    screenshots.yasuoQ1Peak = await snap(page, '01b_yasuo_q1_peak.png');
    await page.waitForTimeout(240);
    screenshots.yasuoQ1Fade = await snap(page, '01c_yasuo_q1_fade.png');

    // Second Q hit to build WindStacks = 2 (Q3 READY!)
    await page.waitForTimeout(550);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(700);

    // Capture Q3 READY state: pale-cyan body wind aura around Yasuo + glowing cyan Q border on Hextech HUD!
    screenshots.yasuoQ3ReadyHud = await snap(page, '02_yasuo_q3_ready_aura_hud.png');

    // Cast Q3 Tornado -> Peak & Fade
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(210);
    screenshots.yasuoQ3Peak = await snap(page, '02a_yasuo_q3_tornado_peak.png');
    await page.waitForTimeout(340);
    screenshots.yasuoQ3Fade = await snap(page, '02b_yasuo_q3_tornado_fade.png');

    // Sample live combat telemetry during active VFX
    await page.waitForTimeout(250);
    await send(page, 'TestCastAtEnemy', 'W');
    await page.waitForTimeout(120);
    await send(page, 'TestCastAtEnemy', 'E');
    await page.waitForTimeout(140);
    screenshots.yasuoWE = await snap(page, '03_yasuo_w_e_peak.png');

    // Wait 350ms after screenshot readback stall before reading true WebGL GPU timer query
    await page.waitForTimeout(350);
    perfCombat = await page.evaluate(() => {
        if (window.__mobaPerf) {
            try { return typeof window.__mobaPerf === 'string' ? JSON.parse(window.__mobaPerf) : window.__mobaPerf; } catch (_) {}
        }
        return null;
    });

    // Separate F3 Profiler shot (F3 ON ONLY here!)
    await page.keyboard.press('F3');
    await page.waitForTimeout(550);
    if (!perfCombat) {
        perfCombat = await page.evaluate(() => {
            if (window.__mobaPerf) {
                try { return typeof window.__mobaPerf === 'string' ? JSON.parse(window.__mobaPerf) : window.__mobaPerf; } catch (_) {}
            }
            return null;
        });
    }
    screenshots.telemetryF3 = await snap(page, '05_telemetry_f3_only.png');
    await page.keyboard.press('F3');
    await page.waitForTimeout(200);

    // Leave to lobby for Zed capture
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby', "s.screen === 'lobby'");

    // ================= 2. ZED: W Shadow + E Dark-Ink + Q Shuriken (3-phase + Energy HUD) =================
    await enterPractice(page, 'ZED');
    await send(page, 'TestMove', JSON.stringify({ x: 6950, y: 0 }));
    await waitFor(page, 'zed mid', "s.myX >= 6820");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(350);
    await send(page, 'TestMove', JSON.stringify({ x: 6790, y: 0 }));
    await waitFor(page, 'zed combat range', "s.myX <= 6850");
    await page.waitForTimeout(350);

    await send(page, 'TestCastAtEnemy', 'W');
    await page.waitForTimeout(420);
    await send(page, 'TestCastAtEnemy', 'E');
    await page.waitForTimeout(45);
    screenshots.zedStart = await snap(page, '04a_zed_e_start.png');
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(130);
    screenshots.zedPeak = await snap(page, '04b_zed_w_e_q_peak.png');
    await page.waitForTimeout(260);
    screenshots.zedFade = await snap(page, '04c_zed_e_fade.png');

    const telemetry = {
        step: stepName,
        cacheBust,
        screenshots,
        perfSamples: {
            vfxCombat: perfCombat || {}
        },
        shaderErrorCount: shaderErrors.length,
        soundLengthWarningCount,
        capturedAtUtc: new Date().toISOString(),
        browserErrorCount: browserErrors.length,
        browserErrors,
        shaderErrors
    };

    fs.writeFileSync(path.join(outDir, 'telemetry.json'), JSON.stringify(telemetry, null, 2), 'utf8');
    fs.writeFileSync(path.join(outDir, 'console.log'), consoleLogs.join('\n'), 'utf8');

    console.log('PERF_SUMMARY:', JSON.stringify(perfCombat));
    console.log('BROWSER_ERRORS:', browserErrors.length);
    ok = true;
} finally {
    await browser.close();
}

process.exit(ok ? 0 : 1);
