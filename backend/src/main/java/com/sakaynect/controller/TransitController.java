package com.sakaynect.controller;

import com.sakaynect.model.Friendship;
import com.sakaynect.model.RouteStop;
import com.sakaynect.model.Toda;
import com.sakaynect.model.Vehicle;
import com.sakaynect.repository.FriendshipRepository;
import com.sakaynect.repository.RouteStopRepository;
import com.sakaynect.repository.TodaRepository;
import com.sakaynect.repository.VehicleRepository;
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

    public TransitController(
            VehicleRepository vehicleRepository,
            TodaRepository todaRepository,
            RouteStopRepository stopRepository,
            FriendshipRepository friendshipRepository) {
        this.vehicleRepository = vehicleRepository;
        this.todaRepository = todaRepository;
        this.stopRepository = stopRepository;
        this.friendshipRepository = friendshipRepository;
    }

    public record TransitStateResponse(
            List<Vehicle> vehicles,
            List<Toda> todas,
            List<RouteStop> stops,
            List<Friendship> friends,
            Map<String, double[][]> routeWaypoints
    ) {}

    public record OccupancyRequest(String plate, int passengers) {}

    public record AddFriendRequest(String userEmail, String friendName, String friendEmail, String role) {}

    @GetMapping("/state")
    public TransitStateResponse getLiveState(@RequestParam(required = false, defaultValue = "") String email) {
        List<Friendship> friends = email.isBlank()
                ? List.of()
                : friendshipRepository.findByUserEmailIgnoreCase(email.trim());

        return new TransitStateResponse(
                vehicleRepository.findAll(),
                todaRepository.findAll(),
                stopRepository.findAll(),
                friends,
                SimulationService.ROUTE_WAYPOINTS
        );
    }

    @PostMapping("/driver/occupancy")
    public ResponseEntity<Vehicle> updateDriverOccupancy(@RequestBody OccupancyRequest req) {
        return vehicleRepository.findByPlateIgnoreCase(req.plate())
                .map(v -> {
                    int clamped = Math.max(0, Math.min(v.getCapacity(), req.passengers()));
                    v.setPassengers(clamped);
                    return ResponseEntity.ok(vehicleRepository.save(v));
                })
                .orElse(ResponseEntity.notFound().build());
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
