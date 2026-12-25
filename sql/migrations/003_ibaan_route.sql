-- Adds the Redemptorist Lipa - Ibaan Public Market route for jeepneys and tricycles. Run once in Supabase SQL Editor, after 002.
-- Additive and repeatable. The road itself is in backend/src/main/resources/routes.json, so restart the backend afterwards.
BEGIN;
INSERT INTO todas (name, vehicle_type, route_name, area_name, lat, lng, capacity, parked_inside, etd_seconds, queue_left) VALUES
('Lipa–Ibaan Jeepney Assoc.', 'JEEPNEY', 'Redemptorist Lipa → Ibaan Public Market', 'Redemptorist Lipa', 13.93905, 121.1588, 18, 0, 0, 0),
('Lipa–Ibaan TODA', 'TRICYCLE', 'Redemptorist Lipa → Ibaan Public Market', 'Redemptorist Lipa', 13.93905, 121.1588, 4, 0, 0, 0)
ON CONFLICT (name) DO NOTHING;

INSERT INTO route_stops (name, route_name, lat, lng, waiting_count)
SELECT v.name, 'Redemptorist Lipa → Ibaan Public Market', v.lat, v.lng, 0
FROM (VALUES ('Ibaan Public Market', 13.82507, 121.13583)) v(name, lat, lng)
WHERE NOT EXISTS (SELECT 1 FROM route_stops s WHERE s.name = v.name);
COMMIT;
