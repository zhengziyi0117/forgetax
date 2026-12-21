import { createServer } from 'http';
import { readFileSync, existsSync } from 'fs';
import { extname, join } from 'path';
import { fileURLToPath, pathToFileURL } from 'url';
import { createRequire } from 'module';

const root = fileURLToPath(new URL('.', import.meta.url));
const mime = { '.html':'text/html', '.js':'text/javascript', '.mjs':'text/javascript', '.obj':'text/plain', '.jpg':'image/jpeg', '.png':'image/png', '.webp':'image/webp', '.mtl':'text/plain' };

const server = createServer((req, res) => {
  let path = decodeURIComponent(req.url.split('?')[0]);
  if (path === '/') path = '/index.html';
  const fp = join(root, path);
  if (!fp.startsWith(root) || !existsSync(fp)) { res.writeHead(404); res.end('no '+path); return; }
  res.writeHead(200, { 'Content-Type': mime[extname(fp)] || 'application/octet-stream' });
  res.end(readFileSync(fp));
});
await new Promise(r => server.listen(8766, '127.0.0.1', r));
console.log('serving');

const pwPath = '/usr/local/lib/pnpm/5/.pnpm/playwright@1.63.0-alpha-2026-08-31/node_modules/playwright/index.mjs';
const pw = await import(pathToFileURL(pwPath).href);
console.log('keys', Object.keys(pw));
const { chromium } = pw;

const browser = await chromium.launch({
  executablePath: '/usr/bin/google-chrome',
  headless: true,
  args: [
    '--use-gl=angle',
    '--enable-webgl',
    '--ignore-gpu-blocklist',
    '--hide-scrollbars',
    '--no-sandbox'
  ]
});
const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: 1 });

async function capture(q, out) {
  const url = 'http://127.0.0.1:8766/index.html?' + q;
  console.log('goto', url);
  await page.goto(url, { waitUntil: 'domcontentloaded', timeout: 60000 });
  try {
    await page.waitForFunction(() => window.__RENDER_DONE === true || !!window.__ERR, { timeout: 45000 });
  } catch (e) {
    const stage = await page.evaluate(() => ({ stage: window.__STAGE, err: window.__ERR }));
    console.log('wait failed', stage);
  }
  const info = await page.evaluate(() => ({ stage: window.__STAGE, err: window.__ERR, done: window.__RENDER_DONE }));
  console.log(out, info);
  await page.waitForTimeout(500);
  await page.screenshot({ path: out, type: 'png' });
}

await capture('view=anvil&sword=decent_iron_sword&label=' + encodeURIComponent('还算好用的铁剑') + '&level=' + encodeURIComponent('+6'), '/workspace/unity-preview-v3-anvil.png');
await capture('view=anvil&sword=coffin_lid_greatsword&label=' + encodeURIComponent('棺盖巨剑') + '&level=' + encodeURIComponent('+12'), '/workspace/unity-preview-v3-coffin.png');
await capture('view=anvil&sword=coral_altar_blade&label=' + encodeURIComponent('珊瑚祭坛剑') + '&level=' + encodeURIComponent('+21') + '&rainbow=1', '/workspace/unity-preview-v3-coral.png');
await capture('view=dragon', '/workspace/unity-preview-v3-dragon.png');

await browser.close();
server.close();
console.log('done');
