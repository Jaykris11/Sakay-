# Sakay!

Live multi-platform transit, TODA, *Arkila* rental, and Area Traffic tracker for **Lipa City, Batangas**, built with:
- **Database:** Supabase (PostgreSQL / SQL)
- **Backend (Eclipse IDE):** Java 17 + Spring Boot 3.4.1 + Spring Data JPA (`backend/`)
- **Frontend (Mobile & PC):** .NET 11 MAUI + **OpenStreetMap / Esri World Street Map** + **OSRM** (`SakaynectApp/`)

---

## Key Features
- **Live Vehicle & TODA Tracking:** Real-time road-following vehicles (Jeepneys, Buses, Tricycles) and live TODA queue counts (`parked_inside` / `capacity`).
- **Commuter & Driver Flows:** Boarding (`Ride this vehicle`), **Wave** within 250 m, **"Para Po!"** drop-off alerts, ***Arkila*** group vehicle rentals, **Friend Radar**, **Kumpare** driver presets, and post-ride **ratings & comments**.
- **Area Traffic & Habitual Ride Alert:** Non-intrusive toggleable Lipa corridor traffic overlay (`TrafficToggleBtn` / Profile `Area traffic layer` switch) + **15+ ride habitual corridor alert** showing area name, traffic status (`MODERATE` / `HEAVY`), and **estimated clearance/easing time** (clearly labeled as an estimate).

---

## Setup & Running Locally

### 1. Supabase (SQL)
1. Run `sql/schema.sql` in **Supabase Dashboard → SQL Editor → New Query** for the base schema and Lipa City demo accounts (all demo accounts use password `password123`).
2. Run `sql/area_traffic_habitual.sql` to add `user_corridor_rides` and seed 15+ rides for `juan@sakay.ph` and `kuya.ben@sakay.ph` (safe to run independently; backend also keeps an in-memory fallback).

### 2. Eclipse IDE (Java Backend)
- Import `backend/` as **Existing Maven Project**.
- Copy `backend/src/main/resources/application-example.properties` to `application.properties` (excluded by `.gitignore`) and fill in your Supabase PostgreSQL Session Pooler credentials.
- Run `SakaynectApplication.java` as **Java Application** (`http://localhost:8080`).

### 3. Visual Studio 2022 / .NET 11 MAUI (`SakaynectApp/`)
- Open `SakaynectApp/SakaynectApp.csproj` (targets `net11.0-android` and `net11.0-windows10.0.19041.0`) and press **F5**.

---

## Documentation
- **BSU CICS Project Report Draft:** [docs/SAKAY_BSU_CICS_Report.md](docs/SAKAY_BSU_CICS_Report.md)
