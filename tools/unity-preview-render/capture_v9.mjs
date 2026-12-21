import { createServer } from 'http';
import { readFileSync, existsSync, mkdirSync, copyFileSync } from 'fs';
import { extname, join } from 'path';
import { fileURLToPath, pathToFileURL } from 'url';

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
await new Promise(r => server.listen(8796, '127.0.0.1', r));
console.log('serving 8796');

const pwPath = '/usr/local/lib/pnpm/5/.pnpm/playwright@1.63.0-alpha-2026-08-31/node_modules/playwright/index.mjs';
const pw = await import(pathToFileURL(pwPath).href);
const { chromium } = pw;
const browser = await chromium.launch({
  executablePath: '/usr/bin/google-chrome',
  headless: true,
  args: ['--use-gl=angle','--enable-webgl','--ignore-gpu-blocklist','--hide-scrollbars','--no-sandbox']
});
const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, deviceScaleFactor: 1 });

async function capture(q, out) {
  const url = 'http://127.0.0.1:8796/index.html?' + q;
  console.log('goto', out);
  await page.goto(url, { waitUntil: 'domcontentloaded', timeout: 60000 });
  try {
    await page.waitForFunction(() => window.__RENDER_DONE === true || !!window.__ERR, { timeout: 45000 });
  } catch (e) {
    console.log('wait failed', await page.evaluate(() => ({ stage: window.__STAGE, err: window.__ERR })));
  }
  const info = await page.evaluate(() => ({ stage: window.__STAGE, err: window.__ERR }));
  console.log(info);
  if (info.err) throw new Error(info.err);
  await page.waitForTimeout(400);
  await page.screenshot({ path: out, type: 'png' });
}

mkdirSync('/workspace/tiejiang-zaojianpu/preview-screenshots', { recursive: true });
const jobs = [
  ['view=anvil&sword=decent_iron_sword&label=' + encodeURIComponent('还算好用的铁剑') + '&level=' + encodeURIComponent('+6') + '&gold=12000&charge=3&day=29', '/workspace/unity-preview-v9-anvil.png'],
  ['view=anvil&sword=coffin_lid_greatsword&label=' + encodeURIComponent('棺盖巨剑') + '&level=' + encodeURIComponent('+12') + '&gold=12000&charge=1&day=29', '/workspace/unity-preview-v9-coffin.png'],
  ['view=anvil&sword=coral_altar_blade&label=' + encodeURIComponent('珊瑚祭坛剑') + '&level=' + encodeURIComponent('+21') + '&rainbow=1&frenzy=1&relics=1&gold=0&charge=10&day=29', '/workspace/unity-preview-v9-coral.png'],
  ['view=dragon&gold=0', '/workspace/unity-preview-v9-dragon.png'],
];
for (const [q, out] of jobs) {
  await capture(q, out);
  copyFileSync(out, out.replace('/workspace/unity-preview-', '/workspace/tiejiang-zaojianpu/preview-screenshots/unity-preview-'));
}

await browser.close();
server.close();
console.log('capture_v9 done');
