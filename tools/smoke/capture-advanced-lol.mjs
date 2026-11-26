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
    const page = await open('AdvancedLoL');
    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'adv_' + runId, password: 'pass_adv_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    // 1. Practice Room with Yasuo -> verify Champion Select Voiceline plays
    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'practice room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'YASUO');
    await page.waitForTimeout(600);
    const stateRoom = await page.evaluate('window.__moba');
    console.log('Room after pick Yasuo:', JSON.stringify({ sounds: stateRoom.soundPlayCount, lastClip: stateRoom.lastSoundClip }));
    await snap(page, 'adv-01-chon-tuong-yasuo-voiceline');

    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game', "s.screen === 'in-game' && s.myUnitId > 0");
    await page.waitForTimeout(600);

    // Grant plenty of gold in Practice Tool to test 48-item shop, Undo, Crit, Lethality, Control Ward
    for (let i = 0; i < 12; i++) {
        await send(page, 'TestPracticeCommand', 'PracticeAddGold');
        await page.waitForTimeout(80);
    }
    await page.waitForTimeout(500);

    // 2. Open Shop (press 'p') -> Buy Long Sword (2), verify Undo button works, then capture 48-item Shop UI
    await page.keyboard.press('p');
    await page.waitForTimeout(500);
    await send(page, 'TestBuy', '2');
    await page.waitForTimeout(400);
    await snap(page, 'adv-02-cua-hang-48-mon-va-undo');

    // Test Shop Undo restores gold & removes item
    await send(page, 'TestUndoShop', '');
    await page.waitForTimeout(400);

    // 3. Buy full Yasuo 100% Crit + Lethality + Control Ward loadout:
    //    45 (Infinity Edge), 46 (Phantom Dancer), 51 (Youmuu's Ghostblade), 39 (Control Ward), 38 (Refillable Potion)
    await send(page, 'TestBuy', '45');
    await page.waitForTimeout(200);
    await send(page, 'TestBuy', '46');
    await page.waitForTimeout(200);
    await send(page, 'TestBuy', '51');
    await page.waitForTimeout(200);
    await send(page, 'TestBuy', '39');
    await page.waitForTimeout(200);
    await send(page, 'TestBuy', '38');
    await page.waitForTimeout(400);

    // Close Shop to verify 8-stat HUD panel (CR 100%, LT 18) and item slots
    await page.keyboard.press('p');
    await page.waitForTimeout(400);
    await snap(page, 'adv-03-yasuo-100-crit-hud-8-chiso');

    // 4. Move to mid river, activate Youmuu (slot 2), place Control Ward (slot 3), send Tactical Ping (Danger + OnMyWay)
    await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
    await send(page, 'TestPracticeCommand', 'PracticeToggleZeroCooldowns');
    await send(page, 'TestLevelUp', 'Q');
    await send(page, 'TestMove', JSON.stringify({ x: 6950, y: 80 }));
    await waitFor(page, 'at mid river', "s.myX >= 6700");
    await page.waitForTimeout(400);

    await send(page, 'TestUseItem', '2'); // Youmuu's Ghostblade speed boost -> cooldown overlay on slot 3!
    await page.waitForTimeout(250);
    await send(page, 'TestUseItem', '3'); // Control Ward -> pink ward on map + pink dot on minimap!
    await page.waitForTimeout(300);
    await send(page, 'TestPing', JSON.stringify({ x: 7200, y: 260, kind: 2 })); // Danger ping 3D + Minimap!
    await page.waitForTimeout(350);
    await snap(page, 'adv-04-mat-kiem-soat-youmuu-ping-3d');

    // 5. Strike Target Dummy with 100% Crit Yasuo Q -> capture Critical Strike red-orange floating text & burst
    await send(page, 'TestMove', JSON.stringify({ x: 7050, y: 0 }));
    await page.waitForTimeout(450);
    await send(page, 'TestCastAtEnemy', 'Q');
    await page.waitForTimeout(220);
    await snap(page, 'adv-05-yasuo-q-chi-mang');

    const finalState = await page.evaluate('window.__moba');
    console.log('Final state:', JSON.stringify({
        gold: finalState.myGold,
        sounds: finalState.soundPlayCount,
        lastClip: finalState.lastSoundClip,
        screen: finalState.screen
    }));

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
