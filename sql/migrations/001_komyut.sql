-- Sakay -> Komyut. Run once in Supabase SQL Editor BEFORE starting the Komyut backend.
-- Additive and repeatable: no table, column or row is removed. The old rentals and vehicle_reviews
-- tables are left alone; the app just no longer uses them.
BEGIN;

ALTER TABLE users ADD COLUMN IF NOT EXISTS share_with_friends BOOLEAN NOT NULL DEFAULT FALSE;
ALTER TABLE users ADD COLUMN IF NOT EXISTS share_with_drivers BOOLEAN NOT NULL DEFAULT FALSE;

-- Drivers who already have an account stay trusted; new ones wait for approval (see docs/DEPLOYMENT.md).
DO $$ BEGIN
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                   WHERE table_schema = current_schema() AND table_name = 'users' AND column_name = 'driver_verified') THEN
        ALTER TABLE users ADD COLUMN driver_verified BOOLEAN NOT NULL DEFAULT FALSE;
        UPDATE users SET driver_verified = TRUE WHERE role = 'DRIVER';
    END IF;
END $$;

CREATE TABLE IF NOT EXISTS user_sessions (
    token_hash CHAR(64) PRIMARY KEY,
    user_id BIGINT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expires_at TIMESTAMPTZ NOT NULL
);
CREATE INDEX IF NOT EXISTS idx_user_sessions_user ON user_sessions (user_id);

CREATE TABLE IF NOT EXISTS user_corridor_rides (
    id BIGSERIAL PRIMARY KEY,
    user_email VARCHAR(150) NOT NULL,
    area_name VARCHAR(150) NOT NULL,
    ride_count INT NOT NULL DEFAULT 0,
    last_ride_ms BIGINT NOT NULL DEFAULT 0,
    UNIQUE (user_email, area_name)
);

CREATE TABLE IF NOT EXISTS traffic_observations (
    corridor VARCHAR(150) NOT NULL,
    weekday INT NOT NULL,
    hour INT NOT NULL,
    speed_sum DOUBLE PRECISION NOT NULL,
    samples BIGINT NOT NULL,
    PRIMARY KEY (corridor, weekday, hour)
);

-- The app looks people up by lower-cased email
CREATE INDEX IF NOT EXISTS idx_users_email_lower ON users (LOWER(email));
CREATE INDEX IF NOT EXISTS idx_users_email_upper ON users (UPPER(email));
CREATE INDEX IF NOT EXISTS idx_friendships_user_lower ON friendships (LOWER(user_email));
CREATE INDEX IF NOT EXISTS idx_friendships_friend_lower ON friendships (LOWER(friend_email));
CREATE INDEX IF NOT EXISTS idx_vehicles_driver_upper ON vehicles (UPPER(driver_email));
CREATE INDEX IF NOT EXISTS idx_corridor_rides_upper ON user_corridor_rides (UPPER(user_email));

-- Supabase exposes public tables over its REST API. With row level security on and no policies,
-- only the backend (which connects as the table owner) can read them.
DO $$ DECLARE t TEXT; BEGIN
    FOREACH t IN ARRAY ARRAY['users','todas','vehicles','route_stops','friendships','user_sessions','user_corridor_rides',
                             'traffic_observations','rentals','vehicle_reviews'] LOOP
        IF to_regclass(t) IS NOT NULL THEN EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', t); END IF;
    END LOOP;
END $$;

COMMIT;
