// Kiểm thử ngầm Yasuo, Zed, phép bổ trợ chọn được (Hồi Máu) và bảng âm lượng (Chromium không giao diện, không mở cửa sổ nào):
//  - phòng chờ: hàng chọn phép bổ trợ D/F, bảng âm lượng ba thanh;
//  - trận Yasuo (Alice, Hồi Máu + Tốc Biến) đấu Zed (Bob): hiệu ứng từng chiêu dựng sẵn, Phi Tiêu thật, Bão Kiếm thật, Hồi Máu thật (máu tăng, tiếng phát);
//  - hộp mô tả ô D và F, bảng điểm.
// Cách gọi: node export-champions.mjs --url http://localhost:8080 --invites A,B --out <thư mục>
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
const timeoutMs = Number(arg('--timeout', '300000'));
const runId = Date.now().toString(36).slice(-6);

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required']
});
const errors = [];
const exported = [];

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
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'tuongA_' + runId, password: pw, inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'tuongB_' + runId, password: pw, inviteCode: invites[1] }));
    await waitFor(alice, 'lobby A', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'lobby B', "s.screen === 'lobby' && s.connected");

    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Phong tuong ' + runId, isPrivate: true, firstBlood: false, creepScore100: false, firstTower: true }));
    const created = await waitFor(alice, 'room A', "s.screen === 'room' && s.roomCode && s.roomPlayers === 1");
    await send(bob, 'TestJoinRoom', created.roomCode.toLowerCase());
    await waitFor(bob, 'room B', "s.screen === 'room' && s.roomPlayers === 2");
    await waitFor(alice, 'room full', "s.roomPlayers === 2 && s.roomState === 'FULL'");

    // Phòng chờ: chọn Yasuo (Hồi Máu ở D, Tốc Biến ở F) và Zed (phép mặc định).
    await send(alice, 'TestPick', 'YASUO');
    await send(bob, 'TestPick', 'ZED');
    await waitFor(alice, 'picks', "s.roomChampions.length === 2 && s.roomChampions.indexOf('YASUO') >= 0 && s.roomChampions.indexOf('ZED') >= 0");
    await snap(alice, '01-phong-cho-phep-mac-dinh', 600);
    await send(alice, 'TestSpells', JSON.stringify({ spellD: 'HEAL', spellF: 'FLASH' }));
    await alice.waitForTimeout(800);
    await snap(alice, '02-phong-cho-chon-hoi-mau', 400);

    // Bảng âm lượng: mở với các mức 60%, 100%, 35% rồi chụp; sau đó trả về mức dễ nghe.
    await send(alice, 'TestVolume', JSON.stringify({ open: true, master: 0.6, effects: 1, voice: 0.35 }));
    await alice.waitForTimeout(500);
    await snap(alice, '03-bang-am-luong', 300);
    const volumeState = await state(alice);
    report.volume = { master: volumeState.volumeMaster, effects: volumeState.volumeEffects, voice: volumeState.volumeVoice };
    await send(alice, 'TestVolume', JSON.stringify({ open: false, master: 0.8, effects: 1, voice: 1 }));

    await send(alice, 'TestReady', 'true');
    await send(bob, 'TestReady', 'true');
    await waitFor(alice, 'vào trận A', "s.screen === 'in-game' && s.myUnitId > 0");
    await waitFor(bob, 'vào trận B', "s.screen === 'in-game' && s.myUnitId > 0");
    await alice.waitForTimeout(2000);
    await snap(alice, '04-tran-yasuo-hud', 0);
    await send(alice, 'TestShowTooltip', 'D');
    await alice.waitForTimeout(400);
    await snap(alice, '05-hop-mo-ta-hoi-mau', 0);
    await send(alice, 'TestShowTooltip', 'F');
    await alice.waitForTimeout(400);
    await snap(alice, '06-hop-mo-ta-toc-bien', 0);
    await send(alice, 'TestShowTooltip', 'none');

    // Hiệu ứng dựng sẵn của từng chiêu, làm ngay tại bệ đá (an toàn, chưa có lính): mỗi chiêu lặp riêng 5 giây rồi chụp hai lần.
    //   Yasuo (Alice): Q đâm, Q lốc xoáy, Q quét tròn, W Tường Gió, E, R. Zed (Bob): Q, W, E, R, W đổi chỗ, R đổi chỗ.
    for (let step = 0; step < 6; step++) {
        await send(alice, 'TestShowChampion', '6,' + step);
        await alice.waitForTimeout(450);
        await snap(alice, '10-yasuo-chieu-' + (step + 1) + 'a', 0);
        await snap(alice, '10-yasuo-chieu-' + (step + 1) + 'b', 350);
    }
    for (let step = 0; step < 6; step++) {
        await send(bob, 'TestShowChampion', '6,' + step);
        await bob.waitForTimeout(450);
        await snap(bob, '11-zed-chieu-' + (step + 1) + 'a', 0);
        await snap(bob, '11-zed-chieu-' + (step + 1) + 'b', 350);
    }
    await send(alice, 'TestShowHeal', '8');
    await alice.waitForTimeout(80);
    await snap(alice, '12-hoi-mau-dung-san-a', 0);
    await snap(alice, '13-hoi-mau-dung-san-b', 150);
    await alice.waitForTimeout(1500);

    // Ra giữa đường (làn dài 144 m: trụ xanh ở 5320, trụ đỏ ở 9080, tầm 750): Yasuo ở 6900, Zed ở 7350, cách 450 đơn vị, trong tầm Q của cả hai.
    // Đợt lính đầu ra lúc 20 giây và tới giữa đường sau chừng 19 giây nữa nên phần chơi thật phải xong trong khoảng đó.
    await send(alice, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 7350, y: 0 }));
    await waitFor(alice, 'Alice tới 6900', "s.myX > 6800");
    await waitFor(bob, 'Bob tới 7350', "s.myX < 7450");
    await send(alice, 'TestLevelUp', 'Q');
    await send(bob, 'TestLevelUp', 'Q');
    await alice.waitForTimeout(600);

    // Zed Q thật vào Yasuo (Phi Tiêu bay ngang đường), rồi chụp lúc phi tiêu còn bay và lúc trúng.
    const beforeHit = await state(alice);
    await send(bob, 'TestCastAtEnemy', 'Q');
    await bob.waitForTimeout(250);
    await snap(alice, '07-zed-q-phi-tieu-bay', 0);
    await alice.waitForTimeout(500);
    const afterHit = await state(alice);
    report.zedQ = { healthBefore: beforeHit.myHealth, healthAfter: afterHit.myHealth };

    // Hồi Máu thật của Yasuo: máu tăng và có tiếng.
    const beforeHeal = await state(alice);
    const healProbe = await alice.evaluate('window.__audioStarts.length');
    await send(alice, 'TestHeal', '');
    await waitFor(alice, 'tiếng Hồi Máu', 's.soundsPlayed > ' + beforeHeal.soundsPlayed);
    await snap(alice, '08-hoi-mau-that', 0);
    await alice.waitForTimeout(700);
    const afterHeal = await state(alice);
    report.heal = {
        healthBefore: beforeHeal.myHealth,
        healthAfter: afterHeal.myHealth,
        sounds: afterHeal.soundsPlayed - beforeHeal.soundsPlayed,
        lastSound: afterHeal.lastSound,
        webAudioStarts: (await alice.evaluate('window.__audioStarts.length')) - healProbe
    };

    // Yasuo Q thật (đâm thẳng) vào Zed.
    await send(alice, 'TestCastAtEnemy', 'Q');
    await alice.waitForTimeout(150);
    await snap(alice, '09-yasuo-q-dam', 0);
    await alice.waitForTimeout(700);

    // Bảng điểm (giữ Tab): hiện phép đã chọn của từng tướng.
    await alice.keyboard.down('Tab');
    await alice.waitForTimeout(500);
    await snap(alice, '14-bang-diem', 200);
    await alice.keyboard.up('Tab');
    report.allWebAudioStarts = await alice.evaluate('window.__audioStarts');
    ok = true;
} catch (error) {
    console.log('LỖI: ' + error.message);
} finally {
    await browser.close();
}
console.log(JSON.stringify({ ok: ok, report: report, exported: exported, errors: errors }, null, 1));
process.exit(ok ? 0 : 1);
