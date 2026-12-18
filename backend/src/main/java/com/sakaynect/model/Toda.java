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
    private int capacity;

    @Column(name = "parked_inside")
    private int parkedInside;

    @Column(name = "etd_seconds")
    private int etdSeconds;

    @Column(name = "queue_left")
    private int queueLeft;

    public Toda() {}

    public Long getId() { return id; }
    public String getName() { return name; }
    public String getVehicleType() { return vehicleType; }
    public String getRouteName() { return routeName; }
    public String getAreaName() { return areaName; }
    public double getLat() { return lat; }
    public double getLng() { return lng; }
    public int getCapacity() { return capacity; }
    public int getParkedInside() { return parkedInside; }
    public void setCapacity(int capacity) { this.capacity = capacity; }
    public void setParkedInside(int parkedInside) { this.parkedInside = parkedInside; }
    public int getEtdSeconds() { return etdSeconds; }
    public void setEtdSeconds(int etdSeconds) { this.etdSeconds = etdSeconds; }
    public int getQueueLeft() { return queueLeft; }
    public void setQueueLeft(int queueLeft) { this.queueLeft = queueLeft; }
}
