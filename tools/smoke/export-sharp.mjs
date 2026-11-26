// Quay nét cao (ảnh PNG không nén, khung 1280 x 720) hiệu ứng chiêu trong trận thật, chạy ngầm bằng Chromium không giao diện:
// Alice dùng champA, Bob dùng champB, cả hai ra giữa làn (6900 và 7350), Alice học chiêu `skill` rồi tung vào Bob; quay `seconds` giây bằng
// Page.startScreencast định dạng png (không mất chi tiết như jpeg) và lưu NNN.png, kèm ảnh cắt phóng 2 lần quanh hai tướng.
// Cách gọi: node export-sharp.mjs --url http://localhost:8080 --invites A,B --out <thư mục> [--champA LEE_SIN] [--champB ZED] [--skill Q] [--seconds 2.5]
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
const champA = arg('--champA', 'LEE_SIN');
const champB = arg('--champB', 'ZED');
const skill = arg('--skill', 'Q');
const seconds = Number(arg('--seconds', '2.5'));
const timeoutMs = 300000;
const runId = Date.now().toString(36).slice(-6);
fs.mkdirSync(outDir, { recursive: true });

const browser = await chromium.launch({ headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
const errors = [];

async function open(label) {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', function (e) { errors.push(label + ': ' + e.message); });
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

let ok = false;
let count = 0;
try {
    const alice = await open('A');
    const bob = await open('B');
    await waitFor(alice, 'login A', "s.screen === 'login'");
    await waitFor(bob, 'login B', "s.screen === 'login'");
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'netA_' + runId, password: 'export_password_1', inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'netB_' + runId, password: 'export_password_1', inviteCode: invites[1] }));
    await waitFor(alice, 'lobby A', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'lobby B', "s.screen === 'lobby' && s.connected");
    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Phong net ' + runId, isPrivate: true, firstBlood: false, creepScore100: false, firstTower: true }));
    const created = await waitFor(alice, 'room A', "s.screen === 'room' && s.roomCode && s.roomPlayers === 1");
    await send(bob, 'TestJoinRoom', created.roomCode.toLowerCase());
    await waitFor(alice, 'room full', "s.roomPlayers === 2 && s.roomState === 'FULL'");
    await send(alice, 'TestPick', champA);
    await send(bob, 'TestPick', champB);
    await waitFor(alice, 'picks', "s.roomChampions.indexOf('" + champA + "') >= 0 && s.roomChampions.indexOf('" + champB + "') >= 0");
    await alice.waitForTimeout(1500);
    await send(alice, 'TestReady', 'true');
    await send(bob, 'TestReady', 'true');
    await waitFor(alice, 'vào trận A', "s.screen === 'in-game' && s.myUnitId > 0");
    await waitFor(bob, 'vào trận B', "s.screen === 'in-game' && s.myUnitId > 0");
    await send(alice, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 7350, y: 0 }));
    await waitFor(alice, 'Alice tới 6900', "s.myX > 6850");
    await waitFor(bob, 'Bob tới 7350', "s.myX < 7400");
    await send(alice, 'TestLevelUp', skill);
    await alice.waitForTimeout(600);

    const client = await alice.context().newCDPSession(alice);
    client.on('Page.screencastFrame', function (event) {
        fs.writeFileSync(outDir + '/' + String(count).padStart(3, '0') + '.png', Buffer.from(event.data, 'base64'));
        count++;
        client.send('Page.screencastFrameAck', { sessionId: event.sessionId }).catch(function () { });
    });
    await client.send('Page.startScreencast', { format: 'png', everyNthFrame: 1, maxWidth: 1280, maxHeight: 720 });
    await send(alice, 'TestCastAtEnemy', skill);
    await alice.waitForTimeout(seconds * 1000);
    await client.send('Page.stopScreencast');
    ok = true;
} catch (error) {
    console.log('LỖI: ' + error.message);
} finally {
    await browser.close();
}
console.log(JSON.stringify({ ok: ok, frames: count, errors: errors }));
process.exit(ok ? 0 : 1);
