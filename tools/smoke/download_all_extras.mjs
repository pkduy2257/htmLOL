process.env.PLAYWRIGHT_BROWSERS_PATH = 'D:\\DevTools\\ms-playwright';
import fs from 'fs';
import path from 'path';

const items = [
    { alias: 'nexus', id: 0, out: 'nexus_order' },
    { alias: 'nexus', id: 1, out: 'nexus_chaos' },
    { alias: 'inhibitor', id: 0, out: 'inhibitor_order' },
    { alias: 'inhibitor', id: 1, out: 'inhibitor_chaos' },
    { alias: 'turret', id: 0, out: 'turret_order' },
    { alias: 'turret', id: 1, out: 'turret_chaos' },
    { alias: 'turretrubble', id: 0, out: 'turretrubble_order' },
    { alias: 'turretrubble', id: 1, out: 'turretrubble_chaos' },
    { alias: 'ha_orderminionmelee', id: 0, out: 'minion_order_melee' },
    { alias: 'ha_chaosminionmelee', id: 0, out: 'minion_chaos_melee' },
    { alias: 'ha_orderminionranged', id: 0, out: 'minion_order_ranged' },
    { alias: 'ha_chaosminionranged', id: 0, out: 'minion_chaos_ranged' },
    { alias: 'ha_orderminionsiege', id: 0, out: 'minion_order_siege' },
    { alias: 'ha_chaosminionsiege', id: 0, out: 'minion_chaos_siege' }
];

async function run() {
    const { chromium } = await import('./node_modules/playwright-core/index.mjs');
    const browser = await chromium.launch({ 
        headless: true,
        args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist']
    });
    const context = await browser.newContext({ acceptDownloads: true });
    
    const saveDir = path.resolve('..', '..', 'game model', 'downloaded_extras');
    if (!fs.existsSync(saveDir)) fs.mkdirSync(saveDir, { recursive: true });

    for (const item of items) {
        const outPath = path.join(saveDir, `${item.out}.glb`);
        if (fs.existsSync(outPath) && fs.statSync(outPath).size > 100000) {
            console.log(`[SKIP] Already downloaded: ${item.out} (${fs.statSync(outPath).size} bytes)`);
            continue;
        }

        const page = await context.newPage();
        const url = `https://modelviewer.lol/model-viewer?group=extras&alias=${item.alias}&id=${item.id}`;
        console.log(`[DOWNLOADING] ${item.out} from ${url}...`);

        try {
            await page.goto(url, { waitUntil: 'networkidle', timeout: 50000 });
            await page.waitForTimeout(4000);

            // Step 1: Open Export accordion if closed
            const exportMenuBtn = page.getByRole('button', { name: 'Export', exact: true });
            const state = await exportMenuBtn.getAttribute('data-state');
            if (state !== 'open') {
                await exportMenuBtn.click();
                await page.waitForTimeout(800);
            }

            // Step 2: Click Export .glb
            const glbBtn = page.getByRole('button', { name: 'Export .glb' });
            await glbBtn.click();
            await page.waitForTimeout(800);

            // Step 3: Inside alertdialog, confirm Export
            const dialog = page.locator('div[role="alertdialog"]');
            await dialog.waitFor({ state: 'visible', timeout: 5000 });
            const confirmExportBtn = dialog.getByRole('button', { name: 'Export', exact: true });

            const downloadPromise = page.waitForEvent('download', { timeout: 60000 });
            await confirmExportBtn.click();

            const download = await downloadPromise;
            await download.saveAs(outPath);
            console.log(`[SUCCESS] Saved ${item.out} (${fs.statSync(outPath).size} bytes)`);
        } catch (err) {
            console.error(`[ERROR] Failed ${item.out}:`, err.message);
        } finally {
            await page.close();
        }
    }

    await browser.close();
    console.log('ALL DOWNLOADS COMPLETE!');
}

run();
