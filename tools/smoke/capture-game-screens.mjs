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
const outDir = arg('--out', 'artifacts/screenshots');
const timeoutMs = Number(arg('--timeout', '180000'));
const runId = Date.now().toString(36).slice(-6);

fs.mkdirSync(outDir, { recursive: true });

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
});

const errors = [];
const exported = [];

async function open(label) {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', (e) => errors.push(label + ': ' + e.message));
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
        await page.waitForTimeout(400);
    }
    throw new Error('Quá thời gian chờ: ' + description);
}

async function send(page, method, value) {
    await page.evaluate((a) => { window.__mobaTest.send(a[0], a[1]); }, [method, value]);
}

async function snap(page, name) {
    await page.waitForTimeout(600);
    const dest = path.join(outDir, name + '.png');
    await page.screenshot({ path: dest });
    exported.push(dest);
    console.log('Đã chụp: ' + dest);
}

let ok = false;
try {
    const alice = await open('A');
    const bob = await open('B');

    await waitFor(alice, 'login A', "s.screen === 'login'");
    await waitFor(bob, 'login B', "s.screen === 'login'");
    await snap(alice, '01-dang-nhap');

    const pw = 'pass_snap_' + runId;
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'snapA_' + runId, password: pw, inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'snapB_' + runId, password: pw, inviteCode: invites[1] }));

    await waitFor(alice, 'lobby A', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'lobby B', "s.screen === 'lobby' && s.connected");

    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Phong Chup ' + runId, isPrivate: true, firstBlood: false, creepScore100: false, firstTower: true }));
    const created = await waitFor(alice, 'room A', "s.screen === 'room' && s.roomCode && s.roomPlayers === 1");

    await send(bob, 'TestJoinRoom', created.roomCode.toLowerCase());
    await waitFor(bob, 'room B', "s.screen === 'room' && s.roomPlayers === 2");
    await waitFor(alice, 'room full', "s.roomPlayers === 2 && s.roomState === 'FULL'");

    await send(alice, 'TestPick', 'LEE_SIN');
    await send(bob, 'TestPick', 'YASUO');
    await waitFor(alice, 'picks', "s.roomChampions.length === 2");
    await snap(alice, '02-phong-chon-tuong');

    // Bảng ngọc
    await send(alice, 'TestSetRunes', '8000');
    await alice.waitForTimeout(500);
    await send(alice, 'TestToggleRunes', '');
    await alice.waitForTimeout(800);
    await snap(alice, '03-bang-ngoc');
    await send(alice, 'TestToggleRunes', '');
    await alice.waitForTimeout(400);

    // Vào trận
    await send(alice, 'TestReady', 'true');
    await send(bob, 'TestReady', 'true');
    await waitFor(alice, 'vào trận A', "s.screen === 'in-game' && s.myUnitId > 0");
    await waitFor(bob, 'vào trận B', "s.screen === 'in-game' && s.myUnitId > 0");

    await alice.waitForTimeout(3000);
    // Bệ đá hồi máu và Nexus Xanh (ở x = 80)
    await snap(alice, '04-be-hoi-mau-nexus-xanh-3d');

    // Nhà lính Inhibitor Xanh (khoảng x = 2400)
    await send(alice, 'TestMove', JSON.stringify({ x: 2400, y: 0 }));
    await waitFor(alice, 'tới nhà lính xanh', "s.myX > 2200");
    await alice.waitForTimeout(1000);
    await snap(alice, '05-nha-linh-inhibitor-xanh-3d');

    // Trụ xanh (khoảng x = 5000)
    await send(alice, 'TestMove', JSON.stringify({ x: 5000, y: 0 }));
    await waitFor(alice, 'tới trụ xanh', "s.myX > 4800");
    await alice.waitForTimeout(1000);
    await snap(alice, '06-tru-xanh-3d');

    // Giữa sông (khoảng x = 6900 cho Alice, 7400 cho Bob)
    await send(alice, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 7400, y: 0 }));
    await waitFor(alice, 'Alice giữa sông', "s.myX > 6700");
    await waitFor(bob, 'Bob giữa sông', "s.myX < 7600");
    await alice.waitForTimeout(2000);
    await snap(alice, '07-giua-song-giao-tranh');

    // Tung chiêu Q
    await send(alice, 'TestLevelUp', 'Q');
    await waitFor(alice, 'học Q', "s.myQRank === 1");
    await send(alice, 'TestCastAtEnemy', 'Q');
    await alice.waitForTimeout(250);
    await snap(alice, '08-tung-chieu-q-song-am');
    await alice.waitForTimeout(1200);

    // Bảng điểm TAB
    await alice.keyboard.down('Tab');
    await alice.waitForTimeout(800);
    await snap(alice, '09-bang-diem-tab');
    await alice.keyboard.up('Tab');
    await alice.waitForTimeout(400);

    // Về bệ đá mua đồ và chụp cửa hàng
    await send(alice, 'TestMove', JSON.stringify({ x: 300, y: 0 }));
    await waitFor(alice, 'về bệ đá', "s.myCanShop");
    await alice.waitForTimeout(800);
    await alice.keyboard.press('KeyP');
    await alice.waitForTimeout(900);
    await snap(alice, '10-cua-hang-trang-bi');
    await alice.keyboard.press('KeyP');
    await alice.waitForTimeout(400);

    // Hoạt ảnh biến về Recall
    await send(alice, 'TestRecall', '');
    await alice.waitForTimeout(800);
    await snap(alice, '11-bien-ve-recall');

    // Chụp góc nhìn của Bob (Phe đỏ, gần trụ đỏ khoảng x = 9300)
    await send(bob, 'TestMove', JSON.stringify({ x: 9300, y: 0 }));
    await waitFor(bob, 'Bob tới trụ đỏ', "s.myX > 9000");
    await bob.waitForTimeout(1000);
    await snap(bob, '12-tru-do-chaos-3d');

    // Nhà lính Inhibitor Đỏ (khoảng x = 12000)
    await send(bob, 'TestMove', JSON.stringify({ x: 12000, y: 0 }));
    await waitFor(bob, 'Bob tới nhà lính đỏ', "s.myX > 11800");
    await bob.waitForTimeout(1000);
    await snap(bob, '13-nha-linh-inhibitor-do-3d');

    // Nhà chính Nexus Đỏ tại căn cứ (khoảng x = 14300)
    await send(bob, 'TestMove', JSON.stringify({ x: 14300, y: 0 }));
    await waitFor(bob, 'Bob về căn cứ đỏ', "s.myX > 14100");
    await bob.waitForTimeout(1500);
    await snap(bob, '14-be-hoi-mau-nexus-do-3d');

    ok = true;
} catch (e) {
    console.error('Lỗi khi chụp màn hình:', e.message);
} finally {
    await browser.close();
}

console.log(JSON.stringify({ ok, exported, errors }));
process.exit(ok ? 0 : 1);
