package com.sakaynect.service;

import com.sakaynect.model.RouteStop;
import com.sakaynect.model.Toda;
import com.sakaynect.model.Vehicle;
import com.sakaynect.repository.RouteStopRepository;
import com.sakaynect.repository.TodaRepository;
import com.sakaynect.repository.VehicleRepository;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;

import java.util.List;
import java.util.Map;
import java.util.Random;

@Service
public class SimulationService {

    private final VehicleRepository vehicleRepository;
    private final TodaRepository todaRepository;
    private final RouteStopRepository stopRepository;
    private final Random random = new Random();

    // Real Manila / Quezon City GPS Waypoints per Route
    public static final Map<String, double[][]> ROUTE_WAYPOINTS = Map.of(
        "Cubao Gateway → Aurora Market", new double[][] {
            {14.6208, 121.0532}, {14.6215, 121.0555}, {14.6226, 121.0572}, {14.6238, 121.0588}, {14.6222, 121.0560}
        },
        "España Blvd → Quiapo Plaza", new double[][] {
            {14.6095, 120.9896}, {14.6075, 120.9880}, {14.6042, 120.9862}, {14.5988, 120.9836}, {14.6045, 120.9868}
        },
        "Cubao → Divisoria", new double[][] {
            {14.6225, 121.0510}, {14.6185, 121.0410}, {14.6177, 121.0220}, {14.6177, 121.0019}, {14.6045, 120.9742}, {14.6177, 121.0220}
        },
        "EDSA Shaw → Pasig Palengke", new double[][] {
            {14.5812, 121.0545}, {14.5780, 121.0640}, {14.5715, 121.0702}, {14.5608, 121.0762}, {14.5720, 121.0695}
        },
        "EDSA Carousel", new double[][] {
            {14.6195, 121.0518}, {14.6040, 121.0565}, {14.5878, 121.0567}, {14.5740, 121.0492}, {14.5545, 121.0285}, {14.5878, 121.0567}
        }
    );

    public SimulationService(VehicleRepository vehicleRepository, TodaRepository todaRepository, RouteStopRepository stopRepository) {
        this.vehicleRepository = vehicleRepository;
        this.todaRepository = todaRepository;
        this.stopRepository = stopRepository;
    }

    @Scheduled(fixedRate = 3000)
    public void tickSimulation() {
        List<Vehicle> vehicles = vehicleRepository.findAll();
        for (Vehicle v : vehicles) {
            double[][] pts = ROUTE_WAYPOINTS.get(v.getRouteName());
            if (pts == null || pts.length == 0) continue;

            int nextIdx = (v.getWaypointIndex() + 1) % pts.length;
            double targetLat = pts[nextIdx][0];
            double targetLng = pts[nextIdx][1];

            // Smoothly step 35% closer to next waypoint each tick
            double dLat = targetLat - v.getLat();
            double dLng = targetLng - v.getLng();
            if (Math.hypot(dLat, dLng) < 0.0012) {
                v.setLat(targetLat);
                v.setLng(targetLng);
                v.setWaypointIndex(nextIdx);
            } else {
                v.setLat(v.getLat() + dLat * 0.35);
                v.setLng(v.getLng() + dLng * 0.35);
            }

            // Simulate passengers boarding/alighting within vehicle capacity (4 / 18 / 25)
            int delta = random.nextInt(3) - 1; // -1, 0, or +1
            int updated = Math.max(0, Math.min(v.getCapacity(), v.getPassengers() + delta));
            v.setPassengers(updated);
        }
        vehicleRepository.saveAll(vehicles);

        // Simulate TODAs: parked vehicle filling up & ETD countdown
        List<Toda> todas = todaRepository.findAll();
        for (Toda t : todas) {
            int etd = t.getEtdSeconds() - 3;
            int inside = t.getParkedInside();
            if (random.nextInt(4) == 0 && inside < t.getCapacity()) {
                inside++;
            }

            if (etd <= 0 || inside >= t.getCapacity()) {
                // Parked vehicle departs; next vehicle in queue enters loading
                t.setEtdSeconds(180 + random.nextInt(90));
                t.setParkedInside(Math.max(1, t.getCapacity() / 4));
                t.setQueueLeft(t.getQueueLeft() > 1 ? t.getQueueLeft() - 1 : 4);
            } else {
                t.setEtdSeconds(etd);
                t.setParkedInside(inside);
            }
        }
        todaRepository.saveAll(todas);

        // Simulate waiting commuters at stops
        List<RouteStop> stops = stopRepository.findAll();
        for (RouteStop s : stops) {
            if (random.nextInt(3) == 0) {
                int nextWait = Math.max(1, Math.min(12, s.getWaitingCount() + (random.nextInt(3) - 1)));
                s.setWaitingCount(nextWait);
            }
        }
        stopRepository.saveAll(stops);
    }
}
