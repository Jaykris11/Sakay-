// Drives the five demo drivers along their real routes, so there is something to watch on the map.
// They sign in and report positions exactly like phones do; the backend itself never invents a vehicle.
// node tools/demo-drivers.mjs [server]     default http://localhost:8082, needs Node 22+, Ctrl+C stops and takes them offline
const base = (process.argv[2] ?? 'http://localhost:8082').replace(/\/$/, ''), password = process.env.KOMYUT_DEMO_PASSWORD ?? 'KomyutDemo5';
const wait = ms => new Promise(r => setTimeout(r, ms)), rad = Math.PI / 180;
const meters = (a, b) => Math.hypot((b[0] - a[0]) * 111320, (b[1] - a[1]) * 111320 * Math.cos(a[0] * rad));
const bearing = (a, b) => (Math.atan2((b[1] - a[1]) * Math.cos(a[0] * rad), b[0] - a[0]) / rad + 360) % 360;
async function api(method, path, token, body) {
  const r = await fetch(base + path, { method, headers: { 'Content-Type': 'application/json', ...(token && { Authorization: 'Bearer ' + token }) }, body: body && JSON.stringify(body) });
  const j = await r.json().catch(() => ({}));
  if (!r.ok) throw new Error(j.message ?? `${method} ${path}: ${r.status}`);
  return j;
}

class Driver {
  constructor(n) { this.email = `driver${n}@demo.komyut`; this.n = n; }
  async signIn() {
    const { token, user } = await api('POST', '/api/auth/login', null, { email: this.email, password, role: 'DRIVER' });
    this.token = token; this.user = user;
    this.path = (await api('GET', '/api/routes', token)).find(r => r.name === user.route).path;
    this.length = this.path.slice(1).reduce((s, p, i) => s + meters(this.path[i], p), 0);
    this.at = this.length * (.15 + .14 * this.n); this.dir = this.n % 2 ? 1 : -1; this.cruise = { BUS: 9.5, TRICYCLE: 6 }[user.vehicleType] ?? 7.5; this.pause = 0;
    console.log(`${user.fullName} (${user.vehicleType.toLowerCase()} ${user.vehiclePlate}) is on ${user.route}`);
  }
  connect() {
    const ws = this.ws = new WebSocket(base.replace(/^http/, 'ws') + '/ws/live', { headers: { Authorization: 'Bearer ' + this.token } });
    ws.onopen = () => { ws.send('{"t":"online","on":true}'); this.report(); };
    ws.onclose = () => { if (!stopping) setTimeout(() => this.connect(), 3000); };
    ws.onerror = () => {};
  }
  point(d) {
    for (let i = 1; i < this.path.length; i++) {
      const s = meters(this.path[i - 1], this.path[i]);
      if (d <= s || i === this.path.length - 1) { const a = this.path[i - 1], b = this.path[i], k = s ? Math.min(1, d / s) : 0; return { lat: a[0] + (b[0] - a[0]) * k, lng: a[1] + (b[1] - a[1]) * k, hdg: bearing(a, b) }; }
      d -= s;
    }
  }
  step(seconds) {
    if (this.pause > 0) { this.pause -= seconds; this.speed = 0; return; }
    if (Math.random() < .05) this.pause = 5 + Math.random() * 7;               // picking someone up
    this.speed = this.cruise * (.8 + Math.random() * .35); this.at += this.dir * this.speed * seconds;
    if (this.at >= this.length || this.at <= 0) { this.at = Math.max(0, Math.min(this.length, this.at)); this.dir *= -1; }
  }
  report() {
    if (this.ws.readyState !== 1) return;
    const p = this.point(this.at);
    this.ws.send(JSON.stringify({ t: 'loc', lat: p.lat, lng: p.lng, acc: 6, spd: this.speed ?? 0, hdg: this.dir > 0 ? p.hdg : (p.hdg + 180) % 360 }));
  }
}

let stopping = false;
const drivers = [1, 2, 3, 4, 5].map(n => new Driver(n));
try { for (const d of drivers) await d.signIn(); }
catch (e) {
  console.error(e.cause ? `Can't reach ${base}. Start the backend first.` : `${e.message}\nRun sql/demo_accounts.sql in Supabase first.`);
  process.exit(1);
}
drivers.forEach(d => d.connect());
console.log('\nAll five are driving. Log in as commuter1@demo.komyut to watch them. Press Ctrl+C to stop.');
process.on('SIGINT', async () => { stopping = true; for (const d of drivers) if (d.ws.readyState === 1) d.ws.send('{"t":"online","on":false}'); await wait(400); console.log('Stopped.'); process.exit(); });
for (;;) { await wait(2500); for (const d of drivers) { d.step(2.5); d.report(); } }
