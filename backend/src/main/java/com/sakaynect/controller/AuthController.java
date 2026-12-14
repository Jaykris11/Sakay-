package com.sakaynect.controller;

import com.sakaynect.model.User;
import com.sakaynect.repository.UserRepository;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.security.crypto.bcrypt.BCryptPasswordEncoder;
import org.springframework.web.bind.annotation.*;

import java.util.Map;
import java.util.Optional;

@RestController
@RequestMapping("/api")
@CrossOrigin(origins = "*")
public class AuthController {

    private final UserRepository userRepository;
    private final BCryptPasswordEncoder passwordEncoder;

    public AuthController(UserRepository userRepository, BCryptPasswordEncoder passwordEncoder) {
        this.userRepository = userRepository;
        this.passwordEncoder = passwordEncoder;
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

        if ("DRIVER".equals(normalizedRole)) {
            user.setVehicleType(isBlank(req.vehicleType()) ? "JEEPNEY" : req.vehicleType().trim().toUpperCase());
            user.setVehiclePlate(isBlank(req.vehiclePlate()) ? "NEW-100" : req.vehiclePlate().trim().toUpperCase());
            user.setTodaName(isBlank(req.todaName()) ? "Cubao–Divisoria Assoc." : req.todaName().trim());
            user.setLockedRoute(isBlank(req.lockedRoute()) ? "Cubao → Divisoria" : req.lockedRoute().trim());
        }

        User saved = userRepository.save(user);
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
