process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';
import fs from 'fs';
import path from 'path';

export async function downloadGlb(alias, id = 0, outName) {
    const { chromium } = await import('./node_modules/playwright-core/index.mjs');
    const browser = await chromium.launch({ 
        headless: true,
        args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
    });
    const context = await browser.newContext({ acceptDownloads: true });
    const page = await context.newPage();
    
    const url = `https://modelviewer.lol/model-viewer?group=extras&alias=${alias}&id=${id}`;
    console.log(`[${alias} id=${id}] Navigating to ${url}...`);
    await page.goto(url, { waitUntil: 'networkidle', timeout: 45000 });
    await page.waitForTimeout(4000);
    
    // Step 1: Click Export on top bar
    const exportBtn = page.getByRole('button', { name: 'Export' });
    await exportBtn.click();
    await page.waitForTimeout(800);
    
    // Step 2: Click Export .glb
    const glbMenuBtn = page.getByRole('button', { name: 'Export .glb' });
    await glbMenuBtn.click();
    await page.waitForTimeout(800);
    
    // Step 3: Inside alertdialog, find and click 'Export'
    const dialog = page.locator('div[role="alertdialog"]');
    const confirmExportBtn = dialog.getByRole('button', { name: 'Export' });
    
    console.log(`[${alias}] Triggering export download...`);
    const downloadPromise = page.waitForEvent('download', { timeout: 60000 });
    await confirmExportBtn.click();
    
    const download = await downloadPromise;
    const saveDir = path.resolve('..', '..', 'game model', 'downloaded_extras');
    if (!fs.existsSync(saveDir)) fs.mkdirSync(saveDir, { recursive: true });
    
    const savePath = path.join(saveDir, `${outName}.glb`);
    await download.saveAs(savePath);
    console.log(`[${alias}] SAVED: ${savePath} (${fs.statSync(savePath).size} bytes)`);
    
    await browser.close();
    return savePath;
}

if (process.argv[2]) {
    const alias = process.argv[2];
    const id = parseInt(process.argv[3] || '0', 10);
    const outName = process.argv[4] || alias;
    downloadGlb(alias, id, outName).catch(e => {
        console.error('Error:', e);
        process.exit(1);
    });
}
