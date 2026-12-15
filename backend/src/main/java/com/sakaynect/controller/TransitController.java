package com.sakaynect.controller;

import com.sakaynect.model.*;
import com.sakaynect.repository.*;
import com.sakaynect.service.SimulationService;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

import java.util.List;
import java.util.Map;

@RestController
@RequestMapping("/api/transit")
@CrossOrigin(origins = "*")
public class TransitController {

    private final VehicleRepository vehicleRepository;
    private final TodaRepository todaRepository;
    private final RouteStopRepository stopRepository;
    private final FriendshipRepository friendshipRepository;
    private final RentalRepository rentalRepository;

    public TransitController(
            VehicleRepository vehicleRepository,
            TodaRepository todaRepository,
            RouteStopRepository stopRepository,
            FriendshipRepository friendshipRepository,
            RentalRepository rentalRepository) {
        this.vehicleRepository = vehicleRepository;
        this.todaRepository = todaRepository;
        this.stopRepository = stopRepository;
        this.friendshipRepository = friendshipRepository;
        this.rentalRepository = rentalRepository;
    }

    public record TransitStateResponse(
            List<Vehicle> vehicles,
            List<Toda> todas,
            List<RouteStop> stops,
            List<Friendship> friends,
            Map<String, double[][]> routeWaypoints,
            Rental activeRental,
            Rental pendingRentRequest
    ) {}

    public record OccupancyRequest(String plate, int passengers) {}
    public record RideToggleRequest(String plate, boolean isRiding) {}
    public record AddFriendRequest(String userEmail, String friendName, String friendEmail, String role) {}

    public record RentRequest(
            String commuterEmail,
            String commuterName,
            String vehicleType,
            int passengerCount,
            String pickupLocation,
            double pickupLat,
            double pickupLng,
            String dropoffLocation,
            double dropoffLat,
            double dropoffLng
    ) {}

    public record RentRespondRequest(long rentalId, boolean accept, String driverEmail, String driverPlate) {}
    public record RentIdRequest(long rentalId) {}
    public record RentRateRequest(long rentalId, int rating) {}

    @GetMapping("/state")
    public TransitStateResponse getLiveState(
            @RequestParam(required = false, defaultValue = "") String email,
            @RequestParam(required = false, defaultValue = "") String vehicleType) {

        String cleanEmail = email.trim();
        List<Friendship> friends = cleanEmail.isBlank()
                ? List.of()
                : friendshipRepository.findByUserEmailIgnoreCase(cleanEmail);

        List<String> activeStatuses = List.of("SEARCHING", "ACCEPTED", "ONGOING", "ARRIVED", "COMPLETED");
        Rental activeRental = null;
        if (!cleanEmail.isBlank()) {
            activeRental = rentalRepository
                    .findFirstByDriverEmailIgnoreCaseAndStatusInOrderByIdDesc(cleanEmail, List.of("ACCEPTED", "ONGOING", "ARRIVED"))
                    .orElse(rentalRepository
                            .findFirstByCommuterEmailIgnoreCaseAndStatusInOrderByIdDesc(cleanEmail, activeStatuses)
                            .orElse(null));
        }

        Rental pendingRentRequest = null;
        if (!vehicleType.isBlank()) {
            pendingRentRequest = rentalRepository
                    .findFirstByVehicleTypeIgnoreCaseAndStatusOrderByIdDesc(vehicleType.trim(), "SEARCHING")
                    .orElse(null);
        }

        return new TransitStateResponse(
                vehicleRepository.findAll(),
                todaRepository.findAll(),
                stopRepository.findAll(),
                friends,
                SimulationService.ROUTE_WAYPOINTS,
                activeRental,
                pendingRentRequest
        );
    }

    @PostMapping("/driver/occupancy")
    public ResponseEntity<Vehicle> updateDriverOccupancy(@RequestBody OccupancyRequest req) {
        synchronized (SimulationService.SIM_LOCK) {
            return vehicleRepository.findByPlateIgnoreCase(req.plate())
                    .map(v -> {
                        v.setPassengers(Math.max(0, Math.min(v.getCapacity(), req.passengers())));
                        return ResponseEntity.ok(vehicleRepository.save(v));
                    })
                    .orElse(ResponseEntity.notFound().build());
        }
    }

    @PostMapping("/driver/ride")
    public ResponseEntity<Vehicle> toggleDriverRide(@RequestBody RideToggleRequest req) {
        synchronized (SimulationService.SIM_LOCK) {
            return vehicleRepository.findByPlateIgnoreCase(req.plate())
                    .map(v -> {
                        v.setRiding(req.isRiding());
                        return ResponseEntity.ok(vehicleRepository.save(v));
                    })
                    .orElse(ResponseEntity.notFound().build());
        }
    }

    @PostMapping("/rent/request")
    public ResponseEntity<Rental> requestRental(@RequestBody RentRequest req) {
        String type = req.vehicleType() == null ? "TRICYCLE" : req.vehicleType().trim().toUpperCase();
        // Fixed fare based on Batangas standard wage/transport rate + distance + passenger load
        double km = Math.max(1.5, Math.hypot(req.dropoffLat() - req.pickupLat(), req.dropoffLng() - req.pickupLng()) * 111.0);
        int baseFare = switch (type) {
            case "BUS" -> 450;
            case "JEEPNEY" -> 260;
            default -> 95;
        };
        int fixedCost = (int) Math.round(baseFare + (km * 28) + (Math.max(1, req.passengerCount()) * 12));

        Rental r = new Rental();
        r.setCommuterEmail(req.commuterEmail().trim().toLowerCase());
        r.setCommuterName(req.commuterName() == null ? "Commuter" : req.commuterName().trim());
        r.setVehicleType(type);
        r.setPassengerCount(Math.max(1, req.passengerCount()));
        r.setPickupLocation(req.pickupLocation());
        r.setPickupLat(req.pickupLat());
        r.setPickupLng(req.pickupLng());
        r.setDropoffLocation(req.dropoffLocation());
        r.setDropoffLat(req.dropoffLat());
        r.setDropoffLng(req.dropoffLng());
        r.setFareAmount(fixedCost);
        r.setStatus("SEARCHING");

        return ResponseEntity.ok(rentalRepository.save(r));
    }

    @PostMapping("/rent/respond")
    public ResponseEntity<Rental> respondRental(@RequestBody RentRespondRequest req) {
        return rentalRepository.findById(req.rentalId()).map(r -> {
            if (!"SEARCHING".equals(r.getStatus())) return ResponseEntity.ok(r);
            if (req.accept()) {
                r.setStatus("ACCEPTED");
                r.setDriverEmail(req.driverEmail());
                r.setDriverPlate(req.driverPlate());
            } else {
                r.setStatus("DECLINED");
            }
            return ResponseEntity.ok(rentalRepository.save(r));
        }).orElse(ResponseEntity.notFound().build());
    }

    @PostMapping("/rent/start")
    public ResponseEntity<Rental> startRentalTrip(@RequestBody RentIdRequest req) {
        return rentalRepository.findById(req.rentalId()).map(r -> {
            r.setStatus("ONGOING");
            return ResponseEntity.ok(rentalRepository.save(r));
        }).orElse(ResponseEntity.notFound().build());
    }

    @PostMapping("/rent/complete")
    public ResponseEntity<Rental> completeRentalTrip(@RequestBody RentIdRequest req) {
        return rentalRepository.findById(req.rentalId()).map(r -> {
            r.setStatus("COMPLETED");
            return ResponseEntity.ok(rentalRepository.save(r));
        }).orElse(ResponseEntity.notFound().build());
    }

    @PostMapping("/rent/rate")
    public ResponseEntity<Rental> rateRentalTrip(@RequestBody RentRateRequest req) {
        return rentalRepository.findById(req.rentalId()).map(r -> {
            r.setRating(Math.max(1, Math.min(5, req.rating())));
            r.setStatus("DECLINED"); // Clear active rental banner after rating is saved
            return ResponseEntity.ok(rentalRepository.save(r));
        }).orElse(ResponseEntity.notFound().build());
    }

    @PostMapping("/friends/add")
    public ResponseEntity<Friendship> addFriend(@RequestBody AddFriendRequest req) {
        if (req.userEmail() == null || req.friendName() == null || req.friendName().isBlank()) {
            return ResponseEntity.badRequest().build();
        }
        Friendship f = new Friendship();
        f.setUserEmail(req.userEmail().trim().toLowerCase());
        f.setFriendName(req.friendName().trim());
        f.setFriendEmail((req.friendEmail() == null || req.friendEmail().isBlank())
                ? req.friendName().trim().toLowerCase().replace(" ", ".") + "@sakay.ph"
                : req.friendEmail().trim().toLowerCase());
        f.setRole("DRIVER".equalsIgnoreCase(req.role()) ? "DRIVER" : "COMMUTER");
        f.setRidingVehiclePlate("DRIVER".equalsIgnoreCase(f.getRole()) ? "JEP-301" : "TRI-101");
        return ResponseEntity.ok(friendshipRepository.save(f));
    }
}
