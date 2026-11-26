process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';
import fs from 'fs';

async function run() {
    const { chromium } = await import('./node_modules/playwright-core/index.mjs');
    const browser = await chromium.launch({ headless: true });
    const page = await browser.newPage();
    
    const intercepted = [];
    page.on('request', req => {
        const u = req.url();
        if (u.includes('cdn') || u.includes('.glb') || u.includes('.gltf') || u.includes('.bin') || u.includes('.json') || u.includes('assets') || u.includes('models') || u.includes('three')) {
            console.log('[REQ]', req.method(), u);
            intercepted.push({ method: req.method(), url: u });
        }
    });

    console.log('Navigating to model-viewer?group=extras&alias=nexus&id=0 ...');
    try {
        await page.goto('https://modelviewer.lol/model-viewer?group=extras&alias=nexus&id=0', { waitUntil: 'networkidle', timeout: 35000 });
        console.log('Page loaded, waiting 8 seconds...');
        await page.waitForTimeout(8000);
    } catch (e) {
        console.log('Navigation or timeout:', e.message);
    }

    fs.writeFileSync('model_viewer_intercepted.json', JSON.stringify(intercepted, null, 2));
    console.log('Saved model_viewer_intercepted.json, count:', intercepted.length);
    await browser.close();
}
run();
