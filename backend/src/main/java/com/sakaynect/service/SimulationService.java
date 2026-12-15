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

import java.util.List;
import java.util.Map;
import java.util.Random;

@Service
public class SimulationService {

    private final VehicleRepository vehicleRepository;
    private final TodaRepository todaRepository;
    private final RouteStopRepository stopRepository;
    private final RentalRepository rentalRepository;
    private final Random random = new Random();

    // Real Lipa City, Batangas GPS Waypoints per Route
    public static final Map<String, double[][]> ROUTE_WAYPOINTS = Map.of(
        "SM City Lipa → Sabang / Big Ben", new double[][] {
            {13.9412, 121.1585}, {13.9435, 121.1598}, {13.9458, 121.1612}, {13.9475, 121.1620}, {13.9445, 121.1605}
        },
        "Lipa Public Market → DLSL Marawoy", new double[][] {
            {13.9419, 121.1631}, {13.9465, 121.1645}, {13.9498, 121.1656}, {13.9522, 121.1665}, {13.9472, 121.1648}
        },
        "SM City Lipa → Robinsons Lipa", new double[][] {
            {13.9405, 121.1575}, {13.9365, 121.1558}, {13.9325, 121.1538}, {13.9288, 121.1518}, {13.9345, 121.1548}
        },
        "Lipa Public Market → Tambo Exit", new double[][] {
            {13.9425, 121.1620}, {13.9445, 121.1480}, {13.9460, 121.1395}, {13.9472, 121.1325}, {13.9450, 121.1450}
        },
        "SM Lipa → STAR Tollway Express", new double[][] {
            {13.9420, 121.1560}, {13.9450, 121.1420}, {13.9472, 121.1325}, {13.9540, 121.1340}, {13.9460, 121.1440}
        }
    );

    public SimulationService(
            VehicleRepository vehicleRepository,
            TodaRepository todaRepository,
            RouteStopRepository stopRepository,
            RentalRepository rentalRepository) {
        this.vehicleRepository = vehicleRepository;
        this.todaRepository = todaRepository;
        this.stopRepository = stopRepository;
        this.rentalRepository = rentalRepository;
    }

    // 4-second simulation tick (3-5s cadence to reduce message frequency)
    @Scheduled(fixedRate = 4000)
    public void tickSimulation() {
        List<Vehicle> vehicles = vehicleRepository.findAll();
        List<Rental> activeRentals = rentalRepository.findAll().stream()
                .filter(r -> "ACCEPTED".equals(r.getStatus()) || "ONGOING".equals(r.getStatus()))
                .toList();

        for (Vehicle v : vehicles) {
            // Check if this vehicle is currently fulfilling a rental
            Rental rental = activeRentals.stream()
                    .filter(r -> v.getPlate().equalsIgnoreCase(r.getDriverPlate()))
                    .findFirst()
                    .orElse(null);

            if (rental != null) {
                double targetLat = "ACCEPTED".equals(rental.getStatus()) ? rental.getPickupLat() : rental.getDropoffLat();
                double targetLng = "ACCEPTED".equals(rental.getStatus()) ? rental.getPickupLng() : rental.getDropoffLng();
                double dLat = targetLat - v.getLat();
                double dLng = targetLng - v.getLng();

                if (Math.hypot(dLat, dLng) < 0.0014) {
                    v.setLat(targetLat);
                    v.setLng(targetLng);
                    if ("ONGOING".equals(rental.getStatus())) {
                        rental.setStatus("ARRIVED");
                        rentalRepository.save(rental);
                    }
                } else {
                    v.setLat(v.getLat() + dLat * 0.45);
                    v.setLng(v.getLng() + dLng * 0.45);
                }
                continue;
            }

            // Standard TODA route movement (only when Driver has Start Ride active)
            if (!v.isRiding()) continue;

            double[][] pts = ROUTE_WAYPOINTS.get(v.getRouteName());
            if (pts == null || pts.length == 0) continue;

            int nextIdx = (v.getWaypointIndex() + 1) % pts.length;
            double targetLat = pts[nextIdx][0];
            double targetLng = pts[nextIdx][1];

            double dLat = targetLat - v.getLat();
            double dLng = targetLng - v.getLng();
            if (Math.hypot(dLat, dLng) < 0.0012) {
                v.setLat(targetLat);
                v.setLng(targetLng);
                v.setWaypointIndex(nextIdx);
            } else {
                v.setLat(v.getLat() + dLat * 0.40);
                v.setLng(v.getLng() + dLng * 0.40);
            }

            int delta = random.nextInt(3) - 1;
            v.setPassengers(Math.max(0, Math.min(v.getCapacity(), v.getPassengers() + delta)));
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

        List<RouteStop> stops = stopRepository.findAll();
        for (RouteStop s : stops) {
            if (random.nextInt(3) == 0) {
                s.setWaitingCount(Math.max(1, Math.min(12, s.getWaitingCount() + (random.nextInt(3) - 1))));
            }
        }
        stopRepository.saveAll(stops);
    }
}
