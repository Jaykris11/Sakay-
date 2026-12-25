-- Demo cast for trying Komyut out: 19 drivers that tools/demo.cmd moves, two drivers for you, and five commuters.
-- Password for all: KomyutDemo5. Needs migrations 001 to 003. Repeatable, and touches nothing except @demo.komyut accounts.
-- The password is public, and approved drivers can see commuters who share nearby, so remove these before real people use the app:
--   DELETE FROM friendships WHERE user_email LIKE '%@demo.komyut' OR friend_email LIKE '%@demo.komyut';
--   DELETE FROM vehicles WHERE driver_email LIKE '%@demo.komyut';
--   DELETE FROM user_corridor_rides WHERE user_email LIKE '%@demo.komyut';
--   DELETE FROM users WHERE email LIKE '%@demo.komyut';
BEGIN;

INSERT INTO users (full_name, email, password_hash, role, vehicle_type, vehicle_plate, toda_name, locked_route, driver_verified)
SELECT d.name, d.email, '$2a$10$SD0VbWzzJMcbuJ5ar/5R1.AI1osPcK3wRVcyIUegnlKlMSgkHi/tq', 'DRIVER', t.vehicle_type, d.plate, t.name, t.route_name, d.approved
FROM (VALUES ('Mang Tonyo', 'driver1@demo.komyut', 'DEMO 101', 'Lipa–Robinsons Assoc.', TRUE),
             ('Kuya Dodong', 'driver2@demo.komyut', 'DEMO 102', 'Lipa–Tambo Assoc.', TRUE),
             ('Ate Marites', 'driver3@demo.komyut', 'DEMO 103', 'SM Lipa TODA', TRUE),
             ('Mang Caloy', 'driver4@demo.komyut', 'DEMO 104', 'Plaza TODA', TRUE),
             ('Kuya Bong', 'driver5@demo.komyut', 'DEMO 105', 'Lipa Grand Terminal', TRUE),
             -- ten jeepneys stuck in one jam
             ('Mang Ador', 'driver6@demo.komyut', 'DEMO 106', 'Lipa–Robinsons Assoc.', TRUE),
             ('Mang Berto', 'driver7@demo.komyut', 'DEMO 107', 'Lipa–Robinsons Assoc.', TRUE),
             ('Mang Carding', 'driver8@demo.komyut', 'DEMO 108', 'Lipa–Robinsons Assoc.', TRUE),
             ('Mang Delfin', 'driver9@demo.komyut', 'DEMO 109', 'Lipa–Robinsons Assoc.', TRUE),
             ('Mang Efren', 'driver10@demo.komyut', 'DEMO 110', 'Lipa–Robinsons Assoc.', TRUE),
             ('Mang Fidel', 'driver11@demo.komyut', 'DEMO 111', 'Lipa–Robinsons Assoc.', TRUE),
             ('Mang Gorio', 'driver12@demo.komyut', 'DEMO 112', 'Lipa–Robinsons Assoc.', TRUE),
             ('Mang Hener', 'driver13@demo.komyut', 'DEMO 113', 'Lipa–Robinsons Assoc.', TRUE),
             ('Mang Isko', 'driver14@demo.komyut', 'DEMO 114', 'Lipa–Robinsons Assoc.', TRUE),
             ('Mang Jose', 'driver15@demo.komyut', 'DEMO 115', 'Lipa–Robinsons Assoc.', TRUE),
             ('Mang Kanor', 'driver16@demo.komyut', 'DEMO 116', 'Lipa–Ibaan Jeepney Assoc.', TRUE),
             ('Mang Lando', 'driver17@demo.komyut', 'DEMO 117', 'Lipa–Ibaan Jeepney Assoc.', TRUE),
             ('Kuya Mario', 'driver18@demo.komyut', 'DEMO 118', 'Lipa–Ibaan TODA', TRUE),
             ('Kuya Nonoy', 'driver19@demo.komyut', 'DEMO 119', 'Plaza TODA', TRUE),
             -- yours: the script never touches these two
             ('Demo Driver', 'mydriver@demo.komyut', 'DEMO 200', 'Lipa–Ibaan Jeepney Assoc.', TRUE),
             ('Waiting Driver', 'waiting@demo.komyut', 'DEMO 201', 'Lipa–Ibaan TODA', FALSE)) d(name, email, plate, terminal, approved)
JOIN todas t ON t.name = d.terminal
ON CONFLICT (email) DO NOTHING;

INSERT INTO vehicles (label, plate, vehicle_type, toda_name, route_name, driver_email, capacity, lat, lng, direction_text)
SELECT u.full_name, u.vehicle_plate, u.vehicle_type, u.toda_name, u.locked_route, u.email,
       CASE u.vehicle_type WHEN 'BUS' THEN 25 WHEN 'TRICYCLE' THEN 4 ELSE 18 END, t.lat, t.lng, ''
FROM users u JOIN todas t ON t.name = u.toda_name
WHERE u.email LIKE '%@demo.komyut' AND u.role = 'DRIVER' AND NOT EXISTS (SELECT 1 FROM vehicles v WHERE v.plate = u.vehicle_plate);

INSERT INTO users (full_name, email, password_hash, role)
SELECT n, e, '$2a$10$SD0VbWzzJMcbuJ5ar/5R1.AI1osPcK3wRVcyIUegnlKlMSgkHi/tq', 'COMMUTER'
FROM (VALUES ('Maya Santos', 'commuter1@demo.komyut'), ('Paolo Reyes', 'commuter2@demo.komyut'), ('Ana Lopez', 'commuter3@demo.komyut'),
             ('Jun Perez', 'commuter4@demo.komyut'), ('Bea Cruz', 'commuter5@demo.komyut')) c(n, e)
ON CONFLICT (email) DO NOTHING;

-- Maya is friends with Paolo, Ana and Jun. Bea has asked, so there is a request to accept.
INSERT INTO friendships (user_email, friend_email, friend_name, role)
SELECT a, b, n, 'COMMUTER' FROM (VALUES ('commuter1@demo.komyut', 'commuter2@demo.komyut', 'Paolo Reyes'), ('commuter2@demo.komyut', 'commuter1@demo.komyut', 'Maya Santos'),
                                        ('commuter1@demo.komyut', 'commuter3@demo.komyut', 'Ana Lopez'), ('commuter3@demo.komyut', 'commuter1@demo.komyut', 'Maya Santos'),
                                        ('commuter1@demo.komyut', 'commuter4@demo.komyut', 'Jun Perez'), ('commuter4@demo.komyut', 'commuter1@demo.komyut', 'Maya Santos'),
                                        ('commuter5@demo.komyut', 'commuter1@demo.komyut', 'Maya Santos')) f(a, b, n)
WHERE NOT EXISTS (SELECT 1 FROM friendships x WHERE LOWER(x.user_email) = a AND LOWER(x.friend_email) = b);

COMMIT;
SELECT email, role, vehicle_plate, driver_verified FROM users WHERE email LIKE '%@demo.komyut' ORDER BY role, id;
