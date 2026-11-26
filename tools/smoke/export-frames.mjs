// Quay ngầm chuỗi khung hình (Chromium không giao diện, không mở cửa sổ nào) để xem hiệu ứng ngắn của từng chiêu: dùng Page.startScreencast của trình duyệt
// thay cho chụp từng ảnh một (chụp tay quá chậm so với hiệu ứng chỉ sống 0,4 giây). Mỗi lượt lưu các khung .jpg vào <out>/<tên>/; ghép bảng bằng Python sau đó.
//  - Yasuo (Alice): lần lượt sáu chiêu dựng sẵn tại bệ đá, Hồi Máu dựng sẵn;
//  - Zed (Bob): sáu chiêu dựng sẵn tại bệ đá;
//  - thật giữa làn: Zed Q rồi Yasuo Q.
// Cách gọi: node export-frames.mjs --url http://localhost:8080 --invites A,B --out <thư mục> [--only yasuo:3,zed:0,heal,real] [--champA YASUO] [--champB ZED]
//   champA/champB đổi tướng của Alice/Bob (ví dụ LEE_SIN); thư mục ra vẫn mang tên yasuo-chieu-N (Alice) và zed-chieu-N (Bob).
//   --only chỉ quay các mục nêu: yasuo:<số chiêu 0-5>, zed:<số chiêu 0-5>, heal, real (chơi thật); bỏ trống thì quay tất cả.
import { chromium } from 'file:///D:/github-code/game%20test/tools/smoke/node_modules/playwright-core/index.mjs';
import fs from 'node:fs';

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
const timeoutMs = Number(arg('--timeout', '300000'));
const champA = arg('--champA', 'YASUO');
const champB = arg('--champB', 'ZED');
const only = arg('--only', '').split(',').filter(function (item) { return item !== ''; });
function wanted(token) {
    return only.length === 0 || only.indexOf(token) >= 0;
}
const runId = Date.now().toString(36).slice(-6);

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
});
const errors = [];
const saved = {};

async function open(label) {
    const context = await browser.newContext({ viewport: { width: 960, height: 540 } });
    const page = await context.newPage();
    page.on('pageerror', function (e) { errors.push(label + ': ' + e.message); });
    page.on('console', function (m) {
        if (m.type() === 'error') {
            errors.push(label + ' console: ' + m.text());
        }
    });
    page.on('response', function (response) {
        if (response.status() >= 400) {
            errors.push(label + ' HTTP ' + response.status() + ' ' + response.request().method() + ' ' + response.url());
        }
    });
    await page.goto(baseUrl + '/?test=1&mute=1', { waitUntil: 'load', timeout: timeoutMs });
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

/** Quay seconds giây khung hình của trang, lưu vào <out>/<name>/NN.jpg; trả về số khung. */
async function record(page, name, seconds, action) {
    const folder = outDir + '/' + name;
    fs.mkdirSync(folder, { recursive: true });
    const client = await page.context().newCDPSession(page);
    let count = 0;
    client.on('Page.screencastFrame', function (event) {
        fs.writeFileSync(folder + '/' + String(count).padStart(3, '0') + '.jpg', Buffer.from(event.data, 'base64'));
        count++;
        client.send('Page.screencastFrameAck', { sessionId: event.sessionId }).catch(function () { });
    });
    await client.send('Page.startScreencast', { format: 'jpeg', quality: 90, everyNthFrame: 1 });
    if (action) {
        await action();
    }
    await page.waitForTimeout(seconds * 1000);
    await client.send('Page.stopScreencast');
    await client.detach().catch(function () { });
    saved[name] = count;
    console.log('đã quay ' + name + ': ' + count + ' khung');
    return count;
}

let ok = false;
try {
    const alice = await open('A');
    const bob = await open('B');
    await waitFor(alice, 'login A', "s.screen === 'login'");
    await waitFor(bob, 'login B', "s.screen === 'login'");
    const pw = 'export_password_1';
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'khungA_' + runId, password: pw, inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'khungB_' + runId, password: pw, inviteCode: invites[1] }));
    await waitFor(alice, 'lobby A', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'lobby B', "s.screen === 'lobby' && s.connected");
    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Phong khung ' + runId, isPrivate: true, firstBlood: false, creepScore100: false, firstTower: true }));
    const created = await waitFor(alice, 'room A', "s.screen === 'room' && s.roomCode && s.roomPlayers === 1");
    await send(bob, 'TestJoinRoom', created.roomCode.toLowerCase());
    await waitFor(bob, 'room B', "s.screen === 'room' && s.roomPlayers === 2");
    await waitFor(alice, 'room full', "s.roomPlayers === 2 && s.roomState === 'FULL'");
    await send(alice, 'TestPick', champA);
    await send(bob, 'TestPick', champB);
    await waitFor(alice, 'picks', "s.roomChampions.indexOf('" + champA + "') >= 0 && s.roomChampions.indexOf('" + champB + "') >= 0");
    await send(alice, 'TestSpells', JSON.stringify({ spellD: 'HEAL', spellF: 'FLASH' }));
    // Đổi phép bỏ trạng thái sẵn sàng của chính người đó (như đổi tướng), nên phải đợi máy chủ xử lý xong rồi mới bấm sẵn sàng; máy chậm vì dựng hình mềm thì cần vài giây.
    await alice.waitForTimeout(3500);
    await send(alice, 'TestReady', 'true');
    await send(bob, 'TestReady', 'true');
    await waitFor(alice, 'vào trận A', "s.screen === 'in-game' && s.myUnitId > 0");
    await waitFor(bob, 'vào trận B', "s.screen === 'in-game' && s.myUnitId > 0");
    await alice.waitForTimeout(2500);

    // Hiệu ứng dựng sẵn tại bệ đá: mỗi chiêu quay 2,4 giây.
    for (let step = 0; step < 6; step++) {
        if (wanted('yasuo:' + step)) {
            await record(alice, 'yasuo-chieu-' + (step + 1), 2.4, async function () { await send(alice, 'TestShowChampion', '3,' + step); });
        }
    }
    for (let step = 0; step < 6; step++) {
        if (wanted('zed:' + step)) {
            await record(bob, 'zed-chieu-' + (step + 1), 2.4, async function () { await send(bob, 'TestShowChampion', '3,' + step); });
        }
    }
    if (wanted('heal')) {
        await record(alice, 'hoi-mau', 3, async function () { await send(alice, 'TestShowHeal', '3'); });
    }
    if (!wanted('real')) {
        ok = true;
        throw new Error('__done__');
    }

    // Chơi thật giữa làn: Yasuo ở 6900, Zed ở 7350 (đợt lính đầu tới giữa làn khoảng giây 39).
    await send(alice, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 7350, y: 0 }));
    await waitFor(alice, 'Alice tới 6900', "s.myX > 6800");
    await waitFor(bob, 'Bob tới 7350', "s.myX < 7450");
    await send(alice, 'TestLevelUp', 'Q');
    await send(bob, 'TestLevelUp', 'Q');
    await alice.waitForTimeout(400);
    await record(alice, 'that-zed-q', 2.2, async function () { await send(bob, 'TestCastAtEnemy', 'Q'); });
    await record(alice, 'that-yasuo-q', 2.2, async function () { await send(alice, 'TestCastAtEnemy', 'Q'); });
    ok = true;
} catch (error) {
    if (error.message !== '__done__') {
        console.log('LỖI: ' + error.message);
    }
} finally {
    await browser.close();
}
console.log(JSON.stringify({ ok: ok, saved: saved, errors: errors }, null, 1));
process.exit(ok ? 0 : 1);
