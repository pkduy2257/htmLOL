// Smoke test cho bản web, chạy trong Chromium không giao diện, không mở cửa sổ nào.
// Hai người chơi mở hai trang: đăng ký bằng mã mời, A tạo phòng riêng tư, B vào bằng mã,
// cả hai chọn Lee Sin và sẵn sàng, chờ phòng vào trận, A chat và B nhận được tin.
// Trạng thái đọc từ window.__moba (MobaStatus.jslib); thao tác gửi qua window.__mobaTest (TestBridge.cs).
// Cách gọi: node smoke.mjs --url http://localhost:8080 --invites MA1,MA2 --timeout-seconds 180
// Thoát mã 0 khi đạt, 1 khi không đạt. Thư mục trình duyệt lấy từ biến PLAYWRIGHT_BROWSERS_PATH.
import { chromium } from 'playwright-core';

function readArgument(name, fallback) {
    const index = process.argv.indexOf(name);
    if (index >= 0 && index + 1 < process.argv.length) {
        return process.argv[index + 1];
    }
    return fallback;
}

const baseUrl = readArgument('--url', 'http://localhost:8080');
const invites = readArgument('--invites', '').split(',');
const timeoutSeconds = Number(readArgument('--timeout-seconds', '180'));
const runId = Date.now().toString(36).slice(-6);
const steps = [];

if (invites.length < 2 || invites[0].length === 0) {
    console.log(JSON.stringify({ passed: false, error: 'Cần 2 mã mời qua --invites.' }));
    process.exit(1);
}

// Máy chạy test có thể không có GPU: dùng SwiftShader để WebGL 2 vẫn chạy được bằng CPU.
const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
});

const pageErrors = [];

async function openPlayer(label) {
    const context = await browser.newContext();
    const page = await context.newPage();
    page.on('pageerror', function (error) {
        pageErrors.push(label + ': ' + error.message);
    });
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutSeconds * 1000 });
    return page;
}

async function waitFor(page, label, description, predicateSource) {
    const deadline = Date.now() + timeoutSeconds * 1000;
    while (Date.now() < deadline) {
        const state = await page.evaluate('window.__moba || null');
        const loadError = await page.evaluate('window.__mobaLoadError || null');
        if (loadError) {
            throw new Error(label + ': không tải được game: ' + loadError);
        }
        if (state !== null) {
            const predicate = new Function('s', 'return ' + predicateSource + ';');
            if (predicate(state)) {
                steps.push(label + ': ' + description);
                return state;
            }
        }
        if (pageErrors.length > 0) {
            throw new Error('Lỗi trang: ' + pageErrors.join(' | '));
        }
        await page.waitForTimeout(500);
    }
    const last = await page.evaluate('window.__moba || null');
    throw new Error(label + ': quá thời gian chờ "' + description + '", trạng thái cuối ' + JSON.stringify(last));
}

async function send(page, method, value) {
    await page.evaluate(function (args) {
        window.__mobaTest.send(args[0], args[1]);
    }, [method, value]);
}

let passed = false;
let failure = null;

try {
    const alice = await openPlayer('A');
    const bob = await openPlayer('B');
    await waitFor(alice, 'A', 'màn đăng nhập', "s.screen === 'login'");
    await waitFor(bob, 'B', 'màn đăng nhập', "s.screen === 'login'");

    const password = 'smoke_password_1';
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'smokeA_' + runId, password: password, inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'smokeB_' + runId, password: password, inviteCode: invites[1] }));
    await waitFor(alice, 'A', 'vào sảnh và kết nối WebSocket', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'B', 'vào sảnh và kết nối WebSocket', "s.screen === 'lobby' && s.connected");

    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Smoke ' + runId, isPrivate: true, firstBlood: true, creepScore100: true, firstTower: true }));
    const created = await waitFor(alice, 'A', 'tạo phòng riêng tư', "s.screen === 'room' && s.roomCode && s.roomPlayers === 1");

    await send(bob, 'TestJoinRoom', created.roomCode.toLowerCase());
    await waitFor(bob, 'B', 'vào phòng bằng mã', "s.screen === 'room' && s.roomPlayers === 2");
    await waitFor(alice, 'A', 'thấy người thứ hai vào', "s.roomPlayers === 2 && s.roomState === 'FULL'");

    await send(alice, 'TestPick', 'LEE_SIN');
    await send(bob, 'TestPick', 'LEE_SIN');
    await waitFor(alice, 'A', 'cả hai chọn Lee Sin', "s.roomChampions.length === 2 && s.roomChampions.every(function (c) { return c === 'LEE_SIN'; })");

    await send(alice, 'TestRoomChat', 'xin chao ' + runId);
    await waitFor(bob, 'B', 'nhận chat phòng', "s.lastChat === 'xin chao " + runId + "'");

    await send(alice, 'TestReady', 'true');
    await send(bob, 'TestReady', 'true');
    await waitFor(alice, 'A', 'đếm ngược rồi vào trận, nhận tướng của mình', "s.screen === 'in-game' && s.myUnitId > 0");
    await waitFor(bob, 'B', 'đếm ngược rồi vào trận, nhận tướng của mình', "s.screen === 'in-game' && s.myUnitId > 0");

    // Đầu trận đứng ở bệ đá: A mua Đoản kiếm (350 vàng), rồi bán lại nhận 70%.
    await waitFor(alice, 'A', 'đứng ở chỗ mua được', "s.myCanShop === true");
    await send(alice, 'TestBuy', '2');
    await waitFor(alice, 'A', 'mua Đoản kiếm, vàng còn 150', "s.myFirstItem === 2 && s.myGold <= 160");
    await send(alice, 'TestSell', '0');
    await waitFor(alice, 'A', 'bán lại, nhận 245 vàng', "s.myFirstItem === 0 && s.myGold >= 390");

    // Làn dài 144 m (trụ xanh 5320, trụ đỏ 9080, tầm 750; sông ở 7200): hai bên ra giữa đường, A ở 6900 và B ở 7350 (ngoài tầm trụ, cách 450),
    // A học Q và bắn trúng B, rồi Tốc Biến. Đợt lính đầu ra giây 20 và tới giữa làn khoảng giây 39.
    await send(alice, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 7350, y: 0 }));
    await waitFor(alice, 'A', 'đi ra giữa đường', "s.myX > 6800");
    await waitFor(bob, 'B', 'đi ra giữa đường', "s.myX < 7450");

    await send(alice, 'TestLevelUp', 'Q');
    await waitFor(alice, 'A', 'học Q bậc 1', "s.myQRank === 1");
    await send(alice, 'TestCastAtEnemy', 'Q');
    await waitFor(alice, 'A', 'dùng Q: tốn năng lượng, Q vào hồi chiêu', "s.myEnergy < 190 && s.myQCooldown > 0");
    await waitFor(bob, 'B', 'trúng Q, mất máu', "s.myHealth < 645");

    await send(alice, 'TestFlash', JSON.stringify({ x: 6500, y: 0 }));
    await waitFor(alice, 'A', 'Tốc Biến lùi về', "s.myX < 6700");

    await send(alice, 'TestMove', JSON.stringify({ x: 6900, y: 0 }));
    await waitFor(alice, 'A', 'thấy đợt lính đầu', "s.visibleMinions > 0");

    // Đánh lính đối phương gần nhất, nhắc lại mỗi 2 giây (lính chết hoặc đổi chỗ) tới khi ăn được một lính.
    const csDeadline = Date.now() + 120000;
    let state = null;
    while (Date.now() < csDeadline) {
        await send(alice, 'TestAttackNearestMinion', '');
        await alice.waitForTimeout(2000);
        state = await alice.evaluate('window.__moba || null');
        if (state !== null && state.myCreepScore >= 1) {
            break;
        }
    }
    if (state === null || state.myCreepScore < 1) {
        throw new Error('A: không ăn được lính nào sau 2 phút, trạng thái cuối ' + JSON.stringify(state));
    }
    steps.push('A: ăn được lính (' + state.myCreepScore + ' lính, ' + state.myGold + ' vàng, cấp ' + state.myLevel + ')');
    await waitFor(alice, 'A', 'vàng tăng so với 500 ban đầu', "s.myGold > 500");

    // A rời phòng giữa trận là đầu hàng: B thắng, A về sảnh, B thành chủ phòng.
    await send(alice, 'TestLeaveRoom', '');
    await waitFor(alice, 'A', 'đầu hàng, về sảnh', "s.screen === 'lobby'");
    await waitFor(bob, 'B', 'thắng do đối thủ đầu hàng, phòng mở lại', "s.matchResult === 'THẮNG' && s.screen === 'room' && s.roomPlayers === 1 && s.roomState === 'WAITING'");

    // Hồ sơ lưu đúng kết quả: A thua 1 trận.
    await send(alice, 'TestOpenProfile', '');
    await waitFor(alice, 'A', 'hồ sơ ghi 0 thắng, 1 thua', "s.screen === 'profile' && s.profileWins === 0 && s.profileLosses === 1");

    passed = true;
}
catch (error) {
    failure = error.message;
}
finally {
    await browser.close();
}

console.log(JSON.stringify({ passed: passed, steps: steps, failure: failure, pageErrors: pageErrors }));
if (passed) {
    process.exit(0);
}
process.exit(1);
