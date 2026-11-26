// Chụp ngầm tỉ lệ tướng, lính, trụ trong trận thật (Chromium không giao diện, không mở cửa sổ nào): Yasuo (Alice, phe xanh) và Zed (Bob, phe đỏ)
// đứng cạnh trụ nhà mình khi đợt lính đầu tới, rồi cùng ra giữa làn đối mặt. Mỗi cảnh lưu một ảnh 1280 x 720 để so chiều cao tướng với lính và trụ.
// Cách gọi: node export-proportions.mjs --url http://localhost:8080 --invites A,B --out <thư mục>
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
const saved = [];

async function open(label) {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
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

async function waitFor(page, description, source, limitMs) {
    const deadline = Date.now() + (limitMs || timeoutMs);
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

async function shot(page, name) {
    await page.screenshot({ path: outDir + '/' + name + '.png', timeout: 180000 });
    saved.push(name);
    console.log('đã chụp ' + name);
}

let ok = false;
try {
    const alice = await open('A');
    const bob = await open('B');
    await waitFor(alice, 'login A', "s.screen === 'login'");
    await waitFor(bob, 'login B', "s.screen === 'login'");
    const pw = 'export_password_1';
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'tyleA_' + runId, password: pw, inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'tyleB_' + runId, password: pw, inviteCode: invites[1] }));
    await waitFor(alice, 'lobby A', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'lobby B', "s.screen === 'lobby' && s.connected");
    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Phong ty le ' + runId, isPrivate: true, firstBlood: false, creepScore100: false, firstTower: true }));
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

    // Trụ xanh ở 5320, trụ đỏ ở 9080 (tầm 750); đứng sau trụ về phía nhà mình để trụ không bắn nhầm.
    await send(alice, 'TestMove', JSON.stringify({ x: 4850, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 9550, y: 0 }));
    await waitFor(alice, 'Alice tới trụ xanh', "s.myX > 4800");
    await waitFor(bob, 'Bob tới trụ đỏ', "s.myX < 9600");
    await alice.waitForTimeout(800);
    await shot(alice, 'tru-xanh-yasuo-0');
    await shot(bob, 'tru-do-zed-0');

    // Đợi đợt lính đầu tới gần rồi chụp lại (đợt đầu ra khoảng giây 20).
    try {
        await waitFor(alice, 'lính hiện ra gần Alice', "s.visibleMinions >= 2", 60000);
    } catch (error) {
        console.log('chưa thấy lính gần Alice: ' + error.message);
    }
    await shot(alice, 'tru-xanh-yasuo-linh');
    try {
        await waitFor(bob, 'lính hiện ra gần Bob', "s.visibleMinions >= 2", 60000);
    } catch (error) {
        console.log('chưa thấy lính gần Bob: ' + error.message);
    }
    await shot(bob, 'tru-do-zed-linh');

    // Cùng ra giữa làn đối mặt (Yasuo 6900, Zed 7350).
    await send(alice, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 7350, y: 0 }));
    await waitFor(alice, 'Alice tới 6900', "s.myX > 6800");
    await waitFor(bob, 'Bob tới 7350', "s.myX < 7450");
    await alice.waitForTimeout(600);
    await shot(alice, 'doi-mat-tu-yasuo');
    await shot(bob, 'doi-mat-tu-zed');
    ok = true;
} catch (error) {
    console.log('LỖI: ' + error.message);
} finally {
    await browser.close();
}
console.log(JSON.stringify({ ok: ok, saved: saved, errors: errors }, null, 1));
process.exit(ok ? 0 : 1);
