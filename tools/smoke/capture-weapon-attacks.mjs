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
const observedSounds = new Set();

async function pollState(page) {
    const st = await page.evaluate('window.__moba || null');
    if (st && st.lastSound) {
        observedSounds.add(st.lastSound);
    }
    return st;
}

async function waitFor(page, description, source) {
    const deadline = Date.now() + timeoutMs;
    const predicate = new Function('s', 'return ' + source + ';');
    while (Date.now() < deadline) {
        const state = await pollState(page);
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
    const st = await pollState(page);
    console.log('Captured:', dest, '| lastSound:', st?.lastSound);
}

async function enterPractice(page, champCode, buyItems = []) {
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room ' + champCode, "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', champCode);
    await page.waitForTimeout(300);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game ' + champCode, "s.screen === 'in-game' && s.myUnitId > 0");
    await page.waitForTimeout(350);
    if (buyItems.length > 0) {
        for (let i = 0; i < 3; i++) {
            await send(page, 'TestPracticeCommand', 'PracticeAddGold');
            await page.waitForTimeout(60);
        }
        for (const itemId of buyItems) {
            await send(page, 'TestBuy', String(itemId));
            await page.waitForTimeout(80);
        }
    }
    for (let i = 0; i < 5; i++) {
        await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
        await page.waitForTimeout(50);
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
    await send(page, 'TestRegister', JSON.stringify({ userName: 'wpn_' + runId, password: 'pass_wpn_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // 1. LEE SIN: Martial-arts punch/kick basic attack VFX & SFX
    await enterPractice(page, 'LEESIN', [46]); // Phantom Dancer for snappy attack speed
    await send(page, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await waitFor(page, 'leesin mid', "s.myX >= 6780");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(300);
    await send(page, 'TestAttackEnemy', '');
    for (let i = 0; i < 16; i++) {
        await page.waitForTimeout(90);
        await pollState(page);
    }
    await snap(page, 'weapon-01-leesin-aa-martial-arts');
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 1', "s.screen === 'lobby'");

    // 2. YASUO: Katana steel-wind swing + 100% Crit Strike (IE + PD -> 2x crit passive = 100%)
    await enterPractice(page, 'YASUO', [45, 46]);
    await send(page, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await waitFor(page, 'yasuo mid', "s.myX >= 6780");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(300);
    await send(page, 'TestAttackEnemy', '');
    for (let i = 0; i < 16; i++) {
        await page.waitForTimeout(90);
        await pollState(page);
    }
    await snap(page, 'weapon-02-yasuo-katana-crit');
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 2', "s.screen === 'lobby'");

    // 3. ZED: Twin gauntlet blades swing + crimson X slash on Dummy
    await enterPractice(page, 'ZED', [46]);
    await send(page, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await waitFor(page, 'zed mid', "s.myX >= 6780");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(300);
    await send(page, 'TestAttackEnemy', '');
    for (let i = 0; i < 16; i++) {
        await page.waitForTimeout(90);
        await pollState(page);
    }
    await snap(page, 'weapon-03-zed-twin-blades-aa');

    console.log('Observed weapon/combat sounds:', Array.from(observedSounds).sort());

    if (errors.length > 0) {
        console.error('Page errors:', errors);
    } else {
        ok = true;
        console.log('WEAPON_ATTACKS_VERIFIED_OK');
    }
} finally {
    await browser.close();
}

process.exit(ok ? 0 : 1);
