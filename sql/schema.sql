-- Sakay! Lipa City, Batangas Schema & Seed Data (with Rentals & Driver Ride Control)
-- Run this in Supabase Dashboard -> SQL Editor -> New Query

DROP TABLE IF EXISTS rentals CASCADE;
DROP TABLE IF EXISTS friendships CASCADE;
DROP TABLE IF EXISTS route_stops CASCADE;
DROP TABLE IF EXISTS vehicles CASCADE;
DROP TABLE IF EXISTS todas CASCADE;
DROP TABLE IF EXISTS users CASCADE;

CREATE TABLE users (
    id BIGSERIAL PRIMARY KEY,
    full_name VARCHAR(120) NOT NULL,
    email VARCHAR(150) NOT NULL UNIQUE,
    password_hash VARCHAR(255) NOT NULL,
    role VARCHAR(20) NOT NULL CHECK (role IN ('COMMUTER', 'DRIVER')),
    vehicle_type VARCHAR(20) CHECK (vehicle_type IN ('TRICYCLE', 'JEEPNEY', 'BUS')),
    vehicle_plate VARCHAR(30),
    toda_name VARCHAR(120),
    locked_route VARCHAR(150),
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE todas (
    id BIGSERIAL PRIMARY KEY,
    name VARCHAR(120) NOT NULL UNIQUE,
    vehicle_type VARCHAR(20) NOT NULL CHECK (vehicle_type IN ('TRICYCLE', 'JEEPNEY', 'BUS')),
    route_name VARCHAR(150) NOT NULL,
    area_name VARCHAR(120) NOT NULL,
    lat DOUBLE PRECISION NOT NULL,
    lng DOUBLE PRECISION NOT NULL,
    capacity INT NOT NULL,
    parked_inside INT NOT NULL DEFAULT 0,
    etd_seconds INT NOT NULL DEFAULT 180,
    queue_left INT NOT NULL DEFAULT 3
);

CREATE TABLE vehicles (
    id BIGSERIAL PRIMARY KEY,
    label VARCHAR(80) NOT NULL,
    plate VARCHAR(30) NOT NULL UNIQUE,
    vehicle_type VARCHAR(20) NOT NULL CHECK (vehicle_type IN ('TRICYCLE', 'JEEPNEY', 'BUS')),
    toda_name VARCHAR(120) NOT NULL,
    route_name VARCHAR(150) NOT NULL,
    driver_email VARCHAR(150),
    passengers INT NOT NULL DEFAULT 0,
    capacity INT NOT NULL,
    lat DOUBLE PRECISION NOT NULL,
    lng DOUBLE PRECISION NOT NULL,
    waypoint_index INT NOT NULL DEFAULT 0,
    is_riding BOOLEAN NOT NULL DEFAULT FALSE,
    available_for_rent BOOLEAN NOT NULL DEFAULT TRUE,
    direction_text VARCHAR(255) NOT NULL
);

CREATE TABLE route_stops (
    id BIGSERIAL PRIMARY KEY,
    name VARCHAR(120) NOT NULL,
    route_name VARCHAR(150) NOT NULL,
    lat DOUBLE PRECISION NOT NULL,
    lng DOUBLE PRECISION NOT NULL,
    waiting_count INT NOT NULL DEFAULT 0
);

CREATE TABLE friendships (
    id BIGSERIAL PRIMARY KEY,
    user_email VARCHAR(150) NOT NULL,
    friend_email VARCHAR(150) NOT NULL,
    friend_name VARCHAR(120) NOT NULL,
    role VARCHAR(20) NOT NULL CHECK (role IN ('COMMUTER', 'DRIVER')),
    riding_vehicle_plate VARCHAR(30),
    UNIQUE (user_email, friend_email)
);

CREATE TABLE rentals (
    id BIGSERIAL PRIMARY KEY,
    commuter_email VARCHAR(150) NOT NULL,
    commuter_name VARCHAR(120) NOT NULL,
    vehicle_type VARCHAR(20) NOT NULL CHECK (vehicle_type IN ('TRICYCLE', 'JEEPNEY', 'BUS')),
    passenger_count INT NOT NULL,
    pickup_location VARCHAR(150) NOT NULL,
    pickup_lat DOUBLE PRECISION NOT NULL,
    pickup_lng DOUBLE PRECISION NOT NULL,
    dropoff_location VARCHAR(150) NOT NULL,
    dropoff_lat DOUBLE PRECISION NOT NULL,
    dropoff_lng DOUBLE PRECISION NOT NULL,
    fare_amount INT NOT NULL,
    status VARCHAR(20) NOT NULL CHECK (status IN ('SEARCHING', 'ACCEPTED', 'ONGOING', 'ARRIVED', 'COMPLETED', 'DECLINED')),
    driver_email VARCHAR(150),
    driver_plate VARCHAR(30),
    rating INT,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- Ensure clean slate even if tables already exist
TRUNCATE TABLE rentals, friendships, route_stops, vehicles, todas, users RESTART IDENTITY CASCADE;

-- Seed Lipa City TODAs & Terminals (Verified SM City Lipa 13.9546,121.1634 & Robinsons Lipa 13.9435,121.1503)
-- capacity / parked_inside = how many REAL driver vehicles belong to the TODA / are parked in it.
-- The backend recalculates these every few seconds from the driver accounts (Start Ride = vehicle leaves).
INSERT INTO todas (name, vehicle_type, route_name, area_name, lat, lng, capacity, parked_inside, etd_seconds, queue_left) VALUES
('SM Lipa TODA', 'TRICYCLE', 'SM City Lipa → Sabang / Big Ben', 'SM City Lipa', 13.9546, 121.1634, 2, 2, 0, 2),
('Plaza TODA', 'TRICYCLE', 'Lipa Public Market → DLSL Marawoy', 'Lipa Public Market', 13.9412, 121.1632, 2, 2, 0, 2),
('Lipa–Robinsons Assoc.', 'JEEPNEY', 'SM City Lipa → Robinsons Lipa', 'SM City Lipa', 13.9542, 121.1630, 2, 2, 0, 2),
('Lipa–Tambo Assoc.', 'JEEPNEY', 'Lipa Public Market → Tambo Exit', 'Lipa Public Market', 13.9416, 121.1626, 2, 2, 0, 2),
('Lipa Grand Terminal', 'BUS', 'SM Lipa → STAR Tollway Express', 'SM City Lipa', 13.9550, 121.1638, 2, 2, 0, 2);

-- Seed Vehicles: exactly ONE per driver account (10 drivers = 10 vehicles, 2 on every route).
-- They start parked and empty. A vehicle only appears on the map after its driver logs in and presses Start Ride.
INSERT INTO vehicles (label, plate, vehicle_type, toda_name, route_name, driver_email, passengers, capacity, lat, lng, waypoint_index, is_riding, available_for_rent, direction_text) VALUES
('SM Lipa TODA #101', 'TRI-101', 'TRICYCLE', 'SM Lipa TODA', 'SM City Lipa → Sabang / Big Ben', 'kuya.jun@sakay.ph', 0, 4, 13.9546, 121.1634, 0, FALSE, TRUE, 'Head southwest on Ayala Hwy → Big Ben Sabang (180m)'),
('SM Lipa TODA #102', 'TRI-102', 'TRICYCLE', 'SM Lipa TODA', 'SM City Lipa → Sabang / Big Ben', 'mang.ed@sakay.ph', 0, 4, 13.9546, 121.1634, 0, FALSE, TRUE, 'Head southwest on Ayala Hwy → Big Ben Sabang (180m)'),
('Plaza TODA #201', 'TRI-201', 'TRICYCLE', 'Plaza TODA', 'Lipa Public Market → DLSL Marawoy', 'kuya.rico@sakay.ph', 0, 4, 13.9412, 121.1632, 0, FALSE, TRUE, 'Continue north on JP Laurel Hwy → De La Salle Lipa ahead (320m)'),
('Plaza TODA #202', 'TRI-202', 'TRICYCLE', 'Plaza TODA', 'Lipa Public Market → DLSL Marawoy', 'mang.noel@sakay.ph', 0, 4, 13.9412, 121.1632, 0, FALSE, TRUE, 'Continue north on JP Laurel Hwy → De La Salle Lipa ahead (320m)'),
('Jeepney #301', 'JEP-301', 'JEEPNEY', 'Lipa–Robinsons Assoc.', 'SM City Lipa → Robinsons Lipa', 'kuya.ben@sakay.ph', 0, 18, 13.9542, 121.163, 0, FALSE, TRUE, 'Head southwest on Ayala Hwy → Robinsons Place Lipa ahead (240m)'),
('Jeepney #302', 'JEP-302', 'JEEPNEY', 'Lipa–Robinsons Assoc.', 'SM City Lipa → Robinsons Lipa', 'manong.lito@sakay.ph', 0, 18, 13.9542, 121.163, 0, FALSE, TRUE, 'Head southwest on Ayala Hwy → Robinsons Place Lipa ahead (240m)'),
('Jeepney #401', 'JEP-401', 'JEEPNEY', 'Lipa–Tambo Assoc.', 'Lipa Public Market → Tambo Exit', 'kuya.dan@sakay.ph', 0, 18, 13.9416, 121.1626, 0, FALSE, TRUE, 'Head west on Ayala Hwy → Tambo / STAR Tollway Exit (380m)'),
('Jeepney #402', 'JEP-402', 'JEEPNEY', 'Lipa–Tambo Assoc.', 'Lipa Public Market → Tambo Exit', 'manong.rey@sakay.ph', 0, 18, 13.9416, 121.1626, 0, FALSE, TRUE, 'Head west on Ayala Hwy → Tambo / STAR Tollway Exit (380m)'),
('City Bus #889', 'BUS-889', 'BUS', 'Lipa Grand Terminal', 'SM Lipa → STAR Tollway Express', 'ate.liza@sakay.ph', 0, 25, 13.955, 121.1638, 0, FALSE, TRUE, 'Express lane toward STAR Tollway Lipa Exit (300m)'),
('City Bus #902', 'BUS-902', 'BUS', 'Lipa Grand Terminal', 'SM Lipa → STAR Tollway Express', 'ate.may@sakay.ph', 0, 25, 13.955, 121.1638, 0, FALSE, TRUE, 'Express lane toward STAR Tollway Lipa Exit (300m)');

-- Seed Lipa City Waiting Stops
INSERT INTO route_stops (name, route_name, lat, lng, waiting_count) VALUES
('Big Ben Complex Stop', 'SM City Lipa → Sabang / Big Ben', 13.9482, 121.1605, 0),
('DLSL Gate 1', 'Lipa Public Market → DLSL Marawoy', 13.9579, 121.1636, 0),
('Robinsons Place Lipa', 'SM City Lipa → Robinsons Lipa', 13.9435, 121.1503, 0),
('Tambo Rotonda', 'Lipa Public Market → Tambo Exit', 13.9472, 121.1325, 0),
('Lipa Grand Bus Bay', 'SM Lipa → STAR Tollway Express', 13.9550, 121.1638, 0);

-- Seed 5 sample Commuters & 10 Lipa City TODA Driver Accounts (login password for ALL of them: password123, set by the backend at startup)
INSERT INTO users (full_name, email, password_hash, role, vehicle_type, vehicle_plate, toda_name, locked_route) VALUES
('Juan Dela Cruz', 'juan@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'COMMUTER', NULL, NULL, NULL, NULL),
('Ana Reyes', 'ana@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'COMMUTER', NULL, NULL, NULL, NULL),
('Marco Santos', 'marco@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'COMMUTER', NULL, NULL, NULL, NULL),
('Bea Villanueva', 'bea@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'COMMUTER', NULL, NULL, NULL, NULL),
('Carlo Mendoza', 'carlo@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'COMMUTER', NULL, NULL, NULL, NULL),
('Kuya Jun', 'kuya.jun@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'TRICYCLE', 'TRI-101', 'SM Lipa TODA', 'SM City Lipa → Sabang / Big Ben'),
('Mang Ed', 'mang.ed@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'TRICYCLE', 'TRI-102', 'SM Lipa TODA', 'SM City Lipa → Sabang / Big Ben'),
('Kuya Rico', 'kuya.rico@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'TRICYCLE', 'TRI-201', 'Plaza TODA', 'Lipa Public Market → DLSL Marawoy'),
('Mang Noel', 'mang.noel@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'TRICYCLE', 'TRI-202', 'Plaza TODA', 'Lipa Public Market → DLSL Marawoy'),
('Kuya Ben', 'kuya.ben@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'JEEPNEY', 'JEP-301', 'Lipa–Robinsons Assoc.', 'SM City Lipa → Robinsons Lipa'),
('Manong Lito', 'manong.lito@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'JEEPNEY', 'JEP-302', 'Lipa–Robinsons Assoc.', 'SM City Lipa → Robinsons Lipa'),
('Kuya Dan', 'kuya.dan@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'JEEPNEY', 'JEP-401', 'Lipa–Tambo Assoc.', 'Lipa Public Market → Tambo Exit'),
('Manong Rey', 'manong.rey@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'JEEPNEY', 'JEP-402', 'Lipa–Tambo Assoc.', 'Lipa Public Market → Tambo Exit'),
('Ate Liza', 'ate.liza@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'BUS', 'BUS-889', 'Lipa Grand Terminal', 'SM Lipa → STAR Tollway Express'),
('Ate May', 'ate.may@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'BUS', 'BUS-902', 'Lipa Grand Terminal', 'SM Lipa → STAR Tollway Express');

-- Seed Friendships: all 5 commuters are friends with each other; drivers on the same route are friends too
INSERT INTO friendships (user_email, friend_email, friend_name, role, riding_vehicle_plate) VALUES
('juan@sakay.ph', 'ana@sakay.ph', 'Ana Reyes', 'COMMUTER', NULL),
('juan@sakay.ph', 'marco@sakay.ph', 'Marco Santos', 'COMMUTER', NULL),
('juan@sakay.ph', 'bea@sakay.ph', 'Bea Villanueva', 'COMMUTER', NULL),
('juan@sakay.ph', 'carlo@sakay.ph', 'Carlo Mendoza', 'COMMUTER', NULL),
('ana@sakay.ph', 'juan@sakay.ph', 'Juan Dela Cruz', 'COMMUTER', NULL),
('ana@sakay.ph', 'marco@sakay.ph', 'Marco Santos', 'COMMUTER', NULL),
('ana@sakay.ph', 'bea@sakay.ph', 'Bea Villanueva', 'COMMUTER', NULL),
('ana@sakay.ph', 'carlo@sakay.ph', 'Carlo Mendoza', 'COMMUTER', NULL),
('marco@sakay.ph', 'juan@sakay.ph', 'Juan Dela Cruz', 'COMMUTER', NULL),
('marco@sakay.ph', 'ana@sakay.ph', 'Ana Reyes', 'COMMUTER', NULL),
('marco@sakay.ph', 'bea@sakay.ph', 'Bea Villanueva', 'COMMUTER', NULL),
('marco@sakay.ph', 'carlo@sakay.ph', 'Carlo Mendoza', 'COMMUTER', NULL),
('bea@sakay.ph', 'juan@sakay.ph', 'Juan Dela Cruz', 'COMMUTER', NULL),
('bea@sakay.ph', 'ana@sakay.ph', 'Ana Reyes', 'COMMUTER', NULL),
('bea@sakay.ph', 'marco@sakay.ph', 'Marco Santos', 'COMMUTER', NULL),
('bea@sakay.ph', 'carlo@sakay.ph', 'Carlo Mendoza', 'COMMUTER', NULL),
('carlo@sakay.ph', 'juan@sakay.ph', 'Juan Dela Cruz', 'COMMUTER', NULL),
('carlo@sakay.ph', 'ana@sakay.ph', 'Ana Reyes', 'COMMUTER', NULL),
('carlo@sakay.ph', 'marco@sakay.ph', 'Marco Santos', 'COMMUTER', NULL),
('carlo@sakay.ph', 'bea@sakay.ph', 'Bea Villanueva', 'COMMUTER', NULL),
('kuya.ben@sakay.ph', 'ate.liza@sakay.ph', 'Ate Liza', 'DRIVER', 'BUS-889'),
('ate.liza@sakay.ph', 'kuya.ben@sakay.ph', 'Kuya Ben', 'DRIVER', 'JEP-301'),
('kuya.ben@sakay.ph', 'kuya.jun@sakay.ph', 'Kuya Jun', 'DRIVER', 'TRI-101'),
('kuya.jun@sakay.ph', 'kuya.ben@sakay.ph', 'Kuya Ben', 'DRIVER', 'JEP-301'),
('kuya.ben@sakay.ph', 'manong.lito@sakay.ph', 'Manong Lito', 'DRIVER', 'JEP-302'),
('manong.lito@sakay.ph', 'kuya.ben@sakay.ph', 'Kuya Ben', 'DRIVER', 'JEP-301'),
('kuya.dan@sakay.ph', 'manong.rey@sakay.ph', 'Manong Rey', 'DRIVER', 'JEP-402'),
('manong.rey@sakay.ph', 'kuya.dan@sakay.ph', 'Kuya Dan', 'DRIVER', 'JEP-401'),
('kuya.jun@sakay.ph', 'mang.ed@sakay.ph', 'Mang Ed', 'DRIVER', 'TRI-102'),
('mang.ed@sakay.ph', 'kuya.jun@sakay.ph', 'Kuya Jun', 'DRIVER', 'TRI-101'),
('kuya.rico@sakay.ph', 'mang.noel@sakay.ph', 'Mang Noel', 'DRIVER', 'TRI-202'),
('mang.noel@sakay.ph', 'kuya.rico@sakay.ph', 'Kuya Rico', 'DRIVER', 'TRI-201'),
('ate.liza@sakay.ph', 'ate.may@sakay.ph', 'Ate May', 'DRIVER', 'BUS-902'),
('ate.may@sakay.ph', 'ate.liza@sakay.ph', 'Ate Liza', 'DRIVER', 'BUS-889'),
('juan@sakay.ph', 'kuya.ben@sakay.ph', 'Kuya Ben', 'DRIVER', 'JEP-301'),
('juan@sakay.ph', 'kuya.jun@sakay.ph', 'Kuya Jun', 'DRIVER', 'TRI-101'),
('ana@sakay.ph', 'ate.liza@sakay.ph', 'Ate Liza', 'DRIVER', 'BUS-889'),
('marco@sakay.ph', 'kuya.dan@sakay.ph', 'Kuya Dan', 'DRIVER', 'JEP-401'),
('bea@sakay.ph', 'kuya.rico@sakay.ph', 'Kuya Rico', 'DRIVER', 'TRI-201'),
('carlo@sakay.ph', 'kuya.ben@sakay.ph', 'Kuya Ben', 'DRIVER', 'JEP-301');


-- ================== Ride reviews (commuter rates a vehicle after getting off) ==================
-- Safe to run on its own: it does not touch any existing table.
CREATE TABLE IF NOT EXISTS vehicle_reviews (
    id BIGSERIAL PRIMARY KEY,
    plate VARCHAR(30) NOT NULL,
    reviewer_email VARCHAR(150),
    reviewer_name VARCHAR(120),
    stars INT NOT NULL CHECK (stars BETWEEN 1 AND 5),
    tags VARCHAR(255),
    comment VARCHAR(400),
    created_ms BIGINT NOT NULL
);
CREATE INDEX IF NOT EXISTS idx_vehicle_reviews_plate ON vehicle_reviews (UPPER(plate));
