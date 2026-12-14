-- Sakay! Full Supabase (PostgreSQL) Schema & Seed Data
-- Run this in Supabase Dashboard -> SQL Editor -> New Query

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

-- Seed TODAs & Terminals (Manila / Quezon City real coordinates)
INSERT INTO todas (name, vehicle_type, route_name, area_name, lat, lng, capacity, parked_inside, etd_seconds, queue_left) VALUES
('Cubao TODA', 'TRICYCLE', 'Cubao Gateway → Aurora Market', 'Cubao, Quezon City', 14.6208, 121.0532, 4, 3, 120, 4),
('España TODA', 'TRICYCLE', 'España Blvd → Quiapo Plaza', 'España, Manila', 14.6095, 120.9896, 4, 2, 210, 3),
('Cubao–Divisoria Assoc.', 'JEEPNEY', 'Cubao → Divisoria', 'Cubao, Quezon City', 14.6225, 121.0510, 18, 15, 180, 2),
('Shaw–Pasig Assoc.', 'JEEPNEY', 'EDSA Shaw → Pasig Palengke', 'EDSA Shaw Blvd', 14.5812, 121.0545, 18, 11, 300, 5),
('EDSA Bus Terminal', 'BUS', 'EDSA Carousel', 'EDSA Shaw Blvd', 14.5835, 121.0535, 25, 21, 240, 3);

-- Seed Live Moving Vehicles
INSERT INTO vehicles (label, plate, vehicle_type, toda_name, route_name, driver_email, passengers, capacity, lat, lng, waypoint_index, direction_text) VALUES
('Cubao TODA #101', 'TRI-101', 'TRICYCLE', 'Cubao TODA', 'Cubao Gateway → Aurora Market', 'kuya.jun@sakay.ph', 3, 4, 14.6215, 121.0555, 0, 'Turn left onto Aurora Blvd → Drop-off at Aurora Market (180m)'),
('España TODA #201', 'TRI-201', 'TRICYCLE', 'España TODA', 'España Blvd → Quiapo Plaza', 'kuya.rico@sakay.ph', 2, 4, 14.6075, 120.9880, 0, 'Keep right on España Blvd → Straight to Quiapo Plaza (320m)'),
('Jeepney #301', 'JEP-301', 'JEEPNEY', 'Cubao–Divisoria Assoc.', 'Cubao → Divisoria', 'kuya.ben@sakay.ph', 14, 18, 14.6185, 121.0410, 0, 'Head west on Aurora Blvd → Next stop Gilmore Ave (240m)'),
('Jeepney #401', 'JEP-401', 'JEEPNEY', 'Shaw–Pasig Assoc.', 'EDSA Shaw → Pasig Palengke', 'kuya.dan@sakay.ph', 11, 18, 14.5780, 121.0640, 0, 'Continue on Shaw Blvd → Straight to Pasig Palengke (380m)'),
('City Bus #889', 'BUS-889', 'BUS', 'EDSA Bus Terminal', 'EDSA Carousel', 'ate.liza@sakay.ph', 21, 25, 14.5960, 121.0560, 0, 'Stay in EDSA Carousel Bus Lane → Next bay Ortigas (300m)');

-- Seed Waiting Passenger Stops
INSERT INTO route_stops (name, route_name, lat, lng, waiting_count) VALUES
('Aurora Blvd – Betty Go', 'Cubao → Divisoria', 14.6184, 121.0418, 5),
('España – Welcome Rotonda', 'Cubao → Divisoria', 14.6177, 121.0019, 8),
('Aurora Market Gate 2', 'Cubao Gateway → Aurora Market', 14.6238, 121.0588, 3),
('Quiapo Plaza Stop', 'España Blvd → Quiapo Plaza', 14.5988, 120.9836, 4),
('Pasig Palengke Bay', 'EDSA Shaw → Pasig Palengke', 14.5608, 121.0762, 7),
('EDSA Ortigas Bus Stop', 'EDSA Carousel', 14.5878, 121.0567, 9);

-- Seed Demo Commuter & 10 Dedicated TODA Driver Accounts (password for all: password123)
-- BCrypt hash for "password123": $2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy
INSERT INTO users (full_name, email, password_hash, role, vehicle_type, vehicle_plate, toda_name, locked_route) VALUES
('Juan Dela Cruz', 'juan@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'COMMUTER', NULL, NULL, NULL, NULL),
('Ana Reyes', 'ana@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'COMMUTER', NULL, NULL, NULL, NULL),
('Marco Santos', 'marco@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'COMMUTER', NULL, NULL, NULL, NULL),
('Kuya Jun', 'kuya.jun@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'TRICYCLE', 'TRI-101', 'Cubao TODA', 'Cubao Gateway → Aurora Market'),
('Mang Ed', 'mang.ed@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'TRICYCLE', 'TRI-102', 'Cubao TODA', 'Cubao Gateway → Aurora Market'),
('Kuya Rico', 'kuya.rico@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'TRICYCLE', 'TRI-201', 'España TODA', 'España Blvd → Quiapo Plaza'),
('Mang Noel', 'mang.noel@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'TRICYCLE', 'TRI-202', 'España TODA', 'España Blvd → Quiapo Plaza'),
('Kuya Ben', 'kuya.ben@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'JEEPNEY', 'JEP-301', 'Cubao–Divisoria Assoc.', 'Cubao → Divisoria'),
('Manong Lito', 'manong.lito@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'JEEPNEY', 'JEP-302', 'Cubao–Divisoria Assoc.', 'Cubao → Divisoria'),
('Kuya Dan', 'kuya.dan@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'JEEPNEY', 'JEP-401', 'Shaw–Pasig Assoc.', 'EDSA Shaw → Pasig Palengke'),
('Manong Rey', 'manong.rey@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'JEEPNEY', 'JEP-402', 'Shaw–Pasig Assoc.', 'EDSA Shaw → Pasig Palengke'),
('Ate Liza', 'ate.liza@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'BUS', 'BUS-889', 'EDSA Bus Terminal', 'EDSA Carousel'),
('Ate May', 'ate.may@sakay.ph', '$2a$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'DRIVER', 'BUS', 'BUS-902', 'EDSA Bus Terminal', 'EDSA Carousel');

-- Seed Friendships (Commuter friends & Fellow Driver friends)
INSERT INTO friendships (user_email, friend_email, friend_name, role, riding_vehicle_plate) VALUES
('juan@sakay.ph', 'ana@sakay.ph', 'Ana Reyes', 'COMMUTER', 'JEP-301'),
('juan@sakay.ph', 'marco@sakay.ph', 'Marco Santos', 'COMMUTER', 'BUS-889'),
('kuya.ben@sakay.ph', 'ate.liza@sakay.ph', 'Ate Liza', 'DRIVER', 'BUS-889'),
('kuya.ben@sakay.ph', 'kuya.jun@sakay.ph', 'Kuya Jun', 'DRIVER', 'TRI-101');
