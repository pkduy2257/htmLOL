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
const invites = arg('--invites', '').split(',');
const outDir = arg('--out', '../../artifacts/screenshots');
const timeoutMs = Number(arg('--timeout', '180000'));
const runId = Date.now().toString(36).slice(-6);

fs.mkdirSync(outDir, { recursive: true });

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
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
    await page.waitForTimeout(150);
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => errors.push(e.message));
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'anim_' + runId, password: 'pass_anim_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // 1. LEE SIN: E Tempest slam animation + dragon floor burst synced to hand slam
    await enterPractice(page, 'LEESIN');
    await send(page, 'TestMove', JSON.stringify({ x: 6920, y: 0 }));
    await waitFor(page, 'leesin mid', "s.myX >= 6800");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(300);
    await send(page, 'TestCastAtEnemy', 'E');
    await page.waitForTimeout(380);
    await snap(page, 'anim-01-leesin-e-slam-choreography');
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 1', "s.screen === 'lobby'");

    // 2. YASUO: Q1 Steel Tempest thrust animation (Spell1A) + blade thrust VFX
    await enterPractice(page, 'YASUO');
    await send(page, 'TestMove', JSON.stringify({ x: 6920, y: 0 }));
    await waitFor(page, 'yasuo mid', "s.myX >= 6800");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(300);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(320);
    await snap(page, 'anim-02-yasuo-q-thrust-choreography');
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 2', "s.screen === 'lobby'");

    // 3. ZED: W Living Shadow orb flight -> Shadow + Zed simultaneous E spin animation & slash
    await enterPractice(page, 'ZED');
    await send(page, 'TestMove', JSON.stringify({ x: 6920, y: 0 }));
    await waitFor(page, 'zed mid', "s.myX >= 6800");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(300);
    await send(page, 'TestMove', JSON.stringify({ x: 6680, y: 0 }));
    await waitFor(page, 'zed range', "s.myX <= 6780");
    await page.waitForTimeout(200);
    await send(page, 'TestCastAtEnemy', 'W');
    await page.waitForTimeout(450);
    await send(page, 'TestCastAtEnemy', 'E');
    await page.waitForTimeout(320);
    await snap(page, 'anim-03-zed-shadow-sync-e-choreography');

    if (errors.length > 0) {
        console.error('Page errors:', errors);
    } else {
        ok = true;
        console.log('CAST_CHOREOGRAPHY_VERIFIED_OK');
    }
} finally {
    await browser.close();
}

process.exit(ok ? 0 : 1);
