-- Additive migration for Area Traffic & Habitual Ride Alert (15+ rides)
-- Safe to run on its own in Supabase SQL Editor without touching existing tables.

CREATE TABLE IF NOT EXISTS user_corridor_rides (
    id BIGSERIAL PRIMARY KEY,
    user_email VARCHAR(150) NOT NULL,
    area_name VARCHAR(150) NOT NULL,
    ride_count INT NOT NULL DEFAULT 0,
    last_ride_ms BIGINT NOT NULL DEFAULT 0,
    UNIQUE (user_email, area_name)
);

CREATE INDEX IF NOT EXISTS idx_user_corridor_email ON user_corridor_rides (LOWER(user_email));

-- Seed 15+ rides for sample demo accounts so habitual traffic alerts can be verified immediately
INSERT INTO user_corridor_rides (user_email, area_name, ride_count, last_ride_ms)
VALUES
    ('juan@sakay.ph', 'SM City Lipa – Ayala Hwy', 16, EXTRACT(EPOCH FROM NOW())::BIGINT * 1000),
    ('kuya.ben@sakay.ph', 'SM City Lipa – Ayala Hwy', 18, EXTRACT(EPOCH FROM NOW())::BIGINT * 1000)
ON CONFLICT (user_email, area_name) DO NOTHING;
