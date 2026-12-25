// Renders the 3D vehicle models into the app's map sprites and list pictures.
// npm i three@0.170   then   node brand/tools/render_vehicles.mjs <folder that has node_modules> [output folder for a preview only]
import fs from 'fs'; import http from 'http'; import os from 'os'; import path from 'path'; import { spawn } from 'child_process'; import { fileURLToPath } from 'url';
const here = path.dirname(fileURLToPath(import.meta.url)), root = path.resolve(here, '../..'), res = path.join(root, 'SakaynectApp/Resources');
const three = path.join(path.resolve(process.argv[2] ?? '.'), 'node_modules/three'), preview = process.argv[3];
const browser = [process.env.BROWSER_PATH, 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Google/Chrome/Application/chrome.exe', '/usr/bin/google-chrome'].find(p => p && fs.existsSync(p));
const types = { '.js': 'text/javascript', '.html': 'text/html', '.ttf': 'font/ttf' };
const server = http.createServer((q, r) => {
  const u = decodeURIComponent(q.url.split('?')[0]), base = u.startsWith('/three/') ? three : u.startsWith('/fonts/') ? path.join(res, 'Fonts') : here;
  const f = path.join(base, u.replace(/^\/(three|fonts)\//, '/'));
  if (!f.startsWith(base) || !fs.existsSync(f)) { r.writeHead(404); return r.end(); }
  r.writeHead(200, { 'Content-Type': types[path.extname(f)] ?? 'application/octet-stream' }); fs.createReadStream(f).pipe(r);
}).listen(0, '127.0.0.1');
await new Promise(d => server.once('listening', d));
const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'komyut-render-'));
const child = spawn(browser, ['--headless=new', '--remote-debugging-port=0', '--user-data-dir=' + profile, '--no-first-run', '--enable-unsafe-swiftshader', 'about:blank'], { stdio: ['ignore', 'ignore', 'pipe'] });
try {
  const port = await new Promise((ok, no) => { let b = ''; child.stderr.on('data', d => { b += d; const m = b.match(/127\.0\.0\.1:(\d+)/); if (m) ok(m[1]); }); setTimeout(() => no(new Error('browser did not start')), 20000); });
  const tab = await (await fetch(`http://127.0.0.1:${port}/json/new?http://127.0.0.1:${server.address().port}/vehicles.html`, { method: 'PUT' })).json();
  const ws = new WebSocket(tab.webSocketDebuggerUrl), waiting = {}; let id = 0;
  await new Promise(d => ws.onopen = d);
  ws.onmessage = e => { const m = JSON.parse(e.data); if (m.id) waiting[m.id](m.result); else if (m.method === 'Runtime.exceptionThrown') console.error(m.params.exceptionDetails.exception?.description); };
  const run = expression => new Promise(ok => { waiting[++id] = r => { if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description); ok(r.result.value); }; ws.send(JSON.stringify({ id, method: 'Runtime.evaluate', params: { expression, awaitPromise: true, returnByValue: true } })); });
  ws.send(JSON.stringify({ id: ++id, method: 'Runtime.enable' })); waiting[id] = () => {};
  for (let i = 0; i < 100 && !await run('!!window.ready'); i++) await new Promise(d => setTimeout(d, 200));
  const save = (f, url) => { fs.writeFileSync(f, Buffer.from(url.split(',')[1], 'base64')); console.log(f, (fs.statSync(f).size / 1024).toFixed(0) + ' KB'); };
  for (const n of ['jeepney', 'tricycle', 'bus']) {
    save(path.join(preview ?? path.join(res, 'Raw'), `map_${n}.webp`), await run(`sheet('${n}')`));
    save(path.join(preview ?? path.join(res, 'Images'), `vehicle_${n}.png`), await run(`portrait('${n}')`));
  }
} finally { child.kill(); server.close(); setTimeout(() => { fs.rmSync(profile, { recursive: true, force: true, maxRetries: 5 }); process.exit(); }, 800); }
