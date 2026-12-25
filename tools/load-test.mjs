// node tools/load-test.mjs <users> [seconds] [url]    (start LoadTestServer first; needs Node 22+)
// 20% of users are drivers driving real routes and reporting every 3 s; the rest watch the map and share every 10 s.
import fs from 'fs';
const users = +process.argv[2] || 100, seconds = +process.argv[3] || 25, base = process.argv[4] || 'http://localhost:8099';
const routes = Object.values(JSON.parse(fs.readFileSync(new URL('../backend/src/main/resources/routes.json', import.meta.url), 'utf8')));
const drivers = Math.round(users / 5), sleep = ms => new Promise(r => setTimeout(r, ms));
const latency = [], api = [], connect = [];
let sent = 0, frames = 0, bytes = 0, apiErrors = 0, connectErrors = 0, unexpected = 0, measuring = false, stopping = false, wrongArea = 0;
const pct = (a, p) => { a.sort((x, y) => x - y); return a.length ? Math.round(a[Math.min(a.length - 1, Math.floor(a.length * p))]) : null; };
const stats = async () => (await fetch(base + '/loadstats')).json();

class User {
  constructor(n) { this.id = n < drivers ? n : 200 + n - drivers; this.driver = n < drivers; this.route = routes[this.id % 5]; this.i = (this.id * 37) % this.route.length; this.token = 'load-' + this.id; }
  open() {
    return new Promise(done => {
      const t = performance.now(), ws = this.ws = new WebSocket(base.replace('http', 'ws') + '/ws/live', { headers: { Authorization: 'Bearer ' + this.token } });
      ws.onopen = () => {
        connect.push(performance.now() - t);
        const [la, ln] = this.route[this.i];
        this.view = { s: la - .008, w: ln - .006, n: la + .008, e: ln + .006 };        // about what a phone shows
        this.send({ t: 'view', ...this.view });
        if (this.driver) this.send({ t: 'online', on: true });
        done(true);
      };
      ws.onerror = () => { if (ws.readyState !== 1 && !this.up) { connectErrors++; done(false); } };
      ws.onclose = () => { if (!stopping && !this.dropping) unexpected++; };
      ws.onmessage = e => {
        const now = Date.now(), f = JSON.parse(e.data);
        this.gotFrame?.();
        if (!measuring) return;
        frames++; bytes += e.data.length;
        for (const v of f.vehicles ?? []) {
          if (v.status === 'LIVE' && now - v.at < 60000) latency.push(now - v.at);
          if (v.lat < this.view.s || v.lat > this.view.n || v.lng < this.view.w || v.lng > this.view.e) wrongArea++;
        }
      };
    });
  }
  send(m) { if (this.ws.readyState === 1) this.ws.send(JSON.stringify(m)); }
  async run(until) {
    const every = this.driver ? 3000 : 10000;
    await sleep(Math.random() * every);
    while (Date.now() < until) {
      if (this.driver) this.i = (this.i + 1) % this.route.length;
      const [lat, lng] = this.route[this.i];
      this.send({ t: 'loc', lat: lat + (Math.random() - .5) * 1e-4, lng, acc: 8, spd: this.driver ? 7 : 0 });
      if (measuring) sent++;
      if (!this.driver && Math.random() < .3) {
        const t = performance.now(), path = ['/api/traffic', '/api/friends', `/api/vehicles/LOAD-${this.id % drivers}/eta?lat=${lat}&lng=${lng}`][Math.floor(Math.random() * 3)];
        try { const r = await fetch(base + path, { headers: { Authorization: 'Bearer ' + this.token } }); await r.arrayBuffer(); if (!r.ok) apiErrors++; api.push(performance.now() - t); } catch { apiErrors++; }
      }
      await sleep(every);
    }
  }
}

const all = Array.from({ length: users }, (_, n) => new User(n));
for (let i = 0; i < all.length; i += 50) { await Promise.all(all.slice(i, i + 50).map(async u => { u.up = await u.open(); })); }
const until = Date.now() + (seconds + 5) * 1000, runs = all.map(u => u.run(until));
await sleep(5000);
const before = await stats(); measuring = true;
await sleep(seconds * 1000);
measuring = false; const after = await stats();
await Promise.all(runs);

// a fifth of the users lose their connection at once and come back
const lost = all.filter((_, i) => i % 5 === 1), back = [];
lost.forEach(u => { u.dropping = true; u.ws.close(); });
await sleep(1000);
await Promise.all(lost.map(async u => { const t = performance.now(); const got = new Promise(r => { u.gotFrame = r; }); u.up = await u.open(); await Promise.race([got, sleep(10000)]); back.push(performance.now() - t); }));
const end = await stats(); stopping = true;
console.log(JSON.stringify({
  users, drivers, connected: after.connections, connectErrors, unexpectedDisconnects: unexpected,
  connectMs: { p50: pct(connect, .5), p95: pct(connect, .95) },
  locationUpdatesPerSec: +(sent / seconds).toFixed(1),
  updateToScreenMs: { p50: pct(latency, .5), p95: pct(latency, .95), p99: pct(latency, .99), samples: latency.length },
  apiMs: { p50: pct(api, .5), p95: pct(api, .95), calls: api.length, errors: apiErrors },
  outOfAreaVehicles: wrongArea, kbPerUserPerMin: Math.round(bytes / 1024 / users / seconds * 60), framesPerSec: Math.round(frames / seconds),
  dbTransactionsPerSec: +((after.dbTransactions - before.dbTransactions) / seconds).toFixed(1),
  heapMb: after.heapMb, cpuCoresUsed: +((after.cpuSeconds - before.cpuSeconds) / seconds).toFixed(2),
  reconnect: { users: lost.length, p95Ms: pct(back, .95), connectedAfter: end.connections }
}));
process.exit(0);
