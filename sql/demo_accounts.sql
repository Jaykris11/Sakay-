-- Five demo drivers (one per route) and two demo commuters, for trying Komyut out. Password: KomyutDemo5
-- Repeatable, and touches nothing except @demo.komyut accounts.
-- The password is public, and approved drivers can see commuters who share nearby, so remove these before real people use the app:
--   DELETE FROM friendships WHERE user_email LIKE '%@demo.komyut' OR friend_email LIKE '%@demo.komyut';
--   DELETE FROM vehicles WHERE driver_email LIKE '%@demo.komyut';
--   DELETE FROM user_corridor_rides WHERE user_email LIKE '%@demo.komyut';
--   DELETE FROM users WHERE email LIKE '%@demo.komyut';
BEGIN;

INSERT INTO users (full_name, email, password_hash, role, vehicle_type, vehicle_plate, toda_name, locked_route, driver_verified)
SELECT d.name, d.email, '$2a$10$SD0VbWzzJMcbuJ5ar/5R1.AI1osPcK3wRVcyIUegnlKlMSgkHi/tq', 'DRIVER', t.vehicle_type, d.plate, t.name, t.route_name, TRUE
FROM (VALUES ('Mang Tonyo', 'driver1@demo.komyut', 'DEMO 101', 'Lipa–Robinsons Assoc.'),
             ('Kuya Dodong', 'driver2@demo.komyut', 'DEMO 102', 'Lipa–Tambo Assoc.'),
             ('Ate Marites', 'driver3@demo.komyut', 'DEMO 103', 'SM Lipa TODA'),
             ('Mang Caloy', 'driver4@demo.komyut', 'DEMO 104', 'Plaza TODA'),
             ('Kuya Bong', 'driver5@demo.komyut', 'DEMO 105', 'Lipa Grand Terminal')) d(name, email, plate, terminal)
JOIN todas t ON t.name = d.terminal
ON CONFLICT (email) DO NOTHING;

INSERT INTO vehicles (label, plate, vehicle_type, toda_name, route_name, driver_email, capacity, lat, lng, direction_text)
SELECT u.full_name, u.vehicle_plate, u.vehicle_type, u.toda_name, u.locked_route, u.email,
       CASE u.vehicle_type WHEN 'BUS' THEN 25 WHEN 'TRICYCLE' THEN 4 ELSE 18 END, t.lat, t.lng, ''
FROM users u JOIN todas t ON t.name = u.toda_name
WHERE u.email LIKE 'driver_@demo.komyut' AND NOT EXISTS (SELECT 1 FROM vehicles v WHERE v.plate = u.vehicle_plate);

INSERT INTO users (full_name, email, password_hash, role) VALUES
('Maya Santos', 'commuter1@demo.komyut', '$2a$10$SD0VbWzzJMcbuJ5ar/5R1.AI1osPcK3wRVcyIUegnlKlMSgkHi/tq', 'COMMUTER'),
('Paolo Reyes', 'commuter2@demo.komyut', '$2a$10$SD0VbWzzJMcbuJ5ar/5R1.AI1osPcK3wRVcyIUegnlKlMSgkHi/tq', 'COMMUTER')
ON CONFLICT (email) DO NOTHING;

INSERT INTO friendships (user_email, friend_email, friend_name, role)
SELECT a, b, n, 'COMMUTER' FROM (VALUES ('commuter1@demo.komyut', 'commuter2@demo.komyut', 'Paolo Reyes'),
                                        ('commuter2@demo.komyut', 'commuter1@demo.komyut', 'Maya Santos')) f(a, b, n)
WHERE NOT EXISTS (SELECT 1 FROM friendships x WHERE LOWER(x.user_email) = a AND LOWER(x.friend_email) = b);

COMMIT;
SELECT email, role, vehicle_plate, driver_verified FROM users WHERE email LIKE '%@demo.komyut' ORDER BY email;
