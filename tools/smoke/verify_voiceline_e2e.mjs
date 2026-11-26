import { chromium } from 'playwright-core';

function arg(name, fallback) {
    const index = process.argv.indexOf(name);
    if (index >= 0 && index + 1 < process.argv.length) {
        return process.argv[index + 1];
    }
    return fallback;
}

const baseUrl = arg('--url', 'http://localhost:8080');
const invites = arg('--invites', '').split(',');
const timeoutMs = Number(arg('--timeout', '60000'));
const runId = Date.now().toString(36).slice(-6);

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
});

const errors = [];
const observedSounds = [];

async function waitFor(page, description, source) {
    const deadline = Date.now() + timeoutMs;
    const predicate = new Function('s', 'return ' + source + ';');
    let last = null;
    while (Date.now() < deadline) {
        const state = await page.evaluate('window.__moba || null');
        if (state) {
            last = state;
            if (state.lastSound && observedSounds[observedSounds.length - 1] !== state.lastSound) {
                observedSounds.push(state.lastSound);
            }
            if (predicate(state)) {
                return state;
            }
        }
        await page.waitForTimeout(200);
    }
    throw new Error('Timeout waiting for: ' + description + ' | last=' + JSON.stringify(last));
}

async function send(page, method, value) {
    await page.evaluate((a) => { window.__mobaTest.send(a[0], a[1]); }, [method, value]);
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => errors.push(e.message));
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });

    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'vo_' + runId, password: 'pass_vo_' + runId, inviteCode: invites[0] }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");

    await send(page, 'TestCreateSoloRoom', JSON.stringify({ mode: 'PRACTICE', botChampion: '' }));
    await waitFor(page, 'room', "s.screen === 'room' && s.roomState === 'FULL'");
    await send(page, 'TestPick', 'YASUO');
    await page.waitForTimeout(400);
    await send(page, 'TestReady', 'true');

    // 1. Enter Match -> Announcer Welcome ("Chao mung den voi Summoner's Rift")
    const stWelcome = await waitFor(page, 'ann_welcome', "s.screen === 'in-game' && s.lastSound === 'ann_welcome'");
    console.log('[PASS 1/6] Announcer Welcome:', stWelcome.lastSound, '| soundsPlayed:', stWelcome.soundsPlayed);

    // 2. Move VO after 7.2s cooldown
    await page.waitForTimeout(7300);
    await send(page, 'TestMove', JSON.stringify({ x: 3000, y: 0 }));
    const stMove = await waitFor(page, 'move VO', "s.lastSound && s.lastSound.startsWith('vo_yasuo_move_')");
    console.log('[PASS 2/6] Champion Move VO:', stMove.lastSound, '| soundsPlayed:', stMove.soundsPlayed);

    // 3. Wave Spawn -> Announcer Minions Spawn
    await send(page, 'TestPracticeCommand', 'PracticeSpawnWave');
    const stWave = await waitFor(page, 'ann_minions', "s.lastSound === 'ann_minions'");
    console.log('[PASS 3/6] Announcer Minions Spawn:', stWave.lastSound, '| soundsPlayed:', stWave.soundsPlayed);

    // 4. Taunt VO via 't' key after 4.2s cooldown
    await page.waitForTimeout(4300);
    await page.keyboard.press('t');
    const stTaunt = await waitFor(page, 'taunt VO', "s.lastSound === 'vo_yasuo_taunt'");
    console.log('[PASS 4/6] Champion Taunt VO:', stTaunt.lastSound, '| soundsPlayed:', stTaunt.soundsPlayed);

    // 5. Attack VO on enemy minion after 7.2s cooldown
    await page.waitForTimeout(7300);
    await send(page, 'TestAttackNearestMinion', '');
    const stAtk = await waitFor(page, 'attack VO', "s.lastSound && s.lastSound.startsWith('vo_yasuo_atk_')");
    console.log('[PASS 5/6] Champion Attack VO:', stAtk.lastSound, '| soundsPlayed:', stAtk.soundsPlayed);

    // 6. Victory Overlay -> Announcer Victory
    await send(page, 'TestShowVictory', 'victory');
    const stVic = await waitFor(page, 'ann_victory', "s.lastSound === 'ann_victory'");
    console.log('[PASS 6/6] Announcer Victory:', stVic.lastSound, '| soundsPlayed:', stVic.soundsPlayed);

    await send(page, 'TestShowVictory', 'hide');
    await send(page, 'TestLeaveRoom', '');

    if (errors.length > 0) {
        throw new Error('Runtime JS errors: ' + errors.join('; '));
    }
    console.log('ALL_6_VOICELINES_VERIFIED_OK! Sequence:', observedSounds.join(' -> '));
    ok = true;
}
finally {
    await browser.close();
}
if (!ok) process.exit(1);
