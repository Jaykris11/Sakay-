package com.sakaynect.model;

import jakarta.persistence.*;
import java.time.OffsetDateTime;

@Entity
@Table(name = "rentals")
public class Rental {
    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @Column(name = "commuter_email", nullable = false)
    private String commuterEmail;

    @Column(name = "commuter_name", nullable = false)
    private String commuterName;

    @Column(name = "vehicle_type", nullable = false)
    private String vehicleType;

    @Column(name = "passenger_count", nullable = false)
    private int passengerCount;

    @Column(name = "pickup_location", nullable = false)
    private String pickupLocation;

    @Column(name = "pickup_lat")
    private double pickupLat;

    @Column(name = "pickup_lng")
    private double pickupLng;

    @Column(name = "dropoff_location", nullable = false)
    private String dropoffLocation;

    @Column(name = "dropoff_lat")
    private double dropoffLat;

    @Column(name = "dropoff_lng")
    private double dropoffLng;

    @Column(name = "fare_amount", nullable = false)
    private int fareAmount;

    @Column(nullable = false)
    private String status; // SEARCHING, ACCEPTED, ONGOING, ARRIVED, COMPLETED, DECLINED

    @Column(name = "driver_email")
    private String driverEmail;

    @Column(name = "driver_plate")
    private String driverPlate;

    private Integer rating;

    @Column(name = "created_at", nullable = false, updatable = false)
    private OffsetDateTime createdAt = OffsetDateTime.now();

    public Rental() {}

    public Long getId() { return id; }
    public String getCommuterEmail() { return commuterEmail; }
    public void setCommuterEmail(String commuterEmail) { this.commuterEmail = commuterEmail; }
    public String getCommuterName() { return commuterName; }
    public void setCommuterName(String commuterName) { this.commuterName = commuterName; }
    public String getVehicleType() { return vehicleType; }
    public void setVehicleType(String vehicleType) { this.vehicleType = vehicleType; }
    public int getPassengerCount() { return passengerCount; }
    public void setPassengerCount(int passengerCount) { this.passengerCount = passengerCount; }
    public String getPickupLocation() { return pickupLocation; }
    public void setPickupLocation(String pickupLocation) { this.pickupLocation = pickupLocation; }
    public double getPickupLat() { return pickupLat; }
    public void setPickupLat(double pickupLat) { this.pickupLat = pickupLat; }
    public double getPickupLng() { return pickupLng; }
    public void setPickupLng(double pickupLng) { this.pickupLng = pickupLng; }
    public String getDropoffLocation() { return dropoffLocation; }
    public void setDropoffLocation(String dropoffLocation) { this.dropoffLocation = dropoffLocation; }
    public double getDropoffLat() { return dropoffLat; }
    public void setDropoffLat(double dropoffLat) { this.dropoffLat = dropoffLat; }
    public double getDropoffLng() { return dropoffLng; }
    public void setDropoffLng(double dropoffLng) { this.dropoffLng = dropoffLng; }
    public int getFareAmount() { return fareAmount; }
    public void setFareAmount(int fareAmount) { this.fareAmount = fareAmount; }
    public String getStatus() { return status; }
    public void setStatus(String status) { this.status = status; }
    public String getDriverEmail() { return driverEmail; }
    public void setDriverEmail(String driverEmail) { this.driverEmail = driverEmail; }
    public String getDriverPlate() { return driverPlate; }
    public void setDriverPlate(String driverPlate) { this.driverPlate = driverPlate; }
    public Integer getRating() { return rating; }
    public void setRating(Integer rating) { this.rating = rating; }
    public OffsetDateTime getCreatedAt() { return createdAt; }
}
