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

async function pollState(page) {
    return await page.evaluate('window.__moba || null');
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
    console.log('Captured:', dest, '| myPos:', st?.myX?.toFixed?.(0), st?.myY?.toFixed?.(0));
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => { console.error('[PAGEERROR]', e.message); errors.push(e.message); });
    page.on('console', (msg) => {
        if (msg.type() === 'error' || msg.type() === 'warning') {
            const txt = msg.text();
            if (!txt.includes('AudioContext')) console.log('[BROWSER ' + msg.type() + ']', txt.slice(0, 220));
        }
    });
    console.log('Opening', baseUrl + '/?test=1');
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    console.log('Step: login screen ready');
    await send(page, 'TestRegister', JSON.stringify({ userName: 'eco_' + runId, password: 'pass_eco_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");
    console.log('Step: lobby ready');

    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'YASUO');
    await page.waitForTimeout(250);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game', "s.screen === 'in-game' && s.myUnitId > 0");
    console.log('Step: in-game ready');
    await page.waitForTimeout(450);

    // 1. Walk down clear Mid center past Blue T1 turret first, then step cleanly into the Top-side Mid river brush (7200, +415)
    await send(page, 'TestMove', JSON.stringify({ x: 7050, y: 0 }));
    await waitFor(page, 'champion reaches mid lane', "s.myX >= 6900");
    await send(page, 'TestMove', JSON.stringify({ x: 7200, y: 415 }));
    await waitFor(page, 'champion enters top river brush', "s.myX >= 7120");
    await page.waitForTimeout(1600);
    console.log('Step: Yasuo entered top river brush');
    await send(page, 'TestPanCamera', JSON.stringify({ rx: 7107, rz: 7747, dist: 9.8, clear: false }));
    await page.waitForTimeout(600);
    await snap(page, 'eco-01-bush-parting-closeup');

    // 2. Step out to Mid center (7120, -40) and place a Ward inside Bottom-side Mid river brush (7200, -415) -> verify brush reveals with Ward glow!
    await send(page, 'TestMove', JSON.stringify({ x: 7120, y: -40 }));
    await page.waitForTimeout(1900);
    await send(page, 'TestPlaceWard', JSON.stringify({ x: 7200, y: -415 }));
    await send(page, 'TestPanCamera', JSON.stringify({ rx: 7694, rz: 7160, dist: 10.2, clear: false }));
    await page.waitForTimeout(800);
    await snap(page, 'eco-02-bush-ward-vision-closeup');

    // 3. Zoom close onto Mid Lane stone wall border + dry lane center (moss & weeds hugging damp wall, clean dry stone center, zero grain)
    await send(page, 'TestPanCamera', JSON.stringify({ rx: 6320, rz: 6380, dist: 10.8, clear: false }));
    await page.waitForTimeout(500);
    await snap(page, 'eco-03-wall-moss-weeds-vs-dry-center');

    // 4. Zoom close onto the animated 3D River Water + shoreline foam + riverbank reeds just off Mid Lane
    await send(page, 'TestPanCamera', JSON.stringify({ rx: 6600, rz: 8250, dist: 12.0, clear: false }));
    await page.waitForTimeout(500);
    await snap(page, 'eco-04-river-water-and-reeds-mid');

    // 5. Zoom onto the North River / Baron Pit region to verify full-map river, stone moss & wild vegetation beyond Mid
    await send(page, 'TestPanCamera', JSON.stringify({ rx: 5000, rz: 10100, dist: 15.5, clear: false }));
    await page.waitForTimeout(500);
    await snap(page, 'eco-05-river-baron-pit-closeup');

    // 6. Wide overview of Mid Lane, flanking mossy forest walls, both interactive bushes & river channel (overall lighting & smoothness)
    await send(page, 'TestPanCamera', JSON.stringify({ rx: 7400, rz: 7450, dist: 24.5, clear: false }));
    await page.waitForTimeout(500);
    await snap(page, 'eco-06-full-rift-overview');

    if (errors.length > 0) {
        throw new Error('Page errors: ' + errors.join('; '));
    }

    ok = true;
    console.log('ECOLOGY_BUSH_VERIFIED_OK');
} finally {
    await browser.close();
}

if (!ok) {
    process.exit(1);
}
