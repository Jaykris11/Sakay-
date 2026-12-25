# Komyut

Live jeepneys, tricycles and buses for Lipa City, Batangas. Commuters see vehicles moving on a map, drivers see commuters who chose to share, and friends can see each other. Komyut is not a ride-hailing app.

- `backend/`: Java 17, Spring Boot 3.4, PostgreSQL (Supabase), WebSocket
- `SakaynectApp/`: .NET 11 MAUI app for Android and Windows
- `sql/`: schema, migrations, sample data for development
- `brand/`: logos, illustrations and the script that generates every app graphic
- `tools/`: load test, route geometry download

## How it works

| | |
|---|---|
| Vehicles | A driver goes live and the phone's GPS is sent about every 3 s. Fixes are matched to the route's road. No fix for 30 s shows as delayed, 2 min removes it. Nothing is simulated. |
| Traffic | Measured from the speed of live vehicles. "Live" needs two vehicles within 10 minutes. Otherwise it is an estimate from past observations for that weekday and hour, or unknown. |
| Drivers | Approved drivers who are live see commuters within 1 km who opted in: a spot rounded to about 100 m, no name. |
| Friends | Both people must add each other, and each decides whether to share. |

Positions live in memory only. Location updates never write to the database.

## Run it locally

1. New database: run `sql/schema.sql`, then everything in `sql/migrations/` in order.
   Existing Sakay database: run only the migrations you haven't run yet.
   To try it out with moving vehicles, add `sql/demo_accounts.sql` (see [docs/TESTING.md](docs/TESTING.md)).
2. Copy `backend/src/main/resources/application-example.properties` to `application.properties` (git-ignored) and fill it in.
3. `cd backend && ./mvnw spring-boot:run` (needs a JDK 17 or newer)
4. Open `SakaynectApp/SakaynectApp.csproj` in Visual Studio and run it.

Deploying, environment variables, app builds and driver approval: [docs/DEPLOYMENT.md](docs/DEPLOYMENT.md).
Tests and load results: [docs/TESTING.md](docs/TESTING.md).
