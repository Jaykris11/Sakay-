# Testing Komyut

    cd backend && ./mvnw test

Tests run against a temporary PostgreSQL built from the files in `sql/`, never your configured database. They cover sign-in and rate limits, access without a session, who can see commuters and friends, area filtering, stale vehicles, ETA direction, traffic honesty and re-running the migration.

## App checks

Checked by hand on 25 December 2026 against the load test server. There are no automated UI tests.

- **Windows:** sign-in, map, traffic, vehicle details, follow, search, friends, sharing, driver screens, lost connection.
- **Windows, earlier design:** intro, login, registration form, zoom, pop-ups, driver requests, live approval, repeated sign-out, and the full demo: tracking, crowds, traffic, friends, choosing a starting place, the Ibaan route, a driver going live.
- **Windows, jeepney logo and traffic first:** intro, both logins, form error, home as commuter and as driver, traffic headline changing with the demo, pop-up, friends, profile, a driver waiting for approval.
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

## Full demo

1. In Supabase run `sql/migrations/003_ibaan_route.sql`, then `sql/demo_accounts.sql` (both can be run again safely).
2. Restart the backend, then double-click `tools/demo.cmd` (needs Node 22+). Leave its window open; it says what is happening.
3. Log in to the app. Every password is `KomyutDemo5`.

| Log in as | To see |
|---|---|
| `commuter1@demo.komyut` (commuter) | Everything: 19 moving vehicles, live traffic, a crowd of 10 jeepneys, three friends on the move, a friend request |
| `mydriver@demo.komyut` (driver) | The driver side. The script never touches this account. Nearby commuters appear only if this device's real location is within 1 km of them |
| `waiting@demo.komyut` (driver) | A driver waiting for approval, to try with an administrator account |

The other accounts (`driver1` to `driver19`, `commuter2` to `commuter5`) are the cast. Don't log in as them while the script runs: both would report a position.

The cast signs in and reports positions the way phones do, so this tests the real system. Speeds are chosen so Ayala Hwy is heavy or jammed, JP Laurel Hwy slow, and Tambo and Ibaan clear; the backend measures them itself after about 30 seconds. Demo vehicles are never saved into traffic history.
