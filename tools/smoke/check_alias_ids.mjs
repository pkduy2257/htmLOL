process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';
import fs from 'fs';

async function checkAliases() {
    const { chromium } = await import('./node_modules/playwright-core/index.mjs');
    const browser = await chromium.launch({ headless: true });
    const page = await browser.newPage();
    
    const targets = ['nexus', 'inhibitor', 'turret', 'turretrubble'];
    const results = {};
    
    for (const t of targets) {
        await page.goto(`https://modelviewer.lol/extras/${t}`, { waitUntil: 'domcontentloaded', timeout: 30000 });
        const links = await page.$$eval('a[href*="id="]', els => els.map(e => ({ href: e.href, text: e.innerText.trim() })));
        results[t] = links;
    }
    
    console.log(JSON.stringify(results, null, 2));
    await browser.close();
}
checkAliases();
