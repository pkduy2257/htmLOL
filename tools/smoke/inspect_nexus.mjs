process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';
import fs from 'fs';

async function run() {
    const { chromium } = await import('./node_modules/playwright-core/index.mjs');
    const browser = await chromium.launch({ headless: true });
    const page = await browser.newPage();
    console.log('Navigating...');
    await page.goto('https://modelviewer.lol/extras/nexus', { waitUntil: 'networkidle', timeout: 30000 });
    const content = await page.content();
    fs.writeFileSync('nexus_page.html', content);
    console.log('Saved nexus_page.html, size:', content.length);
    
    // Find all links
    const links = await page.$$eval('a', els => els.map(e => ({ href: e.href, text: e.innerText.trim() })));
    console.log('Links found (' + links.length + '):', JSON.stringify(links.slice(0, 20), null, 2));

    await browser.close();
}
run();
