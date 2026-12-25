package com.sakaynect.model;

import jakarta.persistence.*;

@Entity
@Table(name = "todas")
public class Toda {
    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @Column(nullable = false, unique = true, length = 120)
    private String name;

    @Column(name = "vehicle_type", nullable = false, length = 20)
    private String vehicleType;

    @Column(name = "route_name", nullable = false, length = 150)
    private String routeName;

    @Column(name = "area_name", nullable = false, length = 120)
    private String areaName;

    private double lat;
    private double lng;
    public Toda() {}

    public Long getId() { return id; }
    public String getName() { return name; }
    public String getVehicleType() { return vehicleType; }
    public String getRouteName() { return routeName; }
    public String getAreaName() { return areaName; }
    public double getLat() { return lat; }
    public double getLng() { return lng; }
}
