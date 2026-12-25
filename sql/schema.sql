-- Komyut base schema for a NEW, empty database. Then run every file in sql/migrations in order.
-- Already have a Sakay database? Skip this file and run only the migrations.
-- Nothing here drops or overwrites data.

CREATE TABLE IF NOT EXISTS users (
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

CREATE TABLE IF NOT EXISTS todas (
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

CREATE TABLE IF NOT EXISTS vehicles (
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

CREATE TABLE IF NOT EXISTS route_stops (
    id BIGSERIAL PRIMARY KEY,
    name VARCHAR(120) NOT NULL,
    route_name VARCHAR(150) NOT NULL,
    lat DOUBLE PRECISION NOT NULL,
    lng DOUBLE PRECISION NOT NULL,
    waiting_count INT NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS friendships (
    id BIGSERIAL PRIMARY KEY,
    user_email VARCHAR(150) NOT NULL,
    friend_email VARCHAR(150) NOT NULL,
    friend_name VARCHAR(120) NOT NULL,
    role VARCHAR(20) NOT NULL CHECK (role IN ('COMMUTER', 'DRIVER')),
    riding_vehicle_plate VARCHAR(30),
    UNIQUE (user_email, friend_email)
);

-- Lipa City terminals and stops
INSERT INTO todas (name, vehicle_type, route_name, area_name, lat, lng, capacity, parked_inside, etd_seconds, queue_left) VALUES
('SM Lipa TODA', 'TRICYCLE', 'SM City Lipa → Sabang / Big Ben', 'SM City Lipa', 13.9546, 121.1634, 2, 2, 0, 2),
('Plaza TODA', 'TRICYCLE', 'Lipa Public Market → DLSL Marawoy', 'Lipa Public Market', 13.9412, 121.1632, 2, 2, 0, 2),
('Lipa–Robinsons Assoc.', 'JEEPNEY', 'SM City Lipa → Robinsons Lipa', 'SM City Lipa', 13.9542, 121.1630, 2, 2, 0, 2),
('Lipa–Tambo Assoc.', 'JEEPNEY', 'Lipa Public Market → Tambo Exit', 'Lipa Public Market', 13.9416, 121.1626, 2, 2, 0, 2),
('Lipa Grand Terminal', 'BUS', 'SM Lipa → STAR Tollway Express', 'SM City Lipa', 13.9550, 121.1638, 2, 2, 0, 2)
ON CONFLICT (name) DO NOTHING;

INSERT INTO route_stops (name, route_name, lat, lng, waiting_count)
SELECT * FROM (VALUES
('Big Ben Complex Stop', 'SM City Lipa → Sabang / Big Ben', 13.9482, 121.1605, 0),
('DLSL Gate 1', 'Lipa Public Market → DLSL Marawoy', 13.9579, 121.1636, 0),
('Robinsons Place Lipa', 'SM City Lipa → Robinsons Lipa', 13.9435, 121.1503, 0),
('Tambo Rotonda', 'Lipa Public Market → Tambo Exit', 13.9472, 121.1325, 0),
('Lipa Grand Bus Bay', 'SM Lipa → STAR Tollway Express', 13.9550, 121.1638, 0)
) AS v(name, route_name, lat, lng, waiting_count)
WHERE NOT EXISTS (SELECT 1 FROM route_stops);
