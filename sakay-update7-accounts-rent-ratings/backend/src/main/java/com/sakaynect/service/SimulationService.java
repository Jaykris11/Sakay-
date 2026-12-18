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
    private final NotifyHub hub;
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

    /** A vehicle that has just left a TODA (full or on schedule) and is running its route. */
    private static class Departure {
        Vehicle v;
        double[][] pts;
        int idx;
        int version;
        String reason;
    }
    private final List<Departure> departures = new ArrayList<>();
    private long departureSeq = 0;

    /** Copies of the live departures (safe to serialize from the web thread). */
    public List<Vehicle> snapshotDepartures() {
        synchronized (SIM_LOCK) {
            List<Vehicle> out = new ArrayList<>();
            for (Departure d : departures) {
                Vehicle v = d.v;
                Vehicle c = Vehicle.simulated(v.getId(), v.getLabel(), v.getPlate(), v.getVehicleType(), v.getTodaName(),
                        v.getRouteName(), v.getPassengers(), v.getCapacity(), v.getLat(), v.getLng(), v.getDirectionText());
                c.setWaypointIndex(d.idx);
                out.add(c);
            }
            return out;
        }
    }

    /** Point `meters` ahead of the plate's vehicle along its road route (used for the Para Po drop-off). */
    public double[] pointAhead(String plate, double meters) {
        synchronized (SIM_LOCK) {
            double[][] pts = null;
            int idx = 0;
            double lat = 0, lng = 0;
            for (Departure d : departures) {
                if (d.v.getPlate().equalsIgnoreCase(plate)) { pts = d.pts; idx = d.idx; lat = d.v.getLat(); lng = d.v.getLng(); break; }
            }
            if (pts == null) {
                for (Vehicle v : vehicleRepository.findAll()) {
                    if (v.getPlate().equalsIgnoreCase(plate) && v.isRiding()) {
                        pts = roads.getRoute(v.getRouteName());
                        idx = v.getWaypointIndex();
                        lat = v.getLat();
                        lng = v.getLng();
                        break;
                    }
                }
            }
            if (pts == null || pts.length < 2) return null;
            double remaining = meters;
            int i = Math.min(idx, pts.length - 1);
            for (int guard = 0; guard < pts.length * 2; guard++) {
                int next = (i + 1) % pts.length;
                double seg = PathUtil.meters(lat, lng, pts[next][0], pts[next][1]);
                if (seg >= remaining && seg > 0) {
                    double f = remaining / seg;
                    return new double[] { lat + (pts[next][0] - lat) * f, lng + (pts[next][1] - lng) * f };
                }
                remaining -= seg;
                lat = pts[next][0];
                lng = pts[next][1];
                i = next;
            }
            return new double[] { lat, lng };
        }
    }

    private static int seatCapacity(String type) {
        if ("BUS".equalsIgnoreCase(type)) return 25;
        if ("TRICYCLE".equalsIgnoreCase(type)) return 4;
        return 18;
    }

    private boolean seeded = false;

    /** A vehicle drives out of the TODA. The caller lowers the TODA's available count. */
    private void spawnDeparture(Toda t, boolean randomStart) {
        double[][] pts = roads.getRoute(t.getRouteName());
        if (pts == null || pts.length < 2) return;

        long id = -(++departureSeq);
        String type = t.getVehicleType();
        String nice = "BUS".equalsIgnoreCase(type) ? "City Bus" : ("TRICYCLE".equalsIgnoreCase(type) ? "Tricycle" : "Jeepney");
        int seats = seatCapacity(type);
        int passengers = Math.max(1, (int) Math.round(seats * (0.3 + random.nextDouble() * 0.7)));

        int idx;
        if (randomStart) {
            idx = random.nextInt(Math.max(1, pts.length - 2));        // somewhere along the road already
        } else {
            idx = PathUtil.nearestIndex(pts, t.getLat(), t.getLng());
            if (idx > pts.length / 2) idx = 0;
        }

        Departure d = new Departure();
        d.v = Vehicle.simulated(id, nice + " from " + t.getName(), "DEP-" + departureSeq, type, t.getName(),
                t.getRouteName(), passengers, seats, pts[idx][0], pts[idx][1], "Left " + t.getName());
        d.v.setWaypointIndex(idx);
        d.pts = pts;
        d.idx = idx;
        d.version = roads.getVersion(t.getRouteName());
        d.reason = "SCHEDULE";
        departures.add(d);
    }

    /** Moves departed vehicles; when one finishes its lap it pulls back into its TODA (count goes up). */
    private void tickDepartures(Map<String, Toda> todaByName) {
        for (int i = departures.size() - 1; i >= 0; i--) {
            Departure d = departures.get(i);
            int ver = roads.getVersion(d.v.getRouteName());
            if (ver != d.version) {
                d.pts = roads.getRoute(d.v.getRouteName());
                d.version = ver;
                d.idx = PathUtil.nearestIndex(d.pts, d.v.getLat(), d.v.getLng());
            }
            int[] r = step(d.v, d.pts, d.idx, speedMps(d.v.getVehicleType()) * TICK_SECONDS, true);
            d.idx = r[0];
            d.v.setWaypointIndex(d.idx);
            if (r[1] == 1) {
                Toda home = todaByName.get(d.v.getTodaName());
                if (home != null) home.setParkedInside(Math.min(home.getCapacity(), home.getParkedInside() + 1));
                departures.remove(i);
                continue;
            }
            int aboard = tracker.countAboard(d.v.getPlate());
            if (d.v.getPassengers() > Math.max(1, aboard) && random.nextInt(12) == 0) d.v.setPassengers(d.v.getPassengers() - 1);
            if (aboard > d.v.getPassengers()) d.v.setPassengers(Math.min(d.v.getCapacity(), aboard));
        }
    }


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
            TripTracker tracker,
            NotifyHub hub) {
        this.vehicleRepository = vehicleRepository;
        this.todaRepository = todaRepository;
        this.stopRepository = stopRepository;
        this.rentalRepository = rentalRepository;
        this.roads = roads;
        this.tracker = tracker;
        this.hub = hub;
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
        List<Toda> todas = todaRepository.findAll();
        Map<String, Toda> todaByName = new HashMap<>();
        for (Toda t : todas) todaByName.put(t.getName(), t);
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

            // Wave pickup: a logged-in commuter who waved at THIS vehicle boards when it reaches them
            if (v.getDriverEmail() != null) {
                for (NotifyHub.Presence p : hub.wavesFor(v.getPlate())) {
                    double d = PathUtil.meters(v.getLat(), v.getLng(), p.lat, p.lng);
                    if (d <= 100 && v.getPassengers() < v.getCapacity()) {
                        hub.consumeWave(p.email);
                        tracker.board(p.email, v.getPlate());
                        v.setPassengers(v.getPassengers() + 1);
                        tracker.addBoarded(v.getPlate(), 1, "Wave pickup: " + p.name,
                                roads.farePerPax(v.getRouteName(), v.getVehicleType()));
                    }
                }
            }
        }
        // "Para Po!" requests: when the vehicle passes the drop-off point the passenger gets off (occupancy goes down)
        for (NotifyHub.Para p : hub.activeParas()) {
            Vehicle target = null;
            for (Vehicle v : vehicles) if (v.getPlate().equalsIgnoreCase(p.plate)) { target = v; break; }
            if (target == null) for (Departure d : departures) if (d.v.getPlate().equalsIgnoreCase(p.plate)) { target = d.v; break; }
            if (target == null || !target.isRiding()) {
                hub.markDropped(p.id);
                tracker.leave(p.email);
                continue;
            }
            double dist = PathUtil.meters(target.getLat(), target.getLng(), p.lat, p.lng);
            hub.updateParaDist(p.id, dist);
            boolean passed = dist <= 45 || (p.minDist <= 90 && dist > p.minDist + 12);
            if (passed) {
                target.setPassengers(Math.max(0, target.getPassengers() - 1));
                tracker.leave(p.email);
                hub.markDropped(p.id);
            }
        }

        // Commuters who tapped "Ride this vehicle" always count toward the occupancy
        for (Vehicle v : vehicles) {
            int aboard = tracker.countAboard(v.getPlate());
            if (aboard > v.getPassengers()) v.setPassengers(Math.min(v.getCapacity(), aboard));
        }
        vehicleRepository.saveAll(vehicles);
        tickDepartures(todaByName);   // (no simulated departures any more - the list stays empty)

        // A TODA only holds the vehicles of REAL driver accounts assigned to it:
        // starting a ride takes the vehicle out (count goes down), stopping puts it back (count goes up).
        Set<String> rentedPlates = new HashSet<>();
        for (Rental r : activeRentals) if (r.getDriverPlate() != null) rentedPlates.add(r.getDriverPlate().toUpperCase());
        for (Toda t : todas) {
            int total = 0, out = 0;
            for (Vehicle v : vehicles) {
                if (!t.getName().equals(v.getTodaName())) continue;
                total++;
                if (v.isRiding() || rentedPlates.contains(v.getPlate().toUpperCase())) out++;
            }
            t.setCapacity(Math.max(1, total));
            t.setParkedInside(Math.max(0, total - out));
            t.setEtdSeconds(0);
            t.setQueueLeft(Math.max(0, total - out));
        }
        todaRepository.saveAll(todas);

        // Waiting counts are REAL: logged-in commuters broadcasting a location within 120 m of the stop
        List<NotifyHub.Presence> people = hub.presenceSnapshot();
        for (RouteStop s : stops) {
            int n = 0;
            for (NotifyHub.Presence p : people) {
                boolean routeOk = p.route == null || p.route.isBlank() || "ALL".equals(p.route) || p.route.equals(s.getRouteName());
                if (routeOk && tracker.boardedPlate(p.email) == null
                        && PathUtil.meters(p.lat, p.lng, s.getLat(), s.getLng()) <= 120) n++;
            }
            s.setWaitingCount(n);
        }
        stopRepository.saveAll(stops);
        }
    }
}
