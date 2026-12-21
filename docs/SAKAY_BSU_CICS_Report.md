<div align="center">

Republic of the Philippines  
**BATANGAS STATE UNIVERSITY**  
*The National Engineering University*  
**Lipa Campus**  
A. Tanco Drive, Brgy. Marawoy, Lipa, Batangas, Philippines 4217  
Tel Nos.: (+63 43) 980-0385; 980-0387; 980-0392 to 94 loc. 3130  
E-mail Address: cics.lipa@g.batstate-u.edu.ph | Website Address: http://www.batstate-u.edu.ph

---

# SAKAY: MULTI-PLATFORM LIPA CITY PUBLIC TRANSIT, TODA, AND AREA TRAFFIC TRACKING SYSTEM

A Project presented to the  
**College of Informatics and Computing Sciences**  
**BATANGAS STATE UNIVERSITY**  
The National Engineering University — Lipa

In Partial Fulfillment of the Requirements for the Course:  
**[COURSE CODE — e.g., OOP 101 / IT 211 — Object-Oriented Programming]**

By:  
**[Member 1 — Last Name, First Name]**  
**[Member 2 — Last Name, First Name]**  
**[Member 3 — Last Name, First Name]**  
**[Member 4 — Last Name, First Name]**

**[Section / Group Number]**  
**2026**

*Leading Innovations, Transforming Lives, Building the Nation*

</div>

---

## Project Team

| Role | Member |
| :--- | :--- |
| Team Leader / Lead Developer | `[Member 1 — Full Name]` |
| UI/UX Designer & Document Specialist | `[Member 2 — Full Name]` |
| Backend / Database Developer | `[Member 3 — Full Name]` |
| QA & Integration Developer | `[Member 4 — Full Name]` |

---

## 1. Project Overview

**SAKAY (Sakay!)** is a multi-platform public transit, TODA, and commuter mobility application tailored for **Lipa City, Batangas**. It connects **Commuters** and **Drivers** (Jeepneys, Tricycles, and Buses) on a live interactive map using **OpenStreetMap / Esri World Street Map** and **OSRM** road-following routes.

- **Commuter Capabilities:** View live active vehicles along Lipa City corridors (SM City Lipa, Robinsons Place Lipa, Lipa Public Market, De La Salle Lipa Marawoy, Big Ben Sabang, Tambo / STAR Tollway), inspect TODA unit availability, board vehicles, send **Wave** beacons within 250 m, trigger **"Para Po!"** drop-off alerts, book ***Arkila*** group rentals, track friends via **Friend Radar**, submit post-ride ratings/comments, and toggle the non-intrusive **Area Traffic Layer** with **15+ ride habitual corridor alerts**.
- **Driver Capabilities:** Operate on a locked TODA route with Start/Stop Ride controls, receive boarding and **"Para Po!"** alerts, track passenger count, remaining distance, and estimated earnings (`Krudo → Boundary → KITA`), accept or decline *Arkila* rental requests, broadcast **Kumpare** road updates, view passenger reviews, and receive non-intrusive habitual corridor traffic estimates.
- **Architecture:** Java 17 + Spring Boot 3.4.1 + Spring Data JPA backend (`backend/`), Supabase PostgreSQL database (`sql/schema.sql`, `sql/area_traffic_habitual.sql`), and .NET 11 MAUI client (`SakaynectApp/`) targeting Android and Windows.

---

## 2. SDG Alignment

- **SDG 11: Sustainable Cities and Communities** — Encourages public transit ridership (jeepneys, tricycles, buses) in Lipa City through real-time visibility, TODA queue transparency, and non-intrusive area traffic awareness.
- **SDG 9: Industry, Innovation, and Infrastructure** — Modernizes local TODA and commuter coordination using open mapping standards (Leaflet/Esri/OSRM) and cloud-backed PostgreSQL persistence.
- **SDG 8: Decent Work and Economic Growth** — Helps local drivers track daily passenger boarding, fare earnings, *Arkila* group rentals, and service ratings.

---

## 3. Week-by-Week Milestone Checklist

### Week 13: System Assignment & Requirements Proposal
- [x] Group Leader and member roles finalized and registered.
- [x] System scope defined for Lipa City multi-platform transit & TODA tracking.
- [ ] Developer Team presents the System Requirements Proposal.
- [ ] Approved System Scope Matrix signed by the Team Leader and Instructor.

### Week 14: System Design & Database Schema Setup
- [x] Official BSU CICS Project Document Template initialized.
- [x] System Architecture & Workflows drafted (Use Case, Context, Level 0 DFD, Flowchart).
- [x] Relational Database Schema designed and deployed in Supabase PostgreSQL (`users`, `todas`, `vehicles`, `route_stops`, `friendships`, `rentals`, `vehicle_reviews`, `user_corridor_rides`).
- [x] UI/UX Wireframes and screen navigation flow finalized.
- [x] Database connection tested via Spring Data JPA + PostgreSQL Session Pooler.

### Week 15: Core OOP Logic & UI Development
- [x] .NET 11 MAUI screens (`LoginPage`, `HomePage`) and Leaflet map (`sakay_map.html`) linked to Spring Boot REST APIs.
- [x] Input validation and role-based routing (`COMMUTER` vs. `DRIVER`) implemented.
- [x] Core OOP models, services, and repositories created (`User`, `Vehicle`, `Toda`, `Rental`, `TrafficService`, `FareCalculator`, `NotifyService`).
- [x] Basic CRUD operations working between MAUI client and Supabase.

### Week 16: Full Persistence, QA Testing & Document Drafting
- [x] Full transit flows (TODA counts, Wave, "Para Po!", *Arkila*, Friend Radar, ratings) + Area Traffic & 15+ Ride Habitual Alert integrated.
- [ ] Internal QA & Lipa City field/beta testing conducted against the test matrix.
- [x] System Documentation draft completed using the BSU CICS template.

### Week 17: Final Refinement, Documentation & Defense Day
- [ ] IDE code screenshots pasted into the MS Word report with **Red Box Highlighting** applied.
- [ ] Screenshot descriptions (2–3 sentences each) finalized in the Word document.
- [ ] Source code repository and final Word report uploaded to Google Classroom.
- [ ] Live System Demonstration & Final Project Defense completed before the Instructor/panel.

---

## 4. System Design

### 4.1 Use Case Diagram

```mermaid
flowchart LR
    C["Commuter"] --> UC1(("Login / Register"))
    C --> UC2(("View Live Map & TODAs"))
    C --> UC3(("Board / Wave / Para Po"))
    C --> UC4(("Request Arkila Rental & Rate"))
    C --> UC5(("Friend Radar"))
    C --> UC6(("Toggle Area Traffic & View 15+ Ride Alert"))

    D["Driver"] --> UC1
    D --> UC7(("Start / Stop Locked TODA Ride"))
    D --> UC8(("Accept / Complete Arkila Rental"))
    D --> UC9(("Send Kumpare & View Reviews"))
    D --> UC6
```

*Description:* Both Commuter and Driver authenticate into role-specific views. Commuters track vehicles/TODAs, board, wave, send "Para Po!", book *Arkila* rentals, and check friends; Drivers manage locked TODA rides, accept rentals, and view ratings. Both roles can toggle the non-intrusive Area Traffic layer and receive 15+ ride habitual corridor traffic estimates.

### 4.2 Context Diagram

```mermaid
flowchart LR
    C["Commuter"] -- "Credentials, Location, Wave, Para Po, Rent, Reviews" --> S["0\nSAKAY System"]
    S -- "Live Map State, TODA Counts, Friend Radar, Traffic Estimates" --> C
    D["Driver"] -- "Credentials, Start/Stop Ride, Occupancy, Rent Actions, Kumpare" --> S
    S -- "Waiting Pins, Para Po Alerts, Trip Earnings, Traffic Estimates" --> D
```

*Description:* SAKAY acts as a single centralized transit platform exchanging real-time state, ride actions, rental updates, and corridor traffic estimates between Commuter and Driver clients.

### 4.3 Data Flow Diagram (Level 0)

```mermaid
flowchart LR
    C["Commuter"] --> P1["1.0 Authenticate User"]
    D["Driver"] --> P1
    P1 <--> D1[("D1: users")]

    C --> P2["2.0 Live Transit, TODA & Rental Engine"]
    D --> P2
    P2 <--> D2[("D2: vehicles / todas / route_stops / rentals")]

    C --> P3["3.0 Notifications, Reviews & Traffic Alerts"]
    D --> P3
    P3 <--> D3[("D3: vehicle_reviews / user_corridor_rides")]
```

*Description:* Level 0 DFD divides SAKAY into Authentication (`1.0`), Live Transit/TODA/Rental Simulation (`2.0`), and Real-Time Notifications, Reviews & Area Traffic/Habitual Ride Alerts (`3.0`), backed by Supabase PostgreSQL data stores.

### 4.4 System Flowchart

```mermaid
flowchart TD
    A(["Start App"]) --> B["LoginPage: Enter Email & Password"]
    B --> C{"Valid Account & Role?"}
    C -- "No" --> B
    C -- "Commuter" --> D["HomePage (Commuter): Setup Area/Route, Map, TODAs, Wave, Para Po, Arkila, Traffic Toggle"]
    C -- "Driver" --> E["HomePage (Driver): Locked TODA, Start/Stop Ride, Boarding, Para Po, Rent, Traffic Toggle"]
    D --> F["Logout"]
    E --> F
    F --> G(["End / Return to Login"])
```

### 4.5 Entity Relationship Diagram (ERD)

```mermaid
erDiagram
    USERS ||--o{ VEHICLES : "drives (driver_email)"
    USERS ||--o{ FRIENDSHIPS : "has (user_email)"
    USERS ||--o{ RENTALS : "requests/drives"
    USERS ||--o{ USER_CORRIDOR_RIDES : "logs 15+ rides"
    TODAS ||--o{ VEHICLES : "contains (toda_name)"
    VEHICLES ||--o{ VEHICLE_REVIEWS : "receives (plate)"
```

*Description:* Core tables in `sql/schema.sql` and `sql/area_traffic_habitual.sql` store accounts (`users`), terminals (`todas`), active/parked units (`vehicles`), stops (`route_stops`), social links (`friendships`), group rentals (`rentals`), ratings (`vehicle_reviews`), and per-corridor ride counts (`user_corridor_rides`).

### 4.6 UI/UX Wireframes & Navigation Flow

```mermaid
flowchart LR
    L["LoginPage"] --> H["HomePage (Full-Screen Leaflet Map)"]
    H --> T1["Tab: Map (Vehicles, TODAs, Traffic Toggle, Ride/Rent Cards)"]
    H --> T2["Tab: Friends (Friend Radar & Follow)"]
    H --> T3["Tab: Profile (Reviews, Alerts & Traffic Layer Switch, Logout)"]
```

---

## 5. Test Cases & Lipa Field / Beta Testing

| Test Case ID | Description | Test Case Scenario | Expected Result | Status |
| :--- | :--- | :--- | :--- | :--- |
| TC-01 | Toggleable Area Traffic Layer (Map & Profile) | Tap the `🚦` button on the map or toggle `Area traffic layer` in Profile | Traffic corridor polylines and compact `Est. ~Xm` pills appear when ON and clear cleanly when OFF without blocking vehicle/TODA taps | `[PASS / PENDING DEVICE QA]` |
| TC-02 | Habitual Ride Alert (15+ Rides) | Log in as `juan@sakay.ph` (16 rides seeded in `SM City Lipa – Ayala Hwy` with `HEAVY` traffic) | Non-intrusive standard banner appears: `SM City Lipa – Ayala Hwy • HEAVY traffic` with `16 rides logged • Est. easing in ~14 min (estimate)` | `[PASS / PENDING DEVICE QA]` |
| TC-03 | Clearance Estimate Labeling | Inspect traffic pill and habitual alert body text | Clearance time is explicitly labeled as an estimate (`Est. easing in ~X min (estimate)`) | `PASS` |
| TC-04 | Non-Interference with Existing Flows | With Traffic Layer ON and Habitual Alert active, trigger Board, Wave, `PARA PO!`, and *Arkila* rent | All existing flows execute normally; `trafficLayer` sits below `routeLayer` and `markerLayer` with `interactive: false` | `[PASS / PENDING DEVICE QA]` |
| TC-05 | Lipa Stress Test: Driver Data, Battery & Mounted Phone | Run Driver mode on Android for 30+ min mounted on dashboard over mobile data | 4s polling cadence stays stable; Start/Stop Ride and locked TODA route remain readable without screen clutter | `[PENDING LIPA FIELD TEST]` |
| TC-06 | Lipa Stress Test: Low-Distraction "Para Po!" Alerts | Trigger `PARA PO!` on Jeepney/Bus vs. Tricycle while driving | Urgent red banner + single bell + Taglish TTS plays cleanly without blocking map or requiring multi-step dismissal | `[PENDING LIPA FIELD TEST]` |
| TC-07 | Lipa Stress Test: TODA Boundary & Queue Alignment | Verify `SM Lipa TODA`, `Plaza TODA`, `Lipa–Robinsons Assoc.`, `Lipa–Tambo Assoc.`, `Lipa Grand Terminal` coordinates and counts | TODA pins match Lipa landmarks and `parked_inside` decrements on Start Ride and increments on Stop Ride | `[PENDING LIPA FIELD TEST]` |
| TC-08 | Brand & Name Clarity | Inspect UI headers, login, trip summary, and alerts | Consistent `Sakay!` / `SAKAY` branding across screens with clear Commuter vs. Driver labels | `PASS` |

---

## 6. Code Screenshots and Descriptions (Highlight Guide)

> **Note for MS Word Finalization:** Capture dark-theme IDE screenshots of the code ranges below and draw **Red Highlight Boxes** around the noted blocks before submitting.

### 6.1 Highlight 1 (Red Box): GUI Layout, Traffic Toggle & Notification Settings
- **Target File 1:** `SakaynectApp/Pages/HomePage.xaml` (Lines 169–175: `TrafficToggleBtn`; Line 556: `NfyTrafficSwitch`)
- **Target File 2:** `SakaynectApp/Pages/HomePage.Notify.cs` (`OnToggleTrafficTapped`, `OnTrafficSwitchToggled`, `PushTrafficLayerAsync`)
- **Suggested Description:** The `TrafficToggleBtn` floating map control and `NfyTrafficSwitch` profile toggle allow commuters and drivers to enable or disable the Lipa City area traffic overlay at any time without cluttering the map. When toggled, `PushTrafficLayerAsync` updates the Leaflet `trafficLayer` in `sakay_map.html` while keeping vehicle, TODA, and route interactions unobstructed.

### 6.2 Highlight 2 (Red Box): Database Connection & Persistent Corridor Ride Tracking
- **Target File 1:** `sql/area_traffic_habitual.sql` (`user_corridor_rides` table & seed data)
- **Target File 2:** `backend/src/main/java/com/sakaynect/service/TrafficService.java` (`recordRide`, `getHabitualAlerts`)
- **Suggested Description:** `TrafficService` persists per-user corridor ride counts in Supabase PostgreSQL (`user_corridor_rides`) via `UserCorridorRideRepository`, with an in-memory fallback if the migration has not yet been applied. Once a user reaches 15 or more rides in a corridor that currently has `MODERATE` or `HEAVY` traffic, `getHabitualAlerts` emits an alert containing the area name, ride count, and estimated clearance time.

### 6.3 Highlight 3 (Red Box): Core OOP Classes & Notification Matrix
- **Target File 1:** `SakaynectApp/Notify/NotifyMatrix.cs` (`HabitualTrafficAlert` spec)
- **Target File 2:** `SakaynectApp/Notify/NotifyDetector.cs` (`HabitualTrafficPass`)
- **Suggested Description:** `NotifyMatrix` centralizes priority, icon, sound, haptic feedback, and cooldown rules for every event, including `HabitualTrafficAlert` (2-minute cooldown, standard priority). `NotifyDetector.HabitualTrafficPass` evaluates incoming `HabitualAlerts` on each poll and dispatches non-intrusive banners through `NotifyService`.

### 6.4 Highlight 4 (Red Box): Requirement Traceability & SDG Alignment
- **Target File:** `backend/src/main/java/com/sakaynect/controller/TransitController.java` (`toggleDriverRide`, `boardVehicle`) & `NotifyController.java` (`state`)
- **Suggested Description:** `TransitController` records corridor rides whenever a driver starts a route or a commuter boards a vehicle, directly feeding `TrafficService` without altering core TODA, Wave, "Para Po!", or *Arkila* logic. This supports SDG 11 and SDG 9 by giving Lipa commuters and drivers actionable corridor traffic estimates while preserving all existing transit workflows.

---

*Approved By:*  
**`[Instructor Name — e.g., Mr. Rancel Q. Dela Cruz]`**  
Course Facilitator
