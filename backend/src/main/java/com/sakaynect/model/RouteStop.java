package com.sakaynect.model;

import jakarta.persistence.*;

@Entity
@Table(name = "route_stops")
public class RouteStop {
    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    private String name;

    @Column(name = "route_name")
    private String routeName;

    private double lat;
    private double lng;

    @Column(name = "waiting_count")
    private int waitingCount;

    public RouteStop() {}

    public Long getId() { return id; }
    public String getName() { return name; }
    public String getRouteName() { return routeName; }
    public double getLat() { return lat; }
    public double getLng() { return lng; }
    public int getWaitingCount() { return waitingCount; }
    public void setWaitingCount(int waitingCount) { this.waitingCount = waitingCount; }
}
