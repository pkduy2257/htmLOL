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
const sfxLog = [];

async function recordSound(page) {
    const state = await page.evaluate('window.__moba || null');
    if (state && state.lastSound && sfxLog[sfxLog.length - 1] !== state.lastSound) {
        sfxLog.push(state.lastSound);
    }
    return state;
}

async function waitFor(page, description, source, customTimeout = timeoutMs) {
    const deadline = Date.now() + customTimeout;
    const predicate = new Function('s', 'return ' + source + ';');
    while (Date.now() < deadline) {
        const state = await recordSound(page);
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
    const st = await recordSound(page);
    console.log('Captured:', dest, '| lastSound:', st?.lastSound, '| myX:', Math.round(st?.myX || 0), '| enemyHP:', Math.round(st?.enemyHealth || 0));
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => errors.push(e.message));
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'solo_' + runId, password: 'pass_solo_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");
    await page.waitForTimeout(500);
    await snap(page, 'solo-01-sanh-to-doi-1v1');

    // === 1. SOLO 1v1: LEE SIN vs YASUO AI ===
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'BOT', botChampion: 'YASUO' }));
    await waitFor(page, '1v1 room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'LEE_SIN');
    await page.waitForTimeout(450);
    await snap(page, 'solo-02-chon-tuong-1v1');

    // Preview authentic 1v1 Loading Screen before entering
    await send(page, 'TestShowLoading', 'true');
    await page.waitForTimeout(350);
    await snap(page, 'solo-03-tai-tran-1v1');
    await send(page, 'TestShowLoading', 'false');
    await page.waitForTimeout(200);

    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game 1v1 leesin', "s.screen === 'in-game' && s.myUnitId > 0");
    await send(page, 'TestLevelUp', 'Q');
    await page.waitForTimeout(250);

    // Advance straight into mid lane wave clash and duel Yasuo AI face-to-face!
    await send(page, 'TestMove', JSON.stringify({ x: 7550, y: 0 }));
    await waitFor(page, 'mid lane clash', "s.myX >= 7250");
    await send(page, 'TestAttackEnemy', '');
    await page.waitForTimeout(1600);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(220);
    await snap(page, 'solo-04-giao-tranh-1v1-leesin-vs-yasuo');

    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 1', "s.screen === 'lobby'");

    // === 2. SOLO 1v1: ZED vs YASUO AI ===
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'BOT', botChampion: 'YASUO' }));
    await waitFor(page, '1v1 room zed', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'ZED');
    await page.waitForTimeout(300);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game 1v1 zed', "s.screen === 'in-game' && s.myUnitId > 0");
    await send(page, 'TestLevelUp', 'Q');
    await page.waitForTimeout(200);
    await send(page, 'TestMove', JSON.stringify({ x: 7550, y: 0 }));
    await waitFor(page, 'mid lane zed', "s.myX >= 7250");
    await send(page, 'TestAttackEnemy', '');
    await page.waitForTimeout(1500);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(200);
    await snap(page, 'solo-05-giao-tranh-1v1-zed-vs-yasuo');

    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 2', "s.screen === 'lobby'");

    // === 3. YASUO 1v1 vs LEE SIN AI ===
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'BOT', botChampion: 'LEE_SIN' }));
    await waitFor(page, '1v1 room yasuo', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'YASUO');
    await page.waitForTimeout(300);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game 1v1 yasuo', "s.screen === 'in-game' && s.myUnitId > 0");
    await send(page, 'TestLevelUp', 'Q');
    await page.waitForTimeout(200);
    await send(page, 'TestMove', JSON.stringify({ x: 7550, y: 0 }));
    await waitFor(page, 'mid lane yasuo', "s.myX >= 7250");
    await send(page, 'TestAttackEnemy', '');
    await page.waitForTimeout(1500);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(180);
    await snap(page, 'solo-06-giao-tranh-1v1-yasuo-vs-leesin');

    await send(page, 'TestLeaveRoom', '');
    if (errors.length > 0) {
        throw new Error('Runtime JS errors: ' + errors.join('; '));
    }
    console.log('SOLO_1V1_VERIFIED_OK | Observed sounds:', sfxLog.join(' -> '));
    ok = true;
}
finally {
    await browser.close();
}
if (!ok) process.exit(1);
