# Sakay!

Live multi-platform transit & TODA tracker built with:
- **Database:** Supabase (PostgreSQL / SQL)
- **Backend (Eclipse IDE):** Java 17 + Spring Boot + Live Vehicle/TODA Simulation (`@Scheduled`)
- **Frontend (Mobile & PC):** .NET MAUI + **OpenStreetMap** (no map API key required!)

---

## API Keys & Credentials Needed
1. **OpenStreetMap:** **No API key needed.**
2. **Supabase:** You do **not** need the Supabase REST `anon` key—only your **PostgreSQL Session Pooler** connection details from **Supabase → Connect → Session Pooler**:
   - **Host**, **User** (`postgres.<project-ref>`), and **Database Password**.
   - Put these in: `backend/src/main/resources/application.properties`.

---

## Where to Open the Files

### 1. Supabase (SQL)
- Open `sql/schema.sql`, copy all contents, paste into **Supabase Dashboard → SQL Editor → New Query**, and click **Run**.

### 2. Eclipse IDE (Java Backend + Live Simulation)
- Open **Eclipse IDE** → **File → Import… → Maven → Existing Maven Projects**.
- Browse to: `C:\Users\yakam\.gemini\antigravity\scratch\sakaynect\backend`
- Edit `src/main/resources/application.properties` with your Supabase Session Pooler Host, User, and Password.
- Open `src/main/java/com/sakaynect/SakaynectApplication.java` → Right-click → **Run As → Java Application**.
- Test in browser: `http://localhost:8080/api/health` and `http://localhost:8080/api/transit/state?email=juan@sakay.ph`.

### 3. Visual Studio 2022 (.NET MAUI App)
- Open: `C:\Users\yakam\.gemini\antigravity\scratch\sakaynect\SakaynectApp\SakaynectApp.csproj`
- Select **Windows Machine** (PC) or an **Android Emulator** (Mobile) and press **F5**.

---

## Seeded Demo Accounts (Password: `password123`)
- **Commuter:** `juan@sakay.ph` (has friends Ana Reyes & Marco Santos riding nearby)
- **Tricycle TODAs (max 4):** `kuya.jun@sakay.ph` / `mang.ed@sakay.ph` (Cubao TODA), `kuya.rico@sakay.ph` / `mang.noel@sakay.ph` (España TODA)
- **Jeepney TODAs (max 18):** `kuya.ben@sakay.ph` / `manong.lito@sakay.ph` (Cubao–Divisoria), `kuya.dan@sakay.ph` / `manong.rey@sakay.ph` (Shaw–Pasig)
- **Bus Terminal (max 25):** `ate.liza@sakay.ph` / `ate.may@sakay.ph` (EDSA Carousel)
