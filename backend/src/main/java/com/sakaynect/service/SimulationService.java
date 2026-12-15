package com.sakaynect.service;

import com.sakaynect.model.Rental;
import com.sakaynect.model.RouteStop;
import com.sakaynect.model.Toda;
import com.sakaynect.model.Vehicle;
import com.sakaynect.repository.RentalRepository;
import com.sakaynect.repository.RouteStopRepository;
import com.sakaynect.repository.TodaRepository;
import com.sakaynect.repository.VehicleRepository;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;

import java.util.ArrayList;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Random;
import java.util.Set;

@Service
public class SimulationService {

    private final VehicleRepository vehicleRepository;
    private final TodaRepository todaRepository;
    private final RouteStopRepository stopRepository;
    private final RentalRepository rentalRepository;
    private final RoadRouteService roads;
    private final TripTracker tracker;
    private final Random random = new Random();

    private static final double TICK_SECONDS = 4.0;
    private static final double BOARD_RADIUS_METERS = 90.0;

    /** Follows an OSRM road path for a rental leg (pickup or drop-off). */
    private static class Follower {
        double[][] pts;
        int idx = 0;
        boolean done = false;
    }
    private final Map<String, Follower> followers = new HashMap<>();

    public static final Object SIM_LOCK = new Object();

    // Verified Lipa City, Batangas Road Waypoints (SM City Lipa 13.9546,121.1634 -> Robinsons 13.9435,121.1503)
    public static final Map<String, double[][]> ROUTE_WAYPOINTS = Map.of(
        "SM City Lipa → Sabang / Big Ben", new double[][] {
            {13.9546, 121.1634}, {13.9518, 121.1620}, {13.9482, 121.1605}, {13.9518, 121.1620}
        },
        "Lipa Public Market → DLSL Marawoy", new double[][] {
            {13.9412, 121.1632}, {13.9495, 121.1634}, {13.9546, 121.1635}, {13.9579, 121.1636}, {13.9495, 121.1634}
        },
        "SM City Lipa → Robinsons Lipa", new double[][] {
            {13.9542, 121.1630}, {13.9502, 121.1582}, {13.9468, 121.1542}, {13.9435, 121.1503}, {13.9480, 121.1558}
        },
        "Lipa Public Market → Tambo Exit", new double[][] {
            {13.9416, 121.1626}, {13.9430, 121.1550}, {13.9442, 121.1480}, {13.9458, 121.1400}, {13.9472, 121.1325}, {13.9442, 121.1480}
        },
        "SM Lipa → STAR Tollway Express", new double[][] {
            {13.9550, 121.1638}, {13.9505, 121.1485}, {13.9472, 121.1325}, {13.9505, 121.1485}
        }
    );

    public SimulationService(
            VehicleRepository vehicleRepository,
            TodaRepository todaRepository,
            RouteStopRepository stopRepository,
            RentalRepository rentalRepository,
            RoadRouteService roads,
            TripTracker tracker) {
        this.vehicleRepository = vehicleRepository;
        this.todaRepository = todaRepository;
        this.stopRepository = stopRepository;
        this.rentalRepository = rentalRepository;
        this.roads = roads;
        this.tracker = tracker;
    }

    private static double speedMps(String type) {
        if ("BUS".equalsIgnoreCase(type)) return 12.0;
        if ("TRICYCLE".equalsIgnoreCase(type)) return 9.0;
        return 10.0;
    }

    /** Moves the vehicle along pts by `meters`. Returns {newIndex, wrappedFlag}. */
    private int[] step(Vehicle v, double[][] pts, int idx, double meters, boolean loop) {
        int wrapped = 0;
        for (int guard = 0; guard < 800 && meters > 0; guard++) {
            int next = idx + 1;
            if (next >= pts.length) {
                if (!loop) break;
                next = 0;
            }
            double d = PathUtil.meters(v.getLat(), v.getLng(), pts[next][0], pts[next][1]);
            if (d <= meters) {
                v.setLat(pts[next][0]);
                v.setLng(pts[next][1]);
                idx = next;
                meters -= d;
                if (next == 0) wrapped = 1;
            } else {
                double f = meters / d;
                v.setLat(v.getLat() + (pts[next][0] - v.getLat()) * f);
                v.setLng(v.getLng() + (pts[next][1] - v.getLng()) * f);
                meters = 0;
            }
        }
        return new int[] { idx, wrapped };
    }

    /** Remaining road path (starting at the vehicle) for an active rental leg, or null. */
    public double[][] remainingRentalPath(Rental r, double lat, double lng) {
        synchronized (SIM_LOCK) {
            Follower f = followers.get(r.getId() + ":" + r.getStatus());
            if (f == null) return null;
            List<double[]> out = new ArrayList<>();
            out.add(new double[] { lat, lng });
            for (int i = f.idx + 1; i < f.pts.length; i++) out.add(f.pts[i]);
            return out.toArray(new double[0][]);
        }
    }

    // 4-second simulation tick
    @Scheduled(fixedRate = 4000)
    public void tickSimulation() {
        synchronized (SIM_LOCK) {
        List<Vehicle> vehicles = vehicleRepository.findAll();
        List<RouteStop> stops = stopRepository.findAll();
        List<Rental> activeRentals = rentalRepository.findAll().stream()
                .filter(r -> "ACCEPTED".equals(r.getStatus()) || "ONGOING".equals(r.getStatus()))
                .toList();

        Set<String> liveKeys = new HashSet<>();
        for (Rental r : activeRentals) liveKeys.add(r.getId() + ":" + r.getStatus());
        followers.keySet().removeIf(k -> !liveKeys.contains(k));

        for (Vehicle v : vehicles) {
            TripTracker.Stats st = tracker.get(v.getPlate());
            double meters = speedMps(v.getVehicleType()) * TICK_SECONDS;

            Rental rental = activeRentals.stream()
                    .filter(r -> v.getPlate().equalsIgnoreCase(r.getDriverPlate()))
                    .findFirst()
                    .orElse(null);

            // ---- Rental: follow the OSRM road to pickup, then to drop-off ----
            if (rental != null) {
                st.wasRenting = true;
                boolean accepted = "ACCEPTED".equals(rental.getStatus());
                double tLat = accepted ? rental.getPickupLat() : rental.getDropoffLat();
                double tLng = accepted ? rental.getPickupLng() : rental.getDropoffLng();
                String key = rental.getId() + ":" + rental.getStatus();
                Follower f = followers.get(key);
                if (f == null) {
                    f = new Follower();
                    f.pts = roads.fetchPath(new double[] { v.getLat(), v.getLng() }, new double[] { tLat, tLng });
                    followers.put(key, f);
                }
                if (!f.done) {
                    int[] r = step(v, f.pts, f.idx, meters, false);
                    f.idx = r[0];
                    if (f.idx >= f.pts.length - 1) f.done = true;
                }
                if (f.done && "ONGOING".equals(rental.getStatus())) {
                    rental.setStatus("ARRIVED");
                    rentalRepository.save(rental);
                }
                continue;
            }
            if (st.wasRenting) {
                st.wasRenting = false;
                st.needsSnap = true;
            }

            // ---- Normal TODA route (only while the driver pressed Start Ride) ----
            if (!v.isRiding()) continue;

            double[][] pts = roads.getRoute(v.getRouteName());
            int ver = roads.getVersion(v.getRouteName());
            if (pts == null || pts.length < 2) continue;
            if (st.needsSnap || st.routeVersion != ver || v.getWaypointIndex() >= pts.length) {
                v.setWaypointIndex(PathUtil.nearestIndex(pts, v.getLat(), v.getLng()));
                st.needsSnap = false;
                st.routeVersion = ver;
            }

            int[] r = step(v, pts, v.getWaypointIndex(), meters, true);
            v.setWaypointIndex(r[0]);

            // Lap finished -> most passengers get off at the terminal
            if (r[1] == 1 && v.getPassengers() > 0) {
                v.setPassengers((int) Math.round(v.getPassengers() * (0.1 + random.nextDouble() * 0.3)));
            } else if (v.getPassengers() > 0 && random.nextInt(4) == 0) {
                v.setPassengers(v.getPassengers() - 1);
            }

            // Boarding: entering a stop's radius picks up everyone waiting (up to free seats)
            for (RouteStop s : stops) {
                if (!s.getRouteName().equals(v.getRouteName())) continue;
                boolean inside = PathUtil.meters(v.getLat(), v.getLng(), s.getLat(), s.getLng()) <= BOARD_RADIUS_METERS;
                if (inside) {
                    if (st.insideStops.add(s.getId())) {
                        int take = Math.min(s.getWaitingCount(), Math.max(0, v.getCapacity() - v.getPassengers()));
                        if (take > 0) {
                            v.setPassengers(v.getPassengers() + take);
                            s.setWaitingCount(s.getWaitingCount() - take);
                            tracker.addBoarded(v.getPlate(), take, s.getName());
                        }
                    }
                } else {
                    st.insideStops.remove(s.getId());
                }
            }
        }
        vehicleRepository.saveAll(vehicles);

        // TODA queue & ETD countdown
        List<Toda> todas = todaRepository.findAll();
        for (Toda t : todas) {
            int etd = t.getEtdSeconds() - 4;
            int inside = t.getParkedInside();
            if (random.nextInt(4) == 0 && inside < t.getCapacity()) inside++;

            if (etd <= 0 || inside >= t.getCapacity()) {
                t.setEtdSeconds(180 + random.nextInt(90));
                t.setParkedInside(Math.max(1, t.getCapacity() / 4));
                t.setQueueLeft(t.getQueueLeft() > 1 ? t.getQueueLeft() - 1 : 4);
            } else {
                t.setEtdSeconds(etd);
                t.setParkedInside(inside);
            }
        }
        todaRepository.saveAll(todas);

        // People keep arriving at stops (also refills a stop right after a jeep picked everyone up)
        for (RouteStop s : stops) {
            int w = s.getWaitingCount();
            if (w == 0) {
                if (random.nextInt(3) == 0) w = 1 + random.nextInt(2);
            } else if (random.nextInt(3) == 0) {
                w = Math.max(0, Math.min(12, w + (random.nextInt(3) - 1)));
            }
            s.setWaitingCount(w);
        }
        stopRepository.saveAll(stops);
        }
    }
}
