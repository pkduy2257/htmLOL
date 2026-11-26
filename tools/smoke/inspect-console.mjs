process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';
import { chromium } from 'playwright-core';

const browser = await chromium.launch({
    headless: true,
    args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
});
const page = await browser.newPage();
page.on('console', msg => console.log('CONSOLE [' + msg.type() + ']: ' + msg.text()));
page.on('pageerror', err => console.log('PAGEERROR: ' + err.message));
try {
    await page.goto('http://localhost:8080/?test=1', { timeout: 15000 });
    await page.waitForTimeout(6000);
} catch(e) {
    console.log('Error:', e.message);
}
await browser.close();
