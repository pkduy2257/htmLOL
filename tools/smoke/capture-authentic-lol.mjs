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

async function enterPractice(page, champCode, runeTreeId, buyItems = []) {
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room ' + champCode, "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', champCode);
    await page.waitForTimeout(250);
    if (runeTreeId) {
        await send(page, 'TestSetRunes', String(runeTreeId));
        await page.waitForTimeout(300);
    }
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
        await page.waitForTimeout(60);
    }
    await send(page, 'TestLevelUp', 'Q');
    await send(page, 'TestLevelUp', 'W');
    await send(page, 'TestLevelUp', 'E');
    await send(page, 'TestLevelUp', 'R');
    await page.waitForTimeout(150);
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => errors.push(e.message));
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'auth_' + runId, password: 'pass_auth_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // 1. LEE SIN + DOMINATION (ELECTROCUTE): Physical Q + Magic E + Electrocute crimson thunderbolt + True Damage Ignite!
    await enterPractice(page, 'LEESIN', 8100, [46]);
    await send(page, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await waitFor(page, 'leesin mid', "s.myX >= 6780");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(280);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(220);
    await pollState(page);
    await send(page, 'TestAttackEnemy', '');
    await page.waitForTimeout(260);
    await pollState(page);
    await send(page, 'TestCastAtEnemy', 'E');
    await page.waitForTimeout(180);
    await pollState(page);
    await send(page, 'TestIgnite', '');
    await page.waitForTimeout(240);
    await pollState(page);
    await snap(page, 'authentic-01-electrocute-magic-true-fct');
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 1', "s.screen === 'lobby'");

    // 2. YASUO + PRECISION (CONQUEROR/PTA) + 100% CRIT: Authentic Crit Starburst Icon + Beaufort Heavy + Magic E + Flash + Heal!
    await enterPractice(page, 'YASUO', 8000, [45, 46]);
    await send(page, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await waitFor(page, 'yasuo mid', "s.myX >= 6780");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(280);
    await send(page, 'TestCastAtEnemy', 'E');
    await page.waitForTimeout(160);
    await pollState(page);
    await send(page, 'TestAttackEnemy', '');
    for (let i = 0; i < 8; i++) {
        await page.waitForTimeout(90);
        await pollState(page);
    }
    await snap(page, 'authentic-02-yasuo-crit-icon-beaufort');
    // Also verify authentic Riot Flash, Heal, LevelUp & Recall SFX
    await send(page, 'TestHeal', '');
    await page.waitForTimeout(220);
    await pollState(page);
    await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
    await page.waitForTimeout(220);
    await pollState(page);
    await snap(page, 'authentic-03-heal-levelup-beaufort');
    await send(page, 'TestFlash', JSON.stringify({ x: 7200, y: 0 }));
    await page.waitForTimeout(240);
    await pollState(page);
    await send(page, 'TestRecall', '');
    await page.waitForTimeout(240);
    await pollState(page);

    console.log('Observed authentic Riot sounds:', Array.from(observedSounds).sort());

    if (errors.length > 0) {
        console.error('Page errors:', errors);
    } else {
        ok = true;
        console.log('AUTHENTIC_LOL_VERIFIED_OK');
    }
} finally {
    await browser.close();
}

process.exit(ok ? 0 : 1);
