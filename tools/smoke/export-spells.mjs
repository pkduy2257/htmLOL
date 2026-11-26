// Kiểm thử ngầm phép bổ trợ và bảng mảnh chỉ số (Chromium không giao diện, không mở cửa sổ nào):
//  - chụp bảng ngọc phần mảnh chỉ số (hàng ba biểu tượng tròn, viền xanh lam khi chọn);
//  - hiệu ứng dựng sẵn của Tốc Biến và Thiêu Đốt (nơi đi, nơi đến, quả cầu lửa, lửa bám thân);
//  - Tốc Biến và Thiêu Đốt thật qua máy chủ: kiểm tra số lần phát tiếng, tên đoạn tiếng, và sự kiện tới được tầng WebAudio của trình duyệt.
// Cách gọi: node export-spells.mjs --url http://localhost:8080 --invites A,B --out <thư mục> [--query "flash=3&ignite=9"] [--shard-hover x,y]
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
const outDir = arg('--out', '.');
const extraQuery = arg('--query', '');
const shardHover = arg('--shard-hover', '');
const timeoutMs = Number(arg('--timeout', '300000'));
const runId = Date.now().toString(36).slice(-6);

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required']
});
const errors = [];
const exported = [];

// Ghi lại mọi lần trình duyệt bắt đầu phát một đoạn âm thanh (độ dài và thời điểm) để chứng minh tiếng thật sự tới tầng WebAudio.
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
        if (/Exception|NullReference|error CS|Error|Thiếu âm thanh/.test(m.text()) && m.type() !== 'error') {
            errors.push(label + ' ' + m.type() + ': ' + m.text().slice(0, 400));
        }
    });
    let query = '?test=1';
    if (extraQuery !== '') {
        query += '&' + extraQuery;
    }
    await page.goto(baseUrl + '/' + query, { waitUntil: 'load', timeout: timeoutMs });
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
        await page.waitForTimeout(400);
    }
    throw new Error('quá thời gian chờ: ' + description);
}

async function send(page, method, value) {
    await page.evaluate(function (a) { window.__mobaTest.send(a[0], a[1]); }, [method, value]);
}

async function state(page) {
    return await page.evaluate('window.__moba || null');
}

async function snap(page, name, settle) {
    await page.waitForTimeout(settle === undefined ? 300 : settle);
    await page.screenshot({ path: outDir + '/' + name + '.png', timeout: 180000 });
    exported.push(name);
    console.log('đã xuất ' + name);
}

const report = {};
let ok = false;
try {
    const alice = await open('A');
    const bob = await open('B');
    await waitFor(alice, 'login A', "s.screen === 'login'");
    await waitFor(bob, 'login B', "s.screen === 'login'");

    const pw = 'export_password_1';
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'phepA_' + runId, password: pw, inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'phepB_' + runId, password: pw, inviteCode: invites[1] }));
    await waitFor(alice, 'lobby A', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'lobby B', "s.screen === 'lobby' && s.connected");

    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Phong phep ' + runId, isPrivate: true, firstBlood: false, creepScore100: false, firstTower: true }));
    const created = await waitFor(alice, 'room A', "s.screen === 'room' && s.roomCode && s.roomPlayers === 1");
    await send(bob, 'TestJoinRoom', created.roomCode.toLowerCase());
    await waitFor(bob, 'room B', "s.screen === 'room' && s.roomPlayers === 2");
    await waitFor(alice, 'room full', "s.roomPlayers === 2 && s.roomState === 'FULL'");
    await send(alice, 'TestPick', 'LEE_SIN');
    await send(bob, 'TestPick', 'LEE_SIN');
    await waitFor(alice, 'picks', "s.roomChampions.length === 2 && s.roomChampions.every(function (c) { return c === 'LEE_SIN'; })");

    // Bảng ngọc: mở rồi cuộn xuống cuối cột hệ phụ để chụp ba hàng mảnh chỉ số (--shard-hover x,y là toạ độ trên ảnh 1280 x 720 của một mảnh để rê chuột vào).
    await send(alice, 'TestSetRunes', '8000');
    await alice.waitForTimeout(600);
    await send(alice, 'TestToggleRunes', '');
    await alice.waitForTimeout(900);
    await snap(alice, '01-bang-ngoc-dau');
    await alice.mouse.move(900, 420);
    for (let step = 0; step < 6; step++) {
        await alice.mouse.wheel(0, 900);
        await alice.waitForTimeout(150);
    }
    await alice.waitForTimeout(500);
    await snap(alice, '02-bang-ngoc-manh-chi-so');
    if (shardHover !== '') {
        const point = shardHover.split(',').map(Number);
        await alice.mouse.move(point[0] - 30, point[1] - 30);
        await alice.mouse.move(point[0], point[1], { steps: 10 });
        await alice.waitForTimeout(700);
        await snap(alice, '03-bang-ngoc-re-chuot', 300);
    }
    await send(alice, 'TestToggleRunes', '');
    await alice.waitForTimeout(400);

    await send(alice, 'TestReady', 'true');
    await send(bob, 'TestReady', 'true');
    await waitFor(alice, 'vào trận A', "s.screen === 'in-game' && s.myUnitId > 0");
    await waitFor(bob, 'vào trận B', "s.screen === 'in-game' && s.myUnitId > 0");
    await alice.waitForTimeout(2500);

    // Ra giữa đường nhưng ngoài tầm trụ (trụ xanh ở 1800 tầm 750; Alice ở 2750, Bob ở 3200) và làm xong trước khi lính giao tranh (khoảng phút thứ nhất).
    await send(alice, 'TestMove', JSON.stringify({ x: 2750, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 3200, y: 0 }));
    await waitFor(alice, 'Alice tới 2750', "s.myX > 2650");
    await waitFor(bob, 'Bob tới 3200', "s.myX < 3300");
    await alice.waitForTimeout(600);

    // Tốc Biến thật: tiến 250 đơn vị về phía đối thủ; kiểm tra tiếng và việc sự kiện tới tầng WebAudio.
    const before = await state(alice);
    const beforeProbe = await alice.evaluate('window.__audioStarts.length');
    await send(alice, 'TestFlash', JSON.stringify({ x: 3000, y: 0 }));
    await waitFor(alice, 'tiếng Tốc Biến', 's.soundsPlayed > ' + before.soundsPlayed);
    await snap(alice, '07-toc-bien-that', 0);
    const afterFlash = await state(alice);
    const afterFlashProbe = await alice.evaluate('window.__audioStarts');
    report.flash = { sounds: afterFlash.soundsPlayed - before.soundsPlayed, lastSound: afterFlash.lastSound, webAudioStarts: afterFlashProbe.length - beforeProbe, x: afterFlash.myX };
    await alice.waitForTimeout(1000);

    // Thiêu Đốt thật vào đối thủ (đã đứng trong tầm 600): kiểm tra tiếng, ảnh quả cầu lửa, lửa bám thân và máu đối thủ giảm dần vì cháy.
    const beforeIgnite = await state(alice);
    const igniteProbeBefore = await alice.evaluate('window.__audioStarts.length');
    await send(alice, 'TestIgnite', '');
    await waitFor(alice, 'tiếng Thiêu Đốt', 's.soundsPlayed > ' + beforeIgnite.soundsPlayed);
    await snap(alice, '08-thieu-dot-vua-nem', 0);
    const afterIgnite = await state(alice);
    await alice.waitForTimeout(1200);
    await snap(alice, '09-thieu-dot-lua-bam-than', 0);
    const burning = await state(alice);
    await alice.waitForTimeout(3500);
    await snap(alice, '10-thieu-dot-cuoi-chu-ky', 0);
    const ended = await state(alice);
    const bobState = await state(bob);
    report.ignite = {
        sounds: afterIgnite.soundsPlayed - beforeIgnite.soundsPlayed,
        lastSound: afterIgnite.lastSound,
        webAudioStarts: (await alice.evaluate('window.__audioStarts.length')) - igniteProbeBefore,
        enemyHealthAtCast: beforeIgnite.enemyHealth,
        enemyHealthWhileBurning: burning.enemyHealth,
        enemyHealthAfter: ended.enemyHealth,
        bobSoundsTotal: bobState.soundsPlayed
    };
    report.allWebAudioStarts = await alice.evaluate('window.__audioStarts');

    // Hiệu ứng dựng sẵn (lặp, giữ 45 giây của trò chơi): Tốc Biến, quả cầu lửa, lửa bám thân. Chụp ba lần.
    await send(alice, 'TestShowSpellEffects', '45');
    await snap(alice, '04-phep-dung-san-a', 400);
    await snap(alice, '05-phep-dung-san-b', 400);
    await snap(alice, '06-phep-dung-san-c', 400);
    ok = true;
} catch (error) {
    console.log('LỖI: ' + error.message);
} finally {
    await browser.close();
}
console.log(JSON.stringify({ ok: ok, report: report, exported: exported, errors: errors }, null, 1));
process.exit(ok ? 0 : 1);
