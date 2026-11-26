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

async function open(label) {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => errors.push(label + ': ' + e.message));
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });
    return page;
}

async function waitFor(page, description, source) {
    const deadline = Date.now() + timeoutMs;
    const predicate = new Function('s', 'return ' + source + ';');
    while (Date.now() < deadline) {
        const state = await page.evaluate('window.__moba || null');
        if (state !== null && predicate(state)) {
            return state;
        }
        await page.waitForTimeout(350);
    }
    throw new Error('Timeout waiting for: ' + description);
}

async function send(page, method, value) {
    await page.evaluate((a) => { window.__mobaTest.send(a[0], a[1]); }, [method, value]);
}

async function snap(page, name) {
    await page.waitForTimeout(700);
    const dest = path.join(outDir, name + '.png');
    await page.screenshot({ path: dest });
    console.log('Captured: ' + dest);
}

let ok = false;
try {
    const page = await open('Solo');
    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'p1_' + runId, password: 'pass_p1_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // 1. Lobby with Quick Play (1v1 AI & Practice Tool)
    await snap(page, 'p1-01-sanh-choi-nhanh');

    // 2. Enter Practice Tool
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'practice room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'LEE_SIN');
    await page.waitForTimeout(400);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'practice in-game', "s.screen === 'in-game' && s.myUnitId > 0");

    // Click +1000 Gold, +1 Level, Toggle Zero Cooldowns
    await send(page, 'TestPracticeCommand', 'PracticeAddGold');
    await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
    await send(page, 'TestPracticeCommand', 'PracticeToggleZeroCooldowns');
    await waitFor(page, 'practice gold+level', "s.myGold >= 1500 && s.myLevel >= 2");

    // Walk near Blue Mid T3 & Inhibitor to capture dynamic invulnerable structures with health bars
    await send(page, 'TestMove', JSON.stringify({ x: 1800, y: 0 }));
    await waitFor(page, 'near T3+Inhib', "s.myX >= 1450");
    await snap(page, 'p1-02-chuoi-cong-trinh-dong-t3-inhib');

    // Walk to mid river to see Target Dummy + both 3D River Brushes + Practice Toolbar
    await send(page, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await waitFor(page, 'near mid dummy', "s.myX >= 6700");
    await snap(page, 'p1-03-phong-tap-hinh-nom-va-bui-co');

    // Step inside Top River Brush (7200, +415) to verify brush stealth tint + status line
    await send(page, 'TestMove', JSON.stringify({ x: 7200, y: 415 }));
    await page.waitForTimeout(3000);
    await snap(page, 'p1-04-bui-co-tang-hinh');

    // Leave Practice Tool and start 1v1 Bot AI match
    console.log('Leaving Practice Tool...');
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back to lobby', "s.screen === 'lobby'");
    console.log('Back in lobby, creating 1v1 Bot AI room...');

    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'BOT', botChampion: 'YASUO' }));
    await waitFor(page, 'bot room', "s.screen === 'room' && s.roomPlayers === 2");
    console.log('In bot room, readying up...');
    await send(page, 'TestPick', 'LEE_SIN');
    await page.waitForTimeout(400);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'bot match in-game', "s.screen === 'in-game' && s.myUnitId > 0");
    console.log('Bot match started! Advancing to mid lane...');

    // Advance mid to meet Yasuo Bot AI and minion wave
    await send(page, 'TestMove', JSON.stringify({ x: 6500, y: 0 }));
    await waitFor(page, 'mid lane bot fight', "s.myX >= 5900");
    await page.waitForTimeout(2500);
    await snap(page, 'p1-05-dau-voi-may-ai');

    await send(page, 'TestLeaveRoom', '');
    if (errors.length > 0) {
        throw new Error('Runtime JS errors: ' + errors.join('; '));
    }
    ok = true;
}
finally {
    await browser.close();
}
if (!ok) process.exit(1);
