// Chụp ngầm hướng nhìn của tướng có tờ khung 3D nhiều hướng (Chromium không giao diện, không mở cửa sổ nào): Alice (Yasuo) lần lượt đi theo tám hướng
// trên màn hình rồi đứng lại, mỗi lần chụp một ô quanh tướng (camera bám tướng nên tướng luôn ở giữa màn hình).
// Hệ trục: X của luật chơi chéo lên phải trên màn hình, Y chéo lên trái (WorldScale), nên tám vector (x, y) dưới đây ứng với các hướng màn hình:
//   (-1,-1) xuống · (0,-1) chếch phải gần · (1,-1) phải · (1,0) chếch phải xa · (1,1) lên · (0,1) chếch trái xa · (-1,1) trái · (-1,0) chếch trái gần.
// Cách gọi: node export-directions.mjs --url http://localhost:8080 --invites A,B --out <thư mục>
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

async function waitFor(page, description, source, limitMs) {
    const deadline = Date.now() + (limitMs || timeoutMs);
    const predicate = new Function('s', 'return ' + source + ';');
    while (Date.now() < deadline) {
        const state = await page.evaluate('window.__moba || null');
        if (state !== null && predicate(state)) {
            return state;
        }
        await page.waitForTimeout(250);
    }
    throw new Error('quá thời gian chờ: ' + description);
}

async function send(page, method, value) {
    await page.evaluate(function (a) { window.__mobaTest.send(a[0], a[1]); }, [method, value]);
}

let ok = false;
try {
    const alice = await open('A');
    const bob = await open('B');
    await waitFor(alice, 'login A', "s.screen === 'login'");
    await waitFor(bob, 'login B', "s.screen === 'login'");
    const pw = 'export_password_1';
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'hgA_' + runId, password: pw, inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'hgB_' + runId, password: pw, inviteCode: invites[1] }));
    await waitFor(alice, 'lobby A', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'lobby B', "s.screen === 'lobby' && s.connected");
    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Phong huong ' + runId, isPrivate: true, firstBlood: false, creepScore100: false, firstTower: true }));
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

    // Alice ra bãi trống giữa làn, Bob ở yên bệ đá xa để không vướng cảnh.
    await send(alice, 'TestMove', JSON.stringify({ x: 3000, y: 0 }));
    await waitFor(alice, 'Alice tới 3000', "s.myX > 2950");
    await alice.waitForTimeout(600);

    const vectors = [[-1, -1], [0, -1], [1, -1], [1, 0], [1, 1], [0, 1], [-1, 1], [-1, 0]];
    const names = ['0-xuong', '1-chep-phai-gan', '2-phai', '3-chep-phai-xa', '4-len', '5-chep-trai-xa', '6-trai', '7-chep-trai-gan'];
    let x = 3000;
    let y = 0;
    for (let k = 0; k < 8; k++) {
        const length = Math.sqrt(vectors[k][0] * vectors[k][0] + vectors[k][1] * vectors[k][1]);
        x += Math.round(260 * vectors[k][0] / length);
        y += Math.round(260 * vectors[k][1] / length);
        await send(alice, 'TestMove', JSON.stringify({ x: x, y: y }));
        await alice.waitForTimeout(1300);
        await alice.screenshot({ path: outDir + '/huong-' + names[k] + '.png', clip: { x: 380, y: 170, width: 200, height: 170 }, timeout: 120000 });
        saved.push(names[k]);
        console.log('đã chụp ' + names[k]);
    }
    ok = true;
} catch (error) {
    console.log('LỖI: ' + error.message);
} finally {
    await browser.close();
}
console.log(JSON.stringify({ ok: ok, saved: saved, errors: errors }, null, 1));
process.exit(ok ? 0 : 1);
