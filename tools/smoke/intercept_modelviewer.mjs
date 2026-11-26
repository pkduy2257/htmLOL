process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';

async function run() {
    const { chromium } = await import('./node_modules/playwright-core/index.mjs');
    const browser = await chromium.launch({
        headless: true,
        args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
    });

    const page = await browser.newPage();
    const urls = [];

    page.on('request', req => {
        const url = req.url();
        if (url.includes('.glb') || url.includes('.gltf') || url.includes('api') || url.includes('cdn') || url.includes('model') || url.includes('mesh')) {
            console.log(`[REQUEST] ${req.method()} ${url}`);
            urls.push(url);
        }
    });

    page.on('response', resp => {
        const url = resp.url();
        if (url.includes('.glb') || url.includes('.gltf') || url.includes('bin') || url.includes('api')) {
            console.log(`[RESPONSE] ${resp.status()} ${url}`);
        }
    });

    console.log("Navigating to https://modelviewer.lol/extras/nexus ...");
    try {
        await page.goto('https://modelviewer.lol/extras/nexus', { waitUntil: 'load', timeout: 30000 });
        console.log("Page loaded. Waiting 10s for 3D viewer...");
        await page.waitForTimeout(10000);
    } catch (e) {
        console.log("Error or timeout:", e.message);
    }

    await browser.close();
    console.log("Done. Intercepted URLs:", urls);
}

run();
