package com.sakaynect.controller;

import com.sakaynect.model.Toda;
import com.sakaynect.model.User;
import com.sakaynect.model.Vehicle;
import com.sakaynect.repository.TodaRepository;
import com.sakaynect.repository.UserRepository;
import com.sakaynect.repository.VehicleRepository;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.security.crypto.bcrypt.BCryptPasswordEncoder;
import org.springframework.web.bind.annotation.*;

import java.util.List;
import java.util.Map;
import java.util.Optional;

@RestController
@RequestMapping("/api")
@CrossOrigin(origins = "*")
public class AuthController {

    private final UserRepository userRepository;
    private final BCryptPasswordEncoder passwordEncoder;
    private final VehicleRepository vehicleRepository;
    private final TodaRepository todaRepository;

    public AuthController(UserRepository userRepository, BCryptPasswordEncoder passwordEncoder,
                          VehicleRepository vehicleRepository, TodaRepository todaRepository) {
        this.userRepository = userRepository;
        this.passwordEncoder = passwordEncoder;
        this.vehicleRepository = vehicleRepository;
        this.todaRepository = todaRepository;
    }

    public record LoginRequest(String email, String password, String role) {}

    public record RegisterRequest(
            String fullName,
            String email,
            String password,
            String role,
            String vehicleType,
            String vehiclePlate,
            String todaName,
            String lockedRoute
    ) {}

    public record AuthResponse(
            boolean success,
            String message,
            Long userId,
            String fullName,
            String email,
            String role,
            String vehicleType,
            String vehiclePlate,
            String todaName,
            String lockedRoute
    ) {
        public static AuthResponse error(String message) {
            return new AuthResponse(false, message, null, null, null, null, null, null, null, null);
        }

        public static AuthResponse ok(String message, User user) {
            return new AuthResponse(
                    true,
                    message,
                    user.getId(),
                    user.getFullName(),
                    user.getEmail(),
                    user.getRole(),
                    user.getVehicleType(),
                    user.getVehiclePlate(),
                    user.getTodaName(),
                    user.getLockedRoute()
            );
        }
    }

    @GetMapping("/health")
    public Map<String, String> health() {
        return Map.of("status", "UP", "service", "Sakay! Backend");
    }

    @PostMapping("/auth/register")
    public ResponseEntity<AuthResponse> register(@RequestBody RegisterRequest req) {
        if (isBlank(req.fullName()) || isBlank(req.email()) || isBlank(req.password()) || isBlank(req.role())) {
            return ResponseEntity.badRequest().body(AuthResponse.error("Please fill in all required fields."));
        }

        String normalizedRole = req.role().trim().toUpperCase();
        if (!normalizedRole.equals("COMMUTER") && !normalizedRole.equals("DRIVER")) {
            return ResponseEntity.badRequest().body(AuthResponse.error("Role must be COMMUTER or DRIVER."));
        }

        if (userRepository.existsByEmailIgnoreCase(req.email().trim())) {
            return ResponseEntity.status(HttpStatus.CONFLICT)
                    .body(AuthResponse.error("An account with this email already exists."));
        }

        User user = new User();
        user.setFullName(req.fullName().trim());
        user.setEmail(req.email().trim().toLowerCase());
        user.setPasswordHash(passwordEncoder.encode(req.password()));
        user.setRole(normalizedRole);

        Vehicle newVehicle = null;
        if ("DRIVER".equals(normalizedRole)) {
            // A driver always belongs to one of the real Lipa TODAs; type and route come from that TODA.
            List<Toda> todas = todaRepository.findAll();
            Toda toda = null;
            if (!isBlank(req.todaName())) {
                for (Toda t : todas) if (t.getName().equalsIgnoreCase(req.todaName().trim())) { toda = t; break; }
            }
            if (toda == null) {
                if (!isBlank(req.todaName())) {
                    return ResponseEntity.badRequest().body(AuthResponse.error("Unknown TODA: " + req.todaName().trim()));
                }
                for (Toda t : todas) if ("JEEPNEY".equalsIgnoreCase(t.getVehicleType())) { toda = t; break; }
                if (toda == null && !todas.isEmpty()) toda = todas.get(0);
            }
            if (toda == null) {
                return ResponseEntity.badRequest().body(AuthResponse.error("No TODAs are set up yet. Run sql/schema.sql first."));
            }

            String type = toda.getVehicleType().toUpperCase();
            String plate = isBlank(req.vehiclePlate()) ? null : req.vehiclePlate().trim().toUpperCase();
            if (plate == null) {
                String prefix = type.equals("BUS") ? "BUS" : (type.equals("TRICYCLE") ? "TRI" : "JEP");
                int n = 500;
                while (vehicleRepository.findByPlateIgnoreCase(prefix + "-" + n).isPresent()) n++;
                plate = prefix + "-" + n;
            }
            if (vehicleRepository.findByPlateIgnoreCase(plate).isPresent()) {
                return ResponseEntity.status(HttpStatus.CONFLICT)
                        .body(AuthResponse.error("A vehicle with plate " + plate + " is already registered."));
            }

            user.setVehicleType(type);
            user.setVehiclePlate(plate);
            user.setTodaName(toda.getName());
            user.setLockedRoute(toda.getRouteName());

            int capacity = type.equals("BUS") ? 25 : (type.equals("TRICYCLE") ? 4 : 18);
            String nice = type.equals("BUS") ? "City Bus" : (type.equals("TRICYCLE") ? "Tricycle" : "Jeepney");
            newVehicle = Vehicle.create(nice + " " + plate, plate, type, toda.getName(), toda.getRouteName(),
                    user.getEmail(), capacity, toda.getLat(), toda.getLng(), "Head out along " + toda.getRouteName());
        }

        User saved = userRepository.save(user);
        if (newVehicle != null) vehicleRepository.save(newVehicle);   // the new driver can press Start Ride right away
        return ResponseEntity.status(HttpStatus.CREATED)
                .body(AuthResponse.ok("Account created successfully!", saved));
    }

    @PostMapping("/auth/login")
    public ResponseEntity<AuthResponse> login(@RequestBody LoginRequest req) {
        if (isBlank(req.email()) || isBlank(req.password()) || isBlank(req.role())) {
            return ResponseEntity.badRequest().body(AuthResponse.error("Email, password, and role are required."));
        }

        Optional<User> found = userRepository.findByEmailIgnoreCase(req.email().trim());
        if (found.isEmpty() || !passwordEncoder.matches(req.password(), found.get().getPasswordHash())) {
            return ResponseEntity.status(HttpStatus.UNAUTHORIZED)
                    .body(AuthResponse.error("Invalid email or password."));
        }

        User user = found.get();
        String requestedRole = req.role().trim().toUpperCase();
        if (!user.getRole().equalsIgnoreCase(requestedRole)) {
            return ResponseEntity.status(HttpStatus.FORBIDDEN)
                    .body(AuthResponse.error("This account is registered as a " + user.getRole() + ". Please switch roles."));
        }

        return ResponseEntity.ok(AuthResponse.ok("Welcome back, " + user.getFullName() + "!", user));
    }

    private static boolean isBlank(String s) {
        return s == null || s.trim().isEmpty();
    }
}
