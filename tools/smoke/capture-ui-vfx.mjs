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
    const page = await open('UiVfx');
    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'ui_' + runId, password: 'pass_ui_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // 1. Champion Select with Abilities Preview + Splash Backdrop (vs Yasuo Bot)
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'BOT', botChampion: 'YASUO' }));
    await waitFor(page, 'bot room', "s.screen === 'room' && s.roomPlayers === 2");
    await send(page, 'TestPick', 'LEE_SIN');
    await page.waitForTimeout(600);
    await snap(page, 'ui-01-chon-tuong-bo-ky-nang');

    // 2. Loading Screen preview with official vertical HD cards (Lee Sin vs Yasuo)
    await send(page, 'TestShowLoading', 'true');
    await snap(page, 'ui-02-man-tai-tran-loading');
    await send(page, 'TestShowLoading', 'false');

    // Ready up and enter Practice Tool for clean Spell Hover + Sonic Wave HD VFX capture
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'lobby again', "s.screen === 'lobby'");
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'practice room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'LEE_SIN');
    await page.waitForTimeout(300);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game', "s.screen === 'in-game' && s.myUnitId > 0");

    // Level up Q and move to mid river next to Target Dummy
    await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
    await send(page, 'TestPracticeCommand', 'PracticeToggleZeroCooldowns');
    await send(page, 'TestLevelUp', 'Q');
    await send(page, 'TestMove', JSON.stringify({ x: 6850, y: 0 }));
    await waitFor(page, 'at mid river', "s.myX >= 6650");
    await page.waitForTimeout(500);

    // 3. Spell Hover on Q -> Hextech Tooltip + 3D Cyan Range Circle + Skillshot Arrow + Circular Portrait + 6-Stat Panel + Recall Button
    await send(page, 'TestShowTooltip', 'Q');
    await snap(page, 'ui-03-hud-hextech-va-spell-hover');
    await send(page, 'TestShowTooltip', '');

    // 4. HD Sonic Wave Q VFX demo (golden-white core + cyan energy swirl matching Riot Abilities showcase)
    await send(page, 'TestShowEffects', '');
    await snap(page, 'ui-04-vfx-song-am-hd');

    // 5. Victory Banner overlay
    await send(page, 'TestShowVictory', 'victory');
    await snap(page, 'ui-05-banner-chien-thang');

    // 6. Defeat Banner overlay
    await send(page, 'TestShowVictory', 'defeat');
    await snap(page, 'ui-06-banner-that-bai');
    await send(page, 'TestShowVictory', 'hide');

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
