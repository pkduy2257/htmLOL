process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';
import fs from 'fs';
import path from 'path';

async function downloadGlb(alias, outName) {
    const { chromium } = await import('./node_modules/playwright-core/index.mjs');
    const browser = await chromium.launch({ headless: true });
    const context = await browser.newContext({ acceptDownloads: true });
    const page = await context.newPage();
    
    const url = `https://modelviewer.lol/model-viewer?group=extras&alias=${alias}&id=0`;
    console.log(`[${alias}] Navigating to ${url}...`);
    await page.goto(url, { waitUntil: 'networkidle', timeout: 45000 });
    await page.waitForTimeout(4000);
    
    // Click Export
    console.log(`[${alias}] Opening Export menu...`);
    const exportBtn = page.getByRole('button', { name: 'Export' });
    await exportBtn.click();
    await page.waitForTimeout(1000);
    
    // Setup download listener
    console.log(`[${alias}] Waiting for download of Export .glb...`);
    const downloadPromise = page.waitForEvent('download', { timeout: 30000 });
    const glbBtn = page.getByRole('button', { name: 'Export .glb' });
    await glbBtn.click();
    
    const download = await downloadPromise;
    const saveDir = path.resolve('..', '..', 'game model', 'downloaded_extras');
    if (!fs.existsSync(saveDir)) fs.mkdirSync(saveDir, { recursive: true });
    
    const savePath = path.join(saveDir, `${outName}.glb`);
    await download.saveAs(savePath);
    console.log(`[${alias}] Successfully saved to ${savePath}, size: ${fs.statSync(savePath).size} bytes`);
    
    await browser.close();
}

downloadGlb('nexus', 'nexus_order').catch(console.error);
