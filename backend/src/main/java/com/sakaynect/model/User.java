package com.sakaynect.model;

import jakarta.persistence.*;
import java.time.OffsetDateTime;

@Entity
@Table(name = "users")
public class User {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @Column(name = "full_name", nullable = false, length = 120)
    private String fullName;

    @Column(nullable = false, unique = true, length = 150)
    private String email;

    @Column(name = "password_hash", nullable = false, length = 255)
    private String passwordHash;

    @Column(nullable = false, length = 20)
    private String role; // "COMMUTER" or "DRIVER"

    @Column(name = "vehicle_type", length = 20)
    private String vehicleType; // "TRICYCLE", "JEEPNEY", "BUS"

    @Column(name = "vehicle_plate", length = 30)
    private String vehiclePlate;

    @Column(name = "toda_name", length = 120)
    private String todaName;

    @Column(name = "locked_route", length = 150)
    private String lockedRoute;

    /** Set by an administrator. Until then a driver cannot go live or see commuters. */
    @Column(name = "driver_verified", nullable = false)
    private boolean driverVerified;

    /** An administrator looked and said no. The driver can be approved later. */
    @Column(name = "driver_declined", nullable = false)
    private boolean driverDeclined;

    /** Set only by SQL. */
    @Column(name = "is_admin", nullable = false, insertable = false, updatable = false)
    private boolean admin;

    @Column(name = "share_with_friends", nullable = false)
    private boolean shareWithFriends;

    @Column(name = "share_with_drivers", nullable = false)
    private boolean shareWithDrivers;

    @Column(name = "created_at", nullable = false, updatable = false)
    private OffsetDateTime createdAt = OffsetDateTime.now();

    public User() {}

    public Long getId() { return id; }
    public void setId(Long id) { this.id = id; }

    public String getFullName() { return fullName; }
    public void setFullName(String fullName) { this.fullName = fullName; }

    public String getEmail() { return email; }
    public void setEmail(String email) { this.email = email; }

    public String getPasswordHash() { return passwordHash; }
    public void setPasswordHash(String passwordHash) { this.passwordHash = passwordHash; }

    public String getRole() { return role; }
    public void setRole(String role) { this.role = role; }

    public String getVehicleType() { return vehicleType; }
    public void setVehicleType(String vehicleType) { this.vehicleType = vehicleType; }

    public String getVehiclePlate() { return vehiclePlate; }
    public void setVehiclePlate(String vehiclePlate) { this.vehiclePlate = vehiclePlate; }

    public String getTodaName() { return todaName; }
    public void setTodaName(String todaName) { this.todaName = todaName; }

    public String getLockedRoute() { return lockedRoute; }
    public void setLockedRoute(String lockedRoute) { this.lockedRoute = lockedRoute; }

    public boolean isDriverVerified() { return driverVerified; }
    public void setDriverVerified(boolean v) { this.driverVerified = v; }

    public boolean isDriverDeclined() { return driverDeclined; }
    public void setDriverDeclined(boolean v) { this.driverDeclined = v; }

    public boolean isAdmin() { return admin; }

    public boolean isShareWithFriends() { return shareWithFriends; }
    public void setShareWithFriends(boolean v) { this.shareWithFriends = v; }

    public boolean isShareWithDrivers() { return shareWithDrivers; }
    public void setShareWithDrivers(boolean v) { this.shareWithDrivers = v; }

    public OffsetDateTime getCreatedAt() { return createdAt; }
    public void setCreatedAt(OffsetDateTime createdAt) { this.createdAt = createdAt; }
}
