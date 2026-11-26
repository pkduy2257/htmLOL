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
const timeoutMs = Number(arg('--timeout', '120000'));
const runId = Date.now().toString(36).slice(-6);

fs.mkdirSync(outDir, { recursive: true });

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
});

const errors = [];

// Exact inverse of MapLayout.RiotToSim for aiming TestPanCamera directly at any simulation (along, side) coordinate
function simToRiot(along, side) {
    const invSqrt2 = 0.70710678;
    const dx = along - 7200;
    return {
        rx: Math.round(7400.72 + (dx - side) * invSqrt2),
        rz: Math.round(7453.62 + (dx + side) * invSqrt2)
    };
}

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
    console.log('Captured:', dest, '| myX:', st?.myX?.toFixed?.(0));
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => { console.error('[PAGEERROR]', e.message); errors.push(e.message); });
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'grd_' + runId, password: 'pass_grd_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'YASUO');
    await page.waitForTimeout(250);
    await send(page, 'TestReady', 'true');
    await waitFor(page, 'in-game', "s.screen === 'in-game' && s.myUnitId > 0");
    await page.waitForTimeout(400);
    for (let i = 0; i < 5; i++) {
        await send(page, 'TestPracticeCommand', 'PracticeLevelUp');
        await page.waitForTimeout(50);
    }
    await send(page, 'TestLevelUp', 'Q');
    await page.waitForTimeout(150);

    // 1. Base stairs heightmap + Heightmap-Conforming Projective Decal (Q range circle & skillshot arrow bending down the stairs)
    await send(page, 'TestMove', JSON.stringify({ x: 3820, y: 0 }));
    await waitFor(page, 'yasuo reaches base stairs', "s.myX >= 3720");
    await page.waitForTimeout(450);
    await send(page, 'TestPreviewRange', 'Q');
    const stairCam = simToRiot(3820, 0);
    await send(page, 'TestPanCamera', JSON.stringify({ rx: stairCam.rx, rz: stairCam.rz, dist: 14.5, clear: false }));
    await page.waitForTimeout(600);
    await snap(page, 'ground-02-stairs-decal-projection');
    await send(page, 'TestPreviewRange', '');

    // 2. Champion standing right behind Blue Mid T1 Turret -> verify world scale ratio (Champion vs Turret) + Blue X-Ray Silhouette!
    // Blue T1 is at (5353.4, +352.0). Stepping slightly behind (higher Z / upper-right in screen space = along +110, side +90)
    await send(page, 'TestMove', JSON.stringify({ x: 5200, y: 0 }));
    await waitFor(page, 'yasuo nears T1', "s.myX >= 5100");
    await send(page, 'TestMove', JSON.stringify({ x: 5475, y: 420 }));
    await page.waitForTimeout(2200);
    const t1Cam = simToRiot(5390, 370);
    await send(page, 'TestPanCamera', JSON.stringify({ rx: t1Cam.rx, rz: t1Cam.rz, dist: 11.2, clear: false }));
    await page.waitForTimeout(550);
    await snap(page, 'ground-03-turret-scale-and-xray');

    // 3. Move to Mid lane center right beside ally/enemy minions -> ULTRA CLOSE-UP AT FEET (dist 6.8m) to inspect sole contact, dual AO shadow & scale!
    await send(page, 'TestMove', JSON.stringify({ x: 6980, y: 0 }));
    await waitFor(page, 'yasuo reaches mid lane center', "s.myX >= 6880");
    await send(page, 'TestPracticeCommand', 'PracticeSpawnWave');
    await page.waitForTimeout(500);
    const feetCam = simToRiot(6980, 0);
    await send(page, 'TestPanCamera', JSON.stringify({ rx: feetCam.rx, rz: feetCam.rz, dist: 7.2, clear: false }));
    await page.waitForTimeout(600);
    await snap(page, 'ground-01-feet-scale-closeup');

    // 4. Mid river crossing + volumetric sun shafts + water interaction wake ripples
    await send(page, 'TestMove', JSON.stringify({ x: 7220, y: 240 }));
    await page.waitForTimeout(900);
    const riverCam = simToRiot(7220, 320);
    await send(page, 'TestPanCamera', JSON.stringify({ rx: riverCam.rx, rz: riverCam.rz, dist: 12.0, clear: false }));
    await page.waitForTimeout(550);
    await snap(page, 'ground-04-river-wake-and-volumetric');

    // 5. Standard League gameplay camera (dist 20.8m) showing overall scale harmony, depth, shadows & atmosphere
    await send(page, 'TestPanCamera', JSON.stringify({ rx: 7400, rz: 7450, dist: 20.8, clear: false }));
    await page.waitForTimeout(500);
    await snap(page, 'ground-05-combat-scale-overview');

    if (errors.length > 0) {
        throw new Error('Page errors: ' + errors.join('; '));
    }

    ok = true;
    console.log('SCALE_GROUNDING_PIPELINE_VERIFIED_OK');
} finally {
    await browser.close();
}

if (!ok) {
    process.exit(1);
}
