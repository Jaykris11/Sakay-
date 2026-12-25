package com.sakaynect.controller;

import com.sakaynect.auth.Account;
import com.sakaynect.auth.AuthFilter;
import com.sakaynect.auth.SessionService;
import com.sakaynect.live.LiveHub;
import com.sakaynect.model.User;
import com.sakaynect.repository.UserRepository;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.*;
import org.springframework.web.server.ResponseStatusException;

import java.time.OffsetDateTime;
import java.util.List;

/** Driver approval. Administrators are appointed only in the database, never through the API. */
@RestController
@RequestMapping("/api/admin/drivers")
public class AdminController {

    private static final Logger log = LoggerFactory.getLogger(AdminController.class);

    private final UserRepository users;
    private final SessionService sessions;
    private final LiveHub hub;

    public AdminController(UserRepository users, SessionService sessions, LiveHub hub) {
        this.users = users;
        this.sessions = sessions;
        this.hub = hub;
    }

    public record Driver(long id, String fullName, String email, String vehicleType, String vehiclePlate, String terminal,
                         String route, String status, OffsetDateTime joined) {
        static Driver of(User u) {
            return new Driver(u.getId(), u.getFullName(), u.getEmail(), u.getVehicleType(), u.getVehiclePlate(), u.getTodaName(),
                    u.getLockedRoute(), u.isDriverVerified() ? "APPROVED" : u.isDriverDeclined() ? "DECLINED" : "WAITING", u.getCreatedAt());
        }
    }
    public record Decision(boolean approved) {}

    @GetMapping
    public List<Driver> list(@RequestAttribute(AuthFilter.ACCOUNT) Account me) {
        requireAdmin(me);
        return users.findByRoleOrderByCreatedAtDesc("DRIVER").stream().map(Driver::of).toList();
    }

    /** Approves a driver, or declines one. Declining an approved driver takes them off the map at once. */
    @PutMapping("/{id}")
    public Driver decide(@RequestAttribute(AuthFilter.ACCOUNT) Account me, @PathVariable long id, @RequestBody Decision decision) {
        requireAdmin(me);
        User driver = users.findById(id).filter(u -> "DRIVER".equals(u.getRole()))
                .orElseThrow(() -> new ResponseStatusException(HttpStatus.NOT_FOUND, "That driver account no longer exists."));
        driver.setDriverVerified(decision.approved());
        driver.setDriverDeclined(!decision.approved());
        users.save(driver);
        sessions.forget(id);
        if (!decision.approved()) hub.signOut(id);
        log.info("Admin {} {} driver {}", me.id(), decision.approved() ? "approved" : "declined", id);
        return Driver.of(driver);
    }

    /** Reads the database each time, so removing an administrator takes effect immediately. */
    private void requireAdmin(Account me) {
        if (!users.findById(me.id()).map(User::isAdmin).orElse(false))
            throw new ResponseStatusException(HttpStatus.FORBIDDEN, "Only Komyut administrators can do that.");
    }
}
