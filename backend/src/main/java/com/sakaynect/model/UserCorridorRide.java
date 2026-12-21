package com.sakaynect.model;

import jakarta.persistence.*;

@Entity
@Table(name = "user_corridor_rides",
       uniqueConstraints = @UniqueConstraint(columnNames = {"user_email", "area_name"}))
public class UserCorridorRide {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @Column(name = "user_email", nullable = false, length = 150)
    private String userEmail;

    @Column(name = "area_name", nullable = false, length = 150)
    private String areaName;

    @Column(name = "ride_count", nullable = false)
    private int rideCount = 0;

    @Column(name = "last_ride_ms", nullable = false)
    private long lastRideMs = 0L;

    public Long getId() { return id; }
    public String getUserEmail() { return userEmail; }
    public void setUserEmail(String userEmail) { this.userEmail = userEmail; }
    public String getAreaName() { return areaName; }
    public void setAreaName(String areaName) { this.areaName = areaName; }
    public int getRideCount() { return rideCount; }
    public void setRideCount(int rideCount) { this.rideCount = rideCount; }
    public long getLastRideMs() { return lastRideMs; }
    public void setLastRideMs(long lastRideMs) { this.lastRideMs = lastRideMs; }
}
