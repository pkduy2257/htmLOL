// Chụp ngầm bảng ngọc theo phong cách pixel mềm (Chromium không giao diện, không mở cửa sổ nào): đầu bảng, cuối bảng (mảnh chỉ số), rê chuột vào một ngọc.
// Cách gọi: node export-runes.mjs --url http://localhost:8080 --invites A --out <thư mục> [--tree 8000] [--hover x,y]
import { chromium } from 'file:///D:/github-code/game%20test/tools/smoke/node_modules/playwright-core/index.mjs';

function arg(name, fallback) {
    const index = process.argv.indexOf(name);
    if (index >= 0 && index + 1 < process.argv.length) {
        return process.argv[index + 1];
    }
    return fallback;
}

const baseUrl = arg('--url', 'http://localhost:8080');
const invite = arg('--invites', '').split(',')[0];
const outDir = arg('--out', '.');
const tree = arg('--tree', '8000');
const hover = arg('--hover', '');
const timeoutMs = Number(arg('--timeout', '300000'));
const runId = Date.now().toString(36).slice(-6);

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
});
const errors = [];
const exported = [];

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

async function snap(page, name, settle) {
    await page.waitForTimeout(settle === undefined ? 300 : settle);
    await page.screenshot({ path: outDir + '/' + name + '.png', timeout: 180000 });
    exported.push(name);
    console.log('đã xuất ' + name);
}

let ok = false;
try {
    const context = await browser.newContext({ viewport: { width: 1280, height: 720 } });
    const page = await context.newPage();
    page.on('pageerror', function (e) { errors.push(e.message); });
    page.on('console', function (m) {
        if (m.type() === 'error') {
            errors.push('console: ' + m.text());
        }
    });
    await page.goto(baseUrl + '/?test=1', { waitUntil: 'load', timeout: timeoutMs });
    await waitFor(page, 'login', "s.screen === 'login'");
    await send(page, 'TestRegister', JSON.stringify({ userName: 'ngoc_' + runId, password: 'export_password_1', inviteCode: invite }));
    await waitFor(page, 'lobby', "s.screen === 'lobby' && s.connected");
    await send(page, 'TestCreateRoom', JSON.stringify({ name: 'Phong ngoc ' + runId, isPrivate: true, firstBlood: true, creepScore100: true, firstTower: true }));
    await waitFor(page, 'room', "s.screen === 'room' && s.roomCode");
    await send(page, 'TestPick', 'LEE_SIN');
    await waitFor(page, 'pick', "s.roomChampions.indexOf('LEE_SIN') >= 0");
    await send(page, 'TestSetRunes', tree);
    await page.waitForTimeout(700);
    await send(page, 'TestToggleRunes', '');
    await page.waitForTimeout(900);
    await snap(page, '01-bang-ngoc-dau', 300);
    if (hover !== '') {
        const point = hover.split(',').map(Number);
        await page.mouse.move(point[0] - 30, point[1] - 30);
        await page.mouse.move(point[0], point[1], { steps: 10 });
        await page.waitForTimeout(700);
        await snap(page, '02-bang-ngoc-re-chuot', 300);
        await page.mouse.move(20, 700);
    }
    await page.mouse.move(900, 420);
    for (let step = 0; step < 6; step++) {
        await page.mouse.wheel(0, 900);
        await page.waitForTimeout(150);
    }
    await page.waitForTimeout(500);
    await snap(page, '03-bang-ngoc-cuoi', 300);
    ok = true;
} catch (error) {
    console.log('LỖI: ' + error.message);
} finally {
    await browser.close();
}
console.log(JSON.stringify({ ok: ok, exported: exported, errors: errors }, null, 1));
process.exit(ok ? 0 : 1);
