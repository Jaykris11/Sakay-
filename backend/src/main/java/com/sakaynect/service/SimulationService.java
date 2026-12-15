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

    // Real Lipa City, Batangas Road Waypoints (JP Laurel Hwy & Ayala Hwy)
    public static final Map<String, double[][]> ROUTE_WAYPOINTS = Map.of(
        "SM City Lipa → Sabang / Big Ben", new double[][] {
            {13.9416, 121.1502}, {13.9432, 121.1525}, {13.9450, 121.1546}, {13.9468, 121.1565}, {13.9442, 121.1536}
        },
        "Lipa Public Market → DLSL Marawoy", new double[][] {
            {13.9418, 121.1628}, {13.9462, 121.1631}, {13.9495, 121.1633}, {13.9522, 121.1635}, {13.9470, 121.1631}
        },
        "SM City Lipa → Robinsons Lipa", new double[][] {
            {13.9412, 121.1500}, {13.9378, 121.1495}, {13.9344, 121.1489}, {13.9308, 121.1482}, {13.9355, 121.1491}
        },
        "Lipa Public Market → Tambo Exit", new double[][] {
            {13.9422, 121.1620}, {13.9432, 121.1535}, {13.9445, 121.1460}, {13.9462, 121.1390}, {13.9475, 121.1320}, {13.9448, 121.1465}
        },
        "SM Lipa → STAR Tollway Express", new double[][] {
            {13.9418, 121.1492}, {13.9448, 121.1400}, {13.9475, 121.1320}, {13.9535, 121.1332}, {13.9455, 121.1415}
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
