// Xuất ảnh các màn của bản web với bản đồ pixel làm mặt đất (Chromium không giao diện, không mở cửa sổ nào): đăng nhập, phòng chọn tướng,
// bệ hồi máu, trụ, giao tranh ở sông giữa, đạn Q trăng khuyết, góc nhìn phe đỏ, trụ đỏ, cửa hàng, vòng xoáy khi về nhà.
// Cách gọi: node export-screens.mjs --url http://localhost:8080 --invites A,B --out <thư mục> [--hover x,y] [--shop-click x,y]
// (--hover và --shop-click là toạ độ trên ảnh 1280 x 720; bỏ trống thì không chụp hộp mô tả và khung chi tiết cửa hàng).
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
const hoverAt = arg('--hover', '');
const shopClickAt = arg('--shop-click', '');
const timeoutMs = Number(arg('--timeout', '300000'));
const runId = Date.now().toString(36).slice(-6);

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
});
const errors = [];
const exported = [];

async function open(label) {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', function (e) { errors.push(label + ': ' + e.message); });
    page.on('console', function (m) {
        if (m.type() === 'error') {
            errors.push(label + ' console: ' + m.text());
        }
        // Unity ghi ngoại lệ C# ra console ở mức log hoặc warning: giữ lại mọi dòng có chữ Exception để dễ lần lỗi.
        if (/Exception|NullReference|error CS|Error/.test(m.text()) && m.type() !== 'error') {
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
        await page.waitForTimeout(400);
    }
    throw new Error('quá thời gian chờ: ' + description);
}

async function send(page, method, value) {
    await page.evaluate(function (a) { window.__mobaTest.send(a[0], a[1]); }, [method, value]);
}

async function snap(page, name) {
    await page.waitForTimeout(500);
    await page.screenshot({ path: outDir + '/' + name + '.png', timeout: 180000 });
    exported.push(name);
    console.log('đã xuất ' + name);
}

let ok = false;
try {
    const alice = await open('A');
    const bob = await open('B');
    await waitFor(alice, 'login A', "s.screen === 'login'");
    await waitFor(bob, 'login B', "s.screen === 'login'");
    await snap(alice, '01-dang-nhap');

    const pw = 'export_password_1';
    await send(alice, 'TestRegister', JSON.stringify({ userName: 'xuatA_' + runId, password: pw, inviteCode: invites[0] }));
    await send(bob, 'TestRegister', JSON.stringify({ userName: 'xuatB_' + runId, password: pw, inviteCode: invites[1] }));
    await waitFor(alice, 'lobby A', "s.screen === 'lobby' && s.connected");
    await waitFor(bob, 'lobby B', "s.screen === 'lobby' && s.connected");

    await send(alice, 'TestCreateRoom', JSON.stringify({ name: 'Phong xuat ' + runId, isPrivate: true, firstBlood: false, creepScore100: false, firstTower: true }));
    const created = await waitFor(alice, 'room A', "s.screen === 'room' && s.roomCode && s.roomPlayers === 1");
    await send(bob, 'TestJoinRoom', created.roomCode.toLowerCase());
    await waitFor(bob, 'room B', "s.screen === 'room' && s.roomPlayers === 2");
    await waitFor(alice, 'room full', "s.roomPlayers === 2 && s.roomState === 'FULL'");
    await send(alice, 'TestPick', 'LEE_SIN');
    await send(bob, 'TestPick', 'LEE_SIN');
    await waitFor(alice, 'picks', "s.roomChampions.length === 2 && s.roomChampions.every(function (c) { return c === 'LEE_SIN'; })");
    await snap(alice, '02-phong-chon-tuong');

    // Bảng ngọc: lưu trang mặc định hệ Chuẩn Xác (8000) rồi mở bảng để xem năm hệ và ba hàng mảnh ngọc.
    await send(alice, 'TestSetRunes', '8000');
    await alice.waitForTimeout(600);
    await send(alice, 'TestToggleRunes', '');
    await alice.waitForTimeout(900);
    await snap(alice, '02b-bang-ngoc-chuan-xac');
    await send(alice, 'TestToggleRunes', '');
    await alice.waitForTimeout(400);

    await send(alice, 'TestReady', 'true');
    await send(bob, 'TestReady', 'true');
    await waitFor(alice, 'vào trận A', "s.screen === 'in-game' && s.myUnitId > 0");
    await waitFor(bob, 'vào trận B', "s.screen === 'in-game' && s.myUnitId > 0");
    await alice.waitForTimeout(2500);
    await snap(alice, '03-be-hoi-mau');

    // Hiệu ứng dựng sẵn để chụp: vòng xoáy hồng từ video mẫu quanh chân, vệt chém, đạn trăng khuyết.
    await send(alice, 'TestShowEffects', '');
    await alice.waitForTimeout(700);
    await snap(alice, '03b-hieu-ung-dung-san');


    await send(alice, 'TestMove', JSON.stringify({ x: 1500, y: 0 }));
    await waitFor(alice, 'tới gần trụ', "s.myX > 1450");
    await alice.waitForTimeout(800);
    await snap(alice, '04-gan-tru-xanh');

    await send(alice, 'TestMove', JSON.stringify({ x: 2700, y: 0 }));
    await send(bob, 'TestMove', JSON.stringify({ x: 3700, y: 0 }));
    await waitFor(alice, 'ra giữa đường', "s.myX > 2600");
    await alice.waitForTimeout(1200);
    await snap(alice, '05-giua-duong');

    await send(alice, 'TestLevelUp', 'Q');
    await waitFor(alice, 'học Q', "s.myQRank === 1");
    await send(alice, 'TestCastAtEnemy', 'Q');
    await alice.waitForTimeout(350);
    await snap(alice, '06-q-trang-khuyet-dang-bay');
    await alice.waitForTimeout(1500);

    // Áp sát đối thủ rồi đánh thường.
    await send(bob, 'TestMove', JSON.stringify({ x: 3300, y: 0 }));
    await send(alice, 'TestMove', JSON.stringify({ x: 3180, y: 0 }));
    await waitFor(alice, 'áp sát', "s.myX > 3100");
    await alice.waitForTimeout(600);
    await send(alice, 'TestAttackEnemy', '');
    await alice.waitForTimeout(200);
    await snap(alice, '07-chem-thuong');
    await alice.waitForTimeout(800);

    // Chat tổng trong trận: hai bên gửi vài tin qua kênh phòng rồi mở ô nhập để chụp khung chat.
    await send(alice, 'TestRoomChat', 'Chào nhé, đường giữa này của tôi!');
    await alice.waitForTimeout(1300);
    await send(bob, 'TestRoomChat', 'Cứ thử xem. Chúc may mắn!');
    await alice.waitForTimeout(1200);
    await send(alice, 'TestOpenChat', '');
    await alice.waitForTimeout(700);
    await snap(alice, '14-chat-tong');
    await send(alice, 'TestOpenChat', 'close');
    await alice.waitForTimeout(400);

    await snap(bob, '10-goc-nhin-phe-do');

    // Phe đỏ về sau trụ nhà (trụ đỏ ở 4600) để chụp trụ đỏ và căn cứ đỏ từ góc nhìn của chính họ.
    await send(bob, 'TestMove', JSON.stringify({ x: 4900, y: 0 }));
    await waitFor(bob, 'phe đỏ tới gần trụ nhà', "s.myX > 4800");
    await bob.waitForTimeout(900);
    await snap(bob, '11-gan-tru-do');

    // Về bệ đá mua vài món để chụp túi đồ có biểu tượng, hộp mô tả đồ và cửa hàng khi đã có đồ.
    await send(alice, 'TestMove', JSON.stringify({ x: 150, y: 0 }));
    await waitFor(alice, 'về bệ đá', "s.myCanShop");
    for (const itemId of ['2', '5', '3', '1']) {
        await send(alice, 'TestBuy', itemId);
        await alice.waitForTimeout(500);
    }
    await alice.waitForTimeout(800);

    // Bảng điểm: giữ Tab.
    await alice.keyboard.down('Tab');
    await alice.waitForTimeout(800);
    await snap(alice, '08-bang-diem');
    await alice.keyboard.up('Tab');
    await alice.waitForTimeout(300);

    // Hộp mô tả dựng sẵn qua cầu nối kiểm thử (cùng đường dẫn mã với khi rê chuột): Q, R, ô đồ thứ nhất, nội tại.
    for (const key of ['Q', 'R', '1', 'P']) {
        await send(alice, 'TestShowTooltip', key);
        await alice.waitForTimeout(500);
        await snap(alice, '13-hop-mo-ta-' + key.toLowerCase());
    }
    await send(alice, 'TestShowTooltip', '');

    // Thử rê chuột thật vào ô kỹ năng (toạ độ truyền bằng --hover x,y theo ảnh 1280 x 720).
    if (hoverAt !== '') {
        const hoverPoint = hoverAt.split(',').map(Number);
        await alice.mouse.move(hoverPoint[0] - 40, hoverPoint[1] - 40);
        await alice.mouse.move(hoverPoint[0], hoverPoint[1], { steps: 12 });
        await alice.waitForTimeout(900);
        await snap(alice, '13-hop-mo-ta-chuot-that');
        await alice.mouse.move(5, 5, { steps: 6 });
        await alice.waitForTimeout(300);
    }

    await alice.keyboard.press('KeyP');
    await alice.waitForTimeout(900);
    await snap(alice, '12-cua-hang');

    // Chọn một món trong cửa hàng (toạ độ truyền bằng --shop-click x,y) để xem khung chi tiết, công thức và nút MUA.
    if (shopClickAt !== '') {
        const shopPoint = shopClickAt.split(',').map(Number);
        await alice.mouse.click(shopPoint[0], shopPoint[1]);
        await alice.waitForTimeout(700);
        await snap(alice, '12b-cua-hang-chi-tiet');
    }

    // Về nhà: cột sáng cộng vòng xoáy lặp.
    await alice.keyboard.press('KeyP');
    await alice.waitForTimeout(400);
    await send(alice, 'TestRecall', '');
    await alice.waitForTimeout(600);
    await snap(alice, '09-ve-nha-vong-xoay');

    ok = true;
} catch (error) {
    console.log('LỖI: ' + error.message);
} finally {
    await browser.close();
}
console.log(JSON.stringify({ ok: ok, exported: exported, errors: errors }));
process.exit(ok ? 0 : 1);
