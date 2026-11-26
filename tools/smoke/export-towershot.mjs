// Quay ngầm cảnh trụ xanh bắn tướng đỏ (Chromium không giao diện, không mở cửa sổ nào) để kiểm tra đạn trụ bay ra từ tinh thể:
// Alice (Yasuo, phe xanh) đứng sau trụ xanh, Bob (Zed, phe đỏ) đứng trong tầm bắn của trụ khi chưa có lính tới. Dùng Page.startScreencast
// nên chỉ bắt được vài khung mỗi giây trên máy chậm; lưu các khung .jpg vào <out>/<tên>/NNN.jpg và một ảnh chụp thường ở cuối.
// Cách gọi: node export-towershot.mjs --url http://localhost:8080 --invites A,B --out <thư mục>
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
const runId = Date.now().toString(36).slice(-6);
fs.mkdirSync(outDir, { recursive: true });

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
        if (/Exception|NullReference|error CS/.test(m.text()) && m.type() !== 'error') {
            errors.push(label + ' ' + m.type() + ': ' + m.text().slice(0, 400));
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
    await client.send('Page.startScreencast', { format: 'jpeg', quality: 92, everyNthFrame: 1 });
    if (action) {
        await action();
    }
    await page.waitForTimeout(seconds * 1000);
    await client.send('Page.stopScreencast');
    await client.detach().catch(function () { });
    saved[name] = count;
    console.log('đã quay ' + name + ': ' + count + ' khung');
}

let ok = false;
try {
    const alice = await open('A');
    const bob = await open('B');
    await waitFor(alice, 'login A', "s.screen === 'login'");
    await waitFor(bob, 'login B', "s.screen === 'login'");
    const pw = 'export_password_1';
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'banA_' + runId, password: pw, inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'banB_' + runId, password: pw, inviteCode: invites[1] }));
    await waitFor(alice, 'lobby A', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'lobby B', "s.screen === 'lobby' && s.connected");
    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Phong tru ban ' + runId, isPrivate: true, firstBlood: false, creepScore100: false, firstTower: true }));
    const created = await waitFor(alice, 'room A', "s.screen === 'room' && s.roomCode && s.roomPlayers === 1");
    await send(bob, 'TestJoinRoom', created.roomCode.toLowerCase());
    await waitFor(bob, 'room B', "s.screen === 'room' && s.roomPlayers === 2");
    await waitFor(alice, 'room full', "s.roomPlayers === 2 && s.roomState === 'FULL'");
    await send(alice, 'TestPick', 'YASUO');
    await send(bob, 'TestPick', 'ZED');
    await waitFor(alice, 'picks', "s.roomChampions.indexOf('YASUO') >= 0 && s.roomChampions.indexOf('ZED') >= 0");
    await alice.waitForTimeout(1500);
    await send(alice, 'TestReady', 'true');
    await send(bob, 'TestReady', 'true');
    await waitFor(alice, 'vào trận A', "s.screen === 'in-game' && s.myUnitId > 0");
    await waitFor(bob, 'vào trận B', "s.screen === 'in-game' && s.myUnitId > 0");

    // Trụ xanh ở 5320, tầm 750: Alice đứng sau trụ (4650), Bob vào tầm (5750).
    await send(alice, 'TestMove', JSON.stringify({ x: 4650, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 5750, y: 0 }));
    await waitFor(alice, 'Alice tới 4650', "s.myX > 4600");
    await waitFor(bob, 'Bob tới 5750', "s.myX < 5800");
    await record(alice, 'ban-tru', 5, null);
    await alice.screenshot({ path: outDir + '/tru-ban-cuoi.png', timeout: 180000 });
    ok = true;
} catch (error) {
    console.log('LỖI: ' + error.message);
} finally {
    await browser.close();
}
console.log(JSON.stringify({ ok: ok, saved: saved, errors: errors }, null, 1));
process.exit(ok ? 0 : 1);
