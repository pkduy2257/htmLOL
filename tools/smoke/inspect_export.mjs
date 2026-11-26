process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';
import fs from 'fs';

async function run() {
    const { chromium } = await import('./node_modules/playwright-core/index.mjs');
    const browser = await chromium.launch({ headless: true });
    const page = await browser.newPage();
    
    await page.goto('https://modelviewer.lol/model-viewer?group=extras&alias=nexus&id=0', { waitUntil: 'networkidle', timeout: 35000 });
    await page.waitForTimeout(5000);
    
    // Find button with text 'Export'
    const exportBtn = await page.getByRole('button', { name: 'Export' });
    console.log('Clicking Export button...');
    await exportBtn.click();
    await page.waitForTimeout(1000);
    
    // Check what appeared in dialog / menu
    const modalButtons = await page.$$eval('button, a, input, select, [role="menuitem"]', els => els.map(e => ({
        tag: e.tagName,
        text: e.innerText.trim(),
        role: e.getAttribute('role')
    })));
    console.log('Dialog items:', modalButtons.filter(x => x.text.length > 0));

    await browser.close();
}
run();
