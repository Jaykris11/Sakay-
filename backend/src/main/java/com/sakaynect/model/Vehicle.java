package com.sakaynect.model;

import jakarta.persistence.*;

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

    private int passengers;
    private int capacity;
    private double lat;
    private double lng;

    @Column(name = "waypoint_index")
    private int waypointIndex;

    @Column(name = "is_riding")
    private boolean isRiding = false;

    @Column(name = "available_for_rent")
    private boolean availableForRent = true;

    @Column(name = "direction_text")
    private String directionText;

    public Vehicle() {}

    /** A brand-new, persistable vehicle for a freshly registered driver (id stays null so the DB generates it). */
    public static Vehicle create(String label, String plate, String type, String toda, String route, String driverEmail,
                                 int capacity, double lat, double lng, String direction) {
        Vehicle v = new Vehicle();
        v.label = label;
        v.plate = plate;
        v.vehicleType = type;
        v.todaName = toda;
        v.routeName = route;
        v.driverEmail = driverEmail;
        v.passengers = 0;
        v.capacity = capacity;
        v.lat = lat;
        v.lng = lng;
        v.waypointIndex = 0;
        v.isRiding = false;
        v.availableForRent = true;
        v.directionText = direction;
        return v;
    }

    /** Non-persistent vehicle used for TODA departures (never saved to the database). */
    public static Vehicle simulated(long id, String label, String plate, String type, String toda, String route,
                                    int passengers, int capacity, double lat, double lng, String direction) {
        Vehicle v = new Vehicle();
        v.id = id;
        v.label = label;
        v.plate = plate;
        v.vehicleType = type;
        v.todaName = toda;
        v.routeName = route;
        v.passengers = passengers;
        v.capacity = capacity;
        v.lat = lat;
        v.lng = lng;
        v.isRiding = true;
        v.availableForRent = false;
        v.directionText = direction;
        return v;
    }

    public Long getId() { return id; }
    public String getLabel() { return label; }
    public String getPlate() { return plate; }
    public String getVehicleType() { return vehicleType; }
    public String getTodaName() { return todaName; }
    public String getRouteName() { return routeName; }
    public String getDriverEmail() { return driverEmail; }
    public int getPassengers() { return passengers; }
    public void setPassengers(int passengers) { this.passengers = passengers; }
    public int getCapacity() { return capacity; }
    public double getLat() { return lat; }
    public void setLat(double lat) { this.lat = lat; }
    public double getLng() { return lng; }
    public void setLng(double lng) { this.lng = lng; }
    public int getWaypointIndex() { return waypointIndex; }
    public void setWaypointIndex(int waypointIndex) { this.waypointIndex = waypointIndex; }
    public boolean isRiding() { return isRiding; }
    public void setRiding(boolean riding) { isRiding = riding; }
    public boolean isAvailableForRent() { return availableForRent; }
    public void setAvailableForRent(boolean availableForRent) { this.availableForRent = availableForRent; }
    public String getDirectionText() { return directionText; }
    public void setDirectionText(String directionText) { this.directionText = directionText; }
}
