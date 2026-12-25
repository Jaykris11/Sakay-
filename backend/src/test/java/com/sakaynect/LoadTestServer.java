package com.sakaynect;

import com.sakaynect.live.LiveHub;
import org.springframework.boot.SpringApplication;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;

import java.util.HashMap;
import java.util.Map;

/**
 * The real backend on a throwaway PostgreSQL with 1,000 seeded accounts, for tools/load-test.mjs. Run with:
 * mvnw spring-boot:test-run -Dspring-boot.run.main-class=com.sakaynect.LoadTestServer
 * Users 0-199 are drivers. User N signs in with the token "load-N".
 * commuter2@demo.komyut is an administrator here, for trying driver approval (only in this throwaway database).
 */
public class LoadTestServer {

    public static void main(String[] args) {
        System.setProperty("spring.datasource.url", TestDatabase.url());
        System.setProperty("spring.datasource.username", "postgres");
        System.setProperty("spring.datasource.password", "postgres");
        System.setProperty("server.port", "8099");
        var ctx = new SpringApplication(KomyutApplication.class, Stats.class).run(args);
        JdbcTemplate db = ctx.getBean(JdbcTemplate.class);
        db.execute("""
                UPDATE users SET is_admin = TRUE WHERE email = 'commuter2@demo.komyut';
                INSERT INTO users (full_name, email, password_hash, role, driver_verified, share_with_friends, share_with_drivers)
                SELECT 'Load ' || i, 'load' || i || '@komyut.test', 'x', CASE WHEN i < 200 THEN 'DRIVER' ELSE 'COMMUTER' END, i < 200, i >= 200, i >= 200
                FROM generate_series(0, 999) i;
                INSERT INTO vehicles (label, plate, vehicle_type, toda_name, route_name, driver_email, capacity, lat, lng, direction_text)
                SELECT 'Load ' || i, 'LOAD-' || i, t.vehicle_type, t.name, t.route_name, 'load' || i || '@komyut.test', 18, t.lat, t.lng, ''
                FROM generate_series(0, 199) i JOIN todas t ON t.id = i % 5 + 1;
                INSERT INTO friendships (user_email, friend_email, friend_name, role)
                SELECT 'load' || a || '@komyut.test', 'load' || (a + d) || '@komyut.test', 'f', 'COMMUTER'
                FROM generate_series(205, 990) a, (VALUES (-3), (-2), (-1), (1), (2), (3)) v(d);
                INSERT INTO user_sessions (token_hash, user_id, expires_at)
                SELECT encode(sha256(convert_to('load-' || SUBSTRING(email FROM 5 FOR POSITION('@' IN email) - 5), 'UTF8')), 'hex'), id, NOW() + INTERVAL '1 day'
                FROM users WHERE email LIKE 'load%';
                """);
        System.out.println("LOAD SERVER READY");
    }

    @RestController
    static class Stats {
        private final JdbcTemplate db;
        private final LiveHub hub;

        Stats(JdbcTemplate db, LiveHub hub) {
            this.db = db;
            this.hub = hub;
        }

        @GetMapping("/loadstats")
        Map<String, Object> stats() {
            Map<String, Object> m = new HashMap<>(hub.stats());
            Runtime r = Runtime.getRuntime();
            m.put("heapMb", (r.totalMemory() - r.freeMemory()) >> 20);
            m.put("dbTransactions", db.queryForObject("SELECT xact_commit FROM pg_stat_database WHERE datname = 'postgres'", Long.class));
            m.put("cpuSeconds", ((com.sun.management.OperatingSystemMXBean) java.lang.management.ManagementFactory.getOperatingSystemMXBean()).getProcessCpuTime() / 1e9);
            return m;
        }
    }
}
