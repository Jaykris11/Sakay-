# Testing Komyut

    cd backend && ./mvnw test

Tests run against a temporary PostgreSQL built from the files in `sql/`, never your configured database. They cover sign-in and rate limits, access without a session, who can see commuters and friends, area filtering, stale vehicles, ETA direction, traffic honesty and re-running the migration.

## App checks

Checked by hand on 25 December 2026 against the load test server. There are no automated UI tests.

- **Windows:** sign-in, map, traffic, vehicle details, follow, search, friends, sharing, driver screens, lost connection.
- **Windows, after the Jepoy redesign:** intro, login, registration form, zoom, demo drivers on the map, pop-ups, driver requests, live approval, repeated sign-out.
- **Android 16 emulator, Release build, before the redesign:** sign-in, location permission, vehicle list and details, dragging the sheet, friends, profile, a driver staying live in the background, going offline, app icon.
- **Not checked:** the redesigned screens on Android (they build but were not run), a physical phone, battery use, real GPS on the road, older Android versions, a screen reader. The emulator ran short of memory and showed "Komyut isn't responding" once while starting, so watch for that on a real phone.

## Load test

    cd backend && ./mvnw spring-boot:test-run -Dspring-boot.run.main-class=com.sakaynect.LoadTestServer
    node tools/load-test.mjs 1000 25        # second terminal, Node 22 or newer

20% of the users drive real routes and report every 3 s. The rest share every 10 s, watch a phone-sized area and call the API. Afterwards a fifth of them drop and reconnect at once.

Measured 25 December 2026 on one 12-thread Windows laptop that ran the backend (512 MB heap), PostgreSQL and the clients together:

| | 100 users | 500 users | 1,000 users |
|---|---|---|---|
| Connected / failed / dropped | 100 / 0 / 0 | 500 / 0 / 0 | 1,000 / 0 / 0 |
| Location updates per second | 14 | 73 | 146 |
| Update received to client, p50 / p95 | 1.0 / 1.8 s | 1.0 / 1.9 s | 1.1 / 2.0 s |
| API response, p50 / p95 | 8 / 12 ms | 6 / 9 ms | 5 / 79 ms |
| API errors | 0 | 0 | 0 |
| Database transactions per second | 5 | 18 | 32 |
| Backend heap in use | 179 MB | 116 MB | 241 MB |
| Backend CPU (cores) | 0.01 | 0.09 | 0.34 |
| Data per user per minute | 57 KB | 206 KB | 356 KB |
| Mass reconnect, p95 | 37 ms | 101 ms | 174 ms |

Most of the delay is the 2 s broadcast interval, which is deliberate: it merges updates and saves battery and data.

**What this does not show.** There was no internet or mobile network in between, and the database was local. A hosted server with Supabase adds round-trip time to API calls and sign-in, and its pooler limit caps parallel queries. The runs were short, so they say nothing about slow leaks. Repeat the test against a staging deployment before promising 1,000 users in production.

## Demo accounts

Run `sql/demo_accounts.sql` in Supabase. Every password is `KomyutDemo5`.

| Account | Role | Vehicle |
|---|---|---|
| `driver1@demo.komyut` | Driver | Jeepney DEMO 101, SM City Lipa to Robinsons |
| `driver2@demo.komyut` | Driver | Jeepney DEMO 102, Public Market to Tambo Exit |
| `driver3@demo.komyut` | Driver | Tricycle DEMO 103, SM City Lipa to Sabang |
| `driver4@demo.komyut` | Driver | Tricycle DEMO 104, Public Market to DLSL |
| `driver5@demo.komyut` | Driver | Bus DEMO 105, SM Lipa to STAR Tollway |
| `commuter1@demo.komyut`, `commuter2@demo.komyut` | Commuters, already friends | |

With the backend running, double-click `tools/demo-drivers.cmd` (needs Node 22+). It signs in as the five drivers and moves them along their real routes until you close it. Log in to the app as a commuter to watch.
Don't use a driver in the app while the script is driving the same one: both would report a position. Demo vehicles show on the map but are never saved into traffic history.
