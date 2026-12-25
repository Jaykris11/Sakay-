package com.sakaynect.model;

import jakarta.persistence.*;

/** A registered vehicle. Its live position is kept in memory by LiveHub; lat/lng here are only the home terminal. */
@Entity
@Table(name = "vehicles")
public class Vehicle {
    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    private String label;
    private String plate;

    @Column(name = "vehicle_type")
    private String vehicleType;

    @Column(name = "toda_name")
    private String todaName;

    @Column(name = "route_name")
    private String routeName;

    @Column(name = "driver_email")
    private String driverEmail;

    private int capacity;
    private double lat;
    private double lng;

    @Column(name = "direction_text")
    private String directionText;

    public Vehicle() {}

    public Vehicle(String label, String plate, String type, Toda toda, String driverEmail, int capacity) {
        this.label = label;
        this.plate = plate;
        this.vehicleType = type;
        this.todaName = toda.getName();
        this.routeName = toda.getRouteName();
        this.driverEmail = driverEmail;
        this.capacity = capacity;
        this.lat = toda.getLat();
        this.lng = toda.getLng();
        this.directionText = toda.getRouteName();
    }

    public String getLabel() { return label; }
    public String getPlate() { return plate; }
    public String getVehicleType() { return vehicleType; }
    public String getRouteName() { return routeName; }
    public int getCapacity() { return capacity; }
}
