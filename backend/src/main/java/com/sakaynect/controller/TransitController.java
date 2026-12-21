package com.sakaynect.controller;

import com.sakaynect.model.*;
import com.sakaynect.repository.*;
import com.sakaynect.service.FareCalculator;
import com.sakaynect.service.PathUtil;
import com.sakaynect.service.RoadRouteService;
import com.sakaynect.service.SimulationService;
import com.sakaynect.service.TrafficService;
import com.sakaynect.service.TripTracker;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.*;

import java.util.ArrayList;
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
    private final SimulationService simulationService;
    private final RoadRouteService roads;
    private final TripTracker tracker;
    private final TrafficService trafficService;

    public TransitController(
            VehicleRepository vehicleRepository,
            TodaRepository todaRepository,
            RouteStopRepository stopRepository,
            FriendshipRepository friendshipRepository,
            RentalRepository rentalRepository,
            SimulationService simulationService,
            RoadRouteService roads,
            TripTracker tracker,
            TrafficService trafficService) {
        this.vehicleRepository = vehicleRepository;
        this.todaRepository = todaRepository;
        this.stopRepository = stopRepository;
        this.friendshipRepository = friendshipRepository;
        this.rentalRepository = rentalRepository;
        this.simulationService = simulationService;
        this.roads = roads;
        this.tracker = tracker;
        this.trafficService = trafficService;
    }

    public record FriendLocation(
            String friendName, String friendEmail, String role,
            String plate, Long vehicleId, String vehicleType, String label,
            Double lat, Double lng, boolean riding, String statusText) {}

    public record TripInfo(
            String mode, boolean riding, String routeName, String vehicleType,
            int passengers, int capacity, int boarded,
            double kmToGo, double routeKm, int farePerPax, int estimatedEarnings) {}

    public record BoardEvent(int seq, String stopName, int count, int earned) {}

    public record TransitStateResponse(
            List<Vehicle> vehicles,
            List<Toda> todas,
            List<RouteStop> stops,
            List<FriendLocation> friendLocations,
            Rental activeRental,
            Rental pendingRentRequest,
            TripInfo tripInfo,
            BoardEvent boardEvent,
            double[][] activeRoutePath,
            String myBoardedPlate
    ) {}

    public record BoardRequest(String email, String plate) {}
    public record LeaveRequest(String email) {}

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

    @GetMapping("/routes")
    public Map<String, double[][]> getRoutes() {
        return roads.allRoutes();
    }

    private Vehicle findDriverVehicle(List<Vehicle> vehicles, String email) {
        return vehicles.stream()
                .filter(v -> v.getDriverEmail() != null && v.getDriverEmail().equalsIgnoreCase(email))
                .findFirst().orElse(null);
    }

    private FriendLocation toFriendLocation(Friendship f, List<Vehicle> vehicles) {
        boolean driver = "DRIVER".equalsIgnoreCase(f.getRole());
        Vehicle v = null;
        if (driver) {
            v = findDriverVehicle(vehicles, f.getFriendEmail());
        }
        if (driver && v == null && f.getRidingVehiclePlate() != null) {
            String plate = f.getRidingVehiclePlate();
            v = vehicles.stream().filter(x -> x.getPlate().equalsIgnoreCase(plate)).findFirst().orElse(null);
        }
        if (!driver) {
            // A commuter friend is "inside" a vehicle only after they tapped "Ride this vehicle"
            String aboardPlate = tracker.boardedPlate(f.getFriendEmail());
            if (aboardPlate != null) {
                v = vehicles.stream().filter(x -> x.getPlate().equalsIgnoreCase(aboardPlate)).findFirst().orElse(null);
                if (v != null && !v.isRiding()) v = null;
            }
        }

        if (v == null) {
            return new FriendLocation(f.getFriendName(), f.getFriendEmail(), f.getRole(),
                    null, null, null, null, null, null, false, "Offline");
        }
        String status = driver
                ? (v.isRiding() ? "Driving " + v.getPlate() + " (on ride)" : "Parked " + v.getPlate() + " (not riding)")
                : "Riding inside " + v.getPlate();
        return new FriendLocation(f.getFriendName(), f.getFriendEmail(), f.getRole(),
                v.getPlate(), v.getId(), v.getVehicleType(), v.getLabel(),
                v.getLat(), v.getLng(), v.isRiding(), status);
    }

    @GetMapping("/state")
    public TransitStateResponse getLiveState(
            @RequestParam(required = false, defaultValue = "") String email,
            @RequestParam(required = false, defaultValue = "") String vehicleType) {

        String cleanEmail = email.trim();
        List<Vehicle> vehicles = new ArrayList<>(vehicleRepository.findAll());
        vehicles.addAll(simulationService.snapshotDepartures());   // vehicles that just left a TODA
        for (Vehicle vv : vehicles) {   // show people who tapped "Ride this vehicle" in the occupancy right away
            int aboardNow = tracker.countAboard(vv.getPlate());
            if (aboardNow > vv.getPassengers()) vv.setPassengers(Math.min(vv.getCapacity(), aboardNow));
        }
        List<RouteStop> stops = stopRepository.findAll();

        List<FriendLocation> friendLocations = cleanEmail.isBlank()
                ? List.of()
                : friendshipRepository.findByUserEmailIgnoreCase(cleanEmail).stream()
                        .map(f -> toFriendLocation(f, vehicles)).toList();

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

        // Road path of the active rental leg (vehicle -> pickup / drop-off), for highlighting
        double[][] activeRoutePath = null;
        Vehicle rentedVehicle = null;
        if (activeRental != null && activeRental.getDriverPlate() != null
                && ("ACCEPTED".equals(activeRental.getStatus()) || "ONGOING".equals(activeRental.getStatus()))) {
            String plate = activeRental.getDriverPlate();
            rentedVehicle = vehicles.stream().filter(x -> x.getPlate().equalsIgnoreCase(plate)).findFirst().orElse(null);
            if (rentedVehicle != null) {
                activeRoutePath = simulationService.remainingRentalPath(activeRental, rentedVehicle.getLat(), rentedVehicle.getLng());
            }
        }

        // Driver-only info: bottom trip panel + "3 waiting boarded your jeep" notification
        TripInfo tripInfo = null;
        BoardEvent boardEvent = null;
        Vehicle mine = cleanEmail.isBlank() ? null : findDriverVehicle(vehicles, cleanEmail);
        if (mine != null) {
            TripTracker.Stats st = tracker.get(mine.getPlate());
            double[][] pts = roads.getRoute(mine.getRouteName());
            double lapKm = PathUtil.lengthMeters(pts) / 1000.0;
            double oneWayKm = Math.max(0.5, lapKm / 2.0);
            int farePerPax = FareCalculator.perPassenger(mine.getVehicleType(), oneWayKm);

            boolean renting = activeRental != null
                    && mine.getPlate().equalsIgnoreCase(activeRental.getDriverPlate())
                    && !"COMPLETED".equals(activeRental.getStatus());
            if (renting) {
                double kmToGo = activeRoutePath != null ? PathUtil.lengthMeters(activeRoutePath) / 1000.0 : 0;
                tripInfo = new TripInfo("RENT", true,
                        activeRental.getPickupLocation() + " → " + activeRental.getDropoffLocation(),
                        mine.getVehicleType(), activeRental.getPassengerCount(), mine.getCapacity(),
                        activeRental.getPassengerCount(), kmToGo, 0,
                        activeRental.getFareAmount() / Math.max(1, activeRental.getPassengerCount()),
                        activeRental.getFareAmount());
            } else if (mine.isRiding()) {
                double kmToGo = PathUtil.remainingMeters(pts, mine.getWaypointIndex(), mine.getLat(), mine.getLng(), false) / 1000.0;
                tripInfo = new TripInfo("ROUTE", true, mine.getRouteName(), mine.getVehicleType(),
                        mine.getPassengers(), mine.getCapacity(), st.boarded,
                        kmToGo, oneWayKm, farePerPax, st.boarded * farePerPax);
            }
            if (st.eventSeq > 0) {
                boardEvent = new BoardEvent(st.eventSeq, st.eventStop, st.eventCount, st.eventCount * farePerPax);
            }
        }

        String myBoarded = null;
        if (!cleanEmail.isBlank()) {
            String bp = tracker.boardedPlate(cleanEmail);
            if (bp != null) {
                boolean stillRiding = vehicles.stream().anyMatch(x -> x.getPlate().equalsIgnoreCase(bp) && x.isRiding());
                if (stillRiding) myBoarded = bp; else tracker.leave(cleanEmail);
            }
        }

        return new TransitStateResponse(
                vehicles, todaRepository.findAll(), stops, friendLocations,
                activeRental, pendingRentRequest, tripInfo, boardEvent, activeRoutePath, myBoarded);
    }

    @PostMapping("/driver/occupancy")
    public ResponseEntity<Vehicle> updateDriverOccupancy(@RequestBody OccupancyRequest req) {
        synchronized (SimulationService.SIM_LOCK) {
            return vehicleRepository.findByPlateIgnoreCase(req.plate())
                    .map(v -> {
                        int before = v.getPassengers();
                        int after = Math.max(0, Math.min(v.getCapacity(), req.passengers()));
                        v.setPassengers(after);
                        if (v.isRiding() && after > before) tracker.addBoarded(v.getPlate(), after - before, "Picked up on the road",
                                roads.farePerPax(v.getRouteName(), v.getVehicleType()));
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
                        if (req.isRiding()) {
                            tracker.startRide(v.getPlate());
                            trafficService.recordRide(v.getDriverEmail(), v.getRouteName());
                        }
                        else { tracker.stopRide(v.getPlate()); v.setPassengers(0); }   // everyone gets off when the ride stops
                        return ResponseEntity.ok(vehicleRepository.save(v));
                    })
                    .orElse(ResponseEntity.notFound().build());
        }
    }

    @PostMapping("/ride/board")
    public ResponseEntity<Map<String, Object>> boardVehicle(@RequestBody BoardRequest req) {
        if (req.email() == null || req.plate() == null) return ResponseEntity.badRequest().build();
        String before = tracker.boardedPlate(req.email());
        tracker.board(req.email(), req.plate());
        if (before == null || !before.equalsIgnoreCase(req.plate())) {
            vehicleRepository.findAll().stream()
                    .filter(v -> v.getPlate().equalsIgnoreCase(req.plate()) && v.isRiding())
                    .findFirst()
                    .ifPresent(v -> {
                        trafficService.recordRide(req.email(), v.getRouteName());
                        if (v.getDriverEmail() != null) {
                            tracker.addBoarded(v.getPlate(), 1, "Passenger boarded",
                                    roads.farePerPax(v.getRouteName(), v.getVehicleType()));
                        }
                    });
        }
        return ResponseEntity.ok(Map.of("ok", true, "plate", req.plate()));
    }

    @PostMapping("/ride/leave")
    public ResponseEntity<Map<String, Object>> leaveVehicle(@RequestBody LeaveRequest req) {
        synchronized (SimulationService.SIM_LOCK) {   // same lock as the simulation tick so the seat count is not overwritten
            String was = tracker.boardedPlate(req.email());
            tracker.leave(req.email());
            if (was != null) {
                vehicleRepository.findByPlateIgnoreCase(was).ifPresent(v -> {
                    v.setPassengers(Math.max(0, v.getPassengers() - 1));
                    vehicleRepository.save(v);
                });
            }
        }
        return ResponseEntity.ok(Map.of("ok", true));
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
        String friendMail = f.getFriendEmail();
        f.setRidingVehiclePlate("DRIVER".equalsIgnoreCase(f.getRole())
                ? vehicleRepository.findAll().stream()
                        .filter(v -> v.getDriverEmail() != null && v.getDriverEmail().equalsIgnoreCase(friendMail))
                        .map(Vehicle::getPlate).findFirst().orElse(null)
                : null);
        return ResponseEntity.ok(friendshipRepository.save(f));
    }
}
