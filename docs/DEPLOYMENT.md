# Deploying Komyut

## 1. Database

Take a backup first (Supabase: Database > Backups). Then, in the SQL Editor:

- Existing Sakay database: run `sql/migrations/001_komyut.sql`, then `002_driver_approval.sql` and `003_ibaan_route.sql`. They add columns, tables and indexes and remove nothing. `rentals` and `vehicle_reviews` stay but are unused.
- New database: run `sql/schema.sql`, then the migrations.

Run them before starting the new backend, which checks the schema at startup. Never leave `sql/demo_data.sql` or `sql/demo_accounts.sql` accounts in production: their passwords are public. The removal commands are at the top of `demo_accounts.sql`. If the old Sakay sample accounts (`@sakay.ph`, password `password123`) exist, delete them or change their passwords.

Migration 001 also enables row level security, so Supabase's public REST API cannot read these tables. The backend is unaffected because it connects as their owner.

## 2. Backend

    cd backend
    ./mvnw package
    java -Xmx512m -jar target/komyut-backend-1.0.0.jar

| Variable | Required | Meaning |
|---|---|---|
| `SPRING_DATASOURCE_URL` | yes | `jdbc:postgresql://<pooler host>:5432/postgres?sslmode=require` |
| `SPRING_DATASOURCE_USERNAME` | yes | `postgres.<project ref>` |
| `SPRING_DATASOURCE_PASSWORD` | yes | database password |
| `PORT` | no | default 8082 |
| `SPRING_DATASOURCE_HIKARI_MAXIMUM_POOL_SIZE` | no | default 10; keep it under your Supabase pooler limit |
| `SERVER_FORWARD_HEADERS_STRATEGY` | behind a proxy | set to `native`, so login limits see real client addresses |
| `KOMYUT_WEB_ORIGINS` | no | websites allowed to read routes and terminals, comma separated; default `https://komyutlipa.vercel.app` |
| `JAVA_OPTS` | no | container only; default fits 512 MB |

### Free start on Render

1. Render: **New > Blueprint**, choose this repository and the `komyut-rebuild` branch. It reads `render.yaml` and asks for the three database values.
2. Open `https://YOUR-SERVER/health`. It should say `OK`.
3. Vercel, waitlist project: set `KOMYUT_API_URL` to `https://YOUR-SERVER` and redeploy. Moving to a paid server later is this one change (plus a new build of the phone apps, which have their own `KomyutApiUrl`).

The free plan sleeps after 15 minutes without traffic, wakes slowly, and Render says not to use it for production. Use it for testing. Upgrade by changing `plan: free` in `render.yaml`.

A build made on a computer that has `application.properties` contains it. Build release jars from a clean checkout or CI.

The host must provide HTTPS, allow WebSocket on `/ws/live` with an idle timeout above 30 s, stay always on (free tiers that sleep will drop live tracking), and run **one instance**: live positions are in that process's memory. Health check: `GET /api/health`. A restart clears live positions; apps reconnect and drivers reappear by themselves.

## 3. Approving drivers

New drivers can use the map but cannot go live until an administrator approves them.

1. Make your own account an administrator, once, in the Supabase SQL Editor. The app has no way to do this:

       UPDATE users SET is_admin = TRUE WHERE email = '...';

2. In the app, open **Profile**, then **Driver requests**. Approve or decline there, or remove an approval later, which takes the vehicle off the map at once.

The driver's app picks up the decision within seconds if it is open. The server checks the administrator flag in the database on every request.

## 4. Apps

Release builds require the server address.

Android (Play Store bundle):

    dotnet publish SakaynectApp -f net11.0-android -c Release -p:KomyutApiUrl=https://YOUR-SERVER \
      -p:AndroidKeyStore=true -p:AndroidSigningKeyStore=/path/komyut.keystore -p:AndroidSigningKeyAlias=komyut \
      -p:AndroidSigningKeyPass=env:KOMYUT_KEY_PASS -p:AndroidSigningStorePass=env:KOMYUT_STORE_PASS

Keep the keystore outside the repository and back it up; updates are impossible without it. If the Android SDK is not found, add `-p:AndroidSdkDirectory=...`. The app id is `ph.komyut.app`, so it installs next to old Sakay builds.

Windows:

    dotnet publish SakaynectApp -f net11.0-windows10.0.19041.0 -c Release -p:KomyutApiUrl=https://YOUR-SERVER

## Before a public launch

- **Map tiles.** The app uses Esri's World Street Map. Check Esri's terms and get an API key or another provider for commercial use.
- **Routes.** `routes.json` comes from OSRM through a few waypoints, and some stretches take side streets real drivers may not. Have each terminal confirm its route, edit `tools/fetch-routes.mjs`, and run `node tools/fetch-routes.mjs backend/src/main/resources/routes.json`.
- **Email addresses are not verified.** Someone could register with another person's address and receive a friend request meant for them. Add email confirmation and password reset before opening registration widely.
- **Google Play.** Needs a privacy policy, a foreground location declaration for the driver service, and a way to delete an account. Account deletion is not built yet.
- **Traffic thresholds** in `TrafficService` are starting values. Calibrate them with real trips.

## Growing past one server

The first limits are the single instance and the database pool, not CPU (see TESTING.md). To run several instances, share live positions through Redis publish/subscribe. PostGIS is not needed, because positions are never queried from the database.
