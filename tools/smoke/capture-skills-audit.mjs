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
        await page.waitForTimeout(120);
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
        await page.waitForTimeout(60);
    }
    for (const slot of ['Q', 'W', 'E', 'R']) {
        await send(page, 'TestLevelUp', slot);
        await page.waitForTimeout(60);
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
    await send(page, 'TestRegister', JSON.stringify({ userName: 'sk_' + runId, password: 'pass_sk_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // 1. LEE SIN: Q1 Sonic Wave hitting dummy -> Q2 1300 range indicator
    await enterPractice(page, 'LEESIN');
    await send(page, 'TestMove', JSON.stringify({ x: 6850, y: 0 }));
    await waitFor(page, 'leesin mid', "s.myX >= 6720");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(300);
    await send(page, 'TestMove', JSON.stringify({ x: 6450, y: 0 }));
    await waitFor(page, 'leesin range', "s.myX <= 6580");
    await page.waitForTimeout(200);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(850);
    await send(page, 'TestPreviewRange', 'Q');
    await page.waitForTimeout(450);
    await snap(page, 'skills-01-leesin-q2-range-1300');
    await send(page, 'TestPreviewRange', '');
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 1', "s.screen === 'lobby'");

    // 2. YASUO: W Wind Wall traveling out + Q & E hitting Dummy
    await enterPractice(page, 'YASUO');
    await send(page, 'TestMove', JSON.stringify({ x: 6950, y: 0 }));
    await waitFor(page, 'yasuo mid', "s.myX >= 6820");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(350);
    await send(page, 'TestMove', JSON.stringify({ x: 6780, y: 0 }));
    await waitFor(page, 'yasuo range', "s.myX <= 6880");
    await page.waitForTimeout(250);
    await send(page, 'TestCastAtEnemy', 'W');
    await page.waitForTimeout(260);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(350);
    await snap(page, 'skills-02-yasuo-windwall-and-q-dummy');
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 2', "s.screen === 'lobby'");

    // 3. ZED: W Living Shadow -> W2 1950 range indicator + Q & E hitting Dummy
    await enterPractice(page, 'ZED');
    await send(page, 'TestMove', JSON.stringify({ x: 6950, y: 0 }));
    await waitFor(page, 'zed mid', "s.myX >= 6820");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(350);
    await send(page, 'TestMove', JSON.stringify({ x: 6760, y: 0 }));
    await waitFor(page, 'zed range', "s.myX <= 6860");
    await page.waitForTimeout(250);
    await send(page, 'TestCastAtEnemy', 'W');
    await page.waitForTimeout(550);
    await send(page, 'TestPreviewRange', 'W');
    await page.waitForTimeout(350);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(260);
    await send(page, 'TestCastAtEnemy', 'E');
    await page.waitForTimeout(350);
    await snap(page, 'skills-03-zed-w2-range-1950-and-combo');

    if (errors.length > 0) {
        console.error('Page errors:', errors);
    } else {
        ok = true;
        console.log('SKILLS_AUDIT_VERIFIED_OK');
    }
} finally {
    await browser.close();
}

process.exit(ok ? 0 : 1);
