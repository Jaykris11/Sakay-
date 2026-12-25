package com.sakaynect.service;

import com.sakaynect.live.RouteCatalog;
import com.sakaynect.repository.UserCorridorRideRepository;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;

import java.time.ZoneId;
import java.time.ZonedDateTime;
import java.util.*;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.ConcurrentLinkedDeque;

/**
 * Corridor traffic measured from the speed of Komyut vehicles. LIVE needs two vehicles in the last ten minutes;
 * otherwise the usual speed for this weekday and hour is reported as TYPICAL, and with no history it is UNKNOWN.
 */
@Service
public class TrafficService {

    private static final Logger log = LoggerFactory.getLogger(TrafficService.class);
    private static final ZoneId MANILA = ZoneId.of("Asia/Manila");
    private static final long LIVE_WINDOW_MS = 600_000;
    private static final int LIVE_VEHICLES = 2, LIVE_SAMPLES = 10, TYPICAL_SAMPLES = 50, HABITUAL_RIDES = 15;
    private static final double ON_CORRIDOR_M = 40;

    public record Corridor(String name, String level, String source, Integer kph, int vehicles, boolean usual, double[][] path) {}
    private record Sample(String plate, double mps, long at) {}
    private record Slot(String corridor, int weekday, int hour) {}
    private static final class Tally { double sum; long n; }

    /** Corridor name to the route whose road it covers. */
    private static final Map<String, String> CORRIDORS = new LinkedHashMap<>();
    static {
        CORRIDORS.put("SM City Lipa – Ayala Hwy", "SM City Lipa → Robinsons Lipa");
        CORRIDORS.put("Lipa Public Market – JP Laurel Hwy", "Lipa Public Market → DLSL Marawoy");
        CORRIDORS.put("Tambo – STAR Tollway Exit", "Lipa Public Market → Tambo Exit");
        CORRIDORS.put("Lipa – Ibaan Road", "Redemptorist Lipa → Ibaan Public Market");
    }

    private final Map<String, Deque<Sample>> live = new ConcurrentHashMap<>();
    private final Map<Slot, Tally> pending = new HashMap<>();
    private volatile Map<Slot, Tally> history = Map.of();

    private final RouteCatalog routes;
    private final JdbcTemplate jdbc;
    private final UserCorridorRideRepository rides;

    public TrafficService(RouteCatalog routes, JdbcTemplate jdbc, UserCorridorRideRepository rides) {
        this.routes = routes;
        this.jdbc = jdbc;
        this.rides = rides;
        CORRIDORS.keySet().forEach(c -> live.put(c, new ConcurrentLinkedDeque<>()));
    }

    /** The corridor a named route mostly runs along. */
    static String corridorOf(String route) {
        String s = route == null ? "" : route.toLowerCase();
        if (s.contains("ibaan")) return "Lipa – Ibaan Road";   // before "market": Ibaan has one too
        if (s.contains("tambo") || s.contains("star")) return "Tambo – STAR Tollway Exit";
        if (s.contains("dlsl") || s.contains("market")) return "Lipa Public Market – JP Laurel Hwy";
        return "SM City Lipa – Ayala Hwy";
    }

    public void observe(String plate, double lat, double lng, double mps) {
        long now = System.currentTimeMillis();
        CORRIDORS.forEach((name, route) -> {
            if (routes.get(route).distanceTo(lat, lng) > ON_CORRIDOR_M) return;
            live.get(name).add(new Sample(plate, mps, now));
            if (plate.startsWith("DEMO ")) return;   // demo drivers show live but must not shape the real history
            ZonedDateTime t = ZonedDateTime.now(MANILA);
            synchronized (pending) {
                Tally tally = pending.computeIfAbsent(new Slot(name, t.getDayOfWeek().getValue(), t.getHour()), k -> new Tally());
                tally.sum += mps;
                tally.n++;
            }
        });
    }

    private List<Sample> recent(String corridor) {
        Deque<Sample> q = live.get(corridor);
        long cutoff = System.currentTimeMillis() - LIVE_WINDOW_MS;
        q.removeIf(s -> s.at() < cutoff);
        return List.copyOf(q);
    }

    private static boolean enough(List<Sample> s) {
        return s.size() >= LIVE_SAMPLES && s.stream().map(Sample::plate).distinct().count() >= LIVE_VEHICLES;
    }

    /** Measured speed (m/s) on the corridor of this route, or null when there is not enough live data. */
    public Double liveSpeed(String route) {
        List<Sample> s = recent(corridorOf(route));
        return enough(s) ? s.stream().mapToDouble(Sample::mps).average().orElse(0) : null;
    }

    // shortcut: one set of city thresholds that includes boarding stops; calibrate per corridor once real data exists
    static String level(double mps) {
        double kph = mps * 3.6;
        return kph >= 20 ? "SMOOTH" : kph >= 13 ? "MODERATE" : kph >= 7 ? "HEAVY" : "SEVERE";
    }

    public List<Corridor> corridors(String email) {
        Set<String> usual = new HashSet<>();
        rides.findByUserEmailIgnoreCase(email).forEach(r -> { if (r.getRideCount() >= HABITUAL_RIDES) usual.add(r.getAreaName()); });
        ZonedDateTime t = ZonedDateTime.now(MANILA);
        List<Corridor> out = new ArrayList<>();
        CORRIDORS.forEach((name, route) -> {
            List<Sample> s = recent(name);
            int seen = (int) s.stream().map(Sample::plate).distinct().count();
            Tally past = history.get(new Slot(name, t.getDayOfWeek().getValue(), t.getHour()));
            Double mps = null;
            String source = "UNKNOWN";
            if (enough(s)) {
                mps = s.stream().mapToDouble(Sample::mps).average().orElse(0);
                source = "LIVE";
            } else if (past != null && past.n >= TYPICAL_SAMPLES) {
                mps = past.sum / past.n;
                source = "TYPICAL";
            }
            out.add(new Corridor(name, mps == null ? "UNKNOWN" : level(mps), source,
                    mps == null ? null : (int) Math.round(mps * 3.6), seen, usual.contains(name), routes.get(route).points()));
        });
        return out;
    }

    public void recordRide(String email, String route) {
        jdbc.update("""
                INSERT INTO user_corridor_rides (user_email, area_name, ride_count, last_ride_ms) VALUES (LOWER(?), ?, 1, ?)
                ON CONFLICT (user_email, area_name)
                DO UPDATE SET ride_count = user_corridor_rides.ride_count + 1, last_ride_ms = EXCLUDED.last_ride_ms""",
                email, corridorOf(route), System.currentTimeMillis());
    }

    /** Saves measured speeds in one small batch and refreshes the history used for TYPICAL. */
    @Scheduled(initialDelay = 5_000, fixedDelay = 300_000)
    public void flush() {
        Map<Slot, Tally> batch;
        synchronized (pending) {
            batch = new HashMap<>(pending);
            pending.clear();
        }
        try {
            if (!batch.isEmpty()) {
                jdbc.batchUpdate("""
                        INSERT INTO traffic_observations (corridor, weekday, hour, speed_sum, samples) VALUES (?, ?, ?, ?, ?)
                        ON CONFLICT (corridor, weekday, hour) DO UPDATE SET
                            speed_sum = traffic_observations.speed_sum + EXCLUDED.speed_sum,
                            samples = traffic_observations.samples + EXCLUDED.samples""",
                        batch.entrySet().stream().map(e -> new Object[] { e.getKey().corridor(), e.getKey().weekday(),
                                e.getKey().hour(), e.getValue().sum, e.getValue().n }).toList());
            }
        } catch (RuntimeException e) {
            log.warn("Traffic history not saved, will retry: {}", e.getMessage());
            synchronized (pending) {
                batch.forEach((k, v) -> pending.merge(k, v, (a, b) -> { a.sum += b.sum; a.n += b.n; return a; }));
            }
            return;
        }
        Map<Slot, Tally> loaded = new HashMap<>();
        jdbc.query("SELECT corridor, weekday, hour, speed_sum, samples FROM traffic_observations", rs -> {
            Tally t = new Tally();
            t.sum = rs.getDouble(4);
            t.n = rs.getLong(5);
            loaded.put(new Slot(rs.getString(1), rs.getInt(2), rs.getInt(3)), t);
        });
        history = loaded;
    }
}
