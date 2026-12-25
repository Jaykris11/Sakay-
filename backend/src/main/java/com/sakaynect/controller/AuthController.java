package com.sakaynect.controller;

import com.sakaynect.auth.Account;
import com.sakaynect.auth.AuthFilter;
import com.sakaynect.auth.RateLimiter;
import com.sakaynect.auth.SessionService;
import com.sakaynect.live.LiveHub;
import com.sakaynect.model.Toda;
import com.sakaynect.model.User;
import com.sakaynect.model.Vehicle;
import com.sakaynect.repository.TodaRepository;
import com.sakaynect.repository.UserRepository;
import com.sakaynect.repository.VehicleRepository;
import jakarta.servlet.http.HttpServletRequest;
import org.springframework.dao.DataIntegrityViolationException;
import org.springframework.http.HttpStatus;
import org.springframework.security.crypto.bcrypt.BCryptPasswordEncoder;
import org.springframework.transaction.support.TransactionTemplate;
import org.springframework.web.bind.annotation.*;
import org.springframework.web.server.ResponseStatusException;

import java.nio.charset.StandardCharsets;
import java.util.Map;
import java.util.regex.Pattern;

@RestController
@RequestMapping("/api")
public class AuthController {

    private static final Pattern EMAIL = Pattern.compile("[^@\\s]{1,64}@[^@\\s]+\\.[^@\\s]+");
    private static final Pattern PLATE = Pattern.compile("[A-Z0-9][A-Z0-9 -]{2,14}");

    private final UserRepository users;
    private final VehicleRepository vehicles;
    private final TodaRepository todas;
    private final BCryptPasswordEncoder encoder;
    private final SessionService sessions;
    private final RateLimiter limiter;
    private final LiveHub hub;
    private final TransactionTemplate tx;
    private final String decoyHash;

    public AuthController(UserRepository users, VehicleRepository vehicles, TodaRepository todas, BCryptPasswordEncoder encoder,
                          SessionService sessions, RateLimiter limiter, LiveHub hub, TransactionTemplate tx) {
        this.users = users;
        this.vehicles = vehicles;
        this.todas = todas;
        this.encoder = encoder;
        this.sessions = sessions;
        this.limiter = limiter;
        this.hub = hub;
        this.tx = tx;
        this.decoyHash = encoder.encode("decoy");
    }

    public record LoginRequest(String email, String password, String role) {}
    public record RegisterRequest(String fullName, String email, String password, String role, String vehiclePlate, String terminal) {}
    public record Sharing(boolean friends, boolean drivers) {}
    public record Profile(long id, String fullName, String email, String role, String vehicleType, String vehiclePlate,
                          String terminal, String route, boolean driverVerified, boolean driverDeclined, boolean admin, Sharing sharing) {
        static Profile of(User u) {
            return new Profile(u.getId(), u.getFullName(), u.getEmail(), u.getRole(), u.getVehicleType(), u.getVehiclePlate(),
                    u.getTodaName(), u.getLockedRoute(), u.isDriverVerified(), u.isDriverDeclined(), u.isAdmin(), new Sharing(u.isShareWithFriends(), u.isShareWithDrivers()));
        }
    }
    public record SignedIn(String token, Profile user) {}

    @GetMapping("/health")
    public Map<String, String> health() {
        return Map.of("status", "UP", "service", "Komyut");
    }

    @PostMapping("/auth/register")
    @ResponseStatus(HttpStatus.CREATED)
    public SignedIn register(@RequestBody RegisterRequest req, HttpServletRequest http) {
        if (!limiter.allow("register|" + http.getRemoteAddr(), 20)) throw tooMany();
        String name = clean(req.fullName()), email = clean(req.email()).toLowerCase(), role = clean(req.role()).toUpperCase();
        String password = req.password() == null ? "" : req.password();
        if (name.isEmpty() || name.length() > 120) throw bad("Enter your full name.");
        if (email.length() > 150 || !EMAIL.matcher(email).matches()) throw bad("Enter a valid email address.");
        // bcrypt reads at most 72 bytes
        if (password.length() < 8 || password.getBytes(StandardCharsets.UTF_8).length > 72) throw bad("Use a password with 8 to 72 characters.");
        if (!role.equals("COMMUTER") && !role.equals("DRIVER")) throw bad("Choose commuter or driver.");
        if (users.existsByEmailIgnoreCase(email)) throw conflict("An account with this email already exists.");

        User user = new User();
        user.setFullName(name);
        user.setEmail(email);
        user.setRole(role);

        Vehicle vehicle = null;
        if (role.equals("DRIVER")) {
            String terminal = clean(req.terminal()), plate = clean(req.vehiclePlate()).toUpperCase();
            Toda toda = todas.findAll().stream().filter(t -> t.getName().equalsIgnoreCase(terminal)).findFirst()
                    .orElseThrow(() -> bad("Choose your terminal or TODA."));
            if (!PLATE.matcher(plate).matches()) throw bad("Enter your vehicle's plate number.");
            if (vehicles.existsByPlateIgnoreCase(plate)) throw conflict("A vehicle with plate " + plate + " is already registered.");
            String type = toda.getVehicleType().toUpperCase();
            user.setVehicleType(type);
            user.setVehiclePlate(plate);
            user.setTodaName(toda.getName());
            user.setLockedRoute(toda.getRouteName());
            String kind = type.equals("BUS") ? "City bus" : type.equals("TRICYCLE") ? "Tricycle" : "Jeepney";
            int seats = type.equals("BUS") ? 25 : type.equals("TRICYCLE") ? 4 : 18;
            vehicle = new Vehicle(kind + " " + plate, plate, type, toda, email, seats);
        }
        user.setPasswordHash(encoder.encode(password));

        Vehicle newVehicle = vehicle;
        try {
            tx.executeWithoutResult(s -> {
                users.save(user);
                if (newVehicle != null) vehicles.save(newVehicle);
            });
        } catch (DataIntegrityViolationException e) {
            throw conflict("That email or plate number is already registered.");
        }
        return new SignedIn(sessions.create(user.getId()), Profile.of(user));
    }

    @PostMapping("/auth/login")
    public SignedIn login(@RequestBody LoginRequest req, HttpServletRequest http) {
        String email = clean(req.email()).toLowerCase();
        String key = "login|" + http.getRemoteAddr() + "|" + email;
        // the second limit stops one address trying many accounts; it is high because mobile networks share addresses
        if (!limiter.allow(key, 10) || !limiter.allow("login|" + http.getRemoteAddr(), 300)) throw tooMany();
        User user = users.findByEmailIgnoreCase(email).orElse(null);
        boolean matches = encoder.matches(req.password() == null ? "" : req.password(), user == null ? decoyHash : user.getPasswordHash());
        if (user == null || !matches) throw new ResponseStatusException(HttpStatus.UNAUTHORIZED, "That email and password don't match.");
        if (!clean(req.role()).isEmpty() && !user.getRole().equalsIgnoreCase(clean(req.role()))) {   // the website does not ask
            throw new ResponseStatusException(HttpStatus.FORBIDDEN,
                    "This is a " + user.getRole().toLowerCase() + " account. Switch to " + user.getRole().toLowerCase() + " and try again.");
        }
        limiter.reset(key);
        return new SignedIn(sessions.create(user.getId()), Profile.of(user));
    }

    @PostMapping("/auth/logout")
    @ResponseStatus(HttpStatus.NO_CONTENT)
    public void logout(@RequestAttribute(AuthFilter.ACCOUNT) Account me, @RequestHeader("Authorization") String authorization) {
        sessions.revoke(authorization);
        hub.signOut(me.id());
    }

    @GetMapping("/me")
    public Profile me(@RequestAttribute(AuthFilter.ACCOUNT) Account me) {
        return Profile.of(users.findById(me.id()).orElseThrow());
    }

    @PutMapping("/me/sharing")
    public Sharing setSharing(@RequestAttribute(AuthFilter.ACCOUNT) Account me, @RequestBody Sharing sharing) {
        boolean drivers = sharing.drivers() && !me.isDriver();
        hub.setSharing(me.id(), sharing.friends(), drivers);   // takes effect at once, even if saving fails
        User user = users.findById(me.id()).orElseThrow();
        user.setShareWithFriends(sharing.friends());
        user.setShareWithDrivers(drivers);
        users.save(user);
        sessions.forget(me.id());
        return new Sharing(sharing.friends(), drivers);
    }

    private static String clean(String s) { return s == null ? "" : s.trim(); }
    private static ResponseStatusException bad(String m) { return new ResponseStatusException(HttpStatus.BAD_REQUEST, m); }
    private static ResponseStatusException conflict(String m) { return new ResponseStatusException(HttpStatus.CONFLICT, m); }
    private static ResponseStatusException tooMany() {
        return new ResponseStatusException(HttpStatus.TOO_MANY_REQUESTS, "Too many attempts. Wait 15 minutes and try again.");
    }
}
