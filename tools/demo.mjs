// Plays a whole Komyut day with the accounts in sql/demo_accounts.sql: GPS tracking, a traffic jam and friends on the move.
// Everyone signs in and reports positions exactly like phones do; the backend itself never invents anything.
// node tools/demo.mjs [server]     default http://localhost:8082, needs Node 22+, Ctrl+C stops and takes everyone off the map
const base = (process.argv[2] ?? 'http://localhost:8082').replace(/\/$/, ''), password = process.env.KOMYUT_DEMO_PASSWORD ?? 'KomyutDemo5';
const TICK = 2.5, wait = ms => new Promise(r => setTimeout(r, ms)), rad = Math.PI / 180;
const meters = (a, b) => Math.hypot((b[0] - a[0]) * 111320, (b[1] - a[1]) * 111320 * Math.cos(a[0] * rad));
const bearing = (a, b) => (Math.atan2((b[1] - a[1]) * Math.cos(a[0] * rad), b[0] - a[0]) / rad + 360) % 360;
const say = text => console.log(`${new Date().toLocaleTimeString()}  ${text}`);
let stopping = false;
async function api(method, path, token, body) {
  const r = await fetch(base + path, { method, headers: { 'Content-Type': 'application/json', ...(token && { Authorization: 'Bearer ' + token }) }, body: body && JSON.stringify(body) });
  const j = await r.json().catch(() => ({}));
  if (!r.ok) throw new Error(j.message ?? `${method} ${path}: ${r.status}`);
  return j;
}

/** A closed loop on real roads. */
class Road {
  constructor(path) { this.path = path; this.cum = [0]; for (let i = 1; i < path.length; i++) this.cum.push(this.cum[i - 1] + meters(path[i - 1], path[i])); this.length = this.cum.at(-1); }
  at(d) {
    d = ((d % this.length) + this.length) % this.length;
    let i = 1; while (i < this.cum.length - 1 && this.cum[i] < d) i++;
    const a = this.path[i - 1], b = this.path[i], k = (d - this.cum[i - 1]) / (this.cum[i] - this.cum[i - 1] || 1);
    return { lat: a[0] + (b[0] - a[0]) * k, lng: a[1] + (b[1] - a[1]) * k, hdg: bearing(a, b) };
  }
}

class Person {
  constructor(email, role) { this.email = email; this.role = role; }
  async signIn() { const { token, user } = await api('POST', '/api/auth/login', null, { email: this.email, password, role: this.role }); this.token = token; this.user = user; }
  connect() {
    const ws = this.ws = new WebSocket(base.replace(/^http/, 'ws') + '/ws/live', { headers: { Authorization: 'Bearer ' + this.token } });
    ws.onopen = () => { if (this.role === 'DRIVER') ws.send('{"t":"online","on":true}'); this.report(); };
    ws.onclose = () => { if (!stopping) setTimeout(() => this.connect(), 3000); };
    ws.onerror = () => {};
  }
  report() { if (this.ws?.readyState === 1 && this.pos) this.ws.send(JSON.stringify({ t: 'loc', acc: 6, spd: this.speed, lat: this.pos.lat, lng: this.pos.lng, hdg: this.pos.hdg })); }
}

class Driver extends Person {
  constructor(n, kph, start) { super(`driver${n}@demo.komyut`, 'DRIVER'); this.cruise = kph / 3.6; this.start = start; this.speed = 0; }
  place(road) { this.road = road; this.d = road.length * this.start; this.pos = road.at(this.d); }
  step() {
    this.speed = this.cruise * (.8 + Math.random() * .4);
    if (this.stop > 0) { this.stop -= TICK; this.speed = 0; }
    else if (this.cruise > 3 && Math.random() < .02) this.stop = 7;      // someone gets on
    this.d += this.speed * TICK; this.pos = this.road.at(this.d);
  }
}

class Commuter extends Person {
  constructor(n) { super(`commuter${n}@demo.komyut`, 'COMMUTER'); this.speed = 0; }
  walk(road, d) { this.road = road; this.d = d; this.pos = road.at(d); }
  async step() {
    if (this.ride) { this.pos = this.ride.pos; this.speed = Math.max(3, this.ride.speed); }
    else { this.speed = 1.2; this.d += this.speed * TICK; this.pos = this.road.at(this.d); }
  }
  async board(driver) {
    this.pos = driver.pos; this.ride = driver; this.report();
    try { await api('POST', '/api/ride', this.token, { plate: driver.user.vehiclePlate, lat: driver.pos.lat, lng: driver.pos.lng }); say(`FRIENDS  ${this.user.fullName} got on ${driver.user.vehiclePlate} and is riding along.`); }
    catch (e) { this.leave(); }
  }
  leave() {
    if (!this.ride) return;
    this.walk(this.ride.road, this.ride.d); this.ride = null;
    api('DELETE', '/api/ride', this.token).catch(() => {});
    say(`FRIENDS  ${this.user.fullName} got off and is walking.`);
  }
}

// n, speed in km/h, where on the loop it starts
const drivers = [new Driver(1, 26, .1), new Driver(2, 34, .3), new Driver(3, 20, .5), new Driver(4, 17, .2), new Driver(5, 38, .6),
  new Driver(16, 30, .03), new Driver(17, 32, .55), new Driver(18, 24, .25), new Driver(19, 16, .7)];
const jam = Array.from({ length: 10 }, (_, i) => new Driver(6 + i, 3, 0));
const [paolo, ana, jun] = [2, 3, 4].map(n => new Commuter(n)), everyone = [...drivers, ...jam, paolo, ana, jun];
const by = n => drivers.find(d => d.email.startsWith(`driver${n}@`));

try {
  for (const p of everyone) await p.signIn();
  const roads = Object.fromEntries((await api('GET', '/api/routes', paolo.token)).map(r => [r.name, new Road(r.path)]));
  for (const d of [...drivers, ...jam]) { if (!roads[d.user.route]) throw new Error(`The backend doesn't know the route "${d.user.route}". Restart it with the newest code.`); d.place(roads[d.user.route]); }
  jam.forEach((d, i) => { d.d = d.road.length * .3 - i * 15; d.pos = d.road.at(d.d); });
  for (const c of [paolo, ana, jun]) await api('PUT', '/api/me/sharing', c.token, { friends: true, drivers: true });
  paolo.walk(by(1).road, by(1).d + 150); ana.walk(by(4).road, by(4).road.length * .35); jun.walk(by(16).road, by(16).d + 60);
} catch (e) {
  console.error(e.cause ? `Can't reach ${base}. Start the backend first.` : `${e.message}\n\nIf the accounts are missing: run sql/migrations/003_ibaan_route.sql and sql/demo_accounts.sql in Supabase, then restart the backend.`);
  process.exit(1);
}
everyone.forEach(p => p.connect());
console.log(`
KOMYUT DEMO IS RUNNING on ${base}

Log in to the app as a COMMUTER:   commuter1@demo.komyut   password ${password}
Tap "Where are you?" under the search bar and choose SM City Lipa, so the demo is around you.

 GPS TRACKING   19 vehicles are moving on 6 routes. Tap one, then "Follow on map".
 TRAFFIC        Tap the traffic light button. Ayala Hwy is jammed, JP Laurel is slow, Tambo and Ibaan are clear.
 TEN IN A ROW   The jam is 10 jeepneys in one spot. They show as one group; tap it to open them up.
 FRIENDS        Open Friends: Paolo, Ana and Jun are moving. Tap one to find them. Bea sent you a request.
 IBAAN ROUTE    Search "Ibaan" and tap the route.
 DRIVER SIDE    Log in as a DRIVER with mydriver@demo.komyut to see commuters. waiting@demo.komyut is for trying approval.

Leave this window open. Ctrl+C stops the demo.
`);
let tick = 0;
setTimeout(() => { if (!stopping) say('TRAFFIC  Speeds are measured now. The road colours in the app are live.'); }, 40_000);
process.on('SIGINT', async () => {
  stopping = true;
  for (const d of [...drivers, ...jam]) if (d.ws?.readyState === 1) d.ws.send('{"t":"online","on":false}');
  await Promise.allSettled([paolo, ana, jun].flatMap(c => [api('DELETE', '/api/ride', c.token), api('PUT', '/api/me/sharing', c.token, { friends: false, drivers: false })]));
  await wait(400); console.log('Demo stopped. Everyone is off the map.'); process.exit();
});
for (;;) {
  await wait(TICK * 1000);
  tick++;
  for (const p of everyone) { await p.step(); if (p.role === 'DRIVER' || tick % 2) p.report(); }
  if (tick === 6) await jun.board(by(16));
  if (tick % 60 === 8) await paolo.board(by(1));
  if (tick % 60 === 45) paolo.leave();
}
