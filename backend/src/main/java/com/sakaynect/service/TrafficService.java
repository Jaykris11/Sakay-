package com.sakaynect.service;

import com.sakaynect.model.UserCorridorRide;
import com.sakaynect.repository.UserCorridorRideRepository;
import org.springframework.stereotype.Service;

import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/**
 * Area Traffic & Habitual Ride Alert (15+ rides) service for Lipa City corridors.
 * Keeps an in-memory fallback when the optional SQL table has not been applied yet.
 */
@Service
public class TrafficService {

    public static final int HABITUAL_THRESHOLD = 15;

    public record TrafficSegmentDto(
            String areaName,
            String routeName,
            String status,
            String color,
            int estClearMinutes,
            String estLabel,
            String reason,
            double[][] pts
    ) {}

    public record HabitualAlertDto(
            String areaName,
            int rideCount,
            String status,
            int estClearMinutes,
            String estLabel
    ) {}

    private static class CorridorState {
        final String areaName;
        final String routeName;
        String status;
        int estClearMinutes;
        String reason;

        CorridorState(String areaName, String routeName, String status, int estClearMinutes, String reason) {
            this.areaName = areaName;
            this.routeName = routeName;
            this.status = status;
            this.estClearMinutes = estClearMinutes;
            this.reason = reason;
        }
    }

    private final UserCorridorRideRepository rideRepo;
    private final RoadRouteService roads;
    private final Map<String, CorridorState> corridors = new LinkedHashMap<>();
    private final Map<String, Map<String, Integer>> memRides = new LinkedHashMap<>();

    public TrafficService(UserCorridorRideRepository rideRepo, RoadRouteService roads) {
        this.rideRepo = rideRepo;
        this.roads = roads;

        corridors.put("SM City Lipa – Ayala Hwy", new CorridorState(
                "SM City Lipa – Ayala Hwy", "SM City Lipa → Robinsons Lipa",
                "HEAVY", 14, "Terminal loading & Ayala Hwy bottleneck"));
        corridors.put("Lipa Public Market – JP Laurel Hwy", new CorridorState(
                "Lipa Public Market – JP Laurel Hwy", "Lipa Public Market → DLSL Marawoy",
                "MODERATE", 9, "Market & school zone slow-down"));
        corridors.put("Tambo – STAR Tollway Exit", new CorridorState(
                "Tambo – STAR Tollway Exit", "Lipa Public Market → Tambo Exit",
                "LIGHT", 4, "Free-flowing toward Tambo Rotonda"));

        // Baseline in-memory counts for demo accounts in case SQL migration hasn't been run yet
        memRides.computeIfAbsent("juan@sakay.ph", k -> new LinkedHashMap<>()).put("SM City Lipa – Ayala Hwy", 16);
        memRides.computeIfAbsent("kuya.ben@sakay.ph", k -> new LinkedHashMap<>()).put("SM City Lipa – Ayala Hwy", 18);
    }

    /** Maps a SAKAY route or landmark name to its canonical Lipa traffic corridor. */
    public static String corridorForRoute(String routeOrArea) {
        if (routeOrArea == null) return "SM City Lipa – Ayala Hwy";
        String s = routeOrArea.toLowerCase();
        if (s.contains("dlsl") || s.contains("marawoy") || s.contains("market") && !s.contains("tambo")) {
            return "Lipa Public Market – JP Laurel Hwy";
        }
        if (s.contains("tambo") || s.contains("star") || s.contains("tollway")) {
            return "Tambo – STAR Tollway Exit";
        }
        return "SM City Lipa – Ayala Hwy";
    }

    private static String colorForStatus(String status) {
        return switch (status) {
            case "HEAVY" -> "#DC2626";
            case "MODERATE" -> "#F59E0B";
            default -> "#10B981";
        };
    }

    private static String estimateLabel(int minutes) {
        return "Est. easing in ~" + Math.max(1, minutes) + " min (estimate)";
    }

    public synchronized void recordRide(String email, String routeOrArea) {
        if (email == null || email.isBlank()) return;
        String cleanEmail = email.trim().toLowerCase();
        String area = corridorForRoute(routeOrArea);
        long now = System.currentTimeMillis();

        Map<String, Integer> m = memRides.computeIfAbsent(cleanEmail, k -> new LinkedHashMap<>());
        m.put(area, m.getOrDefault(area, 0) + 1);

        try {
            UserCorridorRide row = rideRepo.findByUserEmailIgnoreCaseAndAreaNameIgnoreCase(cleanEmail, area)
                    .orElseGet(() -> {
                        UserCorridorRide r = new UserCorridorRide();
                        r.setUserEmail(cleanEmail);
                        r.setAreaName(area);
                        r.setRideCount(0);
                        return r;
                    });
            row.setRideCount(row.getRideCount() + 1);
            row.setLastRideMs(now);
            rideRepo.save(row);
        } catch (Exception ignored) {
            // Optional table not yet created; in-memory count already updated.
        }
    }

    public synchronized List<TrafficSegmentDto> getTrafficSegments() {
        List<TrafficSegmentDto> out = new ArrayList<>();
        for (CorridorState c : corridors.values()) {
            double[][] pts = roads.getRoute(c.routeName);
            out.add(new TrafficSegmentDto(
                    c.areaName,
                    c.routeName,
                    c.status,
                    colorForStatus(c.status),
                    c.estClearMinutes,
                    estimateLabel(c.estClearMinutes),
                    c.reason,
                    pts
            ));
        }
        return out;
    }

    public synchronized List<HabitualAlertDto> getHabitualAlerts(String email) {
        if (email == null || email.isBlank()) return List.of();
        String cleanEmail = email.trim().toLowerCase();
        Map<String, Integer> counts = new LinkedHashMap<>(memRides.getOrDefault(cleanEmail, Map.of()));

        try {
            for (UserCorridorRide r : rideRepo.findByUserEmailIgnoreCase(cleanEmail)) {
                counts.merge(r.getAreaName(), r.getRideCount(), Math::max);
            }
        } catch (Exception ignored) {
            // Fall back to in-memory counts
        }

        List<HabitualAlertDto> alerts = new ArrayList<>();
        for (var entry : counts.entrySet()) {
            if (entry.getValue() < HABITUAL_THRESHOLD) continue;
            CorridorState c = corridors.get(entry.getKey());
            if (c == null || "LIGHT".equals(c.status)) continue;
            alerts.add(new HabitualAlertDto(
                    c.areaName,
                    entry.getValue(),
                    c.status,
                    c.estClearMinutes,
                    estimateLabel(c.estClearMinutes)
            ));
        }
        return alerts;
    }

    /** Cycles traffic intensity for a corridor (for QA / beta testing). */
    public synchronized TrafficSegmentDto cycleTraffic(String areaName) {
        String key = areaName == null || areaName.isBlank() ? "SM City Lipa – Ayala Hwy" : corridorForRoute(areaName);
        CorridorState c = corridors.get(key);
        if (c == null) return null;
        switch (c.status) {
            case "LIGHT" -> { c.status = "MODERATE"; c.estClearMinutes = 9; }
            case "MODERATE" -> { c.status = "HEAVY"; c.estClearMinutes = 15; }
            default -> { c.status = "LIGHT"; c.estClearMinutes = 4; }
        }
        return new TrafficSegmentDto(c.areaName, c.routeName, c.status, colorForStatus(c.status),
                c.estClearMinutes, estimateLabel(c.estClearMinutes), c.reason, roads.getRoute(c.routeName));
    }
}
