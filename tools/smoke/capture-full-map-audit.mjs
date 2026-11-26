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
    page.on('pageerror', (e) => errors.push(e.message));
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'map_' + runId, password: 'pass_map_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // Enter Practice Tool as Lee Sin
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'LEESIN');
    await page.waitForTimeout(300);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game', "s.screen === 'in-game' && s.myUnitId > 0");
    await page.waitForTimeout(500);

    // Level up to 6, unlock Q/W/E/R, grant gold & buy 3 iconic items so HUD bottom bar looks full like Image #2 & #4
    for (let i = 0; i < 5; i++) {
        await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
        await page.waitForTimeout(60);
    }
    for (const slot of ['Q', 'W', 'E', 'R']) {
        await send(page, 'TestLevelUp', slot);
        await page.waitForTimeout(60);
    }
    await send(page, 'TestPracticeCommand', 'PracticeAddGold');
    await page.waitForTimeout(100);
    await send(page, 'TestBuy', '1');
    await page.waitForTimeout(80);
    await send(page, 'TestBuy', '2');
    await page.waitForTimeout(80);
    await send(page, 'TestBuy', '3');
    await page.waitForTimeout(250);

    // 1. Blue Base Fountain close-up + bottom HUD (Side-by-side vs Image #2)
    await panAndSnap(page, 'map-02-be-da-co-xanh-hud', 480, 500, 17.5);

    // 2. Blue Base full overview: Nexus, 2 Nexus Turrets, 3 Inhibitors, 3 T3 Turrets, 2 Energy Gates, Wall Braziers (Side-by-side vs Image #3)
    await panAndSnap(page, 'map-01-can-cu-xanh-tong-quan', 2780, 2820, 45.0);

    // 3. Dragon Pit & Bot River
    await panAndSnap(page, 'map-04-hang-rong-song-duoi', 9866, 4414, 29.0);

    // 4. Baron Pit & Top River
    await panAndSnap(page, 'map-05-hang-baron-song-tren', 4950, 10400, 29.0);

    // 5. Red Base full overview: Red Nexus, 2 Nexus Turrets, 3 Red Inhibitors, 2 Red Energy Gates
    await panAndSnap(page, 'map-06-can-cu-do-tong-quan', 12050, 12050, 45.0);

    // 6. Top Lane & Blue Jungle (T1/T2 Top + Blue Buff area)
    await panAndSnap(page, 'map-07-duong-tren-va-rung-xanh', 2000, 10300, 31.0);

    // 7. Bot Lane & Red Jungle (T1/T2 Bot + Red Buff area)
    await panAndSnap(page, 'map-08-duong-duoi-va-rung-do', 10400, 2000, 31.0);

    // 8. Mid Lane + River + Authentic 3D River Reeds + Minion Wave + Skill Range Indicator (Side-by-side vs Image #4)
    await send(page, 'TestPanCamera', JSON.stringify({ clear: true }));
    await send(page, 'TestPracticeCommand', 'PracticeToggleCooldown');
    await send(page, 'TestMove', JSON.stringify({ x: 6950, y: 0 }));
    await waitFor(page, 'leesin mid', "s.myX >= 6820");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnDummy');
    await send(page, 'TestPracticeCommand', 'PracticeSpawnWave');
    await page.waitForTimeout(400);
    await send(page, 'TestMove', JSON.stringify({ x: 6550, y: 0 }));
    await waitFor(page, 'leesin step back', "s.myX <= 6650");
    await page.waitForTimeout(350);

    // Capture clean Mid Lane + River + Reeds + HUD (Side-by-side vs Image #4)
    await snap(page, 'map-03-duong-giua-va-song');

    // Enable 3D Q Skillshot Range Indicator (1200 units + directional arrow) and aim toward river/enemy dummy
    await page.mouse.move(790, 260);
    await send(page, 'TestPreviewRange', 'Q');
    await page.waitForTimeout(350);
    await snap(page, 'map-03b-duong-giua-vong-tam-chieu-q');
    await send(page, 'TestPreviewRange', '');

    if (errors.length > 0) {
        throw new Error('Page errors: ' + errors.join('; '));
    }

    console.log('FULL_MAP_AUDIT_VERIFIED_OK');
    ok = true;
} finally {
    await browser.close();
}

if (!ok) {
    process.exit(1);
}
