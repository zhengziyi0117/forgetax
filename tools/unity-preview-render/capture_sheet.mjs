import { createServer } from 'http';
import { readFileSync, existsSync, writeFileSync, readdirSync } from 'fs';
import { extname, join } from 'path';
import { fileURLToPath, pathToFileURL } from 'url';

const root = fileURLToPath(new URL('.', import.meta.url));
const mime = { '.html':'text/html', '.js':'text/javascript', '.mjs':'text/javascript', '.obj':'text/plain', '.png':'image/png', '.mtl':'text/plain', '.jpg':'image/jpeg', '.webp':'image/webp' };
const server = createServer((req, res) => {
  let path = decodeURIComponent(req.url.split('?')[0]);
  if (path === '/') path = '/iso.html';
  const fp = join(root, path);
  if (!fp.startsWith(root) || !existsSync(fp)) { res.writeHead(404); res.end('no'); return; }
  res.writeHead(200, { 'Content-Type': mime[extname(fp)] || 'application/octet-stream' });
  res.end(readFileSync(fp));
});
await new Promise(r => server.listen(8767, '127.0.0.1', r));

const swordDir = join(root, 'Models/Swords');
const forms = readdirSync(swordDir).filter(f => f.endsWith('.obj')).map(f => f.replace(/\.obj$/, ''));
forms.sort();
console.log('forms', forms.length);

const pw = await import(pathToFileURL('/usr/local/lib/pnpm/5/.pnpm/playwright@1.63.0-alpha-2026-08-31/node_modules/playwright/index.mjs').href);
const browser = await pw.chromium.launch({ executablePath: '/usr/bin/google-chrome', headless: true, args: ['--use-gl=angle','--enable-webgl','--ignore-gpu-blocklist','--no-sandbox'] });
const page = await browser.newPage({ viewport: { width: 192, height: 192 }, deviceScaleFactor: 1 });
const thumbs = [];
for (const id of forms) {
  await page.goto('http://127.0.0.1:8767/iso.html?sword=' + encodeURIComponent(id), { waitUntil: 'domcontentloaded', timeout: 20000 });
  try { await page.waitForFunction(() => window.__RENDER_DONE === true, { timeout: 15000 }); } catch {}
  await page.waitForTimeout(200);
  const out = '/tmp/st_' + id + '.png';
  await page.screenshot({ path: out, type: 'png' });
  thumbs.push(out);
}
await browser.close(); server.close();
writeFileSync('/tmp/sword_thumbs.json', JSON.stringify({ forms, thumbs }));
console.log('done thumbs', thumbs.length);
