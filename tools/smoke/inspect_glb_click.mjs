process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';
import fs from 'fs';

async function run() {
    const { chromium } = await import('./node_modules/playwright-core/index.mjs');
    const browser = await chromium.launch({ headless: true });
    const page = await browser.newPage();
    
    page.on('console', msg => console.log('[BROWSER CONSOLE]', msg.type(), msg.text()));
    
    await page.goto('https://modelviewer.lol/model-viewer?group=extras&alias=nexus&id=0', { waitUntil: 'networkidle', timeout: 35000 });
    await page.waitForTimeout(4000);
    
    const exportBtn = page.getByRole('button', { name: 'Export' });
    await exportBtn.click();
    await page.waitForTimeout(1000);
    
    const glbBtn = page.getByRole('button', { name: 'Export .glb' });
    console.log('Found glbBtn:', await glbBtn.isVisible());
    await glbBtn.click();
    await page.waitForTimeout(3000);
    
    // Check if dialog or modal opened
    const dialogs = await page.$$eval('[role="dialog"], [role="alertdialog"], .modal, div[tabindex="-1"]', els => els.map(e => ({
        tag: e.tagName,
        text: e.innerText,
        html: e.outerHTML.slice(0, 300)
    })));
    console.log('Dialogs after click:', JSON.stringify(dialogs, null, 2));

    await browser.close();
}
run();
