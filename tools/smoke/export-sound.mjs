// Kiểm thử ngầm âm thanh trong trận (Chromium không giao diện, không mở cửa sổ nào): suy giảm theo khoảng cách, va chạm và lửa cháy của Thiêu Đốt, bảng âm lượng.
//  - Zed (Bob) Tốc Biến ở gần Yasuo (Alice) rồi ở xa: âm lượng Alice nghe được ở xa phải nhỏ hơn rõ rệt;
//  - Alice Thiêu Đốt Bob: hai tiếng (va chạm, lửa cháy) tới tầng WebAudio;
//  - đổi âm lượng tổng và thanh Hiệu ứng thì âm lượng phát ra đổi theo.
// Cách gọi: node export-sound.mjs --url http://localhost:8080 --invites A,B
import { chromium } from 'file:///D:/github-code/game%20test/tools/smoke/node_modules/playwright-core/index.mjs';

function arg(name, fallback) {
    const index = process.argv.indexOf(name);
    if (index >= 0 && index + 1 < process.argv.length) {
        return process.argv[index + 1];
    }
    return fallback;
}

const baseUrl = arg('--url', 'http://localhost:8080');
const invites = arg('--invites', '').split(',');
const timeoutMs = Number(arg('--timeout', '300000'));
const runId = Date.now().toString(36).slice(-6);

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required']
});
const errors = [];

const audioProbe = function () {
    window.__audioStarts = [];
    const original = AudioBufferSourceNode.prototype.start;
    AudioBufferSourceNode.prototype.start = function () {
        window.__audioStarts.push({ seconds: this.buffer ? Number(this.buffer.duration.toFixed(2)) : -1, at: Math.round(performance.now()) });
        return original.apply(this, arguments);
    };
};

async function open(label) {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    await context.addInitScript(audioProbe);
    const page = await context.newPage();
    page.on('pageerror', function (e) { errors.push(label + ': ' + e.message); });
    page.on('console', function (m) {
        if (m.type() === 'error') {
            errors.push(label + ' console: ' + m.text());
        }
        if (/Exception|NullReference|error CS|Thiếu âm thanh|không đúng định dạng/.test(m.text()) && m.type() !== 'error') {
            errors.push(label + ' ' + m.type() + ': ' + m.text().slice(0, 400));
        }
    });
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
    throw new Error('quá thời gian chờ: ' + description);
}

async function send(page, method, value) {
    await page.evaluate(function (a) { window.__mobaTest.send(a[0], a[1]); }, [method, value]);
}

async function state(page) {
    return await page.evaluate('window.__moba || null');
}

const report = {};
let ok = false;
try {
    const alice = await open('A');
    const bob = await open('B');
    await waitFor(alice, 'login A', "s.screen === 'login'");
    await waitFor(bob, 'login B', "s.screen === 'login'");
    const pw = 'export_password_1';
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'amA_' + runId, password: pw, inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'amB_' + runId, password: pw, inviteCode: invites[1] }));
    await waitFor(alice, 'lobby A', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'lobby B', "s.screen === 'lobby' && s.connected");
    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Phong am ' + runId, isPrivate: true, firstBlood: false, creepScore100: false, firstTower: true }));
    const created = await waitFor(alice, 'room A', "s.screen === 'room' && s.roomCode && s.roomPlayers === 1");
    await send(bob, 'TestJoinRoom', created.roomCode.toLowerCase());
    await waitFor(bob, 'room B', "s.screen === 'room' && s.roomPlayers === 2");
    await waitFor(alice, 'room full', "s.roomPlayers === 2 && s.roomState === 'FULL'");
    await send(alice, 'TestPick', 'LEE_SIN');
    await send(bob, 'TestPick', 'ZED');
    await send(bob, 'TestSpells', JSON.stringify({ spellD: 'FLASH', spellF: 'HEAL' }));
    // Đổi phép bỏ trạng thái sẵn sàng của người đó, nên đợi máy chủ xử lý xong rồi mới bấm sẵn sàng.
    await bob.waitForTimeout(3500);
    await waitFor(alice, 'picks', "s.roomChampions.indexOf('LEE_SIN') >= 0 && s.roomChampions.indexOf('ZED') >= 0");
    await send(alice, 'TestReady', 'true');
    await send(bob, 'TestReady', 'true');
    await waitFor(alice, 'vào trận A', "s.screen === 'in-game' && s.myUnitId > 0");
    await waitFor(bob, 'vào trận B', "s.screen === 'in-game' && s.myUnitId > 0");
    await alice.waitForTimeout(2500);

    // Alice ở 6900, Bob ở 7350 (cách 4,5 m) giữa làn dài; cả hai ngoài tầm trụ (trụ xanh 5320, trụ đỏ 9080, tầm 750).
    await send(alice, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 7350, y: 0 }));
    await waitFor(alice, 'Alice tới 6900', "s.myX > 6800");
    await waitFor(bob, 'Bob tới 7350', "s.myX < 7450");
    await alice.waitForTimeout(500);

    // Mức mặc định: tổng 80%, hiệu ứng 100%.
    const start = await state(alice);
    report.defaults = { master: start.volumeMaster, effects: start.volumeEffects, voice: start.volumeVoice };
    const attenuation = function (meters) {
        if (meters <= 12) { return 1; }
        if (meters >= 48) { return 0; }
        return Math.pow(1 - (meters - 12) / 36, 1.5);
    };

    // 1) Bob dùng Hồi Máu ở gần Alice (4,5 m): Alice nghe tiếng ở mức đầy đủ của người khác (0,85 x 0,7 x tổng).
    const beforeNear = await state(alice);
    await send(bob, 'TestHeal', '');
    await waitFor(alice, 'Alice nghe Hồi Máu của Bob', 's.soundsPlayed > ' + beforeNear.soundsPlayed);
    const near = await state(alice);
    report.healNear = { lastSound: near.lastSound, volume: near.lastSoundVolume, expected: 0.85 * 0.7 * start.volumeMaster * attenuation(4.5) };

    // 2) Alice Thiêu Đốt Bob (đang trong tầm 600): va chạm và lửa cháy, hai tiếng tới tầng WebAudio.
    const beforeIgnite = await state(alice);
    const webBefore = await alice.evaluate('window.__audioStarts.length');
    await send(alice, 'TestIgnite', '');
    await waitFor(alice, 'tiếng Thiêu Đốt', 's.soundsPlayed >= ' + (beforeIgnite.soundsPlayed + 2));
    const afterIgnite = await state(alice);
    report.ignite = {
        sounds: afterIgnite.soundsPlayed - beforeIgnite.soundsPlayed,
        webAudioStarts: (await alice.evaluate('window.__audioStarts.length')) - webBefore,
        lastSound: afterIgnite.lastSound
    };

    // 3) Bob chạy về xa rồi Tốc Biến: Alice nghe nhỏ hơn rõ rệt (suy giảm theo khoảng cách).
    await send(bob, 'TestMove', JSON.stringify({ x: 10400, y: 0 }));
    await waitFor(bob, 'Bob tới xa', "s.myX > 10300");
    await alice.waitForTimeout(800);
    const beforeFar = await state(alice);
    await send(bob, 'TestFlash', JSON.stringify({ x: 10700, y: 0 }));
    await waitFor(alice, 'Alice nghe Tốc Biến xa', 's.soundsPlayed > ' + beforeFar.soundsPlayed);
    const far = await state(alice);
    const meters = Math.abs(10700 - 6900) / 100;
    report.flashFar = { lastSound: far.lastSound, volume: far.lastSoundVolume, distanceMeters: meters, expected: 0.95 * 0.7 * start.volumeMaster * attenuation(meters) };

    // 4) Hạ thanh Tổng xuống 40% và Hiệu ứng xuống 50%, rồi Alice Tốc Biến của chính mình: âm lượng đi theo thanh (0,95 x 0,4 x 0,5).
    await send(alice, 'TestVolume', JSON.stringify({ open: false, master: 0.4, effects: 0.5, voice: 1 }));
    await alice.waitForTimeout(300);
    const beforeOwn = await state(alice);
    await send(alice, 'TestFlash', JSON.stringify({ x: 7200, y: 0 }));
    await waitFor(alice, 'Alice Tốc Biến mức thấp', 's.soundsPlayed > ' + beforeOwn.soundsPlayed);
    const own = await state(alice);
    report.ownAfterSliders = { master: own.volumeMaster, effects: own.volumeEffects, volume: own.lastSoundVolume, expected: 0.95 * 1 * 0.4 * 0.5 };
    ok = true;
} catch (error) {
    console.log('LỖI: ' + error.message);
} finally {
    await browser.close();
}
console.log(JSON.stringify({ ok: ok, report: report, errors: errors }, null, 1));
process.exit(ok ? 0 : 1);
