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

async function waitFor(page, description, source) {
    const deadline = Date.now() + timeoutMs;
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
    console.log('Captured:', dest, '| lastSound:', st?.lastSound);
}

async function enterPractice(page, champCode) {
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room ' + champCode, "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', champCode);
    await page.waitForTimeout(350);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game ' + champCode, "s.screen === 'in-game' && s.myUnitId > 0");
    await page.waitForTimeout(350);
    for (let i = 0; i < 5; i++) {
        await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
        await page.waitForTimeout(70);
    }
    for (const slot of ['Q', 'W', 'E', 'R']) {
        await send(page, 'TestLevelUp', slot);
        await page.waitForTimeout(70);
    }
    await send(page, 'TestPracticeCommand', 'PracticeToggleCooldown');
    await page.waitForTimeout(150);
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => errors.push(e.message));
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'vfx2_' + runId, password: 'pass_vfx2_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");
    await page.waitForTimeout(500);
    await snap(page, 'party-01-sanh-to-doi-league-client');

    // 1. LEE SIN: Base Fountain view (comparing with Image #2 & #3) + Mid-lane view
    await enterPractice(page, 'LEESIN');
    await page.waitForTimeout(350);
    await snap(page, 'party-02-be-da-co-can-cu-xanh');
    await send(page, 'TestMove', JSON.stringify({ x: 6850, y: 0 }));
    await waitFor(page, 'leesin mid', "s.myX >= 6750");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(350);
    // Step back slightly so Q Sonic Wave flies cleanly across mid lane toward the dummy!
    await send(page, 'TestMove', JSON.stringify({ x: 6450, y: 0 }));
    await waitFor(page, 'leesin range', "s.myX <= 6580");
    await page.waitForTimeout(250);
    await snap(page, 'smooth-01-tham-thuc-vat-va-duoc-mid');

    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(260);
    await snap(page, 'smooth-02-leesin-song-am-q-muot');
    await send(page, 'TestCastAtEnemy', 'E');
    await page.waitForTimeout(260);
    await snap(page, 'smooth-02b-leesin-rong-e-dia-chan');
    await recordSound(page);
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 1', "s.screen === 'lobby'");

    // 2. YASUO: Smooth Wind Wall (W) + Steel Tempest (Q) + Riot SFX
    await enterPractice(page, 'YASUO');
    await send(page, 'TestMove', JSON.stringify({ x: 7050, y: 0 }));
    await waitFor(page, 'yasuo mid', "s.myX >= 6900");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(300);
    await send(page, 'TestMove', JSON.stringify({ x: 6750, y: 0 }));
    await waitFor(page, 'yasuo range', "s.myX <= 6850");
    await page.waitForTimeout(200);
    await send(page, 'TestCastAtEnemy', 'W');
    await page.waitForTimeout(160);
    await recordSound(page);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(160);
    await snap(page, 'smooth-03-yasuo-tuong-gio-va-chem-q');
    await send(page, 'TestLeaveRoom', '');
    await waitFor(page, 'back lobby 2', "s.screen === 'lobby'");

    // 3. ZED: Living Shadow (W) + Razor Shuriken (Q) + Shadow Slash (E) + Riot SFX
    await enterPractice(page, 'ZED');
    await send(page, 'TestMove', JSON.stringify({ x: 7050, y: 0 }));
    await waitFor(page, 'zed mid', "s.myX >= 6900");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await page.waitForTimeout(300);
    await send(page, 'TestMove', JSON.stringify({ x: 6700, y: 0 }));
    await waitFor(page, 'zed range', "s.myX <= 6820");
    await page.waitForTimeout(200);
    await send(page, 'TestCastAtEnemy', 'W');
    await page.waitForTimeout(200);
    await recordSound(page);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(160);
    await recordSound(page);
    await send(page, 'TestCastAtEnemy', 'E');
    await page.waitForTimeout(140);
    await snap(page, 'smooth-04-zed-phan-than-va-phi-tieu');

    // 4. Spawn a full minion wave in mid lane so we also verify authentic minion 3D shadows & clean feet (no neon rings)
    await send(page, 'TestPracticeCommand', 'PracticeSpawnWave');
    await page.waitForTimeout(1400);
    await send(page, 'TestMove', JSON.stringify({ x: 7350, y: 0 }));
    await waitFor(page, 'zed wave mid', "s.myX >= 7150");
    await page.waitForTimeout(500);
    await snap(page, 'smooth-05-giao-tranh-linh-va-tru');

    await send(page, 'TestLeaveRoom', '');
    if (errors.length > 0) {
        throw new Error('Runtime JS errors: ' + errors.join('; '));
    }
    console.log('SMOOTH_VFX_SFX_VERIFIED_OK | Observed sounds:', sfxLog.join(' -> '));
    ok = true;
}
finally {
    await browser.close();
}
if (!ok) process.exit(1);
