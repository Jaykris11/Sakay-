package com.sakaynect.service;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import org.springframework.boot.context.event.ApplicationReadyEvent;
import org.springframework.context.event.EventListener;
import org.springframework.stereotype.Service;

import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.time.Duration;
import java.util.HashMap;
import java.util.Map;
import java.util.concurrent.CompletableFuture;

/**
 * Fetches real road geometry from OSRM once and caches it, so vehicles are simulated
 * ALONG the same road line that the map highlights (no more straight-line drift).
 */
@Service
public class RoadRouteService {

    private static final String OSRM = "https://router.project-osrm.org/route/v1/driving/";
    private final HttpClient http = HttpClient.newBuilder().connectTimeout(Duration.ofSeconds(3)).build();
    private final ObjectMapper mapper = new ObjectMapper();

    private static class Entry {
        double[][] pts;
        boolean fromOsrm;
        long fetchedAt;
        int version;
    }

    private final Map<String, Entry> cache = new HashMap<>();
    private int versionCounter = 0;

    @EventListener(ApplicationReadyEvent.class)
    public void warmUp() {
        CompletableFuture.runAsync(() -> {
            for (String name : SimulationService.ROUTE_WAYPOINTS.keySet()) getRoute(name);
        });
    }

    /** Dense closed loop for a named route (waypoints + back to the first one). */
    public synchronized double[][] getRoute(String routeName) {
        return entry(routeName).pts;
    }

    public synchronized int getVersion(String routeName) {
        return entry(routeName).version;
    }

    private Entry entry(String routeName) {
        Entry e = cache.get(routeName);
        long now = System.currentTimeMillis();
        if (e != null && (e.fromOsrm || now - e.fetchedAt < 60_000)) return e;

        double[][] wp = SimulationService.ROUTE_WAYPOINTS.get(routeName);
        if (wp == null) wp = new double[][] { { 13.9546, 121.1634 }, { 13.9435, 121.1503 } };
        double[][] loop = new double[wp.length + 1][];
        System.arraycopy(wp, 0, loop, 0, wp.length);
        loop[wp.length] = wp[0];

        double[][] road = osrm(loop);
        Entry n = new Entry();
        n.fetchedAt = now;
        n.fromOsrm = road != null;
        n.pts = road != null ? road : loop;
        n.version = ++versionCounter;
        cache.put(routeName, n);
        return n;
    }

    /** Point-to-point road path (used for rentals). Falls back to a straight line. */
    public double[][] fetchPath(double[] from, double[] to) {
        double[][] road = osrm(new double[][] { from, to });
        return road != null ? road : new double[][] { from, to };
    }

    private double[][] osrm(double[][] latLngs) {
        try {
            StringBuilder sb = new StringBuilder(OSRM);
            for (int i = 0; i < latLngs.length; i++) {
                if (i > 0) sb.append(';');
                sb.append(latLngs[i][1]).append(',').append(latLngs[i][0]);
            }
            sb.append("?overview=full&geometries=geojson");
            HttpRequest req = HttpRequest.newBuilder(URI.create(sb.toString()))
                    .timeout(Duration.ofSeconds(5)).GET().build();
            HttpResponse<String> res = http.send(req, HttpResponse.BodyHandlers.ofString());
            if (res.statusCode() != 200) return null;
            JsonNode coords = mapper.readTree(res.body()).path("routes").path(0).path("geometry").path("coordinates");
            if (!coords.isArray() || coords.size() < 2) return null;
            double[][] out = new double[coords.size()][2];
            for (int i = 0; i < coords.size(); i++) {
                out[i][0] = coords.get(i).get(1).asDouble();
                out[i][1] = coords.get(i).get(0).asDouble();
            }
            return out;
        } catch (Exception ex) {
            return null;
        }
    }

    /** Standard per-passenger fare for a whole one-way trip on this route. */
    public int farePerPax(String routeName, String vehicleType) {
        double km = PathUtil.lengthMeters(getRoute(routeName)) / 2000.0;
        return FareCalculator.perPassenger(vehicleType, Math.max(0.5, km));
    }

    public synchronized Map<String, double[][]> allRoutes() {
        Map<String, double[][]> m = new HashMap<>();
        for (String name : SimulationService.ROUTE_WAYPOINTS.keySet()) m.put(name, entry(name).pts);
        return m;
    }
}
