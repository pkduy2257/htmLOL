process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';
import fs from 'fs';

async function run() {
    const { chromium } = await import('./node_modules/playwright-core/index.mjs');
    const browser = await chromium.launch({ headless: true });
    const page = await browser.newPage();
    
    await page.goto('https://modelviewer.lol/model-viewer?group=extras&alias=nexus&id=0', { waitUntil: 'networkidle', timeout: 35000 });
    await page.waitForTimeout(5000);
    
    // Check buttons, menus, toolbars
    const buttons = await page.$$eval('button', els => els.map(e => ({ text: e.innerText.trim(), title: e.getAttribute('title'), aria: e.getAttribute('aria-label') })));
    console.log('Buttons:', buttons);
    
    // Check if there are download or export actions
    const allText = await page.evaluate(() => document.body.innerText);
    fs.writeFileSync('page_text.txt', allText);
    console.log('Saved page_text.txt');

    await browser.close();
}
run();
