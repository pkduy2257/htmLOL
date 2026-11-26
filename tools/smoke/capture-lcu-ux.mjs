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
        if (state !== null && predicate(state)) {
            return state;
        }
        await page.waitForTimeout(300);
    }
    throw new Error('Timeout waiting for: ' + description);
}

async function send(page, method, value) {
    await page.evaluate((a) => { window.__mobaTest.send(a[0], a[1]); }, [method, value]);
}

async function snap(page, name) {
    await page.waitForTimeout(650);
    const dest = path.join(outDir, name + '.png');
    await page.screenshot({ path: dest });
    console.log('Captured: ' + dest);
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => errors.push(e.message));
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'lcu_' + runId, password: 'pass_lcu_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // 1. New League Client Hextech Lobby
    await snap(page, 'lcu-01-sanh-cho-league-client');

    // 2. Champion Select Yasuo (verify wrapped ability description, no text clipping)
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'YASUO');
    await page.waitForTimeout(500);
    await snap(page, 'lcu-02-chon-tuong-khong-cat-chu');

    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game', "s.screen === 'in-game' && s.myUnitId > 0");
    await page.waitForTimeout(500);

    // Grant gold and buy a component (Cloak of Agility 40 + Pickaxe 16) so "Owned" checkmarks show in Shop!
    for (let i = 0; i < 8; i++) {
        await send(page, 'TestPracticeCommand', 'PracticeAddGold');
        await page.waitForTimeout(70);
    }
    await send(page, 'TestBuy', '40');
    await page.waitForTimeout(180);
    await send(page, 'TestBuy', '16');
    await page.waitForTimeout(250);

    // 3. New Shop with Recommended Yasuo Build + Search + Owned component checkmarks
    await page.keyboard.press('p');
    await page.waitForTimeout(500);
    await snap(page, 'lcu-03-cua-hang-goi-y-va-tim-kiem');

    // Complete Infinity Edge (45) + Phantom Dancer (46) + Youmuu (51) and close shop
    await send(page, 'TestBuy', '45');
    await page.waitForTimeout(180);
    await send(page, 'TestBuy', '46');
    await page.waitForTimeout(180);
    await send(page, 'TestBuy', '51');
    await page.waitForTimeout(250);
    await page.keyboard.press('p');
    await page.waitForTimeout(300);

    // 4. Move to mid lane near Enemy T1 Tower & Target Dummy -> verify Unified Console HUD, Clean Minimap, Chat raised above HUD, Target Frame, 5 Tower Plates
    await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
    await send(page, 'TestPracticeCommand', 'PracticeSpawnWave');
    await send(page, 'TestMove', JSON.stringify({ x: 7050, y: 0 }));
    await waitFor(page, 'at mid', "s.myX >= 6800");
    await page.waitForTimeout(500);
    await send(page, 'TestAttackNearestMinion', '');
    await page.waitForTimeout(450);
    await snap(page, 'lcu-04-hud-lien-mach-target-frame-minimap');

    // 5. Move toward Red Tier 1 Tower to show 5 gold Turret Plate ticks on Tower HP bar!
    await send(page, 'TestMove', JSON.stringify({ x: 8500, y: -250 }));
    await waitFor(page, 'near red T1', "s.myX >= 8150");
    await page.waitForTimeout(400);
    await snap(page, 'lcu-05-tru-1-nam-lop-giap-vang');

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
