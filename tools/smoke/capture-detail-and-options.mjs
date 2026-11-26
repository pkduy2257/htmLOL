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

async function panAndSnap(page, name, rx, rz, dist) {
    await send(page, 'TestPanCamera', JSON.stringify({ rx, rz, dist, clear: false }));
    await page.waitForTimeout(650);
    await snap(page, name);
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => { console.error('[PAGEERROR]', e.message); errors.push(e.message); });
    page.on('console', (m) => { if (m.type() === 'error') console.error('[CONSOLE]', m.text()); });
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'opt_' + runId, password: 'pass_opt_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // 1. Practice Tool with Lee Sin: inspect enhanced 4K shadows, micro-relief Map11 & models + all 5 Options tabs
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'LEESIN');
    await page.waitForTimeout(300);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game', "s.screen === 'in-game' && s.myUnitId > 0");
    await page.waitForTimeout(450);

    for (let i = 0; i < 5; i++) {
        await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
        await page.waitForTimeout(55);
    }
    for (const slot of ['Q', 'W', 'E', 'R']) {
        await send(page, 'TestLevelUp', slot);
        await page.waitForTimeout(55);
    }
    await send(page, 'TestPracticeCommand', 'PracticeAddGold');
    await page.waitForTimeout(80);
    await send(page, 'TestBuy', '1');
    await send(page, 'TestBuy', '2');
    await send(page, 'TestBuy', '3');
    await page.waitForTimeout(200);

    // Enhanced Map & Global Shadows captures
    await panAndSnap(page, 'detail-01-can-cu-xanh-bong-4k', 2780, 2820, 45.0);
    await panAndSnap(page, 'detail-03-hang-rong-bong-4k', 9866, 4414, 27.0);
    await panAndSnap(page, 'detail-04-hang-baron-bong-4k', 4950, 10400, 27.0);
    await panAndSnap(page, 'detail-05-can-cu-do-bong-4k', 12050, 12050, 45.0);

    // Walk to Mid Lane, spawn dummy & minion wave, capture crisp close-up of models & 4K cast shadows
    await send(page, 'TestPanCamera', JSON.stringify({ clear: true }));
    await send(page, 'TestMove', JSON.stringify({ x: 6850, y: 0 }));
    await waitFor(page, 'leesin mid', "s.myX >= 6720");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await send(page, 'TestPracticeCommand', 'PracticeSpawnWave');
    await page.waitForTimeout(400);
    await send(page, 'TestMove', JSON.stringify({ x: 6500, y: 0 }));
    await waitFor(page, 'leesin mid pos', "s.myX <= 6620");
    await page.waitForTimeout(350);

    // Standard Mid Lane view (for Side-by-Side vs Image #4) + Close-up Model/Shadow inspection
    await snap(page, 'detail-02-duong-giua-bong-4k-va-model');
    await panAndSnap(page, 'detail-06-can-canh-model-va-bong', 6980, 7020, 15.5);

    // Return camera to champion, then capture ALL 5 authentic League Options Menu tabs!
    await send(page, 'TestPanCamera', JSON.stringify({ clear: true }));
    await page.waitForTimeout(300);

    const tabs = [
        ['hotkeys', 'options-01-phim-nong'],
        ['sound', 'options-02-am-thanh'],
        ['video', 'options-03-hinh-anh'],
        ['interface', 'options-04-giao-dien'],
        ['game', 'options-05-tro-choi']
    ];
    for (const [tabKey, fileName] of tabs) {
        await send(page, 'TestOptions', JSON.stringify({ open: true, tab: tabKey }));
        await page.waitForTimeout(320);
        await snap(page, fileName);
    }
    await send(page, 'TestOptions', JSON.stringify({ open: false, tab: 'hotkeys' }));

    if (errors.length > 0) {
        throw new Error('Page errors: ' + errors.join('; '));
    }

    console.log('DETAIL_SHADOW_OPTIONS_VERIFIED_OK');
    ok = true;
} finally {
    await browser.close();
}

if (!ok) {
    process.exit(1);
}
